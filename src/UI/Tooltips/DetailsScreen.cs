using System;
using System.Collections.Generic;
using ATSAccessibility.Screens;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>
	/// The details reader: one page of lines to arrow through, opened with Space on a
	/// focused thing. A page is a child screen of whatever was focused, so opening a line's own
	/// details pushes another page on top and Escape goes back one, to the line it was opened
	/// from. A link to a page already open further back goes back to that page instead
	/// (<see cref="Details"/>), so following links round in a circle never piles pages up.
	///
	/// The lines are a <see cref="DetailsLines"/>, so a page left open follows the game.
	/// </summary>
	public sealed class DetailsScreen: Screen {
		private readonly DetailsLines _lines;

		/// <param name="written">The lines the source has just written, when the caller already
		/// ran it to see what there is to open.</param>
		/// <param name="thing">What the page looks like, when it is one thing.</param>
		/// <param name="about">The thing the page is the details of, if any.</param>
		public DetailsScreen(Action<DetailsDoc> source, DetailsDoc written = null, object thing = null, object about = null) {
			_lines = new DetailsLines(source, written);
			_thing = thing;
			About = about;
		}

		/// <summary>The thing the page is the details of; null for a page of links or of text.</summary>
		internal object About { get; }

		private readonly object _thing;

		public override IEnumerable<object> LookThings { get { yield return _thing; } }

		// A line of the page that names nothing with a look is about the page's thing, never the
		// window the page was opened over: that one's picture would answer for a reward or a number.
		public override bool LooksStopHere => true;

		public override string Key => "overlay.details";
		// No screen name: opening lands on the first line, which is the thing's name.
		public override bool IsActive() => false; // only ever a child screen
		public override bool Exclusive => true;   // a page owns the keyboard, also over a map

		public override IEnumerable<ElementAction> GetActions() {
			yield return new ElementAction(ActionIds.Back, () => {
				// Going back answers a key: the line it returns to is not kept waiting behind
				// whatever was being read.
				Tts.Stop();
				ParentScreen?.RemoveChild(this);
			});
		}

		// A page that had lines and has none: its thing is gone (a building demolished while its page
		// was open).
		public override void Build(GraphBuilder b) {
			if (!_lines.Build(b, "details:")) _gone = true;
		}

		// A link is not the page's one option: Enter beside it does nothing.
		public override bool EnterDoesOnlyOption => !_lines.HasLinks;

		private bool _gone;

		public override void OnUpdate() {
			if (!_gone) return;
			_gone = false;
			// The game did this, not a key: it waits its turn.
			Tts.Speak(Loc.T("tooltips.gone"));
			ParentScreen?.RemoveChild(this);
		}

	}

	/// <summary>
	/// The lines of a thing's details, declared into a screen: a details page, or the encyclopedia's
	/// article. It owns no text. It holds the source that writes the lines and runs it again while
	/// they are shown. The navigator renders a screen several times a second and before every key;
	/// the lines are written at most twice a second, which is as fast as anyone can re-read a line,
	/// and spares the game the rest.
	/// </summary>
	public sealed class DetailsLines {
		private const float RefreshSeconds = 0.5f;

		private readonly Action<DetailsDoc> _source;
		private bool _sourceFailed;
		private DetailsDoc _doc;
		private float _writtenAt;

		public DetailsLines(Action<DetailsDoc> source, DetailsDoc written = null) {
			_source = source;
			_doc = written;
			_writtenAt = UnityEngine.Time.unscaledTime;
		}

		/// <summary>Run a source into a fresh document. A source that throws gives the lines it
		/// wrote before failing; the failure is logged once per page.</summary>
		internal static DetailsDoc Run(Action<DetailsDoc> source, ref bool failed) {
			var doc = new DetailsDoc();
			try {
				source?.Invoke(doc);
			} catch (Exception e) {
				if (!failed) Main.Log?.Error("[details] source threw: " + e);
				failed = true;
			}
			return doc;
		}

		/// <summary>Whether any line opens something.</summary>
		public bool HasLinks => _doc != null && _doc.Lines.Exists(line => line.Links.Count > 0);

		/// <summary>Declare the lines, under ids that start with <paramref name="prefix"/>. False when
		/// there are none.</summary>
		public bool Build(GraphBuilder b, string prefix) {
			float now = UnityEngine.Time.unscaledTime;
			if (_doc == null || now - _writtenAt >= RefreshSeconds) {
				_doc = Run(_source, ref _sourceFailed);
				_writtenAt = now;
			}
			// A line is known by what it says, numbers aside, so focus stays on "In storage: 31"
			// when it becomes 32 and follows a line when another appears above it.
			var seen = new Dictionary<string, int>();
			var lines = _doc.Lines;
			bool inSection = false;
			int section = 0;
			b.SetRegion(prefix + section);
			for (int i = 0; i < lines.Count; i++) {
				var line = lines[i];
				// The title stays a line. Any other heading is the name of the lines after it, as in
				// every other list. One with no lines of its own is a line, or it would go unread.
				bool names = line.Heading && i > 0;
				if (names || line.EndsSection) {
					if (inSection) b.PopContext();
					inSection = false;
					b.SetRegion(prefix + ++section);
				}
				if (names && i + 1 < lines.Count && !lines[i + 1].Heading && !lines[i + 1].EndsSection) {
					b.PushContext(line.Spoken);
					inSection = true;
					continue;
				}
				string key = Digits.Replace(line.Spoken, "#");
				seen.TryGetValue(key, out int count);
				seen[key] = count + 1;
				b.AddItem(ControlId.Structural(prefix + key + ":" + count), Node(line));
			}
			if (inSection) b.PopContext();
			b.SetRegion(null);
			return lines.Count > 0;
		}

		private static readonly System.Text.RegularExpressions.Regex Digits =
			new System.Text.RegularExpressions.Regex(@"\d+", System.Text.RegularExpressions.RegexOptions.Compiled);

		private static NodeVtable Node(DetailLine line) {
			string spoken = line.Spoken;
			var parts = new List<NodeAnnouncement> { GraphNodes.LabelPart(() => spoken) };
			// Role words, which the player's settings govern.
			if (line.Heading)
				parts.Add(new NodeAnnouncement(() => Loc.T("common.role.heading"), kind: AnnouncementKinds.Role));
			else if (line.Links.Count > 0)
				parts.Add(new NodeAnnouncement(() => Loc.T("tooltips.role.link"), kind: AnnouncementKinds.Role));

			var node = new NodeVtable {
				ControlType = ControlTypes.Text,
				Announcements = parts,
				SearchText = () => spoken,
			};
			if (line.Links.Count > 0) {
				node.OnDetails = () => Follow(line);
				node.OnActivate = node.OnDetails;
				// Of several things a line names, the first with a look.
				node.Look = () => line.Links.Find(link => Looks.Look.Of(link.Thing) != null)?.Thing;
			}
			return node;
		}

		// One thing named: open it. Several: list them, and each opens from the list.
		private static void Follow(DetailLine line) {
			if (line.Links.Count == 1) {
				Details.Open(line.Links[0].Thing);
				return;
			}
			var links = line.Links;
			Details.OpenPage(doc => {
				foreach (var link in links) doc.Line(link.Label, link);
			});
		}
	}
}
