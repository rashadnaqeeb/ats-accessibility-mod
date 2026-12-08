using System;
using System.Collections.Generic;

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>Another thing a details line names: Space on the line opens that thing's own
	/// details. <see cref="Thing"/> is anything <see cref="Details.Open(object)"/> accepts.</summary>
	public sealed class DetailLink {
		public readonly object Thing;
		private readonly string _label;

		public DetailLink(object thing, string label = null) {
			Thing = thing;
			_label = label;
		}

		/// <summary>What the link is called where several are offered: the given label, or the
		/// thing's own name read live.</summary>
		public string Label => _label ?? Details.NameOf(Thing);
	}

	/// <summary>One line of a details page. <see cref="Text"/> is as the game or the string tables
	/// gave it, markup intact; it is cleaned when spoken.</summary>
	public sealed class DetailLine {
		private string _text;
		private string _spoken;

		public string Text {
			get => _text;
			set { _text = value; _spoken = null; }
		}

		/// <summary>Names the lines after it, up to the next heading. A page's first line, its
		/// title, is one too.</summary>
		public bool Heading;
		/// <summary>The line stands under no heading: the section before it has ended.</summary>
		public bool EndsSection;
		public readonly List<DetailLink> Links = new List<DetailLink>();

		/// <summary>The line as it is spoken: cleaned, and with the game's mouse hints turned
		/// into the keys that do the same here.</summary>
		public string Spoken => _spoken ?? (_spoken = InputHints.Rewrite(TextUtil.StripRichText(_text)) ?? "");
	}

	/// <summary>
	/// The lines of one details page, written by a renderer. A renderer reads its model live and
	/// adds lines in the order a sighted player reads the game's tooltip; the page asks again
	/// twice a second, so nothing here outlives a moment.
	/// </summary>
	public sealed class DetailsDoc {
		public readonly List<DetailLine> Lines = new List<DetailLine>();

		// Kinds already reported as unnamed in a list, so the log says it once.
		private static readonly HashSet<Type> Unnamed = new HashSet<Type>();

		/// <summary>A line of text. <paramref name="things"/> are the things it names: each becomes
		/// a link. With none given, the things named by icons inside the text are linked. Empty
		/// text adds nothing, and so does a repeat of the line before.</summary>
		public DetailsDoc Line(string text, params object[] things) {
			Add(text, heading: false, things);
			return this;
		}

		/// <summary>A heading over the lines that follow: the player hears it on entering them and
		/// jumps between headings with Ctrl and the arrows.</summary>
		public DetailsDoc Heading(string text) {
			Add(TextUtil.WithoutColon(text), heading: true, null);
			return this;
		}

		/// <summary>The lines that follow do not belong to the last heading.</summary>
		public DetailsDoc EndSection() {
			_ended = true;
			return this;
		}

		private bool _ended;

		/// <summary>"Label: value". Nothing when the value is empty. Links as <see cref="Line"/>
		/// does: the things given, or those the icons in the value name.</summary>
		public DetailsDoc Fact(string label, string value, params object[] things) {
			if (GameData.IsMissing(TextUtil.StripRichText(value))) return this;
			// The composed line has its icons written out as words already.
			Add(Loc.T("tooltips.fact", new { label, value }), heading: false, things, icons: value);
			return this;
		}

		/// <summary>A line that is the thing's own name and opens it. Null adds nothing.</summary>
		public DetailsDoc Link(object thing, string text = null) {
			if (thing == null) return this;
			return Line(text ?? Details.NameOf(thing), thing);
		}

		/// <summary>One line that lists things: their names joined with commas, each a link.
		/// <paramref name="line"/> writes the line around the joined names ("Wants: Planks,
		/// Bricks"). <paramref name="name"/> gives an item's words on this line when they are not
		/// simply its name ("3 Planks", "Foragers' Camp (no blueprint)"); <paramref name="link"/>
		/// gives the thing to open when it is not the item itself. Items that are missing or have
		/// no name are left out, and with none left nothing is added.</summary>
		public DetailsDoc List<T>(IEnumerable<T> items, Func<string, string> line,
			Func<T, string> name = null, Func<T, object> link = null) {
			if (items == null) return this;
			var names = new List<string>();
			var links = new List<object>();
			foreach (T item in items) {
				if (!Details.Present(item)) continue;
				object thing = link != null ? link(item) : item;
				if (!Details.Present(thing)) continue;
				string said = TextUtil.StripRichText(name != null ? name(item) : Details.NameOf(thing));
				if (GameData.IsMissing(said)) {
					// An item of a kind with no renderer and no name given would vanish unnoticed.
					if (name == null && !Details.Knows(thing) && Unnamed.Add(thing.GetType()))
						Main.Log?.Error("[details] a list holds " + thing.GetType().Name + ", which has no name: give List a name or a link");
					continue;
				}
				names.Add(said);
				links.Add(new DetailLink(thing, said));
			}
			if (names.Count == 0) return this;
			return Line(line(string.Join(", ", names)), links.ToArray());
		}

		/// <summary>"Label: A, B, C", each a link. See the other <c>List</c>.</summary>
		public DetailsDoc List<T>(string label, IEnumerable<T> items,
			Func<T, string> name = null, Func<T, object> link = null) =>
			List(items, names => Loc.T("tooltips.fact", new { label, value = names }), name, link);

		/// <summary>Prose from the game (a description): one line per paragraph, each linking the
		/// things its icons name. <paramref name="named"/> are things the prose may name in
		/// words (the buildings a good's description lists): each paragraph links those it
		/// says.</summary>
		public DetailsDoc Text(string raw, IEnumerable<object> named = null) {
			// Longest name first, so "Small Foragers' Camp" is not also taken for "Foragers' Camp".
			List<KeyValuePair<string, object>> names = null;
			if (named != null) {
				names = new List<KeyValuePair<string, object>>();
				foreach (object thing in named) {
					string name = Details.NameOf(thing);
					if (!string.IsNullOrEmpty(name)) names.Add(new KeyValuePair<string, object>(name, thing));
				}
				names.Sort((x, y) => y.Key.Length.CompareTo(x.Key.Length));
			}
			bool headed = false;
			foreach (string paragraph in TextUtil.Paragraphs(raw)) {
				// The game's own heading inside a text ("Condition:" in a forged cornerstone).
				if (TextUtil.IsHeading(paragraph)) {
					Heading(paragraph);
					headed = true;
					continue;
				}
				// The game separates the items of a list it breaks over lines with commas.
				string line = paragraph.EndsWith(",") ? paragraph.Substring(0, paragraph.Length - 1) : paragraph;
				int before = Lines.Count;
				Line(line);
				if (names == null || Lines.Count == before) continue;
				var added = Lines[Lines.Count - 1];
				string rest = added.Spoken;
				var found = new List<KeyValuePair<int, object>>();
				foreach (var name in names) {
					int at = TextUtil.IndexOfName(rest, name.Key);
					if (at < 0) continue;
					found.Add(new KeyValuePair<int, object>(at, name.Value));
					// Each mention names one thing.
					rest = rest.Substring(0, at) + new string(' ', name.Key.Length) + rest.Substring(at + name.Key.Length);
				}
				// Linked in the order the line says them.
				found.Sort((x, y) => x.Key.CompareTo(y.Key));
				foreach (var mention in found) AddLink(added, mention.Value);
			}
			if (headed) EndSection();
			return this;
		}

		// The icons are looked for in the text itself, unless the caller composed it from a text
		// that still has them.
		private void Add(string text, bool heading, object[] things, string icons = null) {
			var line = new DetailLine { Text = text, Heading = heading, EndsSection = _ended };
			if (GameData.IsMissing(line.Spoken)) return; // nothing, or a text key the game has no text for
			if (Lines.Count > 0 && !heading && Lines[Lines.Count - 1].Spoken == line.Spoken) return;
			if (things != null)
				foreach (object thing in things) AddLink(line, thing);
			// Things named by icons in the text are linked when the caller named none itself: a
			// line about an effect that gives a good links the effect, whose page links the good.
			if (line.Links.Count == 0)
				foreach (object thing in TextLinks.In(icons ?? text)) AddLink(line, thing);
			Lines.Add(line);
			_ended = false;
		}

		private static void AddLink(DetailLine line, object thing) {
			if (thing == null) return;
			if (thing is DetailLink given) {
				if (given.Thing != null) line.Links.Add(given);
				return;
			}
			// One link per thing, and per name: an effect that gives a good is named like the good,
			// and the first of the two is the one the line is about.
			string name = Details.NameOf(thing);
			foreach (var link in line.Links)
				if (Equals(link.Thing, thing) || (name != null && link.Label == name)) return;
			line.Links.Add(new DetailLink(thing));
		}
	}
}
