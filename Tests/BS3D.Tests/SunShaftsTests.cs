using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The sun's shafts (#1340, <c>SunShafts.fx</c>, <see cref="SunShafts"/>), with no device: that they are the meadow's, the
    /// desert's (#1434), the mountains' (#1442) and the savanna's (#1435) on a desktop's High and Ultra alone, that a frame
    /// without them is drawn as it was, that they fade before they end as the lens turns, that the march reads the whole way to the sun with no hole in it,
    /// and that each scene's look is set on every frame. How they look is the captures' and the owner's.
    /// </summary>
    public class SunShaftsTests
    {
        //The meadow's sun over a level lens, as the game's lenses are
        private static readonly Vector3 Sun = Vector3.Normalize(new Vector3(-0.55f, 0.53f, -0.65f));

        private static Matrix Projection(float degrees = 47f, float aspect = 16f / 9f) =>
            Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(degrees), aspect, 0.1f, 2000f);

        //The fade for a lens looking along a bearing and an elevation, radians; 0 where there are no shafts
        private static float Fade(float bearing, float up, out SunShafts.Aimed aim)
        {
            Vector3 forward = new(MathF.Sin(bearing) * MathF.Cos(up), MathF.Sin(up), -MathF.Cos(bearing) * MathF.Cos(up));
            Matrix view = Matrix.CreateLookAt(Vector3.Zero, forward, Vector3.Up);
            return SunShafts.TryAim(view, Projection(), Sun, out aim) ? aim.Fade : 0f;
        }

        /// <summary>
        /// The meadow's shafts are the strength the owner asked for: he took them at 3 and wanted them "a tiny bit" weaker, which is
        /// a fifth to a quarter less; at 1.8 they were hardly there on the bark. Seen to fail at 3.
        /// </summary>
        [Fact]
        public void TheMeadowsShaftsAreALittleWeakerThanTheOwnerTookThem()
        {
            Assert.InRange(new MeadowSceneConfig().Shafts.Strength, 3f * 0.75f, 3f * 0.8f);
        }

        /// <summary>
        /// The desert's shafts are a fifth to two fifths weaker than the 1.6 the owner found "somewhat" too strong in play (#1434),
        /// where they fall on the cluster. Seen to fail at 1.6.
        /// </summary>
        [Fact]
        public void TheDesertsShaftsAreWeakerThanTheOwnerFoundThem()
        {
            Assert.InRange(new DesertSceneConfig().Shafts.Strength, 1.6f * 0.6f, 1.6f * 0.8f);
        }

        /// <summary>
        /// Turning the lens right round, at every elevation, never makes the shafts appear or vanish at a step: the fade is
        /// whole while the sun is on the frame, none behind the lens, and moves by a small share of itself for a tenth of a
        /// degree. Seen to fail with the fade cut to a step at the frame's edge and with the lens's back let through.
        /// </summary>
        [Fact]
        public void TheShaftsFadeBeforeTheyEnd()
        {
            const float STEP = MathF.PI / 1800f;
            int whole = 0, none = 0, between = 0;

            for (float up = -1.2f; up <= 1.2f; up += 0.1f)
            {
                float before = Fade(-STEP, up, out _);
                for (float bearing = 0f; bearing < MathHelper.TwoPi; bearing += STEP)
                {
                    float fade = Fade(bearing, up, out SunShafts.Aimed aim);
                    Assert.True(MathF.Abs(fade - before) < 0.02f,
                        FormattableString.Invariant($"at {bearing:0.000} round and {up:0.0} up the shafts jump from {before:0.000} to {fade:0.000}"));
                    before = fade;

                    if (fade <= 0f) { none++; continue; }

                    Assert.True(aim.SunView.Z < 0f, "a sun behind the lens sends shafts");
                    bool onFrame = aim.SunAt.X is >= 0f and <= 1f && aim.SunAt.Y is >= 0f and <= 1f;
                    if (onFrame) { Assert.Equal(1f, fade, 5); whole++; }
                    else between++;
                }
            }

            Assert.True(whole > 100 && between > 100 && none > 1000, $"the sweep saw {whole} whole, {between} fading and {none} without: it shows little");
        }

        /// <summary>
        /// The sun is put where the picture draws it: the shader's own ray through <c>SunAt</c> (<c>ShaftsPS</c>) is the sun's
        /// direction in view space. Seen to fail with the frame's height the wrong way up.
        /// </summary>
        [Fact]
        public void TheShaftsComeFromWhereTheSunIsDrawn()
        {
            Assert.True(Fade(-0.6f, 0.5f, out SunShafts.Aimed aim) > 0f, "the lens chosen does not see the sun");
            Vector2 ndc = new(aim.SunAt.X * 2f - 1f, 1f - aim.SunAt.Y * 2f);
            Vector3 ray = Vector3.Normalize(new Vector3(ndc.X * aim.RayScale.X, ndc.Y * aim.RayScale.Y, -1f));
            Assert.True(Vector3.Distance(ray, aim.SunView) < 1e-4f, $"the ray through the sun's place is {ray}, the sun {aim.SunView}");

            string shader = Repository.WithoutComments(Repository.ShaderText("SunShafts.fx"));
            Assert.Contains("float2 ndc = float2(input.TexCoord.x * 2.0 - 1.0, 1.0 - input.TexCoord.y * 2.0);", shader);
            Assert.Contains("float3 ray = normalize(float3(ndc * RayScale, -1.0));", shader);
        }

        /// <summary>
        /// The march reads the way to the sun with no hole in it: the places of the three nested passes, worked out as
        /// <c>MarchPS</c> steps, are one even run of ratios from the texel itself to <see cref="SunShafts.UNREAD"/>. Even strides
        /// left holes near the sun, which showed as blots on a trunk. Seen to fail with a pass's ratio squared.
        /// </summary>
        [Fact]
        public void TheMarchReadsTheWholeWay()
        {
            string shader = Repository.WithoutComments(Repository.ShaderText("SunShafts.fx"));
            Assert.Contains("float2 at = SunAt + from * left;", shader);
            Assert.Contains("left *= Stride;", shader);

            List<double> places = new() { 1.0 };
            for (int pass = 1; pass <= SunShafts.MARCHES; pass++)
            {
                double ratio = SunShafts.MarchRatio(pass);
                places = places.SelectMany(from => Enumerable.Range(0, SunShafts.MARCH_TAPS).Select(i => from * Math.Pow(ratio, i))).ToList();
            }
            places = places.OrderByDescending(p => p).ToList();

            double step = SunShafts.MarchRatio(SunShafts.MARCHES);
            Assert.Equal(1.0, places[0], 6);
            Assert.Equal(SunShafts.UNREAD, places[^1] * step, 4);
            for (int i = 1; i < places.Count; i++)
                Assert.True(Math.Abs(places[i] / places[i - 1] - step) < 1e-4,
                    FormattableString.Invariant($"the march steps from {places[i - 1]:0.0000} of the way to {places[i]:0.0000}"));
        }

        /// <summary>
        /// What is off the frame is not known, and is not taken for the frame's edge carried on: the march weighs every place by
        /// whether it is on the frame, takes the share on the frame along, and only what is known is compared. With the
        /// sampler's clamp in its place a shaft under the willows blinked with every leaf that crossed the frame's top row, the
        /// sun standing over it. The turn reads a place beyond an edge where its way crosses that edge, for the share of it that
        /// is on the frame: left out of the average whole, it cut every shaft off along an arc just short of the frame's foot.
        /// Seen to fail with the march's weight taken out and with the turn's places dropped at the edge.
        /// </summary>
        [Fact]
        public void TheFramesEdgeIsNotCarriedOn()
        {
            string shader = Repository.WithoutComments(Repository.ShaderText("SunShafts.fx"));
            Assert.Contains("way += left * OnFrame(at) * tex2Dlod(SourceSampler, float4(at, 0, 0)).ba;", Repository.Body(shader, "float4 MarchPS("));
            string turn = Repository.Body(shader, "float4 TurnPS(");
            Assert.Contains("float known = ReadableWay(way);", turn);
            Assert.Contains("around += known * tex2Dlod(SourceSampler, float4(SunAt + way * known, 0, 0)).ba;", turn);
            Assert.DoesNotContain("OnFrame", turn);
            string readable = Repository.Body(shader, "float ReadableWay(");
            Assert.Contains("float last = min(min(leave.x, leave.y), 1.0);", readable);
            Assert.Contains("return last > max(max(enter.x, enter.y), 0.0) ? last : 0.0;", readable);
            Assert.Contains("max(way.r - way.b / max(way.a, 1e-4), 0.0) * KnownWay(input.TexCoord)", Repository.Body(shader, "float4 ShaftsPS("));
        }

        /// <summary>
        /// The mask comes out of the glare's own read of the scene, before anything else is drawn into the head, and out of the
        /// motion blur's copy where the frame has one; a frame without shafts is bright-passed as it was. Seen to fail with the
        /// mask taken after the sharp foreground's glints, whose additive draw writes the head's alpha.
        /// </summary>
        [Fact]
        public void TheMaskIsTheBrightPasss()
        {
            string glare = Repository.Body(Repository.Code(Repository.CoreSource("PostProcessPipeline.cs")), "private void DrawGlare(");
            Assert.Contains("SunShafts shafts = _glareIntensity > 0f ? SunShafts : null;", glare);
            Assert.Contains("shafts != null ? _glareBrightPassSkyTechnique : _glareBrightPassTechnique;", glare);
            int mask = glare.IndexOf("shafts?.TakeMask(_bloomChain[0]);", StringComparison.Ordinal);
            int foreground = glare.IndexOf("if (foreground != null)", StringComparison.Ordinal);
            int draw = glare.IndexOf("shafts?.Draw(_bloomChain[0], _glareIntensity);", StringComparison.Ordinal);
            int up = glare.LastIndexOf("DrawFullScreenQuad(_glareEffect);", StringComparison.Ordinal);
            Assert.True(mask > 0 && mask < foreground, "the mask is taken after the foreground is drawn into the head");
            Assert.True(draw > up, "the shafts are drawn into the head before its pyramid is done");

            string blur = Repository.WithoutComments(Repository.ShaderText("MotionBlur.fx"));
            Assert.Contains("return float4(Finite(scene.rgb), scene.a);", blur);
            Assert.Contains("return float4(sum / weight, centre.a);", blur);
        }

        /// <summary>
        /// They are High and Ultra's on a desktop: the finer meshes, the field's full program, the layer's switch, and an effect
        /// a phone never loads; the meadow, the desert (#1434), the mountains (#1442) and the savanna (#1435) answer with some and no
        /// other scene, and a cloud before the sun ends them. Seen to fail with the finer meshes' gate taken out of any, and with an answer taken out.
        /// </summary>
        [Fact]
        public void OnlyTheFinerTiersDrawTheShafts()
        {
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Match gate = Regex.Match(backdrop, @"private bool DrawsShafts =>([^;]+);");
            Assert.True(gate.Success, "MeadowBackdrop has no DrawsShafts");
            Assert.Equal(new[] { "_shafts != null", "Services.FineMeshes", "_sceneDetail > 0.5f", "(Layers & MeadowLayer.Shafts) != 0" },
                Regex.Split(gate.Groups[1].Value.Trim(), @"\s*&&\s*"));
            Assert.Matches(@"SunShaftsFor\(in SceneFrame frame, float sunlight\) =>\s*DrawsShafts && _shafts\.Aim\(frame, sunlight\) \? _shafts : null;", backdrop);
            Assert.Matches(@"if \(GraphicsSupport\.SunShafts\)\s*_shafts = new SunShafts\(", backdrop);
            Assert.Contains("_shafts?.Dispose();", backdrop);

            foreach (string file in new[] { "DesertBackdrop.cs", "MountainBackdrop.cs", "SavannaBackdrop.cs" })
            {
                string other = Repository.Code(Repository.CoreSource(file));
                Assert.Contains("private bool DrawsShafts => _shafts != null && Services.FineMeshes;", other);
                Assert.Matches(@"SunShaftsFor\(in SceneFrame frame, float sunlight\) =>\s*DrawsShafts && _shafts\.Aim\(frame, sunlight\) \? _shafts : null;", other);
                Assert.Matches(@"if \(GraphicsSupport\.SunShafts\)\s*_shafts = new SunShafts\(", other);
                Assert.Contains("_shafts?.Dispose();", other);
            }

            Assert.Equal(new[] { "DesertBackdrop", "MeadowBackdrop", "MountainBackdrop", "SavannaBackdrop" }, typeof(Backdrop).Assembly.GetTypes()
                .Where(t => t.IsSubclassOf(typeof(Backdrop)) && t.GetMethod(nameof(Backdrop.SunShaftsFor)).DeclaringType == t)
                .Select(t => t.Name).Order());

            Assert.Contains("public static bool SunShafts => !OperatingSystem.IsAndroid();", Repository.Code(Repository.CoreSource("GraphicsSupport.cs")));
            Assert.Contains("virtual SunShafts SunShaftsFor(in SceneFrame frame, float sunlight) => null;", Repository.Code(Repository.CoreSource("Backdrop.cs")));
            Assert.Contains("if (sunlight <= 0f ||", Repository.Code(Repository.CoreSource("SunShafts.cs")));
            Assert.True(MeadowLayer.All.HasFlag(MeadowLayer.Shafts), "the shafts are not among the meadow's layers");
        }

        /// <summary>
        /// A frame without shafts is the frame there was: the dome writes the alpha of 1 it always wrote unless it is told to
        /// mark itself, a phone's program has no mark at all, both hosts tell the sky and the resolve the same answer, and the
        /// ceiling's pane changes its blend in no other frame. Seen to fail with the mark left on by default.
        /// </summary>
        [Fact]
        public void AFrameWithoutThemIsAsItWas()
        {
            string sky = Repository.WithoutComments(Repository.ShaderText("Sky.fx"));
            string desktop = MeadowPollenTests.ForPlatform(sky, opengl: false), phone = MeadowPollenTests.ForPlatform(sky, opengl: true);
            Assert.DoesNotContain("OpenSky", phone);
            Assert.Contains("1.0 - OpenSky)", desktop);

            string pass = Repository.Code(Repository.CoreSource("SkyPass.cs"));
            Assert.Contains("bool marksOpenSky = false)", pass);
            Assert.Contains("_openSkyParam?.SetValue(marks ? 1f : 0f);", pass);

            foreach (string[] host in new[] { new[] { "Game", "BS3DGame.Scene.cs" }, new[] { "Testbed", "Testbed.Draw.cs" } })
            {
                string draw = Repository.Code(host);
                Assert.Contains("_pipeline.SunShafts = shafts;", draw);
                Assert.Contains("marksOpenSky: shafts != null", draw);

                //The Game draws its pane on the Potato path too, which has no pipeline at all, so it asks null-safely: read
                //plainly, a level there crashed as soon as it drew (#1411). The Testbed always has one
                bool game = host[0] == "Game";
                string asked = game ? "_pipeline?.SunShafts" : "_pipeline.SunShafts";
                Assert.Contains($"if ({asked} != null) GraphicsDevice.BlendState = SunShafts.ColourOnlyBlend;", draw);
                Assert.Contains($"if ({asked} != null) GraphicsDevice.BlendState = BlendState.AlphaBlend;", draw);
                if (game) Assert.DoesNotContain("_pipeline.SunShafts != null", draw);
            }

            BlendState plain = BlendState.AlphaBlend, pane = SunShafts.ColourOnlyBlend;
            Assert.Equal(plain.ColorSourceBlend, pane.ColorSourceBlend);
            Assert.Equal(plain.ColorDestinationBlend, pane.ColorDestinationBlend);
            Assert.Equal(plain.ColorBlendFunction, pane.ColorBlendFunction);
            Assert.Equal(ColorWriteChannels.Red | ColorWriteChannels.Green | ColorWriteChannels.Blue, pane.ColorWriteChannels);
        }

        /// <summary>
        /// The clouds' share is the beam alone: none under a whole cloud, where the ground still has the shadow's floor of light,
        /// all of it under a clear sky, and every value between on the way (a cloud crossing the sun dims the shafts, it does not
        /// switch them). Seen to fail with the floor left in.
        /// </summary>
        [Fact]
        public void ACloudTakesTheBeamWhole()
        {
            CloudField clouds = new();
            clouds.SetWeatherImmediately(WeatherPreset.Scattered);
            clouds.Time = 300f;

            int none = 0, whole = 0, between = 0;
            for (float x = -1500f; x < 1500f; x += 7f)
            {
                Vector3 at = new(x, 0f, x * 0.37f);
                float beam = clouds.SunlightThrough(at, Vector3.UnitY), land = clouds.SunlightAt(at, Vector3.UnitY);
                Assert.InRange(beam, 0f, 1f);
                Assert.Equal(land >= 1f, beam >= 1f);
                if (beam <= 1e-4f) { none++; Assert.Equal(clouds.ShadowFloor, land, 3); }
                else if (beam >= 1f) whole++;
                else between++;
            }

            Assert.True(none > 3 && whole > 3 && between > 3, $"{none} points under cloud, {whole} in the sun, {between} between: the sweep shows little");
        }

        /// <summary>
        /// A scene's look reaches the effect on every frame and never where its shafts are made: the content manager hands the
        /// meadow, the desert, the mountains and the savanna the one compiled effect, so a figure set at load would be the last
        /// scene's in all four, and nothing would say so. Seen to fail with either figure's set moved into the constructor, and with a
        /// fifth figure added to the look.
        /// </summary>
        [Fact]
        public void ASceneSetsItsLookEveryFrame()
        {
            string code = Repository.Code(Repository.CoreSource("SunShafts.cs"));
            Assert.DoesNotContain(".SetValue(", Repository.Body(code, "public SunShafts(GraphicsDevice device, Effect effect, SunShaftConfig look)"));

            string mask = Repository.Body(code, "internal void TakeMask(RenderTarget2D head)");
            Assert.Contains("_skyShare.SetValue(_look.SkyShare);", mask);
            Assert.Contains("_shaftFocus.SetValue(_look.Focus);", mask);

            //The strength and the tint ride in the light, which Aim works out for the frame and Draw sets
            Assert.Contains("_look.Tint.ToVector3() * (_look.Strength * sunlight * _aim.Fade)", Repository.Body(code, "public bool Aim(in SceneFrame frame, float sunlight)"));
            Assert.Contains("_shaftColor.SetValue(_light / glareIntensity);", Repository.Body(code, "internal void Draw(RenderTarget2D head, float glareIntensity)"));

            //Every figure of the look is one of those four: a fifth would need its own line here
            string look = Repository.Code(Repository.CoreSource("SunShaftConfig.cs"));
            Assert.Equal(4, Regex.Matches(look, @"\{ get; set; \}").Count);
        }
    }
}
