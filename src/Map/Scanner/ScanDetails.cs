namespace ATSAccessibility.Map.Scanner {
	/// <summary>The details of a thing that is not what stands on a tile (a villager): the shared
	/// details renderers, the same as anywhere else the thing appears.</summary>
	internal static class ScanDetails {
		/// <summary>Open the details of a game object. False when it has none.</summary>
		public static bool Open(object thing) {
			return false; // until the details renderers are merged into this branch
		}
	}
}
