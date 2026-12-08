using System;

namespace ATSAccessibility.Modularity {
	/// <summary>
	/// The reloadable feature module. The module references the host assembly directly (host
	/// statics such as <c>Main.Log</c> are its services), while the host knows the module only
	/// through this interface. One implementor per module assembly: the loader creates it, calls
	/// <see cref="Load"/>, then <see cref="Tick"/> every frame on the Unity main thread.
	///
	/// <see cref="IDisposable.Dispose"/> must undo every lasting effect Load created: Harmony
	/// patches (use an id per generation), subscriptions to game events, GameObjects and
	/// components, the game's input lock, native speech handles, dev server routes. Statics
	/// inside an old generation just become garbage; only hooks into the game or the host
	/// outlive it, and a missed one shows up as doubled speech after a reload.
	///
	/// Dispose must also be safe after a Load that threw partway.
	/// </summary>
	public interface IModModule: IDisposable {
		void Load();
		void Tick();
	}
}
