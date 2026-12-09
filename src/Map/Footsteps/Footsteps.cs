using System;
using System.Collections.Generic;
using System.IO;
using ATSAccessibility.Audio;
using Eremite.Buildings;
using Eremite;
using Eremite.MapObjects;
using Eremite.View;
using UnityEngine;

namespace ATSAccessibility.Map.Footsteps {
	/// <summary>
	/// A short sound for what the map cursor lands on. On the settlement map, as it moves with
	/// the arrows: the thing on the tile if there is one, else the ground; a building with active
	/// blight cysts also plays the blight sound, at the same time; the fog over a glade is pitched
	/// lower for each level of danger. On the world map, for each step: fog while unexplored,
	/// stone for the citadel, else the biome's trees. On by default; the Map settings switch it
	/// off and set its volume.
	///
	/// The sounds are WAV files in assets/sounds/footsteps, read on first use and kept. They play
	/// on an audio source of the mod's own, also while the game is paused, and each step cuts off
	/// the last. <see cref="Dispose"/> destroys the source and the clips.
	/// </summary>
	internal static class Footsteps {
		private const string ObjectName = "ATSAccessibility.Footsteps";

		private static GameObject _object;
		private static AudioSource _source;
		private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
		private static readonly HashSet<string> _missing = new HashSet<string>();

#if DEBUG
		/// <summary>The sounds last played, for the dev server (the tester cannot hear).</summary>
		public static string LastPlayed { get; private set; }
#endif

		/// <summary>The sound of a tile: the object on it, else the ground. Null with no tile.</summary>
		public static string Of(TileInfo tile) {
			if (tile == null) return null;
			if (tile.Hidden) return FootstepNames.Fog;
			return OfObject(tile.Object) ?? OfGround(tile);
		}

		private static string OfObject(IMapObject obj) {
			switch (obj) {
				case Building building: {
					if (!building.IsFinished()) return FootstepNames.ConstructionSite;
					var model = building.BuildingModel;
					if (model is RoadModel) return FootstepNames.OfRoad(model.Name);
					return FootstepNames.OfBuilding(model.category != null ? model.category.Name : null, building is Relic);
				}
				case NaturalResource resource: return FootstepNames.OfTree(resource.Model.Name);
				case ResourceDeposit deposit: return FootstepNames.OfDeposit(deposit.Model.Name);
				case Ore ore: return FootstepNames.OfOre(ore.Model.Name);
				case Spring _: return FootstepNames.Spring;
				case Lake _: return FootstepNames.Lake;
				default: return null;
			}
		}

		// By the ground's type alone: water is never walkable, but it sounds as water. The speech
		// says it is impassable.
		private static string OfGround(TileInfo tile) {
			switch (tile.Field.Type) {
				case Eremite.Model.FieldType.Grass: return FootstepNames.Grass;
				case Eremite.Model.FieldType.Sand: return FootstepNames.Grass; // the game's Soil
				case Eremite.Model.FieldType.Water: return FootstepNames.Water;
				case Eremite.Model.FieldType.Ruins: return FootstepNames.Ruins;
				default: return FootstepNames.Impassable;
			}
		}

		// Played with the tile's own sound, not instead of it.
		private static bool Blighted(TileInfo tile) {
			var building = tile.Building;
			return building != null && building.HasBlight() && building.GetBuildingBlight().GetActiveCysts() > 0;
		}

		// The fog over a glade is lower the more dangerous the glade, as far as the player knows:
		// without the game's danger information every glade sounds as a small one.
		private static float PitchOf(TileInfo tile) {
			if (!tile.Hidden || !GameMB.EffectsService.DangerousGladeInfo.Value) return 1f;
			var level = GameMB.GladesService.GetDangerLevel(tile.HiddenGlade);
			return FootstepNames.GladePitch(level >= Eremite.Model.DangerLevel.Forbidden ? 2
				: level >= Eremite.Model.DangerLevel.Dangerous ? 1 : 0);
		}

		/// <summary>The sound of a world map hex: fog while unexplored, stone for the citadel,
		/// else its biome's trees. Null with no hex.</summary>
		public static string Of(HexInfo hex) {
			if (hex == null) return null;
			if (!hex.Revealed) return FootstepNames.Fog;
			if (hex.IsCapital) return FootstepNames.Citadel;
			var biome = hex.Field.Biome;
			if (biome == null) return FootstepNames.Impassable;
			var rules = biome.mapResources != null ? biome.mapResources.resourcesRules : null;
			string firstTree = rules != null && rules.Length > 0 && rules[0].resource != null ? rules[0].resource.Name : null;
			return FootstepNames.OfBiome(biome.Name, firstTree);
		}

