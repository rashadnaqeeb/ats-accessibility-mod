using Eremite.Buildings;

namespace ATSAccessibility.Map {
	/// <summary>
	/// PLACEHOLDER, to be deleted by the thread that owns placement. It is what
	/// <see cref="SettlementMap.BeginPlacement"/> starts while no placement is registered, and it
	/// proves the mode seam: it announces itself, takes Space and Enter away from the map, leaves
	/// the arrows to the cursor, and ends on Enter (finished) or Escape (cancelled).
	/// </summary>
	internal sealed class PlaceholderMode: MapMode {
		private readonly BuildingModel _building;

		public PlaceholderMode(BuildingModel building) { _building = building; }

		public override void OnEnter()
			=> SettlementMap.Speak(Loc.T("map.placeholder.mode.entered", new { name = Name }));

		// Only a key of the player's may interrupt speech; an ending the game caused queues.
		public override void OnLeave(MapModeEnd end)
			=> Tts.Speak(Loc.T(end == MapModeEnd.Finished ? "map.placeholder.mode.done" : "map.placeholder.mode.cancelled"),
				interrupt: end != MapModeEnd.Dropped);

		public override bool OnKey(string actionKey) {
			switch (actionKey) {
				case SettlementMap.Actions.Pause: // Space: the mode's own action
					SettlementMap.Speak(Loc.T("map.placeholder.mode.key", new { tile = SettlementMap.Cursor.Describe() }));
					return true;
				case SettlementMap.Actions.Activate: // Enter: finish
					SettlementMap.Modes.Leave(this);
					return true;
				default:
					return false;
			}
		}

		private string Name => _building != null ? _building.displayName.Text : Loc.T("map.placeholder.mode.name");
	}
}
