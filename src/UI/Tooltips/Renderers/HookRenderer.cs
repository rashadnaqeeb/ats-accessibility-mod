using Eremite.Buildings;
using Eremite.Model.Effects;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>A condition offered in a cornerstone forge: the forge and one of its options.
	/// The forge shows more for it than the hook itself holds: its rating, and whether a
	/// penalty raises it.</summary>
	public sealed class HookDetails {
		public readonly PerkCrafter Crafter;
		/// <summary>The option, or null for the condition picked at the moment.</summary>
		public readonly TierState Option;

		public HookDetails(PerkCrafter crafter, TierState option = null) {
			Crafter = crafter;
			Option = option;
		}
	}

	/// <summary>
	/// The condition of a cornerstone: a <see cref="HookLogic"/>, or a <see cref="HookDetails"/>
	/// for one offered in the forge. What the PerkCrafterPopup's HookPickButton and the radial
	/// menu's HookRadialSlot show: the description, the rating (a row of stars) and the line
	/// that joins the penalty to the condition, with the amounts it writes on that line. Then
	/// the things the condition watches, as links. A hook has no name of its own: it is called by
	/// its description.
	/// </summary>
	public sealed class HookRenderer: DetailsRenderer {
		// A description up to this long is the name whole; a longer one gives its first sentence.
		private const int ShortName = 80;

		public override bool Handles(object thing) => thing is HookLogic || thing is HookDetails;

		// The hook, and for one in a forge the forge and the option it is there.
		private static HookLogic Hook(object thing, out PerkCrafter crafter, out TierState option) {
			crafter = null;
			option = null;
			if (thing is HookLogic hook) return hook;
			var details = thing as HookDetails;
			// The forge may have been destroyed while its page was open.
			if (details == null || details.Crafter == null || details.Crafter.state == null) return null;
			var crafting = details.Crafter.state.crafting;
			if (crafting == null || crafting.hooks == null) return null;
			crafter = details.Crafter;
			option = details.Option ?? crafting.GetPickedHook();
			return At(crafter, option, 0);
		}

		// The hook of an option, or of the same set a rating lower or higher. Null when the set
		// has no such rating.
		private static HookLogic At(PerkCrafter crafter, TierState option, int offset) {
			var elements = crafter.model != null ? crafter.model.effectsElements : null;
			if (option == null || elements == null || elements.hooksSets == null) return null;
			if (option.setIndex < 0 || option.setIndex >= elements.hooksSets.Length) return null;
			var set = elements.hooksSets[option.setIndex];
			int tier = option.tierIndex + offset;
			return set != null && set.tiers != null && tier >= 0 && tier < set.tiers.Length ? set.tiers[tier] : null;
		}

		private static string Description(HookLogic hook) => EffectFacts.Try(() => hook.Description);

		public override string Name(object thing) {
			var hook = Hook(thing, out _, out _);
			if (hook == null) return null;
			string text = TextUtil.StripRichText(Description(hook));
			if (string.IsNullOrEmpty(text) || text.Length <= ShortName) return text;
			int end = SentenceEnd(text);
			return end > 0 ? text.Substring(0, end) : text;
		}

		// A short description is the title as the game wrote it, so its icons link from there.
		public override string Title(object thing) {
			var hook = Hook(thing, out _, out _);
			if (hook == null) return null;
			string raw = Description(hook);
			string text = TextUtil.StripRichText(raw);
			return !string.IsNullOrEmpty(text) && text.Length <= ShortName ? raw : Name(thing);
		}

		// Where the first sentence ends, its full stop included: a stop followed by a space, or
		// the full-width stop of Chinese and Japanese. 0 when the text is one sentence.
		private static int SentenceEnd(string text) {
			for (int i = 0; i < text.Length - 1; i++) {
				if (text[i] == '。') return i + 1;
				if ((text[i] == '.' || text[i] == '!' || text[i] == '?') && text[i + 1] == ' ') return i + 1;
			}
			return 0;
		}

		public override void Render(object thing, DetailsDoc doc) {
			var hook = Hook(thing, out var crafter, out var option);
			if (hook == null) return;
			string description = Description(hook);
			doc.Text(description);
			if (crafter != null) WriteForge(crafter, option, doc);

			var things = EffectLinks.Concerns(hook);
			// Goods named by icons in the description are linked from that line already.
			foreach (object named in TextLinks.In(description)) things.Remove(named);
			EffectFacts.Concerns(things, doc);
		}

		// What the forge adds around the description: the stars, and the line to the penalty.
		private static void WriteForge(PerkCrafter crafter, TierState option, DetailsDoc doc) {
			var set = crafter.model.effectsElements.hooksSets[option.setIndex];
			doc.Line(Loc.T("tooltips.hook.rating", new { stars = option.tierIndex + 1, max = set.tiers.Length }));

			// The penalty is joined to the condition or to the effect. Joined to the condition,
			// picking one raises every condition on offer by one star, and the line then shows
			// the amount before and after.
			var crafting = crafter.state.crafting;
			if (!crafting.isHookLink) return;
			if (!crafter.IsNegativePicked()) {
				doc.Line(Loc.T("tooltips.hook.linked"));
				return;
			}
			var before = At(crafter, option, -1);
			var now = At(crafter, option, 0);
			string from = before != null ? EffectFacts.Try(before.GetAmountText) : null;
			string to = now != null ? EffectFacts.Try(now.GetAmountText) : null;
			if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)) doc.Line(Loc.T("tooltips.hook.raised"));
			else doc.Line(Loc.T("tooltips.hook.raised_amounts", new { from, to }));
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	using ATSAccessibility.UI.Tooltips.Renderers;
	using Eremite;
	using Eremite.Buildings;
	using Eremite.Model.Effects;

	public static partial class DetailsDev {
		/// <summary>A condition a cornerstone forge can offer, from 0: every rating of every set
		/// of the first forge model, in order. Works anywhere. Null past the last.</summary>
		public static HookLogic Hook(int index) {
			foreach (var building in GameData.Settings.Buildings) {
				var forge = building as PerkCrafterModel;
				if (forge == null || forge.effectsElements == null) continue;
				foreach (var set in forge.effectsElements.hooksSets)
					foreach (var hook in set.tiers)
						if (index-- == 0) return hook;
				return null;
			}
			return null;
		}

		/// <summary>A condition as the settlement's first forge offers it now: option
		/// <paramref name="option"/> from 0, or the picked one for -1. Null with no forge
		/// built.</summary>
		public static HookDetails ForgeHook(int option = -1) {
			foreach (var forge in GameMB.BuildingsService.PerkCrafters.Values) {
				var crafting = forge.state.crafting;
				if (crafting == null) continue;
				if (option < 0) return new HookDetails(forge);
				return option < crafting.hooks.Length ? new HookDetails(forge, crafting.hooks[option]) : null;
			}
			return null;
		}
	}
}
#endif
