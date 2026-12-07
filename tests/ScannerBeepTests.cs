using System;
using ATSAccessibility.Map.Scanner;
using Xunit;

namespace ATSAccessibility.Tests
{
    // The pure math of tests/scanner_beep_test.lua, on ScanBeepMath.Compute with the Lua's
    // constants: full pan at 12 steps, one semitone per step up, at most 12 semitones, silent at 30.
    // The audio-handle cases (loadAll, the toggle, a missing handle or binding, nil coordinates,
    // silence when origin equals target, the beacon group) belong to the host and are skipped.
    public class ScannerBeepTests
    {
        private static (float Pan, float Pitch, float Volume) Compute(double right, double up, int distance)
        {
            ScanBeepMath.Compute(right, up, distance, 12, 1, 12, 30, out float pan, out float pitch, out float volume);
            return (pan, pitch, volume);
        }

        [Fact]
        public void PlayPanProportionalToColumnDelta()
        {
            var (pan, pitch, _) = Compute(6, 0, 6);
            Assert.Equal(0.5f, pan);
            Assert.Equal(1.0f, pitch);
        }

        [Fact]
        public void PlayPitchOneSemitonePerRow()
        {
            // The Lua's 6 rows from a target south of the origin; here up is +y, so -6.
            var (_, pitch, _) = Compute(0, -6, 6);
            Assert.Equal(Math.Pow(2, -6.0 / 12), pitch, 6);
            (_, pitch, _) = Compute(0, 6, 6);
            Assert.Equal(Math.Pow(2, 6.0 / 12), pitch, 6);
        }

        [Fact]
        public void PlayPanSaturatesPast12Hexes()
        {
            Assert.Equal(1.0f, Compute(30, 0, 30).Pan);
            Assert.Equal(-1.0f, Compute(-30, 0, 30).Pan);
        }

        [Fact]
        public void PlayPitchSaturatesPastOneOctave()
        {
            Assert.Equal(0.5f, Compute(0, -20, 20).Pitch);
            Assert.Equal(2.0f, Compute(0, 20, 20).Pitch);
        }

        [Fact]
        public void PlayVolumeAtSourceIsPureFalloffEnvelope()
        {
            Assert.Equal(1.0f, Compute(1, 0, 0).Volume);
        }

        [Fact]
        public void PlayVolumeFallsLinearlyWithDistance()
        {
            Assert.Equal(0.5f, Compute(15, 0, 15).Volume);
        }

        [Fact]
        public void PlayVolumeClampedAtZeroPastRange()
        {
            Assert.Equal(0f, Compute(60, 0, 60).Volume);
        }
    }
}
