#if DEBUG
using System.Collections.Generic;
using System.Text;
using UnityEngine;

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

		/// <summary>A game string as it would be spoken.</summary>
		public static string Clean(string raw) => TextUtil.StripRichText(raw);
	}
}
#endif
