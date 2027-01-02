using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.BS3D;
using Prazsky.BS3D.GameObjects;
using Prazsky.Core;
using Prazsky.Core.Render;

namespace BS3D.Tools.WindingCheck
{
    /// <summary>
    /// Proves the triangle winding rule (CLAUDE.md "Triangle winding": procedural meshes wind <b>clockwise seen
    /// from outside</b>) mesh by mesh, without looking at a frame (#400).
    /// <para>
    /// It runs the meshes' <b>own constructors</b> — through the objects that own them where those can be built
    /// (the cannon rig, the island, the ceiling plate, the ball set, the forest and savanna scatters), directly
    /// otherwise — on a WARP device (DirectX's software rasteriser: no GPU, no window shown), reads every
    /// vertex and index buffer back, and judges every triangle two independent ways:
    /// </para>
    /// <list type="bullet">
    /// <item><b>Against its own normals.</b> Clockwise from outside means the geometric normal
    /// <c>(b - a) × (c - a)</c> points <i>inward</i>, so against the outward vertex normals the lighting uses it
    /// must come out negative. A triangle where it comes out positive is wound backwards — or its normals are
    /// flipped, which is a shading defect of its own. Works on open sheets too.</item>
    /// <item><b>By signed volume</b>, per welded connected piece that is closed (every edge shared by exactly
    /// two triangles): a correctly wound closed shell encloses a <i>negative</i> volume. This one does not
    /// trust the normals at all, so it catches a piece wound backwards whose normals were flipped to match —
    /// the case that shades right from one side and is culled from the other.</item>
    /// </list>
    /// <para>
    /// A hand-run check, not a gate (its <c>--openness</c> mode is): a few parts are meant to fail it — the sky dome keeps its captured order
    /// on purpose (a dome is seen from inside), the editor's wire box is wound inward on purpose, and the
    /// drain's gold rims are ribbons drawn <c>CullNone</c> with nothing reading their facing. Those are listed in
    /// <see cref="Expected"/> with the reason, and still printed. The other <c>CullNone</c> sheets (palm fronds,
    /// bird wings, the drain's cone and pit) pass it anyway — and the cone and pit must, since
    /// <c>TwoSidedNormals</c> reads <c>SV_IsFrontFace</c>. The winding judgement exits 0 always; <c>--selftest</c> feeds it one
    /// mesh flipped on purpose (and the openness gate a few meshes of known answer) and exits 1 unless every judgement fires on it.
    /// <c>--openness</c> is the other mode, and a gate: whether every mesh is shut (<c>Program.Openness.cs</c>, #974);
    /// <c>--portrait</c> draws one mesh alone for a look at an edge (<c>Program.Portrait.cs</c>).
    /// </para>
    /// <para>
    /// Not covered: the scene grids and heightfields <c>SceneRenderer</c> fills straight into buffers (drawn
    /// <c>CullNone</c>, "the winding is moot on a heightfield"), and the Game's particle quads
    /// (<c>Blasts</c>, <c>Fireworks</c>, <c>Confetti</c>, … all <c>CullNone</c>).
    /// </para>
    /// </summary>
    internal static partial class Program
    {
        /// <summary>
        /// A triangle counts as disagreeing with its normals only past this cosine. Measured (2026-09-25): every
        /// part wound backwards sits at or near 1, and the only triangles between 0.05 and 0.18 are half of each
        /// quad in the baobab's foot flare, where the smoothed normals lean across the crease into the ground
        /// (<c>--detail Wood</c> shows them). Those shade softly, not backwards, and are not reported.
        /// </summary>
        private const float AGREEMENT_COS = 0.25f;

        /// <summary>Positions closer than this are welded when the pieces and the closed edges are found — the
        /// meshes split vertices at every crease and seam.</summary>
        private const float WELD = 1e-4f;

        /// <summary>
        /// Parts that are allowed to fail, by a substring of their path, with the reason. Everything else that
        /// fails is a finding.
        /// </summary>
        private static readonly (string PathPart, string Reason)[] Expected =
        {
            ("SkyDome", "the dome keeps its captured order on purpose: seen from inside (CLAUDE.md)"),
            ("WireBoxMesh", "wound inward on purpose: its faces front the camera inside the outline (its AddBox doc)"),
            ("FunnelRimsMesh", "zero-thickness ribbons drawn CullNone without TwoSidedNormals: no front face is read"),
            ("CavernDripstone(fine)", "every body is shut and its volume is the right way out (CavernDripstoneTests); a few dozen of its 1.3 million triangles lie in the tight fold under a column's fringe, where the normal averaged over the fold faces away from them"),
        };

        private sealed class Part
        {
            public string Path;
            public Vector3[] Positions;
            public Vector3[] Normals;   //null when the declaration has none
            public int[] Indices;
        }

        private sealed class Verdict
        {
            public int Triangles, Degenerate, AgreeInward, AgreeOutward, Undecided;
            public int Pieces, ClosedPieces, ClosedNegative, ClosedPositive, InconsistentEdges;
        }

