// Puts the game's own camera over the studio, so effects that only run in view keep running.
public static class Live {
	public static string Look() {
		var c = UnityEngine.Object.FindObjectOfType<Eremite.View.Cameras.CameraController>();
		c.enabled = false;
		var cam = UnityEngine.Camera.main;
		cam.transform.rotation = UnityEngine.Quaternion.Euler(60f, 0f, 0f);
		cam.transform.position = new UnityEngine.Vector3(44f, 0f, 38f) - cam.transform.rotation * UnityEngine.Vector3.forward * 42f;
		return "camera " + cam.transform.position;
	}
	public static string On() {
		int n = 0;
		foreach (var b in Studio.Placed) foreach (var a in b.GetComponentsInChildren<UnityEngine.Animator>())
			foreach (var p in a.parameters) if (p.name == "Production" || p.name == "Inhabited") { a.cullingMode = UnityEngine.AnimatorCullingMode.AlwaysAnimate; a.SetBool(p.name, true); n++; }
		return "on " + n;
	}
	public static string Shoot() {
		foreach (var b in Studio.Placed) {
			Studio.Frame("live " + b.ModelName.Replace("/", " ") + " a", b.gameObject, 25f, 28f);
			Studio.Frame("live " + b.ModelName.Replace("/", " ") + " b", b.gameObject, 205f, 25f);
		}
		return "shot " + Studio.Placed.Count;
	}
}
