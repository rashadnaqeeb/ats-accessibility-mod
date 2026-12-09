using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ATSAccessibility.Audio;
using ATSAccessibility.Map.Footsteps;
using Xunit;

namespace ATSAccessibility.Tests {
	/// <summary>The footstep sounds: reading the WAV files, and the sound each game model makes.</summary>
	public class FootstepsTests {
		private static string SoundsDir([System.Runtime.CompilerServices.CallerFilePath] string here = null)
			=> Path.Combine(Path.GetDirectoryName(here), "..", "assets", "sounds", "footsteps");

		private static byte[] Wav(short[] samples, int channels = 1, int rate = 44100, bool extraChunk = false) {
			var data = new MemoryStream();
			var w = new BinaryWriter(data);
			foreach (var s in samples) w.Write(s);
			var body = new MemoryStream();
			var b = new BinaryWriter(body);
			b.Write("WAVE".ToCharArray());
			b.Write("fmt ".ToCharArray()); b.Write(16); b.Write((short)1); b.Write((short)channels);
			b.Write(rate); b.Write(rate * channels * 2); b.Write((short)(channels * 2)); b.Write((short)16);
			if (extraChunk) { b.Write("LIST".ToCharArray()); b.Write(3); b.Write(new byte[] { 1, 2, 3, 0 }); }
			b.Write("data".ToCharArray()); b.Write((int)data.Length); b.Write(data.ToArray());
			var file = new MemoryStream();
			var f = new BinaryWriter(file);
			f.Write("RIFF".ToCharArray()); f.Write((int)body.Length); f.Write(body.ToArray());
			return file.ToArray();
		}

		[Fact]
		public void ReadsSixteenBitPcm() {
			var wav = WavFile.Parse(Wav(new short[] { 0, 16384, -32768, 32767 }));
			Assert.Equal(1, wav.Channels);
			Assert.Equal(44100, wav.SampleRate);
			Assert.Equal(4, wav.Frames);
			Assert.Equal(new[] { 0f, 0.5f, -1f, 32767 / 32768f }, wav.Samples);
		}

		[Fact]
		public void SkipsOtherChunksAndTheirPadding() {
			var wav = WavFile.Parse(Wav(new short[] { 1, 2, 3, 4 }, channels: 2, extraChunk: true));
			Assert.Equal(2, wav.Channels);
			Assert.Equal(2, wav.Frames);
		}

		[Fact]
		public void RefusesWhatIsNotAWav() {
			Assert.Throws<FormatException>(() => WavFile.Parse(new byte[] { 1, 2, 3 }));
			var compressed = Wav(new short[] { 0 });
			compressed[20] = 2; // ADPCM
			Assert.Throws<FormatException>(() => WavFile.Parse(compressed));
		}

		[Fact]
		public void EveryShippedSoundReads() {
			var files = Directory.GetFiles(SoundsDir(), "*.wav");
			Assert.NotEmpty(files);
			foreach (var file in files) {
				var wav = WavFile.Parse(File.ReadAllBytes(file));
				Assert.True(wav.Frames > 0, file);
			}
		}

		// Every model name the live game had in December 2026, and what it should sound like.
		[Theory]
		[InlineData("Woodlands Tree", "tree-wood")]
		[InlineData("Last Biome 4", "tree-wood")]
		[InlineData("Bay Tree 2", "tree-kelp")]
		[InlineData("CoralForest_Plateleaf", "tree-kelp")]
		[InlineData("Poro Biome Tree 1", "tree-bamboo")]
		[InlineData("Mushroom Tree Bugs", "tree-mushwood")]
		[InlineData("Cave Tree 1", "tree-stone")]
		[InlineData("CoralForest_Crimsonreach", "tree-stone")]
		[InlineData("CoralForest_Musselsprout", "tree-wood")]
		public void Trees(string model, string sound) => Assert.Equal(sound, FootstepNames.OfTree(model));

