// World map landmarks and seals, spawned on the fields around the Citadel. Pictures: "world NAME".
public static class Wm {
	public static List<UnityEngine.GameObject> Out = new List<UnityEngine.GameObject>();
	public static List<string> Names = new List<string>();
	static int[,] At = { {1,-1,0},{-1,1,0},{1,0,-1},{-1,0,1},{2,-2,0},{-2,2,0},{2,0,-2},{-2,0,2},{0,2,-2},{0,-2,2} };
	public static string Put(int from) {
		foreach (var o in Out) UnityEngine.Object.Destroy(o);
		Out.Clear(); Names.Clear();
		var all = new List<UnityEngine.GameObject>(); var names = new List<string>();
		foreach (var m in T.S.modifiers) if (m.prefab != null) { all.Add(m.prefab); names.Add(m.name); }
		foreach (var s in T.S.worldSeals) { all.Add(s.prefab.gameObject); names.Add("seal " + s.name); }
		for (int i = 0; i < 10 && from + i < all.Count; i++) {
			var f = T.WS.WorldMapService.GetField(new UnityEngine.Vector3Int(At[i,0], At[i,1], At[i,2]));
			var o = UnityEngine.Object.Instantiate(all[from + i], f.transform);
			if (names[from + i].StartsWith("seal")) o.transform.position = f.transform.position;
			o.SetActive(true); Out.Add(o); Names.Add(names[from + i]);
		}
		return "placed " + Out.Count + " of " + all.Count;
	}
	public static string Shoot() {
		for (int i = 0; i < Out.Count; i++) Shot.Take("world " + Names[i], Out[i].transform.position + new UnityEngine.Vector3(0f, 0.15f, -0.2f), 0f, -35f, Names[i].StartsWith("seal") ? 2.6f : 2f, 50f);
		return string.Join(",", Names.ToArray());
	}
}
