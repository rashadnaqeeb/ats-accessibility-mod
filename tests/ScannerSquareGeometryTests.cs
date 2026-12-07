using System;
using ATSAccessibility.Map.Scanner;
using Xunit;

namespace ATSAccessibility.Tests
{
    // SquareGeometry and ScanBearing, in the spirit of tests/hexgeom_test.lua's compass, long-form
    // and bearingInArc cases (the hex geometry itself is another thread's). East is +x, north +y.
    public class ScannerSquareGeometryTests
    {
        private bool _long;
        private readonly SquareGeometry _geometry;

        public ScannerSquareGeometryTests()
        {
            _geometry = new SquareGeometry(new ScanDirectionWords(new FakeScanText(), () => _long));
        }

        private static ScanPos P(int x, int y) => new ScanPos(x, y);

        // ===== Distance =====

        [Fact]
        public void DistanceCountsCursorStepsAlongTheAxes()
        {
            Assert.Equal(0, _geometry.Distance(P(5, 5), P(5, 5)));
            Assert.Equal(3, _geometry.Distance(P(0, 0), P(3, 0)));
            Assert.Equal(7, _geometry.Distance(P(0, 0), P(3, -4))); // not the 4 a diagonal step would give
            Assert.Equal(7, _geometry.Distance(P(3, -4), P(0, 0)));
            Assert.Equal(2, _geometry.Distance(P(-1, -1), P(0, 0)));
        }

        // ===== DirectionString =====

        [Fact]
        public void DirectionStringZeroDeltaIsEmpty()
        {
            Assert.Equal("", _geometry.DirectionString(P(5, 5), P(5, 5)));
        }

        [Fact]
        public void DirectionStringEachAxis()
        {
            Assert.Equal("3e", _geometry.DirectionString(P(0, 0), P(3, 0)));
            Assert.Equal("3w", _geometry.DirectionString(P(0, 0), P(-3, 0)));
            Assert.Equal("2n", _geometry.DirectionString(P(0, 0), P(0, 2)));
            Assert.Equal("2s", _geometry.DirectionString(P(0, 0), P(0, -2)));
        }

        [Fact]
        public void DirectionStringBothAxesEastWestFirst()
        {
            Assert.Equal("3e, 5n", _geometry.DirectionString(P(0, 0), P(3, 5)));
            Assert.Equal("1w, 1s", _geometry.DirectionString(P(4, 4), P(3, 3)));
        }

        [Fact]
        public void DirectionStringLongFormSpellsAndSpaces()
        {
            _long = true;
            Assert.Equal("1 east", _geometry.DirectionString(P(0, 0), P(1, 0)));
            Assert.Equal("3 west, 5 north", _geometry.DirectionString(P(0, 0), P(-3, 5)));
        }

        [Fact]
        public void DirectionStringShortFormIsTheDefault()
        {
            var geometry = new SquareGeometry(new ScanDirectionWords(new FakeScanText(), null));
            Assert.Equal("1e", geometry.DirectionString(P(0, 0), P(1, 0)));
        }

        // ===== CompassString =====

        [Fact]
        public void CompassStringZeroDeltaReturnsEmpty()
        {
            Assert.Equal("", _geometry.CompassString(P(5, 5), P(5, 5)));
        }

        [Fact]
        public void CompassStringEightPoints()
        {
            // One distance (cursor steps) and the nearest compass point.
            Assert.Equal("3e", _geometry.CompassString(P(0, 0), P(3, 0)));
            Assert.Equal("2ne", _geometry.CompassString(P(0, 0), P(1, 1)));
            Assert.Equal("2n", _geometry.CompassString(P(0, 0), P(0, 2)));
            Assert.Equal("2nw", _geometry.CompassString(P(0, 0), P(-1, 1)));
            Assert.Equal("3w", _geometry.CompassString(P(0, 0), P(-3, 0)));
            Assert.Equal("2sw", _geometry.CompassString(P(0, 0), P(-1, -1)));
            Assert.Equal("2s", _geometry.CompassString(P(0, 0), P(0, -2)));
            Assert.Equal("2se", _geometry.CompassString(P(0, 0), P(1, -1)));
        }

        [Fact]
        public void CompassStringBinsEitherSideOfTheBoundaries()
        {
            // The bins change at 22.5 degrees from each axis: 2 east 1 north (26.6) is ne, 3 east 1
            // north (18.4) is e; 1 east 2 north (63.4) is ne, 1 east 3 north (71.6) is n.
            Assert.Equal("3ne", _geometry.CompassString(P(0, 0), P(2, 1)));
            Assert.Equal("4e", _geometry.CompassString(P(0, 0), P(3, 1)));
            Assert.Equal("3ne", _geometry.CompassString(P(0, 0), P(1, 2)));
            Assert.Equal("4n", _geometry.CompassString(P(0, 0), P(1, 3)));
            // Just south of east wraps to e, not to the last bin.
            Assert.Equal("4e", _geometry.CompassString(P(0, 0), P(3, -1)));
            Assert.Equal("3se", _geometry.CompassString(P(0, 0), P(2, -1)));
        }

