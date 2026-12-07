using ATSAccessibility.Modularity;

namespace ATSAccessibility {
	/// <summary>
	/// The module entry: the host creates it, calls Load once, Tick every frame, and Dispose
	/// before a reload swaps in the next generation.
	/// </summary>
	public sealed class ModuleMain: IModModule {
		public void Load() {
#if DEBUG
			Dev.DevModuleRoutes.Register();
			Dev.DevGameRoutes.Register();
#endif
			Main.Log.Log("module loaded");
		}

		public void Tick() {
			if (!Main.Enabled) return;
#if DEBUG
			Dev.DevGameRoutes.Tick();
#endif
		}

		public void Dispose() {
#if DEBUG
			Dev.DevModuleRoutes.Unregister();
			Dev.DevGameRoutes.Unregister();
			Dev.Probe.Dispose();
#endif
		}
	}
}
