using Eremite.Characters.Villagers;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>A villager perk, as the ModelTooltip of a VillagerPerkSlot shows it: name and
	/// description.</summary>
	public sealed class VillagerPerkRenderer: DetailsRenderer<VillagerPerkModel> {
		protected override string Name(VillagerPerkModel perk) => perk.displayName.Text;
		protected override void Render(VillagerPerkModel perk, DetailsDoc doc) => doc.Text(perk.Description);
	}
}