        [STAThread]
        private static int Main(string[] args)
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            bool selfTest = args.Contains("--selftest");
            bool verbose = args.Contains("--verbose");
            bool openness = args.Contains("--openness");
            bool plant = args.Contains("--plant-open");
            int detailAt = Array.IndexOf(args, "--detail");
            string detail = detailAt >= 0 && detailAt + 1 < args.Length ? args[detailAt + 1] : null;

            using var form = new Form();   //never shown - DirectX only wants a window handle to hang the device on
            GraphicsAdapter.UseDriverType = GraphicsAdapter.DriverType.FastSoftware;
            var pp = new PresentationParameters
            {
                BackBufferWidth = 64, BackBufferHeight = 64, DeviceWindowHandle = form.Handle, IsFullScreen = false
            };
            using var device = new GraphicsDevice(GraphicsAdapter.DefaultAdapter, GraphicsProfile.HiDef, pp);

            if (selfTest) return SelfTest(device) | OpennessSelfTest(device);

            var services = new GameServiceContainer();
            services.AddService(typeof(IGraphicsDeviceService), new DeviceService(device));
            //The compiled effects beside this tool: it references Prazsky.Shaders like the executables do (#618),
            //so its own build puts Content/Shaders here. It read the Testbed's compiled content until then.
            string contentDir = Path.Combine(AppContext.BaseDirectory, "Content");
            if (!File.Exists(Path.Combine(contentDir, "Shaders", "InstancedModel.xnb")))
            {
                Console.Error.WriteLine($"No compiled shaders at {contentDir} - build this project (it references Prazsky.Shaders).");
                return 2;
            }
            var content = new ContentManager(services, contentDir);
            Effect instancing = content.Load<Effect>("Shaders/InstancedModel");

            //The cannon for the landing page (#949): its meshes and figures written out, nothing judged
            int exportAt = Array.IndexOf(args, "--export-cannon");
            if (exportAt >= 0 && exportAt + 1 < args.Length) return ExportCannon(device, instancing, args[exportAt + 1]);

            var parts = new List<Part>();
            foreach ((string name, Func<object> make) in Sources(device, instancing))
            {
                object owner;
                try { owner = make(); }
                catch (Exception e)
                {
                    Console.WriteLine($"  !! {name}: could not be built here ({e.GetType().Name}: {e.Message})");
                    continue;
                }
                Collect(owner, name, parts, new HashSet<object>(ReferenceEqualityComparer.Instance), device);
            }

            int portraitAt = Array.IndexOf(args, "--portrait");
            if (portraitAt >= 0 && portraitAt + 1 < args.Length) return Portrait(device, parts, args[portraitAt + 1], args);

            if (openness) return Openness(parts, verbose, detail, plant);

            //The same buffer reached twice (a mesh shared by two owners) is judged once.
            int findings = 0, expected = 0;
            Console.WriteLine($"{"part",-72} {"tris",6} {"inward",7} {"OUTWARD",8} {"closed",7} {"vol<0",6} {"VOL>0",6}  verdict");
            foreach (Part part in parts)
            {
                Verdict v = Judge(part);
                bool normalsWrong = v.AgreeOutward > 0;
                bool volumeWrong = v.ClosedPositive > 0;
                string reason = Expected.FirstOrDefault(e => part.Path.Contains(e.PathPart)).Reason;
                string verdict = !normalsWrong && !volumeWrong ? "ok"
                    : reason != null ? "expected: " + reason
                    : "BACKWARDS";
                if (verdict == "BACKWARDS") findings++;
                else if (verdict != "ok") expected++;
                if (verbose || verdict != "ok")
                {
                    Console.WriteLine($"{Trim(part.Path, 72),-72} {v.Triangles,6} {v.AgreeInward,7} {v.AgreeOutward,8} " +
                        $"{v.ClosedPieces + "/" + v.Pieces,7} {v.ClosedNegative,6} {v.ClosedPositive,6}  {verdict}" +
                        (part.Normals == null ? " (no normals)" : ""));
                }
                if (detail != null && part.Path.Contains(detail, StringComparison.Ordinal)) Detail(part);
            }
            Console.WriteLine();
            Console.WriteLine($"{parts.Count} parts judged, {parts.Sum(p => p.Indices.Length / 3)} triangles: " +
                $"{findings} wound backwards, {expected} expected exceptions." + (verbose ? "" : " (--verbose lists the ok parts too)"));
            return 0;
        }

