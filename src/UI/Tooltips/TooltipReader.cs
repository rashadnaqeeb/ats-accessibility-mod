using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>
	/// From a live game control to what its tooltip shows, without the mouse.
	///
	/// The game shows a tooltip when the pointer enters an object that carries a trigger: a
	/// generic one (SimpleTooltipTrigger, GoodTooltipTrigger...) or a slot that shows the model it
	/// displays (GoodSlot, EffectSlot, BuildingSlot...). Two ways to read one, tried in this order
	/// on each object:
	///
	/// 1. At rest. A trigger or slot the mod knows (<see cref="TooltipSources"/>) is asked for
	///    what it holds: a model, which then has its own renderer and reads live, or the texts a
	///    plain tooltip would get.
	/// 2. Driven. Any other trigger is sent the pointer-enter the mouse would send, the tooltip
	///    the game then shows is read, and the pointer-exit follows at once. The game builds
	///    those texts for the moment of showing, so they are read once and not again.
	///
	/// The objects tried: the control itself; if it has no tooltip, every trigger below it (a row
	/// that holds several slots reads them all); then the text that names it; then the nearest trigger above it,
	/// since a control often sits inside the slot that owns the tooltip.
	/// </summary>
	public static class TooltipReader {
		// How far above a control its slot may be, and how many parts a row may contribute.
		private const int MaxAncestors = 4;
		private const int MaxParts = 12;

		/// <summary>The thing <see cref="Details.Open(object)"/> should open for this control, or
		/// null when it has no tooltip.</summary>
		public static object Read(Component control) {
			if (control == null) return null;
			var target = control.gameObject;
			if (!target.activeInHierarchy) return null;
			try {
				var session = new Session();
				object own = session.On(target);
				if (own != null) return own;

				var parts = new List<object>();
				foreach (Transform child in target.transform) session.Below(child, parts);
				if (parts.Count == 1) return parts[0];
				if (parts.Count > 1) return Combine(parts);

				// An option's explanation is on the text that names it, beside the control.
				var label = Controls.ControlLabels.TextOf(control);
				object named = label != null ? session.On(label.gameObject) : null;
				if (named != null) return named;

				Transform above = target.transform.parent;
				for (int i = 0; i < MaxAncestors && above != null; i++, above = above.parent) {
					object found = session.On(above.gameObject);
					if (found != null) return found;
					if (above.GetComponent<Canvas>() != null) break;
				}
				return null;
			} catch (Exception e) {
				Main.Log?.Error("[tooltip] reading " + target.name + " threw: " + e);
				return null;
			}
		}

		/// <summary>The name a control's tooltip gives it, read at rest only (no tooltip is shown),
		/// so it is cheap enough for a label: the header of a plain tooltip, or the name of the
		/// model a slot holds. Null when the control has no trigger the mod knows.</summary>
		public static string NameOf(Component control) {
			if (control == null) return null;
			try {
				object held = TooltipSources.AtRest(control.gameObject);
				if (held == null) {
					foreach (var behaviour in control.GetComponentsInChildren<MonoBehaviour>(false)) {
						held = TooltipSources.AtRest(behaviour);
						if (held != null) break;
					}
				}
				return held == null ? null : Details.NameOf(held);
			} catch (Exception e) {
				Main.Log?.Error("[tooltip] naming " + control.name + " threw: " + e);
				return null;
			}
		}

		/// <summary>The tooltip of a control when it is one plain paragraph, read at rest like
		/// <see cref="NameOf"/>: on the control itself, on the text that names it, on something
		/// inside it, or on its row. Null for a longer one, for one about a thing with a page of its own, and for
		/// one that only repeats <paramref name="name"/>.</summary>
		public static string DescriptionOf(Component control, string name) {
			if (control == null) return null;
			object held = TooltipSources.AtRest(control.gameObject);
			if (held == null) {
				var label = Controls.ControlLabels.TextOf(control);
				if (label != null) held = TooltipSources.AtRest(label.gameObject);
			}
			if (held == null)
				foreach (var behaviour in control.GetComponentsInChildren<MonoBehaviour>(false)) {
					object inside = TooltipSources.AtRest(behaviour);
					if (inside == null) continue;
					// Several slots inside (the species of a caravan): each is about its own slot, and
					// none about the control.
					if (held != null && Details.NameOf(inside) != Details.NameOf(held)) return null;
					held = held ?? inside;
				}
			// Or on its row, when the row is this control's alone.
			var row = control.transform.parent;
			if (held == null && row != null && control is Selectable && row.GetComponentsInChildren<Selectable>(false).Length == 1)
				held = TooltipSources.AtRest(row.gameObject);
			if (!(held is PlainDetails text) || text.Lines.Count > 0) return null;
			string only = OneParagraph(text.Body);
			if (only == null || string.Equals(only, TextUtil.StripRichText(name), StringComparison.OrdinalIgnoreCase)) return null;
			// A button's name with the game's own key for it ("Orders [T]").
			if (only.EndsWith("]", StringComparison.Ordinal)) return null;
			// The same key in front of the sentence ("[M] Can be moved for free.").
			int key = only.StartsWith("[", StringComparison.Ordinal) ? only.IndexOf(']') : -1;
			return InputHints.Rewrite(only.Substring(key + 1).TrimStart());
		}

		/// <summary>A text that is one paragraph, cleaned. Null for a longer one, and for none.</summary>
		public static string OneParagraph(string body) {
			string only = null;
			foreach (string paragraph in TextUtil.Paragraphs(body)) {
				if (only != null) return null;
				only = TextUtil.StripRichText(paragraph);
			}
			return GameData.IsMissing(only) ? null : only;
		}

		// Several triggers under one control: things with a page of their own become links, plain
		// texts are written out.
		private static object Combine(List<object> parts) {
			var all = new PlainDetails();
			foreach (object part in parts) {
				if (part is PlainDetails text) {
					if (!Empty(text.Header)) all.Lines.Add(new DetailLine { Text = text.Header, Heading = true });
					foreach (string paragraph in TextUtil.Paragraphs(text.Body)) all.Lines.Add(new DetailLine { Text = paragraph });
					all.Lines.AddRange(text.Lines);
				} else {
					var line = new DetailLine { Text = Details.NameOf(part) };
					line.Links.Add(new DetailLink(part));
					all.Lines.Add(line);
				}
			}
			return all;
		}

		private static bool Empty(string text) => GameData.IsBlank(text);

		/// <summary>One read. It finds the game's tooltip objects once, however many triggers it
		/// drives.</summary>
		private sealed class Session {
			private List<Component> _tooltips;

			/// <summary>What the object's own triggers show, at rest or driven. Null when it has
			/// none.</summary>
			public object On(GameObject target) {
				object held = TooltipSources.AtRest(target);
				if (held != null) return held;
				return Drive(target);
			}

			/// <summary>Every trigger at or below a transform, in hierarchy order. A subtree that
			/// gave a part is not searched further.</summary>
			public void Below(Transform at, List<object> parts) {
				if (parts.Count >= MaxParts || !at.gameObject.activeSelf) return;
				object part = On(at.gameObject);
				if (part != null) {
					parts.Add(part);
					return;
				}
				foreach (Transform child in at) Below(child, parts);
			}

			private object Drive(GameObject target) {
				var enters = Handlers(target);
				if (enters.Count == 0) return null;
				var eventSystem = EventSystem.current;
				if (eventSystem == null) return null;

				var tooltips = Tooltips();
				var before = new Dictionary<Component, Transform>();
				foreach (var tooltip in tooltips)
					if (tooltip != null && tooltip.gameObject.activeInHierarchy) before[tooltip] = TargetOf(tooltip);

				var pointer = new PointerEventData(eventSystem) {
					position = ScreenCentre(target),
					pointerEnter = target,
					pointerCurrentRaycast = new RaycastResult { gameObject = target },
				};
				foreach (var handler in enters) {
					try {
						handler.OnPointerEnter(pointer);
					} catch (Exception e) {
						// A trigger whose tooltip is not in this scene throws: it has nothing to show.
						Main.Log?.Log("[tooltip] " + handler.GetType().Name + " on " + target.name + " refused the pointer: " + e.Message);
					}
				}

				object read = null;
				var shown = new List<Component>();
				foreach (var tooltip in tooltips) {
					if (tooltip == null || !tooltip.gameObject.activeInHierarchy) continue;
					if (before.TryGetValue(tooltip, out Transform was) && was == TargetOf(tooltip)) continue;
					shown.Add(tooltip);
				}
				// Nothing new came up: the tooltip may be up already, for this same object, because
				// the mouse pointer rests on it.
				if (shown.Count == 0)
					foreach (var tooltip in tooltips) {
						if (tooltip == null || !tooltip.gameObject.activeInHierarchy) continue;
						Transform at = TargetOf(tooltip);
						if (at != null && (at == target.transform || at.IsChildOf(target.transform))) shown.Add(tooltip);
					}
				try {
					read = ReadShown(shown);
				} catch (Exception e) {
					Main.Log?.Error("[tooltip] reading the tooltip of " + target.name + " threw: " + e);
				}

				foreach (var handler in enters) {
					if (!(handler is IPointerExitHandler exit)) continue;
					try {
						exit.OnPointerExit(pointer);
					} catch (Exception e) {
						Main.Log?.Log("[tooltip] " + handler.GetType().Name + " on " + target.name + " exit: " + e.Message);
					}
				}
				// A tooltip this read brought up does not outlive it, whatever the trigger's exit did.
				foreach (var tooltip in shown) {
					if (tooltip == null || !tooltip.gameObject.activeSelf || before.ContainsKey(tooltip)) continue;
					if (tooltip is Tooltip flat) flat.ForceHide();
					else if (tooltip is WorldTooltip world) world.ForceHide();
				}
				// The exit took down the tooltip shown for the focus too, if this was it.
				Controls.FocusShow.Again();
				return read;
			}

			private static object ReadShown(List<Component> shown) {
				if (shown.Count == 0) return null;
				var parts = new List<object>();
				foreach (var tooltip in shown) {
					// A tooltip nested in another that came up is read as part of it.
					if (InsideAnother(tooltip, shown)) continue;
					// Some tooltips fill their texts when the show animation starts; that is now.
					if (tooltip is Tooltip flat) flat.OnShow();
					else if (tooltip is WorldTooltip world) world.OnShow();
					object typed = TooltipSources.Shown(tooltip);
					object part = typed ?? TooltipScraper.Read(tooltip.transform);
					if (part != null) parts.Add(part);
				}
				if (parts.Count == 0) return null;
				return parts.Count == 1 ? parts[0] : Combine(parts);
			}

			private static bool InsideAnother(Component tooltip, List<Component> shown) {
				foreach (var other in shown)
					if (other != tooltip && tooltip.transform.IsChildOf(other.transform)) return true;
				return false;
			}

			// The game's tooltip objects: every Tooltip and WorldTooltip in the scene, shown or not,
			// and the one tooltip the game built on neither.
			private List<Component> Tooltips() {
				if (_tooltips != null) return _tooltips;
				_tooltips = new List<Component>();
				foreach (var tooltip in Resources.FindObjectsOfTypeAll<Tooltip>())
					if (tooltip.gameObject.scene.IsValid()) _tooltips.Add(tooltip);
				foreach (var tooltip in Resources.FindObjectsOfTypeAll<WorldTooltip>())
					if (tooltip.gameObject.scene.IsValid()) _tooltips.Add(tooltip);
				// A tooltip in all but its base class: the list of a species' other resolve effects.
				foreach (var tooltip in Resources.FindObjectsOfTypeAll<Eremite.Characters.UI.ResolveOtherEffectsTooltip>())
					if (tooltip.gameObject.scene.IsValid()) _tooltips.Add(tooltip);
				return _tooltips;
			}

			private static Transform TargetOf(Component tooltip) {
				if (tooltip is Tooltip flat) return flat.target;
				if (tooltip is WorldTooltip world) return world.target;
				return null;
			}

			// The pointer-enter handlers that may show a tooltip. Unity's own controls only change
			// their highlight, and the game's sound and animation components only react to the
			// mouse: none of those is sent the pointer.
			private static List<IPointerEnterHandler> Handlers(GameObject target) {
				var handlers = new List<IPointerEnterHandler>();
				foreach (var handler in target.GetComponents<IPointerEnterHandler>()) {
					if (handler is Behaviour behaviour && !behaviour.isActiveAndEnabled) continue;
					if (TooltipSources.NeverATooltip(handler)) continue;
					handlers.Add(handler);
				}
				return handlers;
			}

			private static Vector2 ScreenCentre(GameObject target) {
				var rect = target.transform as RectTransform;
				if (rect == null) return Vector2.zero;
				var canvas = target.GetComponentInParent<Canvas>();
				Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
				return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
			}
		}
	}

	/// <summary>
	/// Reads a tooltip the game is showing as lines. A tooltip is texts and slots laid out in
	/// rows; a sighted player reads it row by row. So texts that sit side by side become one line
	/// ("Homeless: 3"), lines run top to bottom (or, while the tooltip has not settled, in the
	/// order it holds its texts), and a slot that shows a model (a good with its amount, an
	/// effect) is read as that model's name and links to it.
	/// </summary>
	public static class TooltipScraper {
		private sealed class Piece {
			public string Text;
			public object Link;
			public float Top, Bottom, Left, Right;
			public int Order;
		}

		public static PlainDetails Read(Transform root) {
			var pieces = new List<Piece>();
			// The show animation starts a tooltip at scale zero, which would put every text at
			// one point. The tooltip is hidden again right after this read.
			Vector3 scale = root.localScale;
			root.localScale = Vector3.one;
			try {
				Canvas.ForceUpdateCanvases();
				if (root is RectTransform rect) LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
				Collect(root, pieces, isRoot: true);
			} finally {
				root.localScale = scale;
			}
			if (pieces.Count == 0) return null;

			var details = new PlainDetails();
			DetailLine open = null; // a line that ends in a colon waits for what it labels
			foreach (var row in Rows(pieces)) {
				string text = Join(row);
				DetailLine line;
				if (open != null) {
					line = open;
					line.Text = line.Text.TrimEnd() + " " + text;
				} else {
					line = new DetailLine { Text = text };
					details.Lines.Add(line);
				}
				foreach (var piece in row)
					if (piece.Link != null) line.Links.Add(new DetailLink(piece.Link));
				open = TextUtil.StripRichText(text).EndsWith(":") ? line : null;
			}
			// The first row is the tooltip's header, unless it is a slot: that stays a line, with
			// its link.
			if (details.Lines[0].Links.Count == 0) {
				details.Header = details.Lines[0].Text;
				details.Lines.RemoveAt(0);
			}
			return details;
		}

		private static void Collect(Transform at, List<Piece> pieces, bool isRoot = false) {
			if (!at.gameObject.activeSelf) return;
			if (!isRoot) {
				object held = TooltipSources.AtRest(at.gameObject);
				if (held != null && !(held is PlainDetails)) {
					string name = Details.NameOf(held);
					if (!string.IsNullOrWhiteSpace(name)) {
						Add(pieces, at, name, held);
						return;
					}
				}
			}
			var text = at.GetComponent<TMP_Text>();
			if (text != null && text.enabled && !GameData.IsBlank(text.text)) {
				// Where the words are drawn, not the text box: a box is often larger than its words
				// and overlaps its neighbours.
				text.ForceMeshUpdate();
				Bounds drawn = text.textBounds;
				if (drawn.size.y > 0f) Add(pieces, at, text.text, null, at.TransformPoint(drawn.min), at.TransformPoint(drawn.max));
				else Add(pieces, at, text.text, null);
			}
			foreach (Transform child in at) Collect(child, pieces);
		}

		private static readonly Vector3[] Corners = new Vector3[4];

		private static void Add(List<Piece> pieces, Transform at, string text, object link) {
			if (at is RectTransform rect) {
				rect.GetWorldCorners(Corners); // bottom left, top left, top right, bottom right
				Add(pieces, at, text, link, Corners[0], Corners[2]);
			} else {
				Add(pieces, at, text, link, Vector3.zero, Vector3.zero);
			}
		}

		private static void Add(List<Piece> pieces, Transform at, string text, object link, Vector3 bottomLeft, Vector3 topRight) {
			pieces.Add(new Piece {
				Text = text, Link = link, Order = pieces.Count,
				Bottom = Mathf.Min(bottomLeft.y, topRight.y), Top = Mathf.Max(bottomLeft.y, topRight.y),
				Left = Mathf.Min(bottomLeft.x, topRight.x), Right = Mathf.Max(bottomLeft.x, topRight.x),
			});
		}

		// Rows are read top to bottom when the tooltip's layout can be trusted, and otherwise in
		// the order the tooltip holds its texts, which is the order its designer laid them out.
		// A tooltip that has just come up has often not placed its blocks yet (the game's own
		// sizers run a frame later); the sign of that is drawn texts lying on top of each other,
		// which a settled layout never has. Either way two pieces share a line when they sit side
		// by side: they overlap vertically by at least half the height of the shorter one and do
		// not overlap horizontally.
		private static List<List<Piece>> Rows(List<Piece> pieces) {
			var ordered = new List<Piece>(pieces);
			if (Settled(pieces))
				ordered.Sort((a, b) => {
					int byTop = b.Top.CompareTo(a.Top);
					return byTop != 0 ? byTop : a.Order.CompareTo(b.Order);
				});

			var rows = new List<List<Piece>>();
			foreach (var piece in ordered) {
				List<Piece> row = rows.Count > 0 ? rows[rows.Count - 1] : null;
				if (row != null && Beside(row, piece)) row.Add(piece);
				else rows.Add(new List<Piece> { piece });
			}
			foreach (var row in rows)
				row.Sort((a, b) => {
					int byLeft = a.Left.CompareTo(b.Left);
					return byLeft != 0 ? byLeft : a.Order.CompareTo(b.Order);
				});
			return rows;
		}

		// Every piece has a size and no two lie on top of each other.
		private static bool Settled(List<Piece> pieces) {
			for (int i = 0; i < pieces.Count; i++) {
				var a = pieces[i];
				if (a.Top - a.Bottom <= 0.001f || a.Right - a.Left <= 0.001f) return false;
				for (int j = i + 1; j < pieces.Count; j++) {
					var b = pieces[j];
					float down = Mathf.Min(a.Top, b.Top) - Mathf.Max(a.Bottom, b.Bottom);
					float across = Mathf.Min(a.Right, b.Right) - Mathf.Max(a.Left, b.Left);
					float shorter = Mathf.Min(a.Top - a.Bottom, b.Top - b.Bottom);
					if (across > 0.001f && down > shorter * 0.5f) return false;
				}
			}
			return true;
		}

		private static bool Beside(List<Piece> row, Piece next) {
			foreach (var piece in row) {
				float overlap = Mathf.Min(piece.Top, next.Top) - Mathf.Max(piece.Bottom, next.Bottom);
				float shorter = Mathf.Min(piece.Top - piece.Bottom, next.Top - next.Bottom);
				if (shorter <= 0f || overlap < shorter * 0.5f) return false;
				float across = Mathf.Min(piece.Right, next.Right) - Mathf.Max(piece.Left, next.Left);
				if (across > 0.001f) return false;
			}
			return true;
		}

		private static string Join(List<Piece> row) {
			var line = new System.Text.StringBuilder();
			foreach (var piece in row) {
				if (line.Length > 0) {
					char last = line[line.Length - 1];
					line.Append(last == ':' ? " " : ", ");
				}
				line.Append(piece.Text.Trim());
			}
			return line.ToString();
		}
	}
}
