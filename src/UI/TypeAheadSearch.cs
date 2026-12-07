using System.Collections.Generic;
using System.Text;

namespace ATSAccessibility.UI {
	/// <summary>
	/// Type-ahead search engine, adapted from OniAccess (VisionNotIncluded), with permission.
	/// Speech and key routing live in <see cref="GraphNavigator"/>,
	/// which feeds characters in from the one typed-text source
	/// (<see cref="ATSAccessibility.Input.TypedText"/>: real typing and the dev server's injected text
	/// alike) and steps the results with the arrows; this class is pure matching and result state.
	///
	/// Builds a filtered results list over a flat item list with TIERED matching: start-of-string
	/// whole word, start-of-string prefix, mid-string whole word, mid-string word prefix, substring
	/// anywhere, then space-delimited word-prefix abbreviation ("ga pi" matches "gas pipe"). Within a
	/// tier, items keep their LIST ORDER (the screen's element order, not shortest name first: "l"
	/// must land on Load Game by menu position, not License by length), and
	/// matches in the item's NAME (before the first comma) rank ahead of matches in its appended
	/// metadata. Diacritics are ignored. Typing the same letter repeatedly cycles ALL of that
	/// letter's matches in list order (starts-with first, then the weaker tiers — so "l" reaches
	/// Load Game, License, then DLC). A letter that takes the buffer past every item is kept aside:
	/// the search stays on its hit and says nothing matches, and later letters join the unmatched
	/// ones until Backspace takes them off or the search is cleared.
	/// </summary>
	public class TypeAheadSearch {
		private readonly StringBuilder _buffer = new StringBuilder(32);
		// Letters typed after the buffer stopped matching. While there are any, the search stays on
		// its current hit and every further letter is part of an attempt that matches nothing.
		private readonly StringBuilder _unmatched = new StringBuilder(16);

		private bool _isSearchActive;
		private List<int> _resultIndices = new List<int>();
		private int _resultCursor;

		// Working lists for search, one set per match tier (avoids allocation).
		private const int TierCount = 6;
		private readonly List<int>[] _tierIndices;
		private readonly List<int>[] _tierInSegment;
		private List<int> _workIndices = new List<int>();

		// Announce-and-move callback (called with the ORIGINAL item index).
		private System.Action<int> _announceResult;
		// Spoken when the buffer matches nothing (gets the buffer text).
		public System.Action<string> OnNoMatch { get; set; }

		public TypeAheadSearch() {
			_tierIndices = new List<int>[TierCount];
			_tierInSegment = new List<int>[TierCount];
			for (int t = 0; t < TierCount; t++) {
				_tierIndices[t] = new List<int>();
				_tierInSegment[t] = new List<int>();
			}
		}

		/// <summary>The letters that match: what the search is landed on.</summary>
		public string Buffer => _buffer.ToString();
		/// <summary>Everything typed in this search, the letters that match nothing included.</summary>
		public string Typed => _buffer.ToString() + _unmatched.ToString();
		public bool HasBuffer => _buffer.Length > 0 || _unmatched.Length > 0;
		public bool IsSearchActive => _isSearchActive || _unmatched.Length > 0;
		/// <summary>Letters were typed that match nothing (the search stays on its hit).</summary>
		public bool HasUnmatched => _unmatched.Length > 0;
		public int ResultCount => _resultIndices.Count;

		public void AddChar(char c) {
			if (_unmatched.Length > 0) _unmatched.Append(c);
			else _buffer.Append(c);
		}

		/// <summary>Take the last character off the buffer and forget the results, so the next
		/// <see cref="Search"/> searches the shorter text afresh (not as a repeat of one letter).
		/// Returns whether anything is left to search for.</summary>
		public bool Backspace() {
			// A letter that matched nothing goes first, and the search stays where it is.
			if (_unmatched.Length > 0) {
				_unmatched.Length--;
				if (_unmatched.Length > 0 || _isSearchActive) return true;
				return _buffer.ToString().Trim().Length > 0;
			}
			if (_buffer.Length > 0) _buffer.Length--;
			_isSearchActive = false;
			_resultIndices.Clear();
			_resultCursor = 0;
			return _buffer.ToString().Trim().Length > 0;
		}

