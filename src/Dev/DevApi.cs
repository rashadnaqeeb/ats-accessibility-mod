#if DEBUG
using System;
using System.Linq;
using System.Reflection;
using ATSAccessibility.Screens;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// A small public surface for /eval. The evaluator compiles against the game assembly as shipped,
	/// not the publicized copy the module builds against, so eval code cannot name the game's private
	/// members; the reflection helpers here are how a tester reads private state. Debug builds only.
	/// </summary>
	public static class DevApi {
		private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

		/// <summary>The module assembly, to reflect into the mod's internals.</summary>
		public static Assembly Asm => typeof(DevApi).Assembly;

		/// <summary>The focused screen: "key | name", or "(none)".</summary>
		public static string Screen() {
			var s = ScreenManager.Current;
			return s == null ? "(none)" : s.Key + " | " + (s.ScreenName ?? "");
		}

		/// <summary>Speak a probe line through the real speech path (it also lands in /speech).</summary>
		public static void Say(string text) => Tts.Speak(text, true);

		/// <summary>A field or property of any visibility on <paramref name="target"/>, searching base
		/// types. Throws when there is no such member, naming it.</summary>
		public static object Get(object target, string member) {
			if (target == null) throw new ArgumentNullException(nameof(target));
			return Read(target.GetType(), target, member);
		}

		/// <summary>A static field or property of any visibility on <paramref name="type"/>.</summary>
		public static object GetStatic(Type type, string member) {
			if (type == null) throw new ArgumentNullException(nameof(type));
			return Read(type, null, member);
		}

		/// <summary>Call a method of any visibility on <paramref name="target"/> (or a static one when
		/// <paramref name="target"/> is a <see cref="Type"/>), matching by name and argument count.</summary>
		public static object Call(object target, string method, params object[] args) {
			if (target == null) throw new ArgumentNullException(nameof(target));
			args = args ?? new object[0];
			var type = target as Type ?? target.GetType();
			object instance = target is Type ? null : target;
			for (var t = type; t != null; t = t.BaseType) {
				var m = t.GetMethods(All | BindingFlags.DeclaredOnly)
					.FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
				if (m != null) return m.Invoke(m.IsStatic ? null : instance, args);
			}
			throw new MissingMethodException(type.FullName, method + " with " + args.Length + " arguments");
		}

		private static object Read(Type type, object instance, string member) {
			for (var t = type; t != null; t = t.BaseType) {
				var f = t.GetField(member, All | BindingFlags.DeclaredOnly);
				if (f != null) return f.GetValue(f.IsStatic ? null : instance);
				var p = t.GetProperty(member, All | BindingFlags.DeclaredOnly);
				if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(instance, null);
			}
			throw new MissingMemberException(type.FullName, member);
		}
	}
}
#endif
