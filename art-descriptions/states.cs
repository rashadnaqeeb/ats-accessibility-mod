public static class States {
	public static List<Building> Placed = new List<Building>();
	public static string Put(string name, int slot) {
		var model = T.S.GetBuilding(name);
		var at = new UnityEngine.Vector2Int(26 + 11 * (slot % 4), 24 + 11 * (slot / 4));
		var b = new BuildingCreator().CreateCompletedBuilding(model, at);
		Placed.Add(b);
		return name;
	}
	public static void Clear() {
		foreach (var b in Placed) if (b != null) b.gameObject.SetActive(false);
		Placed.Clear();
	}
	public static string Flag(Building b, out UnityEngine.Animator animator) {
		foreach (var a in b.GetComponentsInChildren<UnityEngine.Animator>())
			foreach (var p in a.parameters)
				if (p.name == "Production" || p.name == "Inhabited") { animator = a; return p.name; }
		animator = null;
		return null;
	}
	// Which parts the working or lived-in animation switches on or moves. Leaves it running.
	public static string Diff(Building b) {
		UnityEngine.Animator a;
		string flag = Flag(b, out a);
		if (flag == null) return b.ModelName + " | none";
		a.cullingMode = UnityEngine.AnimatorCullingMode.AlwaysAnimate;
		a.SetBool(flag, false); a.Update(0.5f); a.Update(5f);
		var ts = a.GetComponentsInChildren<UnityEngine.Transform>(true);
		var on = new bool[ts.Length]; var rot = new UnityEngine.Quaternion[ts.Length]; var pos = new UnityEngine.Vector3[ts.Length]; var size = new UnityEngine.Vector3[ts.Length];
		for (int i = 0; i < ts.Length; i++) { on[i] = ts[i].gameObject.activeSelf; rot[i] = ts[i].localRotation; pos[i] = ts[i].localPosition; size[i] = ts[i].localScale; }
		a.SetBool(flag, true); a.Update(0.3f);
		var what = new string[ts.Length];
		for (int k = 0; k < 6; k++) {
			a.Update(0.37f);
			for (int i = 0; i < ts.Length; i++) {
				string w = what[i] ?? "";
				if (ts[i].gameObject.activeSelf != on[i] && w.IndexOf("o") < 0) w += ts[i].gameObject.activeSelf ? " on" : " off";
				if (UnityEngine.Quaternion.Angle(ts[i].localRotation, rot[i]) > 1f && w.IndexOf("turns") < 0) w += " turns";
				if ((ts[i].localPosition - pos[i]).magnitude > 0.01f && w.IndexOf("moves") < 0) w += " moves";
				if ((ts[i].localScale - size[i]).magnitude > 0.01f && w.IndexOf("scales") < 0) w += " scales";
				what[i] = w;
			}
		}
		string s = b.ModelName + " | " + flag + " | ";
		for (int i = 0; i < ts.Length; i++) if (what[i] != "") s += (ts[i].parent != null ? ts[i].parent.name + "/" : "") + ts[i].name + what[i] + "; ";
		return s;
	}
	public static string DiffAll() { string s = ""; foreach (var b in Placed) s += "#" + Diff(b) + "\n"; return s; }
	public static string ShootAll(string suffix) {
		foreach (var b in Placed) {
			float d = 4.5f + 1.5f * UnityEngine.Mathf.Max(b.BuildingModel.size.x, b.BuildingModel.size.y);
			Shot.Take(b.ModelName.Replace("/", " ") + suffix + " a", b.Center + UnityEngine.Vector3.up, 25f, 42f, d, 40f);
			Shot.Take(b.ModelName.Replace("/", " ") + suffix + " b", b.Center + UnityEngine.Vector3.up, 205f, 30f, d, 40f);
		}
		return "shot " + Placed.Count;
	}
}
