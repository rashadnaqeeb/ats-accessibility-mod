public static class Studio {
	public static float Zoom = 2.7f;
	public static List<Building> Placed = new List<Building>();
	static bool In(UnityEngine.Vector2Int f, int a, int b) { return f.x >= a && f.x <= b && f.y >= a && f.y <= b; }
	// Open every glade, then take away the trees, deposits and glade events.
	public static string Open() {
		foreach (var g in T.GS.GladesService.Glades.ToList()) ATSAccessibility.Dev.DevApi.Call(T.GS.GladesService, "RevealGlade", g);
		foreach (var r in T.GS.ResourcesService.NaturalResources.Values.ToList()) if (In(r.Field, 10, 110)) r.Remove(0f);
		foreach (var d in T.GS.DepositsService.Deposits.Values.Distinct().ToList()) d.gameObject.SetActive(false);
		foreach (var r in T.GS.BuildingsService.Relics.Values.ToList()) r.gameObject.SetActive(false);
		return "open";
	}
	public static string Put(string name, int slot) {
		Placed.Add(new BuildingCreator().CreateCompletedBuilding(T.S.GetBuilding(name), new UnityEngine.Vector2Int(26 + 11 * (slot % 4), 24 + 11 * (slot / 4))));
		return name;
	}
	public static void Clear() { foreach (var b in Placed) if (b != null) b.gameObject.SetActive(false); Placed.Clear(); }
	// Frame what is really drawn: the bounds of the solid parts.
	public static string Frame(string name, UnityEngine.GameObject o, float yaw, float pitch) {
		bool any = false; var box = new UnityEngine.Bounds();
		foreach (var r in o.GetComponentsInChildren<UnityEngine.Renderer>()) {
			if (!r.enabled || !(r is UnityEngine.MeshRenderer || r is UnityEngine.SkinnedMeshRenderer) || r.gameObject.layer == 11 || r.gameObject.layer == 10) continue;
			if (r.bounds.size.magnitude > 25f) continue;
			if (!any) { box = r.bounds; any = true; } else box.Encapsulate(r.bounds);
		}
		if (!any) box = new UnityEngine.Bounds(o.transform.position + UnityEngine.Vector3.one, UnityEngine.Vector3.one * 2f);
		return Shot.Take(name, box.center, yaw, pitch, UnityEngine.Mathf.Max(1.6f, box.extents.magnitude * Zoom), 40f);
	}
	public static string ShootAll(string suffix) {
		foreach (var b in Placed) {
			string n = "relic " + b.ModelName.Replace("/", " ") + suffix;
			Frame(n + " a", b.gameObject, 25f, 32f);
			Frame(n + " b", b.gameObject, 205f, 25f);
		}
		return "shot " + Placed.Count;
	}
	public static string Active(bool on) {
		int n = 0;
		foreach (var b in Placed) foreach (var a in b.GetComponentsInChildren<UnityEngine.Animator>())
			if (a.parameters.Any(p => p.name == "isActive")) { a.SetBool("isActive", on); n++; }
		return "active " + n;
	}
}
