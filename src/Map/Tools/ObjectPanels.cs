using System;
using ATSAccessibility.Screens;
using ATSAccessibility.Screens.Buildings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Buildings;
using Eremite.Buildings.UI;
using Eremite.Model;
using Eremite.View.HUD;
using TMPro;
using UnityEngine;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// The panels of map objects: the small panels the game opens in the lower right corner when
	/// the player picks a villager, an automaton, a resource node, an ore vein, a geyser or a
	/// fishing pond. Each is a <c>PreviewPanel</c> subclass and has its own screen here; the game
	/// shows one preview panel at a time and holds it in <c>PreviewPanel.currentPreview</c>.
	///
	/// Each visual block of a panel is one Tab stop, named by the header text the game shows on
	/// it. The first line is always the object's name, with its details on Space. The panels have
	/// no close button: Escape sends the panel the game's own <c>Back()</c>.
	/// </summary>
	internal static class ObjectPanels {
		public static void RegisterScreens() {
			ScreenManager.Register(new DepositPanelScreen());
			ScreenManager.Register(new OrePanelScreen());
			ScreenManager.Register(new SpringPanelScreen());
			ScreenManager.Register(new LakePanelScreen());
			ScreenManager.Register(new VillagerPanelScreen());
			ScreenManager.Register(new AutomatonPanelScreen());
		}
	}

	/// <summary>
	/// A screen over one of the game's preview panels for a map object. Active while the game
	/// shows that panel with an object in it; when the panel turns to another object the screen
	/// starts afresh on the new object's name.
	/// </summary>
	internal abstract class ObjectPanelScreen<T>: ViewScreen<T> where T : PreviewPanel {
		/// <summary>Opened from the map: closing it lands on the map.</summary>
		public override bool IsPlayerWindow => true;

		// The game holds the panel that is up in a static and swaps it for another kind of panel
		// at will; reading it costs nothing, so it is read every frame.
		protected override T Resolve() => PreviewPanel.currentPreview as T;

		protected override T Locate() => PreviewPanel.currentPreview as T;

		/// <summary>The map object the panel shows now, from the panel's own field. Null while it
		/// shows none.</summary>
		protected abstract UnityEngine.Object Current(T panel);

		// The game's own test: the panel's content is up, and the panel hides itself on the frame
		// its object goes away.
		protected override bool IsShown(T panel) => panel.IsActive() && Current(panel) != null;

		protected override object Subject(T panel) {
			var current = Current(panel);
			return current != null ? current : null;
		}

		// Escape: these panels have no close button; the base sends the panel the game's own Back().
	}

	/// <summary>The pieces the panels of map objects share.</summary>
	internal static class PanelParts {
		/// <summary>One visual block of a panel as a Tab stop, named by the header the game shows
		/// on it. Declares nothing while the game hides the block.</summary>
		public static void Block(GraphBuilder b, string key, Component part, Action build) {
			if (!GraphBuilderControls.Shown(part)) return;
			b.BeginStop(key);
			string name = HeaderOf(part.transform);
			bool named = !string.IsNullOrWhiteSpace(name);
			if (named) b.PushContext(name, null, positions: false);
			build();
			if (named) b.PopContext();
		}

		// The header text the game shows on a block. The prefabs keep it as a child object named
		// "Header" (the resource panels) or "BG/Header_Text" (the villager's groups of effects),
		// with no field pointing at it, so it is found by that name.
		private static string HeaderOf(Transform part) {
			foreach (Transform child in part) {
				if (!child.gameObject.activeInHierarchy) continue;
				if (child.name == "Header") return TextOf(child);
				if (child.name == "BG") {
					var inner = child.Find("Header_Text");
					if (inner != null && inner.gameObject.activeInHierarchy) return TextOf(inner);
				}
			}
			return null;
		}

		private static string TextOf(Transform t) {
			var text = t.GetComponent<TMP_Text>();
			return text != null && !string.IsNullOrWhiteSpace(text.text) ? text.text : null;
		}

		/// <summary>The object's name, the first line of every panel. Space reads the object's page.</summary>
		public static NodeVtable Title(GraphBuilder b, TMP_Text name, Func<object> subject)
			=> b.Text(name).WithDetails(Details.Of(subject));

		/// <summary>A good as its slot shows it: "3 Wood" where the slot shows a count, else the name.</summary>
		public static string GoodText(GoodSlot slot) {
			if (slot == null || slot.good.IsNone()) return null;
			return GraphBuilderControls.Shown(slot.counter) ? BuildingNodes.Amount(slot.good) : BuildingNodes.Name(slot.good);
		}

		/// <summary>One good slot as a line; Space reads the good's page.</summary>
		public static void GoodLine(GraphBuilder b, GoodSlot slot) {
			if (!GraphBuilderControls.Shown(slot)) return;
			b.Line(slot, "good", () => GoodText(slot)).WithDetails(Details.Of(() => slot.good));
		}

		/// <summary>A good that comes with a chance: "Insects, 20%".</summary>
		public static void Chance(GraphBuilder b, GoodSlotChance slot) {
			if (!GraphBuilderControls.Shown(slot)) return;
			b.Line(slot, "chance", () => GoodText(slot.slot))
				.WithValue(() => slot.chance.text, live: false)
				.WithDetails(Details.Of(() => slot.slot.good));
		}

		/// <summary>A resource panel's production block: the charges left, the main product, then
		/// the extra products with their chances.</summary>
		public static void Production(GraphBuilder b, TMP_Text charges, GoodSlot main, System.Collections.Generic.List<GoodSlotChance> extras) {
			b.Text(charges);
			GoodLine(b, main);
			foreach (var extra in extras) Chance(b, extra);
		}

		/// <summary>A building the panel offers to build (a camp on a resource node, a mine on an
		/// ore vein, an extractor on a geyser). Enter is the slot's left click: the game starts
		/// placing that building and closes the panel. Backspace is its right click, the game's
		/// page about the building. Locked (grey) slots say so; the count is how many such
		/// buildings stand already.</summary>
		public static void Building(GraphBuilder b, BuildingSlot slot) {
			if (!GraphBuilderControls.Shown(slot) || slot.model == null) return;
			b.Button(slot.button, () => slot.model.displayName.Text)
				.WithValue(() => Dimmed(slot) ? Loc.T("maptools.panel.locked") : null)
				.WithValue(() => GraphBuilderControls.Shown(slot.counter) ? Loc.T("maptools.panel.built", new { count = slot.counter.text }) : null, live: false)
				.WithDetails(Details.Of(() => slot.model));
		}

		// The panel greys out the icon of a building that is not unlocked.
		private static bool Dimmed(BuildingSlot slot) => slot.icon != null && slot.icon.material == MB.Prefabs.UIGreyscaleMaterial;

		/// <summary>A building's live name from its id, as the game keeps a villager's workplace. Null for none.</summary>
		public static Building BuildingOf(int id) {
			if (id <= 0) return null;
			return GameMB.BuildingsService.Buildings.TryGetValue(id, out var building) && building != null ? building : null;
		}
	}
}
