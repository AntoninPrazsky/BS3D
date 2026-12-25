using Prazsky.Core.Render;
using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The bees at the flowers (#1340, <see cref="MeadowBees"/> and <c>Meadow/Bees.fxh</c>), with no device, by reading the
    /// source: that they live in the big flowers' own cells, visit only a flower that stands and sit on its head where the
    /// flowers draw it, that a flight starts and ends where the stays are and the nose turns only while it hovers, that the
    /// frustum's cull keeps every way one flies, and which tiers draw them. How they look and fly is the captures' and the
    /// owner's.
    /// </summary>
    public class MeadowBeesTests
    {
        private static readonly string Bees = Repository.WithoutComments(Repository.ShaderText("Meadow", "Bees.fxh"));
        private static readonly string Flowers = Repository.WithoutComments(Repository.ShaderText("Meadow", "Flowers.fxh"));

        private static double Constant(string name) => Repository.Constant(Bees, name);

        private static double Number(Match match, int group) => double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

        private static double SmoothStep(double a, double b, double x)
        {
            double t = Math.Clamp((x - a) / (b - a), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }

        /// <summary>
        /// The bees live in the big flowers' own cells (<c>FlowerSpacing</c>), laid as far as the flowers are
        /// (<see cref="MeadowFlowers.FAR"/>), and each is gone by then, measured to its own flower's root as the flowers
        /// measure theirs, so the cells laid hold every one that could show. Seen to fail with the shrink ending past the reach.
        /// </summary>
        [Fact]
        public void TheyLiveInTheFlowersOwnCells()
        {
            Assert.Equal(MeadowFlowers.FAR, MeadowBees.BEE_FAR);
            Assert.Contains("float2 home = BeeOrigin + offset;", Bees);
            Assert.Contains("MeadowFlower own = MeadowFlowerIn(home);", Bees);
            Assert.Contains("float2 ownRoot = (home + own.centre) * FlowerSpacing;", Bees);
            Assert.Contains("float range = distance(CameraPosition, float3(ownRoot.x, ownGround, ownRoot.y));", Bees);
            Match fade = Regex.Match(Bees, @"float size = \(1\.0 - smoothstep\(([\d.]+) \* BEE_FAR, ([\d.]+ \* )?BEE_FAR, range\)\)");
            Assert.True(fade.Success, "the bees' shrink is not the shape this test reads");
            double gone = fade.Groups[2].Success ? double.Parse(fade.Groups[2].Value.TrimEnd(' ', '*'), CultureInfo.InvariantCulture) : 1.0;
            Assert.True(gone <= 1.0, FormattableString.Invariant($"a bee is gone only at {gone} of the reach the cells are laid to"));

            string host = Repository.Code(Repository.CoreSource("MeadowBees.cs"));
            Assert.Contains("MeadowBlades.Offsets(spacing, BEE_FAR)", host);
            Assert.Contains("new Vector2(MathF.Floor(lens.X / _spacing), MathF.Floor(lens.Z / _spacing))", host);
            Assert.Contains("if (lens.Y - ground > BEE_FAR + MeadowBlades.Rise(1)) return;", host);
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Assert.Contains("new MeadowBees(_graphicsDevice, _meadowEffect, beesTechnique, _meadowConfig.Flowers.Spacing)", backdrop);
            Assert.Contains("new MeadowFlowers(_graphicsDevice, _meadowEffect, flowersTechnique, _meadowConfig.Flowers.Spacing)", backdrop);
        }

        /// <summary>
        /// A bee lives at a flower that stands and visits only flowers that stand: its own cell's flower is asked whether it is
        /// there and stands before anything is drawn, and each call tries three cells a step round its own and takes the first
        /// whose flower is there and stands, or its own, a step either way and none each a third of the time to within 2.5
        /// points. Seen to fail with a call taking a flower that is not there, and with four bits a step (6:5:5).
        /// </summary>
        [Fact]
        public void ABeeVisitsOnlyAFlowerThatStands()
        {
            Assert.Contains("if (own.present < 0.5) return output;", Bees);
            Assert.Contains("if (!MeadowFlowerStands(ownRoot, own.size * FlowerSpacing, ownGround)) return output;", Bees);
            Assert.Contains("float2 cell = home + floor(float2(HashBits(call, 10u * k, 5u), HashBits(call, 10u * k + 5u, 5u)) * 3.0) - 1.0;", Bees);

            //A step either way and none a third each, near enough: four bits leaned 6:5:5 towards -1, one call in eight
            //more (the review of 6524bd1e); and the three tries' bits within the hash's 32
            Match pick = Regex.Match(Bees, @"HashBits\(call, (\d+)u \* k, (\d+)u\)");
            Assert.True(pick.Success, "the call's cell pick was not found");
            int stride = int.Parse(pick.Groups[1].Value), bits = int.Parse(pick.Groups[2].Value);
            int[] steps = new int[3];
            for (int i = 0; i < 1 << bits; i++) steps[(int)Math.Floor(i / (double)(1 << bits) * 3.0)]++;
            foreach (int step in steps)
                Assert.True(Math.Abs(step / (double)(1 << bits) - 1.0 / 3.0) < 0.025,
                    $"a cell pick of {bits} bits takes the steps {steps[0]}:{steps[1]}:{steps[2]}");
            Assert.True(2 * stride + 2 * bits <= 32 && stride >= 2 * bits, $"three tries of {bits} bits a step at {stride} apart do not fit the hash's 32");
            Assert.Contains("bool stands = MeadowFlowerStands(at, flower.size * FlowerSpacing, unread);", Bees);
            Assert.Contains("float2 chosen = home;", Bees);
            Assert.Matches(@"if \(flower\.present > 0\.5 && stands && BeeRoams\(at\)\)\s*\{\s*chosen = cell;\s*break;\s*\}", Bees);
            Assert.Contains("MeadowFlower flower = MeadowFlowerIn(chosen);", Bees);
            Assert.Contains("root = (chosen + flower.centre) * FlowerSpacing;", Bees);
        }

        /// <summary>
        /// It sits on the head where the flowers draw it: the stem, the bend and the face are the flowers' own functions,
        /// stood as far and topped as the flowers' vertex shader tops a stem, and lying on the paint while the flowers are not
        /// drawn standing (<c>FlowerStand.x</c> 0, when the field paints them all), facing off the paint's slope as a lying head
        /// does. Seen to fail with the stand's first term left out, with the top a stem higher, and with the lying face level.
        /// </summary>
        [Fact]
        public void ItSitsOnTheHeadTheFlowersDraw()
        {
            //The flowers' own, as MeadowFlowersVS writes them
            Assert.Contains("float range = distance(CameraPosition, float3(root.x, ground, root.y));", Flowers);
            Assert.Contains("float stand = 1.0 - smoothstep(FlowerStand.y, FlowerStand.z, range);", Flowers);
            Assert.Contains("float stem = FlowerStemLength(flower, root, reach);", Flowers);
            Assert.Contains("float3 bend = FlowerBend(flower, root, stem, range, lean, sunward);", Flowers);
            Assert.Contains("float3 base = float3(root.x, ground - BLADE_SINK, root.y);", Flowers);
            Assert.Contains("float height = (stem + BLADE_SINK) * stand;", Flowers);
            Assert.Contains("float3 top = base + float3(0.0, height, 0.0) + bend * stand;", Flowers);
            Assert.Contains("float3 up = FlowerFace(bend, stem, sunward, lean);", Flowers);
            Assert.Contains("float2 slope = FlowerGroundSlope(root);", Flowers);
            Assert.Contains("float3 lying = float3(root.x + offset.x, ground + dot(slope, offset) + FLOWER_LIFT, root.y + offset.y);", Flowers);
            Assert.Contains("float3 lyingNormal = normalize(float3(-slope.x, 1.0, -slope.y));", Flowers);

            //The bee's, the same
            Assert.Contains("float range = distance(CameraPosition, float3(root.x, ground, root.y));", Bees);
            Assert.Contains("stand = FlowerStand.x * (1.0 - smoothstep(FlowerStand.y, FlowerStand.z, range));", Bees);
            Assert.Contains("float stem = FlowerStemLength(flower, root, reach);", Bees);
            Assert.Contains("float3 bend = FlowerBend(flower, root, stem, range, lean, sunward);", Bees);
            Assert.Contains("float3 top = float3(root.x, ground - BLADE_SINK + (stem + BLADE_SINK) * stand, root.y) + bend * stand;", Bees);
            Assert.Contains("float3 lying = float3(root.x, ground + FLOWER_LIFT, root.y);", Bees);
            //Lying, it faces off the paint's slope, so its crawl round the middle stays on the paint (the review of 6524bd1e:
            //level, it sank in on one side of its circle and stood off on the other)
            Assert.Contains("float2 slope = FlowerGroundSlope(root);", Bees);
            Assert.Contains("face = normalize(lerp(normalize(float3(-slope.x, 1.0, -slope.y)), FlowerFace(bend, stem, sunward, lean), stand));", Bees);
            Assert.Contains("return lerp(lying, top, stand);", Bees);
            //It crawls on the head's own cupped face, as far out as BEE_CRAWL of its reach
            Assert.Contains("float rise = FlowerProfile(flower.species, reach, BEE_CRAWL, unused) * stand;", Bees);
            Assert.Contains("return head + outward * (BEE_CRAWL * reach) + face * (rise + radius);", Bees);
            Assert.True(Constant("BEE_CRAWL") > 0.0 && Constant("BEE_CRAWL") < 1.0, "a bee crawls off its head");
        }

        /// <summary>
        /// A flight starts where its stay ends and ends where the next starts: a stay hovers BEE_OVER over its head at both
        /// ends (the lift is whole there and nothing in the middle, which the shortest stay leaves room for), the flight leaves
        /// from over this call's flower at the stay's end and comes to over the next call's at its start, and its arc and weave
        /// are nothing at both ends. No call's salt is one of the bee's own rolls. Held by the source lines that build the path
        /// and by the lift worked out at a stay's ends and middle: no position is evaluated. Seen to fail with a hover longer
        /// than half the shortest stay, with the flight's end not lifted over its head, and with the call salted at visit + 1.
        /// </summary>
        [Fact]
        public void AFlightStartsAndEndsWhereTheStaysAre()
        {
            Assert.Contains("float stay = BEE_STAY * (1.0 + 0.8 * HashBits(seed2, 0u, 6u));", Bees);
            Assert.Contains("float period = stay + BEE_FLIGHT;", Bees);
            Assert.Contains("float visit = floor(clock / period);", Bees);
            Assert.Contains("float into = clock - visit * period;", Bees);
            Assert.Contains("return max(1.0 - smoothstep(0.0, BEE_HOVER, into), smoothstep(stay - BEE_HOVER, stay, into));", Bees);
            Assert.Contains("centre = landed + face * (BEE_OVER * lift);", Bees);

            double hover = Constant("BEE_HOVER"), shortest = Constant("BEE_STAY");
            double Lift(double into, double stay) => Math.Max(1.0 - SmoothStep(0.0, hover, into), SmoothStep(stay - hover, stay, into));
            foreach (double stay in new[] { shortest, shortest * 1.8 })
            {
                Assert.True(Lift(0.0, stay) == 1.0 && Lift(stay, stay) == 1.0, "a stay does not hover at both ends");
                Assert.True(Lift(0.5 * stay, stay) == 0.0, FormattableString.Invariant(
                    $"a stay of {stay} s is still lifted at its middle, by hovers of {hover} s"));
            }

            //The flight: from this call's flower at the stay's end to the next call's at its start, both lifted whole
            Assert.Contains("MeadowFlower flowerA = BeeVisit(home, seed, visit, rootA, reachA, groundA, callA);", Bees);
            Assert.Contains("float3 landed = BeeOnFlower(flowerA, rootA, reachA, groundA, callA, min(into, stay), radius, tangent, face);", Bees);
            Assert.Contains("float3 to = BeeOnFlower(flowerB, rootB, reachB, groundB, callB, 0.0, radius, unread, faceB);", Bees);
            Assert.Contains("float3 from = landed + face * BEE_OVER;", Bees);
            Assert.Contains("to += faceB * BEE_OVER;", Bees);
            Assert.Contains("float s = (into - stay) / BEE_FLIGHT;", Bees);
            Assert.Contains("centre = lerp(from, to, smoothstep(0.0, 1.0, s)) + float3(0.0, BEE_ARC * span * sin(3.14159265 * s), 0.0)", Bees);
            Assert.Contains("+ aside * (BEE_WEAVE * span * sin(6.2831853 * s));", Bees);
            //A call's roll is the call's alone, so the stay that follows a flight crawls from where the flight came down; and no
            //call's salt is one of the bee's own rolls on its seed, the call before the first (visit -1) included (the review
            //of 6524bd1e: visit 1 read seed2, its stay and its clock)
            Match salt = Regex.Match(Bees, @"call = HashSalt\(seed, HASH_SALT\(visit \+ (\d+)\.0\)\);");
            Assert.True(salt.Success, "the call's salt was not found");
            int lowestCall = int.Parse(salt.Groups[1].Value) - 1;
            foreach (Match own in Regex.Matches(Bees, @"HashSalt\(seed, (\d+)u\)"))
                Assert.True(int.Parse(own.Groups[1].Value) < lowestCall,
                    $"the bee's own roll {own.Value} is the salt of a call (from {lowestCall} up)");
            Assert.NotEmpty(Regex.Matches(Bees, @"HashSalt\(seed, (\d+)u\)"));
        }

        /// <summary>
        /// The nose turns only while it hovers: coming in it turns from the way it flew in (from the call before's flower) to
        /// its crawl, going out from its crawl to the way it will fly (to the next call's flower), each the shorter way round
        /// and over the hover, and in flight it points along the way. Between the hovers it follows its crawl, so the switch
        /// from coming in to going out at the stay's middle is not seen. Its body stands up from its head's face to the level
        /// as it lifts. Held by the source lines that turn it: no yaw is evaluated. Seen to fail with the turn in by the way out,
        /// and with the turn not the shorter way round.
        /// </summary>
        [Fact]
        public void TheNoseTurnsOnlyInItsHovers()
        {
            Assert.Contains("bool leaving = into > 0.5 * stay;", Bees);
            Assert.Contains("MeadowFlower flowerB = BeeVisit(home, seed, leaving ? visit + 1.0 : visit - 1.0, rootB, reachB, groundB, callB);", Bees);
            Assert.Contains("float2 way = leaving ? rootB - rootA : rootA - rootB;", Bees);
            Assert.Contains("float flown = BeeCourse(way);", Bees);
            //A call may be the flower it is on: a way of nothing but rounding has no angle of its own to turn onto
            Assert.Contains("return dot(way, way) > 1e-4 ? atan2(way.y, way.x) : 0.0;", Bees);
            Assert.Contains("float turned = leaving ? smoothstep(stay - BEE_HOVER, stay, into) : 1.0 - smoothstep(0.0, BEE_HOVER, into);", Bees);
            Assert.Contains("float yaw = BeeTurn(crawl, flown, turned);", Bees);
            Assert.Contains("by -= 6.2831853 * round(by / 6.2831853);", Bees);
            Assert.Contains("float3 airborne = heading * cos(BEE_PITCH) + float3(0.0, sin(BEE_PITCH), 0.0);", Bees);
            Assert.Contains("axis = normalize(lerp(tangent, airborne, lift));", Bees);
            Assert.Contains("up = normalize(lerp(face, float3(0.0, 1.0, 0.0), lift));", Bees);

            //In flight, the way it flies, as the hovers end and start
            Assert.Contains("float2 way = rootB - rootA;", Bees);
            Assert.Contains("float yaw = BeeCourse(way);", Bees);
            Assert.Contains("axis = heading * cos(BEE_PITCH) + float3(0.0, sin(BEE_PITCH), 0.0);", Bees);
            Assert.Contains("up = float3(0.0, 1.0, 0.0);", Bees);

            //Nothing turned either side of the stay's middle, where coming in hands over to going out
            double hover = Constant("BEE_HOVER"), stay = Constant("BEE_STAY");
            double comingIn = 1.0 - SmoothStep(0.0, hover, 0.5 * stay), goingOut = SmoothStep(stay - hover, stay, 0.5 * stay);
            Assert.True(comingIn == 0.0 && goingOut == 0.0, FormattableString.Invariant(
                $"at the stay's middle the turn in is {comingIn} done and the turn out {goingOut}"));
        }

        /// <summary>
        /// The frustum's cull keeps every way a bee flies: every flower it visits stands in its own cell or one beside it, so
        /// within two cells' diagonal of its own flower, and a way between two of them is at most three cells' diagonal long,
        /// off which it arcs and weaves BEE_ARC and BEE_WEAVE of the way. Seen to fail with the reach a cell short.
        /// </summary>
        [Fact]
        public void TheCullKeepsEveryWayItFlies()
        {
            Match extent = Regex.Match(Bees, @"float extent = \(([\d.]+) \+ \(BEE_ARC \+ BEE_WEAVE\) \* ([\d.]+)\) \* FlowerSpacing \+ ([\d.]+);");
            Assert.True(extent.Success, "the bees' cull is not the shape this test reads");
            Assert.True(Number(extent, 1) >= 2.0 * Math.Sqrt(2.0), FormattableString.Invariant(
                $"the cull reaches {Number(extent, 1)} cells round its own flower, a visited one may be {2.0 * Math.Sqrt(2.0):0.000} away"));
            Assert.True(Number(extent, 2) >= 3.0 * Math.Sqrt(2.0), FormattableString.Invariant(
                $"the cull takes a way of {Number(extent, 2)} cells, the longest is {3.0 * Math.Sqrt(2.0):0.000}"));
            //Over the way: the tallest stem (FLOWER_STEM times the poppy's share 1.2, the longest roll 1.3 and the tallest grass
            //1.5, FlowerStemLength), and it hovers BEE_OVER over its head
            double tallest = Repository.Constant(Flowers, "FLOWER_STEM") * 1.2 * 1.3 * 1.5;
            Assert.Contains("float tall = 0.5 + saturate(", Flowers);
            Assert.Contains("(0.85 + 0.45 * HashBits(seed3, 0u, 8u)) * tall", Flowers);
            Assert.True(Number(extent, 3) >= tallest + Constant("BEE_OVER"), FormattableString.Invariant(
                $"the cull's margin {Number(extent, 3)} is under the tallest stem {tallest:0.00} and the hover"));
            Assert.Contains("float4 rough = mul(mul(float4(ownRoot.x, ownGround + 0.5, ownRoot.y, 1.0), View), Projection);", Bees);
        }

        /// <summary>
        /// Landed, its wings lie folded back over it; in the air they are a blur fanned out to its sides, and they open as it
        /// lifts. Seen to fail with the beat left open on the flower.
        /// </summary>
        [Fact]
        public void ItsWingsFoldWhenItLands()
        {
            Assert.Contains("float beat = saturate(lift * 4.0);", Bees);
            Assert.Contains("worldPosition = lerp(lying, fanned, beat);", Bees);
            Assert.Contains("float cover = lerp(0.45 * inLeaf, blur * inFan, step(0.5, beat));", Bees);
        }

        /// <summary>
        /// The bees are drawn on the tiers that have insects (#1421, <see cref="MeadowInsects.ModelFor"/>, which
        /// <c>MeadowInsectsTests</c> hold), drawn under that gate and
        /// disposed with the backdrop. Seen to
        /// fail with that gate taken out.
        /// </summary>
        [Fact]
        public void OnlyTheTiersWithInsectsDrawTheBees()
        {
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Match gate = Regex.Match(backdrop, @"private bool DrawsBees =>([^;]+);");
            Assert.True(gate.Success, "MeadowBackdrop has no DrawsBees");
            foreach (string term in new[] { "_bees != null", "InsectModel != MeadowInsectModel.None", "MeadowLayer.Bees" })
                Assert.Contains(term, gate.Groups[1].Value);
            Assert.Contains("bees = DrawsBees;", backdrop);
            Assert.Contains("if (bees) _bees.Draw(_graphicsDevice, lens, ground);", backdrop);
            Assert.Contains("_bees?.Dispose();", backdrop);
            Assert.True((MeadowLayer.All & MeadowLayer.Bees) != 0, "MeadowLayer.All leaves the bees out");
        }
    }
}
