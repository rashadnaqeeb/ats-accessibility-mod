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
		private static string _lastTickError;
		private static int _tickErrorRepeats;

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
			// A file that cannot be read here is refused, with its error, by Prepare below.
			try { candidate = AssemblyName.GetAssemblyName(_path).Name; } catch { }
			if (current != null && candidate == current)
				return "module: gen " + Generation + " unchanged (" + current + "): rebuild the module before reloading\n";

			// 1. Check the new build. The running generation is untouched.
			_lastTickError = null;
			_tickErrorRepeats = 0;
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
			// Nothing is running now; do not go on naming the old generation as loaded.
			CurrentAssembly = null;
			_moduleType = null;
			return report;
		}

		public static void Tick() {
			try {
				_module?.Tick();
			} catch (Exception e) {
				// The same failure every frame is logged once, then counted.
				string message = e.GetType().Name + ": " + e.Message;
				if (message == _lastTickError) { _tickErrorRepeats++; return; }
				if (_tickErrorRepeats > 0) Main.Log?.Error("[module tick] the previous error repeated " + _tickErrorRepeats + " more times");
				_lastTickError = message;
				_tickErrorRepeats = 0;
				Main.Log?.Error("[module tick] " + e);
			}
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
				// GetTypes resolves every type definition: a build against a missing game type or base
				// class fails here. A missing field or method inside a method body does not; that
				// fails at the first call, and the per-frame guard reports it.
				foreach (var t in asm.GetTypes())
					if (typeof(IModModule).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface) { type = t; break; }
				if (type == null) { error = "no IModModule implementor in " + asm.GetName().Name; return false; }
#if DEBUG
				error = CompileAll(asm);
				if (error != null) return false;
#endif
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

#if DEBUG
		/// <summary>Compile every method of the new build now, while the old one still runs. A method
		/// that names a field, method or type the game or the host no longer has fails to compile, and
		/// that is found here instead of at its first call in the middle of play. Debug builds only:
		/// it costs a moment per reload and players never reload.</summary>
		private static string CompileAll(Assembly asm) {
			const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
			var failures = new System.Text.StringBuilder();
			int count = 0;
			foreach (var t in asm.GetTypes()) {
				if (t.ContainsGenericParameters) continue;
				foreach (var member in t.GetMembers(all)) {
					var method = member as MethodBase;
					if (method == null || method.IsAbstract || method.ContainsGenericParameters) continue;
					if ((method.GetMethodImplementationFlags() & MethodImplAttributes.InternalCall) != 0) continue;
					if ((method.Attributes & MethodAttributes.PinvokeImpl) != 0) continue; // a native import: resolved at first call
					try {
						method.MethodHandle.GetFunctionPointer(); // asks the runtime to compile it
					} catch (Exception e) {
						if (count++ < 20)
							failures.Append("\n  ").Append(t.FullName).Append('.').Append(method.Name).Append(": ").Append(e.GetBaseException().Message);
					}
				}
			}
			if (count == 0) return null;
			return count + " method(s) do not compile against the running game and host:" + failures + (count > 20 ? "\n  ..." : "");
		}
#endif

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
