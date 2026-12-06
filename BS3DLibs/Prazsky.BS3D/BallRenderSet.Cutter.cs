using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using System;

namespace Prazsky.BS3D
{
    //The Cutter (the Cut's round) in the renderer (#1313): its figures, its draw and its store. Its shader is
    //Shaders/InstancedModel/BallCutter.fxh; its bucket region, the draw walk and the special kinds' shared draw are in
    //BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// How fast a Cutter's saw turns in the bore and in flight, radians a second, on the wall clock (#766): loaded, an
        /// idle turn in about five seconds, so the round reads as running and the teeth stay countable - a rigid turn of
        /// the whole round about its blade's axis, never a pattern crawling over a still ball (#252); and fired, faster.
        /// <para>
        /// ⚠ <b>Never so fast that a frame turns the saw by half a tooth or more</b>, or the teeth alias: at 18 rad/s a 75 Hz
        /// frame turned the rim 0.92 of a tooth's pitch and the face's ring 0.61, so both seemed to run backwards, and at
        /// 60 Hz the rim crept forwards - a look that changed with the refresh rate, which nothing may. At this figure a frame
        /// turns the rim's teeth (<see cref="SawBladeMesh.TEETH"/>) under 0.4 of a pitch down to 30 frames a second, so
        /// the saw turns the way it turns at any rate, only more smoothly at a higher one. The flight lasts a few frames
        /// anyway (the shot crosses the field at 200 units a second). The Cut's charge (#767) spins the loaded round up to the
        /// flight's speed and back, never past it (<see cref="CutterSpinOffset"/>).
        /// </para>
        /// </summary>
        public const float CUTTER_SPIN_LOADED = 1.2f;
        public const float CUTTER_SPIN_FLYING = 3f;

        /// <summary>
        /// Which way a Cutter's blade faces, in the round's own frame (#766, fixed to the barrel since #767's verdict): back
        /// along the bore with this much of the barrel's up added, so the saw's face is tipped up out of the bore by about
        /// 46 degrees (atan 1.05) and seen from behind and above, as the overview's lens and the precise aim's both see a
        /// loaded round. Measured in the barrel's frame (Elephant, 2026-10-17): the overview lens sits at (back 0.97, up
        /// 0.24) of the round at the opening elevation (0.10 to 0.44 up from 10 to 35 degrees), the precise aim's at (0.95,
        /// 0.32); this face is the eye-facing one #766 built at the opening pose, within a degree. Level alone (the storey
        /// the cut takes) was tried first: from the gun's lens just above it a level ring is a line, and in the bore the
        /// barrel's walls hid all of it (photographed).
        /// <para>
        /// ⚠ <b>Never towards the eye each frame</b> (#767's verdict): the overview's lens does not turn with the barrel, so a
        /// face turned to it re-oriented inside the bore whenever the barrel traversed - "the Cut ball tilts in the barrel"
        /// (the owner). Fixed to the barrel, the round turns with the gun as a loaded round does and holds still in it.
        /// </para>
        /// </summary>
        private const float CUTTER_FACE_LIFT = 1.05f;

        /// <summary>A Cutter's steady glow (#766): its shader's steel-grey floor at full, no heartbeat - a loaded round never breathes (#252).</summary>
        private const float CUTTER_EMISSION = 1f;

        /// <summary>
        /// The Cutters (#766), in flight and loaded: each ball in <see cref="BallShading.Cutter"/> on its LOD's sphere, then
        /// every one's saw blade in one draw of <see cref="_bladeRenderer"/>, both in the frame <see cref="CutterFrame"/>
        /// builds - so the slit round the ball's equator is where the blade goes in. Colourless: the tint is
        /// <see cref="BasicEffectParamsProvider.CutterAccent"/>, which both techniques take as light alone.
        /// <para>
        /// <b>The frame is written over the bucket's own matrices</b>, which nothing reads after this draw but the rims'
        /// second walk (#804): the shadow map was cast from them before <see cref="Draw"/>, and the velocity pass reads the
        /// copies <see cref="RecordRound"/> took at collection. The rims' walk draws a sphere, which a turn about its centre
        /// leaves where it was, and the frame is idempotent - it keeps the matrix's place and scale and builds the rest
        /// anew - so writing it again changes nothing.
        /// </para>
        /// <para>
        /// No heartbeat (PulseDepth 0) and nothing in either technique reads the pulse clock, so nothing flickers or crawls over
        /// the ball in the bore (#252); what moves is the whole round turning as one saw, on the wall clock, slow loaded and fast in flight.
        /// </para>
        /// </summary>
        private void DrawCutters(ICamera camera)
        {
            bool any = false;
            for (int i = CUTTER_REGION_START; i < CUTTER_REGION_START + 2 * LodCount && !any; i++) any = _counts[i] > 0;
            if (!any) return;

            Vector3 accent = BasicEffectParamsProvider.CutterAccent;
            int blades = 0;

            SetSpecialLook(BallShading.Cutter, CUTTER_EMISSION, 0f, 0f);

            //Stated, not inherited: the still plane leaves its own figure on these renderers, and the round's glow is its own
            for (int lod = 0; lod < LodCount; lod++) _renderers[lod].StillEmission = 1f;

            int loadedBlades = 0;

            for (int half = 0; half < 2; half++)
            {
                bool still = half == 1;

                //The loaded round turns at its idle rate plus whatever the Cut's charge has added (#767), and glows hotter
                //while it charges; a fired one runs at the flight's speed in its steady light
                float spin = still ? _wallClock * CUTTER_SPIN_LOADED + CutterSpinOffset : _wallClock * CUTTER_SPIN_FLYING;
                Vector3 light = still ? accent * CutterGlow : accent;

                for (int lod = 0; lod < LodCount; lod++)
                {
                    int bucketIndex = CUTTER_REGION_START + (still ? LodCount : 0) + lod;
                    int count = _counts[bucketIndex];
                    if (count == 0) continue;

                    ModelInstance[] bucket = _buckets[bucketIndex];

                    if (_blades.Length < blades + count) Array.Resize(ref _blades, Math.Max(_blades.Length * 2, blades + count));
                    if (_loadedBlades.Length < loadedBlades + count)
                        Array.Resize(ref _loadedBlades, Math.Max(_loadedBlades.Length * 2, loadedBlades + count));

                    for (int i = 0; i < count; i++)
                    {
                        bucket[i].World = CutterFrame(bucket[i].World, spin);

                        if (still) _loadedBlades[loadedBlades++] = bucket[i];
                        else _blades[blades++] = bucket[i];
                    }

                    DrawnCount += count;
                    _lodTotals[lod] += count;

                    _renderers[lod].Draw(camera, bucket, count, BasicEffectParamsProvider.Cutter, light);
                }
            }

            RestoreAfterSpecial();

            //The blades in flight in one draw and the loaded one in another, since the loaded one may be charging (#767): one
            //draw for both whenever its glow is at rest, which is every frame but the second of a press
            if (CutterGlow == 1f && loadedBlades > 0)
            {
                if (_blades.Length < blades + loadedBlades) Array.Resize(ref _blades, blades + loadedBlades);
                Array.Copy(_loadedBlades, 0, _blades, blades, loadedBlades);
                blades += loadedBlades;
                loadedBlades = 0;
            }

            if (blades > 0) _bladeRenderer.Draw(camera, _blades, blades, BasicEffectParamsProvider.Cutter, accent);
            if (loadedBlades > 0)
                _bladeRenderer.Draw(camera, _loadedBlades, loadedBlades, BasicEffectParamsProvider.Cutter, accent * CutterGlow);
        }