        /// <summary>
        /// Every mesh the three executables build, by the object that builds it. Owners are preferred, so the
        /// parameters are the real ones; the meshes built inside <c>SceneRenderer</c>, <c>CityRooftops</c> and the
        /// Game's trophy podium are constructed directly with their call sites' figures, since their owners need
        /// a whole scene.
        /// </summary>
        private static IEnumerable<(string, Func<object>)> Sources(GraphicsDevice d, Effect fx)
        {
            yield return ("CannonRig", () => new CannonRig(d, fx, 5, 1f));
            yield return ("ArenaIsland", () => new ArenaIsland(d, fx, 0.3f));
            yield return ("CeilingPlate", () => { var p = new CeilingPlate(d, fx); p.Fit(7f, 7f); return p; });
            yield return ("BallRenderSet", () => new BallRenderSet(d, fx));
            yield return ("ForestScatterRenderer", () => new ForestScatterRenderer(d, fx, new ForestSceneConfig(), 0.3f));
            //The aurora's wood too (#733): its spruces roll many more, raggeder whorls, so High and Ultra's boughs are laid
            //out by plans the daytime config never makes
            yield return ("ForestScatterRenderer aurora", () => new ForestScatterRenderer(d, fx, new AuroraSceneConfig().Terrain, 0.3f));
            //And the aurora's far stand's spruces (#963, #1282), drawn instanced on the hills
            yield return ("StandSpruceMesh near", () => StandSpruceMesh.Near(d));
            yield return ("StandSpruceMesh far", () => StandSpruceMesh.Far(d));
            //The daytime forest on High and Ultra (#962): what its wood wears (the broadleaves in leaf, the understorey, the ferns),
            //off the forest's own planting, and the far stand's broadleaves at both details (its spruces are the aurora's, above)
            yield return ("ForestDressing", () =>
            {
                var forest = new ForestSceneConfig();
                return new ForestDressing(d, forest, ForestBackdrop.Plant(ForestScatterRenderer.DEFAULT_SEED, forest, out _), ForestScatterRenderer.DEFAULT_SEED);
            });
            foreach (int roll in StandBroadleafMesh.ROLLS)
            {
                yield return ($"StandBroadleafMesh near {roll}", () => StandBroadleafMesh.Near(d, roll));
                yield return ($"StandBroadleafMesh far {roll}", () => StandBroadleafMesh.Far(d, roll));
            }
            //And the palms of the lagoon's far shore (#1218), whose jungle is the broadleaves above
            foreach (int roll in StandPalmMesh.ROLLS) yield return ($"StandPalmMesh {roll}", () => new StandPalmMesh(d, roll));
            yield return ("ForestFireflies", () => new ForestFireflies(d, fx, new ForestSceneConfig(), 0.3f));
            //The forest's lamps round the island (#1166): the pole, its ironwork, the shade's lining and the bulb; and the wind
            //turbine on the hills: the tower with its nacelle and spinner, the rotor, the aviation light
            yield return ("ForestLamps", () => new ForestLamps(d, fx, ForestLampLayout.Plan(new ForestSceneConfig(), null), 0.3f));
            yield return ("ForestTurbineMeshes", () => new ForestTurbineMeshes(d));
            yield return ("SavannaScatter", () => new SavannaScatter(d, new SavannaSceneConfig(), (x, z) => 0f,
                Array.Empty<ScatterSpacing.Footprint>()));
            yield return ("MeadowScatter", () => new MeadowScatter(d, new MeadowSceneConfig(), MeadowScatter.DEFAULT_SEED));
            //High and Ultra's bumblebee and butterfly (#1421), their wings apart from their bodies
            yield return ("MeadowInsectMesh.BeeBody", () => MeadowInsectMesh.BeeBody().Upload(d));
            yield return ("MeadowInsectMesh.BeeWings", () => MeadowInsectMesh.BeeWings().Upload(d));
            yield return ("MeadowInsectMesh.ButterflyBody", () => MeadowInsectMesh.ButterflyBody().Upload(d));
            yield return ("MeadowInsectMesh.ButterflyWings", () => MeadowInsectMesh.ButterflyWings().Upload(d));
            yield return ("VolcanoPlanting", () => new VolcanoPlanting(d, (x, z) => 0f, (x, z) => false,
                new[] { (new Vector3(80f, 0f, 0f), 6f, 4f) }, 6795));
            //The land past the volcano's field (#748): its snags, rubble, woods and village, planted on the real mirror so the
            //masks that decide what stands where are the shipped ones
            yield return ("VolcanoCountryPlanting", () =>
            {
                var volcano = new VolcanoSceneConfig();
                VolcanoCountry country = VolcanoCountry.Of(volcano);
                return new VolcanoCountryPlanting(d, volcano, country, (x, z) => TerrainMirror.Volcano(x, z, volcano, country), 7480);
            });
            yield return ("MoonPlanting", () => new MoonPlanting(d, (x, z) => 0f, new MoonTerrainConfig(), 8125));
            yield return ("PolarPlanting", () => new PolarPlanting(d, (x, z) => 0f, new Vector2(60f, -60f)));
            yield return ("SaucerMesh", () => new SaucerMesh(d));
            //High and Ultra's saucer (#1173, #1174): the seamed hull with its sockets and legs, the bulbs, the antenna, the cabin
            //with its crew, and the glass
            foreach (SaucerFineMesh.Part part in Enum.GetValues<SaucerFineMesh.Part>())
            {
                SaucerFineMesh.Part p = part;
                yield return ($"SaucerFineMesh.{p}", () => new SaucerFineMesh(d, p));
            }
            yield return ("OutbackPlanting", () => new OutbackPlanting(d, (x, z) => 0f, Array.Empty<TerrainMirror.Footprint>(), 7490));
            for (int dome = 1; dome <= 20; dome++)
            {
                int n = dome;
                yield return ($"SkyDome[{n}]", () => new SkyDome(d, n));
            }

            //SceneRenderer's own meshes, at its call sites' figures (TropicalSceneConfig's defaults).
            var tropical = new TropicalSceneConfig();
            for (int m = 0; m < 4; m++)
            {
                int s = m;
                yield return ($"PalmMesh[{s}]", () => new PalmMesh(d, tropical.Palms.TrunkRadius, tropical.Palms.Height,
                    tropical.Palms.FrondLength, 6100 + s));
            }
            for (int m = 0; m < 3; m++)
            {
                int s = m;
                yield return ($"PalmFootMesh[{s}]", () => new PalmFootMesh(d, 6300 + s));
            }
            yield return ("BirdMesh", () => new BirdMesh(d));
            //The cavern's hall (#958): its rock (the shell seen from inside, the lake's bed from above), formations, crystals,
            //glowworms and shafts at Low and Medium's detail, and the Potato path's crystals
            var cavern = new CavernChamber(new CavernSceneConfig());
            yield return ("CavernMeshes(coarse)", () => new CavernMeshes(d, CavernMeshes.Arrays.Build(cavern, CavernGeometry.Detail.Coarse)));
            //High and Ultra's formations (#1460): a mesh of their own, on the plain vertex the tool reads
            yield return ("CavernDripstone(fine)", () =>
            {
                (CavernDripstoneVertex[] sculpted, int[] i) = CavernDripstone.Build(cavern, CavernGeometry.Detail.Fine);
                return new CavernProceduralMesh(d, Array.ConvertAll(sculpted, v => new VertexPositionNormalTexture(v.Position, v.Normal, v.Place)), i);
            });
            yield return ("CavernProceduralMesh(potato cluster)", () =>
            {
                (VertexPositionNormalTexture[] v, int[] i) = CavernGeometry.BuildClusterPlain(cavern.Clusters[0], 0);
                return new CavernProceduralMesh(d, v, i);
            });
            yield return ("FoliageMesh(scrub)", () => new FoliageMesh(d, 1.2f, 1f, 0.8f, 6200, FoliageStyle.Scrub));
            yield return ("GrassTuftMesh", () => new GrassTuftMesh(d, 0.5f, 0.8f, 6230));
            yield return ("DeadwoodMesh", () => new DeadwoodMesh(d, 3f, 0.25f, 6260));
            yield return ("RockMesh(hearth)", () => new RockMesh(d, radius: 0.4f, height: 0.3f, irregularityPhase: 1.7f));
            yield return ("LatheMesh(moss cap)", () => MossCap(d, 1.5f, 1f, 0.57f));
            yield return ("LatheMesh(sea stack)", () => SeaStack(d, -13f));
            yield return ("SphereMesh(beacon)", () => new SphereMesh(d, 1f, 10, 6));

            //CityRooftops' props and the Game's own meshes.
            yield return ("RooftopMesh.Mast", () => RooftopMesh.CreateMast(d, true));
            yield return ("RooftopMesh.Dish", () => RooftopMesh.CreateDish(d, 0.4f));
            yield return ("RooftopMesh.DishRing", () => RooftopMesh.CreateDishRing(d, 0.4f));
            yield return ("RooftopMesh.SectorPole", () => RooftopMesh.CreateSectorPole(d));
            yield return ("RooftopMesh.Hvac", () => RooftopMesh.CreateHvac(d));
            yield return ("BoxMesh(unit)", () => new BoxMesh(d, 1f, 1f, 1f));
            yield return ("WireBoxMesh(editor AABB)", () => new WireBoxMesh(d, 4f, 3f, 2f, 0.05f));
            yield return ("TrophyMesh(plain)", () => new TrophyMesh(d, handles: false));
            yield return ("TrophyMesh(handles)", () => new TrophyMesh(d, handles: true));
            yield return ("TrophyMesh(cut crystal)", () => new TrophyMesh(d, handles: true, cut: true));
            yield return ("CutStoneMesh", () => new CutStoneMesh(d));
            //#827's winners' podium, both materials: the lacquered plinth and blocks, and every piece of gold on them
            foreach (WinnersPodiumMesh.Part part in Enum.GetValues<WinnersPodiumMesh.Part>())
            {
                WinnersPodiumMesh.Part p = part;
                yield return ($"WinnersPodiumMesh.{p}", () => new WinnersPodiumMesh(d, p));
            }
            //#257's crate, every part, at a long crate's proportions and a cube's
            foreach (CrateMesh.Part part in Enum.GetValues<CrateMesh.Part>())
            {
                CrateMesh.Part p = part;
                yield return ($"CrateMesh.{p}(1.2x8x10)", () => new CrateMesh(d, new Vector3(1.2f, 8f, 10f), p));
                yield return ($"CrateMesh.{p}(cube 2)", () => new CrateMesh(d, new Vector3(2f), p));
            }
            //#874's laser emitter, every part (the lens is a closed disc; the housing a closed lathe; the yoke is boxes and a pin)
            foreach (LaserEmitterMesh.Part part in Enum.GetValues<LaserEmitterMesh.Part>())
            {
                LaserEmitterMesh.Part p = part;
                yield return ($"LaserEmitterMesh.{p}", () => new LaserEmitterMesh(d, p));
            }
            //#896's rigging the ceiling plate hangs from: the cable's rod (#1155: rounder than the axle's), the axle's and the
            //wound drum, all closed lathes
            yield return ("CeilingRigging cable", () => CeilingRigging.BuildCable(d));
            yield return ("CeilingRigging rod", () => CeilingRigging.BuildRod(d));
            yield return ("CeilingRigging drum", () => CeilingRigging.BuildDrum(d));
            //The Game's result-page props (compiled into this tool): the party hat's cone bands and trim, and the cup on its podium
            yield return ("PartyHat", () => new BS3D.Effects.PartyHat(d, fx, new CannonRig(d, fx, 5, 1f)));
            yield return ("TrophyPodium", () => new BS3D.Effects.TrophyPodium(d, fx, 0.3f));

            //The Potato path's ball shapes (#863): the desktop's vertex shaders as meshes, at the finest and the coarsest level
            foreach ((int slices, int stacks) in new[] { (64, 32), (14, 7) })
            {
                int sl = slices, st = stacks;
                yield return ($"PotatoKindMesh.Rock({sl}x{st})", () => PotatoKindMesh.Rock(d, 0.5f, sl, st, 0.20f));
                yield return ($"PotatoKindMesh.IceBlock({sl}x{st})", () => PotatoKindMesh.IceBlock(d, 0.5f, sl, st));
            }
            yield return ("PotatoKindMesh.MineStuds", () => PotatoKindMesh.MineStuds(d, 0.5f));

            for (char c = ' '; c < (char)0x180; c++)
            {
                if (c == ' ' || !LetterShapes.Supports(c)) continue;
                char ch = c;
                yield return ($"LetterMesh['{ch}']", () => new LetterMesh(d, ch, 0.12f));

                //#1323: the logo's balloon skins - a lit body, a shell, a mask with its counters filled, a flat badge letter
                yield return ($"BalloonLetterMesh['{ch}'] body", () => new BalloonLetterMesh(d, BalloonSkin.Build(ch, 0.17f, 1f, 0.025f)));
                yield return ($"BalloonLetterMesh['{ch}'] shell", () => new BalloonLetterMesh(d, BalloonSkin.Build(ch, 0.275f, 1f, 0.04f, refine: false)));
                yield return ($"BalloonLetterMesh['{ch}'] mask", () => new BalloonLetterMesh(d, BalloonSkin.Build(ch, 0.255f, 1f, 0.04f, fillCounters: true, refine: false)));
                yield return ($"BalloonLetterMesh['{ch}'] badge", () => new BalloonLetterMesh(d, BalloonSkin.Build(ch, 0.17f, 0.7f, 0.025f)));
            }

            //#929: the wordmark's badge disc at High and Ultra (a closed lathe with a half-round rim)
            yield return ("LatheMesh(wordmark disc)", () => new LatheMesh(d, WordmarkDisc(1.1f, 0.1f), 128));
        }

