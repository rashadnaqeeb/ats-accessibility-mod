public static class Shot {
	// Set it after loading this file: Shot.Dir = "Z:/<path to this folder>/out/game/".
	public static string Dir;
	public static int W = 1400, H = 1050;
	// Photograph the point `at` from `yaw`/`pitch` at `dist`, through a copy of the game's own camera settings.
	public static string Take(string name, UnityEngine.Vector3 at, float yaw, float pitch, float dist, float fov) {
		var cam = UnityEngine.Camera.main;
		var t = cam.transform;
		var pos = t.position; var rot = t.rotation; float f = cam.fieldOfView; var target = cam.targetTexture; int mask = cam.cullingMask;
		var rt = new UnityEngine.RenderTexture(W, H, 24);
		var tex = new UnityEngine.Texture2D(W, H, UnityEngine.TextureFormat.RGB24, false);
		try {
			var r = UnityEngine.Quaternion.Euler(pitch, yaw, 0f);
			t.rotation = r; t.position = at - r * UnityEngine.Vector3.forward * dist;
			cam.fieldOfView = fov; cam.targetTexture = rt; cam.cullingMask = mask & ~((1 << 5) | (1 << 10) | (1 << 11));
			cam.Render();
			UnityEngine.RenderTexture.active = rt;
			tex.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0); tex.Apply();
			System.IO.File.WriteAllBytes(Dir + name + ".png", UnityEngine.ImageConversion.EncodeToPNG(tex));
		} finally {
			UnityEngine.RenderTexture.active = null;
			cam.targetTexture = target; cam.fieldOfView = f; cam.cullingMask = mask; t.position = pos; t.rotation = rot;
			UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(tex);
		}
		return name;
	}
	public static string B(string name, int id, float yaw, float pitch, float dist) {
		var b = T.GS.BuildingsService.Buildings[id];
		return Take(name, b.Center + UnityEngine.Vector3.up * 0.8f, yaw, pitch, dist, 40f);
	}
}
