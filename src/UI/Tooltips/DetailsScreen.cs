using System;
using System.Collections.Generic;
using ATSAccessibility.Screens;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>
	/// The details reader: one page of lines to arrow through, opened with Space or F1 on a
	/// focused thing. A page is a child screen of whatever was focused, so opening a line's own
	/// details pushes another page on top and Escape goes back one, to the line it was opened
	/// from.
	///
	/// The page owns no text. It holds the source that writes its lines and runs it again while
	/// it is open, so a page left open follows the game. The navigator renders a screen several
	/// times a second and before every key; the lines are written at most twice a second, which
	/// is as fast as anyone can re-read a line, and spares the game the rest.
	/// </summary>
	public sealed class DetailsScreen: Screen {
		private const float RefreshSeconds = 0.5f;

		private readonly Action<DetailsDoc> _source;
		private bool _sourceFailed;
		private DetailsDoc _doc;
		private float _writtenAt;

		/// <param name="written">The lines the source has just written, when the caller already
		/// ran it to see what there is to open.</param>
		public DetailsScreen(Action<DetailsDoc> source, DetailsDoc written = null) {
			_source = source;
			_doc = written;
			_writtenAt = UnityEngine.Time.unscaledTime;
		}

		public override string Key => "overlay.details";
		// No screen name: opening lands on the first line, which is the thing's name.
		public override bool IsActive() => false; // only ever a child screen
		public override bool Exclusive => true;   // a page owns the keyboard, also over a map

		public override IEnumerable<ElementAction> GetActions() {
			yield return new ElementAction(ActionIds.Back, Loc.Msg("common.action.close"), _ => {
				// Going back answers a key: the line it returns to is not kept waiting behind
				// whatever was being read.
				Tts.Stop();
				ParentScreen?.RemoveChild(this);
			});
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

		public override void Build(GraphBuilder b) {
			float now = UnityEngine.Time.unscaledTime;
			if (_doc == null || now - _writtenAt >= RefreshSeconds) {
				_doc = Run(_source, ref _sourceFailed);
				_writtenAt = now;
			}
			// A line is known by what it says, numbers aside, so focus stays on "In storage: 31"
			// when it becomes 32 and follows a line when another appears above it.
			var seen = new Dictionary<string, int>();
			foreach (var line in _doc.Lines) {
				string key = Digits.Replace(line.Spoken, "#");
				seen.TryGetValue(key, out int count);
				seen[key] = count + 1;
				b.AddItem(ControlId.Structural("details:" + key + ":" + count), Node(line));
			}
			// A page that had lines and has none: its thing is gone (a building demolished while
			// its page was open).
			if (_doc.Lines.Count == 0) _gone = true;
		}

		private static readonly System.Text.RegularExpressions.Regex Digits =
			new System.Text.RegularExpressions.Regex(@"\d+", System.Text.RegularExpressions.RegexOptions.Compiled);

		private bool _gone;

		public override void OnUpdate() {
			if (!_gone) return;
			_gone = false;
			// The game did this, not a key: it waits its turn.
			Tts.Speak(Loc.T("tooltips.gone"));
			ParentScreen?.RemoveChild(this);
		}

		private static NodeVtable Node(DetailLine line) {
			string spoken = line.Spoken;
			var parts = new List<NodeAnnouncement> { GraphNodes.LabelPart(() => spoken) };
			// Role words, off unless the player turns them on.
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