        /// <summary>TitleWordmark.DiscProfile's profile (#929), which is private there and in the Game.</summary>
        private static List<LathePoint> WordmarkDisc(float radius, float halfThickness)
        {
            const int RIM_STEPS = 16;

            var profile = new List<LathePoint> { new(0f, halfThickness) };
            for (int k = 0; k <= RIM_STEPS; k++)
            {
                float angle = MathHelper.PiOver2 - MathHelper.Pi * k / RIM_STEPS;
                profile.Add(new LathePoint(radius - halfThickness + halfThickness * MathF.Cos(angle), halfThickness * MathF.Sin(angle)));
            }

            profile.Add(new LathePoint(0f, -halfThickness));
            return profile;
        }

        /// <summary>SeaBreakers.StackProfile (#1267), the rock under the platform in the sea scene, which is internal there.</summary>
        private static LatheMesh SeaStack(GraphicsDevice d, float seaLevelY)
        {
            float inside = ArenaIsland.FUNNEL_TOP_RADIUS + 0.2f, outside = ArenaIsland.RADIUS - 1f;
            float top = ArenaIsland.TOP_Y - ArenaIsland.EDGE_HEIGHT + 0.2f, bottom = seaLevelY - 4.2f;
            return new LatheMesh(d, new LathePoint[]
            {
                new(inside, top), new(outside, top, crease: true),
                new(outside - 0.1f, seaLevelY - 1.5f, wobble: 0.6f), new(outside - 0.5f, seaLevelY - 2.9f, wobble: 1f),
                new(outside - 1.8f, bottom, crease: true, wobble: 1f), new(inside, bottom, crease: true), new(inside, top)
            }, 128, 0.5f, irregularityPhase: 1.7f);
        }

