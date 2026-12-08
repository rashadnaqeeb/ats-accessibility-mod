#if DEBUG
using System.Collections.Generic;
using System.Text;
using ATSAccessibility.Screens;
using ATSAccessibility.UI.Graph;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>For the dev server's eval: details as text, without opening anything. Partial:
	/// a renderer's file may add finders for its own kind of thing inside <c>#if DEBUG</c>, so
	/// an eval line can reach a model by name (eval sees only the game's public members).</summary>
	public static partial class DetailsDev {
		/// <summary>The page a thing would open: one line each, with the names of the things a
		/// line links to in square brackets.</summary>
		public static string Page(object thing) {
			var renderer = DetailsRenderers.For(thing);
			if (renderer == null) return "(no renderer for " + (thing == null ? "null" : thing.GetType().FullName) + ")";
			var doc = new DetailsDoc();
			doc.Heading(renderer.Title(thing));
			renderer.Render(thing, doc);
			var text = new StringBuilder();
			foreach (var line in doc.Lines) {
				text.Append(line.Spoken);
				if (line.Links.Count > 0) {
					var names = new List<string>();
					foreach (var link in line.Links) names.Add(link.Label);
					text.Append("  [").Append(string.Join(" | ", names)).Append("]");
				}
				text.Append('\n');
			}
			return text.ToString();
		}

		/// <summary>The page Space would open on the game object at this hierarchy path
		/// (<see cref="GameObject.Find"/>).</summary>
		public static string Control(string path) {
			var found = GameObject.Find(path);
			if (found == null) return "(no object " + path + ")";
			return Page(TooltipReader.Read(found.transform));
		}

		/// <summary>The good with this model name ("[Mat Raw] Wood"), or the first whose name
		/// contains the text, ignoring case.</summary>
		public static Eremite.Model.GoodModel Good(string name) {
			var goods = GameData.Settings.Goods;
			foreach (var good in goods)
				if (good.Name == name) return good;
			foreach (var good in goods)
				if (good.Name.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0) return good;
			return null;
		}

		/// <summary>Every shown object that can show a tooltip (a known trigger or slot, or any
		/// pointer-enter handler that may), read as Space would read it: its path, then its page
		/// indented. <paramref name="under"/> limits it to objects whose path contains the text.
		/// This shows and hides each tooltip in turn.</summary>
		public static string Survey(string under = null, int max = 40) {
			var text = new StringBuilder();
			var seen = new HashSet<GameObject>();
			int count = 0;
			foreach (var behaviour in Object.FindObjectsOfType<MonoBehaviour>()) {
				if (count >= max) break;
				if (behaviour == null || !behaviour.isActiveAndEnabled) continue;
				bool trigger = TooltipSources.AtRest(behaviour) != null
					|| (behaviour is IPointerEnterHandler handler && !TooltipSources.NeverATooltip(handler));
				if (!trigger || !seen.Add(behaviour.gameObject)) continue;
				string path = PathOf(behaviour.transform);
				if (under != null && path.IndexOf(under, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
				object read = TooltipReader.Read(behaviour.transform);
				if (read == null) continue;
				count++;
				text.Append(path).Append(" <").Append(read.GetType().Name).Append(">\n");
				foreach (string line in Page(read).Split('\n'))
					if (line.Length > 0) text.Append("    ").Append(line).Append('\n');
			}
			return text.Length == 0 ? "(nothing with a tooltip)" : text.ToString();
		}

		private static string PathOf(Transform at) {
			var names = new List<string>();
			for (; at != null; at = at.parent) names.Add(at.name);
			names.Reverse();
			return string.Join("/", names);
		}

		// A screen for trying the reader where no real screen exists yet: one node per thing,
		// Space on it opens its details.
		private sealed class HostScreen: Screens.Screen {
			public readonly List<object> Things = new List<object>();
			public bool Active;
			public override string Key => "dev.detailshost";
			public override int Layer => 90;
			public override bool Exclusive => true;
			public override bool IsActive() => Active;
			public override void Build(GraphBuilder b) {
				for (int i = 0; i < Things.Count; i++) {
					object thing = Things[i];
					var node = GraphNodes.Text(() => (thing is Transform at ? at.name : Details.NameOf(thing)) ?? "(unnamed)");
					// A Transform stands for a live control; any other object is a thing, live game
					// objects (a villager, a building) included.
					node.OnDetails = thing is Transform control ? Details.OfControl(control) : Details.Of(thing);
					b.AddItem(ControlId.Structural("devhost:" + i), node);
				}
			}
		}

		private static HostScreen _host;

		/// <summary>Show a test screen listing these things (models, or live controls as
		/// Transforms): Space on one opens its details through the real keys. Call with nothing to
		/// close it.</summary>
		public static string Host(params object[] things) {
			if (_host == null || !ContainsHost()) {
				_host = new HostScreen();
				ScreenManager.Register(_host);
			}
			_host.Things.Clear();
			if (things != null) _host.Things.AddRange(things);
			_host.Active = _host.Things.Count > 0;
			return _host.Active ? "host screen with " + _host.Things.Count + " things" : "host screen closed";
		}

		// A module reload clears the registered screens.
		private static bool ContainsHost() {
			foreach (var screen in ScreenManager.Registered)
				if (ReferenceEquals(screen, _host)) return true;
			return false;
		}

		/// <summary>Every fixed tooltip text in the loaded scenes: the text's key and the path of the
		/// object that carries it.</summary>
		public static string FixedTips() {
			var lines = new System.Collections.Generic.SortedSet<string>();
			foreach (var tip in UnityEngine.Resources.FindObjectsOfTypeAll<Eremite.View.HUD.SimpleTooltipTrigger>()) {
				if (tip.gameObject.scene.name == null || string.IsNullOrEmpty(tip.descKey)) continue;
				string path = tip.name;
				var parent = tip.transform.parent;
				for (int i = 0; i < 5 && parent != null; i++, parent = parent.parent) path = parent.name + "/" + path;
				lines.Add(tip.descKey + " | " + path);
			}
			return string.Join("\n", lines);
		}

		/// <summary>A game string as it would be spoken.</summary>
		public static string Clean(string raw) => TextUtil.StripRichText(raw);
	}
}
#endif
