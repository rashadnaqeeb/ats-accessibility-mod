#if DEBUG
using System;
using System.Text;
using ATSAccessibility.Input;
using ATSAccessibility.Screens;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// The dev routes that need module or game types. Registered on load, removed on dispose, so a
	/// hot reload swaps the handlers along with the code they call.
	///
	/// GET /gui: raw dump of the game's live UI. GET /graph: the focused screen's accessible tree
	/// (<see cref="GraphDump"/>). POST /input: action keys through the production dispatch point.
	/// POST /type: characters for the type-ahead. GET /state: the screen stack, focus mode and the live
	/// input categories.
	/// </summary>
	public static class DevModuleRoutes {
		private static readonly string[] Routes = { "/gui", "/graph", "/input", "/type", "/state" };

		// Frames to wait for an injected action to be dispatched before giving up (the mod switched
		// off, or the main thread stalled).
		private const int MaxWaitFrames = 300;

		public static void Register() {
			var server = DevServer.Instance;
			server.RegisterRoute("/gui", (method, body, query) => server.OnMain(() => GuiInspector.Dump(query)));
			server.RegisterRoute("/graph", (method, body, query) => server.OnMain(() => GraphDump.Dump(query)));
			server.RegisterRoute("/input", (method, body, query) => Input(method, body, query));
			server.RegisterRoute("/type", (method, body, query) => Type(method, body, query));
			server.RegisterRoute("/state", (method, body, query) => server.OnMain(State));
		}

		public static void Unregister() {
			foreach (var r in Routes) DevServer.Instance.UnregisterRoute(r);
		}

		// One or more action keys (spaces or newlines between), injected one per frame in order. Each is
		// reported with its outcome; the reply ends with what was spoken.
		private static string Input(string method, string body, string query) {
			if (method != "POST") return "[bad request] POST action keys as the body, for example: ui.down ui.down ui.activate\n";
			var keys = (body ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
			if (keys.Length == 0) return "[empty] POST action keys as the body, for example: ui.down ui.activate\n";
			var server = DevServer.Instance;
			long cursor = server.SpeechCursor;
			var sb = new StringBuilder();
			foreach (var key in keys) {
				string queued = server.OnMain(() => InputManager.Inject(key));
				if (queued != "queued") { sb.Append(key).Append(": ").Append(queued).Append('\n'); continue; }
				sb.Append(key).Append(": ").Append(WaitForOutcome()).Append('\n');
			}
			return sb.Append(server.SpokenSince(cursor, Settle(query))).ToString();
		}

		// Poll once per frame until the queue has drained, then read the outcome.
		private static string WaitForOutcome() {
			var server = DevServer.Instance;
			for (int i = 0; i < MaxWaitFrames; i++) {
				string r = server.OnMain(() => InputManager.PendingInjections == 0 ? "done:" + (InputManager.LastInjectOutcome ?? "") : "pending");
				if (r.StartsWith("done:")) return r.Substring(5);
				if (!r.StartsWith("pending")) return r; // a timeout or host error from OnMain
			}
			return "not dispatched within " + MaxWaitFrames + " frames (is the mod switched off?)";
		}

		// Characters for the type-ahead search, as if typed in one frame.
		private static string Type(string method, string body, string query) {
			if (method != "POST") return "[bad request] POST the characters to type as the body\n";
			string chars = (body ?? "").Trim('\r', '\n');
			if (chars.Length == 0) return "[empty] POST the characters to type as the body\n";
			var server = DevServer.Instance;
			long cursor = server.SpeechCursor;
			server.OnMain(() => { InputManager.InjectText(chars); return ""; });
			server.OnMain(() => ""); // one more frame: the characters were read in the previous one
			return "typed: " + chars + "\n" + server.SpokenSince(cursor, Settle(query));
		}

		private static string State() {
			var sb = new StringBuilder();
			sb.Append("focus mode: ").Append(FocusMode.Active ? "on" : "off").Append('\n');
			sb.Append("live categories: ").Append(string.Join(", ", InputManager.ActiveCategories)).Append('\n');
			var current = ScreenManager.Current;
			sb.Append("stack, top first:\n");
			if (ScreenManager.Stack.Count == 0) sb.Append("  (empty)\n");
			foreach (var s in ScreenManager.FocusedFirst()) {
				sb.Append(ReferenceEquals(s, current) ? "> " : "  ");
				sb.Append(s.Key).Append(" | layer ").Append(s.Layer).Append(" | ").Append(Name(s));
				if (s.ParentScreen != null) sb.Append(" | child of ").Append(s.ParentScreen.Key);
				sb.Append('\n');
			}
			return sb.ToString();
		}

		private static string Name(Screen s) {
			try { return s.ScreenName ?? "(no name)"; } catch (Exception e) { return "<err: " + e.Message + ">"; }
		}

		private static int Settle(string query) {
			foreach (string kv in (query ?? "").Split('&'))
				if (kv.StartsWith("settle=") && int.TryParse(kv.Substring(7), out int ms) && ms >= 0) return ms;
			return 150;
		}
	}
}
#endif