        /// <summary>SceneRenderer.BuildMossCap's profile, which is private there.</summary>
        private static LatheMesh MossCap(GraphicsDevice d, float radius, float height, float phase)
        {
            float capRadius = radius * 0.84f, crownY = height * 1.04f, rimY = height * 0.45f;
            var profile = new List<LathePoint>
            {
                new(0f, crownY, crease: true),
                new(capRadius * 0.34f, crownY, wobble: 1f),
                new(capRadius * 0.66f, rimY + (crownY - rimY) * 0.55f, wobble: 1f),
                new(capRadius, rimY, crease: true, wobble: 1f),
                new(capRadius * 0.74f, rimY - 0.18f, wobble: 1f),
                new(0f, rimY - 0.18f)
            };
            return new LatheMesh(d, profile, 16, irregularityAmplitude: capRadius * 0.30f, irregularityPhase: phase);
        }

        private static readonly HashSet<VertexBuffer> Seen = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Walks an owner's fields for meshes: anything that is an <see cref="IProceduralMesh"/>, and any object
        /// holding one index buffer beside a vertex buffer with positions (the sky dome keeps its own). Recurses
        /// into this repository's own types and into arrays, lists and dictionaries of them.
        /// </summary>
        private static void Collect(object o, string path, List<Part> parts, HashSet<object> visited, GraphicsDevice device)
        {
            if (o == null || !visited.Add(o)) return;
            Type t = o.GetType();

            if (o is IProceduralMesh mesh && mesh.VertexBuffer != null && mesh.IndexBuffer != null)
                Add(parts, $"{path} <{t.Name}>", mesh.VertexBuffer, mesh.IndexBuffer);

            if (o is IEnumerable seq && o is not string)
            {
                int i = 0;
                foreach (object item in seq)
                {
                    object value = item;
                    string key = i.ToString(CultureInfo.InvariantCulture);
                    if (item != null && item.GetType().IsGenericType && item.GetType().GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
                    {
                        key = item.GetType().GetProperty("Key").GetValue(item)?.ToString();
                        value = item.GetType().GetProperty("Value").GetValue(item);
                    }
                    if (value != null && IsOurs(value.GetType())) Collect(value, $"{path}[{key}]", parts, visited, device);
                    i++;
                }
                return;
            }

            if (!IsOurs(t)) return;

            var fields = new List<FieldInfo>();
            for (Type walk = t; walk != null && walk != typeof(object); walk = walk.BaseType)
                fields.AddRange(walk.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));

            if (o is not IProceduralMesh)
            {
                var vbs = fields.Where(f => f.FieldType == typeof(VertexBuffer)).Select(f => (VertexBuffer)f.GetValue(o))
                    .Where(vb => vb != null && HasPosition(vb)).ToList();
                var ibs = fields.Where(f => f.FieldType == typeof(IndexBuffer)).Select(f => (IndexBuffer)f.GetValue(o))
                    .Where(ib => ib != null).ToList();
                if (vbs.Count == 1 && ibs.Count == 1) Add(parts, path, vbs[0], ibs[0]);
            }

            foreach (FieldInfo f in fields)
            {
                object value = f.GetValue(o);
                if (value == null || value is GraphicsResource || value is Delegate) continue;
                Type ft = value.GetType();
                bool container = value is IEnumerable && value is not string;
                if (!container && !IsOurs(ft)) continue;
                string name = f.Name.StartsWith("<") ? f.Name.Substring(1, f.Name.IndexOf('>') - 1) : f.Name;
                Collect(value, $"{path}.{name}", parts, visited, device);
            }
        }

