using System;
using System.Linq;
using ATSAccessibility.Map;
using Xunit;

namespace ATSAccessibility.Tests {
	/// <summary>The world map's hex arithmetic. Cases ported from the Civ V mod's hexgeom_test,
	/// turned to a flat-topped grid, where they apply (this map does not wrap).</summary>
	public class HexMathTests {
		private static string Path(int dx, int dz) {
			var counts = HexMath.Decompose(dx, dz);
			return string.Join(", ", Enumerable.Range(0, 6).Where(i => counts[i] > 0)
				.Select(i => counts[i] + HexMath.Steps[i].Id));
		}

		private static string Bearing(int dx, int dz) {
			int point = HexMath.CompassPoint(dx, dz);
			return point < 0 ? "" : HexMath.Distance(dx, dz) + HexMath.Compass[point];
		}

		[Fact]
		public void Every_step_is_a_cube_unit_and_they_sum_to_nothing() {
			foreach (var s in HexMath.Steps) {
				Assert.Equal(0, s.X + s.Y + s.Z);
				Assert.Equal(1, HexMath.Distance(s.X, s.Z));
			}
			Assert.Equal(0, HexMath.Steps.Sum(s => s.X));
			Assert.Equal(0, HexMath.Steps.Sum(s => s.Z));
		}

		[Fact]
		public void Steps_lie_on_the_screen_where_their_names_say() {
			// Flat-topped: north is straight up, the others 60 degrees apart, clockwise.
			double[] degrees = { 90, 30, 330, 270, 210, 150 };
			for (int i = 0; i < 6; i++) {
				var s = HexMath.Steps[i];
				double angle = HexMath.BearingAngle(s.X, s.Z).Value * 180 / Math.PI;
				Assert.Equal(degrees[i], angle, 6);
			}
		}

		[Fact]
		public void Opposite_steps_cancel() {
			for (int i = 0; i < 3; i++) {
				var a = HexMath.Steps[i];
				var b = HexMath.Steps[i + 3];
				Assert.Equal(0, a.X + b.X);
				Assert.Equal(0, a.Z + b.Z);
			}
		}

		[Fact]
		public void No_displacement_decomposes_to_nothing() {
			Assert.Equal("", Path(0, 0));
			Assert.Equal(0, HexMath.Distance(0, 0));
		}

		[Fact]
		public void A_single_step_is_itself() {
			foreach (var s in HexMath.Steps) Assert.Equal("1" + s.Id, Path(s.X, s.Z));
		}

		[Fact]
		public void A_run_along_one_axis_is_one_part() {
			Assert.Equal("4n", Path(0, 4));
			Assert.Equal("3se", Path(3, -3));
			Assert.Equal("20sw", Path(-20, 0));
		}

		[Fact]
		public void A_displacement_between_two_axes_uses_both_in_clockwise_order() {
			var n = HexMath.Steps[HexMath.N];
			var ne = HexMath.Steps[HexMath.NE];
			Assert.Equal("2n, 3ne", Path(2 * n.X + 3 * ne.X, 2 * n.Z + 3 * ne.Z));
			var nw = HexMath.Steps[HexMath.NW];
			// North is spoken before north-west: the order is fixed, whichever pair spans it.
			Assert.Equal("1n, 4nw", Path(n.X + 4 * nw.X, n.Z + 4 * nw.Z));
		}

		[Fact]
		public void The_parts_of_a_decomposition_add_up_to_the_distance() {
			for (int dx = -6; dx <= 6; dx++)
				for (int dz = -6; dz <= 6; dz++) {
					var counts = HexMath.Decompose(dx, dz);
					Assert.Equal(HexMath.Distance(dx, dz), counts.Sum());
					Assert.True(counts.Count(c => c > 0) <= 2);
					Assert.Equal(dx, Enumerable.Range(0, 6).Sum(i => counts[i] * HexMath.Steps[i].X));
					Assert.Equal(dz, Enumerable.Range(0, 6).Sum(i => counts[i] * HexMath.Steps[i].Z));
				}
		}

		[Fact]
		public void Compass_bearing_of_no_displacement_is_empty() {
			Assert.Equal("", Bearing(0, 0));
		}

		[Fact]
		public void Compass_bearing_along_a_step_keeps_its_name_except_the_diagonals() {
			Assert.Equal("3n", Bearing(0, 3));
			Assert.Equal("3s", Bearing(0, -3));
			// A hex "north-east" lies 30 degrees above east, nearer the compass's north-east (45)
			// than its east (0).
			Assert.Equal("1ne", Bearing(1, 0));
			Assert.Equal("1nw", Bearing(-1, 1));
			Assert.Equal("1se", Bearing(1, -1));
			Assert.Equal("1sw", Bearing(-1, 0));
		}

		[Fact]
		public void A_zigzag_lands_due_east_or_west() {
			// North-east then south-east is two columns right on one row: due east, which no
			// single step is.
			Assert.Equal("2e", Bearing(2, -1));
			Assert.Equal("2w", Bearing(-2, 1));
		}

		[Fact]
		public void Coordinates_put_a_diagonal_step_on_a_half_row() {
			HexMath.Coordinates(0, 0, out double x, out double y);
			Assert.Equal((0.0, 0.0), (x, y));
			HexMath.Coordinates(0, 1, out x, out y);     // north
			Assert.Equal((0.0, 1.0), (x, y));
			HexMath.Coordinates(1, 0, out x, out y);     // north-east
			Assert.Equal((1.0, 0.5), (x, y));
			HexMath.Coordinates(1, -1, out x, out y);    // south-east
			Assert.Equal((1.0, -0.5), (x, y));
			HexMath.Coordinates(-1, 0, out x, out y);    // south-west
			Assert.Equal((-1.0, -0.5), (x, y));
			HexMath.Coordinates(2, -1, out x, out y);    // two columns east on the same row
			Assert.Equal((2.0, 0.0), (x, y));
		}
	}
}
