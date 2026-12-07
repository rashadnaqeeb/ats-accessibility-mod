using ATSAccessibility.Localization;

namespace ATSAccessibility {
	/// <summary>
	/// Shorthand for the mod's own strings. Every string the mod speaks comes from the tables under
	/// <c>assets/locale/en/</c>, one per area; never write English in a Speak call or a label. Keys
	/// are unique across tables and start with their area name (<c>common.confirm.yes</c>), so the
	/// key alone is enough. Text that comes from the game is already localized: pass it through.
	/// </summary>
	public static class Loc {
		public static string T(string key) => Msg(key).Resolve();
		public static string T(string key, object args) => Msg(key, args).Resolve();
		public static string T(string table, string key, object args) => Message.Localized(table, key, args).Resolve();

		/// <summary>The same lookup as a <see cref="Message"/>, for composing with others.</summary>
		public static Message Msg(string key) => Message.Localized(LocalizationManager.TableOf(key) ?? Area(key), key);
		public static Message Msg(string key, object args) => Message.Localized(LocalizationManager.TableOf(key) ?? Area(key), key, args);

		// A key no table holds still names its area, so the missing-string warning points at the right file.
		private static string Area(string key) {
			int dot = key == null ? -1 : key.IndexOf('.');
			return dot > 0 ? key.Substring(0, dot) : "common";
		}
	}
}