        private static bool IsOurs(Type t) =>
            t.Namespace != null && (t.Namespace.StartsWith("Prazsky", StringComparison.Ordinal) || t.Namespace == "BS3D.Effects")
            && !t.IsEnum && !t.IsPrimitive;

        private static bool HasPosition(VertexBuffer vb) =>
            vb.VertexDeclaration.GetVertexElements().Any(e => e.VertexElementUsage == VertexElementUsage.Position && e.UsageIndex == 0);

        private static void Add(List<Part> parts, string path, VertexBuffer vb, IndexBuffer ib)
        {
            if (!Seen.Add(vb)) return;
            parts.Add(Read(path, vb, ib));
        }

        /// <summary>Reads a buffer pair back into positions, normals (when the declaration has a float3 one) and indices.</summary>
        private static Part Read(string path, VertexBuffer vb, IndexBuffer ib)
        {
            AllowReadBack(vb);
            AllowReadBack(ib);
            VertexDeclaration decl = vb.VertexDeclaration;
            int stride = decl.VertexStride;
            var raw = new byte[vb.VertexCount * stride];
            vb.GetData(0, raw, 0, raw.Length, 1);
            VertexElement[] elements = decl.GetVertexElements();
            VertexElement pos = elements.First(e => e.VertexElementUsage == VertexElementUsage.Position && e.UsageIndex == 0);
            VertexElement? nrm = elements.Cast<VertexElement?>().FirstOrDefault(e =>
                e.Value.VertexElementUsage == VertexElementUsage.Normal && e.Value.UsageIndex == 0 &&
                e.Value.VertexElementFormat == VertexElementFormat.Vector3);

            var positions = new Vector3[vb.VertexCount];
            var normals = nrm.HasValue ? new Vector3[vb.VertexCount] : null;
            for (int i = 0; i < vb.VertexCount; i++)
            {
                positions[i] = V3(raw, i * stride + pos.Offset);
                if (normals != null) normals[i] = V3(raw, i * stride + nrm.Value.Offset);
            }

            int[] indices;
            if (ib.IndexElementSize == IndexElementSize.SixteenBits)
            {
                var s = new short[ib.IndexCount];
                ib.GetData(s);
                indices = s.Select(x => (int)(ushort)x).ToArray();
            }
            else
            {
                indices = new int[ib.IndexCount];
                ib.GetData(indices);
            }
            return new Part { Path = path, Positions = positions, Normals = normals, Indices = indices };
        }

