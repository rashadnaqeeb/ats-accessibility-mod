#if DEBUG
using System;
using System.Text;
using ATSAccessibility.Screens;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// The accessible tree, wholesale: the focused screen's whole graph in navigation order, one line
	/// per control reading what arriving on it from the previous line would speak (so context levels
	/// appear where they would be heard), with stop and region boundaries, the focus marker and each
	/// node's id. Side-effect free: a throwaway render, the cursor does not move, and two calls answer
	/// the same. Query: edges=1 adds each direction's destination.
	/// </summary>
	internal static class GraphDump {
		private static readonly GraphDir[] Dirs = { GraphDir.Up, GraphDir.Down, GraphDir.Left, GraphDir.Right };

		public static string Dump(string query) {
			bool edges = false;
			foreach (string kv in (query ?? "").Split('&'))
				if (kv == "edges=1" || kv == "edges=true") edges = true;

			var screen = ScreenManager.Current;
			if (screen == null) return "(no active screen)\n";
			var sb = new StringBuilder();
			sb.Append("screen: ").Append(screen.Key).Append(" | ").Append(Safe(() => screen.ScreenName) ?? "")
				.Append(" (layer ").Append(screen.Layer).Append(")\n");

			var nav = Navigation.Active as GraphNavigator;
			GraphRender render;
			try {
				render = nav?.PeekRender();
			} catch (Exception e) {
				return sb.Append("[build threw] ").Append(e).Append('\n').ToString();
			}
			if (render == null || render.Order.Count == 0) return sb.Append("(nothing focusable)\n").ToString();

			var cursor = nav.CursorId;
			if (cursor == null) sb.Append("(nothing focused)\n");
			object stop = new object(), region = new object(); // sentinels that equal no real key
			GraphNode prev = null;
			foreach (var node in render.Order) {
				if (!Equals(node.StopKey, stop)) { stop = node.StopKey; sb.Append("-- stop: ").Append(stop ?? "(none)").Append('\n'); }
				if (!Equals(node.RegionKey, region)) {
					region = node.RegionKey;
					if (region != null) sb.Append("   -- region: ").Append(region).Append('\n');
				}
				sb.Append(cursor != null && cursor.Equals(node.Id) ? "> " : "  ");
				var from = prev;
				sb.Append(Safe(() => GraphAnnouncer.Compose(from, node)) ?? "(silent)");
				sb.Append("  [").Append(node.Id.StructuralKey).Append("]\n");
				if (edges) {
					sb.Append("     ");
					foreach (var d in Dirs) {
						sb.Append(d.ToString().ToLowerInvariant()).Append(": ");
						if (node.Transitions.TryGetValue(d, out var t)) {
							sb.Append(t.Destination?.StructuralKey);
							if (!string.IsNullOrEmpty(t.Label)) sb.Append(" (\"").Append(t.Label).Append("\")");
						} else sb.Append('-');
						sb.Append("  ");
					}
					sb.Append('\n');
				}
				prev = node;
			}
			return sb.ToString();
		}

		// Nodes read live game data: never let one throw kill the dump.
		private static string Safe(Func<string> f) {
			try { return f(); } catch (Exception e) { return "<err: " + e.Message + ">"; }
		}
	}
}
#endif
