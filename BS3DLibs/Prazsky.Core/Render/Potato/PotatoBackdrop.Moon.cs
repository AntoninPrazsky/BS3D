using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    //The Moon on the Potato path (#1315): the factory For calls (Moon) and what only it uses.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        //MoonBackdrop's PLANTING_SEED: the same boulders in the same places as the desktop's for a launch
        private const int MOON_PLANTING_SEED = 8125;

        private static PotatoBackdrop Moon(GraphicsDevice graphicsDevice, Effect potatoEffect, float holeRadius, int seedOffset)
        {
            MoonTerrainConfig terrain = new MoonSceneConfig().Terrain;
            float Height(float x, float z) => TerrainMirror.Moon(x, z, terrain);

            var backdrop = new PotatoBackdrop(graphicsDevice);
            Vector3 regolith = Vector3.Lerp(terrain.RegolithColor.ToVector3(), terrain.RegolithColorPale.ToVector3(), 0.3f);
            backdrop.AddGround(graphicsDevice, potatoEffect, new PotatoTerrainMesh(graphicsDevice, RELIEF_CELLS, MOON_EXTENT, holeRadius, Height), regolith);

            //The boulders stand on the ground as THIS grid draws it (MoonPlanting's height), so a rim block sits on the
            //drawn rim: the grid here is a vertex every 10 units, the desktop's every 3.34
            var planting = new MoonPlanting(graphicsDevice,
                (x, z) => TerrainMirror.OnGrid(Height, RELIEF_CELLS + 1, MOON_EXTENT * 2f, x, z), terrain, MOON_PLANTING_SEED + seedOffset,
                fineMeshes: false);   //High and Ultra's rocks (#777) are not this path's
            backdrop._owned.Add(planting);
            //The weathered boulders are 480 vertices each and 800 of them stand on the plain (384k a frame, +0.7 ms); a
            //rounded boulder is its own ellipsoid. The angular blocks (60) stay themselves
            backdrop.AddScatter(graphicsDevice, potatoEffect, planting.Buckets, blobOver: 400);

            //The rover's tracks (#1044, #746's MoonPlanting.TRAVERSE_PATH): the desktop presses two ruts into its ground's
            //pixels and darkens the regolith they turned over; here each rut is a ribbon of that darker regolith over the
            //grid as drawn, crossing from the plain's own grey at both ends as the desktop's fade in under drifted dust
            float Over(float x, float z) => TerrainMirror.OnGrid(Height, RELIEF_CELLS + 1, MOON_EXTENT * 2f, x, z)
                + RIBBON_LIFT + MathF.Sqrt(x * x + z * z) * RIBBON_LIFT_PER_UNIT;
            //Lit as the ground beside it is, by the grid's own normal (PotatoTerrainMesh's differences a cell apart): straight
            //up under the low sun, the ribbons were black lines over the slopes that face it
            float cell = 2f * MOON_EXTENT / RELIEF_CELLS;
            Vector3 GroundNormal(float x, float z) => Vector3.Normalize(new Vector3(
                -(Height(x + cell, z) - Height(x - cell, z)) / (2f * cell), 1f, -(Height(x, z + cell) - Height(x, z - cell)) / (2f * cell)));
            foreach (float side in new[] { -1f, 1f })
                backdrop.AddBlended(graphicsDevice, potatoEffect, backdrop.Own(MoonRut(graphicsDevice, side, Over, GroundNormal)),
                    regolith, regolith * (1f - MOON_TRACK_DARKEN), new Vector2(0f, 1f), "rut", atVertex: true);

            //The Earth (the owner's eye: the Moon has no Earth in its sky): a sphere where the config hangs it, at the
            //earthshine's distance and the config's angle, about its tilted pole, lit by the rig's low sun so it shows a phase.
            //Since #1044 a blue marble (the owner: "je šedivá, měla by být modrá"): Moon.fx's weather and polar ice at every
            //vertex as the share from the ocean's blue to the cloud's white (EarthWeather), crossed at the vertex, with a
            //little of the atmosphere's blue as a glow so its night is not black. ⚠ One colour over the sphere, the ocean a
            //third of the way to the cloud, was a grey disc
            MoonSceneConfig moon = new();
            MoonEarthConfig earth = moon.Earth;
            if (earth.AngularRadiusDegrees > 0f)
            {
                float distance = moon.Lighting.EarthshineDistance;
                float earthRadius = distance * MathF.Tan(MathHelper.ToRadians(earth.AngularRadiusDegrees));
                Vector3 position = Vector3.Normalize(earth.Direction.ToVector3()) * distance;
                (VertexPositionNormalTexture[] globe, int[] globeIndices) = BandedSphere(EARTH_RINGS, EARTH_SEGMENTS, p => EarthWeather(p, earth.CloudAmount));
                backdrop.AddBlended(graphicsDevice, potatoEffect, backdrop.Own(new CavernProceduralMesh(graphicsDevice, globe, globeIndices)),
                    earth.OceanColor.ToVector3(), earth.CloudColor.ToVector3(), new Vector2(0f, 1f), "earth", atVertex: true,
                    instances: new[] { new ModelInstance(Matrix.CreateScale(earthRadius) * PoleFrame(Vector3.Normalize(earth.Axis.ToVector3()), position), OPEN) },
                    glow: earth.RimColor.ToVector3() * (earth.RimStrength * EARTH_AIR_GLOW));
            }

            return backdrop;
        }

        //The Earth's mesh, about 25 pixels across at 1080 lines (a vertex a pixel or two apart, so the swirls hold), and how
        //much of the atmosphere's rim (MoonEarthConfig.RimColor at its strength) it glows with
        private const int EARTH_RINGS = 24, EARTH_SEGMENTS = 48;
        private const float EARTH_AIR_GLOW = 0.5f;

        /// <summary>
        /// <c>Moon.fx</c>'s weather over the Earth at a point of its unit sphere in its own frame (its pole up): the share from
        /// the ocean's colour to the cloud's. A cloud field sampled through a swirl of three more, cut by a band set by
        /// <paramref name="cloudAmount"/>, and the polar caps broken by the continents' fractal, as the desktop's are; handed
        /// to the vertex through the inverse of the ramp's smoothstep. No land: a ramp crosses two colours, and the blue
        /// between white swirls is what says the Earth at this size. The noise is <see cref="CavernNoise"/>'s, not the shader's.
        /// </summary>
        public static float EarthWeather(Vector3 p, float cloudAmount)
        {
            var swirl = new Vector3(CavernNoise.Fbm(p * 2.7f + new Vector3(91f), 3), CavernNoise.Fbm(p * 2.5f + new Vector3(137f), 3),
                CavernNoise.Fbm(p * 2.9f + new Vector3(173f), 3));
            float clouds = CavernNoise.Fbm(p * 2.8f + swirl * 1.2f + new Vector3(7f), 3);
            float cloud = ShaderMath.SmoothStep(0.68f - cloudAmount * 0.25f, 0.86f - cloudAmount * 0.25f, clouds + 0.5f);
            float ice = ShaderMath.SmoothStep(0.78f, 0.88f, MathF.Abs(p.Y) + CavernNoise.Fbm(p * 2.2f + new Vector3(19f), 3) * 0.07f);
            float share = MathF.Max(cloud, ice);
            return 0.5f - MathF.Sin(MathF.Asin(1f - 2f * share) / 3f);
        }

        //The rover's ruts: between their middles and how wide each lies with the regolith it turned (RoverTracks.fxh's
        //TRACK_GAUGE, and its TRACK_TYRE with the berm beside it), how much darker it is than the plain (Moon.fx's
        //TRACK_DARKEN 0.22, and a share more for the relief's shade a flat ribbon has not), how far the dust fades it in
        //at either end (TRACK_END_FADE), and the steps along each of the traverse's segments
        private const float MOON_TRACK_GAUGE = 1.83f, MOON_RUT_WIDTH = 0.36f, MOON_TRACK_DARKEN = 0.3f, MOON_TRACK_END_FADE = 30f;
        private const int MOON_RUT_STEPS = 8;

        /// <summary>
        /// One of the rover's ruts (#1044) on <paramref name="side"/> of <see cref="MoonPlanting.TRAVERSE_PATH"/>, lying on
        /// <paramref name="over"/>, with its share of the darkened regolith along it: none at either end, all of it past
        /// <see cref="MOON_TRACK_END_FADE"/>.
        /// </summary>
        private static PotatoStripMesh MoonRut(GraphicsDevice graphicsDevice, float side, Func<float, float, float> over, Func<float, float, Vector3> normal)
        {
            Vector2[] path = MoonPlanting.TRAVERSE_PATH;
            int steps = (path.Length - 1) * MOON_RUT_STEPS + 1;
            var middle = new Vector2[steps];
            var travelled = new float[steps];
            for (int i = 0; i < steps; i++)
            {
                int segment = Math.Min(i / MOON_RUT_STEPS, path.Length - 2);
                middle[i] = Vector2.Lerp(path[segment], path[segment + 1], (i - segment * MOON_RUT_STEPS) / (float)MOON_RUT_STEPS);
                if (i > 0) travelled[i] = travelled[i - 1] + Vector2.Distance(middle[i - 1], middle[i]);
            }

            float total = travelled[steps - 1];
            var left = new Vector3[steps];
            var right = new Vector3[steps];
            var along = new float[steps];
            for (int i = 0; i < steps; i++)
            {
                Vector2 tangent = Vector2.Normalize(middle[Math.Min(i + 1, steps - 1)] - middle[Math.Max(i - 1, 0)]);
                Vector2 across = new(-tangent.Y, tangent.X);
                Vector2 centre = middle[i] + across * (side * MOON_TRACK_GAUGE * 0.5f);
                Vector2 l = centre - across * (MOON_RUT_WIDTH * 0.5f), r = centre + across * (MOON_RUT_WIDTH * 0.5f);
                left[i] = new Vector3(l.X, over(l.X, l.Y), l.Y);
                right[i] = new Vector3(r.X, over(r.X, r.Y), r.Y);
                along[i] = ShaderMath.SmoothStep(0f, MOON_TRACK_END_FADE, travelled[i]) * ShaderMath.SmoothStep(0f, MOON_TRACK_END_FADE, total - travelled[i]);
            }

            return new PotatoStripMesh(graphicsDevice, left, right, along, normal);
        }
    }
}
