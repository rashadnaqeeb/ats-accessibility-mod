using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Model;
using Eremite.View.HUD;
using UnityEngine;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// The HUD's fifth stop: what is in storage. A tree with one group for each category button
	/// the goods HUD shows (the tracked goods first, as there), reading the category's total and
	/// its trend. Right opens a group into the goods the game lists under the category, each with
	/// its amount and trend. Typing a name finds a good in any category, closed ones too.
	///
	/// A trend is the game's own: the arrow its marker shows for a category, and for a good the
	/// same sum the good's marker does (the amount now against the average of the last minutes).
	///
	/// Enter on a good is the click on its slot in the HUD, which opens the recipes window on that
	/// good. The HUD has slots only for the category it has open, so Enter first clicks the
	/// category's button when another one is open.
	/// </summary>
	internal static class GoodsStop {
		public const string Key = "goods";

		public static void Build(GraphBuilder b) {
			var hud = HudViews.Get<GoodsHUD>();
			if (hud == null || !GraphBuilderControls.Shown(hud)) return;
			b.PushContext(Loc.T("settlement.goods.name"));
			foreach (GoodsCategoryHUDSlot slot in hud.categoriesSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				ControlId id = ControlNodes.Id(slot);
				b.BeginGroup(id, Category(slot));
				if (b.IsExpanded(id))
					foreach (string name in slot.GetGoodsToShow()) {
						GoodModel good = MB.Settings.GetGood(name);
						if (good == null) continue;
						b.AddItem(ControlId.Referenced(good, "settlement:goods:" + slot.GetInstanceID() + ":" + name), Good(hud, slot, good));
					}
				b.EndGroup();
			}
			b.PopContext();
		}

		private static NodeVtable Category(GoodsCategoryHUDSlot slot) {
			GoodsCategoryTrendMarker marker = slot.trendMarker;
			var node = GraphNodes.Group(() => marker.GetDisplayName(), searchInside: true);
			node.WithValue(() => slot.SumTrackedGoods().ToString(), live: false);
			// The arrow the marker shows now.
			node.With(new NodeAnnouncement(() => !marker.icon.enabled ? null
				: marker.icon.sprite == marker.riseSprite ? Loc.T("settlement.goods.rising")
				: marker.icon.sprite == marker.dropSprite ? Loc.T("settlement.goods.falling")
				: null));
			// The flame the HUD puts on the fuel category while the hearth burns a sacrifice.
			var hud = HudViews.Get<GoodsHUD>();
			var sacrifice = hud != null ? hud.heartSacrificeMarker : null;
			if (sacrifice != null && slot.IsMatchingCategory(sacrifice.fuelCategory))
				node.With(new NodeAnnouncement(() => sacrifice.content.activeSelf ? GameData.Text("GameUI_GoodsHUD_Sacrifice_TooltipDesc") : null));
			return node.WithText(() => marker.GetDisplayName(), () => marker.GetTooltipDesc());
		}

		private static NodeVtable Good(GoodsHUD hud, GoodsCategoryHUDSlot category, GoodModel good) {
			var node = GraphNodes.Button(() => good.displayName.Text, () => Open(hud, category, good));
			node.WithValue(() => GameMB.StorageService.GetAmount(good.Name).ToString(), live: false);
			node.With(new NodeAnnouncement(() => Trend(good, category.trendMarker)));
			// The mark the good's slot carries while the player keeps some of it back in storage.
			node.With(new NodeAnnouncement(() => GameMB.StoragePrefsService.IsLimitActive(good.Name) ? Loc.T("settlement.goods.limit") : null));
			node.OnDetails = Details.Of(good);
			return node;
		}

		/// <summary>Whether a good is rising or falling, as the goods HUD marks it; null for neither.
		/// For other screens that list goods (the trends window).</summary>
		internal static string TrendOf(GoodModel good) {
			var hud = HudViews.Get<GoodsHUD>();
			if (hud == null) return null;
			foreach (GoodsCategoryHUDSlot slot in hud.categoriesSlots)
				if (slot != null && slot.trendMarker != null) return Trend(good, slot.trendMarker);
			return null;
		}

		// GoodTrendMarker.GetTrendIcon, for a good whose slot the HUD may not be showing. The three
		// settings are the marker's own; a good's marker and its category's are set alike.
		private static string Trend(GoodModel good, GoodsCategoryTrendMarker settings) {
			if (GameMB.GameTimeService.Time < settings.minSecToShow) return null;
			int now = GameMB.TrendsService.GetGoodAmount(good.Name);
			int average = GameMB.TrendsService.GetGoodAverageAmount(good.Name, settings.periodAverageTime);
			if (Mathf.Abs(now - average) < settings.minDiffrenceForTrend) return null;
			return Loc.T(now <= average ? "settlement.goods.falling" : "settlement.goods.rising");
		}

		private static GoodsHUDSlot SlotOf(GoodsHUD hud, GoodModel good) {
			foreach (GoodsHUDSlot slot in hud.goodsSlots)
				if (slot != null && slot.model == good && GraphBuilderControls.Shown(slot)) return slot;
			return null;
		}

		private static void Open(GoodsHUD hud, GoodsCategoryHUDSlot category, GoodModel good) {
			GoodsHUDSlot shown = hud.current == category ? SlotOf(hud, good) : null;
			if (shown != null) {
				if (!Press.Left(shown.button)) ControlNodes.Refuse();
				return;
			}
			// Another category is open in the HUD, or none: open this one, as the player would,
			// and click the good's slot once the HUD has it.
			if (hud.current != category && !Press.Left(category.button)) {
				ControlNodes.Refuse();
				return;
			}
			HudPress.WhenShown(hud, () => hud.current == category ? Button(SlotOf(hud, good)) : null);
		}

		private static Component Button(GoodsHUDSlot slot) => slot != null ? slot.button : null;
	}
}
