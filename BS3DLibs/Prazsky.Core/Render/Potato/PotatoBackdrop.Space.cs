using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    //Space on the Potato path (#1315): the factory For calls (Space) and what only it uses.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        //The planet stands this far out: beyond anything the arena has, inside the far plane, its radius from its angular size
        private const float PLANET_DISTANCE = 700f;

        //The gas giant's mesh: its rings of latitude and its segments round, fine enough that a band's noise (a seventh of the
        //sphere from pole to pole, finer octaves under it) is a few rings across
        private const int PLANET_RINGS = 96, PLANET_SEGMENTS = 96;

        /// <summary>
        /// <c>Space.fx</c>'s bands at a point of the planet's unit sphere in its own frame (its pole up): the share from the
        /// dark belts' colour to the pale zones'. Noise squashed in latitude by <paramref name="bandScale"/> runs round as belts
        /// and zones, a shear along the longitude draws their edges out, and the result is steepened about a little under
        /// its middle, as the desktop's is; handed to the vertex through the inverse of its smoothstep, so the mix is linear.
        /// The noise is <see cref="CavernNoise"/>'s, not the shader's: the same kind of field, not the same belts.
        /// </summary>
        public static float PlanetBands(Vector3 p, float bandScale)
        {
            float shear = CavernNoise.Fbm(p * 2.2f + new Vector3(9.4f), 2);
            var banded = new Vector3(p.X * 0.9f, p.Y * bandScale + shear * 1.7f, p.Z * 0.9f);
            float bands = CavernNoise.Fbm(banded + new Vector3(3f), 3) + 0.5f;
            bands = MathHelper.Clamp((bands - 0.45f) * 2.3f + 0.5f, 0f, 1f);
            return 0.5f - MathF.Sin(MathF.Asin(1f - 2f * bands) / 3f);
        }

        /// <summary>
        /// Space (#829, the owner's eye: "I don't see the big planet"): the desktop's gas giant, which <c>Space.fx</c> shades
        /// per pixel with its bands and storm, as one sphere about the planet's axis whose vertices carry the bands as the
        /// share from its dark colour to its light one (<see cref="PlanetBands"/>), and a storm as an ellipsoid on the
        /// side the arena sees, lit by the rig's key so it has a day side and a night, with a little of its rim colour as
        /// a glow. Where the config points it, as big as the config's angle says.
        /// </summary>
        private static PotatoBackdrop Space(GraphicsDevice graphicsDevice, Effect potatoEffect)
        {
            SpacePlanetConfig planet = new SpaceSceneConfig().Planet;
            var backdrop = new PotatoBackdrop(graphicsDevice);

            Vector3 direction = Vector3.Normalize(planet.Direction.ToVector3());
            Vector3 axis = Vector3.Normalize(planet.Axis.ToVector3());
            float radius = PLANET_DISTANCE * MathF.Sin(MathHelper.ToRadians(MathHelper.Clamp(planet.AngularRadiusDegrees, 1f, 60f)));
            Matrix orient = PoleFrame(axis, direction * PLANET_DISTANCE);
            Matrix world = Matrix.CreateScale(radius) * orient;

            //The planet and its belts in one mesh (#1044): Space.fx's bands - noise squashed in latitude, sheared along the
            //longitude, steepened - taken at every vertex as the share from the dark belts' colour to the pale zones', and
            //crossed at the vertex, soft as the desktop's are. ⚠ The belts were frustums 0.4 % over the surface, 700 units out:
            //the depth buffer could not part them from the sphere and they flickered through it at every move of the lens (the
            //owner's "vypadá jako bug")
            (VertexPositionNormalTexture[] globe, int[] globeIndices) = BandedSphere(PLANET_RINGS, PLANET_SEGMENTS, p => PlanetBands(p, planet.BandScale));
            backdrop.AddBlended(graphicsDevice, potatoEffect, backdrop.Own(new CavernProceduralMesh(graphicsDevice, globe, globeIndices)),
                planet.ColorDark.ToVector3(), planet.ColorLight.ToVector3(), new Vector2(0f, 1f), "planet", atVertex: true,
                instances: new[] { new ModelInstance(world, OPEN) }, glow: planet.RimColor.ToVector3() * (planet.RimStrength * 0.6f));

            //The storm: an ellipsoid lying in the belts on the side that faces the arena, below the equator
            Vector3 towardsArena = Vector3.Normalize(-direction - axis * Vector3.Dot(-direction, axis));
            Vector3 stormLocal = Vector3.Normalize(towardsArena * 0.94f - axis * 0.34f);
            Vector3 stormRight = Vector3.Normalize(Vector3.Cross(axis, stormLocal));
            Matrix stormOrient = Matrix.Identity;
            stormOrient.Right = stormRight;
            stormOrient.Up = stormLocal;
            stormOrient.Backward = Vector3.Cross(stormRight, stormLocal);
            stormOrient.Translation = orient.Translation + stormLocal * (radius * 0.985f);
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new SphereMesh(graphicsDevice, 1f, 16, 8)),
                new[] { new ModelInstance(Matrix.CreateScale(radius * 0.26f, radius * 0.05f, radius * 0.15f) * stormOrient, OPEN) },
                planet.StormColor.ToVector3(), null, "storm");

            //The saucer (#1044, #955): SaucerFlight's craft on its loop round the station, SaucerMesh's hull and dome. Saucer.fx
            //mirrors a studio's band of light in the chrome and paints the bulbs, the belly's glow and the crew; here the hull
            //is a pale metal under the scene's rig, the dome the cabin's warm light, the bulbs small spheres round the rim and
            //the top's ring in their own light, and the belly a flattened disc of its teal glow
            Func<float, Matrix> flight = SaucerFlight.WorldAt;
            var saucer = backdrop.Own(new SaucerMesh(graphicsDevice));
            var one = new[] { Matrix.Identity };
            backdrop.AddMovingParts(graphicsDevice, potatoEffect, saucer.Hull, one, flight, SAUCER_HULL, Vector3.Zero, "saucer");
            backdrop.AddMovingParts(graphicsDevice, potatoEffect, saucer.Dome, one, flight, SAUCER_HULL * 0.3f, SAUCER_CABIN, "dome");
            SphereMesh bulb = backdrop.Own(new SphereMesh(graphicsDevice, 0.5f, 6, 3));
            backdrop.AddMovingParts(graphicsDevice, potatoEffect, bulb, SaucerBulbs(), flight, SAUCER_BULB, SAUCER_BULB, "bulbs");
            backdrop.AddMovingParts(graphicsDevice, potatoEffect, bulb,
                new[] { Matrix.CreateScale(SaucerMesh.RIM_RADIUS * 1.1f, 0.35f, SaucerMesh.RIM_RADIUS * 1.1f) * Matrix.CreateTranslation(0f, SaucerMesh.UNDER_Y, 0f) },
                flight, Vector3.Zero, SAUCER_BELLY, "belly");

            return backdrop;
        }

        //The saucer's look (#1044, Saucer.fx's figures): the hull's metal (a mirror there, a pale grey under the rig here), the
        //cabin's light through the dome, the bulbs (BULB_COLOR at RIM_LIGHT_RADIANCE, a share brighter for the glare they have
        //not), the belly's glow (BELLY_GLOW at BELLY_RADIANCE); how many bulbs round the rim and round the top, and a bulb's
        //size (Saucer.fx's 0.22 radius, twice it so a bulb holds a pixel at the loop's 240 units)
        private static readonly Vector3 SAUCER_HULL = new(0.48f, 0.50f, 0.54f), SAUCER_CABIN = new Vector3(0.30f, 0.16f, 0.10f) * 1.6f;
        private static readonly Vector3 SAUCER_BULB = new Vector3(1.00f, 0.90f, 0.68f) * 0.75f, SAUCER_BELLY = new Vector3(0.25f, 0.85f, 0.75f) * 0.35f;
        private const int SAUCER_RIM_BULBS = 24, SAUCER_TOP_BULBS = 16;
        private const float SAUCER_BULB_SIZE = 0.88f;

        /// <summary>The saucer's bulbs in its own frame: a ring round the rim's band and a ring round the top (SaucerMesh's).</summary>
        private static Matrix[] SaucerBulbs()
        {
            var bulbs = new Matrix[SAUCER_RIM_BULBS + SAUCER_TOP_BULBS];
            float rimY = 0.5f * (SaucerMesh.RIM_BAND.X + SaucerMesh.RIM_BAND.Y);
            for (int i = 0; i < bulbs.Length; i++)
            {
                bool rim = i < SAUCER_RIM_BULBS;
                float a = MathHelper.TwoPi * (rim ? i / (float)SAUCER_RIM_BULBS : (i - SAUCER_RIM_BULBS) / (float)SAUCER_TOP_BULBS);
                float r = rim ? SaucerMesh.RIM_RADIUS : SaucerMesh.TOP_RING.X, y = rim ? rimY : SaucerMesh.TOP_RING.Y;
                bulbs[i] = Matrix.CreateScale(SAUCER_BULB_SIZE) * Matrix.CreateTranslation(MathF.Cos(a) * r, y, MathF.Sin(a) * r);
            }
            return bulbs;
        }
    }
}
