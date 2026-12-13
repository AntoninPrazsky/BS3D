using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Tools;
using Prazsky.Core.Camera;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    //The two cities on the Potato path (#1315): the factory For calls (CityOf) and what only it uses.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        internal const float CITY_REACH = 250f;

        private static PotatoBackdrop CityOf(GraphicsDevice graphicsDevice, Effect potatoEffect, CitySceneConfig config, bool neon)
        {
            var backdrop = new PotatoBackdrop(graphicsDevice);

            //The same generator and seed as the host's own City, so the skyline is the one the desktop would stand under
            //this launch; its own instance, since the host's is the other city until SetScene's EnsureCityLayout runs
            //⚠ NOT Opened: the facade program hands its lighting the open vector itself and reads the tower's anchor out of each
            //box's custom vector (#1066), which Opened would overwrite
            var city = new City(config, neon, ArenaIsland.RADIUS);
            backdrop._builtCity = city;
            backdrop.OpenRadius = city.OpenRadius;

            //The near blocks only, sorted near to far from the island (#829): a tower beyond the near ranks shows only its
            //top over them, if that, and the whole neon city is 5,700 boxes to 16 blocks out. The cull per frame is the
            //frustum's; the order is the island's, which the camera orbits
            var near = new List<(float Distance, ModelInstance Instance, BoundingSphere Bounds)>();
            foreach (ModelInstance building in city.Buildings)
            {
                Vector3 centre = building.World.Translation;
                float distance = MathF.Sqrt(centre.X * centre.X + centre.Z * centre.Z);
                if (distance > CITY_REACH) continue;
                Vector3 scale = new(building.World.Right.Length(), building.World.Up.Length(), building.World.Backward.Length());
                near.Add((distance, building, new BoundingSphere(centre, scale.Length() * 0.5f)));
            }
            near.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            var towers = new ModelInstance[near.Count];
            var bounds = new BoundingSphere[near.Count];
            for (int i = 0; i < near.Count; i++) (towers[i], bounds[i]) = (near[i].Instance, near[i].Bounds);
            var visible = new ModelInstance[near.Count];
            var frustum = new BoundingFrustum(Matrix.Identity);
            Texture2D tile = FacadeTile(graphicsDevice, config, neon);
            backdrop._owned.Add(tile);
            Action applyFacade = FacadeOf(graphicsDevice, potatoEffect, config, neon, tile);
            int PrepareVisible(ICamera camera)
            {
                applyFacade();
                frustum.Matrix = camera.View * camera.Projection;
                int count = 0;
                for (int i = 0; i < towers.Length; i++)
                    if (frustum.Contains(bounds[i]) != ContainmentType.Disjoint) visible[count++] = towers[i];
                return count;
            }

            //The street level: a plane at the city's ground, as far as its blocks reach, in the asphalt's colour. The
            //island stands a hundred units over it, so no hole
            float reach = (city.RadiusBlocks + 0.5f) * city.BlockPitch;
            float ground = city.GroundY;
            backdrop.AddGround(graphicsDevice, potatoEffect, new PotatoTerrainMesh(graphicsDevice, 2, reach, 0f, (x, z) => ground), config.Streets.AsphaltColor.ToVector3());

            Vector3 facade = (neon ? config.FacadeNeonColor : config.FacadeColor).ToVector3();
            BoxMesh box = backdrop.Own(new BoxMesh(graphicsDevice, 1f, 1f, 1f));
            var renderer = new InstancedModelRenderer(graphicsDevice, box, ColorSpace.LinearToSrgb(facade), potatoEffect) { PotatoVertexLit = true, PotatoFacade = true, SpecularAmbientStrength = 0f };
            backdrop._owned.Add(renderer);
            backdrop._renderers.Add(renderer);
            backdrop._draws.Add(new DrawItem { Renderer = renderer, Instances = visible, Prepare = PrepareVisible });
            backdrop.VertexCount += box.PrimitiveCount * 3 * towers.Length;
            backdrop._census.Add($"city {towers.Length}x{box.PrimitiveCount * 3} of {city.Buildings.Length} within {CITY_REACH:F0} ({city.TowerCount} towers in all; the frustum's set a frame)");

            return backdrop;
        }

        /// <summary>
        /// The neon city's two window colours, <c>City.fxh</c>'s own (its <c>neonMagenta</c> and <c>neonCyan</c>): the
        /// skyline runs on the pink and blue of a neon street.
        /// </summary>
        private static readonly Vector3 NEON_MAGENTA = new(1.0f, 0.04f, 0.85f), NEON_CYAN = new(0.05f, 0.85f, 1.0f);

        /// <summary>The windows across the baked tile (<c>PotatoModel.fx</c>'s <c>FACADE_TILE_WINDOWS</c>), and the texels to a window.</summary>
        public const int FACADE_TILE_WINDOWS = 8, FACADE_TILE_TEXELS = 16;

        /// <summary>
        /// The towers' windows (#1044, <c>PotatoModel.fx</c>'s <c>PotatoFacade</c>): the config's layout, the baked tile
        /// and three colours curved to the display at the player's brightness (<see cref="PotatoDisplay.ToDisplay"/>). The
        /// effect is every Potato renderer's, so the city states them before its own draw every frame.
        /// <list type="bullet">
        /// <item>The day city's lamps are the config's warm and cool at its window brightness.</item>
        /// <item>The neon city's lamps are magenta and cyan at the neon look's brightness, the tower choosing which.</item>
        /// <item>The glass is the config's dark pane. By day it also carries the sky it mirrors (the desktop's reflection
        /// boost), which is what a pane reads as from a distance.</item>
        /// </list>
        /// </summary>
        private static Action FacadeOf(GraphicsDevice device, Effect potatoEffect, CitySceneConfig config, bool neon, Texture2D tile)
        {
            EffectParameterCollection parameters = potatoEffect.Parameters;
            EffectParameter exposure = parameters["Exposure"], pitch = parameters["FacadePitch"], margin = parameters["FacadeMargin"],
                neonFlag = parameters["FacadeNeon"], glass = parameters["FacadeGlass"], lampA = parameters["FacadeLampA"],
                lampB = parameters["FacadeLampB"], tileParam = parameters["FacadeTile"];

            Vector3 pane = config.WindowGlassColor.ToVector3() * (neon ? 1f : config.WindowReflectionBoost);
            Vector3 a = neon ? NEON_MAGENTA * config.NeonLook.WindowBrightness : config.WindowWarm.ToVector3() * config.WindowBrightness;
            Vector3 b = neon ? NEON_CYAN * config.NeonLook.WindowBrightness : config.WindowCool.ToVector3() * config.WindowBrightness;
            var windowPitch = new Vector2(config.WindowPitchX, config.WindowPitchY);

            return () =>
            {
                float brightness = exposure?.GetValueSingle() ?? 1f;
                pitch?.SetValue(windowPitch);
                margin?.SetValue(config.WindowMargin);
                neonFlag?.SetValue(neon ? 1f : 0f);
                glass?.SetValue(PotatoDisplay.ToDisplay(pane, brightness));
                lampA?.SetValue(PotatoDisplay.ToDisplay(a, brightness));
                lampB?.SetValue(PotatoDisplay.ToDisplay(b, brightness));
                tileParam?.SetValue(tile);

                //The tile wraps and is read through its mips: trilinear, as the island's stone is not
                device.SamplerStates[0] = SamplerState.LinearWrap;
            };
        }

        /// <summary>The baked tile on the device, its mips each a box filter of the one before, wrapping as the tile does.</summary>
        private static Texture2D FacadeTile(GraphicsDevice device, CitySceneConfig config, bool neon)
        {
            int size = FACADE_TILE_WINDOWS * FACADE_TILE_TEXELS;
            Color[] level = BakeFacadeTile(config, neon);
            var texture = new Texture2D(device, size, size, mipmap: true, SurfaceFormat.Color);
            for (int mip = 0; size >= 1 && mip < texture.LevelCount; mip++, size >>= 1)
            {
                texture.SetData(mip, null, level, 0, level.Length);
                if (size == 1) break;
                int half = size >> 1;
                var next = new Color[half * half];
                for (int y = 0; y < half; y++)
                    for (int x = 0; x < half; x++)
                    {
                        Color p = level[2 * y * size + 2 * x], q = level[2 * y * size + 2 * x + 1];
                        Color r = level[(2 * y + 1) * size + 2 * x], t = level[(2 * y + 1) * size + 2 * x + 1];
                        next[y * half + x] = new Color((p.R + q.R + r.R + t.R + 2) / 4, (p.G + q.G + r.G + t.G + 2) / 4, (p.B + q.B + r.B + t.B + 2) / 4, 255);
                    }
                level = next;
            }

            return texture;
        }

        /// <summary>
        /// The tile of <see cref="FACADE_TILE_WINDOWS"/> by as many windows, <see cref="FACADE_TILE_TEXELS"/> texels to a
        /// window. Each window's cell has <c>CityPS</c>'s rectangle of glass at the config's fill, centred, its edge
        /// antialiased by four by four samples a texel.
        /// <list type="bullet">
        /// <item>Red is where the cell is glass.</item>
        /// <item>Green is where the glass is lit: each window rolled once against the config's lit share.</item>
        /// <item>Blue is the window's lamp. By day it is warm or cool, half and half. In the neon city it is one window in
        /// six that sparks the other colour.</item>
        /// </list>
        /// No device, for the tests.
        /// </summary>
        public static Color[] BakeFacadeTile(CitySceneConfig config, bool neon)
        {
            const int n = FACADE_TILE_WINDOWS, texels = FACADE_TILE_TEXELS, samples = 4;
            int size = n * texels;
            var tile = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int cellX = x / texels, cellY = y / texels;
                    int glass = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                        {
                            float u = ((x % texels) + (sx + 0.5f) / samples) / texels, v = ((y % texels) + (sy + 0.5f) / samples) / texels;
                            if (MathF.Abs(u - 0.5f) * 2f < config.WindowFillX && MathF.Abs(v - 0.5f) * 2f < config.WindowFillY) glass++;
                        }

                    float coverage = (float)glass / (samples * samples);
                    float litRoll = WindowRoll(cellX, cellY, 1), pickRoll = WindowRoll(cellX, cellY, 2);
                    bool lit = litRoll < config.WindowLitFraction;
                    bool pick = neon ? pickRoll >= 0.83f : pickRoll >= 0.5f;

                    tile[y * size + x] = new Color(coverage, lit ? coverage : 0f, pick ? 1f : 0f);
                }

            return tile;
        }

        //A window's roll in [0,1) for a salt: the shared shader hash off the cell, the salt moving the lattice
        private static float WindowRoll(int x, int y, int salt) => ShaderMath.Hash22(x + salt * 17.31f, y - salt * 9.17f).X * 0.5f + 0.5f;

        /// <summary>
        /// The instances' Custom made the Potato effect's open occluder, in place: the city writes a building's facade
        /// kind there for the desktop's program, with a w of 0 the Potato effect reads as buried (the Moon's boulders'
        /// lesson, <see cref="AddScatter"/>).
        /// </summary>
        public static void Opened(ModelInstance[] instances)
        {
            var open = new Vector4(0f, 0f, 0f, 1f);
            for (int i = 0; i < instances.Length; i++) instances[i] = new ModelInstance(instances[i].World, open);
        }
    }
}
