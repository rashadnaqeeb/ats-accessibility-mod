// Vendored from WOTR's copy of Loadstar.Net (external/loadstar/bindings/csharp/Loadstar.Net/Native.cs,
// MIT). Only the geometry the audio binding needs: a point and a source's bounds. The navigation
// types are not used by this mod.

using System.Runtime.InteropServices;

namespace Loadstar {
	/// <summary>Mirrors <c>LsVec3</c>. Tile convention: X = column, Z = row, Y = layer.</summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct Vec3 {
		public float X, Y, Z;

		public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }

		public override string ToString() => $"({X}, {Y}, {Z})";
	}

	public enum BoundsKind: uint {
		Point = 0,
		TileRect = 1,
		Box = 2,
		Sphere = 3,
	}

	/// <summary>Mirrors <c>LsBoundsDesc</c> (40 bytes). Build with the static factories.</summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct Bounds {
		public const uint AllLayers = uint.MaxValue;

		public BoundsKind Kind;
		public uint Layer;
		public uint RefId;
		private uint _reserved;
		public Vec3 A;
		public Vec3 B;

		public static Bounds Point(Vec3 position) => new Bounds { Kind = BoundsKind.Point, A = position };
	}
}
