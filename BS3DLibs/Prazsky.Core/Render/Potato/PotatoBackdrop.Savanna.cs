using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    //The savanna on the Potato path (#1315): the factory For calls (Savanna) and what only it uses.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        private static PotatoBackdrop Savanna(GraphicsDevice graphicsDevice, Effect potatoEffect, float holeRadius)
        {
            var config = new SavannaSceneConfig();

            //This path draws no fires, so the mounds they stand on (#887) would be eight bumps with nothing on them, on a grid of cells too coarse to
            //model them. The plain is planted and drawn without them, from one height function.
            config.Campfire.MoundFootScale = 0f;
            float Height(float x, float z) => TerrainMirror.Savanna(x, z, config);

            var backdrop = new PotatoBackdrop(graphicsDevice);

            Vector3 ground = Vector3.Lerp(config.GrassSavanna.ToVector3(), config.GrassDry.ToVector3(), 0.45f);
            backdrop.AddGround(graphicsDevice, potatoEffect, new PotatoTerrainMesh(graphicsDevice, SAVANNA_CELLS, SAVANNA_EXTENT, holeRadius, Height), ground);

            var scatter = new SavannaScatter(graphicsDevice, config, Height, Array.Empty<ScatterSpacing.Footprint>());
            backdrop._owned.Add(scatter);
            backdrop.AddScatter(graphicsDevice, potatoEffect, scatter.Buckets);

            //The ring of campfires (#1044), where SavannaBackdrop stands it (CampfireRingPoint, on the plain: no mounds on
            //this path): each a flame of added light puffs that taper as they rise, and a thin smoke over it
            var fires = new List<(Vector3, float)>();
            var smokes = new List<(Vector3, float)>();
            for (int i = 0; i < SavannaBackdrop.CampfireRingCount(config); i++)
            {
                Vector3 at = SavannaBackdrop.CampfireRingPoint(config, i, config.Campfire.HeightAboveTerrain);
                fires.Add((at, 1f));
                smokes.Add((at + Vector3.Up * config.Campfire.FlameSize, 1f));
            }
            float flame = config.Campfire.FlameSize;
            backdrop.AddPuffs(graphicsDevice, potatoEffect, FIRE_FLAME with { Rise = flame * 1.6f, Size = flame * 0.55f }, fires, FLAME_PUFFS, 8811);
            backdrop.AddPuffs(graphicsDevice, potatoEffect, FIRE_SMOKE, smokes, SMOKE_PUFFS, 8812);

            return backdrop;
        }

        //The campfires' puffs (#1044): the flame bright over the glare's threshold so the curve takes it to a hot yellow-orange,
        //short-lived and tapering; the smoke thin and slow, drifting off
        private static readonly PotatoPuffs.Look FIRE_FLAME = new(new Vector3(1.5f, 0.5f, 0.1f), 4f, 0.9f, -0.75f, 1f, 0.55f, Vector2.Zero, true);
        private static readonly PotatoPuffs.Look FIRE_SMOKE = new(new Vector3(0.07f, 0.065f, 0.06f), 28f, 7f, 2.5f, 1.2f, 0.32f, new Vector2(4f, 2.5f), false);
        private const int FLAME_PUFFS = 16, SMOKE_PUFFS = 10;
    }
}
