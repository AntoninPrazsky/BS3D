using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    //The meadow on the Potato path (#1315): the factory For calls (Meadow) and what only it uses.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        //The meadow's grass tones (#1044): the size of a patch of one tone, in world units, and a soft crossing
        private const float GRASS_PATCH = 70f;

        private const int RIBBON_STEPS = 96, POND_SEGMENTS = 32;
        private const float MEADOW_PATH_REACH = 430f, MEADOW_BROOK_REACH = 450f;

        //Meadow.fx's PATH_DIRT; the water's dark body (its BROOK_BODY), which the sky lights from above (AddWater)
        private static readonly Vector3 MEADOW_PATH_DIRT = new(0.20f, 0.155f, 0.10f);
        private static readonly Vector3 MEADOW_WATER = new(0.05f, 0.085f, 0.06f);

        /// <summary>The footpath (<see cref="MeadowPath.Lateral"/>'s centreline) from its start on the knoll out over the hills, its width the config's.</summary>
        private static PotatoStripMesh MeadowPathRibbon(GraphicsDevice graphicsDevice, MeadowSceneConfig config, Func<float, float, float> over)
        {
            float start = config.ClearingRadius * MeadowPath.START;
            var left = new Vector3[RIBBON_STEPS + 1];
            var right = new Vector3[RIBBON_STEPS + 1];
            for (int i = 0; i <= RIBBON_STEPS; i++)
            {
                float d = MathHelper.Lerp(start, MEADOW_PATH_REACH, (float)i / RIBBON_STEPS);
                float half = config.PathWidth;
                float angle = config.PathBearing + MeadowPath.Wander(d, config) / d;
                float l = angle - half / d, r = angle + half / d;
                left[i] = new Vector3(MathF.Cos(l) * d, 0f, MathF.Sin(l) * d);
                right[i] = new Vector3(MathF.Cos(r) * d, 0f, MathF.Sin(r) * d);
                left[i].Y = over(left[i].X, left[i].Z);
                right[i].Y = over(right[i].X, right[i].Z);
            }

            return new PotatoStripMesh(graphicsDevice, left, right);
        }

        /// <summary>The brook (<see cref="MeadowPath.BrookPoint"/>) from the pond out to the hills, its width the config's.</summary>
        private static PotatoStripMesh MeadowBrookRibbon(GraphicsDevice graphicsDevice, MeadowSceneConfig config, Func<float, float, float> over)
        {
            float start = config.ClearingRadius * MeadowPath.BROOK_START;
            var left = new Vector3[RIBBON_STEPS + 1];
            var right = new Vector3[RIBBON_STEPS + 1];
            for (int i = 0; i <= RIBBON_STEPS; i++)
            {
                float d = MathHelper.Lerp(start, MEADOW_BROOK_REACH, (float)i / RIBBON_STEPS);
                (float lx, float lz) = MeadowPath.BrookPoint(d, -config.BrookWidth * 0.5f, config);
                (float rx, float rz) = MeadowPath.BrookPoint(d, config.BrookWidth * 0.5f, config);
                left[i] = new Vector3(lx, over(lx, lz), lz);
                right[i] = new Vector3(rx, over(rx, rz), rz);
            }

            return new PotatoStripMesh(graphicsDevice, left, right);
        }

        /// <summary>How far over the field a ribbon or the pond lies at a point: a little over the grid as drawn, and further with the
        /// distance so the depth buffer still parts them.</summary>
        private static float OverMeadow(GroundGrid grid, float x, float z) =>
            TerrainMirror.OnGrid(grid.Height, SAVANNA_CELLS + 1, SAVANNA_EXTENT * 2f, x, z) + RIBBON_LIFT + MathF.Sqrt(x * x + z * z) * RIBBON_LIFT_PER_UNIT;

        /// <summary>The height the pond lies flat at here, its shore's highest: what <see cref="MeadowPondDisc"/> draws and a ball goes
        /// under (<see cref="TryGetWater"/>).</summary>
        internal static float MeadowPondLevel(MeadowSceneConfig config, float holeRadius)
        {
            GroundGrid grid = MeadowGround(config, holeRadius);
            (float cx, float cz) = MeadowPath.PondCentre(config);
            float level = float.MinValue;
            for (int i = 0; i < POND_SEGMENTS; i++)
            {
                float a = MathHelper.TwoPi * i / POND_SEGMENTS;
                float radius = config.PondRadius * MeadowPath.PondOutline(a);
                level = MathF.Max(level, OverMeadow(grid, cx + MathF.Cos(a) * radius, cz + MathF.Sin(a) * radius));
            }
            return level;
        }

        /// <summary>The pond (<see cref="MeadowPath.PondShore"/>): its ragged round as a fan, its two edges a strip from the
        /// centre out, all at <paramref name="level"/>.</summary>
        private static PotatoStripMesh MeadowPondDisc(GraphicsDevice graphicsDevice, MeadowSceneConfig config, float level)
        {
            (float cx, float cz) = MeadowPath.PondCentre(config);
            var shore = new Vector3[POND_SEGMENTS + 1];
            for (int i = 0; i <= POND_SEGMENTS; i++)
            {
                float a = MathHelper.TwoPi * i / POND_SEGMENTS;
                float radius = config.PondRadius * MeadowPath.PondOutline(a);
                shore[i] = new Vector3(cx + MathF.Cos(a) * radius, level, cz + MathF.Sin(a) * radius);
            }

            var centre = new Vector3[POND_SEGMENTS + 1];
            Array.Fill(centre, new Vector3(cx, level, cz));

            return new PotatoStripMesh(graphicsDevice, centre, shore);
        }

        private static PotatoBackdrop Meadow(GraphicsDevice graphicsDevice, Effect potatoEffect, float holeRadius)
        {
            var config = new MeadowSceneConfig();
            //The field uncut (#892): the brook's swale and the pond's crater are banks a few units wide, and at 15 units
            //a cell a vertex that fell into one would pull a whole cell down into a dent. So no cut here: the brook, the
            //pond and the path lie over the field as ribbons (below), and the planting stands on the same uncut field.
            GroundGrid grid = MeadowGround(config, holeRadius);
            float Height(float x, float z) => grid.Height(x, z);

            //The grass in two tones over the field (#1044): the dark grass and the sunlit tips, blended by Meadow.fx's
            //clumps and dry patches taken as two octaves of noise at every vertex, soft across the whole share. It was
            //one green to the horizon, and the first level of the game is here
            var backdrop = new PotatoBackdrop(graphicsDevice);
            Vector3 dark = config.GrassColorDark.ToVector3();
            Vector3 light = Vector3.Lerp(config.GrassColor.ToVector3(), config.GrassTipColor.ToVector3(), config.GrassDryPatchStrength);
            float Tone(Vector3 position, Vector3 normal) => Math.Clamp(0.5f
                + 0.55f * ShaderMath.Noise(new Vector2(position.X, position.Z) * (1f / GRASS_PATCH))
                + 0.3f * ShaderMath.Noise(new Vector2(position.X, position.Z) * (2.7f / GRASS_PATCH) + new Vector2(17.3f)), 0f, 1f);
            backdrop.AddBlendedGround(graphicsDevice, potatoEffect,
                grid.Mesh(graphicsDevice, Tone), dark, light, SOFT_EDGE);

            //The footpath, the brook and the pond (#1044, MeadowPath's own lines). The desktop cuts them into the field;
            //at 15 units a cell the grid cannot hold a 3-unit brook or a 1-unit path, so they lie over it as ribbons
            float Over(float x, float z) => OverMeadow(grid, x, z);
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(MeadowPathRibbon(graphicsDevice, config, Over)),
                new[] { new ModelInstance(Matrix.Identity, OPEN) }, MEADOW_PATH_DIRT, null, "path");
            backdrop.AddWater(graphicsDevice, potatoEffect, backdrop.Own(MeadowBrookRibbon(graphicsDevice, config, Over)), MEADOW_WATER, "brook");
            backdrop.AddWater(graphicsDevice, potatoEffect, backdrop.Own(MeadowPondDisc(graphicsDevice, config, MeadowPondLevel(config, holeRadius))), MEADOW_WATER, "pond");

            //The bench's feet are seated on the grid as drawn, not the field between its vertices (#1022)
            var scatter = new MeadowScatter(graphicsDevice, config, MeadowScatter.DEFAULT_SEED, Height,
                (x, z) => TerrainMirror.OnGrid(Height, SAVANNA_CELLS + 1, SAVANNA_EXTENT * 2f, x, z));
            backdrop._owned.Add(scatter);
            backdrop.AddScatter(graphicsDevice, potatoEffect, scatter.Buckets);

            return backdrop;
        }
    }
}