		public void Clear() {
			_buffer.Length = 0;
			_unmatched.Length = 0;
			_isSearchActive = false;
			_resultIndices.Clear();
			_resultCursor = 0;
			_announceResult = null;
		}

		/// <summary>Run the tiered search over the items and move/announce the best result.</summary>
		public void Search(int itemCount, System.Func<int, string> nameByIndex, System.Action<int> announceResult) {
			// Letters typed after the search stopped matching: still nothing, and the search stays put.
			if (_unmatched.Length > 0) {
				if (announceResult != null) _announceResult = announceResult;
				OnNoMatch?.Invoke(Typed);
				return;
			}

			// Repeat single-letter: typing the same letter again cycles ALL its matches in list
			// order (l -> Load Game, l -> License, l -> DLC), wrapping.
			string bufferStr = _buffer.ToString();
			if (_isSearchActive && _resultIndices.Count > 0 && _buffer.Length > 1 && IsAllSameChar(bufferStr)) {
				_buffer.Length = 1;
				if (announceResult != null) _announceResult = announceResult;
				NavigateResults(1);
				return;
			}

			if (announceResult != null) _announceResult = announceResult;

			string trimmed = bufferStr.TrimEnd();
			if (!HasBuffer || itemCount == 0 || trimmed.Length == 0) {
				NoMatch(bufferStr);
				return;
			}

			for (int t = 0; t < TierCount; t++) {
				_tierIndices[t].Clear();
				_tierInSegment[t].Clear();
			}
			string lowerBuffer = trimmed.ToLowerInvariant();

			for (int i = 0; i < itemCount; i++) {
				string name = nameByIndex(i);
				if (string.IsNullOrEmpty(name)) continue;
				int tier = MatchTier(name.ToLowerInvariant(), lowerBuffer, out int pos);
				if (tier >= 0) {
					_tierIndices[tier].Add(i);
					// Matches inside the name (before the first comma) rank ahead of matches inside the
					// appended metadata.
					int comma = name.IndexOf(',');
					int nameLen = comma >= 0 ? comma : name.Length;
					_tierInSegment[tier].Add(pos < nameLen ? 0 : 1);
				}
			}

			// Within a tier, entries stay in ITEM order (collected 0..n above) — no length re-ranking.
			// Merge: name (pre-comma) matches across all tiers before metadata (post-comma) matches.
			_workIndices.Clear();
			for (int inSeg = 0; inSeg <= 1; inSeg++)
				for (int t = 0; t < TierCount; t++)
					for (int i = 0; i < _tierIndices[t].Count; i++)
						if (_tierInSegment[t][i] == inSeg)
							_workIndices.Add(_tierIndices[t][i]);

			if (_workIndices.Count == 0) {
				// The last letter took the buffer past anything in the list: it is kept aside, the
				// search stays on its current hit, and further letters join it until a pause ends
				// the search or Backspace takes them off.
				if (_buffer.Length > 0) {
					_unmatched.Insert(0, _buffer[_buffer.Length - 1]);
					_buffer.Length--;
				}
				OnNoMatch?.Invoke(Typed);
			} else {
				var tempIndices = _resultIndices;
				_resultIndices = _workIndices;
				_workIndices = tempIndices;
				_resultCursor = 0;
				_isSearchActive = true;
				AnnounceCurrentResult();
			}
		}

		// Nothing matched: say so, then end the search. A failed search keeps no state: the arrows go
		// back to navigation and the next letter starts a new buffer instead of extending one that
		// can never match.
		private void NoMatch(string bufferStr) {
			Clear();
			OnNoMatch?.Invoke(bufferStr);
		}

		/// <summary>Step within the filtered results (wrapping). +1 next, -1 previous.</summary>
		public void NavigateResults(int direction) {
			if (_resultIndices.Count == 0) return;
			int count = _resultIndices.Count;
			_resultCursor = ((_resultCursor + direction) % count + count) % count;
			AnnounceCurrentResult();
		}

		public void JumpToFirstResult() {
			if (_resultIndices.Count == 0) return;
			_resultCursor = 0;
			AnnounceCurrentResult();
		}

