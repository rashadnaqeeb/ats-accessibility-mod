namespace ATSAccessibility.Map.Footsteps {
	/// <summary>
	/// Which footstep sound a game model makes, by the model's internal name (never its display
	/// name, which changes with the language). Each answer is a file name in assets/sounds/footsteps,
	/// without ".wav". Large and small variants share a sound. Kept free of the game so it can be
	/// tested; <see cref="Footsteps"/> reads the tile.
	/// </summary>
	internal static class FootstepNames {
		public const string Fog = "fog";
		public const string Grass = "grass";
		public const string Sand = "sand";
		public const string Water = "shallow-water";
		public const string Ruins = "ruins";
		public const string Impassable = "impassable";
		public const string Building = "building";
		public const string ConstructionSite = "construction-site";
		public const string Blight = "blight";

		// Checked in order: the first fragment the model name contains wins.
		private static readonly string[][] TreeSounds = {
			new[] { "Bay Tree", "tree-kelp" },             // Kelpwood
			new[] { "Plateleaf", "tree-kelp" },            // Plateleaf Tree
			new[] { "Poro Biome Tree", "tree-bamboo" },    // Tearsap Bamboo
			new[] { "Mushroom Tree", "tree-mushwood" },    // Mushwood
			new[] { "Cave Tree", "tree-stone" },           // Basalt Tree
			new[] { "Crimsonreach", "tree-stone" },        // Crimsonreach Tree
		};

		private static readonly string[][] DepositSounds = {
			new[] { "Infinite Node Grain", "tall-field" },    // Ancient Proto Wheat
			new[] { "Infinite Node Meat", "carcass" },        // Dead Leviathan
			new[] { "Infinite Node Mushroom", "mushrooms" },  // Giant Proto Fungus
			new[] { "Stone Deposit", "stone" },               // Stone Node, Overgrown Stone Node
			new[] { "Reed Deposit", "tall-field" },           // Reed Field
			new[] { "Swamp Wheat", "tall-field" },            // Swamp Wheat Field
			new[] { "Flax", "tall-field" },                   // Flax Field
			new[] { "Clay Deposit", "clay" },                 // Clay Node
			new[] { "Sea Marrow", "fossil" },                 // Sea Marrow Node
			new[] { "Big Reptile Nest", "slimy" },            // Leech Broodmother
			new[] { "Broodmother", "slimy" },                 // Slickshell Broodmother
			new[] { "Nest", "nest" },                         // Snake, Drizzlewing and Wormtongue Nests
			new[] { "Mushroom Deposit", "mushrooms" },        // Grasscap Mushrooms, Bleeding Tooth Mushroom
			new[] { "Herbs", "bush" },                        // Herb Node
			new[] { "Dewberries", "bush" },                   // Dewberry Bush
			new[] { "Moss Broccoli", "bush" },                // Moss Broccoli Patch
			new[] { "Leather", "molt" },                      // Water Strider Molt
			new[] { "Root Deposit", "roots" },                // Root Node
		};

		/// <summary>A tree (a natural resource). Trees not listed are wood.</summary>
		public static string OfTree(string model) => Find(TreeSounds, model) ?? "tree-wood";

		/// <summary>A gatherable node (a resource deposit), or null for one not listed.</summary>
		public static string OfDeposit(string model) => Find(DepositSounds, model);

		/// <summary>An ore vein: salt, or any other.</summary>
		public static string OfOre(string model) => model != null && model.Contains("Salt") ? "salt" : "ore-vein";

		/// <summary>The citadel's hex on the world map.</summary>
		public const string Citadel = "stone";

		/// <summary>The pitch of the fog over a glade by its danger: a small glade at the
		/// sound's own pitch, each level above it four semitones lower.</summary>
		public static float GladePitch(int level) => level <= 0 ? 1f : level == 1 ? 0.7937f : 0.63f;

		/// <summary>A world map hex by its biome: the sound of the tree most of the biome's forest
		/// is made of. That is the biome's first tree, the one that grows wherever no other does,
		/// except where another tree wins more ground. Measured from the game's own forest rules
		/// (December 2026): Coral Forest is 45% Musselsprout, 39% Plateleaf, 14% Crimsonreach.
		/// The Marshlands and the Sealed Forest also lean to a later tree, but one that sounds
		/// the same.</summary>
		public static string OfBiome(string biome, string firstTree) {
			switch (biome) {
				case "Coral Forest": return OfTree("CoralForest_Musselsprout");
				default: return OfTree(firstTree);
			}
		}

		public const string Spring = "geyser";
		public const string Lake = "pond";

		/// <summary>A road, by its model: the plain road's model is "Path".</summary>
		public static string OfRoad(string model) {
			switch (model) {
				case "Paved Road": return "paved-road";
				case "Reinforced Road": return "reinforced-road";
				default: return "road";
			}
		}

		/// <summary>A finished building by its category's model name. A relic outside the
		/// relic categories (the Blight Bomb, the funeral's Feast Hall) sounds as a glade event;
		/// anything else is a building.</summary>
		public static string OfBuilding(string category, bool relic) {
			switch (category) {
				case "Ruins": return Ruins;
				case "Event": return "glade-event";             // Glade Event, the Ancient Seal too
				case "Event Ghost": return "battlefield-spirit";
				case "Relics": return "ancient-relic";          // Ancient Relic: the Guidance Stone
				default: return relic ? "glade-event" : Building;
			}
		}

		private static string Find(string[][] table, string model) {
			if (model == null) return null;
			foreach (var row in table)
				if (model.Contains(row[0])) return row[1];
			return null;
		}
	}
}
