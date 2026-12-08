using System.Collections.Generic;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Model;
using Eremite.View.HUD;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.UI.Controls {
	/// <summary>
	/// The words for the pieces the game's views are built from, read from the live piece at the
	/// moment of speaking: several parts joined as a spoken list, the texts under an object, a good
	/// slot with its amount, an effect slot. A screen composes a line from these instead of gluing
	/// text itself.
	/// </summary>
	public static class Spoken {
		/// <summary>The parts that have something to say, joined as a spoken list. Null when none has.</summary>
		public static string Join(IEnumerable<string> parts) {
			var said = new List<string>();
			if (parts != null)
				foreach (string part in parts)
					if (!string.IsNullOrWhiteSpace(part)) said.Add(part.Trim());
			return said.Count == 0 ? null : string.Join(", ", said);
		}

		/// <summary>The same for parts listed in place.</summary>
		public static string Join(params string[] parts) => Join((IEnumerable<string>)parts);

		/// <summary>Every shown, non-empty text under an object, joined.</summary>
		public static string Texts(Component root) {
			if (root == null) return null;
			var parts = new List<string>();
			foreach (var text in root.GetComponentsInChildren<TMP_Text>(false))
				if (GraphBuilderControls.Shown(text)) parts.Add(text.text);
			return Join(parts);
		}

		/// <summary>"10 Planks": the good a slot shows, with the amount on its counter (a price of
		/// nothing reads "0 Amber", as the slot shows it). Null for an empty slot.</summary>
		public static string Good(GoodSlot slot) {
			if (slot == null) return null;
			var good = slot.good;
			if (good.IsNone()) return null;
			return GameData.Amount(good.amount, MB.Settings.GetGood(good.name).displayName.Text);
		}

		/// <summary>"2 alternatives": how many goods a slot offers besides those its line names. Null
		/// for none.</summary>
		public static string Alternatives(int others)
			=> others > 0 ? Localization.Plurals.Text("buildingscivic.goods.alternatives", others, new { count = others }) : null;

		/// <summary>A good's own name, without an amount. (<c>Details.NameOf(good)</c> includes the
		/// amount.) Null for no good, or one the game has no name for.</summary>
		public static string GoodName(Good good) {
			var model = good.IsNone() ? null : MB.Settings.GetGood(good.name);
			return model == null || GameData.IsMissing(model.displayName.Text) ? null : model.displayName.Text;
		}

		/// <summary>"3 Planks" for a good and its amount.</summary>
		public static string Good(Good good) => good.IsNone() ? null : GameData.Amount(good.amount, GoodName(good));

		/// <summary>The goods of the shown slots: "10 Planks, 5 Berries".</summary>
		public static string Goods(IEnumerable<GoodSlot> slots) {
			var parts = new List<string>();
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot)) parts.Add(Good(slot));
			return Join(parts);
		}

		/// <summary>An effect as a slot shows it: its name and the amount written on its icon
		/// ("Box of Tools: 6"), in the words of the effect's own page.</summary>
		public static string Effect(EffectModel model) => model == null ? null : OrderRenderer.RewardLine(model);

		/// <summary>The effects of the shown slots, as a spoken list.</summary>
		public static string Effects(IEnumerable<EffectSlot> slots) {
			var parts = new List<string>();
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot)) parts.Add(Effect(slot.model));
			return Join(parts);
		}
	}
}
