using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// What of a scene's backdrop the Potato path draws (#829): its ground (<see cref="PotatoTerrainMesh"/>) and its
    /// static scatter, every piece an <see cref="InstancedModelRenderer"/> on the Potato effect lit at the vertex through
    /// <c>PotatoVertexLit</c> (<see cref="InstancedModelRenderer.PotatoVertexLit"/>: the backdrop is a third of the
    /// frame's pixels) by the host's sky rig like the island (the host enrols <see cref="Renderers"/>).
    /// Nothing per pixel: a scene's cost here is its vertices, which V3D's binning pays for every vertex handed over
    /// (#804), so a scatter is the desktop's Low tier (the detail buckets left out) and the ground a coarse grid.
    /// <see cref="For"/> says which scenes have one; the rest keep the dome's gradient. Each scene's factory and what only
    /// it uses stand in <c>PotatoBackdrop.&lt;Scene&gt;.cs</c> (#1315); this file holds the class, its draw and what two
    /// scenes or the draw share.
    /// </summary>
    public sealed partial class PotatoBackdrop : IDisposable
    {
        private readonly List<InstancedModelRenderer> _renderers = new();
        //One draw: its renderer, its instances (a city's are the visible set, prepared per frame), its cull and its glow
        private sealed class DrawItem
        {
            public InstancedModelRenderer Renderer;
            public ModelInstance[] Instances;
            public bool TwoSided;
            public Vector3? Glow;
            public Func<ICamera, int> Prepare;
            public bool MirrorsSky;
            public float? HazeReach;
            public Action<DrawItem, float> Animate;
        }

        private readonly List<DrawItem> _draws = new();
        private readonly List<IDisposable> _owned = new();
        private readonly GraphicsDevice _device;

        /// <summary>Every renderer here, for the host's sky-lit enrolment.</summary>
        public IReadOnlyList<InstancedModelRenderer> Renderers => _renderers;

        /// <summary>How many vertices the backdrop hands V3D a frame, the price #829 measures a scene by.</summary>
        public int VertexCount { get; private set; }

        /// <summary>
        /// How far the open ground round the island reaches (<see cref="City.OpenRadius"/>, #1039): the city's clearing on a
        /// city's backdrop, infinite on every other, which has nothing standing near enough for the menu's orbit to meet.
        /// </summary>
        public float OpenRadius { get; private set; } = float.PositiveInfinity;

        /// <summary>The same per draw, for the load line: instances x the mesh's vertices, in draw order.</summary>
        public string Census => string.Join(", ", _census);
        private readonly List<string> _census = new();

        private PotatoBackdrop(GraphicsDevice device)
        {
            _device = device;
        }

        /// <summary>
        /// The backdrop of <paramref name="scene"/>, or null for a scene that has none on this path yet. The savanna
        /// (#829's first): the terrain of <see cref="TerrainMirror.Savanna"/> in a blend of the grass's two colours, and
        /// <see cref="SavannaScatter"/>'s trees, scrub, mounds, rocks and logs as the desktop's Low tier plants them. The
        /// desert: its dunes (<see cref="TerrainMirror.Desert"/>) in the sand's two colours, nothing planted. The meadow:
        /// its field uncut (<see cref="TerrainMirror.MeadowGround"/>: no groove, no crater) in its grass, and <see cref="MeadowScatter"/>'s
        /// oaks, the fence and the rest. The mountains: the range of <see cref="TerrainMirror.Mountain"/> as two grids
        /// over one field, snow where the desktop's rule lays it and rock where not. The Moon: the plain of
        /// <see cref="TerrainMirror.Moon"/> in the regolith's grey and <see cref="MoonPlanting"/>'s boulders. The volcano: the
        /// cone of <see cref="TerrainMirror.VolcanoCone"/> in its basalt (none of the country past the field, #748), with
        /// <see cref="VolcanoLava"/>'s rivers as glowing ribbons and the lake in its crater - the rivers the lamps of #795 already ride.
        /// </summary>
        /// <param name="seedOffset">The scene's roll for the launch, the desktop's <c>SceneRenderer</c> seed: the Moon's
        /// boulders and the volcano's rivers fall where the desktop's would, and the rivers where the Potato lamps run.</param>
        /// <param name="cityConfig">The host's city config, its seeds already rolled for the launch: the two cities
        /// (<see cref="SceneKind.City"/>, <see cref="SceneKind.NeonCity"/>) are <see cref="City"/>'s towers and cornices
        /// as the desktop lays them out, one unit box each in the facade's colour with windows from a baked tile (#1044), over
        /// the street level as a plane of asphalt.</param>
        public static PotatoBackdrop For(SceneKind scene, GraphicsDevice graphicsDevice, Effect potatoEffect, float holeRadius, int seedOffset,
            CitySceneConfig cityConfig = null)
        {
            PotatoBackdrop backdrop = scene switch
            {
                SceneKind.Savanna => Savanna(graphicsDevice, potatoEffect, holeRadius),
                SceneKind.Desert => Desert(graphicsDevice, potatoEffect, holeRadius),
                SceneKind.Meadow => Meadow(graphicsDevice, potatoEffect, holeRadius),
                SceneKind.Mountain => Mountain(graphicsDevice, potatoEffect, holeRadius),
                SceneKind.Moon => Moon(graphicsDevice, potatoEffect, holeRadius, seedOffset),
                SceneKind.Volcano => Volcano(graphicsDevice, potatoEffect, holeRadius, seedOffset),
                SceneKind.City when cityConfig != null => CityOf(graphicsDevice, potatoEffect, cityConfig, neon: false),
                SceneKind.NeonCity when cityConfig != null => CityOf(graphicsDevice, potatoEffect, cityConfig, neon: true),
                SceneKind.Cavern => Cavern(graphicsDevice, potatoEffect, seedOffset),
                SceneKind.Grid => Grid(graphicsDevice, potatoEffect, holeRadius, seedOffset),
                SceneKind.Circus => BigTop(graphicsDevice, potatoEffect, holeRadius),
                SceneKind.Space => Space(graphicsDevice, potatoEffect),
                SceneKind.Aurora => Aurora(graphicsDevice, potatoEffect, holeRadius, seedOffset),
                SceneKind.Dream => Dream(graphicsDevice, potatoEffect),
                _ => null,
            };

            if (backdrop != null)
            {
                //What Solids builds the scene's outline for (#1345)
                (backdrop._builtScene, backdrop._builtSeedOffset, backdrop._builtCityConfig, backdrop._builtHoleRadius) =
                    (scene, seedOffset, cityConfig, holeRadius);

                backdrop.HazeReach = HazeReachOf(scene);
                //The aurora stands in its void, so the dome's horizon is not its sky: its hills recede into the desktop's mist
                if (scene == SceneKind.Aurora) backdrop._hazeOwn = new AuroraSceneConfig().Mist.Color.ToVector3();
                //The cavern stands in its rock, and its fog is the dark blue-violet the desktop's walls recede into
                if (scene == SceneKind.Cavern) backdrop._hazeOwn = new CavernSceneConfig().Rock.FogColor.ToVector3();
                if (scene == SceneKind.Desert)
                {
                    //Desert.fx's murk: the erg's own dust-hazed skyline, the horizon carried towards the sand's hue
                    var desert = new DesertSceneConfig();
                    backdrop._hazeHue = desert.SandColor.ToVector3();
                    backdrop._hazeWarmth = desert.HazeWarmth;
                }
                backdrop._hazeColor = potatoEffect.Parameters["HazeColor"];
                backdrop._hazeInverseReach = potatoEffect.Parameters["HazeInverseReach"];
            }

            return backdrop;
        }

        /// <summary>
        /// How far the scene's ground melts into its skyline (#1044, <c>PotatoModel.fx</c>'s <c>HazeAt</c>): the desktop
        /// scene's own <c>HorizonHazeDistance</c>, read from its config. The two cities have none on the desktop, whose fog
        /// stands in. Theirs here (<see cref="CITY_HAZE_REACH"/>, <see cref="NEON_HAZE_REACH"/>) were set by eye on the Pi's
        /// captures, so that the last rank of towers 250 units out reads as distance. The aurora's is its mist's
        /// (<see cref="AuroraHazeReach"/>), the cavern's its fog's (<see cref="CavernHazeReach"/>). Zero for any other scene
        /// that stands in its void, whose dark is its own.
        /// </summary>
        public static float HazeReachOf(SceneKind scene) => scene switch
        {
            SceneKind.Savanna => new SavannaSceneConfig().HorizonHazeDistance,
            SceneKind.Desert => new DesertSceneConfig().HorizonHazeDistance,
            SceneKind.Meadow => MEADOW_HAZE_REACH,
            SceneKind.Mountain => new MountainSceneConfig().HorizonHazeDistance,
            SceneKind.Volcano => new VolcanoSceneConfig().HorizonHazeDistance,
            SceneKind.City => CITY_HAZE_REACH,
            SceneKind.NeonCity => NEON_HAZE_REACH,
            SceneKind.Aurora => AuroraHazeReach(new AuroraSceneConfig()),
            SceneKind.Cavern => CavernHazeReach(new CavernSceneConfig()),
            _ => 0f,
        };

        /// <summary>
        /// The cavern's fog (#1044): <c>Cavern.fx</c>'s exponential distance fog (<see cref="CavernRockConfig.FogDensity"/>)
        /// as this path's square law, matched where it veils the hall's far end (<see cref="CAVERN_FOG_MATCH"/>).
        /// </summary>
        public static float CavernHazeReach(CavernSceneConfig config) => HazeReachMatching(config.Rock.FogDensity, CAVERN_FOG_MATCH);

        //How far from the arena the cavern's fog is matched: past the long axis of a hall of the config's 180 at its 1.3
        private const float CAVERN_FOG_MATCH = 250f;

        //The reach whose (distance / reach)^2 veils as much at distance as an exponential fog of density does
        private static float HazeReachMatching(float density, float distance) => distance / MathF.Sqrt(1f - MathF.Exp(-density * distance));

        /// <summary>
        /// The aurora's haze (#1044): the desktop's is an optical depth a unit of path (<see cref="AuroraMistConfig.Haze"/>,
        /// SceneFog.fxh), this path's a square of the distance over a reach; the reach is where the two veil the far stand's
        /// last ridge alike (<see cref="AuroraFarStandConfig.OuterRadius"/>).
        /// </summary>
        public static float AuroraHazeReach(AuroraSceneConfig config)
        {
            return HazeReachMatching(config.Mist.Haze, config.FarStand.OuterRadius);
        }

        /// <summary>The day city's and the neon city's haze, by eye (<see cref="HazeReachOf"/>).</summary>
        public const float CITY_HAZE_REACH = 600f, NEON_HAZE_REACH = 450f;

        /// <summary>
        /// The meadow's haze here: the desktop's figure before #1348. The desktop pushed its own out to 1100, where its far
        /// ring and its last fade still hide where the land ends; the Pi's meadow ends at <see cref="SAVANNA_EXTENT"/> with
        /// neither, and at 1100 the ground there would be a fifth haze and stop against the sky (at 580 it is two thirds).
        /// </summary>
        internal const float MEADOW_HAZE_REACH = 580f;

        /// <summary>How far the ground melts into the skyline (<see cref="HazeReachOf"/>), 0 for none.</summary>
        public float HazeReach { get; private set; }

        private EffectParameter _hazeColor, _hazeInverseReach;

        //The desert's murk (Desert.fx): the hue the horizon is carried towards and how far; none elsewhere
        private Vector3 _hazeHue;
        private float _hazeWarmth;

        //A haze of the scene's own colour, whatever the dome: the aurora's mist, the cavern's fog
        private Vector3? _hazeOwn;

        /// <summary>
        /// What the far ground melts into, linear: the dome's horizon as the dome DRAWS it (<see cref="SkyDome.DrawnLinearAt"/>,
        /// #551). The rig's horizon is an average over the capture's bottom fifth and can be another hue: under the mountains'
        /// and the desert's dome it is teal where the dome draws lilac-grey, and the far ridges and dunes stood against the
        /// sky as a teal band (Desert.fx records the same). The desert carries it on towards the sand's hue, at the horizon's
        /// own brightness, as Desert.fx's murk does. The aurora and the cavern, which have no dome, recede into their
        /// mist's and their fog's colours.
        /// </summary>
        public Vector3 HazeColorOf(Vector3 drawnHorizon)
        {
            if (_hazeOwn is Vector3 own) return own;
            if (_hazeWarmth <= 0f) return drawnHorizon;

            var luma = new Vector3(0.2126f, 0.7152f, 0.0722f);
            Vector3 hue = _hazeHue / MathF.Max(Vector3.Dot(_hazeHue, luma), 1e-3f);
            return Vector3.Lerp(drawnHorizon, hue * Vector3.Dot(drawnHorizon, luma), _hazeWarmth);
        }

        //The big top's spot beams (#1044), null for any other scene: drawn with the puffs
        private PotatoSpotBeams _beams;

        //How far a body's three sizes breathe about twice the config's size: 1 minus this to 1 plus it
        private const float DREAM_BREATH = 0.45f;

        //The bodies' meshes, in the order Dream lays them out: body i is mesh i % DREAM_BODY_KINDS, the box first
        private const int DREAM_BODY_KINDS = 4;

        /// <summary>
        /// A unit sphere wound as <see cref="SphereMesh"/> is (the poles single vertices, the rings between), each vertex's
        /// texture x <paramref name="share"/> at its point: a blend's or a ramp's share (<see cref="AddBlended"/>).
        /// </summary>
        public static (VertexPositionNormalTexture[] Vertices, int[] Indices) BandedSphere(int rings, int segments, Func<Vector3, float> share)
        {
            float Share(float y) => share(new Vector3(0f, y, 0f));
            var vertices = new VertexPositionNormalTexture[2 + (rings - 1) * segments];
            vertices[0] = new VertexPositionNormalTexture(Vector3.Up, Vector3.Up, new Vector2(Share(1f), 0f));
            for (int ring = 1; ring < rings; ring++)
            {
                float phi = MathHelper.Pi * ring / rings, y = MathF.Cos(phi), r = MathF.Sin(phi);
                for (int segment = 0; segment < segments; segment++)
                {
                    float theta = MathHelper.TwoPi * segment / segments;
                    var n = new Vector3(r * MathF.Cos(theta), y, r * MathF.Sin(theta));
                    vertices[1 + (ring - 1) * segments + segment] = new VertexPositionNormalTexture(n, n, new Vector2(share(n), 0f));
                }
            }
            int bottom = vertices.Length - 1;
            vertices[bottom] = new VertexPositionNormalTexture(Vector3.Down, Vector3.Down, new Vector2(Share(-1f), 0f));

            var indices = new List<int>(segments * 6 * rings);
            for (int segment = 0; segment < segments; segment++)
            {
                indices.Add(0); indices.Add(1 + segment); indices.Add(1 + (segment + 1) % segments);
            }
            for (int ring = 0; ring < rings - 2; ring++)
            {
                int upper = 1 + ring * segments, lower = upper + segments;
                for (int segment = 0; segment < segments; segment++)
                {
                    int next = (segment + 1) % segments;
                    indices.Add(upper + segment); indices.Add(lower + segment); indices.Add(upper + next);
                    indices.Add(upper + next); indices.Add(lower + segment); indices.Add(lower + next);
                }
            }
            int last = 1 + (rings - 2) * segments;
            for (int segment = 0; segment < segments; segment++)
            {
                indices.Add(bottom); indices.Add(last + (segment + 1) % segments); indices.Add(last + segment);
            }
            return (vertices, indices.ToArray());
        }

        /// <summary>A sphere's frame with its pole along <paramref name="axis"/> (normalized) and its centre at <paramref name="at"/>.</summary>
        private static Matrix PoleFrame(Vector3 axis, Vector3 at)
        {
            Vector3 right = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up));
            Matrix frame = Matrix.Identity;
            frame.Right = right;
            frame.Up = axis;
            frame.Backward = Vector3.Cross(right, axis);
            frame.Translation = at;
            return frame;
        }

        //The Grid's light cycles (#1044), null for any other scene: their walls are drawn with the puffs
        private PotatoLightCycles _cycles;

        /// <summary>
        /// One kind of part of something that moves (#1044: a light cycle, the saucer): <paramref name="parts"/> of
        /// <paramref name="mesh"/> in its own frame, carried every frame to where <paramref name="world"/> says it is at the
        /// clock, matte in <paramref name="colour"/> and radiating <paramref name="glow"/>, both linear.
        /// </summary>
        private void AddMovingParts(GraphicsDevice graphicsDevice, Effect potatoEffect, IProceduralMesh mesh, Matrix[] parts, Func<float, Matrix> world,
            Vector3 colour, Vector3 glow, string what)
        {
            var renderer = new InstancedModelRenderer(graphicsDevice, mesh, ColorSpace.LinearToSrgb(colour), potatoEffect) { PotatoVertexLit = true, SpecularAmbientStrength = 0f };
            _owned.Add(renderer);
            _renderers.Add(renderer);
            var instances = new ModelInstance[parts.Length];
            var item = new DrawItem { Renderer = renderer, Instances = instances, Glow = ColorSpace.LinearToSrgb(Vector3.Clamp(glow, Vector3.Zero, Vector3.One)) };
            item.Animate = (draw, time) =>
            {
                Matrix at = world(time);
                for (int k = 0; k < parts.Length; k++) draw.Instances[k] = new ModelInstance(parts[k] * at, OPEN);
            };
            _draws.Add(item);
            VertexCount += mesh.PrimitiveCount * 3 * parts.Length;
            _census.Add($"{what} {parts.Length}x{mesh.PrimitiveCount * 3}");
        }

        //The grids of the scenes whose relief is the backdrop: finer than the open ground's, and the mountains' out to
        //where their haze would be (HorizonHazeDistance 500), the volcano's to the cone's far foot (ConeCenter.Y -
        //ConeRadius is -465), the Moon's past the highland crest (310) where its curvature has closed the horizon
        internal const int RELIEF_CELLS = 96;

        internal const float MOUNTAIN_EXTENT = 600f, VOLCANO_EXTENT = 560f, MOON_EXTENT = 480f;

        //The grid over an open ground: the savanna's HorizonHazeDistance (520) is where the desktop's ground fades into
        //the haze, and the other open scenes reach about as far
        private const int SAVANNA_CELLS = 64;
        internal const float SAVANNA_EXTENT = 480f;

        private static readonly Vector2 SOFT_EDGE = new(0f, 1f);

        //The ribbons over the meadow's grid: a hand over it, and a unit more every 250 units out (the depth buffer's step
        //at 400 units is about a unit, #1044); their steps along their length
        private const float RIBBON_LIFT = 0.35f, RIBBON_LIFT_PER_UNIT = 0.004f;

        //A scatter mesh with more vertices than this is drawn as a blob (#829): the savanna as the desktop plants it is
        //1.2 million vertices a frame (a canopy is 9,000, a termite mound 50,000), and V3D's binning runs the coordinate
        //shader for every vertex handed over (#804), so a far plant is its silhouette - an ellipsoid of its bounding
        //sphere in its own colour, 26 vertices - and only a mesh this small (an acacia's trunk, 960) is itself
        private const int PROXY_OVER_VERTICES = 1200;
        private const int PROXY_SLICES = 8, PROXY_STACKS = 4;
        private const float GROUND_PATCH_RADIUS = 30f;

        /// <param name="colour">The ground's colour as the scene's config gives it, linear; encoded here like a bucket's,
        /// since the renderer's material is sRGB and decoded (the first three grounds were handed linear and came out dark
        /// and, under the dome's reflection, mauve)</param>
        private void AddGround(GraphicsDevice graphicsDevice, Effect potatoEffect, PotatoTerrainMesh mesh, Vector3 colour)
        {
            _owned.Add(mesh);

            //Matte: no dome in it. Schlick's rise reaches the whole dome at a grazing angle whatever the reflectance, and a
            //ground seen from a gun's height is grazing from a few dozen units out - the far rim of the first grids was a
            //white band of sky where the desktop has haze, and the desert's dunes the dome's mauve
            var renderer = new InstancedModelRenderer(graphicsDevice, mesh, ColorSpace.LinearToSrgb(colour), potatoEffect) { PotatoVertexLit = true, SpecularAmbientStrength = 0f };
            _owned.Add(renderer);
            _renderers.Add(renderer);
            _draws.Add(new DrawItem { Renderer = renderer, Instances = new[] { new ModelInstance(Matrix.Identity, new Vector4(0f, 0f, 0f, 1f)) } });
            VertexCount += mesh.PrimitiveCount * 3;
            _census.Add($"ground {mesh.PrimitiveCount * 3}");
        }

        private static readonly Vector4 OPEN = new(0f, 0f, 0f, 1f);

        /// <summary>
        /// A ground of two materials (#1044, <c>PotatoVertexLitBlend</c>): the mesh's blend picks between
        /// <paramref name="low"/> and <paramref name="high"/>, both linear, the pixel crossing from one to the other over
        /// <paramref name="edge"/> of the interpolated share (the mountains' sharp snow, the meadow's soft tones). The renderer is white and the
        /// draw states the two albedos, since the effect is every renderer's.
        /// </summary>
        private void AddBlendedGround(GraphicsDevice graphicsDevice, Effect potatoEffect, PotatoTerrainMesh mesh, Vector3 low, Vector3 high, Vector2 edge)
        {
            _owned.Add(mesh);
            AddBlended(graphicsDevice, potatoEffect, mesh, low, high, edge, "blended ground");
        }

        /// <summary>
        /// Any mesh lit at the vertex in two albedos (linear), <paramref name="low"/> and <paramref name="high"/>, crossed at
        /// the pixel by the share each vertex carries in its texture's x (<c>PotatoVertexLitBlend</c>) over
        /// <paramref name="edge"/>, or at the vertex for a soft ramp (<paramref name="atVertex"/>, <c>PotatoVertexLitRamp</c>);
        /// under <paramref name="instances"/> (the identity when null) and radiating <paramref name="glow"/> if there is one, as
        /// the shader adds a glow, times the albedo. The caller owns the mesh.
        /// </summary>
        private void AddBlended(GraphicsDevice graphicsDevice, Effect potatoEffect, IProceduralMesh mesh, Vector3 low, Vector3 high, Vector2 edge, string what,
            bool atVertex = false, ModelInstance[] instances = null, Vector3? glow = null)
        {
            var renderer = new InstancedModelRenderer(graphicsDevice, mesh, Vector3.One, potatoEffect)
            {
                PotatoVertexLit = true, PotatoVertexBlend = !atVertex, PotatoVertexRamp = atVertex, SpecularAmbientStrength = 0f,
            };
            _owned.Add(renderer);
            _renderers.Add(renderer);

            EffectParameter lowParam = potatoEffect.Parameters["BlendLow"], highParam = potatoEffect.Parameters["BlendHigh"], edgeParam = potatoEffect.Parameters["BlendEdge"];
            instances ??= new[] { new ModelInstance(Matrix.Identity, OPEN) };
            _draws.Add(new DrawItem
            {
                Renderer = renderer,
                Instances = instances,
                Glow = glow.HasValue ? ColorSpace.LinearToSrgb(glow.Value) : null,
                Prepare = _ =>
                {
                    lowParam?.SetValue(low);
                    highParam?.SetValue(high);
                    edgeParam?.SetValue(edge);
                    return instances.Length;
                },
            });
            VertexCount += mesh.PrimitiveCount * 3;
            _census.Add($"{what} {mesh.PrimitiveCount * 3}");
        }

        /// <summary>
        /// Any mesh under any instances, matte and lit at the vertex, in <paramref name="colour"/> and radiating
        /// <paramref name="glow"/> if there is one, both linear as a config gives them.
        /// </summary>
        private void AddPiece(GraphicsDevice graphicsDevice, Effect potatoEffect, IProceduralMesh mesh, ModelInstance[] instances, Vector3 colour, Vector3? glow, string what)
        {
            var renderer = new InstancedModelRenderer(graphicsDevice, mesh, ColorSpace.LinearToSrgb(colour), potatoEffect) { PotatoVertexLit = true, SpecularAmbientStrength = 0f };
            _owned.Add(renderer);
            _renderers.Add(renderer);
            _draws.Add(new DrawItem { Renderer = renderer, Instances = instances, Glow = glow.HasValue ? ColorSpace.LinearToSrgb(glow.Value) : null });
            VertexCount += mesh.PrimitiveCount * 3 * instances.Length;
            _census.Add($"{what} {instances.Length}x{mesh.PrimitiveCount * 3}");
        }

        /// <summary>A thing that radiates its own light (the lava): its casing <paramref name="colour"/> and its <paramref name="glow"/>, both sRGB, and no dome on it either.</summary>
        private void AddGlow(GraphicsDevice graphicsDevice, Effect potatoEffect, IProceduralMesh mesh, Matrix world, Vector3 colour, Vector3 glow, string what)
        {
            var renderer = new InstancedModelRenderer(graphicsDevice, mesh, colour, potatoEffect) { PotatoVertexLit = true, SpecularAmbientStrength = 0f };
            _owned.Add(renderer);
            _renderers.Add(renderer);
            _draws.Add(new DrawItem { Renderer = renderer, Instances = new[] { new ModelInstance(world, new Vector4(0f, 0f, 0f, 1f)) }, Glow = glow });
            VertexCount += mesh.PrimitiveCount * 3;
            _census.Add($"{what} {mesh.PrimitiveCount * 3}");
        }

        /// <summary>
        /// Water over the ground (#1044): its dark body in <paramref name="body"/>, linear, lit at the vertex, and the sky it
        /// mirrors as its glow - the dome's horizon as drawn, the colour a level surface seen at a low angle reflects, a
        /// share of it every frame (<see cref="WATER_SKY"/>), so the water follows the level's dome.
        /// </summary>
        private void AddWater(GraphicsDevice graphicsDevice, Effect potatoEffect, IProceduralMesh mesh, Vector3 body, string what)
        {
            var renderer = new InstancedModelRenderer(graphicsDevice, mesh, ColorSpace.LinearToSrgb(body), potatoEffect) { PotatoVertexLit = true, SpecularAmbientStrength = 0f };
            _owned.Add(renderer);
            _renderers.Add(renderer);
            _draws.Add(new DrawItem { Renderer = renderer, Instances = new[] { new ModelInstance(Matrix.Identity, OPEN) }, TwoSided = true, MirrorsSky = true });
            VertexCount += mesh.PrimitiveCount * 3;
            _census.Add($"{what} {mesh.PrimitiveCount * 3}");
        }

        //The backdrop's puffs (#1044): drawn after the island and the skies (DrawPuffs), since they are translucent and write no depth
        private readonly List<PotatoPuffs> _puffs = new();

        /// <summary>A kind of puff over <paramref name="emitters"/> (#1044, <see cref="PotatoPuffs"/>); nothing on an effect without it.</summary>
        private void AddPuffs(GraphicsDevice graphicsDevice, Effect potatoEffect, PotatoPuffs.Look look, IReadOnlyList<(Vector3 At, float Strength)> emitters, int perEmitter, int seed)
        {
            PotatoPuffs puffs = PotatoPuffs.Create(graphicsDevice, potatoEffect, look, emitters, perEmitter, seed);
            if (puffs == null) return;
            _owned.Add(puffs);
            _puffs.Add(puffs);
            VertexCount += emitters.Count * perEmitter * 6;
            _census.Add($"puffs {emitters.Count}x{perEmitter}");
        }

        //The cavern's glowworms (#1044), drawn with the puffs for the puffs' reason
        private PotatoSpecks _specks;

        /// <summary>
        /// The backdrop's puffs, specks, walls and beams (#1044): the volcano's ash and steam, the savanna's flames and smoke,
        /// the cavern's glowworms and the big top's bulbs, the Grid's light-cycle walls, the big top's spot beams. Translucent
        /// and writing no depth, so the host draws them after the island and its pit, which would
        /// otherwise draw over one in front of them, and after the cloud deck and the aurora's sky, which are drawn at the far
        /// plane and would otherwise blend over them.
        /// </summary>
        public void DrawPuffs(ICamera camera, float time)
        {
            foreach (PotatoPuffs puffs in _puffs) puffs.Draw(camera, time);
            _specks?.Draw(camera, time);
            _cycles?.DrawWalls(camera, time);
            _beams?.DrawBeams(camera, time);
        }

        /// <summary>
        /// The lamps this backdrop knows where they stand (#1044: the cavern's crystal clusters), for the host's
        /// <see cref="SceneLights.BackdropLamps"/>; null for a scene with none.
        /// </summary>
        public SceneLights.LampSource Lamps { get; private set; }

        /// <summary>How much of the dome's horizon a water surface glows with (<see cref="AddWater"/>): its reflection at a low angle.</summary>
        private const float WATER_SKY = 0.55f;

        //A trunk's column: a unit cylinder, a little narrower at the top, closed, seen from outside; scaled per tree
        private const int COLUMN_SEGMENTS = 8;
        private const float TRUNK_WIDTH = 0.16f, TRUNK_OVER_CENTRE = 0.2f;

        /// <param name="blobOver">A mesh with more vertices than this is drawn as a blob of its bounding sphere.</param>
        private void AddScatter(GraphicsDevice graphicsDevice, Effect potatoEffect, ScatterBucket[] buckets, int blobOver = PROXY_OVER_VERTICES)
        {
            SphereMesh proxy = null;
            PotatoShellMesh column = null;

            foreach (ScatterBucket bucket in buckets)
            {
                //The desktop's Low tier: the detail buckets (the grass tufts) and High's finer meshes (#758, an acacia's grown
                //fork) left out, the ones it plants instead kept
                if (bucket.DetailOnly || bucket.FineMeshes == true || bucket.Count == 0) continue;

                bool leaves = bucket.Leaves > 0f;
                bool blob = bucket.Mesh.PrimitiveCount * 3 > blobOver;
                IProceduralMesh mesh = bucket.Mesh;

                //A bucket of one wide, flat thing is a patch on the ground (the bare earth, the dry grass round the arena):
                //the grid is the ground here, and a blob of it would stand round the camera (seen: a black frame)
                if (blob && bucket.Count == 1 && bucket.Mesh.BoundingSphere.Radius > GROUND_PATCH_RADIUS) continue;

                bool trunkBucket = blob && bucket.Bark >= 0.5f;
                if (blob)
                {
                    if (trunkBucket) mesh = column ??= Own(new PotatoShellMesh(graphicsDevice, 0.5f, 0.4f, 0f, 1f, COLUMN_SEGMENTS, closeTop: true, inside: false));
                    else mesh = proxy ??= Own(new SphereMesh(graphicsDevice, 1f, PROXY_SLICES, PROXY_STACKS));
                    leaves = false;
                }

                //The bucket's colour is linear (Acacia.fx reads it so); a renderer's material colour is authored sRGB and
                //decoded in DrawPotato, so it is encoded here, or a dark green wood came out black
                var renderer = new InstancedModelRenderer(graphicsDevice, mesh, ColorSpace.LinearToSrgb(bucket.Diffuse), potatoEffect) { PotatoVertexLit = true, SpecularAmbientStrength = 0f };
                if (leaves) renderer.TwoSidedNormals = 1f;

                _owned.Add(renderer);
                _renderers.Add(renderer);

                //An instance's Custom is the Potato effect's occluder (xyz) and openness (w, 1 = open), as every other draw
                //passes it; a planting writes its own figures there for the desktop's plant pass (a dryness, a jitter, a
                //stand) and its w is 0, which the effect read as a buried thing: 24 % of its light and none of the sky. The
                //first savanna's trees were that dark, and the Moon's boulders came out black
                var open = new Vector4(0f, 0f, 0f, 1f);
                var instances = new ModelInstance[bucket.Placed.Count];
                for (int i = 0; i < instances.Length; i++)
                {
                    instances[i] = new ModelInstance(bucket.Placed[i].World, open);

                    //The blob stands where the mesh's bounding sphere stands in the instance, shaped by what the bucket
                    //is: a crown, a bush or a mound is an ellipsoid wider than tall; a wood (bark) is a trunk, a column
                    //from the foot up to a little over the mesh's centre, where the crown hides its top - as an ellipsoid
                    //as tall as the branches reach it stood out of the crown as a spike, the owner's first note on the
                    //savanna and the meadow. The savanna's heavy meshes are its woods (a trunk with its branches is 5,000
                    //to 9,000 vertices; the crown over it is 960 and stays itself)
                    if (blob)
                    {
                        BoundingSphere bounds = bucket.Mesh.BoundingSphere;
                        Matrix local = trunkBucket
                            ? Matrix.CreateScale(bounds.Radius * TRUNK_WIDTH, bounds.Center.Y + bounds.Radius * TRUNK_OVER_CENTRE, bounds.Radius * TRUNK_WIDTH)
                            : Matrix.CreateScale(bounds.Radius * 0.75f, bounds.Radius * 0.5f, bounds.Radius * 0.75f) * Matrix.CreateTranslation(bounds.Center);
                        instances[i] = new ModelInstance(local * bucket.Placed[i].World, open);
                    }
                }

                _draws.Add(new DrawItem { Renderer = renderer, Instances = instances, TwoSided = leaves });
                VertexCount += mesh.PrimitiveCount * 3 * instances.Length;
                BoundingSphere census = bucket.Mesh.BoundingSphere;
                _census.Add($"{(trunkBucket ? "column" : blob ? "blob" : leaves ? "leaves" : "solid")} {instances.Length}x{mesh.PrimitiveCount * 3} {bucket.Mesh.GetType().Name} r{census.Radius:F1} c{census.Center.Y:F1} rgb({bucket.Diffuse.X:F2},{bucket.Diffuse.Y:F2},{bucket.Diffuse.Z:F2}) bark{bucket.Bark:F1} leaves{bucket.Leaves:F1}");
            }
        }

        private T Own<T>(T disposable) where T : IDisposable
        {
            _owned.Add(disposable);
            return disposable;
        }

        //The backdrop's own params: the scene's lights and ambient, a specular too small to glint (the renderer takes a
        //non-zero one as an override; the island's material is the scene's and the backdrop is matte) and the draw's
        //emission. Filled from the scene's every draw, never allocated per frame
        private readonly BasicEffectParams _drawParams = new(Vector3.Zero, Vector3.Zero, 1f, Vector3.Zero);
        private static readonly Vector3 MATTE_SPECULAR = new(0.002f);

        /// <summary>
        /// The whole backdrop, opaque and depth-written, under the scene's lights as the island is drawn but matte: no
        /// glint of the key light and (the renderers' own setting) no dome in it, since the first grids' far rim was a
        /// white band of reflected sky and the trees shone. The ground first, then the scatter bucket by bucket, then the
        /// glows with their emission. The leaf cards are one-sided sheets seen from both sides (#610), so their draws
        /// cull nothing; everything else is a wound solid.
        /// </summary>
        /// <param name="drawnHorizon">The dome's horizon as the dome draws it, linear (<see cref="HazeColorOf"/>, #1044).</param>
        /// <param name="exposure">The player's brightness, for the haze's colour on the display.</param>
        public void Draw(ICamera camera, BasicEffectParams sceneParams, float time, Vector3 drawnHorizon, float exposure)
        {
            GraphicsDevice device = _device;
            _hazeColor?.SetValue(PotatoDisplay.ToDisplay(HazeColorOf(drawnHorizon), exposure));
            _hazeInverseReach?.SetValue(HazeReach > 0f ? 1f / HazeReach : 0f);

            RasterizerState raster = device.RasterizerState;
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;

            BasicEffectParams effectParams = _drawParams;
            effectParams.AmbientLightColor = sceneParams?.AmbientLightColor ?? Vector3.Zero;
            effectParams.SpecularColor = MATTE_SPECULAR;
            effectParams.SpecularPower = 8f;
            effectParams.DirectionalLight0 = sceneParams?.DirectionalLight0;
            effectParams.DirectionalLight1 = sceneParams?.DirectionalLight1;
            effectParams.DirectionalLight2 = sceneParams?.DirectionalLight2;
            effectParams.Fog = sceneParams?.Fog;

            foreach (DrawItem draw in _draws)
            {
                draw.Animate?.Invoke(draw, time);
                device.RasterizerState = draw.TwoSided ? RasterizerState.CullNone : RasterizerState.CullCounterClockwise;
                effectParams.EmissiveColor = draw.MirrorsSky ? ColorSpace.LinearToSrgb(drawnHorizon * WATER_SKY) : draw.Glow ?? Vector3.Zero;

                //A piece far out may have a haze of its own (the desert's pyramids, which the dunes' would hide)
                float reach = draw.HazeReach ?? HazeReach;
                _hazeInverseReach?.SetValue(reach > 0f ? 1f / reach : 0f);

                //A city's draw is its visible set, culled to the frustum a frame: a tower behind the camera is its faces' fill saved
                int count = draw.Prepare?.Invoke(camera) ?? draw.Instances.Length;
                if (count > 0) draw.Renderer.Draw(camera, draw.Instances, count, effectParams, null);
            }

            device.RasterizerState = raster;
        }

        public void Dispose()
        {
            foreach (IDisposable owned in _owned) owned.Dispose();
            _owned.Clear();
            _renderers.Clear();
            _draws.Clear();
        }
    }
}
