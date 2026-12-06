using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The per-frame inputs a scene needs that are not its own static tuning: the camera, the sun direction,
    /// the sky palette in <b>linear</b> radiance (zenith and horizon), the sun's own radiance already tinted
    /// by the dome (for the sea glint and the warm cast on the terrain), the wall-clock time its motion runs
    /// off, and an optional hook that hands the shared cloud field to an effect. <see cref="ApplyClouds"/> is
    /// null when there is no weather to apply, and an effect nothing pushed to keeps the cloud uniforms at zero,
    /// so <c>CloudSunlight</c> returns a flat 1.0 (full sun, no shadow). The map editor's hook applies the deck
    /// with its game sky on and zeroes it (<see cref="CloudField.SuppressOn"/>) with it off.
    /// </summary>
    public readonly struct SceneFrame
    {
        public readonly ICamera Camera;
        public readonly Vector3 SunDirection;
        public readonly Vector3 ZenithLinear;
        public readonly Vector3 HorizonLinear;
        public readonly Vector3 SunColor;
        public readonly float Time;
        public readonly Action<Effect> ApplyClouds;

        /// <summary>The drawn dome along its lowest directions (<see cref="SkyLightRig.FarSky"/>) — what the
        /// open-ground scenes' far ground fades into (#551). Null leaves the far fade off.</summary>
        public readonly Vector3[] FarSky;

        public SceneFrame(ICamera camera, Vector3 sunDirection, Vector3 zenithLinear, Vector3 horizonLinear,
            Vector3 sunColor, float time, Action<Effect> applyClouds, Vector3[] farSky = null)
        {
            Camera = camera;
            SunDirection = sunDirection;
            ZenithLinear = zenithLinear;
            HorizonLinear = horizonLinear;
            SunColor = sunColor;
            Time = time;
            ApplyClouds = applyClouds;
            FarSky = farSky;
        }
    }

    /// <summary>
    /// A light rig a scene states for itself in place of the one derived from the sky dome — the hemisphere
    /// ambient from above and below, and the tints the key and back lights take. Only the space scene has one
    /// (see <see cref="SceneRenderer.TryGetLightRig"/>); every other scene's rig is the dome's. All four are
    /// <b>linear</b> radiance, already scaled: they are what the renderer's <c>SkyColor</c>/<c>GroundColor</c>
    /// and <c>SetLightTint</c> take, not something to be scaled again on the way in.
    /// </summary>
    public readonly struct SceneLightRig
    {
        public readonly Vector3 SkyAmbient;
        public readonly Vector3 GroundAmbient;
        public readonly Vector3 KeyTint;
        public readonly Vector3 BackTint;

        public SceneLightRig(Vector3 skyAmbient, Vector3 groundAmbient, Vector3 keyTint, Vector3 backTint)
        {
            SkyAmbient = skyAmbient;
            GroundAmbient = groundAmbient;
            KeyTint = keyTint;
            BackTint = backTint;
        }
    }


    /// <summary>
    /// Somewhere in a scene worth looking AT, and how a camera should stand to frame it (#289) — what a shot
    /// is handed when it is asked to show off the <b>place</b> rather than the arena.
    /// <para>
    /// <b>It states the subject in world space and the stand as a recipe, and the split is deliberate.</b>
    /// Where the interesting thing is, is the scene's own business and nothing else can know it — the
    /// volcano's crater moves with its cone config, the savanna's fire with its own, and the map editor's
    /// live panel moves both while somebody watches. How far out and how high a camera should be to frame
    /// anything is the CAMERA's business, and it is the half that has to scale with the LEVEL: a tall cluster
    /// is played from further back and its establishing shot has to stand back with it. So a scene hands over
    /// one point and three numbers, and the caller multiplies them into its own solved stand-off.
    /// </para>
    /// <para>
    /// The arena stands at the world origin — the terrain hole, the island and the drain are all cut around
    /// it — which is what lets a scene state <see cref="LookAt"/> without being told where anything is.
    /// </para>
    /// </summary>
    public readonly struct SceneViewpoint
    {
        /// <summary>What the shot frames, in world space.</summary>
        public readonly Vector3 LookAt;

        /// <summary>How far out the camera should stand from the arena, as a multiple of the level's own
        /// solved stand-off — not of the distance to <see cref="LookAt"/>, which is often hundreds of units
        /// away and in three scenes is in the sky.</summary>
        public readonly float DistanceScale;

        /// <summary>How high it should ride, in degrees above the arena's horizontal.</summary>
        public readonly float ElevationDegrees;

        /// <summary>
        /// Where it should stand, in degrees around the arena from <see cref="LookAt"/>'s own bearing. Zero
        /// puts the camera between the arena and the subject looking outward — pure scenery, the island out
        /// of frame; 180 puts the subject beyond the arena, so the island and its hanging cluster stand in
        /// front of it. Everything between is the oblique three-quarter view that has both.
        /// </summary>
        public readonly float BearingOffsetDegrees;

        /// <summary>What it is, for the one log line an intro writes. ASCII and short, for the reason every
        /// other console line in this project is.</summary>
        public readonly string Name;

        public SceneViewpoint(Vector3 lookAt, float distanceScale, float elevationDegrees,
            float bearingOffsetDegrees, string name)
        {
            LookAt = lookAt;
            DistanceScale = distanceScale;
            ElevationDegrees = elevationDegrees;
            BearingOffsetDegrees = bearingOffsetDegrees;
            Name = name;
        }
    }

    /// <summary>
    /// An event a scene stages on its own clock — a lightning strike, an eruption — as the <b>sound</b>
    /// needs it (#219, #223). See <see cref="SceneRenderer.TryGetSceneEvent"/>, which is where it comes from
    /// and where the reasoning is.
    /// </summary>
    public readonly struct SceneEvent
    {
        /// <summary>Which event it is: the period's own index. Two calls that answer the same index are
        /// looking at one event, however far apart in the event they are.</summary>
        public readonly int Index;

        /// <summary>The wall-clock second at which the event's <b>light</b> began.</summary>
        public readonly float OnsetTime;

        /// <summary>Where it happened, world space.</summary>
        public readonly Vector3 At;

        /// <summary>How big it is, 0–1 — the very figure the light rides, so a loud one is a bright one.</summary>
        public readonly float Size;

        public SceneEvent(int index, float onsetTime, Vector3 at, float size)
        {
            Index = index;
            OnsetTime = onsetTime;
            At = at;
            Size = size;
        }
    }
}
