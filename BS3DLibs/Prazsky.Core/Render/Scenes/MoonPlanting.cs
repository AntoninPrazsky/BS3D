using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>The rocks on the Moon's plain</b> — the one thing every Apollo surface photograph is full of and the scene never
    /// had. #508 tried them painted into <c>Moon.fx</c> and they read as shadows without rocks; a rock stands up out of a
    /// plain seen at a grazing angle, so it wants geometry, and geometry wants the ground's height, which
    /// <see cref="TerrainMirror.Moon"/> now gives. Planted as <see cref="ScatterBucket"/>s for a <see cref="PlantPass"/>,
    /// casting into the sun's map, so each lies on the regolith with the long black shadow of a 16° sun off it:
    /// <list type="bullet">
    /// <item><b>The strewn field</b> — angular blocks and rounder weathered boulders of every size, most of them small,
    /// in patches rather than evenly: a real field is thick round the craters that threw it and thin between them.</item>
    /// <item><b>Rim blocks</b> — the young craters of the top octave (<see cref="OffworldGround.MoonCraters"/>, the same
    /// cells the shader cuts) wear a ring of big angular blocks on their lip and apron, as many as the crater is young:
    /// a fresh crater dug through the regolith into bedrock and threw it out in blocks, an old one has buried them.</item>
    /// <item><b>Landmarks</b> — a hundred-odd blocks the size of a house, out to the highland belt's crest: the only rocks
    /// the play camera sees, since the island's deck hides the plain in front of the belt from it.</item>
    /// </list>
    /// Nothing stands on the island's pad. Deterministic off one seed.
    /// <para>
    /// <b>Two sets of rocks off the same instances</b> (#777, <see cref="ScatterBucket.FineMeshes"/>): Low and Medium draw the
    /// broken icosahedra and the lathed boulders, High and Ultra <see cref="FracturedRockMesh"/>'s blocks of a few big
    /// fracture faces and its worn boulders, shaded as stone (<see cref="ScatterBucket.Stone"/>) and dusted with the regolith at
    /// the foot. The fine set is built at four densities and a rock takes the one its size asks for, so a pebble is not
    /// five thousand triangles; its shapes roll off a seed of their own, so the field lies where it lay.
    /// </para>
    /// </summary>
    public sealed class MoonPlanting : IDisposable
    {
        private readonly List<IDisposable> _owned = new();

        /// <summary>The blocks (strewn and on the rims, one bucket a shape) and the weathered boulders, in draw order.</summary>
        public ScatterBucket[] Buckets { get; }

        /// <summary>
        /// What of the planting a ball meets (#1345, <see cref="SceneSolids"/>), recorded as it is laid: every block and
        /// boulder that stands <see cref="MIN_SOLID_RISE"/> or more out of the dust, as a cylinder in its own frame (tilted
        /// with it), and the flag's pole. The flag's cloth and bar are not solid, nor a rock a ball would roll over.
        /// </summary>
        public IReadOnlyCollection<SolidCylinder> SolidCylinders { get; }

        /// <summary>How far a rock must stand out of the dust to be solid to a ball: half a ball's radius. A smaller one a
        /// ball rolls over in the picture, and two of three blocks of the strewn field are that small.</summary>
        public const float MIN_SOLID_RISE = 0.25f;

        //How far under its origin a rock's collider is carried, in its own units (a landmark's is four units), and what of
        //a lathed boulder's dome a collider takes (MeadowScatter's ROCK_SOLID_*: a dome, not a drum)
        private const float ROCK_FOOT = 0.5f, BOULDER_SOLID_RADIUS = 0.75f, BOULDER_SOLID_HEIGHT = 0.85f;

        //How many strewn, how far from the arena (the pad's edge and a little), how many blocks a rim at most per unit of
        //its radius, and the young craters it takes (a crater's youth is the roll that makes it deep and its rim bright)
        private const int FIELD_BLOCKS = 2000, FIELD_BOULDERS = 800;
        private const float NEAREST = ArenaIsland.RADIUS + 3f, FARTHEST = 280f;
        private const float RIM_BLOCKS_PER_RADIUS = 6f, RIM_MIN_YOUTH = 0.35f, RIM_MIN_DEPTH = 1f;

        //THE FEW BIG ONES, and they are what the play camera sees. It looks up at the cluster from just over the island's
        //deck, and the deck hides the whole plain to about three hundred units out: what shows over it is the highland
        //belt's slope, where a rock the field's size is a pixel. A boulder the size of a house is two dozen, and every
        //Apollo traverse had its landmark ones (House Rock, the Station 6 boulder on the North Massif's slope). Out to the
        //belt's crest and few, so they stay landmarks: at a 70-degree frustum a dozen or two stand in any one view.
        private const int LANDMARKS = 110;
        private const float LANDMARK_NEAREST = 120f;

        //=== THE LANDING (#746, #1114). The owner: "the tracks of the lunar rover ... would be a good easter egg if you could
        //see the ruts. Maybe a white flag could wave somewhere in the distance :)", and then (#1114) one white flag, bigger,
        //seen up close in the chapter intro: every Apollo site has one flag. The rover came in off the eastern highlands,
        //crossed the plain in front of the arena (where the front end and the drop look), swung round to the south and climbed
        //the highland belt's slope in the play view's own direction (the gun starts on +Z and looks across the arena to -Z),
        //and the flag stands beside its ruts there, some three hundred units out: the one stretch of ground the play camera
        //sees over the deck, which hides the plain nearer in (see LANDMARKS), and where the intro's tracks shot
        //(MoonIntroShots) runs up the ruts to it. White, as he asked; it does not wave, since nothing can wave a flag where
        //there is no air: like Apollo's, it is held out by a bar along its top and keeps the creases it was packed with.
        //
        //⚠ The shader's track is RoverTracks.POINTS points spread evenly over the SPANS between these controls, so a span is
        //where the points go: the swing to the south is many short spans and the plain a few long ones. Spread evenly over
        //the whole length, the swing's straight segments met at up to 19 degrees and read as a polygon; this way the sharpest
        //is the bend in front of the arena, 10.4 degrees (MoonIntroShotsTests holds every bend under 10.8).

        /// <summary>The rover's traverse as designed (#746, #1114): its control points, world XZ.</summary>
        public static readonly Vector2[] TRAVERSE =
        {
            new(235f, -150f), new(120f, -114f), new(34f, -97f), new(-6f, -99f), new(-40f, -111f), new(-66f, -131f),
            new(-86f, -156f), new(-98f, -185f), new(-102f, -216f), new(-96f, -246f), new(-82f, -274f), new(-66f, -302f),
            new(-50f, -330f),
        };

        /// <summary>The traverse as the shader draws it (<see cref="RoverTracks.Resample"/>), and as the rocks keep off it.</summary>
        public static readonly Vector2[] TRAVERSE_PATH = RoverTracks.Resample(TRAVERSE);

        //Where the flag stands: this far along the drawn traverse (from its eastern end), where the ruts run straight up the
        //belt's slope and the play camera sees it clear of the gun, and this far off the ruts' middle line, on the side away
        //from the arena, so its cloth hangs beside the ruts and not over them. The ruts run on past it for more than their
        //end fade (RoverTracks.fxh's TRACK_END_FADE, 30), so they are whole where the flag stands
        private const float FLAG_ALONG = 488f, FLAG_OFF_TRACK = 4f;

        /// <summary>
        /// The flag's size against the size-1 flag's 2.4-unit pole and 1.2 by 0.78 cloth (#1114): a cloth 2.88 by 1.87 and the
        /// bar 5.5 over the ground. ⚠ <b>Nearly twice Apollo's against the ruts beside it, on purpose</b>: the Moon is built at
        /// about a unit a metre (the ruts' <c>TRACK_GAUGE</c>, 1.83, is the rover's own wheel track), where the Apollo flag's
        /// three feet by five (0.91 by 1.52 m) would be a cloth 1.52 wide. The owner asked for a bigger flag, and the play
        /// camera sees it some three hundred units out, where this size is about 25 pixels tall at 1080 lines.
        /// </summary>
        public const float FLAG_SIZE = 2.4f;

        /// <summary>Where the flag stands (#746, #1114), world XZ: beside the ruts on the belt's slope, in the play view's direction.</summary>
        public static readonly Vector2 FLAG = BesideTrack(TRAVERSE_PATH, FLAG_ALONG, FLAG_OFF_TRACK, out _);

        //How far the rocks keep from the ruts' middle line and from the flag's pole (times its size)
        private const float TRAVERSE_CLEAR = RoverTracks.HALF_WIDTH + 0.6f, FLAG_CLEAR = 5f;

        //The flag, at its size 1: the pole's height, the bar along the cloth's top, the cloth's width and drop, and the
        //colours of the anodised pole and the cloth
        private const float FLAG_POLE = 2.4f, FLAG_BAR_Y = 2.3f, FLAG_WIDTH = 1.2f, FLAG_DROP = 0.78f;

        //The pole's radius halfway up, in the flag's units: it tapers from 0.026 at its foot to 0.022 at its top
        private const float FLAG_POLE_RADIUS = 0.024f;

        /// <summary>The height of the bar the cloth hangs from (<see cref="FlagCloth"/>), at size 1: the polar camp's flag (#747) is
        /// this cloth on a mast of its own.</summary>
        internal const float FlagBarY = FLAG_BAR_Y;

        /// <summary>The size-1 flag's pole, its cloth's width and its cloth's drop under the bar, for the tests that frame it.</summary>
        internal const float FlagPoleHeight = FLAG_POLE, FlagWidth = FLAG_WIDTH, FlagDrop = FLAG_DROP;
        private static readonly Vector3 FLAG_METAL = new(0.50f, 0.50f, 0.49f), FLAG_CLOTH = new(0.52f, 0.52f, 0.50f);

        /// <param name="height">The Moon's ground AS DRAWN: <see cref="TerrainMirror.Moon"/> across the grid's own triangles
        /// (<see cref="TerrainMirror.OnGrid"/>). The exact field is not what the lens sees - the grid samples it every 3.34
        /// units and the middle octave's rims are sharper than that - and a rock seated on the exact height floated up to
        /// two units over a drawn rim or sank into a drawn bowl.</param>
        /// <param name="terrain">The plain's config: its crater cells, for the rim blocks, and its regolith greys.</param>
        /// <param name="fineMeshes">Whether to build High and Ultra's rocks too; the Potato path draws the coarse ones only.</param>
        public MoonPlanting(GraphicsDevice device, Func<float, float, float> height, MoonTerrainConfig terrain, int seed,
            bool fineMeshes = true)
        {
            var buckets = new List<ScatterBucket>();
            var solids = new List<SolidCylinder>();
            Random rng = new(seed);

            //Rock the regolith has dusted: the plain's own greys, a shade lighter, since a boulder is fresher than the
            //soil it lies in and every Apollo frame shows the rocks a touch paler than the ground round them
            Vector3 rock = terrain.RegolithColor.ToVector3() * 1.15f;
            Vector3 rockDusted = terrain.RegolithColorPale.ToVector3();

            //--- Angular blocks (the volcano's broken icosahedra) and rounder weathered boulders (the lathed rock)
            var blockMeshes = new UploadedMesh[6];
            var blockSolids = new VolcanoPlanting.BlockSolid[6];
            var blockInstances = new List<ModelInstance>[6];
            for (int m = 0; m < blockMeshes.Length; m++)
            {
                blockMeshes[m] = Own(VolcanoPlanting.BlockMesh(device, rng, out blockSolids[m]));
                blockInstances[m] = new List<ModelInstance>();
            }

            var boulderMeshes = new RockMesh[3];
            var boulderInstances = new List<ModelInstance>[3];
            for (int m = 0; m < boulderMeshes.Length; m++)
            {
                boulderMeshes[m] = Own(new RockMesh(device, 1f, 0.55f + 0.15f * m, 16, 3.1f + m * 2.3f));
                boulderInstances[m] = new List<ModelInstance>();
            }

            //High and Ultra's rocks (#777): every coarse instance again, by variant and by the density its size takes, with
            //the ground over its pivot in Custom.z for the stone's foot dust (the coarse ones keep 0: their bark foot reads it)
            var fineBlocks = new List<ModelInstance>[blockMeshes.Length, FracturedRockSet.DENSITIES];
            var fineBoulders = new List<ModelInstance>[boulderMeshes.Length, FracturedRockSet.DENSITIES];
            for (int m = 0; m < blockMeshes.Length; m++)
                for (int k = 0; k < FracturedRockSet.DENSITIES; k++) fineBlocks[m, k] = new List<ModelInstance>();
            for (int m = 0; m < boulderMeshes.Length; m++)
                for (int k = 0; k < FracturedRockSet.DENSITIES; k++) fineBoulders[m, k] = new List<ModelInstance>();

            void Lay(List<ModelInstance>[] into, float x, float z, float size, float sink)
            {
                float yaw = (float)rng.NextDouble() * MathHelper.TwoPi;
                float tilt = ((float)rng.NextDouble() - 0.5f) * 0.5f;
                float dust = (float)rng.NextDouble();
                float jitter = ((float)rng.NextDouble() - 0.5f) * 0.3f;
                int variant = rng.Next(into.Length);

                //Seated on the MEAN of the ground round its footprint where that is lower than under its centre, so no side
                //hangs over a crater's lip (#658). Not on the lowest of it, the volcano's rule: on the highland belt's slope
                //the lowest point under a house-sized block is several units down the hill, and the block went into the
                //slope with it - the landmark boulders were planted and not one of them showed. On a plane the mean IS the
                //centre, and the block's own underside, half its size below its origin, takes up the downhill side.
                //Off the rover's ruts and away from the flag (#746). After every roll this rock took, so the field round them is
                //the field it always was, less the few that stood in the way
                if (RoverTracks.Distance(TRAVERSE_PATH, x, z) < TRAVERSE_CLEAR + size * 0.5f) return;
                if (Vector2.Distance(FLAG, new Vector2(x, z)) < FLAG_CLEAR * FLAG_SIZE + size * 0.5f) return;

                float around = (height(x + size, z) + height(x - size, z) + height(x, z + size) + height(x, z - size)) * 0.25f;
                float ground = MathF.Min(height(x, z), around);
                Matrix world = Matrix.CreateScale(size) * Matrix.CreateRotationX(tilt) * Matrix.CreateRotationY(yaw)
                    * Matrix.CreateTranslation(x, ground - size * sink, z);
                into[variant].Add(new ModelInstance(world, new Vector4(dust, jitter, 0f, 0f)));

                bool block = into == blockInstances;
                if (block)
                {
                    VolcanoPlanting.BlockSolid shape = blockSolids[variant];
                    if ((shape.Top - sink) * size >= MIN_SOLID_RISE)
                        solids.Add(SolidCylinder.Standing(world, shape.Bottom - ROCK_FOOT, shape.Top, shape.Radius));
                }
                else
                {
                    //RockMesh(1, 0.55 + 0.15 m): a dome of radius one on a flat underside at its origin
                    float rise = (0.55f + 0.15f * variant) * BOULDER_SOLID_HEIGHT;
                    if ((rise - sink) * size >= MIN_SOLID_RISE)
                        solids.Add(SolidCylinder.Standing(world, -ROCK_FOOT, rise, BOULDER_SOLID_RADIUS));
                }

                List<ModelInstance>[,] fine = block ? fineBlocks : fineBoulders;
                int density = FracturedRockSet.Density(size * (block ? FracturedRockSet.BLOCK_REACH : FracturedRockSet.BOULDER_REACH));
                fine[variant, density].Add(new ModelInstance(world, new Vector4(dust, jitter, size * sink, 0f)));
            }

            //--- The strewn field, in patches: a broad noise decides how thick the field lies, so the rocks gather and
            //thin the way ejecta does rather than lying at one density everywhere (a field at one density is a texture)
            void Strew(List<ModelInstance>[] into, int count, float sizeMin, float sizeMax, float sizePower, float sink)
            {
                for (int i = 0, tries = 0; i < count && tries < count * 30; tries++)
                {
                    float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                    float d = MathF.Sqrt(MathHelper.Lerp(NEAREST * NEAREST, FARTHEST * FARTHEST, (float)rng.NextDouble()));
                    float x = MathF.Cos(a) * d, z = MathF.Sin(a) * d;
                    float patch = ShaderMath.Noise(new Vector2(x, z) * 0.018f + new Vector2(5.1f, 2.7f));
                    float keep = 0.15f + 0.85f * ShaderMath.SmoothStep(-0.15f, 0.35f, patch);
                    if ((float)rng.NextDouble() > keep) continue;

                    //Most small, a few big: the roll raised to a power
                    float size = MathHelper.Lerp(sizeMin, sizeMax, MathF.Pow((float)rng.NextDouble(), sizePower));
                    Lay(into, x, z, size, sink);
                    i++;
                }
            }

            Strew(blockInstances, FIELD_BLOCKS, 0.3f, 3.2f, 3f, 0.22f);
            Strew(boulderInstances, FIELD_BOULDERS, 0.2f, 1.4f, 2.5f, 0.3f);

            for (int i = 0; i < LANDMARKS; i++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                //No farther than the crest: behind it the belt's back slope faces away from every camera the game has
                float farthest = terrain.HighlandCrestRadius;
                float d = MathF.Sqrt(MathHelper.Lerp(LANDMARK_NEAREST * LANDMARK_NEAREST, farthest * farthest, (float)rng.NextDouble()));
                Lay(blockInstances, MathF.Cos(a) * d, MathF.Sin(a) * d, MathHelper.Lerp(3f, 8f, MathF.Pow((float)rng.NextDouble(), 2f)), 0.25f);
            }

            //--- The young craters' rim blocks, on the lip and down the apron, thinning outwards
            OffworldGround.MoonCraters(terrain, NEAREST, FARTHEST, crater =>
            {
                if (crater.Youth < RIM_MIN_YOUTH || crater.Depth < RIM_MIN_DEPTH) return;

                float fresh = (crater.Youth - RIM_MIN_YOUTH) / (1f - RIM_MIN_YOUTH);
                int count = (int)(crater.Radius * RIM_BLOCKS_PER_RADIUS * fresh * fresh);
                for (int i = 0; i < count; i++)
                {
                    float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                    //Out from just inside the lip, most of them near it: the square leans the roll to the rim
                    float u = (float)rng.NextDouble();
                    float r = crater.Radius * (0.88f + 0.75f * u * u);
                    float x = crater.Centre.X + MathF.Cos(a) * r, z = crater.Centre.Z + MathF.Sin(a) * r;
                    if (x * x + z * z < NEAREST * NEAREST) continue;

                    //Bigger than the field's, and bigger on a bigger crater: a crater throws blocks in proportion to its size
                    float size = MathHelper.Lerp(0.5f, 1.5f + crater.Radius * 0.12f, MathF.Pow((float)rng.NextDouble(), 2.2f));
                    Lay(blockInstances, x, z, size, 0.2f);
                }
            });

            bool? coarse = fineMeshes ? false : null;
            for (int m = 0; m < blockMeshes.Length; m++)
                if (blockInstances[m].Count > 0)
                    buckets.Add(Own(new ScatterBucket(device, blockMeshes[m], blockInstances[m], rock, rockDusted,
                        dapple: 0.3f, bark: 0.4f, detailOnly: false, fineMeshes: coarse)));
            for (int m = 0; m < boulderMeshes.Length; m++)
                if (boulderInstances[m].Count > 0)
                    buckets.Add(Own(new ScatterBucket(device, boulderMeshes[m], boulderInstances[m], rock, rockDusted,
                        dapple: 0.25f, bark: 0.2f, detailOnly: false, fineMeshes: coarse)));

            //The stone's dust is the plain's own grey, so a rock's foot goes into the regolith it lies in
            if (fineMeshes)
            {
                Vector3 regolith = terrain.RegolithColor.ToVector3();
                buckets.AddRange(Own(new FracturedRockSet(device, fineBlocks, fineBoulders, boulderHeight: m => 0.55f + 0.15f * m,
                    seed: seed * 31 + 777, rock, rockDusted, regolith)).Buckets);
            }

            //--- The flag (#746, #1114): its cloth turned to face halfway between the arena and the ruts it is come upon along,
            //so the play camera and the intro's tracks shot both see its face and its creases, and its bar reaching away from the
            //ruts, so the cloth hangs beside them. Both faces of the cloth are lit by their own normals, so either may be the one
            //seen. CreateRotationY(yaw) takes the bar's local +X to (cos yaw, 0, -sin yaw)
            (IProceduralMesh metal, IProceduralMesh cloth) = (Own(FlagPole(device)), Own(FlagCloth(device)));
            Vector2 onTrack = BesideTrack(TRAVERSE_PATH, FLAG_ALONG, 0f, out Vector2 heading);
            Vector2 face = Vector2.Normalize(Vector2.Normalize(-FLAG) - heading);
            Vector2 bar = new(face.Y, -face.X);
            if (Vector2.Dot(bar, FLAG - onTrack) < 0f) bar = -bar;
            float flagYaw = MathF.Atan2(-bar.Y, bar.X);
            var flags = new List<ModelInstance>
            {
                new(Matrix.CreateScale(FLAG_SIZE) * Matrix.CreateRotationY(flagYaw) * Matrix.CreateTranslation(FLAG.X, height(FLAG.X, FLAG.Y), FLAG.Y),
                    new Vector4(0f, 0f, 0f, 0f)),
            };
            solids.Add(SolidCylinder.Standing(flags[0].World, -0.4f, FLAG_POLE, FLAG_POLE_RADIUS));
            buckets.Add(Own(new ScatterBucket(device, metal, flags, FLAG_METAL, FLAG_METAL, dapple: 0f, bark: 0f, detailOnly: false)));
            buckets.Add(Own(new ScatterBucket(device, cloth, flags, FLAG_CLOTH, FLAG_CLOTH, dapple: 0f, bark: 0f, detailOnly: false)));

            Buckets = buckets.ToArray();
            SolidCylinders = solids;
        }

        /// <summary>
        /// The point <paramref name="off"/> units off <paramref name="path"/>'s middle line, <paramref name="along"/> units along
        /// it from its first point, on the side away from the arena (#1114); <paramref name="heading"/> is the path's direction
        /// there. A distance outside the path's length is taken at its nearer end.
        /// </summary>
        public static Vector2 BesideTrack(IReadOnlyList<Vector2> path, float along, float off, out Vector2 heading)
        {
            float walked = 0f;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                float length = Vector2.Distance(path[i], path[i + 1]);
                if (walked + length >= along || i + 2 == path.Count)
                {
                    heading = Vector2.Normalize(path[i + 1] - path[i]);
                    Vector2 on = path[i] + heading * MathHelper.Clamp(along - walked, 0f, length);
                    Vector2 side = new(heading.Y, -heading.X);
                    if (Vector2.Dot(side, on) < 0f) side = -side;
                    return on + side * off;
                }
                walked += length;
            }

            throw new ArgumentException("A track needs at least two points.", nameof(path));
        }

        /// <summary>
        /// A flag's pole and the bar along its cloth's top (#746), each a capped tube, the pole driven a little into the ground.
        /// </summary>
        internal static UploadedMesh FlagPole(GraphicsDevice device)
        {
            var v = new List<VertexPositionNormalTexture>();
            var idx = new List<short>();
            TubeGeometry.AddSweep(v, idx, 8, new[] { new Vector3(0f, -0.4f, 0f), new Vector3(0f, FLAG_POLE, 0f) },
                new[] { FLAG_POLE_RADIUS + 0.002f, FLAG_POLE_RADIUS - 0.002f }, capStart: true, capEnd: true);
            TubeGeometry.AddSweep(v, idx, 6, new[] { new Vector3(0f, FLAG_BAR_Y, 0f), new Vector3(FLAG_WIDTH + 0.05f, FLAG_BAR_Y, 0f) },
                new[] { 0.013f, 0.013f }, capStart: true, capEnd: true);
            return new UploadedMesh(device, v, idx, new BoundingSphere(new Vector3(FLAG_WIDTH * 0.5f, FLAG_POLE * 0.5f, 0f), FLAG_POLE * 0.75f));
        }

        /// <summary>
        /// A flag's cloth (#746): hung from the bar and the pole, in the creases it was folded with - two broad folds across
        /// and a smaller wrinkle down - and frozen in them. A sheet emitted once for each face, each face wound clockwise seen
        /// from its own side (CLAUDE.md's rule) and lit by its own normal.
        /// </summary>
        internal static UploadedMesh FlagCloth(GraphicsDevice device)
        {
            const int across = 14, down = 7;
            Vector3 At(float u, float w) => new(0.03f + u * FLAG_WIDTH,
                FLAG_BAR_Y - 0.015f - w * FLAG_DROP,
                0.11f * MathF.Sin(u * MathHelper.Pi * 2.4f + 0.4f) * (0.25f + 0.75f * u) + 0.03f * MathF.Sin(w * 6.5f + u * 4f));

            var v = new List<VertexPositionNormalTexture>();
            var idx = new List<short>();
            foreach (float side in new[] { 1f, -1f })
            {
                short first = (short)v.Count;
                for (int j = 0; j <= down; j++)
                    for (int i = 0; i <= across; i++)
                    {
                        float u = i / (float)across, w = j / (float)down;
                        Vector3 p = At(u, w);
                        Vector3 normal = Vector3.Normalize(Vector3.Cross(At(u + 0.01f, w) - p, At(u, w + 0.01f) - p)) * side;
                        v.Add(new VertexPositionNormalTexture(p, normal, new Vector2(u, w)));
                    }

                for (int j = 0; j < down; j++)
                    for (int i = 0; i < across; i++)
                    {
                        short a = (short)(first + j * (across + 1) + i), b = (short)(a + 1), c = (short)(a + across + 1), d = (short)(c + 1);
                        //(b - a) x (c - a) is the sheet's own normal: the face it points out of takes the other order
                        if (side > 0f) { idx.Add(a); idx.Add(c); idx.Add(b); idx.Add(b); idx.Add(c); idx.Add(d); }
                        else { idx.Add(a); idx.Add(b); idx.Add(c); idx.Add(b); idx.Add(d); idx.Add(c); }
                    }
            }

            return new UploadedMesh(device, v, idx, new BoundingSphere(new Vector3(FLAG_WIDTH * 0.5f, FLAG_BAR_Y - FLAG_DROP * 0.5f, 0f), FLAG_WIDTH * 0.75f));
        }

        private T Own<T>(T item) where T : IDisposable
        {
            _owned.Add(item);
            return item;
        }

        public void Dispose()
        {
            foreach (IDisposable d in _owned) d.Dispose();
            _owned.Clear();
        }
    }
}
