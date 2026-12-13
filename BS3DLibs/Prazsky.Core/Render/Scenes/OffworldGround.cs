using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>The Moon's and Mars's ground, as far as a camera, a planting or a ball needs to know it</b> (#559). Mars's height field
    /// is copied whole here (<see cref="MarsGround"/>, #1362: what its stones and a ball stand on, held to the shader by
    /// <c>mirrorcheck</c>); a chapter intro keeps its lens off the ceiling (<see cref="MarsCeiling"/>), which is cheaper and
    /// holds wherever the lens goes. The Moon's mirror is <see cref="TerrainMirror.Moon"/> (#680), which its rocks stand on and
    /// its intro's low tracks shot follows (#1114); its high and far lenses keep off the ceiling here. It holds:
    /// <list type="bullet">
    /// <item>a <b>ceiling</b> (<see cref="MoonCeiling"/>, <see cref="MarsCeiling"/>) — a height the ground at a
    /// point can never stand above, exact where the field is cheap to mirror (the mare undulation, the highland
    /// belt, the curvature, the mesas) and a bound where it is not (every crater lip at its highest, every
    /// boulder at its tallest). A lens held a clearance over the ceiling is over the ground, whatever the hash
    /// rolled there;</item>
    /// <item>the <b>craters of the Moon's top octave</b> (<see cref="MoonCraters"/>), which no camera aims at but
    /// <see cref="MoonPlanting"/> rings with its rim blocks: the same cell, rolls and jitter <c>Moon.fx</c>'s
    /// <c>CraterLayer</c> draws them with, so a block lies on the lip the shader cuts.</item>
    /// </list>
    /// <para>
    /// <b>Keep each in step with its shader in the same change.</b> The noise and the hash are
    /// <see cref="ShaderMath"/>'s — the same line-for-line copy the savanna's and the tropical beach's plantings
    /// stand on — and every constant below names the HLSL line it mirrors. A drift here does not show in a
    /// picture of the scene; it shows as a chapter intro with its lens in a mesa.
    /// </para>
    /// <para>
    /// Called once when an intro begins, never per frame; a few thousand evaluations at most.
    /// </para>
    /// </summary>
    public static class OffworldGround
    {
        //Both CraterFields (Moon.fx, Mars.fx): each layer is `bowl + rim * depth * 0.62` with the bowl never
        //positive and rim and depth at most 1, and the layers are weighted 0.58 + 0.29 + 0.13 = 1 — so no sum of
        //them stands higher than 0.62 of the amplitude. The bound a ceiling needs, and not a guess.
        private const float CRATER_FIELD_MAX = 0.62f;

        //Moon.fx CraterField's top octave: turned 13 degrees, a 129-unit period, seed 11.3, chance 0.86, weighted
        //0.58; CraterLayer's radius range and its rolls' own offsets.
        private static readonly Vector2 MOON_CRATER_TURN = new(0.97437f, 0.22495f);
        private const float MOON_CRATER_PERIOD = 129f;
        private const float MOON_CRATER_SEED = 11.3f;
        private const float MOON_CRATER_CHANCE = 0.86f;
        private const float MOON_CRATER_WEIGHT = 0.58f;
        private const float CRATER_MIN_RADIUS = 0.12f;
        private const float CRATER_MAX_RADIUS = 0.21f;

        /// <summary>One crater of the Moon's largest octave, in world units.</summary>
        public readonly struct Crater
        {
            /// <summary>The bowl's centre on the plain's level (y = the terrain's <c>LevelY</c>).</summary>
            public readonly Vector3 Centre;

            /// <summary>The rim's radius — the lip stands just outside it.</summary>
            public readonly float Radius;

            /// <summary>How deep the bowl is at its centre, with the clearing's ramp applied.</summary>
            public readonly float Depth;

            /// <summary>
            /// How young the crater is, 0..1: <c>CraterLayer</c>'s roll that makes a crater deep and its rim's ejecta
            /// bright together ("young is deep AND bright"), and what <see cref="MoonPlanting"/> rings its lip with blocks by.
            /// </summary>
            public readonly float Youth;

            public Crater(Vector3 centre, float radius, float depth, float youth)
            {
                Centre = centre;
                Radius = radius;
                Depth = depth;
                Youth = youth;
            }
        }

        /// <summary>
        /// The highest the Moon's ground can stand at a world point: <c>Moon.fx</c>'s <c>MoonHeight</c> with the
        /// crater field at its bound and everything else exact — the mare, the highland belt shaped by it, and
        /// the curvature that closes the horizon.
        /// </summary>
        public static float MoonCeiling(float x, float z, MoonTerrainConfig terrain)
        {
            float dist = MathF.Sqrt(x * x + z * z);
            float ramp = ShaderMath.SmoothStep(terrain.ClearingRadius, terrain.ClearingRadius + terrain.ClearingTransition, dist);
            float mare = MareBase(x, z);

            //HighlandBelt: the rise times the shape, the shape being the mare's own swing stretched over 0..1
            //and lifted onto the saddle floor.
            float shape = MathHelper.Clamp(mare * 0.75f + 0.5f, 0f, 1f);
            float belt = terrain.HighlandHeight
                * ShaderMath.SmoothStep(terrain.HighlandInnerRadius, terrain.HighlandCrestRadius, dist)
                * MathHelper.Lerp(terrain.HighlandSaddleFloor, 1f, shape);

            return terrain.LevelY + terrain.CraterAmplitude * ramp * (CRATER_FIELD_MAX + mare * 0.18f) + belt
                - terrain.Curvature * dist * dist;
        }

        /// <summary>
        /// The highest Mars's ground can stand at a world point: <c>Mars.fx</c>'s <c>MarsHeight</c> with the
        /// crater field, the boulders and the pebbles at their bounds, the big craters' rims exactly (#638), plus its
        /// <c>MesaField</c> exactly — the
        /// mesas are the one thing on the plain tall enough to put a lens inside, and they are not all out on
        /// their ring: the noise that raises them can clear the threshold well inside <c>MesaInnerRadius</c>.
        /// </summary>
        public static float MarsCeiling(float x, float z, MarsTerrainConfig terrain)
        {
            float dist = MathF.Sqrt(x * x + z * z);
            float ramp = ShaderMath.SmoothStep(terrain.ClearingRadius, terrain.ClearingRadius + terrain.ClearingTransition, dist);

            return terrain.LevelY + terrain.CraterAmplitude * ramp * (CRATER_FIELD_MAX + MareBase(x, z) * 0.18f)
                + terrain.RockHeight + terrain.PebbleHeight + MarsMesa(x, z, terrain)
                + MathF.Max(MarsBigCraters(x, z, terrain), 0f);
        }

        /// <summary>
        /// Mars's ground as it is drawn (#1362): the height <c>MarsTerrainVS</c> displaces its grid by, <c>MarsHeight</c>
        /// (<see cref="MarsHeight"/>) with the mesas and the big craters, which the vertex adds itself. The Testbed's
        /// <c>mirrorcheck</c> compares it with the shader's (<c>MarsProbeHeight</c>).
        /// </summary>
        public static float MarsGround(float x, float z, MarsTerrainConfig terrain) =>
            MarsHeight(x, z, terrain) + MarsMesa(x, z, terrain) + MarsBigCraters(x, z, terrain);

        /// <summary>
        /// <c>Mars.fx</c>'s <c>MarsHeight</c> (#1362): the plain at its level inside the clearing, rising into the crater field
        /// and the mare's swell past it, with the boulders and the pebbles standing on it. The mesas and the big craters are
        /// not in it (<see cref="MarsGround"/>).
        /// </summary>
        public static float MarsHeight(float x, float z, MarsTerrainConfig terrain)
        {
            float dist = MathF.Sqrt(x * x + z * z);
            float ramp = ShaderMath.SmoothStep(terrain.ClearingRadius, terrain.ClearingRadius + terrain.ClearingTransition, dist);
            float field = MarsCraterField(x, z) + MareBase(x, z) * 0.18f;

            //The two lattices, the pebbles' turned against the boulders' (MarsHeight's own figures), on the spacings the
            //backdrop hands the shader, guarded as it guards them
            Vector2 p = new(x, z);
            float rocks = MarsRockLayer(p, MathF.Max(terrain.RockSpacing, 1f), 311.7f, terrain.RockChance, terrain.RockHeight,
                0.12f, 0.22f, 1.35f, terrain);
            float pebbles = MarsRockLayer(RotateInto(p, MARS_PEBBLE_TURN), MathF.Max(terrain.PebbleSpacing, 1f), 733.1f,
                terrain.PebbleChance, terrain.PebbleHeight, 0.15f, 0.28f, 1.30f, terrain);

            return terrain.LevelY + terrain.CraterAmplitude * ramp * field + rocks + pebbles;
        }

        private static readonly Vector2 MARS_PEBBLE_TURN = new(0.8253f, 0.5647f);

        //Mars.fx's figures under Mars's own names, which ShaderConstantAgreementTests pairs with the shader's (its Renamed list):
        //the crater octaves' chances, a crater's radius in its cell, and how far a stone's apron reaches
        private const float MARS_CRATER_CHANCE_0 = 0.86f, MARS_CRATER_CHANCE_1 = 0.20f, MARS_CRATER_CHANCE_2 = 0.14f;
        private const float MARS_CRATER_MIN_RADIUS = 0.12f, MARS_CRATER_MAX_RADIUS = 0.21f;
        private const float MARS_TALUS_REACH = 1.3f;

        //Mars.fx's MarsCraterField: Craters.fxh's three turns, each octave's period (as a reciprocal, the way the shader
        //writes it), seed, chance and weight
        private static readonly (Vector2 Turn, float Period, float Seed, float Chance, float Weight)[] MARS_CRATER_OCTAVES =
        {
            (new Vector2(0.97437f, 0.22495f), 129f, 11.3f, MARS_CRATER_CHANCE_0, 0.58f),
            (new Vector2(0.75471f, 0.65606f), 49f, 37.7f, MARS_CRATER_CHANCE_1, 0.29f),
            (new Vector2(0.27564f, 0.96126f), 18.6f, 71.1f, MARS_CRATER_CHANCE_2, 0.13f),
        };

        private static float MarsCraterField(float x, float z)
        {
            float height = 0f;
            foreach ((Vector2 turn, float period, float seed, float chance, float weight) in MARS_CRATER_OCTAVES)
            {
                Vector2 p = new Vector2(x * turn.X - z * turn.Y, x * turn.Y + z * turn.X) * (1f / period);
                height += MarsCraterLayer(p, seed, chance) * weight;
            }
            return height;
        }

        //Mars.fx's MarsCraterLayer, its height alone. The seed and a roll's offset are added first, as the compiler folds them
        private static float MarsCraterLayer(Vector2 p, float seed, float chance)
        {
            float cellX = MathF.Floor(p.X), cellY = MathF.Floor(p.Y);
            Vector2 f = new(p.X - cellX, p.Y - cellY);

            Vector2 rollA = Roll(cellX + seed, cellY + seed);
            if (rollA.X > chance) return 0f;
            Vector2 rollB = Roll(cellX + (seed + 47.9f), cellY + (seed + 47.9f));
            Vector2 rollC = Roll(cellX + (seed + 91.7f), cellY + (seed + 91.7f));

            float radius = MathHelper.Lerp(MARS_CRATER_MIN_RADIUS, MARS_CRATER_MAX_RADIUS, rollB.X * rollB.X);
            float margin = radius * 1.6f;
            Vector2 centre = new Vector2(margin) + rollC * (1f - 2f * margin);

            float d = (f - centre).Length() / radius;
            if (d >= 1.6f) return 0f;

            float depth = MathHelper.Lerp(0.55f, 1f, rollB.Y);
            float cup = MathHelper.Clamp(1f - d * d, 0f, 1f);
            float bowl = -cup * cup * depth;

            float rimWidth = MathHelper.Lerp(0.18f, 0.42f, rollA.Y);
            float rimT = (d - 1f) / rimWidth;
            float rim = MathF.Exp(-rimT * rimT) * ShaderMath.SmoothStep(1.6f, 1.1f, d);

            return bowl + rim * depth * 0.62f;
        }

        //Mars.fx's RockLayer as MarsHeight calls it, with no rib (ribDepth 0, which the compiler folds out of the shape) and
        //its height alone: a whaleback and its lobe on a single-cell jittered lattice, with a talus apron, ramped in past
        //the clearing by where its centre stands
        private static float MarsRockLayer(Vector2 p, float cellSize, float seed, float chance, float height,
            float minRadius, float maxRadius, float maxElongation, MarsTerrainConfig terrain)
        {
            Vector2 q = p / cellSize;
            Vector2 cell = new(MathF.Floor(q.X), MathF.Floor(q.Y));
            Vector2 f = q - cell;

            Vector2 rollA = Roll(cell.X + seed, cell.Y + seed);
            if (rollA.X > chance) return 0f;
            Vector2 rollB = Roll(cell.X + (seed + 23.7f), cell.Y + (seed + 23.7f));
            Vector2 rollC = Roll(cell.X + (seed + 57.1f), cell.Y + (seed + 57.1f));
            Vector2 rollD = Roll(cell.X + (seed + 91.3f), cell.Y + (seed + 91.3f));

            float radius = MathHelper.Lerp(minRadius, maxRadius, rollB.X);
            float elongation = MathHelper.Lerp(1f, maxElongation, rollD.Y);
            float margin = MathF.Min(radius * MARS_TALUS_REACH * elongation, 0.45f);
            Vector2 centre = new Vector2(margin) + rollC * (1f - 2f * margin);

            float ramp = ShaderMath.SmoothStep(terrain.ClearingRadius, terrain.ClearingRadius + terrain.ClearingTransition,
                ((cell + centre) * cellSize).Length());
            if (ramp <= 0f) return 0f;

            Vector2 local = RotateInto(f - centre, RollDirection(rollD));
            local.X /= elongation;
            float d1 = local.Length() / radius;

            Vector2 rollE = Roll(cell.X + (seed + 131.9f), cell.Y + (seed + 131.9f));
            float lobeScale = MathHelper.Lerp(0.40f, 0.60f, rollE.Y);
            Vector2 lobeCentre = RollDirection(rollE) * radius * 0.5f;
            float d2 = (local - lobeCentre).Length() / (radius * lobeScale);

            float crest = MathHelper.Lerp(0.30f, 0.55f, rollA.Y);
            float body = MathF.Max(ShaderMath.SmoothStep(1f, crest, d1), ShaderMath.SmoothStep(1f, crest, d2) * MathHelper.Lerp(0.55f, 0.90f, rollE.X));
            float apron = ShaderMath.SmoothStep(MARS_TALUS_REACH, 1f, MathF.Min(d1, d2));

            return (body * 0.9f + apron * 0.1f) * height * MathHelper.Lerp(0.62f, 1f, rollB.Y) * ramp;
        }

        //Rocks.fxh's two helpers: p in the frame whose +X is axis, and a unit vector out of two rolls
        private static Vector2 RotateInto(Vector2 p, Vector2 axis) => new(Vector2.Dot(p, axis), Vector2.Dot(p, new Vector2(-axis.Y, axis.X)));

        private static Vector2 RollDirection(Vector2 roll)
        {
            Vector2 v = roll * 2f - Vector2.One;
            return v / MathF.Sqrt(MathF.Max(Vector2.Dot(v, v), 1e-4f));
        }

        //Mars.fx's big craters (#638): BIG_CRATER_* and BigCraters' two lattices, their periods, turns, seeds and chances
        private const float BIG_CRATER_DEPTH = 0.3f, BIG_CRATER_RIM = 0.12f, BIG_CRATER_BLANKET = 0.3f, BIG_CRATER_REACH = 1.9f;
        private const float BIG_CRATER_MIN = 0.07f, BIG_CRATER_MAX = 0.13f, BIG_CRATER_CLEARING = 50f;
        private static readonly (float Period, Vector2 Turn, float Seed, float Chance)[] BIG_CRATER_LATTICES =
        {
            (300f, new Vector2(0.92050f, 0.39073f), 517.3f, 0.62f),
            (423f, new Vector2(0.39073f, 0.92050f), 881.9f, 0.55f),
            (197f, new Vector2(-0.37461f, 0.92718f), 263.1f, 0.6f),
        };

        /// <summary>
        /// <c>Mars.fx</c>'s <c>BigCraters</c> (#638): how far the big craters raise or sink the ground at a world point
        /// — a bowl under the plain, a rim and its blanket over it, 0 away from them. Exact rather than bounded: the
        /// rims stand up to nine units over the plain, and a ceiling that took them at their bound everywhere would
        /// lift every lens over the whole plain by as much.
        /// </summary>
        public static float MarsBigCraters(float x, float z, MarsTerrainConfig terrain)
        {
            float height = 0f;
            foreach ((float period, Vector2 turn, float seed, float chance) in BIG_CRATER_LATTICES)
            {
                //TurnCrater, then the cell
                Vector2 q = new Vector2(x * turn.X - z * turn.Y, x * turn.Y + z * turn.X) / period;
                Vector2 cellId = new(MathF.Floor(q.X), MathF.Floor(q.Y));
                Vector2 f = q - cellId;

                Vector2 rollA = Roll(cellId.X + seed, cellId.Y + seed);
                if (rollA.X > chance) continue;
                Vector2 rollB = Roll(cellId.X + seed + 47.9f, cellId.Y + seed + 47.9f);
                Vector2 rollC = Roll(cellId.X + seed + 91.7f, cellId.Y + seed + 91.7f);

                float radius = MathHelper.Lerp(BIG_CRATER_MIN, BIG_CRATER_MAX, rollB.X);
                float margin = radius * BIG_CRATER_REACH;
                Vector2 centre = new Vector2(margin) + rollC * (1f - 2f * margin);

                float radiusWorld = radius * period;
                if (((cellId + centre) * period).Length() - radiusWorld * BIG_CRATER_REACH < BIG_CRATER_CLEARING) continue;

                float d = (f - centre).Length() / radius;
                if (d >= BIG_CRATER_REACH) continue;

                float cup = MathHelper.Clamp(1f - d * d, 0f, 1f);
                float bowl = -cup * (0.6f + 0.4f * cup);
                float rimT = (d - 1f) / (d > 1f ? 0.28f : 0.2f);
                float fall = ShaderMath.SmoothStep(BIG_CRATER_REACH, 1.3f, d);
                float rim = MathF.Exp(-rimT * rimT) * fall;
                float blanket = BIG_CRATER_BLANKET * MathF.Exp(-MathF.Max(d - 1f, 0f) / 0.35f) * fall;

                height += (bowl * BIG_CRATER_DEPTH + (rim + blanket) * BIG_CRATER_RIM) * radiusWorld;
            }
            return height;
        }

        /// <summary>
        /// <c>Mars.fx</c>'s <c>MesaField</c>: how tall the mesa standing at a world point is, 0 on open plain. A
        /// thresholded low-frequency noise, its ring ramp fed into the threshold, a third of the profile pulled
        /// to quarter steps for the ledges.
        /// </summary>
        public static float MarsMesa(float x, float z, MarsTerrainConfig terrain)
        {
            float ring = ShaderMath.SmoothStep(terrain.MesaInnerRadius, terrain.MesaInnerRadius + 140f, MathF.Sqrt(x * x + z * z));

            float shapeNoise = ShaderMath.Noise(new Vector2(x, z) * 0.0042f) * 0.7f
                + ShaderMath.Noise(new Vector2(x, z) * 0.0115f + new Vector2(3.7f)) * 0.3f;
            float rise = shapeNoise + (ring - 1f) * 0.5f;

            float profile = ShaderMath.SmoothStep(terrain.MesaThreshold - 0.10f, terrain.MesaThreshold + 0.03f, rise);
            float ledges = MathF.Floor(profile * 4f + 0.5f) / 4f;

            return terrain.MesaHeight * MathHelper.Lerp(profile, ledges, 0.3f);
        }

        /// <summary>
        /// Every crater of the Moon's top octave whose centre lies between <paramref name="minRadius"/> and
        /// <paramref name="maxRadius"/> of the arena, handed to <paramref name="visit"/>: <c>CraterLayer</c>'s
        /// own cell walk — the turned domain, the existence roll, the squared radius roll, the jitter held clear
        /// of the cell's edge by the crater's reach — with the cell turned back into the world.
        /// </summary>
        public static void MoonCraters(MoonTerrainConfig terrain, float minRadius, float maxRadius, Action<Crater> visit)
        {
            //The turned domain's cells that can hold a centre within maxRadius: the annulus's bounding square,
            //turned, is still inside a square of the same half-diagonal.
            int reach = (int)MathF.Ceiling(maxRadius * MathF.Sqrt(2f) / MOON_CRATER_PERIOD) + 1;

            for (int cy = -reach; cy <= reach; cy++)
            {
                for (int cx = -reach; cx <= reach; cx++)
                {
                    Vector2 rollA = Roll(cx + MOON_CRATER_SEED, cy + MOON_CRATER_SEED);
                    if (rollA.X > MOON_CRATER_CHANCE) continue;

                    Vector2 rollB = Roll(cx + MOON_CRATER_SEED + 47.9f, cy + MOON_CRATER_SEED + 47.9f);
                    Vector2 rollC = Roll(cx + MOON_CRATER_SEED + 91.7f, cy + MOON_CRATER_SEED + 91.7f);

                    float radius = MathHelper.Lerp(CRATER_MIN_RADIUS, CRATER_MAX_RADIUS, rollB.X * rollB.X);
                    float margin = radius * 1.6f;
                    Vector2 cell = new Vector2(cx, cy) + new Vector2(margin) + rollC * (1f - 2f * margin);

                    //Out of the turned cell and back into the world: TurnCrater's rotation undone (its transpose).
                    Vector2 turned = cell * MOON_CRATER_PERIOD;
                    Vector2 t = MOON_CRATER_TURN;
                    Vector2 world = new(turned.X * t.X + turned.Y * t.Y, -turned.X * t.Y + turned.Y * t.X);

                    float distance = world.Length();
                    if (distance < minRadius || distance > maxRadius) continue;

                    float ramp = ShaderMath.SmoothStep(terrain.ClearingRadius, terrain.ClearingRadius + terrain.ClearingTransition, distance);
                    float depth = MathHelper.Lerp(0.25f, 1f, rollB.Y * rollB.Y);

                    visit(new Crater(new Vector3(world.X, terrain.LevelY, world.Y), radius * MOON_CRATER_PERIOD,
                        terrain.CraterAmplitude * ramp * MOON_CRATER_WEIGHT * depth, rollB.Y));
                }
            }
        }

        /// <summary>
        /// Phobos's direction, placed as <c>Mars.fx</c> places it (<see cref="SceneRenderer"/>'s own
        /// elevation/azimuth convention, the one the shader's <c>PhobosDirection</c> is pushed with).
        /// </summary>
        public static Vector3 PhobosDirection(MarsMoonsConfig moons) =>
            SceneRenderer.DirectionFromElevationAzimuth(moons.PhobosElevation, moons.PhobosAzimuth);

        //MareBase, in both shaders: two octaves of gradient noise. Internal for TerrainMirror.Moon, the exact ground.
        internal static float MareBase(float x, float z)
        {
            Vector2 p = new(x, z);

            return ShaderMath.Noise(p * 0.011f) * 0.65f + ShaderMath.Noise(p * 0.031f + new Vector2(7.3f)) * 0.35f;
        }

        //NoiseHash22 * 0.5 + 0.5, the rolls' own remap.
        private static Vector2 Roll(float x, float y) => ShaderMath.Hash22(x, y) * 0.5f + new Vector2(0.5f);
    }
}
