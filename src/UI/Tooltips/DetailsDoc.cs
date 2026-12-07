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
		public string Text;
		public bool Heading;
		public readonly List<DetailLink> Links = new List<DetailLink>();

		/// <summary>The line as it is spoken.</summary>
		public string Spoken => TextUtil.StripRichText(Text);
	}

	/// <summary>
	/// The lines of one details page, written by a renderer. A renderer reads its model live and
	/// adds lines in the order a sighted player reads the game's tooltip; the page asks again on
	/// every render, so nothing here outlives a moment.
	/// </summary>
	public sealed class DetailsDoc {
		public readonly List<DetailLine> Lines = new List<DetailLine>();

		/// <summary>A line of text. <paramref name="things"/> are the things it names: each becomes
		/// a link, and things named by icons inside the text are linked as well. Empty text adds
		/// nothing, and so does a repeat of the line before.</summary>
		public DetailsDoc Line(string text, params object[] things) {
			Add(text, heading: false, things);
			return this;
		}

		/// <summary>A heading line over the lines that follow.</summary>
		public DetailsDoc Heading(string text) {
			Add(text, heading: true, null);
			return this;
		}

		/// <summary>"Label: value". Nothing when the value is empty.</summary>
		public DetailsDoc Fact(string label, string value, params object[] things) {
			if (string.IsNullOrWhiteSpace(TextUtil.StripRichText(value))) return this;
			return Line(Loc.T("tooltips.fact", new { label, value }), things);
		}

		/// <summary>A line that is the thing's own name and opens it. Null adds nothing.</summary>
		public DetailsDoc Link(object thing, string text = null) {
			if (thing == null) return this;
			return Line(text ?? Details.NameOf(thing), thing);
		}

		/// <summary>Prose from the game (a description): one line per paragraph, each linking the
		/// things its icons name.</summary>
		public DetailsDoc Text(string raw) {
			foreach (string paragraph in TextUtil.Paragraphs(raw)) Line(paragraph);
			return this;
		}

		private void Add(string text, bool heading, object[] things) {
			string spoken = TextUtil.StripRichText(text);
			if (string.IsNullOrWhiteSpace(spoken)) return;
			if (Lines.Count > 0 && Lines[Lines.Count - 1].Spoken == spoken) return;
			var line = new DetailLine { Text = text, Heading = heading };
			if (things != null)
				foreach (object thing in things) AddLink(line, thing);
			foreach (object thing in TextLinks.In(text)) AddLink(line, thing);
			Lines.Add(line);
		}

		private static void AddLink(DetailLine line, object thing) {
			if (thing == null) return;
			if (thing is DetailLink given) {
				if (given.Thing != null) line.Links.Add(given);
				return;
			}
			foreach (var link in line.Links)
				if (Equals(link.Thing, thing)) return;
			line.Links.Add(new DetailLink(thing));
		}
	}
}
