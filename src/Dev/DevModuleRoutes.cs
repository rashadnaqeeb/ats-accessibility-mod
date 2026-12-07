#if DEBUG
namespace ATSAccessibility.Dev {
	/// <summary>The dev routes that need module or game types. Registered on load, removed on dispose.</summary>
	public static class DevModuleRoutes {
		private static readonly string[] Routes = { "/gui" };

		public static void Register() {
			var server = DevServer.Instance;
			server.RegisterRoute("/gui", (method, body, query) => server.OnMain(() => GuiInspector.Dump(query)));
		}

		public static void Unregister() {
			foreach (var r in Routes) DevServer.Instance.UnregisterRoute(r);
		}
	}
}
#endif
