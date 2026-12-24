using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    //The big top on the Potato path (#1315): the factory For calls (BigTop) and what only it uses.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        /// <summary>
        /// The big top (#829): the desktop's is one analytic full-screen pass (<c>Circus.fx</c>), a handful of quadrics
        /// shaded as cloth, velvet, seats and sawdust. Here the same quadrics as shells seen from inside: the canvas as
        /// two cones over one, the red panels and the cream, closed by the crown; the curtained wall; the seats as the
        /// rake from the ring's edge to the wall; the curb round the ring; the sawdust floor with the arena's hole; and
        /// the king poles as boxes where the shader stands them; the five spot lamps as lenses with the roving pair's beams
        /// (<see cref="PotatoSpotBeams"/>) and the bulb strings as specks. The house light is the rig's.
        /// </summary>
        private static PotatoBackdrop BigTop(GraphicsDevice graphicsDevice, Effect potatoEffect, float holeRadius)
        {
            var config = new CircusSceneConfig();
            CircusTentConfig tent = config.Tent;
            CircusRingConfig ring = config.Ring;
            CircusSeatingConfig seating = config.Seating;
            float floor = ring.FloorY;
            ModelInstance[] one = { new ModelInstance(Matrix.Identity, OPEN) };

            var backdrop = new PotatoBackdrop(graphicsDevice);

            //Darker than the config's colours say (the owner's eye: the tent shone, the scene should be much darker): the
            //desktop shades its canvas with a house light between shows, a fraction of the colour; here the colours take
            //the fraction, and the canvas is darker again towards the crown, where the house light reaches least
            const float DIM = 0.42f, CROWN_DIM = 0.55f;
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new PotatoTerrainMesh(graphicsDevice, 2, tent.WallRadius, holeRadius, (x, z) => floor)), one, ring.Sawdust.ToVector3() * 0.6f, null, "floor");
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new PotatoShellMesh(graphicsDevice, ring.CurbRadius, ring.CurbRadius, floor, floor + ring.CurbHeight, 48, closeTop: false)), one, ring.CurbRed.ToVector3() * DIM, null, "curb");

            //The seats (#1044, the owner: "chybí alespoň základní pódium - sedačky pro diváky"): Circus.fx's rake as the rows it
            //is, each a riser and a tread a row's rise up and a row's depth out, the riser and the front of the tread the seats'
            //red, the back of the tread the wooden walkway; the stair aisles all wood; the performers' entrance cut away. Two
            //meshes, the red and the wood, where a smooth red cone stood
            (VertexPositionNormalTexture[] red, int[] redIndices, VertexPositionNormalTexture[] wood, int[] woodIndices) = BigTopSeats(seating, floor);
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new CavernProceduralMesh(graphicsDevice, red, redIndices)), one,
                seating.SeatRed.ToVector3() * DIM, null, "seats");
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new CavernProceduralMesh(graphicsDevice, wood, woodIndices)), one,
                seating.Wood.ToVector3() * DIM, null, "tiers");
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new PotatoShellMesh(graphicsDevice, tent.WallRadius, tent.WallRadius, floor, tent.WallTopY, 48, closeTop: false)), one, tent.Curtain.ToVector3() * DIM, null, "wall");

            //The canvas: the shader's panels, alternating; an odd count is doubled so the ring closes on a pair; in two
            //heights, the upper one dimmer, where the house light reaches least
            int panels = Math.Max(8, tent.PanelCount);
            if (panels % 2 == 1) panels *= 2;
            float midY = MathHelper.Lerp(tent.WallTopY, tent.CrownY, 0.5f);
            float midRadius = MathHelper.Lerp(tent.WallRadius, tent.CrownRadius, 0.5f);
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new PotatoShellMesh(graphicsDevice, tent.WallRadius, midRadius, tent.WallTopY, midY, panels, i => i % 2 == 0, closeTop: false)), one, tent.Red.ToVector3() * DIM, null, "canvas red");
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new PotatoShellMesh(graphicsDevice, tent.WallRadius, midRadius, tent.WallTopY, midY, panels, i => i % 2 == 1, closeTop: false)), one, tent.Cream.ToVector3() * DIM, null, "canvas cream");
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new PotatoShellMesh(graphicsDevice, midRadius, tent.CrownRadius, midY, tent.CrownY, panels, i => i % 2 == 0)), one, tent.Red.ToVector3() * (DIM * CROWN_DIM), null, "canvas red, upper");
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new PotatoShellMesh(graphicsDevice, midRadius, tent.CrownRadius, midY, tent.CrownY, panels, i => i % 2 == 1, closeTop: false)), one, tent.Cream.ToVector3() * (DIM * CROWN_DIM), null, "canvas cream, upper");

            //The king poles where Circus.fx stands them: (i + 0.5) of the circle each, at the pole radius, floor to crown
            int poleCount = Math.Max(0, tent.KingPoleCount);
            if (poleCount > 0)
            {
                var poles = new ModelInstance[poleCount];
                float thickness = tent.KingPoleThickness * 2f;
                for (int i = 0; i < poleCount; i++)
                {
                    float angle = (i + 0.5f) * MathHelper.TwoPi / poleCount;
                    poles[i] = new ModelInstance(Matrix.CreateScale(thickness, tent.CrownY - floor, thickness)
                        * Matrix.CreateTranslation(MathF.Cos(angle) * tent.KingPoleRadius, (floor + tent.CrownY) * 0.5f, MathF.Sin(angle) * tent.KingPoleRadius), OPEN);
                }
                backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new BoxMesh(graphicsDevice, 1f, 1f, 1f)), poles, tent.PoleColor.ToVector3() * DIM, null, "poles");
            }

            //The spots (#1044): the desktop's five lamps turning on its clock (PotatoSpotBeams), each a small lens glowing in its
            //tint on the rig and its beam down to where it aims, drawn with the puffs after the island
            backdrop._beams = PotatoSpotBeams.Create(graphicsDevice, potatoEffect, config);
            if (backdrop._beams != null)
            {
                backdrop._owned.Add(backdrop._beams);
                PotatoSpotBeams beams = backdrop._beams;
                SphereMesh lens = backdrop.Own(new SphereMesh(graphicsDevice, 0.5f, 8, 4));
                for (int i = 0; i < CircusBackdrop.SPOT_COUNT; i++)
                {
                    int spot = i;
                    backdrop.AddMovingParts(graphicsDevice, potatoEffect, lens, BIGTOP_LENS, time => beams.Lens(spot, time),
                        Vector3.Zero, beams.Color(i), $"lens {i}");
                }
            }

            //The bulb strings (#1044): Circus.fx's StringPoint, CircusLightsConfig's sixteen strings from the crown to the wall,
            //a bulb every BulbSpacing along each and the string sagging BulbSag, its bulbs as specks in the bulbs' colour
            //(the desktop's are closest-approach glows widened to the pixel) flickering as faintly as the desktop's
            (CavernGlowwormVertex[] bulbs, int[] bulbIndices) = BigTopBulbs(tent, config.Lights);
            backdrop._specks = PotatoSpecks.Create(graphicsDevice, potatoEffect, bulbs, bulbIndices, config.Lights.BulbColor.ToVector3(),
                BIGTOP_BULB_PIXELS, 0f, BIGTOP_BULB_FLICKER);
            if (backdrop._specks != null)
            {
                backdrop._owned.Add(backdrop._specks);
                backdrop.VertexCount += bulbs.Length;
                backdrop._census.Add($"bulbs {bulbIndices.Length / 6}");
            }

            return backdrop;
        }

        //A spot's lens in its own frame (Matrix.CreateWorld's: the beam along -Z): a flattened ball, the lamp's face
        private static readonly Matrix[] BIGTOP_LENS = { Matrix.CreateScale(1.1f, 1.1f, 0.4f) };

        //The big top's bulbs: a bulb's radius in pixels at 1080 lines - the desktop's core is 0.28 units, some five pixels
        //across from the gun, and the bloom spreads it; at 2.4 here, with no bloom, the strings were faint dotted lines
        //on the canvas - and Circus.fx's flicker (0.93 + 0.07 sin, at 2.3 a second)
        private const float BIGTOP_BULB_PIXELS = 4.5f;
        private static readonly Vector3 BIGTOP_BULB_FLICKER = new(0.93f, 0.07f, 2.3f);

        //The big top's seats: segments round the bowl (two degrees: an aisle is a segment or two wide), and the share of a
        //tread the seat takes at its front, the walkway behind it
        private const int BIGTOP_SEAT_SEGMENTS = 180;
        private const float BIGTOP_SEAT_SHARE = 0.6f;

        /// <summary>
        /// The big top's rows of seats (#1044), as <c>Circus.fx</c>'s rake lays them: row k's riser at the inner radius plus
        /// k row depths, from the floor plus k rises to one more, and its tread on top of it a row's depth out; the riser and
        /// <see cref="BIGTOP_SEAT_SHARE"/> of the tread are the seats (the first arrays), the rest of the tread the walkway, and
        /// every step of an aisle the wood (the second arrays). An aisle is where the arc to the nearest of the config's
        /// aisles is under half its width at that row's radius (the shader's <c>aisleDistance</c>), the entrance where its
        /// half-width reaches at the front row (<c>InEntrance</c>); bearings from +X towards +Z, as the shader's
        /// <c>atan2(z, x)</c>. Each shell faces the ring and the sky, as <see cref="PotatoShellMesh"/> builds them.
        /// </summary>
        public static (VertexPositionNormalTexture[] Seats, int[] SeatIndices, VertexPositionNormalTexture[] Wood, int[] WoodIndices) BigTopSeats(
            CircusSeatingConfig seating, float floor)
        {
            var seats = new List<VertexPositionNormalTexture>();
            var seatIndices = new List<int>();
            var wood = new List<VertexPositionNormalTexture>();
            var woodIndices = new List<int>();
            void Add(List<VertexPositionNormalTexture> v, List<int> idx, (VertexPositionNormalTexture[] V, int[] I) shell)
            {
                int first = v.Count;
                v.AddRange(shell.V);
                foreach (int i in shell.I) idx.Add(first + i);
            }

            float depth = MathF.Max(seating.RowDepth, 0.1f), rise = seating.RowRise;
            int rows = Math.Max(1, (int)MathF.Round((seating.OuterRadius - seating.InnerRadius) / depth));
            float entrance = MathHelper.ToRadians(seating.EntranceBearingDegrees);
            float Bearing(int segment) => MathHelper.TwoPi * (segment + 0.5f) / BIGTOP_SEAT_SEGMENTS;
            bool InEntrance(int segment)
            {
                float delta = Bearing(segment) - entrance;
                delta -= MathHelper.TwoPi * MathF.Floor((delta + MathHelper.Pi) / MathHelper.TwoPi);
                return MathF.Abs(delta) * seating.InnerRadius < seating.EntranceWidth * 0.5f;
            }
            bool InAisle(int segment, float radius)
            {
                if (seating.AisleCount <= 0) return false;
                float period = radius * MathHelper.TwoPi / seating.AisleCount, arc = radius * Bearing(segment);
                float distance = MathF.Abs(arc / period + 0.5f - MathF.Floor(arc / period + 0.5f) - 0.5f) * period;
                return distance < seating.AisleWidth * 0.5f;
            }

            for (int k = 0; k < rows; k++)
            {
                float r0 = seating.InnerRadius + k * depth, r1 = r0 + depth, rSeat = r0 + depth * BIGTOP_SEAT_SHARE;
                float y0 = floor + k * rise, y1 = y0 + rise;
                float middle = (r0 + r1) * 0.5f;
                Func<int, bool> seat = i => !InEntrance(i) && !InAisle(i, middle);
                Func<int, bool> aisle = i => !InEntrance(i) && InAisle(i, middle);
                Func<int, bool> open = i => !InEntrance(i);
                Add(seats, seatIndices, PotatoShellMesh.Build(r0, r0, y0, y1, BIGTOP_SEAT_SEGMENTS, seat, closeTop: false));
                Add(seats, seatIndices, PotatoShellMesh.Build(r0, rSeat, y1, y1, BIGTOP_SEAT_SEGMENTS, seat, closeTop: false));
                Add(wood, woodIndices, PotatoShellMesh.Build(rSeat, r1, y1, y1, BIGTOP_SEAT_SEGMENTS, seat, closeTop: false));
                Add(wood, woodIndices, PotatoShellMesh.Build(r0, r0, y0, y1, BIGTOP_SEAT_SEGMENTS, aisle, closeTop: false));
                Add(wood, woodIndices, PotatoShellMesh.Build(r0, r1, y1, y1, BIGTOP_SEAT_SEGMENTS, aisle, closeTop: false));
            }
            return (seats.ToArray(), seatIndices.ToArray(), wood.ToArray(), woodIndices.ToArray());
        }

        /// <summary>
        /// The big top's bulbs (#1044) as speck quads: <c>Circus.fx</c>'s strings, each in its own vertical plane at
        /// (k + 0.25) of the circle, from just under the crown to just inside the wall's top, sagging in a parabola; the
        /// flicker's phase the desktop's own (index 1.7 and string 5.1 apart).
        /// </summary>
        public static (CavernGlowwormVertex[] Vertices, int[] Indices) BigTopBulbs(CircusTentConfig tent, CircusLightsConfig lights)
        {
            float r0 = tent.CrownRadius + 2.5f, r1 = tent.WallRadius - 2f, y0 = tent.CrownY - 4f, y1 = tent.WallTopY - 0.5f;
            int strings = Math.Max(lights.BulbStrings, 0), count = (int)MathF.Floor((r1 - r0) / MathF.Max(lights.BulbSpacing, 0.1f));
            var vertices = new CavernGlowwormVertex[strings * (count + 1) * 4];
            var indices = new int[strings * (count + 1) * 6];
            Vector2[] corners = { new(-1f, -1f), new(1f, -1f), new(1f, 1f), new(-1f, 1f) };
            int q = 0;
            for (int k = 0; k < strings; k++)
            {
                float bearing = (k + 0.25f) * MathHelper.TwoPi / strings;
                for (int index = 0; index <= count; index++)
                {
                    float u = count > 0 ? index / (float)count : 0f;
                    float r = MathHelper.Lerp(r0, r1, u), y = MathHelper.Lerp(y0, y1, u) - lights.BulbSag * 4f * u * (1f - u);
                    var at = new Vector3(MathF.Cos(bearing) * r, y, MathF.Sin(bearing) * r);
                    for (int c = 0; c < 4; c++)
                        vertices[q * 4 + c] = new CavernGlowwormVertex(at, new Vector4(corners[c].X, corners[c].Y, index * 1.7f + k * 5.1f, 1f));
                    int v = q * 4, i = q * 6;
                    indices[i] = v; indices[i + 1] = v + 1; indices[i + 2] = v + 2;
                    indices[i + 3] = v; indices[i + 4] = v + 2; indices[i + 5] = v + 3;
                    q++;
                }
            }
            return (vertices, indices);
        }
    }
}
