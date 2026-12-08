public static class Menus {
	public static string Dir;
	public static UnityEngine.Camera Cam() { var g = UnityEngine.Object.FindObjectOfType<Eremite.MenuGenerator.MenuMapGenerator>(); return (UnityEngine.Camera)typeof(Eremite.MenuGenerator.MenuMapGenerator).GetField("cam", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(g); }
	// The menu's background as the menu's own camera sees it, without the interface. fov 0 keeps the camera's; a smaller one zooms, turned by x and y degrees.
	public static string Take(string name, float fov, float x, float y) {
		var cam = Cam(); var t = cam.transform; var rot = t.rotation; float f = cam.fieldOfView; var target = cam.targetTexture; int mask = cam.cullingMask;
		var rt = new UnityEngine.RenderTexture(1920, 1080, 24); var tex = new UnityEngine.Texture2D(1920, 1080, UnityEngine.TextureFormat.RGB24, false);
		try {
			if (fov > 0f) { cam.fieldOfView = fov; t.Rotate(y, x, 0f); }
			cam.targetTexture = rt; cam.cullingMask = mask & ~(1 << 5); cam.Render();
			UnityEngine.RenderTexture.active = rt; tex.ReadPixels(new UnityEngine.Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
			System.IO.File.WriteAllBytes(Dir + name + ".png", UnityEngine.ImageConversion.EncodeToPNG(tex));
		} finally { UnityEngine.RenderTexture.active = null; cam.targetTexture = target; cam.cullingMask = mask; cam.fieldOfView = f; t.rotation = rot; UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(tex); }
		return name + " fov " + f;
	}
}
