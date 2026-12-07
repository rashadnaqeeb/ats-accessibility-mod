using System.Collections.Generic;
using ATSAccessibility.UI;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// What the mod's own menus share. The player always opens them with a key, so the name
	/// interrupts. Escape closes one level. While one is up the keys of everything under it are off.
	/// </summary>
	public abstract class ModScreen: Screen {
		public override bool Exclusive => true;
		public override bool IsModWindow => true;
		public override bool IsActive() => false; // a child screen, unless a subclass says otherwise

		public override IEnumerable<ElementAction> GetActions() {
			yield return new ElementAction(ActionIds.Back, Loc.Msg("common.action.close"), _ => Close());
		}

		protected virtual void Close() => ParentScreen?.RemoveChild(this);

		public override void OnFocus() {
			if (ScreenManager.ReturningFromChild || ScreenManager.Regained || string.IsNullOrEmpty(ScreenName)) return;
			Tts.Speak(ScreenName, interrupt: true);
		}
	}
}