		/// <summary>The step onto a world map hex.</summary>
		public static void Step(HexInfo hex) {
			if (!MapSettings.Footsteps || hex == null) return;
			try {
				Play(Of(hex), null, 1f);
			} catch (Exception e) {
				Main.Log?.Error("[footsteps] " + e.Message);
			}
		}

		/// <summary>The step onto a tile.</summary>
		public static void Step(TileInfo tile) {
			if (!MapSettings.Footsteps || tile == null) return;
			try {
				Play(Of(tile), Blighted(tile) ? FootstepNames.Blight : null, PitchOf(tile));
			} catch (Exception e) {
				Main.Log?.Error("[footsteps] " + e.Message);
			}
		}

		/// <summary>The bump at the edge of the map.</summary>
		public static void Edge() {
			if (!MapSettings.Footsteps) return;
			try {
				Play(FootstepNames.Impassable, null, 1f);
			} catch (Exception e) {
				Main.Log?.Error("[footsteps] " + e.Message);
			}
		}

		private static void Play(string sound, string layer, float pitch) {
			// Through Loadstar when it has an output: Unity's mixer is late by tens of milliseconds.
			if (ATSAccessibility.Audio.Cues.Available) {
				float gain = MapSettings.FootstepVolume / 50f;
				ATSAccessibility.Audio.Cues.Fire(ATSAccessibility.Audio.Cues.Footstep, CueBuffer(sound), gain, pitch, 0f);
				if (layer != null) ATSAccessibility.Audio.Cues.Fire(ATSAccessibility.Audio.Cues.FootstepLayer, CueBuffer(layer), gain, pitch, 0f);
				else ATSAccessibility.Audio.Cues.Stop(ATSAccessibility.Audio.Cues.FootstepLayer);
#if DEBUG
				LastPlayed = (layer != null ? sound + " + " + layer : sound) + (pitch != 1f ? " at " + pitch.ToString("F2") : "");
#endif
				return;
			}
			if (_source == null) Create();
			_source.Stop();
			// The source's own volume stops at 1; a one-shot's scale goes past it, so the slider's
			// top half can make the sounds louder than the files.
			_source.volume = 1f;
			float scale = MapSettings.FootstepVolume / 50f;
			_source.pitch = pitch;
			var clip = Clip(sound);
			if (clip != null) _source.PlayOneShot(clip, scale);
			var layered = layer != null ? Clip(layer) : null;
			if (layered != null) _source.PlayOneShot(layered, scale);
#if DEBUG
			LastPlayed = (layer != null ? sound + " + " + layer : sound) + (pitch != 1f ? " at " + pitch.ToString("F2") : "");
#endif
		}

		// Read once; a file that is missing or unreadable is reported once and then stays silent.
		private static AudioClip Clip(string name) {
			if (name == null) return null;
			if (_clips.TryGetValue(name, out var clip)) return clip;
			var wav = Read(name);
			if (wav == null) return null;
			clip = AudioClip.Create(ObjectName + "." + name, wav.Frames, wav.Channels, wav.SampleRate, false);
			clip.SetData(wav.Samples, 0);
			_clips[name] = clip;
			return clip;
		}

		private static uint? CueBuffer(string name) => ATSAccessibility.Audio.Cues.Buffer("footsteps/" + name, () => {
			var wav = Read(name);
			return wav == null ? (null, 1, 1) : (wav.Samples, wav.Channels, wav.SampleRate);
		});

		private static WavFile Read(string name) {
			if (name == null || _missing.Contains(name)) return null;
			try {
				string path = Path.Combine(Path.Combine(Path.Combine(Main.ModDir, "assets"), "sounds"), Path.Combine("footsteps", name + ".wav"));
				return WavFile.Parse(File.ReadAllBytes(path));
			} catch (Exception e) {
				_missing.Add(name);
				Main.Log?.Error("[footsteps] " + name + ".wav: " + e.Message);
				return null;
			}
		}

		private static void Create() {
			// A copy left behind by a module that was not disposed cleanly.
			var stale = GameObject.Find(ObjectName);
			if (stale != null) UnityEngine.Object.Destroy(stale);

			_object = new GameObject(ObjectName);
			UnityEngine.Object.DontDestroyOnLoad(_object);
			_source = _object.AddComponent<AudioSource>();
			_source.playOnAwake = false;
			_source.loop = false;
			_source.spatialBlend = 0f;
			_source.ignoreListenerPause = true; // also heard while the game is paused
			_source.bypassEffects = true;
			_source.bypassReverbZones = true;
		}

		public static void Dispose() {
			if (_object != null) UnityEngine.Object.Destroy(_object);
			foreach (var clip in _clips.Values)
				if (clip != null) UnityEngine.Object.Destroy(clip);
			_clips.Clear();
			_missing.Clear();
			_object = null;
			_source = null;
#if DEBUG
			LastPlayed = null;
#endif
		}
	}
}
