using System;
using System.IO;
using System.Reflection;

namespace ATSAccessibility.Modularity {
	/// <summary>
	/// Loads and hot-swaps the feature module. The dll is loaded from bytes, so the file is never
	/// locked: rebuilding and copying it while the game runs is safe, and <see cref="Reload"/>
	/// swaps generations without a restart.
	///
	/// A reload checks the new build before the old one is touched: the bytes must load, every
	/// type must resolve, and the entry type must construct. Only then is the old generation
	/// disposed and the new one started. If the new one throws while starting, it is disposed and
	/// the old generation is started again, so a bad build never leaves the game silent.
	///
	/// Mono binds assemblies without a strong name by simple name, so byte-loading an unchanged
	/// name returns the old image. The module project stamps a fresh assembly name into every
	/// debug build; <see cref="Describe"/> shows the loaded name so a swap can be verified. Old
	/// generations stay in memory (net472 cannot unload them), which is fine for a dev loop.
	/// </summary>
	public static class ModuleLoader {
		public static Assembly CurrentAssembly { get; private set; }
		public static int Generation { get; private set; }
		public static int FailedReloads { get; private set; }
		public static string LastError { get; private set; }

		private static IModModule _module;
		private static Type _moduleType;
		private static string _path;
		private static DateTime _loadedWriteTime;

		public static bool LoadInitial(string modulePath) {
			_path = modulePath;
			if (!Prepare(out var asm, out var type, out var module, out var error)) {
				Fail("[module] initial load refused: " + error);
				return false;
			}
			return Start(asm, type, module, out _);
		}

		/// <summary>Swap to the build now on disk. Returns a report for the dev server.</summary>
		public static string Reload() {
			string current = CurrentAssembly?.GetName().Name;
			string candidate = null;
			try { candidate = AssemblyName.GetAssemblyName(_path).Name; } catch { }
			if (current != null && candidate == current)
				return "module: gen " + Generation + " unchanged (" + current + "): rebuild the module before reloading\n";

			// 1. Check the new build. The running generation is untouched.
			if (!Prepare(out var asm, out var type, out var module, out var error)) {
				FailedReloads++;
				Fail("[reload refused] " + error);
				return "[reload refused] the running module was left alone.\n" + error + "\n";
			}

			// 2. Swap.
			var oldType = _moduleType;
			var oldAsm = CurrentAssembly;
			DisposeCurrent();
			if (Start(asm, type, module, out error)) return Describe();

			// 3. The new build died while starting. Bring the old one back.
			FailedReloads++;
			string report = "[reload failed] the new module threw while loading.\n" + error + "\n";
			if (oldType != null) {
				try {
					var old = (IModModule)Activator.CreateInstance(oldType);
					if (Start(oldAsm, oldType, old, out var rollbackError, countGeneration: false))
						return report + "Rolled back to " + oldAsm.GetName().Name + ".\n";
					report += "[rollback failed] " + rollbackError + "\n";
				} catch (Exception e) {
					report += "[rollback failed] " + e + "\n";
				}
			}
			return report;
		}

		public static void Tick() {
			try { _module?.Tick(); } catch (Exception e) { Main.Log?.Error("[module tick] " + e); }
		}

		public static string Describe() {
			if (_module == null) return "module: none loaded\nlast error: " + (LastError ?? "none") + "\n";
			DateTime onDisk = SafeWriteTime(_path);
			return "module: gen " + Generation
				+ "\nassembly: " + CurrentAssembly.GetName().Name
				+ "\nfile: " + _path
				+ "\nwritten: " + onDisk.ToString("yyyy-MM-dd HH:mm:ss")
				+ "\nstale: " + (onDisk != _loadedWriteTime ? "yes, a newer build is on disk" : "no")
				+ "\nfailed reloads: " + FailedReloads
				+ (LastError != null ? "\nlast error: " + LastError : "") + "\n";
		}

		/// <summary>Read, load and construct, without starting anything.</summary>
		private static bool Prepare(out Assembly asm, out Type type, out IModModule module, out string error) {
			asm = null; type = null; module = null; error = null;
			try {
				if (!File.Exists(_path)) { error = "not found: " + _path; return false; }
				byte[] bytes = File.ReadAllBytes(_path);
				string pdbPath = Path.ChangeExtension(_path, ".pdb");
				byte[] pdb = File.Exists(pdbPath) ? File.ReadAllBytes(pdbPath) : null;
				asm = pdb != null ? Assembly.Load(bytes, pdb) : Assembly.Load(bytes);
				// GetTypes resolves every type: a build against missing or changed game members fails here.
				foreach (var t in asm.GetTypes())
					if (typeof(IModModule).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface) { type = t; break; }
				if (type == null) { error = "no IModModule implementor in " + asm.GetName().Name; return false; }
				module = (IModModule)Activator.CreateInstance(type);
				return true;
			} catch (ReflectionTypeLoadException e) {
				var sb = new System.Text.StringBuilder(e.Message);
				foreach (var le in e.LoaderExceptions) if (le != null) sb.Append("\n  ").Append(le.Message);
				error = sb.ToString();
				return false;
			} catch (Exception e) {
				error = e.ToString();
				return false;
			}
		}

		private static bool Start(Assembly asm, Type type, IModModule module, out string error, bool countGeneration = true) {
			error = null;
			try {
				module.Load();
			} catch (Exception e) {
				error = e.ToString();
				// A Load that died partway has already hooked some things; Dispose takes them back out.
				try { module.Dispose(); } catch (Exception de) { Main.Log?.Error("[module] dispose after failed load: " + de); }
				HostCleanup();
				Fail("[module load] " + error);
				return false;
			}
			if (countGeneration) Generation++;
			CurrentAssembly = asm;
			_moduleType = type;
			_module = module;
			// After a rollback the file on disk is still the build that failed: keep reporting it as stale.
			if (countGeneration) _loadedWriteTime = SafeWriteTime(_path);
			Main.Log?.Log("[module] gen " + Generation + " loaded: " + asm.GetName().Name);
			return true;
		}

		private static void DisposeCurrent() {
			if (_module == null) return;
			try { _module.Dispose(); } catch (Exception e) { Main.Log?.Error("[module dispose] " + e); }
			_module = null;
			HostCleanup();
		}

		/// <summary>The host unwinds again what the module should have unwound itself: nothing
		/// module-shaped may stay registered in the host after a generation ends.</summary>
		private static void HostCleanup() {
#if DEBUG
			Dev.DevServer.Instance.ClearModuleRoutes();
#endif
		}

		private static void Fail(string message) {
			LastError = message;
			Main.Log?.Error(message);
		}

		private static DateTime SafeWriteTime(string p) {
			try { return File.GetLastWriteTime(p); } catch { return DateTime.MinValue; }
		}
	}
}
