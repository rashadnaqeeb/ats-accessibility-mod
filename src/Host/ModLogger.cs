using BepInEx.Logging;

namespace ATSAccessibility {
	/// <summary>
	/// The mod's logger. Writes through BepInEx, so lines land in BepInEx/LogOutput.log and, in
	/// debug builds, in the dev server's /log ring.
	/// </summary>
	public sealed class ModLogger {
		private readonly ManualLogSource _source;

		public ModLogger(ManualLogSource source) { _source = source; }

		public void Log(string message) => _source.LogInfo(message);
		public void Warning(string message) => _source.LogWarning(message);
		public void Error(string message) => _source.LogError(message);
	}
}
