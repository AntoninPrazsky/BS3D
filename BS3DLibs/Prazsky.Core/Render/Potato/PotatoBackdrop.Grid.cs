using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    //The Grid on the Potato path (#1315): the factory For calls (Grid) and what only it uses.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        /// <summary>
        /// The Grid (#829): the desktop's is <c>Grid.fx</c>, a circuit-board floor, distant solids running Life on their
        /// faces and a void. Here the floor as a plane with the arena's hole, a little of the traces' light in it, the solids
        /// as dark boxes with glowing seams, standing where the desktop's do on the config's seed and the launch's roll
        /// (<see cref="GridLayout.PlaceSolids"/>, #1136), and the landmark ring, which stands here too (#1044). The light cycles
        /// ride clear of those same solids, so they ride the desktop's runs.
        /// </summary>
        private static PotatoBackdrop Grid(GraphicsDevice graphicsDevice, Effect potatoEffect, float holeRadius, int seedOffset)
        {
            var config = new GridSceneConfig();
            GridTowerConfig towers = config.Towers;
            float level = config.Terrain.LevelY;

            var backdrop = new PotatoBackdrop(graphicsDevice);
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new PotatoTerrainMesh(graphicsDevice, 2, config.Terrain.HorizonHazeDistance, holeRadius, (x, z) => level)),
                new[] { new ModelInstance(Matrix.Identity, OPEN) }, config.Terrain.BodyColor.ToVector3(),
                config.Terrain.LineColor.ToVector3() * GRID_FLOOR_GLOW, "floor");

            //The desktop's solids, where it stands them (GridLayout, #1136): the light cycles ride clear of them on either path
            List<GridSolid> placed = GridLayout.PlaceSolids(config, seedOffset, null, out _);
            var solids = new List<ModelInstance>(placed.Count);
            var seams = new List<ModelInstance>();
            foreach (GridSolid solid in placed)
            {
                Vector3 size = solid.Size, centre = solid.Centre;
                solids.Add(new ModelInstance(Matrix.CreateScale(size) * Matrix.CreateTranslation(centre), OPEN));
                AddBoxSeams(seams, centre, size, towers.EdgeWidth * GRID_SEAM_SCALE);
            }

            //The solids as the desktop's are (#1044): near-black bodies, flat-shaded a face at a time by the rig, with a
            //little of their windows' light, and every edge glowing in the seams' colour (GridTowerConfig.EdgeColor), the
            //scene's rule that the light comes only from the seams. On #829's way, the bodies at twice the body colour
            //with a seventh of the windows' light, they were pale teal blocks
            BoxMesh box = backdrop.Own(new BoxMesh(graphicsDevice, 1f, 1f, 1f));
            backdrop.AddPiece(graphicsDevice, potatoEffect, box, solids.ToArray(), towers.BodyColor.ToVector3(),
                Vector3.Clamp(towers.WindowColor.ToVector3() * GRID_WINDOW_SHARE, Vector3.Zero, Vector3.One), "solids");

            //The landmark (#1044): GridBackdrop's faceted ring on edge, facing the arena, resting on the floor, its
            //segments dark and its four long borders glowing as rails (the desktop lights only a quad's long borders, so the
            //joins between segments never draw)
            if (GridLayout.Landmark(config) is GridRing ring)
            {
                GridLandmarkConfig landmark = config.Landmark;
                Vector3 planeNormal = ring.PlaneNormal, centre = ring.Centre;
                Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.Up, planeNormal));
                float inner = ring.InnerRadius, ringOuter = ring.OuterRadius, halfWidth = ring.HalfWidth;
                float rail = towers.EdgeWidth * GRID_SEAM_SCALE;
                var segments = new List<ModelInstance>(landmark.Segments);
                for (int i = 0; i < landmark.Segments; i++)
                {
                    float a0 = MathHelper.TwoPi * i / landmark.Segments, a1 = MathHelper.TwoPi * (i + 1) / landmark.Segments;
                    Vector3 d0 = side * MathF.Cos(a0) + Vector3.Up * MathF.Sin(a0), d1 = side * MathF.Cos(a1) + Vector3.Up * MathF.Sin(a1);
                    Vector3 radial = Vector3.Normalize(d0 + d1), tangent = Vector3.Normalize(d1 - d0);
                    //Right-handed (tangent, radial, tangent x radial), so the box's faces stay wound outwards
                    Vector3 across = Vector3.Cross(tangent, radial);
                    float middle = (inner + ringOuter) * 0.5f * MathF.Cos(MathHelper.Pi / landmark.Segments);
                    float length = Vector3.Distance(d0, d1) * ringOuter;
                    Matrix basis = new(tangent.X, tangent.Y, tangent.Z, 0f, radial.X, radial.Y, radial.Z, 0f, across.X, across.Y, across.Z, 0f, 0f, 0f, 0f, 1f);
                    segments.Add(new ModelInstance(Matrix.CreateScale(length, ringOuter - inner, 2f * halfWidth) * basis
                        * Matrix.CreateTranslation(centre + radial * middle), OPEN));

                    //The rails: along the segment at the inner and outer radius, on both flanks
                    foreach (float r in new[] { inner, ringOuter })
                        foreach (float w in new[] { -halfWidth, halfWidth })
                        {
                            Vector3 from = centre + d0 * r + planeNormal * w, to = centre + d1 * r + planeNormal * w;
                            seams.Add(new ModelInstance(Matrix.CreateScale(Vector3.Distance(from, to) + rail, rail, rail) * basis
                                * Matrix.CreateTranslation((from + to) * 0.5f), OPEN));
                        }
                }
                backdrop.AddPiece(graphicsDevice, potatoEffect, box, segments.ToArray(), towers.BodyColor.ToVector3(),
                    Vector3.Clamp(towers.WindowColor.ToVector3() * GRID_WINDOW_SHARE, Vector3.Zero, Vector3.One), "landmark");
            }
            backdrop.AddPiece(graphicsDevice, potatoEffect, box, seams.ToArray(), towers.BodyColor.ToVector3(), towers.EdgeColor.ToVector3(), "seams");

            //The lines (the owner's eye: the Grid has no grid): the lattice of the desktop's circuit board as thin boxes
            //on the floor, a cell apart, radiating the line colour; every TraceStride-th line bolder and brighter, as the
            //Hilbert trace is on the desktop, which this path does not trace. A line through the hole is two pieces
            GridTerrainConfig terrain = config.Terrain;
            float cell = MathF.Max(terrain.CellSize, 1f), reach = terrain.HorizonHazeDistance;
            int half = (int)(reach / cell);
            var plain = new List<ModelInstance>();
            var traces = new List<ModelInstance>();
            const float LINE_LIFT = 0.04f, LINE_HEIGHT = 0.06f;
            for (int i = -half; i <= half; i++)
            {
                float p = i * cell;
                bool trace = terrain.TraceStride > 0 && i % terrain.TraceStride == 0;
                //Wide enough to hold a pixel from the gun: at 0.36 the lattice vanished a few dozen units out
                float width = trace ? 1.6f : 0.75f;
                List<ModelInstance> into = trace ? traces : plain;
                foreach ((float from, float to) in LineSpans(p, holeRadius, reach))
                {
                    float length = to - from, middle = (from + to) * 0.5f;
                    into.Add(new ModelInstance(Matrix.CreateScale(length, LINE_HEIGHT, width) * Matrix.CreateTranslation(middle, level + LINE_LIFT, p), OPEN));
                    into.Add(new ModelInstance(Matrix.CreateScale(width, LINE_HEIGHT, length) * Matrix.CreateTranslation(p, level + LINE_LIFT, middle), OPEN));
                }
            }
            backdrop.AddPiece(graphicsDevice, potatoEffect, box, plain.ToArray(), terrain.LineColor.ToVector3() * 0.5f, terrain.LineColor.ToVector3(), "lines");

            //The light cycles (#1044, #956): the desktop's riders on their runs, each cycle LightCycles' primitives - a long
            //low body, a cowl and the rider's hood as boxes, two disc wheels - near-black with their rider's light in them,
            //the wheels brightest, following the run every frame; and the walls behind them (PotatoLightCycles.DrawWalls)
            backdrop._cycles = PotatoLightCycles.Create(graphicsDevice, potatoEffect, config, placed);
            if (backdrop._cycles != null)
            {
                backdrop._owned.Add(backdrop._cycles);
                SphereMesh disc = backdrop.Own(new SphereMesh(graphicsDevice, 0.5f, 12, 6));
                PotatoLightCycles cycles = backdrop._cycles;
                for (int i = 0; i < PotatoLightCycles.Count; i++)
                {
                    int rider = i;
                    Vector3 light = PotatoLightCycles.Color(i);
                    backdrop.AddMovingParts(graphicsDevice, potatoEffect, box, CYCLE_BOXES, time => cycles.World(rider, time),
                        towers.BodyColor.ToVector3(), light * CYCLE_BODY_GLOW, $"cycle {i}");
                    backdrop.AddMovingParts(graphicsDevice, potatoEffect, disc, CYCLE_WHEELS, time => cycles.World(rider, time),
                        towers.BodyColor.ToVector3(), light * CYCLE_WHEEL_GLOW, $"wheels {i}");
                }
            }
            backdrop.AddPiece(graphicsDevice, potatoEffect, box, traces.ToArray(), terrain.LineColor.ToVector3(),
                Vector3.Clamp(terrain.AccentColor.ToVector3() * 0.25f, Vector3.Zero, Vector3.One), "traces");

            return backdrop;
        }

        //A light cycle in its own frame (+X forward, its foot on the floor), LightCycles.CycleBody's parts: the body, the cowl
        //and the hood as unit boxes scaled to their sizes, and the two wheels as unit spheres flattened to discs
        private static readonly Matrix[] CYCLE_BOXES =
        {
            Matrix.CreateScale(4.4f, 0.9f, 0.84f) * Matrix.CreateTranslation(0f, 1.25f, 0f),
            Matrix.CreateScale(2.0f, 0.5f, 0.76f) * Matrix.CreateTranslation(1.5f, 1.95f, 0f),
            Matrix.CreateScale(1.8f, 0.64f, 0.72f) * Matrix.CreateTranslation(-0.6f, 2.0f, 0f),
        };
        private static readonly Matrix[] CYCLE_WHEELS =
        {
            Matrix.CreateScale(2.5f, 2.5f, 0.7f) * Matrix.CreateTranslation(2.6f, 1.25f, 0f),
            Matrix.CreateScale(2.5f, 2.5f, 0.7f) * Matrix.CreateTranslation(-2.6f, 1.25f, 0f),
        };

        //How much of its rider's light a cycle's body and its wheels carry (the desktop lights only their seams; at this
        //size a seam is a pixel, so the body glows dimly and the wheels, the film's brightest part, near full)
        private const float CYCLE_BODY_GLOW = 0.12f, CYCLE_WHEEL_GLOW = 0.6f;

        //The Grid's seams: how much wider than the desktop's EdgeWidth (which a pixel-exact shader draws), so a box a seam
        //holds a pixel from the gun as the floor's lines do; and how much of the windows' light a dark body keeps, standing
        //in for the Life the desktop runs on its faces
        //⚠ A vertex-lit piece's glow is added whatever its albedo: at 0.04 of the windows' light the bodies were mid-teal
        private const float GRID_SEAM_SCALE = 1.4f, GRID_WINDOW_SHARE = 0.006f;

        //The floor between the lines (#1044): its own dark body and a trace of the lines' light, as the desktop's board is
        //near-black between its seams; at a fifth of the way to the line colour and a quarter of its light, the cells were teal
        private const float GRID_FLOOR_GLOW = 0.03f;

        /// <summary>
        /// The twelve edges of an upright box at <paramref name="centre"/> of <paramref name="size"/>, each a box
        /// <paramref name="width"/> thick centred on the edge, so each face shows half of it (the desktop's seam, which two
        /// faces draw half each at a corner).
        /// </summary>
        private static void AddBoxSeams(List<ModelInstance> into, Vector3 centre, Vector3 size, float width)
        {
            Vector3 h = size * 0.5f;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    into.Add(new ModelInstance(Matrix.CreateScale(width, size.Y + width, width) * Matrix.CreateTranslation(centre + new Vector3(sx * h.X, 0f, sz * h.Z)), OPEN));
            foreach (float sy in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                    into.Add(new ModelInstance(Matrix.CreateScale(size.X + width, width, width) * Matrix.CreateTranslation(centre + new Vector3(0f, sy * h.Y, sz * h.Z)), OPEN));
                foreach (float sx in new[] { -1f, 1f })
                    into.Add(new ModelInstance(Matrix.CreateScale(width, width, size.Z + width) * Matrix.CreateTranslation(centre + new Vector3(sx * h.X, sy * h.Y, 0f)), OPEN));
            }
        }

        /// <summary>The spans of a line at offset <paramref name="p"/> across the floor, outside the arena's hole: one, or two round the hole.</summary>
        public static IEnumerable<(float From, float To)> LineSpans(float p, float holeRadius, float reach)
        {
            if (MathF.Abs(p) >= holeRadius)
            {
                yield return (-reach, reach);
                yield break;
            }
            float cut = MathF.Sqrt(holeRadius * holeRadius - p * p);
            yield return (-reach, -cut);
            yield return (cut, reach);
        }
    }
}