        /// <summary>
        /// A Cutter's frame (#766; in the round's own frame since #767's verdict): <paramref name="world"/>'s place and
        /// scale, with its Y axis the blade's normal - back along the round's own forward axis and up its own up by
        /// <see cref="CUTTER_FACE_LIFT"/> - turned <paramref name="spin"/> radians about it.
        /// <para>
        /// <b>The round's own frame is the barrel's</b>: a loaded round is drawn in <c>Cannon.BarrelOrientation</c>
        /// (<c>BorePose.SlotWorld</c>), and a fired cutter's body is launched turned the same way (the Game's
        /// <c>Shoot</c>; a sphere's turn changes nothing of its flight, and nothing turns it until it strikes, where it is
        /// retired, #823). So the saw turns with the gun as it traverses and elevates, holds still in the bore, leaves the
        /// barrel without a turn and keeps that bearing along the shot. Only the spin is the frame's own.
        /// </para>
        /// <para>
        /// The axes are read off the matrix and squared up, so a shot drawn stretched along its flight (#402) still gives
        /// one orthonormal frame; a matrix with no turn (a round some caller placed unturned) faces +Z and up, towards a
        /// lens looking down -Z. Right-handed and orthonormal times the scale, as every instance matrix is.
        /// </para>
        /// </summary>
        public static Matrix CutterFrame(in Matrix world, float spin)
        {
            Vector3 place = world.Translation;
            float scale = new Vector3(world.M11, world.M12, world.M13).Length();

            //The round's forward (the bore) and up, squared up against each other
            Vector3 forward = new(-world.M31, -world.M32, -world.M33);
            forward = forward.LengthSquared() > 1e-12f ? Vector3.Normalize(forward) : Vector3.Forward;
            Vector3 up = new(world.M21, world.M22, world.M23);
            up -= forward * Vector3.Dot(up, forward);
            up = up.LengthSquared() > 1e-12f ? Vector3.Normalize(up) : (MathF.Abs(forward.Y) < 0.95f ? Vector3.Up : Vector3.UnitZ);

            Vector3 normal = Vector3.Normalize(up * CUTTER_FACE_LIFT - forward);

            //The turn starts from the round's right, which is square to the normal (it is square to both forward and up)
            Vector3 x0 = Vector3.Normalize(Vector3.Cross(forward, up));
            Vector3 z0 = Vector3.Cross(x0, normal);

            float cos = MathF.Cos(spin), sin = MathF.Sin(spin);
            Vector3 x = (x0 * cos + z0 * sin) * scale;
            Vector3 y = normal * scale;
            Vector3 z = (z0 * cos - x0 * sin) * scale;

            return new Matrix(
                x.X, x.Y, x.Z, 0f,
                y.X, y.Y, y.Z, 0f,
                z.X, z.Y, z.Z, 0f,
                place.X, place.Y, place.Z, 1f);
        }

        /// <summary>
        /// The turn a fired Cutter's body is launched with (#767's verdict): the turn of the barrel the loaded round was drawn
        /// in (<paramref name="barrel"/>, <c>Cannon.BarrelOrientation</c>), so <see cref="CutterFrame"/> of the body in flight
        /// is the frame it had in the bore and the saw leaves the barrel without a turn. The Game's <c>Shoot</c> sets it on
        /// the body; <c>CutterLookTests</c> holds the frame it gives against the loaded one.
        /// </summary>
        public static Quaternion CutterLaunchTurn(in Matrix barrel) => Quaternion.CreateFromRotationMatrix(barrel);

        /// <summary>A Cutter (#766), loaded (<paramref name="still"/>) or in flight. See <see cref="CUTTER_REGION_START"/>.</summary>
        internal void StoreCutter(int lod, in ModelInstance instance, bool still) =>
            StoreAt(CUTTER_REGION_START + (still ? LodCount : 0) + lod, instance);
    }
}
