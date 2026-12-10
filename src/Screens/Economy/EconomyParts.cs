using System;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using Eremite;
using Eremite.Buildings.UI;
using Eremite.Model;
using Eremite.View.Popups;
using UnityEngine;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>What the economy windows share.</summary>
	internal static class EconomyParts {
		/// <summary>The "move this building" button of the trading post, black market and altar
		/// windows. It is a picture; the game's tooltip for it (Space) says what moving costs.</summary>
		public static void Move(this GraphBuilder b, BuildingMoveButton move) {
			if (move == null || !GraphBuilderControls.Shown(move)) return;
			b.Button(move.button, () => Loc.T("economy.building.move")).WithMoveRefusal(move);
		}

		/// <summary>Make a node over a building's move button say why a move is refused. The game
		/// answers a move the village cannot pay for with its failed sound only; the button's own
		/// tooltip has the words ("Can't afford to move").</summary>
		public static NodeVtable WithMoveRefusal(this NodeVtable node, BuildingMoveButton move) {
			var press = node.OnActivate;
			if (press == null) return node;
			node.OnActivate = () => {
				bool refused = move.CantAffordToMove();
				press();
				if (refused) ControlNodes.Refuse(move.GetMovingButtonDescSufix);
			};
			return node;
		}

		/// <summary>Why a price is refused: "Not enough Amber". Null when the storage has it.</summary>
		public static string NotEnough(Good price)
			=> GameMB.StorageService.Main.IsAvailable(price) ? null : NotEnough(Spoken.GoodName(price));

		public static string NotEnough(string what) => Loc.T("economy.building.not_enough", new { what });

		/// <summary>Click a control the game disables for a reason it shows the player (a price in
		/// red, a tooltip on the greyed button). When it cannot be used the reason is said, or
		/// "Unavailable" when <paramref name="reason"/> has none to give (a tutorial lock).
		/// Answers whether the click was taken.</summary>
		public static bool Click(Component control, Func<string> reason = null) {
			if (!Press.CanPress(control)) {
				string why = reason?.Invoke();
				if (!string.IsNullOrEmpty(why)) {
					Tts.Speak(why, interrupt: true);
					return false;
				}
			}
			if (Press.Left(control)) return true;
			ControlNodes.Refuse();
			return false;
		}

		/// <summary>Make Enter on a node click a control that is only known at the moment of the
		/// press (the slot showing a state object now) as <see cref="Click"/> does, and say
		/// <paramref name="result"/> after a click that was taken. For a control known when the
		/// node is declared use the core's <c>.WithResult(...).WithRefusal(...)</c>.</summary>
		public static NodeVtable PressingOr(this NodeVtable node, Func<Component> control, Func<string> reason, Func<string> result = null) {
			node.OnActivate = () => {
				if (!Click(control(), reason)) return;
				string said = result?.Invoke();
				if (!string.IsNullOrEmpty(said)) Tts.Speak(said, interrupt: true);
			};
			return node;
		}
	}
}
