using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The cavern's hall as geometry, built once on the CPU (#958): the vault and walls, the lake's bed and its shores,
    /// and where every formation, crystal, glowworm and light shaft stands. No device: the backdrop turns its arrays into
    /// buffers (<see cref="CavernMeshes"/>), the Raspberry Pi's path draws the same hall at its own detail, the chapter
    /// intro places its lenses against it, and the tests ask it how far a point stands from rock.
    /// <para>
    /// <b>The shell is one star-shaped surface round <see cref="Centre"/></b>: every direction out of the centre meets
    /// it once, at <see cref="ShellRadius(Vector3)"/>, so it is closed by construction and its mesh is a cube sphere with no pole
    /// and no seam (the shape is a function of the direction alone, and the six faces meet on directions they share).
    /// What it is a function OF is what makes it a cave and not an oval (#778, the owner: "no real cave is oval"): an
    /// elongated plan, lobes and bays a fifth of the radius deep, bulges, lumps, domed pockets in the vault, bedding
    /// ledges on the walls and passages running off at the waterline into the dark. The lake's bed is a height field of
    /// its own (<see cref="FloorHeight"/>): deep in the middle, rising to beaches at some walls and plunging at others,
    /// with rock islands standing out of the water to carry crystals.
    /// </para>
    /// <para>
    /// Everything is a pure function of the config and the seed, so two builds of one seed are the same hall.
    /// </para>
    /// </summary>
    public sealed class CavernChamber
    {
        /// <summary>How far over the lake the shell's centre stands. Every direction from it meets the shell once.</summary>
        public const float CENTRE_ABOVE_WATER = 24f;

        /// <summary>Nothing of the formations comes nearer the arena's axis than this below the vault's crown height
        /// limit (<see cref="ARENA_AIR_TOP"/>): the cluster, the ceiling glass and the gun's orbit live inside it.</summary>
        public const float ARENA_AIR_RADIUS = 52f;

        /// <summary>Over the arena, a hanging formation's tip stays above this height.</summary>
        public const float ARENA_AIR_TOP = 62f;

        private const int WALL_TABLE = 720;

        public CavernSceneConfig Config { get; }
        public float WaterY { get; }
        public Vector3 Centre { get; }

        private readonly int _seed;
        private readonly float _yawCos, _yawSin, _planA, _planB, _vaultUp, _vaultDown;
        private readonly Vector3 _shift;
        private readonly Vector3[] _tunnelAxis;
        private readonly float[] _tunnelWidth, _tunnelDepth;
        private readonly float[] _wallAtWater = new float[WALL_TABLE];

        public readonly List<CavernOutcrop> Outcrops = new();
        public readonly List<CavernCluster> Clusters = new();
        public readonly List<CavernColumn> Columns = new();
        public readonly List<CavernHanging> Stalactites = new();
        public readonly List<CavernHanging> Stalagmites = new();
        public readonly List<CavernGlowworm> Glowworms = new();
        public readonly List<CavernShaft> Shafts = new();

        public CavernChamber(CavernSceneConfig config, int seedOffset = 0)
        {
            Config = config;
            WaterY = config.Water.LevelY;
            Centre = new Vector3(0f, WaterY + CENTRE_ABOVE_WATER, 0f);

            CavernRockConfig rock = config.Rock;
            _seed = rock.Seed * 7919 + seedOffset * 104729;
            var rng = new Random(_seed);

            float yaw = (float)(rng.NextDouble() * MathHelper.Pi);
            _yawCos = MathF.Cos(yaw);
            _yawSin = MathF.Sin(yaw);
            float stretch = MathF.Sqrt(MathF.Max(rock.Elongation, 0.5f));
            _planA = rock.HallRadius * stretch;
            _planB = rock.HallRadius / stretch;
            _vaultUp = MathF.Max(rock.VaultHeight - CENTRE_ABOVE_WATER, 30f);
            _vaultDown = 90f;
            _shift = new Vector3((float)rng.NextDouble() * 40f, (float)rng.NextDouble() * 40f, (float)rng.NextDouble() * 40f);

            //Passages off the hall: three mouths at the waterline, a third of the way round from each other with a roll, each
            //running back into the dark. A cave whose walls close all round reads as a room; a mouth leading off reads as a cave
            _tunnelAxis = new Vector3[3];
            _tunnelWidth = new float[3];
            _tunnelDepth = new float[3];
            float tunnelStart = (float)rng.NextDouble() * MathHelper.TwoPi;
            for (int t = 0; t < 3; t++)
            {
                float bearing = tunnelStart + t * MathHelper.TwoPi / 3f + ((float)rng.NextDouble() - 0.5f) * 0.9f;
                float elevation = -0.04f + 0.10f * (float)rng.NextDouble();
                _tunnelAxis[t] = Vector3.Normalize(new Vector3(MathF.Cos(bearing), elevation, MathF.Sin(bearing)));
                _tunnelWidth[t] = 0.10f + 0.06f * (float)rng.NextDouble();
                _tunnelDepth[t] = 0.9f + 0.6f * (float)rng.NextDouble();
            }

            for (int i = 0; i < WALL_TABLE; i++)
            {
                float bearing = i * MathHelper.TwoPi / WALL_TABLE;
                _wallAtWater[i] = FindWall(new Vector2(MathF.Cos(bearing), MathF.Sin(bearing)), WaterY + 2f);
            }

            PlaceOutcrops(rng);
            PlaceClusters(rng);
            PlaceColumns(rng);
            PlaceStalactites(rng);
            PlaceStalagmites(rng);
            PlaceStalagmitesUnderCurtains();
            ClearStalagmitesOffMovedClusters();
            PlaceShafts(rng);
            PlaceGlowworms(rng, config.Air.GlowwormCount);
            SeatFormations();
        }

        #region The shell

        /// <summary>
        /// How far the shell stands from <see cref="Centre"/> along the unit direction <paramref name="u"/>.
        /// <paramref name="medium"/> is the same without the finest relief: how far a vertex stands in a recess, which the
        /// mesh's occlusion reads.
        /// </summary>
        public float ShellRadius(Vector3 u, out float medium)
        {
            float ex = u.X * _yawCos + u.Z * _yawSin;
            float ez = -u.X * _yawSin + u.Z * _yawCos;
            float v = u.Y / (u.Y >= 0f ? _vaultUp : _vaultDown);
            float baseRadius = 1f / MathF.Sqrt(ex * ex / (_planA * _planA) + ez * ez / (_planB * _planB) + v * v);

            Vector3 q = u + _shift;
            //The low frequencies first and strongest (#778's ask): lobes and bays a fifth of the radius and more, bulges on
            //them, then lumps; in the log, so a bay and a bulge scale with the hall rather than adding to it
            float lobes = CavernNoise.Fbm(q * 1.15f, 2);
            float bulges = CavernNoise.Fbm(q * 3.3f + new Vector3(17f, 3f, 9f), 3);
            float lumps = CavernNoise.Fbm(q * 10.5f + new Vector3(31f, 7f, 13f), 2);
            //Crags: creased joints and blocks a couple of units across, the finest relief the mesh carries
            float crags = CavernNoise.Ridged(q * 34f + new Vector3(3f, 71f, 19f), 2);
            float log = 0.62f * lobes + 0.16f * bulges;
            float up = ShaderMath.SmoothStep(0.18f, 0.55f, u.Y);

            //Domed pockets in the vault: round recesses where the cellular field is near a site, deeper towards the crown
            float pocket = 0f;
            if (up > 0f)
            {
                float cell = CavernNoise.Cellular(q * 7f);
                float dome = MathF.Max(0f, 1f - cell / 0.62f);
                pocket = dome * dome * up * 0.13f;
            }

            //The passages: the shell runs back along each mouth's axis, the mouth a soft cone round it
            float tunnel = 0f;
            for (int t = 0; t < _tunnelAxis.Length; t++)
            {
                float c = Vector3.Dot(u, _tunnelAxis[t]);
                if (c < 0.9f) continue;
                float angle = MathF.Acos(MathF.Min(c, 1f));
                float g = MathF.Exp(-(angle * angle) / (_tunnelWidth[t] * _tunnelWidth[t]));
                tunnel += _tunnelDepth[t] * g;
            }

            medium = baseRadius * MathF.Exp(log) * (1f + pocket + tunnel);
            float radius = baseRadius * MathF.Exp(log + 0.045f * lumps - 0.016f * crags) * (1f + pocket + tunnel);

            //Bedding ledges on the walls: limestone lies in beds, and where a harder bed outcrops the wall steps in under a
            //narrow shelf. Each bed rolls its own depth (squared, so most are slight) and only patches of wall carry them,
            //or the walls would be banded like contour lines (the mountain's zebra, docs/scenes/mountains.md)
            float wall = 1f - up;
            if (wall > 0f)
            {
                float y = Centre.Y + radius * u.Y;
                float warp = 11f * CavernNoise.Fbm(q * 2.6f + new Vector3(5f, 41f, 2f), 2);
                float s = (y + warp) / 13f;
                float bed = MathF.Floor(s);
                float f = s - bed;
                float roll = CavernNoise.Hash((int)bed, 958, 11);
                float depth = 1.5f + 6f * roll * roll;
                float band = ShaderMath.SmoothStep(0.50f, 0.68f, f) * (1f - ShaderMath.SmoothStep(0.86f, 1f, f));
                float patch = ShaderMath.SmoothStep(0.08f, 0.32f, CavernNoise.Fbm(q * 2.4f + new Vector3(23f, 5f, 61f), 2));
                float ledge = depth * band * patch * wall;
                radius -= ledge;
                medium -= ledge;
            }

            return radius;
        }

        /// <inheritdoc cref="ShellRadius(Vector3, out float)"/>
        public float ShellRadius(Vector3 u) => ShellRadius(u, out _);

        /// <summary>The shell's point in the unit direction <paramref name="u"/> from the centre.</summary>
        public Vector3 ShellPoint(Vector3 u) => Centre + u * ShellRadius(u);

        /// <summary>How many passages lead off the hall (#984): a chapter intro opens inside one.</summary>
        public int PassageCount => _tunnelAxis.Length;

        /// <summary>
        /// One passage (#984): the unit direction from <see cref="Centre"/> its shell runs back along, and how far the shell
        /// stands from the centre along it with the passage and without it - the hall's wall at the mouth, and the passage's
        /// far end, which the shell's soft cone makes a dead end.
        /// </summary>
        public (Vector3 Axis, float Mouth, float End) Passage(int t)
        {
            Vector3 axis = _tunnelAxis[t];
            float end = ShellRadius(axis);
            return (axis, end / (1f + _tunnelDepth[t]), end);
        }

        /// <summary>Whether <paramref name="p"/> is inside the shell by at least <paramref name="margin"/> (radially).</summary>
        public bool InsideShell(Vector3 p, float margin = 0f)
        {
            Vector3 d = p - Centre;
            float length = d.Length();
            if (length < 1e-3f) return true;
            return length + margin < ShellRadius(d / length);
        }

        /// <summary>The shell's normal at the unit direction <paramref name="u"/>, facing into the hall, by central
        /// differences of the shell over a tangent frame that is a function of the direction alone.</summary>
        public Vector3 ShellNormal(Vector3 u, float epsilon = 0.0025f)
        {
            Vector3 helper = MathF.Abs(u.Y) < 0.9f ? Vector3.Up : Vector3.Right;
            Vector3 t1 = Vector3.Normalize(Vector3.Cross(u, helper));
            Vector3 t2 = Vector3.Cross(u, t1);

            Vector3 a = ShellPoint(Vector3.Normalize(u + t1 * epsilon));
            Vector3 b = ShellPoint(Vector3.Normalize(u - t1 * epsilon));
            Vector3 c = ShellPoint(Vector3.Normalize(u + t2 * epsilon));
            Vector3 d = ShellPoint(Vector3.Normalize(u - t2 * epsilon));
            Vector3 n = Vector3.Cross(a - b, c - d);
            if (Vector3.Dot(n, u) > 0f) n = -n;
            return Vector3.Normalize(n);
        }

        /// <summary>The hall's wall at height <paramref name="y"/> along the horizontal <paramref name="bearing"/> (a unit
        /// vector in XZ): the first distance from the axis where the shell closes. Marched, then bisected.</summary>
        public float FindWall(Vector2 bearing, float y)
        {
            float r = 30f, step = 6f;
            while (r < 900f && InsideShell(new Vector3(bearing.X * r, y, bearing.Y * r))) r += step;
            float lo = r - step, hi = r;
            for (int i = 0; i < 18; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (InsideShell(new Vector3(bearing.X * mid, y, bearing.Y * mid))) lo = mid; else hi = mid;
            }
            return 0.5f * (lo + hi);
        }

        /// <summary>The vault straight over (<paramref name="x"/>, <paramref name="z"/>): where a vertical line from the lake
        /// first leaves the shell.</summary>
        public float VaultHeight(float x, float z)
        {
            float y = WaterY, step = 4f;
            while (y < WaterY + 400f && InsideShell(new Vector3(x, y, z))) y += step;
            float lo = y - step, hi = y;
            for (int i = 0; i < 16; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (InsideShell(new Vector3(x, mid, z))) lo = mid; else hi = mid;
            }
            return 0.5f * (lo + hi);
        }

        /// <summary>The wall's distance from the axis at the waterline along the bearing (<paramref name="x"/>, <paramref name="z"/>),
        /// off the table built at construction.</summary>
        public float WallAtWater(float x, float z)
        {
            float bearing = MathF.Atan2(z, x);
            if (bearing < 0f) bearing += MathHelper.TwoPi;
            float f = bearing / MathHelper.TwoPi * WALL_TABLE;
            int i = (int)MathF.Floor(f);
            float t = f - i;
            float a = _wallAtWater[((i % WALL_TABLE) + WALL_TABLE) % WALL_TABLE];
            float b = _wallAtWater[(((i + 1) % WALL_TABLE) + WALL_TABLE) % WALL_TABLE];
            return a + (b - a) * t;
        }

        #endregion

        #region The lake's bed

        /// <summary>
        /// The lake's bed and shores at (<paramref name="x"/>, <paramref name="z"/>): deep in the middle, rising towards the
        /// wall to a beach where the shore is gentle and staying under the water where the wall plunges, rubble along every
        /// waterline, the rock islands standing out of it, and rising on past the wall (hidden behind it) so the bed always
        /// closes the hall from below.
        /// </summary>
        public float FloorHeight(float x, float z)
        {
            float r = MathF.Sqrt(x * x + z * z);
            Vector2 bearing = r > 1e-3f ? new Vector2(x / r, z / r) : Vector2.UnitX;
            float wall = WallAtWater(x, z);
            Vector3 p = new(x, 0f, z);

            float bed = WaterY - 26f - 12f * CavernNoise.Fbm(p * 0.011f + _shift, 2);
            float beach = ShaderMath.SmoothStep(-0.02f, 0.30f, CavernNoise.Fbm(new Vector3(bearing.X, 0f, bearing.Y) * 1.7f + _shift * 0.5f, 2));
            float width = 8f + 44f * beach;
            float t = ShaderMath.SmoothStep(wall - width, wall + 3f, r);
            float shoreTop = WaterY + (-4f + 9f * beach) + 2.5f * CavernNoise.Fbm(p * 0.045f + _shift, 2);
            float h = bed + (shoreTop - bed) * t;
            h += MathF.Max(0f, r - wall) * 0.6f;

            foreach (CavernOutcrop o in Outcrops)
            {
                float d = Vector2.Distance(new Vector2(x, z), o.Centre) / o.Radius;
                if (d >= 1.6f) continue;
                float lump = 1f + 0.35f * CavernNoise.Fbm(p * 0.21f + new Vector3(o.Centre.X, 3f, o.Centre.Y), 2);
                float k = MathF.Max(0f, 1f - d * d / (1.6f * 1.6f));
                float mound = (WaterY - 14f) + (o.Height + 14f) * k * k * lump;
                h = SmoothMax(h, mound, 3f);
            }

            //Rubble: boulders along the waterline, wherever the bed comes near it
            float shore = ShaderMath.SmoothStep(WaterY - 5f, WaterY + 1f, h);
            if (shore > 0f) h += 1.8f * shore * (CavernNoise.Ridged(p * 0.16f + _shift, 2) - 0.25f);
            return h;
        }

        private static float SmoothMax(float a, float b, float k)
        {
            float hh = Math.Clamp(0.5f + 0.5f * (b - a) / k, 0f, 1f);
            return a + (b - a) * hh + k * hh * (1f - hh);
        }

        /// <summary>The bed's normal, by central differences.</summary>
        public Vector3 FloorNormal(float x, float z, float e = 0.8f)
        {
            float hx = FloorHeight(x + e, z) - FloorHeight(x - e, z);
            float hz = FloorHeight(x, z + e) - FloorHeight(x, z - e);
            return Vector3.Normalize(new Vector3(-hx, 2f * e, -hz));
        }

        #endregion

        #region Placement

        private void PlaceOutcrops(Random rng)
        {
            //Rock islands in the lake, standing between the arena and the walls: what the crystals and stalagmites stand on,
            //and what breaks the water into a lake rather than a floor
            float start = (float)rng.NextDouble() * MathHelper.TwoPi;
            for (int i = 0; i < 7; i++)
            {
                float bearing = start + i * 2.39996f + ((float)rng.NextDouble() - 0.5f) * 0.4f;
                Vector2 dir = new(MathF.Cos(bearing), MathF.Sin(bearing));
                float wall = WallAtWater(dir.X, dir.Y);
                float r = MathHelper.Lerp(64f, MathF.Max(80f, wall * 0.7f), (float)rng.NextDouble());
                Outcrops.Add(new CavernOutcrop(dir * r, MathHelper.Lerp(8f, 17f, (float)rng.NextDouble()),
                    MathHelper.Lerp(2f, 8f, (float)rng.NextDouble())));
            }
        }

        private void PlaceClusters(Random rng)
        {
            CavernCrystalConfig crystals = Config.Crystals;
            int index = 0;

            //One on the crown of most outcrops
            foreach (CavernOutcrop o in Outcrops)
            {
                if (rng.NextDouble() < 0.25) continue;
                Vector2 at = o.Centre + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * o.Radius * 0.4f;
                AddCluster(rng, at, at, index++, MathHelper.Lerp(1.3f, 1.9f, (float)rng.NextDouble()));
            }

            //And along the shore at the wall's foot, on beaches, a few round the hall
            for (int attempt = 0; attempt < 300 && index < 8; attempt++)
            {
                float bearing = (float)rng.NextDouble() * MathHelper.TwoPi;
                Vector2 dir = new(MathF.Cos(bearing), MathF.Sin(bearing));
                float wall = WallAtWater(dir.X, dir.Y);
                Vector2 at = dir * (wall - 4f - 10f * (float)rng.NextDouble());
                if (FloorHeight(at.X, at.Y) < WaterY - 0.5f) continue;
                bool crowded = false;
                foreach (Vector3 rolled in _rolled)
                    if (Vector2.Distance(new Vector2(rolled.X, rolled.Z), at) < 70f) { crowded = true; break; }
                if (crowded) continue;
                AddCluster(rng, at, OutOfTheWater(dir, at, wall), index++, MathHelper.Lerp(1.4f, 2.2f, (float)rng.NextDouble()));
            }

            PlaceWallClusters(rng, index);
        }

        //Where the roll put each cluster's base, in the order of Clusters. The decisions that follow a roll and that the rest of
        //the hall's rolls hang on (how crowded a shore is, where a stalagmite may stand) are made against these, so that
        //moving a cluster to dry ground (below) leaves every other formation exactly where it rolled
        private readonly List<Vector3> _rolled = new();

        //The test above lets in a bed down to half a unit under the water (the rubble dips and rises along a beach), and a
        //cluster rolled there stood in the shallows (#1017). It goes to the nearest dry ground instead: outwards, where the bed
        //rises to the wall, then along the shore a degree at a time to either side, keeping its distance from the wall and
        //the room round the clusters already placed. Nothing is rolled here (see _rolled).
        private Vector2 OutOfTheWater(Vector2 dir, Vector2 at, float wall)
        {
            float inFront = wall - at.Length();
            for (int step = 0; step <= 180; step++)
            {
                float turn = MathHelper.ToRadians((step + 1) / 2 * (step % 2 == 0 ? -1 : 1));
                float cos = MathF.Cos(turn), sin = MathF.Sin(turn);
                Vector2 d = new(dir.X * cos - dir.Y * sin, dir.X * sin + dir.Y * cos);
                float wallThere = WallAtWater(d.X, d.Y);
                for (float r = wallThere - inFront; r < wallThere - 1.5f; r += 0.5f)
                {
                    Vector2 p = d * r;
                    //Dry enough that a prism leaning off it comes out of the rock over the water
                    if (FloorHeight(p.X, p.Y) < WaterY + SEAT_DRY + 0.5f) continue;
                    bool crowded = false;
                    foreach (CavernCluster c in Clusters)
                        if (Vector2.Distance(new Vector2(c.Base.X, c.Base.Z), p) < 70f) { crowded = true; break; }
                    if (!crowded) return p;
                }
            }
            return at;
        }

        private void AddCluster(Random rng, Vector2 rolled, Vector2 at, int index, float size)
        {
            Vector3 normal = FloorNormal(at.X, at.Y, 1.5f);
            AddCluster(rng, new Vector3(at.X, FloorHeight(at.X, at.Y) - 0.6f, at.Y), Vector3.Normalize(Vector3.Lerp(Vector3.Up, normal, 0.6f)),
                new Vector3(rolled.X, FloorHeight(rolled.X, rolled.Y) - 0.6f, rolled.Y), index, size, true);
        }

        //Up on the walls: clusters grown out of ledges between the waterline and the vault, where the play camera, looking
        //across the hall over the island, sees them glow and light the rock round them
        private void PlaceWallClusters(Random rng, int index)
        {
            for (int attempt = 0; attempt < 4000 && Clusters.Count < 12; attempt++)
            {
                Vector3 u = RandomUpper(rng, -0.06f, 0.24f);
                Vector3 p = ShellPoint(u);
                if (p.Y < WaterY + 8f || p.Y > WaterY + 52f) continue;
                Vector3 n = ShellNormal(u, 0.01f);
                if (n.Y < (attempt < 2500 ? 0.22f : 0.0f)) continue;
                bool crowded = false;
                foreach (Vector3 rolled in _rolled)
                    if (Vector3.Distance(rolled, p) < 60f) { crowded = true; break; }
                if (crowded) continue;
                Vector3 up = Vector3.Normalize(n + Vector3.Up * 0.7f);
                AddCluster(rng, p - n * 0.8f, up, p - n * 0.8f, index++, MathHelper.Lerp(1.1f, 1.7f, (float)rng.NextDouble()), false);
            }
        }

        //How far under the rock's surface every corner of a prism's foot is put at the least, and how far over the water the
        //bed must stand where a prism comes out of it. The mesh the draw builds is a chord of the functions it samples, and a
        //crest or a crag can stand over it: by up to 0.8 on the bed at the coarse detail, and on the shell by a share of the
        //distance from the centre (the cells grow with it, and the crags with them), which is what the other two are
        private const float SEAT_MARGIN = 0.5f, SEAT_DRY = 0.8f, SEAT_BED_SAG = 0.8f, SEAT_SAG = 0.007f;

        private void AddCluster(Random rng, Vector3 foot, Vector3 up, Vector3 rolled, int index, float size, bool onBed)
        {
            //Alternating cyan and magenta round the hall with a lean either way, so neighbours differ
            float hue = (index % 2 == 0 ? 0.08f : 0.92f) + ((float)rng.NextDouble() - 0.5f) * 0.16f;
            var cluster = new CavernCluster(foot, up, Math.Clamp(hue, 0f, 1f), (float)rng.NextDouble() * MathHelper.TwoPi, size);

            int prisms = 6 + rng.Next(6);
            Vector3 side = Vector3.Normalize(Vector3.Cross(up, MathF.Abs(up.Y) > 0.9f ? Vector3.Right : Vector3.Up));
            Vector3 other = Vector3.Cross(up, side);
            for (int k = 0; k < prisms; k++)
            {
                bool main = k == 0;
                float lean = main ? 0.12f : MathHelper.Lerp(0.25f, 0.75f, (float)rng.NextDouble());
                float around = (float)rng.NextDouble() * MathHelper.TwoPi;
                Vector3 axis = Vector3.Normalize(up + (side * MathF.Cos(around) + other * MathF.Sin(around)) * lean);
                float length = size * (main ? MathHelper.Lerp(11f, 15f, (float)rng.NextDouble()) : MathHelper.Lerp(3.5f, 10f, (float)rng.NextDouble()));
                float radius = size * (main ? 2.1f : MathHelper.Lerp(0.7f, 1.6f, (float)rng.NextDouble()));
                float spread = main ? 0f : size * MathHelper.Lerp(1.2f, 3.6f, (float)rng.NextDouble());
                Vector3 dir = side * MathF.Cos(around) + other * MathF.Sin(around);
                Vector3 normal = SurfaceNormal(foot + dir * spread, onBed);
                axis = HoldToNormal(axis, normal);
                Vector3 baseAt = SeatPrism(foot, dir, spread, axis, radius, onBed ? Vector3.Down : -normal, onBed);
                cluster.Prisms.Add(new CavernPrism(baseAt, axis, radius, length, radius * MathHelper.Lerp(1.3f, 2.2f, (float)rng.NextDouble()),
                    (float)rng.NextDouble() * MathHelper.TwoPi));
            }

            Clusters.Add(cluster);
            _rolled.Add(rolled);
        }

        /// <summary>
        /// Where one prism's foot goes (#1017). The cluster's base is a single point seated in the rock, and a prism stands up
        /// to a few units from it across a plane the bed and the walls do not lie in: rubble, an island's dome and a ledge's
        /// curve put the ground a unit or two under the prism, and the foot hung in the air. So each foot is seated on its own,
        /// sunk <paramref name="into"/> the rock (straight down on the bed, against the surface's normal on a wall: along the
        /// prism's own axis a foot slid off the flank of a bump it was sinking into) until the whole disc of its foot (twelve
        /// points round, since the hexagon's turn is rolled later) is inside the rock by <see cref="SEAT_MARGIN"/>; a foot
        /// already deeper than that stays where it was. On the lake's bed a prism that would come out of the rock under the
        /// water is pulled back towards the base, in eighths, until it comes out above it.
        /// </summary>
        private Vector3 SeatPrism(Vector3 foot, Vector3 dir, float spread, Vector3 axis, float radius, Vector3 into, bool onBed)
        {
            const int RING = 12;
            Vector3 helper = MathF.Abs(axis.Y) < 0.9f ? Vector3.Up : Vector3.Right;
            Vector3 s = Vector3.Normalize(Vector3.Cross(axis, helper));
            Vector3 o = Vector3.Cross(axis, s);
            Span<Vector3> ring = stackalloc Vector3[RING];
            for (int i = 0; i < RING; i++)
            {
                float a = i * MathHelper.TwoPi / RING;
                ring[i] = (s * MathF.Cos(a) + o * MathF.Sin(a)) * radius;
            }

            Vector3 c = foot;
            for (int pull = 0; pull <= 8; pull++)
            {
                Vector3 baseAt = foot + dir * (spread * (1f - pull / 8f)) - axis * (radius * 0.6f);
                c = baseAt;
                for (float depth = 0f; depth <= SEAT_MAX_DEPTH; depth += 0.15f)
                {
                    c = baseAt + into * depth;
                    bool seated = InRock(c, SEAT_MARGIN, !onBed);
                    for (int i = 0; i < RING && seated; i++) seated = InRock(c + ring[i], SEAT_MARGIN, !onBed);
                    if (seated) break;
                }
                if (!onBed) break;

                //Where the axis comes out of the rock
                Vector3 exit = c;
                for (float t = 0f; t <= SEAT_MAX_DEPTH + 4f && InRock(exit, -SEAT_BED_SAG, !onBed); t += 0.15f) exit = c + axis * t;
                if (exit.Y >= WaterY + SEAT_DRY) break;
            }
            return c;
        }

        private const float SEAT_MAX_DEPTH = 8f;

        /// <summary>The rock's normal facing the hall at <paramref name="at"/>: the bed's, or the shell's in the direction of
        /// the point from the centre.</summary>
        private Vector3 SurfaceNormal(Vector3 at, bool onBed)
        {
            if (onBed) return FloorNormal(at.X, at.Z, 1.5f);
            Vector3 d = at - Centre;
            return ShellNormal(d / MathF.Max(d.Length(), 1e-3f), 0.01f);
        }

        //A flat foot cut by a surface it meets at a slant has to be buried by its radius times the slant's tangent to get every
        //corner under: a prism leaning 70 degrees off the normal along a steep ledge by three radii, which is the whole prism
        //in the wall. So a prism is held within this far of the surface's normal at its own foot, turned towards it if it leans
        //more (a ledge's up and a prism's lean add to 70 degrees; a bed's seldom do)
        private const float MAX_TILT = MathHelper.PiOver4;

        private static Vector3 HoldToNormal(Vector3 axis, Vector3 n)
        {
            float cos = Vector3.Dot(axis, n);
            if (cos >= MathF.Cos(MAX_TILT)) return axis;
            Vector3 along = axis - n * cos;
            float length = along.Length();
            if (length < 1e-4f) return axis;
            return Vector3.Normalize(n * MathF.Cos(MAX_TILT) + along / length * MathF.Sin(MAX_TILT));
        }

        /// <summary>Whether <paramref name="p"/> is inside the rock by at least <paramref name="margin"/>: under the lake's bed,
        /// or outside the shell (radially). The rock the draw builds is the one sheet of both.</summary>
        private bool InRock(Vector3 p, float margin, bool onWall)
        {
            //The bed is built out to thirty units past the wall at the waterline, and its height field runs on far beyond that
            //(rising at 0.6 a unit): over a hall that widens above the waterline it says "rock" in the hall's own air
            float wall = WallAtWater(p.X, p.Z);
            float r2 = p.X * p.X + p.Z * p.Z;
            if (r2 < (wall + 20f) * (wall + 20f) && p.Y <= FloorHeight(p.X, p.Z) - margin - SEAT_BED_SAG) return true;
            //The shell is far from the middle of the lake: a point on an island is not asked about it
            if (!onWall && p.Y < WaterY + 30f && r2 < (wall - 25f) * (wall - 25f)) return false;
            Vector3 d = p - Centre;
            float length = d.Length();
            return length > 1e-3f && length - ShellRadius(d / length) >= margin + SEAT_SAG * length;
        }

        private void PlaceColumns(Random rng)
        {
            //Flowstone columns standing in the lake, a stalactite grown down to its stalagmite: the one formation spanning
            //the water to the vault, and what stands the hall up. Clear of the arena's air and of each other, never in front
            //of a crystal cluster's island
            for (int attempt = 0; attempt < 400 && Columns.Count < 5; attempt++)
            {
                float bearing = (float)rng.NextDouble() * MathHelper.TwoPi;
                Vector2 dir = new(MathF.Cos(bearing), MathF.Sin(bearing));
                float wall = WallAtWater(dir.X, dir.Y);
                float r = MathHelper.Lerp(95f, wall * 0.82f, (float)rng.NextDouble());
                Vector2 at = dir * r;
                bool clear = true;
                foreach (CavernColumn c in Columns) if (Vector2.Distance(c.Axis, at) < 80f) clear = false;
                foreach (CavernOutcrop o in Outcrops) if (Vector2.Distance(o.Centre, at) < o.Radius + 18f) clear = false;
                if (!clear) continue;
                float bottom = MathF.Min(FloorHeight(at.X, at.Y), WaterY - 4f) - 2f;
                float top = VaultHeight(at.X, at.Y) + 4f;
                if (top - bottom < 40f || top - bottom > 220f) continue;
                Columns.Add(new CavernColumn(at, bottom, top, MathHelper.Lerp(5.5f, 10f, (float)rng.NextDouble()), (float)rng.NextDouble() * 100f));
            }
        }

        private void PlaceStalactites(Random rng)
        {
            //CURTAINS first (#757): rows of stalactites hanging along a line on the vault, the longest in the middle of the
            //row, the shortest at its ends - the fringe every reference hangs where the ceiling bends down into the wall.
            //Then scattered singles over the rest of the vault
            int curtains = 0;
            for (int attempt = 0; attempt < 3000 && curtains < 34; attempt++)
            {
                Vector3 u = RandomUpper(rng, 0.10f, 0.80f);
                Vector3 n = ShellNormal(u);
                if (n.Y > -0.35f) continue;
                Vector3 start = ShellPoint(u);
                Vector3 along = Vector3.Normalize(Vector3.Cross(Vector3.Up, new Vector3(u.X, 0f, u.Z)));
                along = Vector3.Normalize(along + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 0.8f);
                int count = 10 + rng.Next(18);
                float spacing = MathHelper.Lerp(1.6f, 3.2f, (float)rng.NextDouble());
                float longest = MathHelper.Lerp(10f, 34f, (float)rng.NextDouble());
                bool placed = false;
                for (int k = 0; k < count; k++)
                {
                    float s = (k - count * 0.5f) * spacing;
                    Vector3 guess = start + along * s + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 1.6f;
                    guess = ShellPoint(Vector3.Normalize(guess - Centre));
                    float envelope = 1f - MathF.Pow(MathF.Abs(k - count * 0.5f) / (count * 0.5f + 0.5f), 2f);
                    float length = longest * (0.25f + 0.75f * envelope) * MathHelper.Lerp(0.6f, 1.15f, (float)rng.NextDouble());
                    float girth = MathHelper.Lerp(0.7f, 1.8f, (float)rng.NextDouble()) * (0.6f + 0.4f * length / 30f);
                    if (TryHang(guess, length, girth, rng, out CavernHanging hanging)) { Stalactites.Add(hanging); placed = true; }
                }
                if (placed) curtains++;
            }

            for (int attempt = 0; attempt < 6000 && Stalactites.Count < 760; attempt++)
            {
                Vector3 u = RandomUpper(rng, 0.10f, 0.97f);
                Vector3 p = ShellPoint(u);
                float length = MathHelper.Lerp(4f, 26f, MathF.Pow((float)rng.NextDouble(), 1.6f));
                float girth = MathHelper.Lerp(0.6f, 3.4f, (float)rng.NextDouble()) * (0.5f + 0.5f * length / 26f);
                //Clustered, as drip lines are: a single is kept where a slow field says the rock drips
                float drip = CavernNoise.Fbm(u * 6f + _shift, 2);
                if (drip < -0.05f) continue;
                if (TryHang(p, length, girth, rng, out CavernHanging hanging)) Stalactites.Add(hanging);
            }
        }

        private Vector3 RandomUpper(Random rng, float minY, float maxY)
        {
            float y = MathHelper.Lerp(minY, maxY, (float)rng.NextDouble());
            float bearing = (float)rng.NextDouble() * MathHelper.TwoPi;
            float h = MathF.Sqrt(MathF.Max(0f, 1f - y * y));
            return new Vector3(MathF.Cos(bearing) * h, y, MathF.Sin(bearing) * h);
        }

        //A stalactite hung from the vault at `anchor`, a point ON the shell: its root up in the rock, its tip clear of the
        //arena's air and of the lake, on a downward-facing patch of vault (a cone hung on a wall would stand out of it sideways)
        private bool TryHang(Vector3 anchor, float length, float girth, Random rng, out CavernHanging hanging)
        {
            hanging = default;
            Vector3 near = anchor;
            Vector3 d = near - Centre;
            if (d.LengthSquared() < 1f) return false;
            Vector3 u = Vector3.Normalize(d);
            if (u.Y < 0.06f) return false;
            Vector3 n = ShellNormal(u);
            if (n.Y > -0.35f) return false;
            float top = anchor.Y;
            if (top < WaterY + 30f) return false;
            //The root goes up into the rock by more on a sloping patch, where the vault falls away from one side of the cone
            float embed = 2f + 6f * (1f + n.Y);
            Vector3 lean = Vector3.Normalize(new Vector3(((float)rng.NextDouble() - 0.5f) * 0.08f, -1f, ((float)rng.NextDouble() - 0.5f) * 0.08f));
            Vector3 root = new(near.X, top + embed, near.Z);
            //The tip, lean and all, clear of the arena's air and of the lake
            Vector3 tip = root + lean * (length + embed);
            if (tip.X * tip.X + tip.Z * tip.Z < ARENA_AIR_RADIUS * ARENA_AIR_RADIUS && tip.Y < ARENA_AIR_TOP) return false;
            if (tip.Y < WaterY + 12f) return false;
            hanging = new CavernHanging(root, lean, length + embed, girth, (float)rng.NextDouble() * 100f, rng.Next(3));
            return true;
        }

        private void PlaceStalagmites(Random rng)
        {
            //On the rock islands, round the clusters, and along the beaches - a stalagmite grows where water drips onto
            //rock that stands out of the lake
            foreach (CavernOutcrop o in Outcrops)
            {
                int count = 2 + rng.Next(4);
                for (int k = 0; k < count; k++)
                {
                    float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                    Vector2 at = o.Centre + new Vector2(MathF.Cos(a), MathF.Sin(a)) * o.Radius * MathHelper.Lerp(0.15f, 0.7f, (float)rng.NextDouble());
                    TryStand(at, MathHelper.Lerp(3f, 13f, (float)rng.NextDouble()), rng);
                }
            }

            for (int attempt = 0; attempt < 2000 && Stalagmites.Count < 90; attempt++)
            {
                float bearing = (float)rng.NextDouble() * MathHelper.TwoPi;
                Vector2 dir = new(MathF.Cos(bearing), MathF.Sin(bearing));
                float wall = WallAtWater(dir.X, dir.Y);
                Vector2 at = dir * (wall - 2f - 40f * (float)rng.NextDouble());
                TryStand(at, MathHelper.Lerp(2.5f, 16f, MathF.Pow((float)rng.NextDouble(), 1.5f)), rng);
            }
        }

        //Under a curtain hanging over dry rock, the stalagmites its drips have built (#757): each long stalactite over a beach
        //or an island has a partner standing under it, a third of the way up to its tip at most. Off a generator of their
        //own, so the rest of the hall rolls as it did without them
        private void PlaceStalagmitesUnderCurtains()
        {
            var rng = new Random(_seed + 757);
            int count = Stalactites.Count;
            for (int k = 0; k < count; k++)
            {
                CavernHanging s = Stalactites[k];
                if (s.Length < 12f || rng.NextDouble() > 0.6) continue;
                Vector3 tip = s.Root + s.Direction * s.Length;
                float floor = FloorHeight(tip.X, tip.Z);
                float gap = tip.Y - floor;
                if (gap < 8f) continue;
                TryStand(new Vector2(tip.X, tip.Z), MathF.Min(gap * MathHelper.Lerp(0.15f, 0.35f, (float)rng.NextDouble()), 12f), rng);
            }
        }

        //A cluster moved to dry ground (OutOfTheWater) stands where the stalagmites were not kept off it; they come off it now,
        //after every roll, so that nothing is rolled differently for it
        private void ClearStalagmitesOffMovedClusters()
        {
            for (int i = 0; i < Clusters.Count; i++)
            {
                var now = new Vector2(Clusters[i].Base.X, Clusters[i].Base.Z);
                if (Vector2.Distance(now, new Vector2(_rolled[i].X, _rolled[i].Z)) < 0.01f) continue;
                float keepOff = 5f * Clusters[i].Size;
                Stalagmites.RemoveAll(s => Vector2.Distance(new Vector2(s.Root.X, s.Root.Z), now) < keepOff);
            }
        }

        private void TryStand(Vector2 at, float height, Random rng)
        {
            float y = FloorHeight(at.X, at.Y);
            if (y < WaterY + 0.4f) return;
            for (int i = 0; i < Clusters.Count; i++)
                if (Vector2.Distance(new Vector2(_rolled[i].X, _rolled[i].Z), at) < 5f * Clusters[i].Size) return;
            float girth = MathHelper.Lerp(0.9f, 2.4f, (float)rng.NextDouble()) * (0.55f + 0.45f * height / 12f);
            Stalagmites.Add(new CavernHanging(new Vector3(at.X, y - 1.5f, at.Y), Vector3.Up, height + 1.5f, girth,
                (float)rng.NextDouble() * 100f, rng.Next(3)));
        }

        private void PlaceShafts(Random rng)
        {
            //Two shafts of pale light through cracks in the vault, slanting down to the lake beside the arena: never through
            //the air over the arena, where they would fall across the cluster
            float start = (float)rng.NextDouble() * MathHelper.TwoPi;
            for (int i = 0; i < 2; i++)
            {
                float bearing = start + i * MathHelper.Pi + ((float)rng.NextDouble() - 0.5f) * 0.8f;
                Vector2 dir = new(MathF.Cos(bearing), MathF.Sin(bearing));
                float r = MathHelper.Lerp(80f, 125f, (float)rng.NextDouble());
                Vector2 landing = dir * r;
                Vector2 tilt = new Vector2(-dir.Y, dir.X) * MathHelper.Lerp(-0.25f, 0.25f, (float)rng.NextDouble()) + dir * 0.18f;
                Vector3 direction = Vector3.Normalize(new Vector3(tilt.X, -1f, tilt.Y));
                //Up from the landing along the beam to the vault
                Vector3 source = new(landing.X, WaterY, landing.Y);
                float step = 2f;
                while (InsideShell(source - direction * step) && source.Y < WaterY + 400f) source -= direction * step;
                float landY = MathF.Max(FloorHeight(landing.X, landing.Y), WaterY);
                Vector3 land = new(landing.X, landY, landing.Y);
                Shafts.Add(new CavernShaft(source, direction, Vector3.Distance(source, land), MathHelper.Lerp(5.5f, 8f, (float)rng.NextDouble()), land));
            }
        }

        private void PlaceGlowworms(Random rng, int count)
        {
            //The constellation (#507): on the vault's downward-facing rock, dense in patches and bare between them, never
            //down the walls or into the passages. A glowworm is a point on the real surface, lifted a little off it
            for (int attempt = 0; attempt < count * 12 && Glowworms.Count < count; attempt++)
            {
                Vector3 u = RandomUpper(rng, 0.08f, 1f);
                float patch = CavernNoise.Fbm(u * 3.4f + _shift * 1.7f, 3);
                float density = ShaderMath.SmoothStep(-0.02f, 0.30f, patch);
                if (rng.NextDouble() > density) continue;
                Vector3 p = ShellPoint(u);
                Vector3 n = ShellNormal(u, 0.004f);
                if (n.Y > -0.15f) continue;
                Glowworms.Add(new CavernGlowworm(p + n * 0.25f, (float)rng.NextDouble() * MathHelper.TwoPi,
                    MathHelper.Lerp(0.7f, 1.35f, (float)rng.NextDouble())));
            }
        }

        #endregion

        #region The ends in the rock

        //How far under the drawn rock every point of a formation's end is put at the least, and how far apart the points are that
        //are asked along the straight edge from one vertex of the ring to the next. ⚠ Asked at the vertices alone, a crease of
        //the rock stood over an edge between two that were in: a facet is up to 2.7 units wide on a stalactite and 7.3 on a
        //column, and the rock rose by up to 2 in it. The margin is past what the rock does between two points this near, but for
        //one end in some two hundred thousand (1,000 halls)
        private const float END_MARGIN = 0.15f, EDGE_STEP = 0.5f;

        //How finely the way on into the rock is searched, and how far. A column's head by a wall may have to go up most of the
        //vault's height; past the end of the search it is left where it was placed
        private const float CARRY_STEP = 0.25f, CARRY_MOST = 90f;

        //How far a stalactite's root may run straight on before it is turned towards the rock beside it, and the turns it may
        //take: the least that brings it in that near, or the one with the shortest way of all. A right angle is level to a wall
        private const float STRAIGHT_MOST = 3f;
        private static readonly float[] TURNS = { MathHelper.Pi / 6f, MathHelper.Pi / 3f, MathHelper.PiOver2 };

        /// <summary>
        /// Carries a stalactite's root, a column's head and a stalagmite's foot on into the rock until the whole ring it ends in
        /// is inside (#1451, #1452). A formation is placed by the rock at its middle and its end is a level ring round that
        /// point, so on a slope of the vault or of an island the downhill side of the ring stood in the air and the flat cut
        /// showed. <b>A column's foot is not seated</b>: it stands under the lake, and on a slope of the bed its rim may be over it.
        /// <para>
        /// <b>The body does not move</b>: its tip, its girth, its shape and its rolled length stay, and
        /// <see cref="CavernHanging.Carry"/> and <see cref="CavernColumn.Carry"/> say how much more of it there is behind the
        /// root. And it is done after every roll, off no generator, so nothing else in the hall moves for it either.
        /// </para>
        /// <para>
        /// <b>The ring is the drawn one and so is the rock</b> (<see cref="CavernGeometry.ConeRing"/>,
        /// <see cref="CavernGeometry.ColumnRing"/>, <see cref="CavernDrawnRock"/>), each detail's own facets against that
        /// detail's own mesh, on every detail that draws the formation at once: one hall is right on every tier.
        /// <see cref="GroundSettling.RestHeight"/>, the rule for a thing with a flat underside, asks a level circle, and
        /// neither end is one: a stalactite leans, and the lumps and the drip rings move a rim in and out by up to a third of
        /// its girth, by another figure at every depth.
        /// </para>
        /// <para>
        /// <b>A stalagmite whose foot stands on, or reaches over the edge of, ground some tier does not draw is taken
        /// away</b>: the bed ends <see cref="CavernGeometry.BedKept"/> past the wall, and down a passage there is nothing
        /// after it to stand on.
        /// </para>
        /// </summary>
        private void SeatFormations()
        {
            CavernGeometry.Detail[] details = { CavernGeometry.Detail.Fine, CavernGeometry.Detail.Coarse, CavernGeometry.Detail.Potato };
            var rocks = new CavernDrawnRock[details.Length];
            var taken = new int[details.Length];
            for (int d = 0; d < details.Length; d++) rocks[d] = new CavernDrawnRock(this, details[d]);
            var drawnBy = new bool[details.Length];

            for (int k = 0; k < Stalactites.Count; k++)
            {
                CavernHanging s = Stalactites[k];
                for (int d = 0; d < details.Length; d++) drawnBy[d] = CavernGeometry.Draws(details[d], s, false, ref taken[d]);
                Stalactites[k] = RootInRock(s, carried => EndInRock(carried, false, details, rocks, drawnBy));
            }

            Stalagmites.RemoveAll(s => !StandsOnDrawnBed(s, details, rocks, taken));
            for (int k = 0; k < Stalagmites.Count; k++)
            {
                CavernHanging s = Stalagmites[k];
                for (int d = 0; d < details.Length; d++) drawnBy[d] = CavernGeometry.Draws(details[d], s, true, ref taken[d]);
                float carry = Carry(CARRY_MOST, carry => EndInRock(s.Carried(carry), true, details, rocks, drawnBy));
                if (carry < float.PositiveInfinity) Stalagmites[k] = s.Carried(carry);
            }

            for (int k = 0; k < Columns.Count; k++)
            {
                CavernColumn c = Columns[k];
                float carry = Carry(CARRY_MOST, carry => HeadInRock(c, carry, details, rocks));
                if (carry < float.PositiveInfinity) Columns[k] = c.Carried(carry);
            }
        }

        //How far an end is carried on: the least that puts its ring in the rock, nought for one that is in as it was placed, and
        //without end where nothing up to `most` does
        private static float Carry(float most, Func<float, bool> inRock)
        {
            for (float carry = 0f; carry <= most; carry += CARRY_STEP)
                if (inRock(carry)) return carry;
            return float.PositiveInfinity;
        }

        //A stalactite with its root carried on to where it ends in the rock. Straight on where that is near. ⚠ Under a lip of the
        //wall it is not: the way up from the lip is the hall's own air, and a stub of ten units went on as a pole of thirty six.
        //There the root turns to the rock beside it, against the wall's normal
        private CavernHanging RootInRock(CavernHanging s, Func<CavernHanging, bool> inRock)
        {
            float least = Carry(STRAIGHT_MOST, carry => inRock(s.Carried(carry)));
            if (least < float.PositiveInfinity) return s.Carried(least);

            Vector3 turned = default;
            least = Carry(CARRY_MOST, carry => inRock(s.Carried(carry)));
            Vector3 aside = -ShellNormal(Vector3.Normalize(s.Root - Centre));
            aside -= s.Direction * Vector3.Dot(aside, s.Direction);
            if (aside.LengthSquared() > 1e-4f)
            {
                aside.Normalize();
                foreach (float turn in TURNS)
                {
                    float carry = Carry(MathF.Min(least, CARRY_MOST), carry => inRock(s.Carried(carry, aside * turn)));
                    if (carry < least) { least = carry; turned = aside * turn; }
                    if (least <= STRAIGHT_MOST) break;
                }
            }
            return least < float.PositiveInfinity ? s.Carried(least, turned) : s;
        }

        //Whether a stalactite's or a stalagmite's end, as it is carried, is in the rock of every detail that draws it
        private static bool EndInRock(CavernHanging s, bool standing, CavernGeometry.Detail[] details, CavernDrawnRock[] rocks, bool[] drawnBy)
        {
            Span<Vector3> room = stackalloc Vector3[MOST_FACETS];
            for (int d = 0; d < details.Length; d++)
            {
                if (!drawnBy[d]) continue;
                Span<Vector3> ring = room[..details[d].Around];
                CavernGeometry.ConeRing(s, standing, 0f, s.Carry, ring);
                if (!RingInRock(ring, rocks[d], standing, END_MARGIN)) return false;
            }
            return true;
        }

        private static bool HeadInRock(CavernColumn c, float carry, CavernGeometry.Detail[] details, CavernDrawnRock[] rocks)
        {
            Span<Vector3> room = stackalloc Vector3[MOST_FACETS];
            for (int d = 0; d < details.Length; d++)
            {
                Span<Vector3> ring = room[..CavernGeometry.ColumnAround(details[d])];
                CavernGeometry.ColumnRing(c, 1f, carry, ring);
                if (!RingInRock(ring, rocks[d], false, END_MARGIN)) return false;
            }
            return true;
        }

        //Whether a ring is `margin` in one detail's drawn rock all the way round, its edges and not its vertices alone: under the
        //bed for a foot, behind the shell for a root. The vertices first, since most rings that are out are out at one
        private static bool RingInRock(ReadOnlySpan<Vector3> ring, CavernDrawnRock rock, bool bed, float margin)
        {
            foreach (Vector3 p in ring)
                if (!In(p)) return false;
            for (int a = 0; a < ring.Length; a++)
            {
                Vector3 p = ring[a], q = ring[(a + 1) % ring.Length];
                int cuts = (int)MathF.Ceiling(Vector3.Distance(p, q) / EDGE_STEP);
                for (int i = 1; i < cuts; i++)
                    if (!In(Vector3.Lerp(p, q, i / (float)cuts))) return false;
            }
            return true;

            bool In(Vector3 p) => (bed ? rock.BedHeight(p.X, p.Z) - p.Y : rock.DepthInShell(p)) >= margin;
        }

        //Whether a stalagmite's foot is over a bed that is drawn, all of it, on each detail that draws the stalagmite after
        //the `taken` stalactites it draws already (Potato takes all its share of those, so it asks nothing here)
        private static bool StandsOnDrawnBed(CavernHanging s, CavernGeometry.Detail[] details, CavernDrawnRock[] rocks, int[] taken)
        {
            Span<Vector3> room = stackalloc Vector3[MOST_FACETS];
            for (int d = 0; d < details.Length; d++)
            {
                int before = taken[d];
                if (!CavernGeometry.Draws(details[d], s, true, ref before)) continue;
                Span<Vector3> ring = room[..details[d].Around];
                CavernGeometry.ConeRing(s, true, 0f, 0f, ring);
                if (!RingInRock(ring, rocks[d], true, float.MinValue)) return false;
            }
            return true;
        }

        //Room for the widest ring of the finest detail, a column's
        private static readonly int MOST_FACETS = CavernGeometry.ColumnAround(CavernGeometry.Detail.Fine);

        #endregion

        #region Queries

        /// <summary>
        /// About how far <paramref name="p"/> stands from rock, water or a formation (a lower bound only where the shell's
        /// radial distance is one): what a lens path is checked against. Negative inside something.
        /// </summary>
        public float Clearance(Vector3 p)
        {
            Vector3 d = p - Centre;
            float length = MathF.Max(d.Length(), 1e-3f);
            float clearance = (ShellRadius(d / length) - length) * 0.8f;
            clearance = MathF.Min(clearance, p.Y - MathF.Max(FloorHeight(p.X, p.Z), WaterY));

            foreach (CavernColumn c in Columns)
                clearance = MathF.Min(clearance, Vector2.Distance(new Vector2(p.X, p.Z), c.Axis) - c.Girth * 1.6f);
            foreach (CavernHanging s in Stalactites)
                clearance = MathF.Min(clearance, HangingDistance(p, s) - s.Girth);
            foreach (CavernHanging s in Stalagmites)
                clearance = MathF.Min(clearance, HangingDistance(p, s) - s.Girth);
            foreach (CavernCluster c in Clusters)
                clearance = MathF.Min(clearance, Vector3.Distance(p, c.Base + c.Up * 6f * c.Size) - 9f * c.Size);
            return clearance;
        }

        //To the axis of the body and of what carries its root into the rock, which is drawn as the body is
        private static float HangingDistance(Vector3 p, CavernHanging s)
        {
            float body = SegmentDistance(p, s.Root, s.Tip);
            if (s.Carry == 0f) return body;
            Vector3 turned = s.CarryAt(MathF.Min(s.Carry, s.TurnLength), out _);
            return MathF.Min(body, MathF.Min(SegmentDistance(p, s.Root, turned), SegmentDistance(p, turned, s.End)));
        }

        private static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Math.Clamp(Vector3.Dot(p - a, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0f, 1f);
            return Vector3.Distance(p, a + ab * t);
        }

        #endregion
    }

    /// <summary>A rock island in the lake: its centre in XZ, its radius and how far it stands out of the water.</summary>
    public readonly struct CavernOutcrop
    {
        public readonly Vector2 Centre;
        public readonly float Radius, Height;

        public CavernOutcrop(Vector2 centre, float radius, float height)
        {
            Centre = centre;
            Radius = radius;
            Height = height;
        }
    }

    /// <summary>A crystal cluster: where it grows, which way is up from its rock, its hue on the cyan-magenta axis, the
    /// phase of its breath, its size, and its prisms.</summary>
    public sealed class CavernCluster
    {
        public readonly Vector3 Base, Up;
        public readonly float Hue, Phase, Size;
        public readonly List<CavernPrism> Prisms = new();

        public CavernCluster(Vector3 foot, Vector3 up, float hue, float phase, float size)
        {
            Base = foot;
            Up = up;
            Hue = hue;
            Phase = phase;
            Size = size;
        }

        /// <summary>Where the cluster's light is taken from: up its axis, in the middle of its prisms.</summary>
        public Vector3 LightPosition => Base + Up * (5f * Size);
    }

    /// <summary>One crystal: a six-sided prism from <see cref="Base"/> along <see cref="Axis"/>, <see cref="Radius"/> to a
    /// corner, <see cref="Length"/> to the shoulder, then a pyramid <see cref="Tip"/> long; turned <see cref="Turn"/> round its axis.</summary>
    public readonly struct CavernPrism
    {
        public readonly Vector3 Base, Axis;
        public readonly float Radius, Length, Tip, Turn;

        public CavernPrism(Vector3 baseAt, Vector3 axis, float radius, float length, float tip, float turn)
        {
            Base = baseAt;
            Axis = axis;
            Radius = radius;
            Length = length;
            Tip = tip;
            Turn = turn;
        }
    }

    /// <summary>A flowstone column: its axis in XZ, its foot and its head as they were placed (its shape is measured between
    /// the two), its girth, a seed, and how far over <see cref="Top"/> the head is carried on to end in the rock.</summary>
    public readonly struct CavernColumn
    {
        public readonly Vector2 Axis;
        public readonly float Bottom, Top, Girth, Seed, Carry;

        public CavernColumn(Vector2 axis, float bottom, float top, float girth, float seed, float carry = 0f)
        {
            Axis = axis;
            Bottom = bottom;
            Top = top;
            Girth = girth;
            Seed = seed;
            Carry = carry;
        }

        /// <summary>The same column with its head carried <paramref name="carry"/> on into the rock.</summary>
        public CavernColumn Carried(float carry) => new(Axis, Bottom, Top, Girth, Seed, carry);
    }

    /// <summary>
    /// A stalactite or stalagmite: its root as it was placed, the direction it grows, its length from that root to its tip,
    /// its girth at the root, a seed, which of the shapes it takes, and how far behind the root, and turned
    /// which way, the body is carried on to end in the rock. <see cref="Length"/> is the rolled figure: whatever chooses among the formations chooses by it (the
    /// stalagmites under a curtain, what a tier draws, what is solid), so carrying an end moves none of those choices.
    /// </summary>
    public readonly struct CavernHanging
    {
        public readonly Vector3 Root, Direction;
        public readonly float Length, Girth, Seed, Carry;
        public readonly int Shape;

        /// <summary>Where what carries the end turns to, a direction across the body as long as the turn's angle: nought for one
        /// that goes straight on.</summary>
        public readonly Vector3 Turn;

        public CavernHanging(Vector3 root, Vector3 direction, float length, float girth, float seed, int shape, float carry = 0f, Vector3 turn = default)
        {
            Root = root;
            Direction = direction;
            Length = length;
            Girth = girth;
            Seed = seed;
            Shape = shape;
            Carry = carry;
            Turn = turn;
        }

        /// <summary>Where the body ends in the rock: the middle of the drawn mesh's first ring.</summary>
        public Vector3 End => CarryAt(Carry, out _);

        //How wide the turn is, in girths: past the widest the lumps and the drip rings make a root, so that no ring of it cuts
        //another on the inside
        private const float TURN_RADIUS = 1.4f;

        /// <summary>How much of the way into the rock the turn takes; from there on it is straight.</summary>
        public float TurnLength => Turn.Length() * TURN_RADIUS * Girth;

        /// <summary>The point <paramref name="far"/> behind the root on the way into the rock, and the direction the way has
        /// there: straight on along the body, or an arc towards <see cref="Turn"/> and straight on from its end.</summary>
        public Vector3 CarryAt(float far, out Vector3 way)
        {
            Vector3 up = -Direction;
            float turn = Turn.Length();
            if (turn < 1e-3f)
            {
                way = up;
                return Root + up * far;
            }

            Vector3 aside = Turn / turn;
            float radius = TURN_RADIUS * Girth, angle = MathF.Min(far / radius, turn);
            way = up * MathF.Cos(angle) + aside * MathF.Sin(angle);
            return Root + (up * MathF.Sin(angle) + aside * (1f - MathF.Cos(angle))) * radius + way * MathF.Max(far - turn * radius, 0f);
        }

        public Vector3 Tip => Root + Direction * Length;

        /// <summary>The same formation with its end carried <paramref name="carry"/> on into the rock, turning by
        /// <paramref name="turn"/>.</summary>
        public CavernHanging Carried(float carry, Vector3 turn = default) => new(Root, Direction, Length, Girth, Seed, Shape, carry, turn);
    }

    /// <summary>A glowworm: its point, the phase of its breath and its size against the others.</summary>
    public readonly struct CavernGlowworm
    {
        public readonly Vector3 Position;
        public readonly float Phase, Size;

        public CavernGlowworm(Vector3 position, float phase, float size)
        {
            Position = position;
            Phase = phase;
            Size = size;
        }
    }

    /// <summary>A shaft of light: the crack it enters by, the way it falls, how far, its radius at the crack, and where it lands.</summary>
    public readonly struct CavernShaft
    {
        public readonly Vector3 Source, Direction, Landing;
        public readonly float Length, Radius;

        public CavernShaft(Vector3 source, Vector3 direction, float length, float radius, Vector3 landing)
        {
            Source = source;
            Direction = direction;
            Length = length;
            Radius = radius;
            Landing = landing;
        }
    }
}
