using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    //What of the Potato path's backdrop a ball meets (#1345): SolidsOf, and the ground grids the scenes' builders draw from.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        /// <summary>
        /// One ground grid as a scene on this path draws it (<see cref="PotatoTerrainMesh"/>): <see cref="Cells"/> a side over
        /// ±<see cref="Extent"/>, the triangles wholly inside <see cref="Hole"/> left out, <see cref="Height"/> at its
        /// vertices. The scene's builder draws it (<see cref="Mesh"/>) and <see cref="SolidsOf"/> lays a ball's ground on it
        /// (<see cref="At"/>), so the two are one grid.
        /// </summary>
        internal readonly record struct GroundGrid(int Cells, float Extent, float Hole, Func<float, float, float> Height)
        {
            /// <summary>The grid as it is drawn.</summary>
            public PotatoTerrainMesh Mesh(GraphicsDevice graphicsDevice, Func<Vector3, Vector3, float> blend = null) =>
                new(graphicsDevice, Cells, Extent, Hole, Height, blend: blend);

            /// <summary>
            /// The height the grid draws at a point: <see cref="Height"/> at the vertices of the triangle the point lies in,
            /// interpolated across it, the cells split along the (x+1, z)-(x, z+1) diagonal as <see cref="PotatoTerrainMesh"/>
            /// splits them. Null outside the grid's square and, with <paramref name="honourHole"/>, in a triangle the hole
            /// leaves out.
            /// </summary>
            /// <param name="cache">The vertices' heights as far as they have been asked (<see cref="NewCache"/>, NaN where
            /// not yet), filled here: a collider asks each vertex a few times over, and a terrain's field is dear.</param>
            public float? At(float x, float z, bool honourHole, float[] cache = null)
            {
                float step = 2f * Extent / Cells;
                float gx = (x + Extent) / step, gz = (z + Extent) / step;
                if (!(gx >= 0f && gz >= 0f && gx <= Cells && gz <= Cells)) return null;

                int column = Math.Min((int)gx, Cells - 1), row = Math.Min((int)gz, Cells - 1);
                float u = gx - column, v = gz - row;

                //The corners as the mesh computes them, so the heights are its own to the bit
                float x0 = -Extent + column * step, x1 = -Extent + (column + 1) * step;
                float z0 = -Extent + row * step, z1 = -Extent + (row + 1) * step;
                Vector3 b = new(x1, Corner(column + 1, row, x1, z0, cache), z0), c = new(x0, Corner(column, row + 1, x0, z1, cache), z1);

                if (u + v <= 1f)
                {
                    Vector3 a = new(x0, Corner(column, row, x0, z0, cache), z0);
                    if (honourHole && InHole(a, b, c)) return null;
                    return a.Y + u * (b.Y - a.Y) + v * (c.Y - a.Y);
                }

                Vector3 d = new(x1, Corner(column + 1, row + 1, x1, z1, cache), z1);
                if (honourHole && InHole(b, c, d)) return null;
                return d.Y + (1f - u) * (c.Y - d.Y) + (1f - v) * (b.Y - d.Y);
            }

            /// <summary>A cache for <see cref="At"/>: one height a vertex, none asked yet.</summary>
            public float[] NewCache()
            {
                var cache = new float[(Cells + 1) * (Cells + 1)];
                Array.Fill(cache, float.NaN);
                return cache;
            }

            //The height at a vertex, from the cache once it has been asked
            private float Corner(int column, int row, float x, float z, float[] cache)
            {
                if (cache == null) return Height(x, z);
                ref float at = ref cache[row * (Cells + 1) + column];
                if (float.IsNaN(at)) at = Height(x, z);
                return at;
            }

            //PotatoTerrainMesh's rule: a triangle whose three corners are all inside the hole is left out
            private bool InHole(Vector3 a, Vector3 b, Vector3 c)
            {
                float hole2 = Hole * Hole;
                return a.X * a.X + a.Z * a.Z <= hole2 && b.X * b.X + b.Z * b.Z <= hole2 && c.X * c.X + c.Z * c.Z <= hole2;
            }
        }

        /// <summary>The savanna's config as this path draws it: no mounds under fires it does not draw (#887).</summary>
        internal static SavannaSceneConfig PotatoSavannaConfig()
        {
            var config = new SavannaSceneConfig();
            config.Campfire.MoundFootScale = 0f;
            return config;
        }

        internal static GroundGrid SavannaGround(SavannaSceneConfig config, float holeRadius) =>
            new(SAVANNA_CELLS, SAVANNA_EXTENT, holeRadius, (x, z) => TerrainMirror.Savanna(x, z, config));

        //The field uncut (#892): see Meadow
        internal static GroundGrid MeadowGround(MeadowSceneConfig config, float holeRadius) =>
            new(SAVANNA_CELLS, SAVANNA_EXTENT, holeRadius, (x, z) => TerrainMirror.MeadowGround(x, z, config));

        internal static GroundGrid MountainGround(MountainSceneConfig config, float holeRadius) =>
            new(MOUNTAIN_CELLS, MOUNTAIN_EXTENT, holeRadius, (x, z) => TerrainMirror.Mountain(x, z, config));

        internal static GroundGrid MoonGround(MoonTerrainConfig terrain, float holeRadius) =>
            new(RELIEF_CELLS, MOON_EXTENT, holeRadius, (x, z) => TerrainMirror.Moon(x, z, terrain));

        internal static GroundGrid VolcanoGround(VolcanoSceneConfig config, float holeRadius) =>
            new(RELIEF_CELLS, VOLCANO_EXTENT, holeRadius, (x, z) => TerrainMirror.VolcanoCone(x, z, config));

        /// <summary>The dunes: the near grid, and the coarse ring of far dunes out past the pyramids, sunk under it where the two overlap.</summary>
        internal static (GroundGrid Near, GroundGrid Far) DesertGround(DesertSceneConfig config, float holeRadius)
        {
            float Height(float x, float z) => TerrainMirror.Desert(x, z, config);
            return (new GroundGrid(SAVANNA_CELLS, SAVANNA_EXTENT, holeRadius, Height),
                new GroundGrid(DESERT_RING_CELLS, DESERT_RING_EXTENT, DESERT_RING_HOLE, (x, z) => Height(x, z) - DESERT_RING_SINK));
        }

        /// <summary>The aurora's snow: the near grid past the stand's last tree, and the ring of far ground under the far stand.</summary>
        internal static (GroundGrid Near, GroundGrid Far) AuroraGround(AuroraSceneConfig config, float holeRadius)
        {
            ForestSceneConfig terrain = config.Terrain;
            float Height(float x, float z) => TerrainMirror.Forest(x, z, terrain);
            float extent = MathF.Max(terrain.Trees.MaxRadius, terrain.HorizonHazeDistance) + AURORA_EXTENT_MARGIN;
            return (new GroundGrid(RELIEF_CELLS, extent, holeRadius, Height),
                new GroundGrid(AURORA_RING_CELLS, config.FarStand.OuterRadius + AURORA_EXTENT_MARGIN, extent - AURORA_RING_OVERLAP,
                    (x, z) => Height(x, z) - AURORA_RING_SINK));
        }

        /// <summary>
        /// What of a scene as this path draws it a ball comes down on or stops against (#1345): the Potato path's answer to
        /// <see cref="Backdrop.TryGetSolids"/>, from the same grids and layouts its builders draw, so the hosts can hand a
        /// level the scenery this path shows. Null for a scene with nothing to meet (the sea and the scenes this path does
        /// not draw, space, the dream).
        /// <para>
        /// <b>The ground is the grid as drawn</b> (<see cref="GroundGrid.At"/>), the higher of the near grid and the ring of
        /// far ground where the two overlap, which is the one the depth buffer shows from above; a ball past the near grid's inscribed circle in a scene with one grid has no ground, as the
        /// corners of its square are seen only far off. <b>What stands on it is solid where this path draws the desktop's
        /// own shapes</b>: the Grid's solids and ring, the big top's tent, rows of seats and poles (<see cref="CircusSolids"/>), a city's blocks within
        /// <see cref="CITY_REACH"/>, and the cavern's rock, formations and crystals as its own coarse meshes. The plantings
        /// are not: this path draws a tree as a column and a blob or a cone on a stem (<see cref="AddScatter"/>), so a
        /// ball passes through them, as it passes through the boulders.
        /// </para>
        /// </summary>
        /// <param name="lowest">The host's kill plane: a city's block whose roof stands under it is left out.</param>
        /// <param name="chamber">The cavern's hall as a backdrop placed it, or null to place it here (hundreds of ms).</param>
        /// <param name="city">The city as a backdrop laid it out, or null to lay it out here.</param>
        public static SceneSolids SolidsOf(SceneKind scene, int seedOffset, CitySceneConfig cityConfig, float holeRadius, float lowest,
            CavernChamber chamber = null, City city = null)
        {
            switch (scene)
            {
                case SceneKind.Savanna: return Drawn(SavannaGround(PotatoSavannaConfig(), holeRadius));
                case SceneKind.Meadow:
                {
                    //No bed under the pond, as on the desktop's path (#1412): the water is drawn over the field here, and a ball goes
                    //through it all the same
                    var config = new MeadowSceneConfig();
                    SceneSolids field = Drawn(MeadowGround(config, holeRadius));
                    return new SceneSolids((x, z) => SceneSolids.UnderPond(field.Ground(x, z), x, z, config), field.GroundReach, null, null, null);
                }
                case SceneKind.Mountain: return Drawn(MountainGround(new MountainSceneConfig(), holeRadius));
                case SceneKind.Moon: return Drawn(MoonGround(new MoonSceneConfig().Terrain, holeRadius));
                case SceneKind.Volcano: return Drawn(VolcanoGround(new VolcanoSceneConfig(), holeRadius));
                case SceneKind.Desert:
                {
                    (GroundGrid near, GroundGrid far) = DesertGround(new DesertSceneConfig(), holeRadius);
                    return Drawn(near, far);
                }
                case SceneKind.Aurora:
                {
                    (GroundGrid near, GroundGrid far) = AuroraGround(new AuroraSceneConfig(), holeRadius);
                    return Drawn(near, far);
                }
                case SceneKind.Grid:
                {
                    //The floor as far as this path draws it, and the desktop's solids where GridLayout stands them, as Grid draws them
                    var config = new GridSceneConfig();
                    return SceneSolids.Grid(config, seedOffset, config.Terrain.HorizonHazeDistance);
                }
                case SceneKind.Circus: return CircusSolids(new CircusSceneConfig());
                case SceneKind.City:
                case SceneKind.NeonCity:
                    if (city == null && cityConfig == null) return null;
                    return CitySolids(city ?? new City(cityConfig, scene == SceneKind.NeonCity, ArenaIsland.RADIUS), lowest);
                case SceneKind.Cavern: return CavernSolidsOf(chamber ?? new CavernChamber(new CavernSceneConfig(), seedOffset));
                default: return null;
            }
        }

        //The ground drawn by these grids, the first the near one: the highest of them where they overlap, which is the one the
        //depth buffer shows from above; a ring counts only where its hole has left its triangle. Off every grid (past the near
        //grid's square in a scene with one, which is past its reach), the near grid's edge. Each grid's vertices are kept as
        //they are asked: the hosts build a level's colliders on the main thread, never two at once
        private static SceneSolids Drawn(params GroundGrid[] grids)
        {
            GroundGrid near = grids[0];
            var caches = new float[grids.Length][];
            for (int g = 0; g < grids.Length; g++) caches[g] = grids[g].NewCache();

            float Ground(float x, float z)
            {
                float best = float.NegativeInfinity;
                for (int g = 0; g < grids.Length; g++)
                    if (grids[g].At(x, z, honourHole: g > 0, caches[g]) is float y && y > best) best = y;
                if (!float.IsNegativeInfinity(best)) return best;

                //The clamped point is on the square's edge, where a cell's float step can still put it a hair past the last
                //column: the field there, which is the grid's own at its edge
                float edgeX = Math.Clamp(x, -near.Extent, near.Extent), edgeZ = Math.Clamp(z, -near.Extent, near.Extent);
                return near.At(edgeX, edgeZ, false, caches[0]) ?? near.Height(edgeX, edgeZ);
            }

            float reach = near.Extent;
            for (int g = 1; g < grids.Length; g++) reach = MathF.Max(reach, grids[g].Extent);
            return new SceneSolids(Ground, reach, null, null, null);
        }

        /// <summary>
        /// A city's blocks as CityOf draws them: every box of <see cref="City.Buildings"/> within <see cref="CITY_REACH"/> of
        /// the axis, a unit box scaled and moved (the cornices' slabs among them, so a roof is solid as it is drawn), whose top stands over
        /// <paramref name="lowest"/>.
        /// </summary>
        internal static SceneSolids CitySolids(City city, float lowest)
        {
            var boxes = new List<SolidBox>();
            foreach (ModelInstance building in city.Buildings)
            {
                Matrix world = building.World;
                Vector3 centre = world.Translation, size = new(world.M11, world.M22, world.M33);
                if (MathF.Sqrt(centre.X * centre.X + centre.Z * centre.Z) > CITY_REACH) continue;
                if (centre.Y + size.Y * 0.5f > lowest) boxes.Add(new SolidBox(centre, size));
            }

            return boxes.Count == 0 ? null : new SceneSolids(null, float.PositiveInfinity, boxes, null, null);
        }

        /// <summary>
        /// The cavern as this path draws it: its rock (<see cref="CavernGeometry.BuildRock"/> at
        /// <see cref="CavernGeometry.Detail.Potato"/>), its formations and its crystals, each triangle solid on the side it is
        /// drawn to be seen from. Under the lake the desktop's rule (<see cref="CavernSolids"/>): the floor holds a ball only
        /// where it stands out of the water, by a ball's radius and a little (<see cref="CavernSolids.BED_UNDER_WATER"/>),
        /// and a wall runs down to <see cref="CavernSolids.SHELL_UNDER_WATER"/> under it, so a ball that goes into the lake
        /// sinks to the kill plane on either path.
        /// </summary>
        internal static SceneSolids CavernSolidsOf(CavernChamber chamber)
        {
            var surface = new SolidSurface();
            float water = chamber.WaterY;

            (VertexPositionNormalTexture[] rock, int[] rockIndices) = CavernGeometry.BuildRock(chamber, CavernGeometry.Detail.Potato);
            for (int i = 0; i + 2 < rockIndices.Length; i += 3)
            {
                Vector3 a = rock[rockIndices[i]].Position, b = rock[rockIndices[i + 1]].Position, c = rock[rockIndices[i + 2]].Position;
                float top = MathF.Max(a.Y, MathF.Max(b.Y, c.Y));

                //A floor faces up, a wall sideways or down: CAVERN_FLOOR_FACING of the triangle's normal
                Vector3 normal = Vector3.Cross(b - a, c - a);
                bool floor = MathF.Abs(normal.Y) > CAVERN_FLOOR_FACING * normal.Length();
                if (top < water - (floor ? CavernSolids.BED_UNDER_WATER : CavernSolids.SHELL_UNDER_WATER)) continue;
                surface.AsDrawn(a, b, c);
            }

            AddAsDrawn(surface, CavernGeometry.BuildFormations(chamber, CavernGeometry.Detail.Potato));
            for (int k = 0; k < chamber.Clusters.Count; k++) AddAsDrawn(surface, CavernGeometry.BuildClusterPlain(chamber.Clusters[k], k));

            return new SceneSolids(null, float.PositiveInfinity, null, null, surface.Points);
        }

        //How steep a face of the cavern's rock may be and still be its floor: the share of its normal that is up
        private const float CAVERN_FLOOR_FACING = 0.7f;

        /// <summary>
        /// The big top as this path draws it: the desktop's tent (<see cref="SceneSolids.Circus"/>) with the canvas closed at
        /// the crown and a curb of one wall, and the seats as the rows <see cref="BigTopSeats"/> draws, tread for tread, where
        /// the desktop's are the smooth rake its pass traces (a ball on the cone hung up to a row's rise over a drawn tread).
        /// </summary>
        internal static SceneSolids CircusSolids(CircusSceneConfig config)
        {
            var (seats, seatIndices, wood, woodIndices) = BigTopSeats(config.Seating, config.Ring.FloorY);
            SolidSurface rows = new();
            AddAsDrawn(rows, (seats, seatIndices));
            AddAsDrawn(rows, (wood, woodIndices));
            return SceneSolids.Circus(config, asRows: true).With(null, null, rows.Points);
        }

        private static void AddAsDrawn(SolidSurface surface, (VertexPositionNormalTexture[] Vertices, int[] Indices) mesh)
        {
            for (int i = 0; i + 2 < mesh.Indices.Length; i += 3)
                surface.AsDrawn(mesh.Vertices[mesh.Indices[i]].Position, mesh.Vertices[mesh.Indices[i + 1]].Position,
                    mesh.Vertices[mesh.Indices[i + 2]].Position);
        }

        /// <summary>
        /// What of this backdrop a ball meets (<see cref="SolidsOf"/>, #1345), built the first time a level asks and kept
        /// while the backdrop is: the scene, the roll and the city it was built for.
        /// </summary>
        public SceneSolids Solids(float lowest) => _solidsBuilt && _solidsLowest == lowest ? _solids : BuildSolids(lowest);

        /// <summary>
        /// The water of this backdrop a ball can fall into (#1361): the cavern's lake and the meadow's pond. This path draws neither the
        /// sea nor the lagoon, and a ball must not splash where no water is seen; its brook is a ribbon laid on the grass, and a ball
        /// lies on it.
        /// </summary>
        public bool TryGetWater(out SceneWater water)
        {
            water = _builtChamber != null ? SceneWater.Lake(_builtChamber) : _builtScene == SceneKind.Meadow ? MeadowPond(_builtHoleRadius) : null;
            return water != null;
        }

        /// <summary>The pond as this path draws it: a disc over the uncut field inside the shore, level at its shore's highest.</summary>
        internal static SceneWater MeadowPond(float holeRadius)
        {
            var config = new MeadowSceneConfig();
            return new SceneWater(MeadowPondLevel(config, holeRadius), (x, z) => MeadowPath.PondShore(x, z, config) < 0f);
        }

        private SceneSolids BuildSolids(float lowest)
        {
            _solids = SolidsOf(_builtScene, _builtSeedOffset, _builtCityConfig, _builtHoleRadius, lowest, _builtChamber, _builtCity);
            _solidsBuilt = true;
            _solidsLowest = lowest;
            return _solids;
        }

        //What For built this backdrop for, for Solids
        private SceneKind _builtScene;
        private int _builtSeedOffset;
        private CitySceneConfig _builtCityConfig;
        private float _builtHoleRadius;
        private CavernChamber _builtChamber;
        private City _builtCity;
        private SceneSolids _solids;
        private bool _solidsBuilt;
        private float _solidsLowest;
    }
}
