using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The air over the desert's pyramids (#1111): up to <c>Pyramids.SandTop</c> a face takes the dunes' own haze, so the stone
    /// and the sand round its foot are one colour wherever they meet; over it the dust thins in <c>Pyramids.DustThin</c> and
    /// the group keeps its contrast. Both halves rest on those two figures, held here on the shipped config without a device.
    /// And the far fade that ends the air: at Low too it leaves the feet, and the sand under them, short of the sky (#1424).
    /// </summary>
    public class PyramidAirTests
    {
        private readonly ITestOutputHelper _output;

        public PyramidAirTests(ITestOutputHelper output) => _output = output;

        /// <summary>No sand anywhere under a footprint, read about eight times as finely as <c>SandTop</c> reads it, stands over
        /// it: wherever the sand meets a face, the face is still in the dunes' air.</summary>
        [Fact]
        public void NoSandUnderAnyFootprintStandsOverTheSandTop()
        {
            var config = new DesertSceneConfig();
            float top = Pyramids.SandTop(config);
            float turn = Pyramids.PlanTurn + MathHelper.PiOver4;
            var u = new Vector2(MathF.Cos(turn), MathF.Sin(turn));
            var v = new Vector2(-u.Y, u.X);
            const float FINE = 1.25f;

            float highest = float.MinValue;
            foreach (var (centre, side, _, _) in Pyramids.Placement(config))
            {
                var c = new Vector2(centre.X, centre.Z);
                int n = (int)MathF.Ceiling(side / FINE) + 1;
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        Vector2 at = c + (u * (i / (n - 1f) - 0.5f) + v * (j / (n - 1f) - 0.5f)) * side;
                        highest = MathF.Max(highest, TerrainMirror.Desert(at.X, at.Y, config));
                    }
                }
            }

            _output.WriteLine($"sand top {top:F2}, highest sand under a footprint read finely {highest:F2}");
            Assert.True(highest <= top, $"sand at {highest:F2} stands over the sand top {top:F2}");
        }

        //The most of the dunes' air the dust may lay on the apex of each great pyramid, and on Khufu and Khafre from
        //mid-height up: the two that fill the play view stand clear of the haze over their upper half, and all three keep
        //their tops in the group's own air
        private const float APEX_DUST = 0.15f;
        private const float MID_DUST = 0.1f;

        //The share of the dunes' air a face at this height takes: Pyramid.fx's dust over Pyramids.SandTop
        private static float Dust(float y, float sandTop) => MathF.Exp(-MathF.Max(y - sandTop, 0f) / Pyramids.DustThin);

        /// <summary>The dust takes the foot of Khufu, Khafre and Menkaure, not the pyramid: at each apex it lays at most
        /// <see cref="APEX_DUST"/> of the dunes' air, and on Khufu and Khafre at most <see cref="MID_DUST"/> from mid-height up.
        /// A <c>Pyramids.DustThin</c> long beside them would take the dunes' air up the faces and dissolve them into the murk.
        /// Menkaure, about 1400 out from the play lens where the ground has faded into the sky, takes about half of it at
        /// mid-height and its lower half melts into the horizon with the ground; the queens are let go with the ground round
        /// them.</summary>
        [Fact]
        public void TheDustTakesTheFootOfTheThreeGreatPyramidsNotThePyramid()
        {
            var config = new DesertSceneConfig();
            float top = Pyramids.SandTop(config);
            string[] names = { "Khufu", "Khafre", "Menkaure" };
            int k = 0;
            foreach (var (centre, _, height, _) in Pyramids.Placement(config).Take(3))
            {
                string name = names[k++];
                float apex = Dust(centre.Y + height, top), mid = Dust(centre.Y + 0.5f * height, top);
                _output.WriteLine($"{name}: base {centre.Y:F1}, height {height:F1}, dust at mid-height {mid:F3}, at the apex {apex:F3}");
                Assert.True(apex <= APEX_DUST, $"{name}'s apex takes {apex:F3} of the dunes' air (DustThin {Pyramids.DustThin})");
                if (name != "Menkaure")
                    Assert.True(mid <= MID_DUST, $"{name} takes {mid:F3} of the dunes' air at mid-height (DustThin {Pyramids.DustThin})");
            }
        }

        //The far fade a foot this far out has taken (FarField.fxh's FarFadeToSky): 0 its own colour, 1 the sky behind it
        private static float Faded(Vector2 fade, float distance) => MathHelper.SmoothStep(0f, 1f, (distance - fade.X) / (fade.Y - fade.X));

        //How far from the arena's middle a play lens may stand: the gun at the outer end of its walk (21.5) and the camera
        //behind it (about 12)
        private const float LENS_OUT = 34f;

        /// <summary>
        /// The two pyramids that fill the play view stand on sand at every tier (#1424): seen past the cluster, from the island's far
        /// side, the near side of Khufu's foot and of Khafre's keeps at least a third of its own colour in the far fade the
        /// desert states at Low. The reduced tier's own fade, for a ground that ends at the camera grid, is over before either
        /// begins: the feet and the sand before them were the sky's colour, and the pyramids floated over a white band.
        /// </summary>
        [Fact]
        public void AtLowKhufuAndKhafreStandOnTheSandAndNotOnTheSky()
        {
            var config = new DesertSceneConfig();
            float start = FarField.FadeStart(config.HorizonHazeDistance, FarField.FAR_FADE_START_LATEST);
            Vector2 low = FarField.Fade(start, DesertBackdrop.DESERT_EXTENT, ringDrawn: DesertBackdrop.RING_AT_EVERY_TIER);
            Vector2 withoutRing = FarField.Fade(start, DesertBackdrop.DESERT_EXTENT, ringDrawn: false);

            foreach (var (centre, side, _, _) in Pyramids.Placement(config).Take(2))
            {
                //The middle of its near side, square on to the lens
                float foot = new Vector2(centre.X, centre.Z).Length() - 0.5f * side + LENS_OUT;
                _output.WriteLine($"foot {foot:F0} from the lens: faded {Faded(low, foot):F3} at Low, {Faded(withoutRing, foot):F3} at the grid's own fade");

                Assert.True(Faded(low, foot) <= 2f / 3f, $"a foot {foot:F0} from the lens has gone {Faded(low, foot):F3} into the sky at Low");
                Assert.Equal(1f, Faded(withoutRing, foot));
            }
        }

        /// <summary>
        /// The sand and the feet on it keep one rule at Low (#1424): the dunes' pass and the pyramids' far fade are both given
        /// <c>DesertBackdrop.RING_AT_EVERY_TIER</c>. The pyramids alone drew the last dunes, faded to the sky's colour, as white
        /// shapes in front of them. Neither can be built without a graphics device, so this is read off the source.
        /// </summary>
        [Fact]
        public void TheDunesAndThePyramidsTakeOneRingRule()
        {
            string backdrop = Repository.Code(Repository.CoreSource("DesertBackdrop.cs"));
            Assert.Matches(@"new\s+TerrainPass\([^;]*\)\s*\{\s*RingAtEveryTier\s*=\s*RING_AT_EVERY_TIER\s*\}\s*;", backdrop);
            Assert.Matches(@"new\s+Pyramids\([^;]*,\s*DESERT_EXTENT\s*,\s*RING_AT_EVERY_TIER\s*\)\s*;", backdrop);

            Assert.Matches(@"_farField\.Begin\(\s*_effect\s*,\s*frame\s*,\s*_duneExtent\s*,\s*ringAtEveryTier:\s*_duneRingAtEveryTier\s*\)",
                Repository.Code(Repository.CoreSource("Pyramids.cs")));
        }
    }
}
