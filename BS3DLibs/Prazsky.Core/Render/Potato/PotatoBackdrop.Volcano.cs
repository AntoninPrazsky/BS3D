using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    //The volcano on the Potato path (#1315): the factory For calls (Volcano) and what only it uses.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        private const int RIVER_STEPS = 28;

        private static PotatoBackdrop Volcano(GraphicsDevice graphicsDevice, Effect potatoEffect, float holeRadius, int seedOffset)
        {
            var config = new VolcanoSceneConfig();
            float Height(float x, float z) => TerrainMirror.VolcanoCone(x, z, config);

            var backdrop = new PotatoBackdrop(graphicsDevice);
            Vector3 basalt = Vector3.Lerp(config.RockColor.ToVector3(), config.RockColorLight.ToVector3(), 0.5f);
            backdrop.AddGround(graphicsDevice, potatoEffect, new PotatoTerrainMesh(graphicsDevice, RELIEF_CELLS, VOLCANO_EXTENT, holeRadius, Height), basalt);

            //The rivers as the lamps' own solver lays them (BS3DGame's SceneLights.Volcano is a VolcanoLava on the same
            //seed): a ribbon from the crater's rim down the flank, a hand's breadth over the ground, radiating the crust's
            //cool lava; the lake in the crater a flat lens of the hot. Both are the colours Volcano.fx paints with, linear
            var lava = new VolcanoLava(config, seedOffset);
            Vector2 cone = config.ConeCenter.ToVector2();
            Vector3 cool = ColorSpace.LinearToSrgb(config.LavaCool.ToVector3());
            Vector3 hot = ColorSpace.LinearToSrgb(Vector3.Clamp(config.LavaCool.ToVector3() * 2f, Vector3.Zero, Vector3.One));
            Vector3 crust = ColorSpace.LinearToSrgb(config.CrustColor.ToVector3());

            for (int r = 0; r < lava.RiverCount; r++)
            {
                float bearing = lava.RiverBearing[r];
                Vector2 along = new(MathF.Cos(bearing), MathF.Sin(bearing));
                Vector2 across = new Vector2(-along.Y, along.X) * (config.RiverWidth * 0.5f);
                var left = new Vector3[RIVER_STEPS + 1];
                var right = new Vector3[RIVER_STEPS + 1];
                for (int i = 0; i <= RIVER_STEPS; i++)
                {
                    float d = MathHelper.Lerp(config.CraterRadius * 0.9f, lava.RiverReach[r], (float)i / RIVER_STEPS);
                    Vector2 centre = cone + along * d;
                    //Narrowing towards its front, as a flow does
                    Vector2 half = across * MathHelper.Lerp(1f, 0.45f, (float)i / RIVER_STEPS);
                    Vector2 l = centre - half, rr = centre + half;
                    left[i] = new Vector3(l.X, Height(l.X, l.Y) + 0.6f, l.Y);
                    right[i] = new Vector3(rr.X, Height(rr.X, rr.Y) + 0.6f, rr.Y);
                }
                backdrop.AddGlow(graphicsDevice, potatoEffect, backdrop.Own(new PotatoStripMesh(graphicsDevice, left, right)), Matrix.Identity, crust, cool, $"river {r}");
            }

            float floor = Height(cone.X, cone.Y);
            float lake = config.CraterRadius * 0.7f;
            SphereMesh lens = backdrop.Own(new SphereMesh(graphicsDevice, 1f, PROXY_SLICES, PROXY_STACKS));
            backdrop.AddGlow(graphicsDevice, potatoEffect, lens, Matrix.CreateScale(lake, 1.5f, lake) * Matrix.CreateTranslation(cone.X, floor + 1f, cone.Y), crust, hot, "lake");

            //The ash out of the crater and the steam over the vents (#1044), as puffs. The column rises from the crater's rim
            //and leans downwind; the vents are VolcanoBackdrop's fumaroles, rolled off its seed by its rule (out of the cone's
            //foot and off the arena's river; the land past the field, which the Pi does not draw, is not asked)
            float rim = Height(cone.X + config.CraterRadius, cone.Y);
            backdrop.AddPuffs(graphicsDevice, potatoEffect, VOLCANO_ASH,
                new[] { (new Vector3(cone.X, rim, cone.Y), 1f) }, ASH_PUFFS, 7001 + seedOffset);
            var vents = new List<(Vector3, float)>();
            var steamRng = new Random(6790 + seedOffset);
            SteamConfig steam = config.Steam;
            for (int tries = 0; vents.Count < Math.Clamp(steam.VentCount, 0, 12) && tries < 200; tries++)
            {
                float bearing = (float)steamRng.NextDouble() * MathHelper.TwoPi;
                float reach = MathHelper.Lerp(steam.NearestVent, steam.FarthestVent, MathF.Sqrt((float)steamRng.NextDouble()));
                float x = MathF.Cos(bearing) * reach, z = MathF.Sin(bearing) * reach;
                float strength = 0.6f + 0.4f * (float)steamRng.NextDouble();
                if (Vector2.Distance(new Vector2(x, z), cone) < config.ConeRadius * 0.35f) continue;
                Vector2 river = new(MathF.Cos(lava.RiverBearing[0]), MathF.Sin(lava.RiverBearing[0]));
                Vector2 fromCone = new Vector2(x, z) - cone;
                float along = Vector2.Dot(fromCone, river);
                if (along > 0f && MathF.Abs(fromCone.X * river.Y - fromCone.Y * river.X) < config.RiverWidth * 2.5f) continue;
                vents.Add((new Vector3(x, Height(x, z) + 0.3f, z), strength));
            }
            backdrop.AddPuffs(graphicsDevice, potatoEffect,
                VOLCANO_STEAM with { Color = steam.Color.ToVector3() * STEAM_LIGHT, Rise = steam.Rise * steam.Life, Life = steam.Life,
                    Size = steam.Size * STEAM_SIZE, Opacity = Math.Min(steam.Strength * STEAM_THICKNESS, 1f) },
                vents, STEAM_PUFFS, 6791 + seedOffset);

            return backdrop;
        }

        //The volcano's puffs (#1044): the ash column, dark and slow, rising high and leaning downwind (the plume's ash
        //colour lifted a little, or the column vanishes into the storm's dusk); the steam, VolcanoBackdrop's figures but its
        //colour and its numbers from SteamConfig (only its drift and growth are set here)
        private static readonly PotatoPuffs.Look VOLCANO_ASH = new(new Vector3(0.17f, 0.155f, 0.145f), 240f, 28f, 2.6f, 17f, 0.85f, new Vector2(60f, 30f), false);
        private static readonly PotatoPuffs.Look VOLCANO_STEAM = new(Vector3.One, 90f, 12f, 2.5f, 3.6f, 0.55f, new Vector2(8f, 5f), false);

        //The steam on the Pi: SteamConfig's vapour, lit as the desktop's bloom and sky light it (its colour this much
        //brighter, its puffs this much bigger and thicker), or the columns are faint smudges against the storm's dusk
        private const float STEAM_LIGHT = 1.7f, STEAM_SIZE = 1.5f, STEAM_THICKNESS = 1.45f;
        private const int ASH_PUFFS = 32, STEAM_PUFFS = 20;
    }
}
