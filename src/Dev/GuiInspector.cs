#if DEBUG
using System;
using System.Collections.Generic;
using System.Text;
using Eremite;
using Eremite.View.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// The raw dump of the game's live UI: every shown canvas, as an indented tree of the objects
	/// that carry text or a control. It needs no knowledge of any screen, so it works on screens
	/// the mod does not cover yet. Query: path=NAME limits the dump to objects whose path contains
	/// NAME; all=1 includes inactive objects; depth=N caps the depth.
	/// </summary>
	public static class GuiInspector {
		public static string Dump(string query) {
			string path = null;
			bool all = false;
			int maxDepth = 40;
			foreach (string kv in (query ?? "").Split('&')) {
				if (kv.StartsWith("path=")) path = Uri.UnescapeDataString(kv.Substring(5));
				else if (kv == "all=1") all = true;
				else if (kv.StartsWith("depth=")) int.TryParse(kv.Substring(6), out maxDepth);
			}

			var sb = new StringBuilder();
			var canvases = new List<Canvas>(UnityEngine.Object.FindObjectsOfType<Canvas>(all));
			canvases.Sort((a, b) => a.sortingOrder.CompareTo(b.sortingOrder));
			foreach (var canvas in canvases) {
				if (!canvas.isRootCanvas) continue;
				if (!all && !canvas.gameObject.activeInHierarchy) continue;
				var lines = new List<string>();
				Walk(canvas.transform, 1, maxDepth, all, path, canvas.name, lines);
				if (lines.Count == 0) continue;
				sb.Append("canvas ").Append(canvas.name).Append(" (order ").Append(canvas.sortingOrder).Append(")\n");
				foreach (var line in lines) sb.Append(line).Append('\n');
			}
			return sb.Length == 0 ? "(no UI matched)\n" : sb.ToString();
		}

		private static bool Walk(Transform t, int depth, int maxDepth, bool all, string filter, string path, List<string> lines) {
			bool any = false;
			foreach (Transform child in t) {
				if (!all && !child.gameObject.activeInHierarchy) continue;
				string childPath = path + "/" + child.name;
				string own = Describe(child);
				bool matches = filter == null || childPath.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
				int at = lines.Count;
				bool below = depth < maxDepth && Walk(child, depth + 1, maxDepth, all, filter, childPath, lines);
				if ((own != null && matches) || below) {
					lines.Insert(at, new string(' ', depth * 2) + child.name + (own != null && matches ? ": " + own : ""));
					any = true;
				}
			}
			return any;
		}

		private static string Describe(Transform t) {
			var parts = new List<string>();
			var views = new List<string>();
			var canvasGroup = t.GetComponent<CanvasGroup>();
			if (canvasGroup != null && (canvasGroup.alpha <= 0f || !canvasGroup.interactable))
				parts.Add("group alpha " + canvasGroup.alpha.ToString("0.##") + (canvasGroup.interactable ? "" : " not interactable"));
			foreach (var c in t.GetComponents<Component>()) {
				switch (c) {
					case ButtonAdv adv: parts.Add("ButtonAdv" + (adv.CanInteract ? "" : " (refuses)") + Flags(adv)); break;
					case MultiButton multi: parts.Add("MultiButton left " + multi.ClickCallbacks + " right " + multi.RightClickCallbacks + Flags(multi)); break;
					case Button button: parts.Add("Button" + Flags(button)); break;
					case Toggle toggle: parts.Add("Toggle " + (toggle.isOn ? "on" : "off") + Flags(toggle)); break;
					case Slider slider: parts.Add("Slider " + slider.value + " of " + slider.minValue + ".." + slider.maxValue + Flags(slider)); break;
					case TMP_Dropdown dropdown: parts.Add("Dropdown " + dropdown.value + Flags(dropdown)); break;
					case TMP_InputField input: parts.Add("InputField \"" + input.text + "\"" + Flags(input)); break;
					case TMP_Text text: if (!string.IsNullOrWhiteSpace(text.text)) parts.Add("\"" + text.text.Replace("\n", " / ") + "\""); break;
					case Text legacy: if (!string.IsNullOrWhiteSpace(legacy.text)) parts.Add("\"" + legacy.text.Replace("\n", " / ") + "\""); break;
					default:
						// The game's own view classes: name them, so a reader knows which class to open.
						if (c != null && c.GetType().Namespace != null && c.GetType().Namespace.StartsWith("Eremite"))
							views.Add(c.GetType().Name);
						break;
				}
			}
			if (views.Count > 0) parts.Add("[" + string.Join(" ", views) + "]");
			return parts.Count == 0 ? null : string.Join(", ", parts);
		}

		private static string Flags(Selectable s) => s.IsInteractable() ? "" : " (disabled)";
	}
}
#endif
