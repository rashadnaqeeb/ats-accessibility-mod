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
		public static Action OfText(Func<string> text) => () => Open(text == null ? null : new Renderers.LiveText(null, text));

		/// <summary>The same for text with a header: the header is the page's first line.</summary>
		public static Action OfText(Func<string> header, Func<string> body) =>
			() => Open(new Renderers.LiveText(header, body));

		/// <summary>Open the details of a thing now: speak a single plain line, or open the reader
		/// on the focused screen.</summary>
		public static void Open(object thing) {
			if (_seeking) {
				if (_behind == null) _behind = thing;
				return;
			}
			var renderer = DetailsRenderers.For(thing);
			if (renderer == null) {
				if (Present(thing)) Main.Log?.Log("[details] no renderer for " + thing.GetType().FullName);
				Tts.Speak(Loc.T("common.nav.no_details"), interrupt: true);
				return;
			}
			OpenPage(Source(thing), thing);
		}

		/// <summary>What the node whose details are being opened looks like, where it says so itself
		/// (<see cref="NodeVtable.Look"/>): its page is about the same thing.</summary>
		internal static object OpenedFrom;

		private static bool _seeking;
		private static object _behind;

		/// <summary>The thing whose details an action would open, without opening them: what a node is
		/// about, for the key that says how it looks (<see cref="Looks.Look"/>). Null when the action
		/// opens no thing's details.</summary>
		public static object Behind(Action details) {
			_seeking = true;
			_behind = null;
			try {
				details?.Invoke();
				return _behind;
			} catch (Exception e) {
				Main.Log?.Error("[details] looking behind a details action threw: " + e);
				return null;
			} finally {
				_seeking = false;
				_behind = null;
			}
		}

		/// <summary>What writes the details of a thing. A thing destroyed while its page is open
		/// writes nothing, and the page closes.</summary>
		public static Action<DetailsDoc> Source(object thing) {
			var renderer = DetailsRenderers.For(thing);
			return doc => {
				if (renderer != null && Present(thing)) Write(renderer, thing, doc);
			};
		}

		/// <summary>Open the details of a live game control now (see <see cref="OfControl"/>). This
		/// may show the game's tooltip for a moment: call it on a key press, never from a
		/// label.</summary>
		public static void OpenControl(Component control) => Open(TooltipReader.Read(control));

		/// <summary>Open a page of lines written by <paramref name="source"/>, which runs again
		/// twice a second while the page is open. For the rare screen whose details are not one thing; prefer
		/// <see cref="Open(object)"/>.</summary>
		public static void OpenPage(Action<DetailsDoc> source) => OpenPage(source, null);

		private static void OpenPage(Action<DetailsDoc> source, object thing) {
			if (_seeking) return;
			if (BackTo(thing)) return;
			bool failed = false;
			var doc = DetailsLines.Run(source, ref failed);
			// Nothing, or nothing but the thing's own title (the name the player was already on):
			// no details.
			if (doc.Lines.Count == 0 || (doc.Lines.Count == 1 && doc.Lines[0].Heading)) {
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
			host.PushChild(new DetailsScreen(source, doc, OpenedFrom ?? thing, thing));
		}

		// A link to a page already open further back closes the pages above it, so it is back on
		// top, to the line the player left it on. True when it did.
		private static bool BackTo(object thing) {
			if (thing == null || thing is string) return false;
			for (var page = ScreenManager.Current as DetailsScreen; page != null; page = page.ParentScreen as DetailsScreen) {
				if (!SamePage(page.About, thing)) continue;
				Tts.Stop();
				if (page.ActiveChild != null) page.RemoveChild(page.ActiveChild);
				return true;
			}
			return false;
		}

		private static bool SamePage(object a, object b) {
			if (a == null || b == null) return false;
			if (Equals(a, b)) return true;
			var ra = DetailsRenderers.For(a);
			var rb = DetailsRenderers.For(b);
			return ra != null && ra == rb && Equals(ra.Identity(a), rb.Identity(b));
		}

		/// <summary>Speak a thing's quick info at once (<see cref="DetailsRenderer.Quick"/>), with no page
		/// to open. False when there is nothing to say.</summary>
		public static bool SayQuick(object thing) {
			var renderer = Present(thing) ? DetailsRenderers.For(thing) : null;
			if (renderer == null) return false;
			bool failed = false;
			var doc = DetailsLines.Run(written => renderer.Quick(thing, written), ref failed);
			var text = new System.Text.StringBuilder();
			foreach (var line in doc.Lines) {
				if (text.Length > 0) text.Append(".!?:,\u3002".IndexOf(text[text.Length - 1]) >= 0 ? " " : ", ");
				text.Append(line.Spoken);
				if (line.Heading) text.Append(':');
			}
			if (text.Length == 0) return false;
			Tts.Speak(text.ToString(), interrupt: true);
			return true;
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

		/// <summary>What a thing does, on one line, for a list that names it. Null for a thing whose
		/// name says enough (a good, a building).</summary>
		public static string DoesOf(object thing) {
			if (!Present(thing)) return null;
			try {
				string text = DetailsRenderers.For(thing)?.Does(thing);
				return GameData.IsMissing(text) ? null : text;
			} catch (Exception e) {
				Main.Log?.Error("[details] what " + thing.GetType().Name + " does threw: " + e);
				return null;
			}
		}

		/// <summary>The name the game's tooltip gives a live control, for labelling a control that
		/// shows only an icon: the header of its plain tooltip, or the name of the model its slot
		/// holds. Read at rest (no tooltip is shown), so a label may call it on every render. Null
		/// when the control has no trigger the mod can read that way.</summary>
		public static string NameOfControl(Component control) => TooltipReader.NameOf(control);

		private static void Write(DetailsRenderer renderer, object thing, DetailsDoc doc) {
			doc.Heading(renderer.Title(thing));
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
