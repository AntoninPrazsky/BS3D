using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>What of a scene is solid</b> (#1343, #1344): the outline a ball that leaves the island comes down on or flies
    /// into, as data with no physics in it. <c>Prazsky.BS3D.Physics</c>' <c>SceneColliders</c> turns it into statics; this
    /// library references no Bepu and says only where things are: the ground as a height (<see cref="Ground"/>), and what
    /// stands on it or closes it in as boxes (<see cref="Boxes"/>: a city's towers), cylinders (<see cref="Cylinders"/>:
    /// poles, trunks, bales) and plain triangles (<see cref="Triangles"/>: a tent's canvas, a hall's rock, a spruce's
    /// crown). A scene gives any of them and none is required: a city has no ground a ball could reach, a cavern is
    /// triangles alone.
    /// <para>
    /// <b>The ground is the ground as drawn round the island</b>, not the terrain's field alone: the scene's
    /// <see cref="TerrainMirror"/> with whatever is banked over it at the island's foot (the bank of
    /// <see cref="IslandBerm"/>, the desert's drift), since that is where a ball that goes over the rim lands. A collider
    /// on the bare field would stand a ball up to a unit and a half inside the bank, and one in the desert 2.6 inside
    /// the drift, which is out of sight.
    /// </para>
    /// <para>
    /// <b>A scene opts in</b> (<see cref="Backdrop.TryGetSolids"/>, false by default): a collider that disagrees with the
    /// picture, a ball lying in the air or sunk in the ground, reads worse than a ball that passes through, so a scene
    /// gets one only once it has been checked against its picture. The factories here are what the backdrops call with
    /// their live configs and seeds, and what the logic tests call with the defaults, so the tests stand a ball on the
    /// very ground the game builds.
    /// </para>
    /// <para>
    /// ⚠ What the mirrors leave out, the collider leaves out: the brook's water (the mirror is its bed, and a ball lies
    /// on it), the aurora's snow collars round the trunks, and the straight
    /// facets a coarse camera grid draws between its vertices where the field is curved (the meadow's cells are 5.5 units).
    /// </para>
    /// <para>
    /// <b>⚠ A triangle is solid on one side: the side that sees it wound clockwise</b>, which is the side this
    /// repository's procedural meshes show (CLAUDE.md, "Triangle winding"), so a drawn mesh's own index order is its
    /// collider's. From behind it is not there: a ball that got behind a wall falls away rather than hanging against
    /// its back. <see cref="SolidSurface"/> winds a triangle by the point it is to be met from, so a surface built
    /// here cannot be wound by a slip of the hand.
    /// </para>
    /// </summary>
    public sealed class SceneSolids
    {
        private static readonly SolidBox[] NO_BOXES = Array.Empty<SolidBox>();
        private static readonly SolidCylinder[] NO_CYLINDERS = Array.Empty<SolidCylinder>();
        private static readonly Vector3[] NO_TRIANGLES = Array.Empty<Vector3>();

        private readonly SolidBox[] _boxes;
        private readonly SolidCylinder[] _cylinders;
        private readonly Vector3[] _triangles;

        /// <summary>
        /// The world Y of the ground as drawn, banks included, over a world point; <b>null</b> for a scene whose ground
        /// no ball reaches (the city's street lies under the kill plane) or is given as <see cref="Triangles"/>.
        /// With a ground the island stands on it, and its outside is solid down to it.
        /// </summary>
        public Func<float, float, float> Ground { get; }

        /// <summary>
        /// How far from the island's axis the ground runs, in world units: infinity where it runs past everything a ball
        /// can be seen on (the collider ends it at its own far radius), the wall's radius under a tent.
        /// </summary>
        public float GroundReach { get; }

        /// <summary>
        /// Where the scene draws steps as a smooth slope, over a world point: the big top's seats, whose rows the pass
        /// paints on the cone it traces. A ball at rest there stays, as it would on a step, where on the ground it would
        /// roll down a slope as steep (<c>SceneColliders.STEP_RESISTANCE</c>, #1347). Null for a scene with none.
        /// </summary>
        public Func<float, float, bool> Steps { get; init; }

        /// <summary>The scene's boxes: a city's towers.</summary>
        public ReadOnlySpan<SolidBox> Boxes => _boxes;

        /// <summary>The scene's cylinders: poles, trunks, bales, boulders.</summary>
        public ReadOnlySpan<SolidCylinder> Cylinders => _cylinders;

        /// <summary>
        /// The scene's surfaces as plain triangles, three points each, every one solid on the side that sees it wound
        /// clockwise (see the class remarks).
        /// </summary>
        public ReadOnlySpan<Vector3> Triangles => _triangles;

        /// <param name="ground">The world Y of the ground as drawn over a world point.</param>
        public SceneSolids(Func<float, float, float> ground)
            : this(ground ?? throw new ArgumentNullException(nameof(ground)), float.PositiveInfinity, null, null, null)
        {
        }

        /// <param name="ground">The world Y of the ground as drawn over a world point, or null for none.</param>
        /// <param name="groundReach">How far from the axis the ground runs (<see cref="GroundReach"/>).</param>
        /// <param name="boxes">The scene's boxes, or null.</param>
        /// <param name="cylinders">The scene's cylinders, or null.</param>
        /// <param name="triangles">The scene's surfaces, three points a triangle, or null.</param>
        public SceneSolids(Func<float, float, float> ground, float groundReach, IReadOnlyCollection<SolidBox> boxes,
            IReadOnlyCollection<SolidCylinder> cylinders, IReadOnlyCollection<Vector3> triangles)
        {
            if (triangles != null && triangles.Count % 3 != 0)
                throw new ArgumentException("A surface is whole triangles: three points each.", nameof(triangles));
            if (!(groundReach > 0f)) throw new ArgumentOutOfRangeException(nameof(groundReach));

            Ground = ground;
            GroundReach = groundReach;
            _boxes = Copy(boxes, NO_BOXES);
            _cylinders = Copy(cylinders, NO_CYLINDERS);
            _triangles = Copy(triangles, NO_TRIANGLES);

            if (ground == null && _boxes.Length == 0 && _cylinders.Length == 0 && _triangles.Length == 0)
                throw new ArgumentException("A scene's outline with nothing in it: answer that the scene has none instead.");
        }

        private static T[] Copy<T>(IReadOnlyCollection<T> items, T[] none)
        {
            if (items == null || items.Count == 0) return none;

            T[] copy = new T[items.Count];
            int i = 0;
            foreach (T item in items) copy[i++] = item;
            return copy;
        }

        /// <summary>
        /// This outline with more standing on it: what a scene plants on its ground (the meadow's trunks and bales, the
        /// aurora's wood), added to the ground its factory gave.
        /// </summary>
        public SceneSolids With(IReadOnlyCollection<SolidBox> boxes, IReadOnlyCollection<SolidCylinder> cylinders,
            IReadOnlyCollection<Vector3> triangles)
        {
            static List<T> Joined<T>(T[] had, IReadOnlyCollection<T> more)
            {
                List<T> all = new(had.Length + (more?.Count ?? 0));
                all.AddRange(had);
                if (more != null) all.AddRange(more);
                return all;
            }

            return new SceneSolids(Ground, GroundReach, Joined(_boxes, boxes), Joined(_cylinders, cylinders),
                Joined(_triangles, triangles)) { Steps = Steps };
        }

        /// <summary>The meadow: its carved field under the bank its scatter builds (<see cref="MeadowScatter"/>), the pond with
        /// no bed (<see cref="UnderPond"/>).</summary>
        /// <param name="scatterSeed">The seed the scatter was built with, which rolls the bank's wander.</param>
        internal static SceneSolids Meadow(MeadowSceneConfig config, int scatterSeed) =>
            UnderBank((x, z) => UnderPond(TerrainMirror.Meadow(x, z, config), x, z, config), scatterSeed);

        /// <summary>
        /// How the pond's collider goes down from its shore (#1412): this much a unit under the ground there, and from <see cref="POND_NO_BED"/> units in
        /// there is none. The drawn shelf (<see cref="MeadowCarve.POND_SHELF_DEPTH"/>) is too shallow to go under in and takes up
        /// half the pond, so a ball that came down on it lay there in sight; on this slope it rolls in and goes under. ⚠ The
        /// bed cannot fall away at the shore itself: a facet of the collider is up to 3.2 units long out there, and the one that
        /// spans the step would take the dry bank down with it.
        /// </summary>
        internal const float POND_FALL = 0.45f, POND_NO_BED = 3.5f;

        /// <summary>The meadow's ground <paramref name="ground"/> high at (x, z), with no bed under the pond's water
        /// (<see cref="SceneWater"/>).</summary>
        internal static float UnderPond(float ground, float x, float z, MeadowSceneConfig config)
        {
            float inside = -MeadowPath.PondShore(x, z, config);
            return inside <= 0f ? ground : inside > POND_NO_BED ? NO_BED_Y : ground - POND_FALL * inside;
        }

        /// <summary>The mountains: the range under the bank of scree and snow (<see cref="IslandBermPlanting"/>).</summary>
        /// <param name="bermSeed">The seed the bank was built with.</param>
        internal static SceneSolids Mountain(MountainSceneConfig config, int bermSeed) =>
            UnderBank((x, z) => TerrainMirror.Mountain(x, z, config), bermSeed);

        /// <summary>The desert: the dunes under the drift the wind banks against the drum (<see cref="SandDriftMesh"/>).</summary>
        internal static SceneSolids Desert(DesertSceneConfig config)
        {
            Vector2 wind = new(config.Wind.X, config.Wind.Y);
            return new SceneSolids((x, z) =>
                MathF.Max(TerrainMirror.Desert(x, z, config), ArenaIsland.SandDriftSurfaceY(wind, x, z)));
        }

        /// <summary>
        /// The daytime forest: its floor as its grid draws it (<see cref="ForestBackdrop.DrawnFloor"/>'s grid, whose cells cut
        /// across the hills by up to 0.37), under the bank of litter and mossy boulders, which is built on the field itself
        /// (<see cref="IslandBermPlanting"/>).
        /// </summary>
        /// <param name="bankSeed">The seed the bank was built with.</param>
        internal static SceneSolids Forest(ForestSceneConfig config, int bankSeed)
        {
            Func<float, float, float> field = (x, z) => TerrainMirror.Forest(x, z, config);
            Func<float, float, float> vertex = KeptVertices(field);
            return new SceneSolids((x, z) => MathF.Max(
                TerrainGridCache.DrawnHeight(vertex, ForestBackdrop.FOREST_GRID_N, ForestBackdrop.FOREST_EXTENT, x, z),
                IslandBerm.SurfaceY(field, bankSeed, x, z)));
        }

        //A field that keeps the heights it has worked out, for a grid's vertices, which the colliders' ground asks for many times
        //over: asked from one thread, as the colliders are built
        private static Func<float, float, float> KeptVertices(Func<float, float, float> field)
        {
            var known = new Dictionary<(float, float), float>();
            return (x, z) =>
            {
                if (!known.TryGetValue((x, z), out float y)) known[(x, z)] = y = field(x, z);
                return y;
            };
        }

        /// <summary>
        /// The Moon: the plain as its grid draws it (<see cref="TerrainMirror.OnGrid"/>: the exact field stands up to 2.3
        /// units off the drawn ground at a crater's rim) under the dust drifted against the drum, which is built off the
        /// same grid ground.
        /// </summary>
        /// <param name="terrain">The plain's figures.</param>
        /// <param name="bankSeed">The seed the drift was built with.</param>
        internal static SceneSolids Moon(MoonTerrainConfig terrain, int bankSeed) =>
            UnderBank(MoonBackdrop.DrawnGround(terrain), bankSeed);

        /// <summary>The aurora: its snowfield as drawn, whose bank against the drum is in the field itself.</summary>
        /// <param name="ground">The snow's height, mounds and all (<c>AuroraBackdrop.GroundHeight</c>).</param>
        internal static SceneSolids Aurora(Func<float, float, float> ground) => new(ground);

        /// <summary>
        /// A city's towers (#1344): one box a tower box, as high as its roof stands (<see cref="City.RoofRise"/>, the
        /// cornice's slab laid over it; its half-unit overhang is left out), and nothing else. No ground: the street is
        /// under every kill plane, so a ball that misses the roofs falls out of the scene as it always did. Left out:
        /// the far skyline's slabs, over 440 units out where a ball is under three pixels, and what stands on the roofs
        /// (<see cref="CityRooftops"/>: masts and dishes a shot all but never meets).
        /// <para>
        /// From the host's own <see cref="City"/>, since the hosts draw the cities and no backdrop holds one: the
        /// layout is rolled at every launch and the day's is not the neon one's, so only the city on screen is the
        /// city to collide with.
        /// </para>
        /// </summary>
        /// <param name="city">The city as drawn.</param>
        /// <param name="lowest">The host's kill plane: a box whose roof stands under it is left out, since no ball
        /// reaches it (about a quarter of them).</param>
        public static SceneSolids City(City city, float lowest = float.NegativeInfinity)
        {
            ArgumentNullException.ThrowIfNull(city);

            List<SolidBox> boxes = new(city.TowerCount);
            for (int b = 0; b < city.TowerCount; b++)
            {
                //A unit box scaled and moved, axis-aligned (City's class remarks): its size is the diagonal, its centre the translation
                Matrix world = city.Buildings[b].World;
                float rise = city.RoofRise(b);
                Vector3 size = new(world.M11, world.M22 + rise, world.M33);
                Vector3 centre = new(world.M41, world.M42 + rise * 0.5f, world.M43);

                if (centre.Y + size.Y * 0.5f > lowest) boxes.Add(new SolidBox(centre, size));
            }

            return boxes.Count == 0 ? null : new SceneSolids(null, float.PositiveInfinity, boxes, null, null);
        }

        /// <summary>How many facets round the axis the big top's surfaces are turned in: at the wall one is 3.1 units wide
        /// and bows 0.013 off the true circle.</summary>
        internal const int TENT_SEGMENTS = 192;

        //Where the canvas is cut into rings between the wall and the crown, by radius: no ring's part over the island
        //reaches down beside the field (SceneColliders' CLEAR_HEIGHT), so the collider cuts it into statics that do not either
        private static readonly float[] CANVAS_RINGS = { 70f, 48f, 30f, 19f };

        //The crown's band over CrownY: Circus.fx's CROWN_BAND, as CircusBackdrop has it
        private const float TENT_CROWN_BAND = 3.5f;

        /// <summary>
        /// The big top (#1344): everything <c>Circus.fx</c> traces as a solid, from the same figures, since the picture is
        /// one analytic pass and these are its surfaces. The sawdust floor out to the wall as the ground; on it the ring's
        /// curb, the seats' rake with the riser under its front row, both cut away for the performers' entrance exactly as
        /// the pass cuts them, and the entrance's two side walls; round it the side wall and over it the canvas's cone, the
        /// crown's band and the disc that caps it; and the king poles as cylinders up to the canvas.
        /// <para>
        /// Left out: the truss ring and its lamps (the lamps turn), the bulb strings and the footlights (glows), and the
        /// arch painted on the wall. The rake is the smooth cone the pass traces, not steps, and it is the outline's
        /// <see cref="Steps"/>, so a ball holds on it as on a step.
        /// </para>
        /// </summary>
        /// <param name="asRows">The Potato path's big top (<c>PotatoBackdrop.CircusSolids</c>): its canvas closes at the crown
        /// with no band, its curb is one wall, and its seats are rows of treads and risers, which the caller adds as drawn, so
        /// the smooth rake is left out here.</param>
        internal static SceneSolids Circus(CircusSceneConfig config, bool asRows = false)
        {
            CircusTentConfig tent = config.Tent;
            CircusRingConfig ring = config.Ring;
            CircusSeatingConfig seats = config.Seating;
            float floorY = ring.FloorY;

            SolidSurface surface = new();
            const float whole = MathHelper.TwoPi;

            //The curb: its inner face met from the ring, its top from above, its outer face from outside; the Potato path's is
            //one wall, met from either side
            float curbTop = floorY + ring.CurbHeight, curbOut = ring.CurbRadius + (asRows ? 0f : ring.CurbThickness);
            surface.Band(0f, whole, TENT_SEGMENTS, (ring.CurbRadius, floorY), (ring.CurbRadius, curbTop), -1f, 0f);
            if (!asRows) surface.Band(0f, whole, TENT_SEGMENTS, (ring.CurbRadius, curbTop), (curbOut, curbTop), 0f, 1f);
            surface.Band(0f, whole, TENT_SEGMENTS, (curbOut, curbTop), (curbOut, floorY), 1f, 0f);

            //The seats: the riser under the front row and the rake's cone, from one edge of the entrance round to the other
            float frontY = floorY + seats.RowRise;
            float topY = frontY + (seats.OuterRadius - seats.InnerRadius) * seats.RowRise / seats.RowDepth;
            float entrance = MathHelper.ToRadians(seats.EntranceBearingDegrees);
            float halfGap = seats.EntranceWidth * 0.5f / seats.InnerRadius;
            float from = entrance + halfGap, span = whole - 2f * halfGap;
            if (!asRows)
            {
                surface.Band(from, span, TENT_SEGMENTS, (seats.InnerRadius, floorY), (seats.InnerRadius, frontY), -1f, 0f);
                surface.Band(from, span, TENT_SEGMENTS, (seats.InnerRadius, frontY), (seats.OuterRadius, topY), -1f, 1f);
            }

            //The entrance's side walls: the radial planes the seats are cut along, each met from the gap
            for (int side = -1; side <= 1; side += 2)
            {
                float bearing = entrance + side * halfGap;
                Vector3 along = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing));
                Vector3 gap = new Vector3(MathF.Cos(entrance), 0f, MathF.Sin(entrance)) * seats.OuterRadius + Vector3.UnitY * floorY;
                Vector3 a = along * seats.InnerRadius + Vector3.UnitY * floorY, b = along * seats.OuterRadius + Vector3.UnitY * floorY;
                Vector3 c = along * seats.OuterRadius + Vector3.UnitY * topY, d = along * seats.InnerRadius + Vector3.UnitY * frontY;
                surface.Facing(a, b, c, gap);
                surface.Facing(a, c, d, gap);
            }

            //The side wall, then the canvas from the wall's top to the crown in rings: r = a + b y, as the pass traces it
            surface.Band(0f, whole, TENT_SEGMENTS, (tent.WallRadius, floorY), (tent.WallRadius, tent.WallTopY), -1f, 0f);

            float roofB = (tent.CrownRadius - tent.WallRadius) / (tent.CrownY - tent.WallTopY);
            float roofA = tent.WallRadius - roofB * tent.WallTopY;
            float CanvasY(float radius) => (radius - roofA) / roofB;

            float outer = tent.WallRadius;
            foreach (float cut in CANVAS_RINGS)
            {
                if (cut >= outer || cut <= tent.CrownRadius) continue;
                surface.Band(0f, whole, TENT_SEGMENTS, (outer, CanvasY(outer)), (cut, CanvasY(cut)), -1f, -1f);
                outer = cut;
            }
            surface.Band(0f, whole, TENT_SEGMENTS, (outer, CanvasY(outer)), (tent.CrownRadius, tent.CrownY), -1f, -1f);

            //The crown: the band round the opening and the disc over it, met from below; the Potato path closes its canvas
            //with the disc at the crown
            float capY = tent.CrownY + (asRows ? 0f : TENT_CROWN_BAND);
            if (!asRows) surface.Band(0f, whole, TENT_SEGMENTS, (tent.CrownRadius, tent.CrownY), (tent.CrownRadius, capY), -1f, 0f);
            surface.Band(0f, whole, TENT_SEGMENTS, (tent.CrownRadius, capY), (0f, capY), 0f, -1f);

            //The king poles, on the pass's own bearings, from the floor to where each meets the canvas
            int poles = Math.Clamp(tent.KingPoleCount, 0, 6);
            List<SolidCylinder> cylinders = new(poles);
            for (int pole = 0; pole < poles; pole++)
            {
                float angle = (pole + 0.5f) * whole / poles;
                cylinders.Add(SolidCylinder.Upright(MathF.Cos(angle) * tent.KingPoleRadius, MathF.Sin(angle) * tent.KingPoleRadius,
                    floorY, CanvasY(tent.KingPoleRadius), tent.KingPoleThickness));
            }

            //The rake is steps, so a ball that stops on it stays: everything between the seats' front and back edges
            float inner = seats.InnerRadius * seats.InnerRadius, outerEdge = seats.OuterRadius * seats.OuterRadius;
            return new SceneSolids((_, _) => floorY, tent.WallRadius, null, cylinders, surface.Points)
            {
                Steps = (x, z) => x * x + z * z >= inner && x * x + z * z <= outerEdge,
            };
        }

        /// <summary>
        /// How far a rock must stand out of the ground to be solid to a ball (#1345): half a ball's radius. A smaller one a
        /// ball rolls over in the picture, and most of a strewn field is that small.
        /// </summary>
        public const float MIN_RISE = 0.25f;

        /// <summary>The outback: the land as drawn, the formations and the boulders on their feet in it, under the bank.</summary>
        /// <param name="bankSeed">The seed the bank was built with.</param>
        internal static SceneSolids Outback(OutbackSceneConfig config, int bankSeed) =>
            UnderBank((x, z) => TerrainMirror.Outback(x, z, config), bankSeed);

        /// <summary>The polar ice as the grid draws it, its crevasses and pressure ridge included; the island stands on it with no
        /// bank.</summary>
        internal static SceneSolids Polar(PolarSceneConfig config) => new(PolarBackdrop.DrawnGround(config));

        /// <summary>
        /// How far down the ground lies where a ball has gone into water (#1361): well under the hosts' kill plane (-42), so nothing
        /// stops it before the plane takes it.
        /// </summary>
        public const float NO_BED_Y = -60f;

        /// <summary>How far under the lagoon's level its sand still holds a ball, world units: a ball's radius and a little, the cavern
        /// lake's rule (<see cref="CavernSolids.BED_UNDER_WATER"/>), so the water's edge holds a ball that is half in it. Past it the
        /// ground falls away to <see cref="NO_BED_Y"/>. It also keeps the fall off the dry sand: the collider's facet that spans the
        /// step is up to three units long, and four of the beach's slope lie between here and the waterline.</summary>
        internal const float WADE_DEPTH = CavernSolids.BED_UNDER_WATER;

        /// <summary>
        /// The tropical beach as the grid draws it (<see cref="TropicalBackdrop.DrawnGround"/>), the far shore included, under
        /// the sand the wind drifted against the drum (<see cref="IslandBerm"/> off the exact field, as the drift is built).
        /// <b>The lagoon has no bed</b> (#1361): a ball that meets its water goes through and is gone, as in the sea and the
        /// cavern's lake (<see cref="SceneWater"/>).
        /// </summary>
        /// <param name="bankSeed">The seed the drift was built with.</param>
        internal static SceneSolids Tropical(TropicalSceneConfig config, int bankSeed)
        {
            Func<float, float, float> drawn = TropicalBackdrop.DrawnGround(config);
            Func<float, float, float> exact = (x, z) => TerrainMirror.Tropical(x, z, config);
            float waded = config.Water.LevelY - WADE_DEPTH, shore = TropicalBackdrop.WaterClipRadius(config);
            return new SceneSolids((x, z) =>
            {
                float ground = MathF.Max(drawn(x, z), IslandBerm.SurfaceY(exact, bankSeed, x, z));
                return ground < waded && x * x + z * z > shore * shore ? NO_BED_Y : ground;
            });
        }

        /// <summary>The volcano's field and the land past it as its mirror has them (<see cref="VolcanoLava.GroundHeight"/>), the
        /// lava's rivers included (they are drawn on the ground, not over it); the island stands in it with no bank.</summary>
        internal static SceneSolids Volcano(VolcanoLava lava) => new(lava.GroundHeight);

        /// <summary>
        /// Mars: its ground as the grid draws it (<see cref="MarsBackdrop.DrawnGround"/>, on <see cref="OffworldGround.MarsGround"/>,
        /// #1362), under the bank built on the flat plain.
        /// </summary>
        /// <param name="bankSeed">The seed the bank was built with, on the flat plain.</param>
        internal static SceneSolids Mars(MarsTerrainConfig terrain, int bankSeed)
        {
            Func<float, float, float> drawn = MarsBackdrop.DrawnGround(terrain);
            float Plain(float x, float z) => terrain.LevelY;
            return new SceneSolids((x, z) => MathF.Max(drawn(x, z), IslandBerm.SurfaceY(Plain, bankSeed, x, z)));
        }

        /// <summary>
        /// The Grid: its floor, flat at its level to the horizon, the distant solids where <see cref="GridLayout.PlaceSolids"/>
        /// stands them for the roll <paramref name="seedOffset"/>, and the landmark ring (<see cref="GridLayout.RingBoxes"/>).
        /// The light cycles ride the floor and are not solid.
        /// </summary>
        /// <param name="floorReach">How far the floor runs: to the horizon on the desktop, as far as the Potato path draws it there.</param>
        internal static SceneSolids Grid(GridSceneConfig config, int seedOffset, float floorReach = float.PositiveInfinity)
        {
            var boxes = new List<SolidBox>();

            //None without towers, as GridBackdrop builds none (BuildGridTowers returns before the solids and the ring)
            if (config.Towers.Count > 0)
            {
                foreach (GridSolid solid in GridLayout.PlaceSolids(config, seedOffset, null, out _)) boxes.Add(new SolidBox(solid.Centre, solid.Size));
                if (GridLayout.Landmark(config) is GridRing ring) boxes.AddRange(GridLayout.RingBoxes(ring, config.Landmark.Segments));
            }
            float level = config.Terrain.LevelY;
            return new SceneSolids((x, z) => level, floorReach, boxes, null, null);
        }

        /// <summary>The savanna: its plain under the bank, whose seed is the planting's (<see cref="SavannaScatter"/>).</summary>
        /// <param name="bankSeed">The seed the bank was built with.</param>
        internal static SceneSolids Savanna(SavannaSceneConfig config, int bankSeed) =>
            UnderBank((x, z) => TerrainMirror.Savanna(x, z, config), bankSeed);

        //The field with the island's bank over it, as everything planted on the bank stands (IslandBerm.SurfaceY)
        private static SceneSolids UnderBank(Func<float, float, float> field, int bankSeed) =>
            new((x, z) => MathF.Max(field(x, z), IslandBerm.SurfaceY(field, bankSeed, x, z)));
    }

    /// <summary>A box of a scene's outline (<see cref="SceneSolids.Boxes"/>): its centre, its size along its own axes, and
    /// how it is turned.</summary>
    public readonly struct SolidBox
    {
        /// <summary>The box's centre, in world units.</summary>
        public Vector3 Centre { get; }

        /// <summary>The box's whole width, height and depth along its own axes.</summary>
        public Vector3 Size { get; }

        /// <summary>How the box's axes stand in the world.</summary>
        public Quaternion Orientation { get; }

        /// <summary>A box with its axes along the world's.</summary>
        public SolidBox(Vector3 centre, Vector3 size) : this(centre, size, Quaternion.Identity) { }

        /// <summary>A box turned by <paramref name="orientation"/>.</summary>
        public SolidBox(Vector3 centre, Vector3 size, Quaternion orientation)
        {
            Centre = centre;
            Size = size;
            Orientation = orientation;
        }
    }

    /// <summary>A cylinder of a scene's outline (<see cref="SceneSolids.Cylinders"/>): flat-ended, about any axis.</summary>
    public readonly struct SolidCylinder
    {
        /// <summary>The middle of the cylinder's axis, in world units.</summary>
        public Vector3 Centre { get; }

        /// <summary>The axis' direction, a unit vector.</summary>
        public Vector3 Axis { get; }

        /// <summary>The cylinder's radius.</summary>
        public float Radius { get; }

        /// <summary>The cylinder's length along its axis.</summary>
        public float Length { get; }

        private SolidCylinder(Vector3 centre, Vector3 axis, float radius, float length)
        {
            Centre = centre;
            Axis = axis;
            Radius = radius;
            Length = length;
        }

        /// <summary>A cylinder standing upright over (<paramref name="x"/>, <paramref name="z"/>) from
        /// <paramref name="bottomY"/> to <paramref name="topY"/>.</summary>
        public static SolidCylinder Upright(float x, float z, float bottomY, float topY, float radius) =>
            new(new Vector3(x, (bottomY + topY) * 0.5f, z), Vector3.UnitY, radius, topY - bottomY);

        /// <summary>A cylinder from the middle of one end to the middle of the other.</summary>
        public static SolidCylinder Between(Vector3 from, Vector3 to, float radius)
        {
            Vector3 along = to - from;
            float length = along.Length();
            return new SolidCylinder((from + to) * 0.5f, length > 1e-6f ? along / length : Vector3.UnitY, radius, length);
        }

        /// <summary>
        /// A cylinder standing in an instance's own frame: about its local Y from <paramref name="bottom"/> to
        /// <paramref name="top"/> with <paramref name="radius"/>, all in the mesh's units, carried into the world by the
        /// instance's matrix: a rotation, a translation and a scale that is one across X and Z. Its Y may be longer (an aurora
        /// boulder grown taller, <see cref="GroundSettling.SeatStone"/>), so the height comes through the matrix and the radius off the X row.
        /// </summary>
        public static SolidCylinder Standing(in Matrix world, float bottom, float top, float radius, float offsetX = 0f, float offsetZ = 0f)
        {
            Vector3 from = Vector3.Transform(new Vector3(offsetX, bottom, offsetZ), world);
            Vector3 to = Vector3.Transform(new Vector3(offsetX, top, offsetZ), world);
            float scale = new Vector3(world.M11, world.M12, world.M13).Length();
            return Between(from, to, radius * scale);
        }
    }

    /// <summary>
    /// Triangles for <see cref="SceneSolids.Triangles"/>, each wound by the point it is to be met from, so the one-sided
    /// rule (a triangle is solid on the side that sees it wound clockwise) is stated where a surface is built as "the air
    /// is there" and never as an index order.
    /// </summary>
    public sealed class SolidSurface
    {
        private readonly List<Vector3> _points = new();

        /// <summary>The triangles so far, three points each.</summary>
        public IReadOnlyCollection<Vector3> Points => _points;

        /// <summary>How many triangles so far.</summary>
        public int Count => _points.Count / 3;

        /// <summary>Adds a triangle that is solid to a ball coming from <paramref name="air"/>'s side of it.</summary>
        public void Facing(Vector3 a, Vector3 b, Vector3 c, Vector3 air)
        {
            //Clockwise seen from the air: the right-handed normal points away from it
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), air - a) > 0f) (b, c) = (c, b);
            _points.Add(a);
            _points.Add(b);
            _points.Add(c);
        }

        /// <summary>Adds a triangle that is solid to a ball coming from the side <paramref name="inside"/> is NOT on: the
        /// skin of a shut solid, wound by a point within it.</summary>
        public void Skin(Vector3 a, Vector3 b, Vector3 c, Vector3 inside) => Facing(a, b, c, a + a - inside);

        /// <summary>Adds a triangle in the order given, which is the order a drawn mesh's own indices have it in.</summary>
        public void AsDrawn(Vector3 a, Vector3 b, Vector3 c)
        {
            _points.Add(a);
            _points.Add(b);
            _points.Add(c);
        }

        /// <summary>
        /// Adds a band of a surface turned round the Y axis: between the rings <paramref name="a"/> and
        /// <paramref name="b"/> (radius, height), over <paramref name="span"/> radians from <paramref name="fromAngle"/>
        /// in <paramref name="segments"/> facets, solid to a ball on the side (<paramref name="airOut"/>,
        /// <paramref name="airUp"/>) points to in the band's own section: outward or inward (negative), up or down.
        /// </summary>
        public void Band(float fromAngle, float span, int segments, (float Radius, float Y) a, (float Radius, float Y) b,
            float airOut, float airUp)
        {
            for (int i = 0; i < segments; i++)
            {
                float angle0 = fromAngle + span * i / segments, angle1 = fromAngle + span * (i + 1) / segments;
                float cos0 = MathF.Cos(angle0), sin0 = MathF.Sin(angle0), cos1 = MathF.Cos(angle1), sin1 = MathF.Sin(angle1);
                float cosMid = MathF.Cos((angle0 + angle1) * 0.5f), sinMid = MathF.Sin((angle0 + angle1) * 0.5f);

                Vector3 a0 = new(a.Radius * cos0, a.Y, a.Radius * sin0), a1 = new(a.Radius * cos1, a.Y, a.Radius * sin1);
                Vector3 b0 = new(b.Radius * cos0, b.Y, b.Radius * sin0), b1 = new(b.Radius * cos1, b.Y, b.Radius * sin1);

                float midRadius = (a.Radius + b.Radius) * 0.5f;
                Vector3 air = new((midRadius + airOut) * cosMid, (a.Y + b.Y) * 0.5f + airUp, (midRadius + airOut) * sinMid);

                //A ring of no radius has one point, and the facet is one triangle
                if (b.Radius > 0f) Facing(a0, b0, b1, air);
                if (a.Radius > 0f) Facing(a0, b1, a1, air);
            }
        }
    }
}