		public void JumpToLastResult() {
			if (_resultIndices.Count == 0) return;
			_resultCursor = _resultIndices.Count - 1;
			AnnounceCurrentResult();
		}

		private void AnnounceCurrentResult() {
			if (_resultIndices.Count == 0) return;
			_announceResult?.Invoke(_resultIndices[_resultCursor]);
		}

		private static bool IsAllSameChar(string s) {
			char first = s[0];
			for (int i = 1; i < s.Length; i++)
				if (s[i] != first) return false;
			return true;
		}

		/// <summary>Match tier for a prefix against a name (both lowercase), or -1. 0 = start whole
		/// word, 1 = start prefix, 2 = mid whole word, 3 = mid word prefix, 4 = substring anywhere,
		/// 5 = space-delimited word-prefix abbreviation ("ga pi" in "gas pipe").</summary>
		internal static int MatchTier(string lowerName, string lowerPrefix, out int position) {
			position = -1;
			lowerName = TextUtil.RemoveDiacritics(lowerName);
			lowerPrefix = TextUtil.RemoveDiacritics(lowerPrefix);
			int prefixLen = lowerPrefix.Length;
			if (prefixLen > lowerName.Length) return -1;

			if (string.Compare(lowerName, 0, lowerPrefix, 0, prefixLen, System.StringComparison.Ordinal) == 0) {
				position = 0;
				bool wholeWord = lowerName.Length == prefixLen || lowerName[prefixLen] == ' ' || lowerName[prefixLen] == ',';
				return wholeWord ? 0 : 1;
			}

			for (int i = 1; i < lowerName.Length; i++) {
				char prev = lowerName[i - 1];
				if (prev != ' ' && prev != ',') continue;
				if (lowerName[i] == ' ') continue;
				if (lowerName.Length - i < prefixLen) break;
				if (string.Compare(lowerName, i, lowerPrefix, 0, prefixLen, System.StringComparison.Ordinal) == 0) {
					int afterMatch = i + prefixLen;
					bool wholeWord = afterMatch >= lowerName.Length || lowerName[afterMatch] == ' ' || lowerName[afterMatch] == ',';
					position = i;
					return wholeWord ? 2 : 3;
				}
			}

			int idx = lowerName.IndexOf(lowerPrefix, System.StringComparison.Ordinal);
			if (idx >= 0) {
				position = idx;
				return 4;
			}

			if (lowerPrefix.IndexOf(' ') >= 0) {
				int abbrevPos = MatchWordPrefixTokens(lowerName, lowerPrefix);
				if (abbrevPos >= 0) {
					position = abbrevPos;
					return 5;
				}
			}

			return -1;
		}

		// Position of the first matched word if every space-delimited token in the prefix is a prefix
		// of a distinct word in the name, consumed in order, all within one comma-delimited segment.
		private static int MatchWordPrefixTokens(string lowerName, string lowerPrefix) {
			string[] rawTokens = lowerPrefix.Split(' ');
			int tokenCount = 0;
			for (int t = 0; t < rawTokens.Length; t++)
				if (rawTokens[t].Length > 0) rawTokens[tokenCount++] = rawTokens[t];
			if (tokenCount == 0) return -1;

			int tokenIdx = 0;
			int firstPos = -1;
			int i = 0;
			while (i < lowerName.Length) {
				char c = lowerName[i];
				if (c == ',') {
					tokenIdx = 0;
					firstPos = -1;
					i++;
					continue;
				}
				if (c == ' ') { i++; continue; }

				if (tokenIdx < tokenCount) {
					string token = rawTokens[tokenIdx];
					bool fits = i + token.Length <= lowerName.Length
						&& string.Compare(lowerName, i, token, 0, token.Length, System.StringComparison.Ordinal) == 0;
					if (fits) {
						if (tokenIdx == 0) firstPos = i;
						tokenIdx++;
						if (tokenIdx == tokenCount) return firstPos;
						i += token.Length;
					}
				}
				while (i < lowerName.Length && lowerName[i] != ' ' && lowerName[i] != ',') i++;
			}

			return -1;
		}
	}
}
