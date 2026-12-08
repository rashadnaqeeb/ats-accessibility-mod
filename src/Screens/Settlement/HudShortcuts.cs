using System;
using ATSAccessibility.Input;
using ATSAccessibility.Map;
using ATSAccessibility.Map.Tools;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using Eremite.View.HUD;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// Straight from the map into a part of the HUD, the old mod's Shift and letter keys:
	/// Shift+S the status stop, Shift+M its lists of what is in force (forest mysteries, the land,
	/// effects, cornerstones and perks), Shift+V and Shift+W the species (resolve, free workers),
	/// Shift+G the goods in storage.
	/// Shift+O and Shift+T press the HUD's own Orders and Trends buttons.
	/// </summary>
	internal static class HudShortcuts {
		public static void RegisterInput() {
			Register("status", "settlement.bind.go.status", Key.S, () => Navigation.FocusStop(StatusStop.Key));
			Register("modifiers", "settlement.bind.go.modifiers", Key.M, () => {
				var first = StatusStop.FirstList();
				if (first == null) ControlNodes.Refuse();
				else Navigation.FocusNode(first);
			});
			Register("species", "settlement.bind.go.species", Key.V, Species);
			Register("workers", "settlement.bind.go.workers", Key.W, Species);
			Register("goods", "settlement.bind.go.goods", Key.G, () => {
				var hud = HudViews.Get<GoodsHUD>();
				if (hud == null || !GraphBuilderControls.Shown(hud)) ControlNodes.Refuse();
				else Navigation.FocusStop(GoodsStop.Key);
			});
			Register("orders", "settlement.bind.go.orders", Key.O, () => {
				var window = HudViews.Control<OrdersPopupButton>();
				Open(window != null ? window.button : null);
			});
			Register("trends", "settlement.bind.go.trends", Key.T, () => {
				var window = HudViews.Control<TrendsPopupButton>();
				Open(window != null ? window.button : null);
			});
		}

		private static void Register(string name, string labelKey, Key key, Action go)
			=> SettlementMap.Keys.Register("settlement.go." + name, labelKey, () => {
				if (!SettlementMap.Loaded) return;
				// What the focus lands on is spoken queued: the key cuts off what came before it.
				Tts.Stop();
				TypedText.SpendKey(); // its letter must not start a search where the focus lands
				go();
			}).AddBinding(key, shift: true);

		private static void Species() {
			var hud = HudViews.Get<RacesHUD>();
			if (hud == null || !GraphBuilderControls.Shown(hud)) ControlNodes.Refuse();
			else Navigation.FocusStop(SpeciesStop.Key);
		}

		// The player's Shift is part of the key, not of the click.
		private static void Open(Component button) {
			bool pressed = false;
			if (GraphBuilderControls.Shown(button)) HeldModifiers.WithoutMore(() => pressed = Press.Left(button));
			if (!pressed) ControlNodes.Refuse();
		}
	}
}