        /// <summary>
        /// Every mesh here is uploaded <see cref="BufferUsage.WriteOnly"/>, and MonoGame refuses <c>GetData</c> on
        /// such a buffer with a managed check of its own; the DirectX read-back underneath (a staging copy) does
        /// not care. So the tool flips the managed flag on the buffers it reads — never in the game.
        /// </summary>
        private static void AllowReadBack(GraphicsResource buffer)
        {
            for (Type t = buffer.GetType(); t != null; t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                    if (f.FieldType == typeof(BufferUsage)) f.SetValue(buffer, BufferUsage.None);
            }
        }

        private static Vector3 V3(byte[] raw, int at) =>
            new(BitConverter.ToSingle(raw, at), BitConverter.ToSingle(raw, at + 4), BitConverter.ToSingle(raw, at + 8));

        /// <summary>
        /// <c>--detail &lt;text&gt;</c>: every triangle of a part whose path contains the text that disagrees with
        /// its normals, with the cosine and where it is - to tell a whole piece wound backwards from a few
        /// slivers whose averaged normals lean across a crease.
        /// </summary>
        private static void Detail(Part p)
        {
            for (int t = 0; t < p.Indices.Length / 3; t++)
            {
                int ia = p.Indices[3 * t], ib = p.Indices[3 * t + 1], ic = p.Indices[3 * t + 2];
                Vector3 a = p.Positions[ia], b = p.Positions[ib], c = p.Positions[ic];
                Vector3 g = Vector3.Cross(b - a, c - a);
                if (g.LengthSquared() < 1e-14f || p.Normals == null) continue;
                Vector3 n = p.Normals[ia] + p.Normals[ib] + p.Normals[ic];
                if (n.LengthSquared() < 1e-12f) continue;
                float cos = Vector3.Dot(Vector3.Normalize(g), Vector3.Normalize(n));
                if (cos <= AGREEMENT_COS) continue;
                Vector3 m = (a + b + c) / 3f;
                Console.WriteLine($"    tri {t,6} (v {ia},{ib},{ic})  cos {cos,6:0.000}  area {g.Length() * 0.5f,9:0.00000}  at ({m.X:0.000}, {m.Y:0.000}, {m.Z:0.000})");
            }
        }

        private static Verdict Judge(Part p)
        {
            var v = new Verdict();
            int triangles = p.Indices.Length / 3;
            v.Triangles = triangles;

            //Weld positions so pieces and closed edges are found across split seams.
            var weld = new Dictionary<(long, long, long), int>();
            var welded = new int[p.Positions.Length];
            for (int i = 0; i < p.Positions.Length; i++)
            {
                Vector3 q = p.Positions[i] / WELD;
                var key = ((long)MathF.Round(q.X), (long)MathF.Round(q.Y), (long)MathF.Round(q.Z));
                if (!weld.TryGetValue(key, out int id)) weld[key] = id = weld.Count;
                welded[i] = id;
            }

            var parent = Enumerable.Range(0, weld.Count).ToArray();
            int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }

            var directed = new Dictionary<(int, int), int>();
            var live = new List<int>();
            for (int t = 0; t < triangles; t++)
            {
                int ia = p.Indices[3 * t], ib = p.Indices[3 * t + 1], ic = p.Indices[3 * t + 2];
                Vector3 a = p.Positions[ia], b = p.Positions[ib], c = p.Positions[ic];
                Vector3 g = Vector3.Cross(b - a, c - a);
                int wa = welded[ia], wb = welded[ib], wc = welded[ic];
                if (g.LengthSquared() < 1e-14f || wa == wb || wb == wc || wa == wc) { v.Degenerate++; continue; }
                live.Add(t);
                g.Normalize();

                if (p.Normals != null)
                {
                    Vector3 n = p.Normals[ia] + p.Normals[ib] + p.Normals[ic];
                    if (n.LengthSquared() < 1e-12f) v.Undecided++;
                    else
                    {
                        float cos = Vector3.Dot(g, Vector3.Normalize(n));
                        if (cos < -AGREEMENT_COS) v.AgreeInward++;
                        else if (cos > AGREEMENT_COS) v.AgreeOutward++;
                        else v.Undecided++;
                    }
                }

                parent[Find(wa)] = Find(wb);
                parent[Find(wb)] = Find(wc);
                foreach ((int x, int y) in new[] { (wa, wb), (wb, wc), (wc, wa) })
                    directed[(x, y)] = directed.GetValueOrDefault((x, y)) + 1;
            }