        [Fact]
        public void CompassStringLongFormDueNorth()
        {
            _long = true;
            Assert.Equal("2 north", _geometry.CompassString(P(0, 0), P(0, 2)));
            Assert.Equal("2 southwest", _geometry.CompassString(P(0, 0), P(-1, -1)));
        }

        // ===== InArc =====

        [Fact]
        public void InArcDueWestPassesWestOnly()
        {
            Assert.True(_geometry.InArc(P(0, 0), P(-3, 0), ScanDirection.West));
            Assert.False(_geometry.InArc(P(0, 0), P(-3, 0), ScanDirection.East));
            Assert.False(_geometry.InArc(P(0, 0), P(-3, 0), ScanDirection.North));
            Assert.False(_geometry.InArc(P(0, 0), P(-3, 0), ScanDirection.South));
        }

        [Fact]
        public void InArcDueEastPassesEastOnly()
        {
            Assert.True(_geometry.InArc(P(0, 0), P(3, 0), ScanDirection.East));
            Assert.False(_geometry.InArc(P(0, 0), P(3, 0), ScanDirection.West));
            Assert.False(_geometry.InArc(P(0, 0), P(3, 0), ScanDirection.North));
            Assert.False(_geometry.InArc(P(0, 0), P(3, 0), ScanDirection.South));
        }

        [Fact]
        public void InArcDueNorthPassesNorth()
        {
            Assert.True(_geometry.InArc(P(0, 0), P(0, 2), ScanDirection.North));
            Assert.False(_geometry.InArc(P(0, 0), P(0, 2), ScanDirection.South));
            Assert.False(_geometry.InArc(P(0, 0), P(0, 2), ScanDirection.East));
        }

        [Fact]
        public void InArcDueSouthPassesSouth()
        {
            Assert.True(_geometry.InArc(P(0, 0), P(0, -2), ScanDirection.South));
            Assert.False(_geometry.InArc(P(0, 0), P(0, -2), ScanDirection.North));
            Assert.False(_geometry.InArc(P(0, 0), P(0, -2), ScanDirection.West));
        }

        // The hex test's 60-degree NE step had no square counterpart; on the square grid an exact
        // diagonal sits on the boundary and belongs to both neighbouring quarters.
        [Fact]
        public void InArcDiagonalBelongsToBothNeighbours()
        {
            Assert.True(_geometry.InArc(P(0, 0), P(1, 1), ScanDirection.North));
            Assert.True(_geometry.InArc(P(0, 0), P(1, 1), ScanDirection.East));
            Assert.False(_geometry.InArc(P(0, 0), P(1, 1), ScanDirection.West));
            Assert.False(_geometry.InArc(P(0, 0), P(1, 1), ScanDirection.South));
            Assert.True(_geometry.InArc(P(0, 0), P(-2, -2), ScanDirection.West));
            Assert.True(_geometry.InArc(P(0, 0), P(-2, -2), ScanDirection.South));
            Assert.False(_geometry.InArc(P(0, 0), P(-2, -2), ScanDirection.North));
        }

        [Fact]
        public void InArcJustOffTheDiagonalBelongsToOneQuarter()
        {
            Assert.True(_geometry.InArc(P(0, 0), P(2, 1), ScanDirection.East));
            Assert.False(_geometry.InArc(P(0, 0), P(2, 1), ScanDirection.North));
            Assert.True(_geometry.InArc(P(0, 0), P(1, 2), ScanDirection.North));
            Assert.False(_geometry.InArc(P(0, 0), P(1, 2), ScanDirection.East));
            Assert.True(_geometry.InArc(P(0, 0), P(-1, -2), ScanDirection.South));
            Assert.False(_geometry.InArc(P(0, 0), P(-1, -2), ScanDirection.West));
        }

        [Fact]
        public void InArcZeroDeltaAlwaysTrue()
        {
            foreach (ScanDirection direction in Enum.GetValues(typeof(ScanDirection)))
                Assert.True(_geometry.InArc(P(5, 5), P(5, 5), direction));
        }

        // ===== Displacement, names, coordinates =====

