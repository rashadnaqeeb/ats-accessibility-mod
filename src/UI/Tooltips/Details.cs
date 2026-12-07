using System;
using System.Collections.Generic;
using ATSAccessibility.Screens;
using ATSAccessibility.UI.Graph;
using UnityEngine;

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>
	/// The one way to give something details. A screen sets a node's
	/// <see cref="NodeVtable.OnDetails"/> from here and writes no tooltip text of its own:
	///
	/// <code>
	/// node.OnDetails = Details.Of(slot.model);            // a thing: a good, a building, an effect...
	/// node.OnDetails = Details.Of(() => panel.current);   // the same, looked up when Space is pressed
	/// node.OnDetails = Details.OfControl(slot.button);    // whatever the game's own tooltip shows
	/// node.OnDetails = Details.OfText(() => view.desc.text);
	/// </code>
	///
	/// A "thing" is the game's own typed object: a model (GoodModel, BuildingModel, RecipeModel,
	/// EffectModel, RaceModel, NeedModel, OrderModel, RelicModel, TraderModel...), a live object
	/// that has one (Good, Building, OrderState, a villager), or a string for plain text. Each kind
	/// has one renderer under <c>src/UI/Tooltips/Renderers</c>, which reads it live.
	///
	/// Space on a thing with one plain line speaks it. Anything longer opens the details reader
	/// (<see cref="DetailsScreen"/>): lines to arrow through, Space on a line to open what it
	/// names, Escape to go back one.
	/// </summary>
	public static class Details {
		/// <summary>What Space does on a node that shows <paramref name="thing"/>.</summary>
		public static Action Of(object thing) => () => Open(thing);

		/// <summary>The same for a thing that may be replaced under the node: looked up at the
		/// moment Space is pressed.</summary>
		public static Action Of<T>(Func<T> thing) => () => Open(thing != null ? (object)thing() : null);

		/// <summary>What Space does on a node over a live game control: reads what the game's own
		/// tooltip for that control shows, without the mouse.</summary>
		public static Action OfControl(Component control) => () => OpenControl(control);

		/// <summary>What Space does on a node whose details are plain text read live.</summary>
		public static Action OfText(Func<string> text) => () => Open(text?.Invoke());

		/// <summary>The same for text with a header: the header is the page's first line.</summary>
		public static Action OfText(Func<string> header, Func<string> body) =>
			() => Open(new Renderers.PlainDetails(header?.Invoke(), body?.Invoke()));

		/// <summary>Sets a node's details and returns the node, for use inside a declaration.
		/// An action (what <see cref="Of(object)"/> and its siblings return) is taken as it is, so
		/// <c>.WithDetails(model)</c> and <c>.WithDetails(Details.Of(model))</c> mean the same.</summary>
		public static NodeVtable WithDetails(this NodeVtable node, object thing) {
			node.OnDetails = thing as Action ?? Of(thing);
			return node;
		}

		/// <summary>Open the details of a thing now: speak a single plain line, or open the reader
		/// on the focused screen.</summary>
		public static void Open(object thing) {
			var renderer = DetailsRenderers.For(thing);
			if (renderer == null) {
				if (Present(thing)) Main.Log?.Log("[details] no renderer for " + thing.GetType().FullName);
				Tts.Speak(Loc.T("common.nav.no_details"), interrupt: true);
				return;
			}
			OpenPage(doc => {
				// A thing destroyed while its page is open writes nothing, and the page closes.
				if (Present(thing)) Write(renderer, thing, doc);
			});
		}

		/// <summary>Open the details of a live game control now (see <see cref="OfControl"/>).</summary>
		public static void OpenControl(Component control) => Open(TooltipReader.Read(control));

		/// <summary>Open a page of lines written by <paramref name="source"/>, which runs again on
		/// every render. For the rare screen whose details are not one thing; prefer
		/// <see cref="Open(object)"/>.</summary>
		public static void OpenPage(Action<DetailsDoc> source) {
			bool failed = false;
			var doc = DetailsScreen.Run(source, ref failed);
			if (doc.Lines.Count == 0) {
				Tts.Speak(Loc.T("common.nav.no_details"), interrupt: true);
				return;
			}
			if (doc.Lines.Count == 1 && doc.Lines[0].Links.Count == 0) {
				Tts.Speak(doc.Lines[0].Spoken, interrupt: true);
				return;
			}
			var host = ScreenManager.Current;
			if (host == null) {
				// No screen to host a page (should not happen while anything is focused).
				Tts.Speak(string.Join(". ", Spoken(doc)), interrupt: true);
				return;
			}
			// Opening answers a key: the page's first line is not kept waiting behind whatever was
			// being read.
			Tts.Stop();
			host.PushChild(new DetailsScreen(source, doc));
		}

		/// <summary>Whether a thing has details.</summary>
		public static bool Knows(object thing) => DetailsRenderers.For(thing) != null;

		/// <summary>The thing's localized name, read live. Null when it has none.</summary>
		public static string NameOf(object thing) {
			var renderer = DetailsRenderers.For(thing);
			if (renderer == null) return null;
			try {
				string name = TextUtil.StripRichText(renderer.Name(thing));
				return GameData.IsMissing(name) ? null : name;
			} catch (Exception e) {
				Main.Log?.Error("[details] name of " + thing.GetType().Name + " threw: " + e);
				return null;
			}
		}

		/// <summary>The name the game's tooltip gives a live control, for labelling a control that
		/// shows only an icon: the header of its plain tooltip, or the name of the model its slot
		/// holds. Read at rest (no tooltip is shown), so a label may call it on every render. Null
		/// when the control has no trigger the mod can read that way.</summary>
		public static string NameOfControl(Component control) => TooltipReader.NameOf(control);

		/// <summary>The thing's details as spoken lines, for a caller that has no screen to open
		/// (a readout on the map). Empty when it has none.</summary>
		/// <param name="withTitle">False leaves out the first line, the thing's name, for a
		/// caller that has just spoken it.</param>
		public static List<string> LinesOf(object thing, bool withTitle = true) {
			var renderer = DetailsRenderers.For(thing);
			if (renderer == null) return new List<string>();
			bool failed = false;
			return Spoken(DetailsScreen.Run(doc => Write(renderer, thing, doc, withTitle), ref failed));
		}

		/// <summary>The details of a live game control as spoken lines (see <see cref="LinesOf"/>).
		/// This may show the game's tooltip for a moment: call it on a key press, never from a
		/// label.</summary>
		public static List<string> LinesOfControl(Component control) => LinesOf(TooltipReader.Read(control));

		private static void Write(DetailsRenderer renderer, object thing, DetailsDoc doc, bool withTitle = true) {
			if (withTitle) doc.Heading(renderer.Title(thing));
			renderer.Render(thing, doc);
			// A page does not offer itself: an icon of the thing inside its own description.
			foreach (var line in doc.Lines)
				line.Links.RemoveAll(link => Equals(link.Thing, thing));
		}

		private static List<string> Spoken(DetailsDoc doc) {
			var lines = new List<string>(doc.Lines.Count);
			foreach (var line in doc.Lines) lines.Add(line.Spoken);
			return lines;
		}

		// A destroyed Unity object still passes a C# null check.
		internal static bool Present(object thing) {
			if (thing == null) return false;
			if (thing is UnityEngine.Object unityObject) return unityObject != null;
			return true;
		}
	}
}
