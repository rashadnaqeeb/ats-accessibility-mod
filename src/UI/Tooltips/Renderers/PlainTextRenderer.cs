using System;
using System.Collections.Generic;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>Plain text: a string is its own details, one line per paragraph.</summary>
	public sealed class PlainTextRenderer: DetailsRenderer<string> {
		protected override string Name(string text) => text;
		protected override string Title(string text) => null;
		protected override void Render(string text, DetailsDoc doc) => doc.Text(text);
	}

	/// <summary>
	/// Text a screen composes from the game's live state (a countdown, a count), with or without a
	/// header. It carries the functions, not their result, so its page reads them again at each
	/// refresh.
	/// </summary>
	public sealed class LiveText {
		public readonly Func<string> Header;
		public readonly Func<string> Body;

		public LiveText(Func<string> header, Func<string> body) {
			Header = header;
			Body = body;
		}
	}

	public sealed class LiveTextRenderer: DetailsRenderer<LiveText> {
		protected override string Name(LiveText text) {
			string header = text.Header?.Invoke();
			return string.IsNullOrWhiteSpace(TextUtil.StripRichText(header)) ? text.Body?.Invoke() : header;
		}
		protected override string Title(LiveText text) => text.Header?.Invoke();
		protected override void Render(LiveText text, DetailsDoc doc) => doc.Text(text.Body?.Invoke());
	}

	/// <summary>
	/// Text that has a header and a body, as most of the game's tooltips do, or lines read once
	/// from a tooltip the game was asked to show. Unlike the other things, this one carries its
	/// text: the game built it for the moment the tooltip was shown, and there is no model behind
	/// it to read again.
	/// </summary>
	public sealed class PlainDetails {
		public string Header;
		public string Body;
		/// <summary>Further lines after the body, with the things they name.</summary>
		public readonly List<DetailLine> Lines = new List<DetailLine>();

		public PlainDetails(string header = null, string body = null) {
			Header = header;
			Body = body;
		}

		public bool IsEmpty =>
			string.IsNullOrWhiteSpace(TextUtil.StripRichText(Header))
			&& string.IsNullOrWhiteSpace(TextUtil.StripRichText(Body))
			&& Lines.Count == 0;
	}

	public sealed class PlainDetailsRenderer: DetailsRenderer<PlainDetails> {
		protected override string Name(PlainDetails text) {
			if (!string.IsNullOrWhiteSpace(TextUtil.StripRichText(text.Header))) return text.Header;
			if (!string.IsNullOrWhiteSpace(TextUtil.StripRichText(text.Body))) return text.Body;
			return text.Lines.Count > 0 ? text.Lines[0].Text : null;
		}
		protected override string Title(PlainDetails text) => text.Header;

		protected override void Render(PlainDetails text, DetailsDoc doc) {
			doc.Text(text.Body);
			foreach (var line in text.Lines) {
				if (line.Heading) doc.Heading(line.Text);
				else doc.Line(line.Text, line.Links.ToArray());
			}
		}
	}
}