        [Fact]
        public void DisplacementIsRightAndUp()
        {
            _geometry.Displacement(P(2, 3), P(5, 1), out double right, out double up);
            Assert.Equal(3, right);
            Assert.Equal(-2, up);
        }

        [Fact]
        public void DirectionNameShortAndLong()
        {
            Assert.Equal("n", _geometry.DirectionName(ScanDirection.North));
            Assert.Equal("e", _geometry.DirectionName(ScanDirection.East));
            Assert.Equal("s", _geometry.DirectionName(ScanDirection.South));
            Assert.Equal("w", _geometry.DirectionName(ScanDirection.West));
            _long = true;
            Assert.Equal("north", _geometry.DirectionName(ScanDirection.North));
            Assert.Equal("west", _geometry.DirectionName(ScanDirection.West));
        }

        [Fact]
        public void CoordinateStringComesFromTheHostOrIsEmpty()
        {
            Assert.Equal("", _geometry.CoordinateString(P(1, 2)));
            var withCoordinates = new SquareGeometry(new ScanDirectionWords(new FakeScanText(), null), p => p.X + " " + p.Y);
            Assert.Equal("1 2", withCoordinates.CoordinateString(P(1, 2)));
        }

        // ===== ScanBearing =====

        private static (double, double) AtDegrees(double degrees)
            => (Math.Cos(degrees * Math.PI / 180), Math.Sin(degrees * Math.PI / 180));

        [Fact]
        public void BearingAngleRunsCounterClockwiseFromEastInZeroToTwoPi()
        {
            Assert.Equal(0, ScanBearing.Angle(1, 0), 9);
            Assert.Equal(Math.PI / 2, ScanBearing.Angle(0, 1), 9);
            Assert.Equal(Math.PI, ScanBearing.Angle(-1, 0), 9);
            Assert.Equal(3 * Math.PI / 2, ScanBearing.Angle(0, -1), 9); // not -pi/2
        }

        [Fact]
        public void BearingPointBinsEachEighthAroundTheCircle()
        {
            var points = new[] { "e", "ne", "n", "nw", "w", "sw", "s", "se" };
            for (int i = 0; i < 8; i++)
            {
                double centre = i * 45;
                var (r, u) = AtDegrees(centre);
                Assert.Equal(points[i], ScanBearing.Point(r, u));
                (r, u) = AtDegrees(centre - 22.4);
                Assert.Equal(points[i], ScanBearing.Point(r, u));
                (r, u) = AtDegrees(centre + 22.4);
                Assert.Equal(points[i], ScanBearing.Point(r, u));
            }
        }

        [Fact]
        public void BearingPointChangesAtTheBoundaries()
        {
            var (r, u) = AtDegrees(22.4);
            Assert.Equal("e", ScanBearing.Point(r, u));
            (r, u) = AtDegrees(22.6);
            Assert.Equal("ne", ScanBearing.Point(r, u));
            (r, u) = AtDegrees(337.4);
            Assert.Equal("se", ScanBearing.Point(r, u));
            (r, u) = AtDegrees(359);
            Assert.Equal("e", ScanBearing.Point(r, u)); // the last bin wraps back to e
        }

        [Fact]
        public void BearingInArcQuartersTileTheCircle()
        {
            // Every bearing falls in at least one quarter, and only a diagonal falls in two.
            foreach (ScanDirection direction in Enum.GetValues(typeof(ScanDirection)))
                Assert.True(ScanBearing.InArc(0, 0, direction));
            for (int degrees = 0; degrees < 360; degrees++)
            {
                var (r, u) = AtDegrees(degrees);
                int count = 0;
                foreach (ScanDirection direction in Enum.GetValues(typeof(ScanDirection)))
                    if (ScanBearing.InArc(r, u, direction)) count++;
                Assert.Equal(degrees % 90 == 45 ? 2 : 1, count);
            }
        }

        [Fact]
        public void BearingInArcCentresAreTheCompassDirections()
        {
            Assert.True(ScanBearing.InArc(1, 0, ScanDirection.East));
            Assert.True(ScanBearing.InArc(0, 1, ScanDirection.North));
            Assert.True(ScanBearing.InArc(-1, 0, ScanDirection.West));
            Assert.True(ScanBearing.InArc(0, -1, ScanDirection.South));
            var (r, u) = AtDegrees(44);
            Assert.True(ScanBearing.InArc(r, u, ScanDirection.East));
            Assert.False(ScanBearing.InArc(r, u, ScanDirection.North));
            (r, u) = AtDegrees(316); // 44 degrees below east: still the east quarter
            Assert.True(ScanBearing.InArc(r, u, ScanDirection.East));
            Assert.False(ScanBearing.InArc(r, u, ScanDirection.South));
        }
    }
}
