using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.Core.Render;

namespace Prazsky.BS3D
{
    /// <summary>
    /// One frame's ball collection: the only way to put an instance into a <see cref="BallRenderSet"/>'s
    /// buckets, and obtainable only from <see cref="BallRenderSet.BeginFrame"/>, which empties them first. That
    /// is the whole of its design — a caller cannot add without having reset, and cannot reset twice without
    /// being told (see the remarks there on the double advance).
    /// <para>
    /// A <c>readonly ref struct</c>, so it allocates nothing, cannot be stashed in a field and cannot outlive
    /// the frame it belongs to: a frame kept from last time would bucket this frame's balls against last
    /// frame's camera. Pass it along as <c>in</c> where a collection spans several methods — the Testbed's and
    /// the Game's magazine passes do — rather than reopening a frame.
    /// </para>
    /// </summary>
    public readonly ref struct BallDrawFrame
    {
        private readonly BallRenderSet _set;

        //Read once per frame rather than per ball: the LOD pick is the only thing that wants it, and it wants
        //it 3000 times on the stress map.
        private readonly Vector3 _eye;

        internal BallDrawFrame(BallRenderSet set, Vector3 eye)
        {
            _set = set;
            _eye = eye;
        }

        /// <summary>
        /// Buckets one ball whose world matrix the caller already holds — the loaded queue, whose placement
        /// comes off <see cref="BorePose.SlotWorld"/> and carries the barrel's own basis.
        /// <para>
        /// A colour outside the known types is dropped in silence, which is deliberate and is the check every
        /// collector in this project has always made: a zero <see cref="BallType"/> is not a colour (the enum
        /// starts at 1, and an empty map cell is a null ball rather than a type 0), and there is nothing useful
        /// to draw for one.
        /// </para>
        /// </summary>
        /// <param name="position">Where the ball is, for the LOD pick. The matrix carries it too, but reading a
        /// translation back out of a matrix to measure a distance is the sort of thing that goes wrong once
        /// somebody scales one.</param>
        /// <param name="dissolve">Zero for everything not mid-transition — see
        /// <see cref="ModelInstance.Dissolve"/>.</param>
        /// <param name="ripple">Zero for everything not flaring — see <see cref="ModelInstance.Ripple"/>.</param>
        /// <param name="still">True for a ball that must <b>not breathe</b> — the rounds loaded in the cannon
        /// (#252). It cannot be a value on the instance: the pulse is a per-renderer uniform, so this routes the
        /// ball into its own bucket plane and a draw of its own. Everything else leaves it alone.</param>
        /// <param name="kind">What the ball is beside its colour (#323). A <see cref="BallKind.Rock"/> goes into
        /// the rock region and is drawn as stone; see <see cref="Route"/>.</param>
        /// <param name="shutterWorld">Where this ball stood when the motion blur's shutter opened (#402), for a ball
        /// that moves with something else — the rounds in the barrel, which travel with the gun. Left at its default
        /// (an all-zero matrix, never a pose) the ball is kept out of the motion record altogether, which is what
        /// the landing ghost wants: it is a preview, not a thing that moves.</param>
        /// <param name="seed">Which ball this is, for a look rolled per ball (#1382): see <see cref="ModelInstance.Seed"/>.
        /// A round passes <c>Magazine.Serial</c>; zero for a ball drawn once on its own.</param>
        public void Add(BallType type, Vector3 position, in Matrix world, Vector4 occlusion, float dissolve = 0f,
            float ripple = 0f, bool still = false, BallKind kind = BallKind.Normal, in Matrix shutterWorld = default,
            float seed = 0f)
        {
            int typeIndex = (int)type - 1;
            if (typeIndex < 0 || typeIndex >= BallRenderSet.TYPE_COUNT) return;

            if (_set.RecordMotion && shutterWorld.M44 != 0f) _set.RecordRound(world, shutterWorld);

            Route(kind, typeIndex, _set.LodFor(Vector3.DistanceSquared(position, _eye)),
                new ModelInstance(world, occlusion, dissolve, ripple, seed), still, 0f);
        }

        /// <summary>
        /// Which bucket region a ball belongs in, by its kind — the one place that knows, so the two entry
        /// points above cannot disagree about it.
        /// <para>
        /// It is a switch on the kind and not a property of it, deliberately: what a kind is <i>drawn</i> as is
        /// a rendering decision and belongs on this side of the wall, next to the regions it selects between.
        /// Every special ball type of #256 that gets a look of its own arrives here as one more case.
        /// </para>
        /// </summary>
        private void Route(BallKind kind, int typeIndex, int lod, in ModelInstance instance, bool still,
            float colourFade, float deadWeight = 0f, float thawFade = 0f, float infectFade = 0f,
            float lockFade = 0f, int lockFromIndex = -1)
        {
            switch (kind)
            {
                case BallKind.Rock:
                    //Colourless and never loaded in the cannon, so neither the type nor the still plane
                    //reaches it. See BallRenderSet.DrawRocks.
                    //
                    //Unless an infection tick has just made it one (#331), in which case it is mid-crossing and
                    //is BOTH: the stone coming in at -d while the sick ball it was goes out at +d. This is the
                    //ONE case in this switch where a kind is drawn out of two regions, and it is the hardening
                    //half of the infection — the half the player pays for, so it is the half that must be seen
                    //to happen rather than appearing between two frames.
                    if (infectFade > 0f)
                    {
                        _set.StoreRock(lod, instance.WithDissolve(-infectFade));
                        _set.StoreInfectious(typeIndex, lod, instance.WithDissolve(infectFade));
                        break;
                    }

                    _set.StoreRock(lod, instance);
                    break;

                case BallKind.Infectious:
                    //The second kind that keeps its colour (#331), and the second colour PLANE with it: a sick
                    //ball can be matched and shot out, so which colour it is, is the shot that kills it.
                    //Mid-crossing it is the ordinary ball it was going out at +d under the slime coming in.
                    if (infectFade > 0f)
                    {
                        _set.StoreInfectious(typeIndex, lod, instance.WithDissolve(-infectFade));
                        _set.Store(typeIndex, lod, instance.WithDissolve(infectFade), still);
                        break;
                    }

                    _set.StoreInfectious(typeIndex, lod, instance);
                    break;

                case BallKind.Gravity:
                    //The third kind that keeps its colour (#332), and the third colour plane with it: a well
                    //can be matched and shot out, so which colour it is, is the shot that removes it. It has
                    //no crossing of its own — nothing turns a ball into a well or a well into anything else;
                    //it is placed by a level and it leaves by being matched, like an ordinary ball.
                    _set.StoreGravity(typeIndex, lod, instance);
                    break;

                case BallKind.Heavy:
                    //The fourth kind that keeps its colour (#333), and the fourth colour plane with it, on the
                    //well's argument exactly: a heavy ball is matchable, so shooting it out is the counterplay
                    //to its weight and the colour is how the player takes it. It has no crossing of its own
                    //either — a level places it, and the only thing that happens to it is being matched.
                    _set.StoreHeavy(typeIndex, lod, instance);
                    break;

                case BallKind.Transparent:
                    //Clear glass, and no colour reaches it either — it has none yet, which is the kind (#325).
                    _set.StoreHollow(lod, instance);
                    break;

                case BallKind.Bomb:
                    //Colourless a third time (#326), and never loaded in the cannon: what a bomb says it says
                    //with its own beat, which is a set of renderer uniforms. See BallRenderSet.DrawBombs.
                    _set.StoreBomb(lod, instance);
                    break;

                case BallKind.Zap:
                    //Colourless a fourth time (#327), never loaded in the cannon, and read by a motion that is
                    //a set of renderer uniforms — the bomb's case in every respect but the technique. See
                    //BallRenderSet.DrawZaps.
                    _set.StoreZap(lod, instance);
                    break;

                case BallKind.Acid:
                    //Colourless a fifth time (#328), never loaded in the cannon, and read by a figure that is a
                    //technique plus renderer uniforms — the bomb's and the zap's case in every respect but what
                    //the figure says. See BallRenderSet.DrawAcids.
                    _set.StoreAcid(lod, instance);
                    break;

                case BallKind.Frozen:
                    //And the first special that is NOT colourless (#329): the colour is what a block of ice is
                    //saying, so this one case takes the ball's typeIndex where the five above throw it away.
                    //Never loaded in the cannon — a level places ice, the gun never fires it — so no still
                    //twin, which is why the plane is addressed without the `still` flag.
                    _set.StoreFrozen(typeIndex, lod, instance);
                    break;

                case BallKind.Buckshot:
                    //A clump of pellets (#257): colourless and never loaded, the rock's case, drawn as many small
                    //instances rather than one. See BallRenderSet.StoreBuckshot.
                    //`still` is what the collector hands a RELEASED ball (it does not breathe), and a released clump
                    //is pouring: its pellets loosen as it falls
                    _set.StoreBuckshot(lod, instance, loose: still);
                    break;

                case BallKind.Cutter:
                    //The Cut's round (#213, a look of its own since #766): shot-only like the wildcard, colourless, a steel
                    //ball with a saw blade through it. `still` rides along for the wildcard's reason: a loaded cutter's blade
                    //idles and a fired one's runs. See BallRenderSet.DrawCutters. Never stored in the cluster
                    //(BallKinds.InCluster).
                    _set.StoreCutter(lod, instance, still);
                    break;

                case BallKind.Wildcard:
                    //The first kind that is the OPPOSITE of the four above (#330): it is nothing BUT colour —
                    //two of them at once — and it is the only kind that is ever loaded in the cannon AND carries a colour (the Cutter of #213 is loaded too, and colourless). So it
                    //takes neither a region of its own nor this ball's typeIndex, which for a wildcard says
                    //only which colour it happens to be showing; the crossing is the game's, set once a frame.
                    //`still` rides along because a wildcard IS most often a loaded round, and a loaded round does
                    //not breathe. Since #632 it is one instance in a region and technique of its own (a marble of
                    //the two colours), not two dithered halves - see DrawWildcards.
                    _set.StoreWildcardCrossing(lod, instance, still);
                    break;

                default:
                    //An ordinary ball, and nearly always only that. Mid-crossing (#325) it is BOTH: the ball is
                    //logically its new colour already, so it goes into that colour's bucket, and a ghost of the
                    //glass it was goes into the hollow region — the two carrying OPPOSITE SIGNS of the dissolve,
                    //which is what makes them one cross-fade rather than two half-drawn balls.
                    //
                    //The signs are the whole trick and they are already in the shader's contract: +d keeps the
                    //pixels where the dither noise EXCEEDS d, -d keeps exactly the others, so at any d the two
                    //draws partition the ball's pixels between them with no overlap, no gap and no transparency
                    //sorting. It is the magazine's transmute cross-fade (the one thing the channel was built
                    //for), pointed at a ball in the cluster instead of one in the bore — and a cluster ball's
                    //dissolve is otherwise always zero, so the channel is free to carry it.
                    if (colourFade > 0f)
                    {
                        _set.Store(typeIndex, lod, instance.WithDissolve(-colourFade), still);
                        _set.StoreHollow(lod, instance.WithDissolve(colourFade));
                        break;
                    }

                    //And a THAW is the same crossing pointed at a third second bucket (#329): the ball's own
                    //colour coming in at -d while the block of ice it was sealed in goes out at +d, so ice
                    //breaks over a third of a second instead of between two frames. It is why the thaw needed
                    //a timer of its own rather than a second use of the glass's — the sign arithmetic is
                    //identical, but WHICH bucket the crossing draws out of is not something a number of
                    //seconds can carry. The two cannot collide: a ball is one kind or the other, never both.
                    if (thawFade > 0f)
                    {
                        _set.Store(typeIndex, lod, instance.WithDissolve(-thawFade), still);
                        _set.StoreFrozen(typeIndex, lod, instance.WithDissolve(thawFade));
                        break;
                    }

                    //And a LOCK-IN is the same crossing with both ends in the ORDINARY colour planes (#437):
                    //the colour a wildcard was wearing when it landed going out at +d while the colour it
                    //resolved to comes in at -d, so the instant it stops being a wildcard is a thing that
                    //happens rather than a cycle that stopped between two frames. It is the first crossing
                    //here whose second bucket is not a region but another COLOUR, which is why it is the only
                    //one that needs an index passed in beside the fade - see PhysicsBall.LockFromType.
                    //
                    //A wildcard that kept the colour it was showing never arms it, so lockFromIndex is always
                    //a different colour from typeIndex here; the guard below is for a caller that has not
                    //been told, not for that case.
                    //
                    //It cannot collide with the two above: a ball that has just locked was a wildcard, and a
                    //wildcard is neither glass nor ice, so neither of those crossings can be running on it.
                    if (lockFade > 0f && lockFromIndex >= 0 && lockFromIndex < BallRenderSet.TYPE_COUNT)
                    {
                        _set.Store(typeIndex, lod, instance.WithDissolve(-lockFade), still);
                        _set.Store(lockFromIndex, lod, instance.WithDissolve(lockFade), still);
                        break;
                    }

                    //And DEAD WEIGHT is not a crossing at all since #620: the ball stays in its OWN colour's
                    //bucket, in its level's own material, with the dither dissolve turned up to DEAD_DISSOLVE as
                    //its mark eases in — a ball with pixels missing, the landing ghost's language, where #342
                    //drew a second ash ball into the pixels this one lost and #412 a see-through shell over it.
                    //Both of those needed a second bucket and a second draw; this needs one number on the
                    //instance. It cannot collide with the crossings above — they run while a ball is still
                    //lattice or has just landed, and this only ever runs on a ball already released — and the
                    //order here says which wins if a future rule ever puts them on the same frame.
                    //
                    //A released ball's LAST dissolve (#1191) arrives on the instance (AddOriented's vanish) and is
                    //carried on from the mark (BallRenderSet.ReleasedDissolve), so the going starts where the mark
                    //stands and spends its whole length on the pixels the mark left. A ball that never wore the mark
                    //goes out on the instance's dissolve below, as every special kind does in its own region above.
                    if (deadWeight > 0f)
                    {
                        _set.Store(typeIndex, lod,
                            instance.WithDissolve(BallRenderSet.ReleasedDissolve(deadWeight, instance.Dissolve)), still);
                        break;
                    }

                    _set.Store(typeIndex, lod, instance, still);
                    break;
            }
        }

        /// <summary>
        /// Buckets one ball from its position and its turn — a body's pose, which is the case that matters:
        /// this is the call the hanging cluster, the shots and the falling balls all come through, up to 3000
        /// times a frame.
        /// <para>
        /// The balls <i>turn</i>, which is what makes the beach-ball pattern readable, so the world matrix has
        /// to carry the orientation. <b>The translation is written into the matrix's fourth row rather than
        /// multiplied in</b>: <c>R × CreateTranslation(p)</c> is <i>exactly</i> <c>R</c> with that row set,
        /// because a rotation's fourth row is <c>(0,0,0,1)</c> — bit-exact, not an approximation — and a full
        /// 4×4 multiply here was the hottest needless work in the frame (BestPractices.md §6, measured on this
        /// very loop). It is done here, once, so no caller has to know the trick or be trusted to remember it.
        /// </para>
        /// </summary>
        /// <param name="colourFade">How far a freshly coloured transparent ball is through its crossing, 0 for
        /// every other ball there has ever been (#325) — see <see cref="Route"/> for what the two ends of it
        /// are drawn as.</param>
        /// <param name="lockFade">How far a freshly landed wildcard is through its crossing into the colour it
        /// locked into, 0 for every other ball (#437).</param>
        /// <param name="lockFrom">The colour that crossing comes OUT of — the one the wildcard was wearing when
        /// it landed. Read only while <paramref name="lockFade"/> is above zero.</param>
        /// <param name="still">True for a ball that must <b>not breathe</b> — a RELEASED one since #473, on
        /// the rule #252 stated one place over for the rounds in the magazine: the heartbeat is what says a
        /// ball is part of the hanging map, so a ball that has left it must not keep the beat. It cannot be a
        /// value on the instance — the pulse is a per-renderer uniform — so it routes the ball into the still
        /// plane and a draw of its own.</param>
        /// <param name="vanish">How far a released ball is through its last dissolve before it is retired (#1191), 0 for
        /// every other ball: the instance's own dissolve, so every kind's region dithers it away, and an ordinary ball
        /// wearing the dead weight's mark carries it on from the mark (see <see cref="Route"/>). The crossings above it
        /// write their own signed dissolve and would hide it, but they run on a ball in the lattice or just landed and
        /// last under half a second, and a ball starts to go seconds after its release.</param>
        /// <param name="squashAxis">The way into the cluster from a landed shot's cell, a unit vector, read only while
        /// <paramref name="squash"/> is not zero (#1007).</param>
        /// <param name="squash">How much longer than round a landed shot is drawn along <paramref name="squashAxis"/> as it
        /// arrives, as a fraction of its diameter: below zero squashed, above it stretched on the rebound, 0 for every other
        /// ball (<c>BallArrival.Squash</c>). Its width across follows from it, <see cref="AcrossFor"/>.</param>
        public void AddOriented(BallType type, Vector3 position, in Quaternion orientation, Vector4 occlusion,
            float ripple = 0f, BallKind kind = BallKind.Normal, float colourFade = 0f, float deadWeight = 0f,
            float thawFade = 0f, float infectFade = 0f, bool still = false, float lockFade = 0f,
            BallType lockFrom = default, Vector3 stretch = default, Vector3 shutterTravel = default,
            Vector3 shutterTurn = default, float vanish = 0f, Vector3 squashAxis = default, float squash = 0f,
            float seed = 0f)
        {
            int typeIndex = (int)type - 1;
            if (typeIndex < 0 || typeIndex >= BallRenderSet.TYPE_COUNT) return;

            Matrix world = Matrix.CreateFromQuaternion(orientation);

            //MOTION STRETCH (#402): the ball is drawn longer along the way it is going. `stretch` is that
            //direction scaled by how much longer - zero, which is every ball that is not a shot in flight,
            //costs one length test and nothing else.
            //
            //⚠ It is applied in WORLD space and therefore AFTER the ball's own turn, which is what makes it
            //an outer product rather than a scale matrix: a ball spins as it flies, and a scale composed into
            //its local frame would swing the smear round with the pattern instead of holding it along the
            //trajectory. S = I + k*n*n^T stretches by (1 + k) along n and leaves every direction across it
            //alone, and world3x3 = S * R is nine multiply-adds on a handful of balls a frame.
            float extra = stretch.Length();
            if (extra > 0f)
            {
                Vector3 n = stretch / extra;
                StretchAlong(ref world, n, extra);
            }

            //THE ARRIVAL'S SQUASH (#1007): a shot that has just landed is drawn shorter into the cluster it joined and
            //wider across it, then longer and thinner on the rebound, its volume kept. In world space after the turn, for
            //the stretch's reason above, and never on the same ball as the stretch: that one is a shot still in flight.
            if (squash != 0f)
            {
                float along = 1f + squash;
                SquashAlong(ref world, squashAxis, along, AcrossFor(along));
            }

            world.M41 = position.X;
            world.M42 = position.Y;
            world.M43 = position.Z;

            if (_set.RecordMotion) RecordMotion(world, shutterTravel, shutterTurn);

            Route(kind, typeIndex, _set.LodFor(Vector3.DistanceSquared(position, _eye)),
                new ModelInstance(world, occlusion, vanish, ripple, seed), still, colourFade, deadWeight, thawFade,
                infectFade, lockFade, (int)lockFrom - 1);
        }

        /// <summary>
        /// Puts one body-posed ball into the motion record (#402): its pose now, and the pose a shutter earlier
        /// wound back off the body's own motion over it — <paramref name="travel"/> the distance it covered and
        /// <paramref name="turn"/> the axis-times-angle it turned. Each row of the rotation is a turned basis vector,
        /// whose rate of change under a spin <c>w</c> is <c>w x row</c>, so the earlier rows are the rows less that;
        /// first order, which is all a thirtieth of a second of a ball's spin needs.
        /// </summary>
        private void RecordMotion(in Matrix world, Vector3 travel, Vector3 turn)
        {
            Matrix shutter = world;

            if (turn != Vector3.Zero)
            {
                Vector3 r1 = new(world.M11, world.M12, world.M13);
                Vector3 r2 = new(world.M21, world.M22, world.M23);
                Vector3 r3 = new(world.M31, world.M32, world.M33);

                Vector3 d1 = Vector3.Cross(turn, r1), d2 = Vector3.Cross(turn, r2), d3 = Vector3.Cross(turn, r3);

                shutter.M11 -= d1.X; shutter.M12 -= d1.Y; shutter.M13 -= d1.Z;
                shutter.M21 -= d2.X; shutter.M22 -= d2.Y; shutter.M23 -= d2.Z;
                shutter.M31 -= d3.X; shutter.M32 -= d3.Y; shutter.M33 -= d3.Z;
            }

            shutter.M41 -= travel.X;
            shutter.M42 -= travel.Y;
            shutter.M43 -= travel.Z;

            //A spin counts by how far the ball's surface moves, which is the turn's angle times the radius
            float threshold = BallRenderSet.MOTION_THRESHOLD;
            bool moving = travel.LengthSquared() > threshold * threshold
                || turn.LengthSquared() * BallRenderSet.BALL_RADIUS * BallRenderSet.BALL_RADIUS > threshold * threshold;

            _set.RecordBall(world, shutter, moving);
        }

        /// <summary>
        /// Post-multiplies <paramref name="world"/>'s rotation by the world-space stretch <c>I + k n n^T</c> —
        /// longer by <c>1 + k</c> along <paramref name="n"/>, untouched across it. Written out rather than
        /// built as a <see cref="Matrix"/> and multiplied, because this is a per-ball path and the general
        /// multiply is 27 products where this is 9 (BestPractices.md's own rule about the translation, one
        /// step further along the same loop).
        /// </summary>
        private static void StretchAlong(ref Matrix world, in Vector3 n, float k)
        {
            //Row r of (S * R) is row r of R plus n scaled by k times (row r of R . n)
            float d1 = world.M11 * n.X + world.M12 * n.Y + world.M13 * n.Z;
            float d2 = world.M21 * n.X + world.M22 * n.Y + world.M23 * n.Z;
            float d3 = world.M31 * n.X + world.M32 * n.Y + world.M33 * n.Z;

            world.M11 += k * d1 * n.X; world.M12 += k * d1 * n.Y; world.M13 += k * d1 * n.Z;
            world.M21 += k * d2 * n.X; world.M22 += k * d2 * n.Y; world.M23 += k * d2 * n.Z;
            world.M31 += k * d3 * n.X; world.M32 += k * d3 * n.Y; world.M33 += k * d3 * n.Z;
        }

        /// <summary>
        /// A squashed ball's width across its axis for a length <paramref name="along"/> along it, both as factors of its
        /// diameter (#1007): what keeps the drawn ball's volume, <c>along × across² = 1</c>, so a ball squashed against what
        /// it struck bulges and one lengthened on the rebound thins, instead of the ball shrinking and growing.
        /// </summary>
        public static float AcrossFor(float along) => 1f / System.MathF.Sqrt(along);

        /// <summary>
        /// Post-multiplies <paramref name="world"/>'s rotation by the world-space squash <c>across·I + (along − across) n nᵀ</c>
        /// (#1007): <paramref name="along"/> times as long along <paramref name="n"/> and <paramref name="across"/> times as
        /// wide across it. <see cref="StretchAlong"/> written out the same way, with the width scaled too.
        /// </summary>
        private static void SquashAlong(ref Matrix world, in Vector3 n, float along, float across)
        {
            //Row r of (S * R) is row r of R scaled by `across`, plus n scaled by (along - across) times (row r of R . n)
            float k = along - across;
            float d1 = world.M11 * n.X + world.M12 * n.Y + world.M13 * n.Z;
            float d2 = world.M21 * n.X + world.M22 * n.Y + world.M23 * n.Z;
            float d3 = world.M31 * n.X + world.M32 * n.Y + world.M33 * n.Z;

            world.M11 = across * world.M11 + k * d1 * n.X; world.M12 = across * world.M12 + k * d1 * n.Y; world.M13 = across * world.M13 + k * d1 * n.Z;
            world.M21 = across * world.M21 + k * d2 * n.X; world.M22 = across * world.M22 + k * d2 * n.Y; world.M23 = across * world.M23 + k * d2 * n.Z;
            world.M31 = across * world.M31 + k * d3 * n.X; world.M32 = across * world.M32 + k * d3 * n.Y; world.M33 = across * world.M33 + k * d3 * n.Z;
        }

        /// <summary>
        /// Buckets a whole static map, occlusion and all — the map editor's entire collection in one call, and
        /// the reason it needs no physics to draw a cluster that shades like the played one.
        /// <para>
        /// Every cell is visited exactly once, which here is a matter of correctness rather than of state: the
        /// occlusion is simply what the grid says it is, since a map on a bench has nothing to ease <i>towards</i>
        /// — no ball joins or leaves it while it is being looked at. The walk is in here all the same, so that
        /// the one loop that reads a ball array and the one function that divides the occlusion sum stay
        /// together.
        /// </para>
        /// <para>
        /// The balls are drawn unturned, because a map's balls have no orientation to draw: a translation
        /// <i>is</i> the whole transformation, and <c>Identity × T</c> is just <c>T</c> (BestPractices.md §6).
        /// <b>The rock is the exception</b>, and has been since #356: it carries a fixed turn of its own so
        /// that a heap is not one stone stamped over and over, and it carries the same one here as it does in
        /// a played session — see <see cref="GameStructure.RockTurns"/>.
        /// </para>
        /// </summary>
        /// <param name="map">The map, or null before one is loaded — in which case nothing is added.</param>
        /// <returns>How many balls were bucketed.</returns>
        public int AddMap(BallsMap map) => AddMap(map, Vector3.Zero);

        /// <summary>
        /// <see cref="AddMap(BallsMap)"/> hung at an offset: the grid frame a map stores its balls in is not
        /// the world frame a field is played in, and this is the whole of the difference. The menu's backdrop
        /// is the caller — it hands the very offset a session derives for the same map, so the preview hangs
        /// exactly where the map will hang when it is played.
        /// </summary>
        /// <param name="map">The map, or null before one is loaded — in which case nothing is added.</param>
        /// <param name="worldOffset">Added to every ball's grid-frame position, XZ and Y alike.</param>
        /// <returns>How many balls were bucketed.</returns>
        public int AddMap(BallsMap map, Vector3 worldOffset)
        {
            if (map == null) return 0;

            StaticBall[,,] balls = map.GetStaticBallsArray();
            if (balls == null) return 0;

            XZLevel size = map.GetStaticBallsArraySize();
            int added = 0;

            //Burial first, in one pass over the grid, exactly as ClusterCollector does over the physics
            //array (#303): the per-ball loop below then reads each cell's depth out of the finished field
            AirDepthField airDepth = _set.MapAirDepth;
            airDepth.Compute(balls, size);

            for (int level = 0; level < size.Level; level++)
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        StaticBall ball = balls[x, z, level];
                        if (ball == null) continue;

                        int occluders = BallsMap.CountOccupiedNeighbors(balls, new XZLevel(x, z, level), size,
                            out Vector3 occluderDirectionSum);

                        Vector3 position = ball.Position + worldOffset;
                        Vector4 occlusion = BallRenderSet.OcclusionTarget(occluders, occluderDirectionSum,
                            airDepth.DepthAt(x, z, level));

                        //A rock takes the same fixed face on a bench as it does in a session (#356), so the
                        //editor's heap and the menu's backdrop are the heap the level will be played with.
                        //It is the only ball here with a turn to draw at all, which is what leaves the
                        //translation-only path below standing for the other three thousand.
                        //A clump of buckshot takes the rock's turn too (#257), here as in a session
                        //Which ball it is (#1382): its cell, which a ball drawn from a map never leaves
                        float seed = x + size.X * (z + size.Z * level);

                        if (ball.Kind == BallKind.Rock || ball.Kind == BallKind.Buckshot)
                            AddOriented(ball.Type, position, RockTurns.For(new XZLevel(x, z, level)),
                                occlusion, kind: ball.Kind, seed: seed);
                        else
                            Add(ball.Type, position, Matrix.CreateTranslation(position), occlusion,
                                kind: ball.Kind, seed: seed);

                        added++;
                    }

            return added;
        }
    }
}