            //Per piece: closed when every directed edge appears exactly once and its reverse exactly once.
            var pieceTris = live.GroupBy(t => Find(welded[p.Indices[3 * t]])).ToList();
            v.Pieces = pieceTris.Count;
            foreach (var piece in pieceTris)
            {
                bool closed = true;
                double volume = 0;
                foreach (int t in piece)
                {
                    int wa = welded[p.Indices[3 * t]], wb = welded[p.Indices[3 * t + 1]], wc = welded[p.Indices[3 * t + 2]];
                    foreach ((int x, int y) in new[] { (wa, wb), (wb, wc), (wc, wa) })
                    {
                        int forward = directed[(x, y)], back = directed.GetValueOrDefault((y, x));
                        if (forward != 1 || back != 1) closed = false;
                        if (forward > 1) v.InconsistentEdges++;
                    }
                    Vector3 a = p.Positions[p.Indices[3 * t]], b = p.Positions[p.Indices[3 * t + 1]], c = p.Positions[p.Indices[3 * t + 2]];
                    volume += Vector3.Dot(a, Vector3.Cross(b, c)) / 6.0;
                }
                if (!closed) continue;
                v.ClosedPieces++;
                if (volume < 0) v.ClosedNegative++;
                else if (volume > 0) v.ClosedPositive++;
            }
            return v;
        }

        /// <summary>
        /// BestPractices §10: a check's answer is evidence only once its failing branch has been seen to fire.
        /// A unit box (closed, outward normals) is judged as built, then with every triangle's winding reversed
        /// (normals untouched), then with the winding AND the normals reversed — the last is the case only the
        /// signed volume can see.
        /// </summary>
        private static int SelfTest(GraphicsDevice device)
        {
            using var box = new BoxMesh(device, 1f, 1f, 1f);
            Part asBuilt = Read("BoxMesh", box.VertexBuffer, box.IndexBuffer);

            Part flipped = Clone(asBuilt, "BoxMesh, winding reversed");
            for (int i = 0; i < flipped.Indices.Length; i += 3)
                (flipped.Indices[i + 1], flipped.Indices[i + 2]) = (flipped.Indices[i + 2], flipped.Indices[i + 1]);

            Part both = Clone(flipped, "BoxMesh, winding and normals reversed");
            for (int i = 0; i < both.Normals.Length; i++) both.Normals[i] = -both.Normals[i];

            Verdict a = Judge(asBuilt), b = Judge(flipped), c = Judge(both);
            Console.WriteLine($"as built:              inward {a.AgreeInward}, outward {a.AgreeOutward}, closed {a.ClosedPieces}/{a.Pieces}, vol<0 {a.ClosedNegative}, vol>0 {a.ClosedPositive}");
            Console.WriteLine($"winding reversed:      inward {b.AgreeInward}, outward {b.AgreeOutward}, closed {b.ClosedPieces}/{b.Pieces}, vol<0 {b.ClosedNegative}, vol>0 {b.ClosedPositive}");
            Console.WriteLine($"winding+normals rev.:  inward {c.AgreeInward}, outward {c.AgreeOutward}, closed {c.ClosedPieces}/{c.Pieces}, vol<0 {c.ClosedNegative}, vol>0 {c.ClosedPositive}");

            bool pass = a.AgreeOutward == 0 && a.ClosedPositive == 0 && a.ClosedNegative > 0
                && b.AgreeOutward == b.Triangles && b.ClosedPositive > 0
                && c.AgreeOutward == 0 && c.ClosedPositive > 0;
            Console.WriteLine(pass ? "selftest: both judgements fire on a flipped box" : "selftest: FAILED");
            return pass ? 0 : 1;
        }

        private static Part Clone(Part p, string path) => new()
        {
            Path = path,
            Positions = (Vector3[])p.Positions.Clone(),
            Normals = (Vector3[])p.Normals?.Clone(),
            Indices = (int[])p.Indices.Clone()
        };

        private static string Trim(string s, int n) => s.Length <= n ? s : "…" + s.Substring(s.Length - n + 1);

        private sealed class DeviceService : IGraphicsDeviceService
        {
            public DeviceService(GraphicsDevice device) => GraphicsDevice = device;
            public GraphicsDevice GraphicsDevice { get; }
#pragma warning disable CS0067
            public event EventHandler<EventArgs> DeviceCreated, DeviceDisposing, DeviceReset, DeviceResetting;
#pragma warning restore CS0067
        }
    }
}
