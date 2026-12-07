namespace ATSAccessibility.UI.Announcements {
	/// <summary>
	/// One addressable KIND of spoken announcement part (label, role, status, position…) — the
	/// settings identity the registry keys per-part enablement on. The graph's control types share
	/// these keys (<see cref="ATSAccessibility.UI.Graph.AnnouncementKinds"/>); the classes are
	/// markers carrying only the key and settings attributes.
	/// </summary>
	public abstract class Announcement {
		/// <summary>Stable identity (e.g. "label", "role", "position") — used for settings/ordering.</summary>
		public abstract string Key { get; }
	}
}