		[Theory]
		[InlineData("Marsh Infinite Node Grain", "tall-field")]
		[InlineData("Marsh Infinite Node Meat", "carcass")]
		[InlineData("Marsh Infinite Node Mushrooms", "mushrooms")]
		[InlineData("Marsh Node Stone Deposit - Big", "stone")]
		[InlineData("Universal Node Stone Deposit - Small - Petrified Necropolis", "stone")]
		[InlineData("Moor Node Reed Deposit - Small", "tall-field")]
		[InlineData("Moor Node Swamp Wheat - Big", "tall-field")]
		[InlineData("Wood Node Flax - Small", "tall-field")]
		[InlineData("Universal Node Clay Deposit - Big", "clay")]
		[InlineData("Universal Node Sea Marrow Deposit - Small", "fossil")]
		[InlineData("Marsh Node Big Reptile Nest - Big", "slimy")]
		[InlineData("Wood Node Snail Broodmother - Small", "slimy")]
		[InlineData("Marsh Node Insect Nest - Big", "nest")]
		[InlineData("Wood Node Wormtongue Nest - Small", "nest")]
		[InlineData("Marsh Node Small Reptile Nest - Big", "nest")]
		[InlineData("Universal Node Stormbird Nest - Small", "nest")]
		[InlineData("Marsh Node Mushroom Deposit - Big", "mushrooms")]
		[InlineData("Universal Node Mushroom Deposit - Small", "mushrooms")]
		[InlineData("Moor Node Herbs - Big", "bush")]
		[InlineData("Universal Node Dewberries - Small", "bush")]
		[InlineData("Wood Node Moss Broccoli - Big", "bush")]
		[InlineData("Universal Node Leather - Big", "molt")]
		[InlineData("Universal Node Root Deposit - Small", "roots")]
		public void Deposits(string model, string sound) => Assert.Equal(sound, FootstepNames.OfDeposit(model));

		[Fact]
		public void OresRoadsAndBuildings() {
			Assert.Equal("salt", FootstepNames.OfOre("Salt Ore"));
			Assert.Equal("ore-vein", FootstepNames.OfOre("Coal Ore"));
			Assert.Equal("road", FootstepNames.OfRoad("Path"));
			Assert.Equal("paved-road", FootstepNames.OfRoad("Paved Road"));
			Assert.Equal("reinforced-road", FootstepNames.OfRoad("Reinforced Road"));
			Assert.Equal("ruins", FootstepNames.OfBuilding("Ruins", true));
			Assert.Equal("glade-event", FootstepNames.OfBuilding("Event", true));
			Assert.Equal("battlefield-spirit", FootstepNames.OfBuilding("Event Ghost", true));
			Assert.Equal("ancient-relic", FootstepNames.OfBuilding("Relics", false));
			Assert.Equal("glade-event", FootstepNames.OfBuilding("Industry", true));
			Assert.Equal("building", FootstepNames.OfBuilding("Housing", false));
			Assert.Equal("building", FootstepNames.OfBuilding(null, false));
		}

		[Fact]
		public void BiomesSoundAsTheirMainTree() {
			Assert.Equal("tree-wood", FootstepNames.OfBiome("Coral Forest", "CoralForest_Plateleaf"));
			Assert.Equal("tree-kelp", FootstepNames.OfBiome("Bay", "Bay Tree 1"));
			Assert.Equal("tree-stone", FootstepNames.OfBiome("Cave", "Cave Tree 2"));
			Assert.Equal("tree-mushwood", FootstepNames.OfBiome("The Marshlands", "Mushroom Tree Bugs"));
			Assert.Equal("tree-bamboo", FootstepNames.OfBiome("Poro Biome", "Poro Biome Tree 1"));
			Assert.Equal("tree-wood", FootstepNames.OfBiome("Royal Woodlands", "Woodlands Tree"));
		}

		[Fact]
		public void GladesArePitchedLowerByDanger() {
			Assert.Equal(1f, FootstepNames.GladePitch(0));
			Assert.True(FootstepNames.GladePitch(1) < 1f);
			Assert.True(FootstepNames.GladePitch(2) < FootstepNames.GladePitch(1));
		}

		// Every sound named in code has a file, and every file is used.
		[Fact]
		public void TheFilesAndTheNamesMatch() {
			var named = new HashSet<string> { FootstepNames.Spring, FootstepNames.Lake, "tree-wood", "ore-vein", "salt",
				"road", "paved-road", "reinforced-road", "glade-event", "battlefield-spirit", "ancient-relic" };
			foreach (var field in typeof(FootstepNames).GetFields(BindingFlags.Public | BindingFlags.Static))
				if (field.IsLiteral) named.Add((string)field.GetValue(null));
			foreach (var table in new[] { "TreeSounds", "DepositSounds" })
				foreach (var row in (string[][])typeof(FootstepNames).GetField(table, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null))
					named.Add(row[1]);
			var files = Directory.GetFiles(SoundsDir(), "*.wav").Select(Path.GetFileNameWithoutExtension).ToList();
			Assert.Empty(named.Except(files));
			Assert.Empty(files.Except(named));
		}
	}
}
