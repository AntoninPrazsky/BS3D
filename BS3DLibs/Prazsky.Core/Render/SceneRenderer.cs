using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>The volcano's separately drawn layers, for <see cref="SceneRenderer.VolcanoLayers"/> (#540).</summary>
    [System.Flags]
    public enum VolcanoLayer
    {
        None = 0, Terrain = 1, Plume = 2, Jets = 4, Glow = 8, Ash = 16, Planting = 32, Country = 64, Steam = 128,
        All = Terrain | Plume | Jets | Glow | Ash | Planting | Country | Steam
    }

    /// <summary>
    /// The aurora's separately drawn layers, for <see cref="SceneRenderer.AuroraLayers"/> (#1027): the fine and the coarse
    /// snow grid, the collars, the far stand's near and far rings, the sky, the planted wood (drawn by the host, which asks),
    /// the falling snow, and the near ring's spires the lens comes near drawn as the wood's spruces on High and Ultra (#1163,
    /// <see cref="StandSpruces"/>; out, they are drawn as spires).
    /// </summary>
    [System.Flags]
    public enum AuroraLayer
    {
        None = 0, FineGrid = 1, CoarseGrid = 2, Collars = 4, NearStand = 8, FarStand = 16, Sky = 32, Wood = 64, Snow = 128,
        StandSpruces = 256,
        All = FineGrid | CoarseGrid | Collars | NearStand | FarStand | Sky | Wood | Snow | StandSpruces
    }

    /// <summary>
    /// The cavern's separately drawn layers, for <see cref="SceneRenderer.CavernLayers"/> (#1029): the rock shell, the
    /// formations, the crystals, the glowworms, the shafts of light and the lake's mirror (High and Ultra's alone).
    /// </summary>
    [System.Flags]
    public enum CavernLayer
    {
        None = 0, Rock = 1, Formations = 2, Crystals = 4, Glowworms = 8, Shafts = 16, Reflection = 32,
        All = Rock | Formations | Crystals | Glowworms | Shafts | Reflection
    }

    /// <summary>
    /// The meadow's separately drawn layers, for <see cref="SceneRenderer.MeadowLayers"/> (#1028): the field (the camera grid
    /// and its far ring), the brook's and the pond's cut (the patch and the bed), the planting and the water.
    /// </summary>
    [System.Flags]
    public enum MeadowLayer { None = 0, Field = 1, Cut = 2, Plants = 4, Water = 8, FarRing = 16, All = Field | Cut | Plants | Water | FarRing }

    /// <summary>
    /// The mountain's separately drawn layers, for <see cref="SceneRenderer.MountainLayers"/> (#1035): the range (the camera
    /// grid), its far ring, the bank's planting and the falling snow.
    /// </summary>
    [System.Flags]
    public enum MountainLayer { None = 0, Range = 1, FarRing = 2, Berm = 4, Snow = 8, All = Range | FarRing | Berm | Snow }

    /// <summary>
    /// The forest's separately drawn layers, for <see cref="SceneRenderer.ForestLayers"/> (#1099, #1122, #1102): the floor (the
    /// camera grid), its far ring and the bank the island sits in (#1102 split them out of the floor), the far stand, High and
    /// Ultra's dressing (the grown broadleaves' wood, their twigs, their leaf cards, the ferns, and the understorey whole, #1221), the bank's stones; and the host's wood
    /// (<see cref="ForestScatterRenderer.Layers"/>, which the host sets from the same value): the spruces, the needles on the near
    /// crowns (off draws those crowns' plain program), the rocks, stumps and dead wood, and what the host's wood and the dressing
    /// cast into the sun's map; and the lamps round the island (#1166: the host's <see cref="ForestLamps"/>, their lights on
    /// everything) and the wind turbine on the hills; and what seats every foot in the floor, the litter and the roots (#1224).
    /// Where the dressing has the bare wood (High and Ultra), <c>Spruces</c> and <c>Deadwood</c> are its stems, stones and dead wood too.
    /// </summary>
    [System.Flags]
    public enum ForestLayer
    {
        None = 0, Floor = 1, FarStand = 2, Broadleaves = 4, Twigs = 8, Leaves = 16, Ferns = 32, Stones = 64,
        Spruces = 128, Needles = 256, Deadwood = 512, WoodShadow = 1024, LeafShadow = 2048, FarRing = 4096, Bank = 8192,
        Lamps = 16384, Turbine = 32768, Understorey = 65536, Seats = 131072,
        All = Floor | FarStand | Broadleaves | Twigs | Leaves | Ferns | Stones | Spruces | Needles | Deadwood | WoodShadow | LeafShadow
            | FarRing | Bank | Lamps | Turbine | Understorey | Seats
    }

    /// <summary>
    /// Mars's separately drawn layers, for <see cref="SceneRenderer.MarsLayers"/> (#1102): the ground (the camera grid), its far
    /// ring, the bank the island sits in, the bank's stones, the clearing's stones, Phobos and Deimos, whether High and Ultra's
    /// ground reads its bake (#1100; off draws the exact program where the baked one would be, the maps kept), what the
    /// scene casts into the sun's map (the bank's planting and the clearing's stones, whichever of them are drawn or not), and
    /// whether the moons' pass is scissored to the two moons (#1138; off, it runs over the whole frame: the same picture, to the
    /// bit without multisampling).
    /// </summary>
    [System.Flags]
    public enum MarsLayer
    {
        None = 0, Ground = 1, FarRing = 2, Bank = 4, Stones = 8, Rocks = 16, Moons = 32, Bake = 64, Casters = 128, MoonBounds = 256,
        All = Ground | FarRing | Bank | Stones | Rocks | Moons | Bake | Casters | MoonBounds
    }

    /// <summary>
    /// The outback's separately drawn layers, for <see cref="SceneRenderer.OutbackLayers"/> (#1102): the plain (the camera grid),
    /// its far ring, the bank the island sits in, the formations' discs (#967), the bank's stones, what grows on the plain by
    /// kind (#749: the spinifex hummocks, the saltbush, the dead timber, the mulga and dead trees, and High and Ultra's gibber,
    /// #776), the flock, High and Ultra's crust in the plain's program (#776), the formations' baked shadows the land reads
    /// (#967; off, the land reads none, the bake kept), what the scene casts into the sun's map (the bank's planting and
    /// the plain's, whichever of them are drawn or not), whether High and Ultra lay the monoliths' depth before shading
    /// them (#1137; off, they are the one pass the lower tiers draw: the same picture), and the heat shimmer at the skyline
    /// (#1135, <see cref="SceneRenderer.DrawHorizonRefraction"/>: its two passes and its copy of the frame).
    /// </summary>
    [System.Flags]
    public enum OutbackLayer
    {
        None = 0, Plain = 1, FarRing = 2, Bank = 4, Formations = 8, Stones = 16, Spinifex = 32, Saltbush = 64, Timber = 128,
        Trees = 256, Gibber = 512, Birds = 1024, Crust = 2048, SunBake = 4096, Casters = 8192, RockDepth = 16384, Shimmer = 32768,
        All = Plain | FarRing | Bank | Formations | Stones | Spinifex | Saltbush | Timber | Trees | Gibber | Birds | Crust | SunBake | Casters
            | RockDepth | Shimmer
    }

    /// <summary>
    /// The grammar of the scene layer dials (<see cref="SceneRenderer.VolcanoLayers"/> and its siblings, the Testbed's
    /// <c>volcano=</c>, <c>mars=</c> and the rest), the arena members' own: names of the enum's flags, each added or, with a
    /// leading '-', removed, left to right, separated by '/' as well as ',' so a list fits in one alternation pin, where ','
    /// already separates pins: <c>alt=volcano=all;volcano=all/-plume;volcano=all/-ash</c>. Case is ignored and an unread name
    /// is skipped, as the rest of the Testbed's parse leaves a default standing. Parsed when a variant is applied, never per frame.
    /// </summary>
    public static class LayerDial
    {
        /// <summary>The layers <paramref name="list"/> names, from <c>None</c>.</summary>
        public static T Parse<T>(string list) where T : struct, Enum
        {
            long layers = 0;

            foreach (string token in list.Split(',', '/'))
            {
                string name = token.Trim();
                if (name.Length == 0) continue;

                bool remove = name[0] == '-';
                if (remove) name = name.Substring(1);

                if (!Enum.TryParse(name, ignoreCase: true, out T one)) continue;

                long bits = Convert.ToInt64(one);
                layers = remove ? layers & ~bits : layers | bits;
            }

            return (T)Enum.ToObject(typeof(T), layers);
        }
    }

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

    /// <summary>
    /// The switchable backdrops shared by the Game, the Testbed and the map editor, so a scene looks the same in
    /// all three — and since #580 the <b>host</b> of them rather than their code. Each of the eighteen scenes it
    /// draws is its own <see cref="Backdrop"/> in <c>Render/Scenes</c> (its config, effects, buffers, push, draw
    /// and the questions only it can answer); this class holds the array of them indexed by
    /// <see cref="SceneKind"/>, the services they share (<see cref="BackdropServices"/>: the device, the
    /// full-screen quad, the grid cache, the far field, the snow, the flock, the billboard builders), the sun's
    /// shadow map every receiver reads, the display-resolution target space, the dream, the cavern and the big top are shaded into,
    /// and the public API the hosts call, whose scene-specific members forward to the backdrop that answers them.
    /// <para>
    /// The City/NeonCity is deliberately <b>not</b> here: the city buildings are drawn through the shared
    /// <c>InstancedModel</c> city technique by an <see cref="InstancedModelRenderer"/> the caller owns, so
    /// they take part in the caller's sky lighting like every other instanced object (see <see cref="City"/>).
    /// Their slots in the array are null, and every question about them answers the old default — bar the
    /// establishing viewpoint (<see cref="TryGetViewpoint"/>) and the shadow map (<see cref="SetHostShadowScene"/>).
    /// </para>
    /// See "The backdrop classes and the scene registry" and each scene's own section in docs/scenes.md.
    /// </summary>
    public sealed class SceneRenderer : IDisposable
    {
        private readonly GraphicsDevice _graphicsDevice;

        //Every terrain grid, one per distinct (vertices a side, extent), shared by the scenes that ask for it (#589)
        private readonly TerrainGridCache _gridCache;

        /// <summary>
        /// Radius of the arena platform's footprint, cut out of every solid terrain scene (mountains, meadow,
        /// savanna, desert) and out of the sea around the world origin so the drain funnel below the island
        /// reads as a drain into a pit rather than a bowl in flat ground - the flat clearing otherwise slices
        /// across the funnel just below its rim, hiding its depth and swallowing the balls falling through, and
        /// the sea otherwise runs its wave mesh straight through the funnel's open throat (#132). The sea's cut
        /// is an annulus rather than the full disc: inside the funnel the water survives as a calm standing
        /// pool where the glass cone crosses the mean level (see the pool derivation in <c>SeaBackdrop.Draw</c>). The
        /// Game and the Testbed set this to the island's radius, and the map editor while its island is shown (its I
        /// switch, #1210); 0 (the default) cuts nothing.
        /// </summary>
        public float TerrainHoleRadius { get => _services.TerrainHoleRadius; set => _services.TerrainHoleRadius = value; }

        /// <summary>Mean sea level of the sea scene (world Y), so the caller can tell when its camera is under
        /// the water and fade in the underwater murk.</summary>
        public float SeaLevelY => _sea.LevelY;

        /// <summary>
        /// Pushes the sea's submerge-fade uniforms onto the shared instancing effect, so a missed ball dims into
        /// dark water rather than vanishing the instant it crosses the surface (#131). A no-op (SeaFadeDepth = 0,
        /// which the shader gates the whole fade on) on every scene but the sea, where it sets the level, the
        /// deep-water tint and the band over which a ball fades out. The mirror of <see cref="CloudField.ApplyTo"/>
        /// for a sea-specific uniform set the ball shader needs.
        /// </summary>
        /// <param name="lensSubmerged">
        /// How far the <b>lens</b> is under the water, 0–1, from <see cref="LensSubmergedAmount"/> — the same
        /// number the caller hands the tonemap for its murk. The fade is released by exactly this (#159), so the
        /// two effects hand over rather than one of them leaning on the other being there: see the shader.
        /// </param>
        /// <param name="seaShown">False when the host draws no scenery (#808): there is no water, so no fade either.</param>
        public void ApplySeaSubmerge(Effect effect, SceneKind scene, float lensSubmerged, bool seaShown = true) =>
            _sea.ApplySubmerge(effect, scene, lensSubmerged, seaShown);

        /// <summary>
        /// How far the <b>lens</b> is under the sea, 0 above the surface to 1 well below it — <b>the</b> figure
        /// for that question, asked by the tonemap's underwater murk and by the ball shader's submerge fade, so
        /// the two cannot disagree about whether the camera is in the water (#159).
        /// <para>
        /// It lived twice, once in each host, together with a second copy of the 7-unit band; that was harmless
        /// while only the murk read it and became a hazard the moment the fade did too — a fade released on one
        /// reading of "submerged" and a tint arriving on another is the pair of effects visibly disagreeing.
        /// Zero off the sea, the only scene with water a camera can get under.
        /// </para>
        /// <para>
        /// Measured a touch <b>above</b> the mean level (the 0.5), so partial submersion already begins to
        /// count: the surface is a wave field displaced by up to about ±2.4 units in practice (±3.0 if every wave crested at
        /// once; it said ±0.76 until #674, a figure from an older amplitude), so a lens exactly at the mean is
        /// as likely to be inside a crest as in a trough's air, and the allowance is what keeps the answer from
        /// flickering as the swell passes.
        /// </para>
        /// </summary>
        public float LensSubmergedAmount(SceneKind scene, Vector3 cameraPosition) =>
            _sea.LensSubmergedAmount(scene, cameraPosition);

        /// <summary>
        /// Pushes the fade band above the kill plane onto the shared instancing effect (#192), so a ball
        /// dissolves over the last few units before the host is about to delete it rather than winking out in
        /// the one frame its body crosses the plane. Unconditional and scene-independent, unlike
        /// <see cref="ApplySeaSubmerge"/>: the plane is not any one scene's, it is the host's own physics rule
        /// (a missed ball falling out of the world), so the fade is pushed the same way every frame regardless
        /// of what is on screen. The pop it covers only ever showed in the seven <see cref="OpenBelow"/> scenes,
        /// where the drop cinematic can put the lens below the island and film the whole fall; every solid
        /// terrain scene hides a falling ball behind the ground long before it gets this close, so pushing it
        /// there too is harmless. The map editor never calls this — it has no simulated ball to fade — and
        /// <c>KillPlaneFadeDepth</c> stays at its compiled default of 0 there, which the shader's own gate
        /// reads as off.
        /// </summary>
        /// <param name="killPlaneY">
        /// The host's own kill-plane height (the Game's <c>GameplayScreen.KILL_PLANE_Y</c>, the Testbed's own
        /// copy of the same value) — handed in rather than owned here, the way the sea level is not: each
        /// host's stepping policy is deliberately its own (see CLAUDE.md's "Prazsky.BS3D.Physics" remarks).
        /// </param>
        /// <param name="scene">The scene being drawn: a solid-terrain one also darkens a ball going down the drain's throat
        /// (#932, <see cref="THROAT_DEPTH"/>), every other leaves the throat as it is.</param>
        public void ApplyKillPlaneFade(Effect effect, float killPlaneY, SceneKind scene)
        {
            //Looked up once per effect and kept: this runs every frame (BestPractices.md, the by-name indexer is a scan). The
            //throat's two are absent from the Potato path's effect, which draws no pit to darken into
            if (effect != _killPlaneEffect)
            {
                var p = effect.Parameters;
                _killPlaneEffect = effect;
                _killPlaneY = p["KillPlaneY"];
                _killPlaneFadeDepth = p["KillPlaneFadeDepth"];
                _throatTopY = p["ThroatTopY"];
                _throatDepth = p["ThroatDepth"];
            }

            _killPlaneY.SetValue(killPlaneY);
            _killPlaneFadeDepth.SetValue(KILL_PLANE_FADE_DEPTH);
            _throatTopY?.SetValue(THROAT_TOP_Y);
            _throatDepth?.SetValue(IsSolidTerrainScene(scene) ? THROAT_DEPTH : 0f);
        }

        private Effect _killPlaneEffect;
        private EffectParameter _killPlaneY, _killPlaneFadeDepth, _throatTopY, _throatDepth;

        /// <summary>
        /// Where a ball going down the drain starts to darken (#932): a unit under the funnel's mouth (the island's top less
        /// its dish), so a ball rolling over the rim is untouched and one in the throat is not.
        /// </summary>
        public const float THROAT_TOP_Y = ArenaIsland.TOP_Y - ArenaIsland.DISH_DEPTH - 1f;

        /// <summary>
        /// Over how many units under <see cref="THROAT_TOP_Y"/> a ball darkens to the shaft's black (the shader's
        /// <c>THROAT_DARKEN</c>, 93 %): about half the funnel's depth, so a dropped storey is gone into the dark well
        /// before the funnel's bottom (<see cref="ArenaIsland.FUNNEL_BOTTOM_Y"/>) and long before the kill plane.
        /// </summary>
        public const float THROAT_DEPTH = 10f;

        /// <summary>
        /// How many world units above the kill plane a falling ball fades out over — see
        /// <see cref="ApplyKillPlaneFade"/>. Wider than the sea's own <see cref="SeaBackdrop.SEA_SUBMERGE_FADE"/> (3): there
        /// is no water here to slow a ball first, so by the time one nears the plane it can be falling several
        /// units a second, and too shallow a band would still read as a pop, only a slightly later one.
        /// </summary>
        private const float KILL_PLANE_FADE_DEPTH = 6f;

        /// <summary>
        /// How many scene-target texels make one output pixel — the caller's supersampling factor, which only
        /// the caller knows (the Game's moves with the quality tier). The space scene sizes its stars in
        /// <b>output</b> pixels off this: sized in texels instead, a star would come out four times dimmer at
        /// 2× than at 1×, which is the same sky looking different on two quality settings. Left at 1 it is
        /// simply the no-supersampling case, so a caller that never sets it still gets a correct sky.
        /// </summary>
        public int SupersampleFactor
        {
            get => _services.SupersampleFactor;
            set => _services.SupersampleFactor = value;
        }

        /// <summary>
        /// Whether a supersampled frame shades the backdrops that ask for it (<c>Backdrop.DrawsAtDisplayResolution</c>: the
        /// dream, the cavern, the big top) at the back buffer's size and scales them up (#155, #1096). True, the shipped
        /// frame. False draws every backdrop straight into the scene target with its samples: the Testbed's
        /// <c>bdres=0</c>, so the two can be photographed and measured in one process. For the big top that is the frame it
        /// drew before it took the path; the dream and the cavern have taken it since #155, so for them it is an
        /// instrument, not a frame the game draws (the cavern's meshes, #958, were never drawn that way). Read per frame; nothing carries across a switch but the display-resolution
        /// target, built on the first frame that uses it and let go on the first that does not.
        /// </summary>
        public bool BackdropsAtDisplayResolution { get; set; } = true;

        /// <summary>
        /// Whether the scenes draw their <b>finer meshes</b> (#758): High and Ultra's, where Low and Medium draw the coarser
        /// mesh of the same thing off the same instances. Fourteen things today: the savanna acacias' wood — the fork grown as one
        /// surface out of a swollen, lobed crotch rather than tubes poking out of the trunk's cut end
        /// (<see cref="AcaciaMesh.FineWood"/>, <see cref="ScatterBucket.FineMeshes"/>, #758) — the meadow's old trees' wood
        /// grown the same way, the limbs coming out through the crotch's side (<see cref="MeadowTreeMesh.FineWood"/>, #889,
        /// drawn by <see cref="PlantPass"/>) — the savanna's bushes, thorn shrubs of stems, twigs and leaf cards in place of a
        /// lobed dome with nothing inside it (<see cref="ThornBushMesh"/>, #883) — the savanna's scrub and treeline masses within a
        /// radius of the lens, stems and clumps of broad-leaf cards in place of the domes (<see cref="ScatterSwap"/>, #1195) — the meadow's free-standing shrubs, stems and
        /// clumps of broad-leaf cards in place of the lobed loaf the hedgerows keep (<see cref="MeadowShrubMesh"/>, #890) — the spruces of the aurora's
        /// wood and the daytime forest, whose crowns are separate boughs with snow lying on them in lumps instead of a lathe
        /// of smooth skirts (<see cref="TreeMesh.FineCrown"/>, #733) — the daytime forest's wood twice as thick with young spruces, an
        /// understorey (<see cref="ForestUnderstorey"/>, #1221), snags and logs, its broadleaves in leaf, ferns at its feet and a far stand on its hills (<see cref="ForestScatter.FineConifers"/>,
        /// <see cref="ForestDressing"/>, #962) — the mountain range (#781): a grid twice as fine
        /// carrying a sixth octave and crags, shaded by a program that lays the rock in three dimensions where the coarser
        /// one projects it on the ground plane — and the cavern's hall (<see cref="CavernGeometry.Detail"/>, #958): 176 cells
        /// along a cube face's edge, every stalactite and 14 facets round a formation, where Low and Medium use 104 cells, leave
        /// the stalactites under 8 units out and use 9 facets — and the Moon's and the volcano's rocks (#777): fractured blocks
        /// and worn boulders shaded as stone (<see cref="FracturedRockSet"/>) where Low and Medium keep twenty flat facets and the
        /// lathes — and the outback's formations near the arena (#967): a polar disc of 160 segments by 80 rings under each,
        /// where Low and Medium lay the far ones' 96 by 40 (<see cref="OutbackRockDiscs"/>) — and the desert's beetles and scorpions (#1110):
        /// segmented shells, jointed legs, pincers and a keeled tail (<see cref="CritterMesh.FineBeetle"/>,
        /// <see cref="CritterMesh.FineScorpion"/>) where Low and Medium keep the ellipsoids and tubes — and the space saucer
        /// (#1173, #1174): a hull with seams, sockets, a belly ring and legs, glass bulbs, and its crew as models behind real
        /// glass (<see cref="SaucerFineMesh"/>), where Low and Medium keep two lathes with the bulbs and the crew painted on — and the
        /// sea's oil platforms (#1169): within <c>OilRigs.FINE_REACH</c> of the lens, the chapter intro's run, a jacket of round
        /// tubes, railings, stairs, lifeboats, a real lattice derrick, a crane's lattice boom and a marked helideck where Low and
        /// Medium, and every tier farther out, keep 52 boxes — and the jungle on the lagoon's far shore (#1218): seven thousand trees and
        /// the beach's palms (<see cref="TropicalFarStand"/>) where Low and Medium paint the crowns on the hills. The spruces belong to the hosts' own <see cref="ForestScatterRenderer"/>s, which take this flag at every draw.
        /// <para>
        /// A switch of its own rather than a step of <see cref="SceneDetail"/>, because that one is Low's alone (#298) and
        /// this one is Medium's too: Medium is the weak machine's rung. A plain flag for <see cref="SupersampleFactor"/>'s
        /// reason — the tier lives in the Game. Left on, a caller that never sets it draws the authored look, which is what
        /// the Testbed and the map editor want. Costed in "The fork, grown for High and Ultra (#758)" and "The bush (#883)" and
        /// "The scrub and the treeline near the lens (#1195)" in docs/scenes/savanna-trees.md, in "Two woods (#889)" and "The shrubs (#890)" in docs/scenes/meadow.md, in "The spruces on High and Ultra"
        /// in docs/scenes/aurora.md, in "High and Ultra's range" in docs/scenes/mountains.md, in "High and Ultra's rocks" in docs/scenes/moon.md, in
        /// "One height field, two kinds of mesh" in docs/scenes/outback.md, in "High and Ultra's wood" in docs/scenes/forest.md, in
        /// "The beetles and scorpions (#966)" in docs/scenes/desert.md, in "Costs to compare against" in docs/scenes/tropical.md, in "The saucer (#955)" in docs/scenes/space.md and in
        /// "Costs a change must compare against" in docs/scenes/sea.md.
        /// </para>
        /// </summary>
        public bool FineMeshes
        {
            get => _services.FineMeshes;
            set => _services.FineMeshes = value;
        }

        /// <summary>
        /// Whether a supersampled frame lays the terrains' depth through their depth twins before shading them (#1097: the
        /// meadow's patch, the Moon, every <c>TerrainPass</c> grid and far ring, the volcano's flank). True, the shipped frame.
        /// False draws each ground once with depth writes on, as below supersampling: the Testbed's <c>terraindepth=0</c>, so
        /// the two can be photographed in one process and a GPU whose twin rounds a cut's edge apart from its ground's own
        /// program shows it as a pixel the pair does not share (#1130). Read per draw.
        /// </summary>
        public bool TerrainDepthFirst
        {
            get => _services.TerrainDepthFirst;
            set => _services.TerrainDepthFirst = value;
        }

        /// <summary>
        /// Whether a supersampled frame lays the depth of the planting's leaf cards before shading them (#1299: <c>PlantPass</c> and the savanna's
        /// own draw). True, the shipped frame. False shades every card where it lies, as below supersampling: the Testbed's
        /// <c>leafdepth=0</c>, so the two can be priced and photographed in one process. Read per draw.
        /// </summary>
        public bool LeafDepthFirst
        {
            get => _services.LeafDepthFirst;
            set => _services.LeafDepthFirst = value;
        }

        /// <summary>
        /// Whether a distance rule that trades a far thing's detail for frame time reaches farther than High's: Ultra's rung
        /// (#1208). The owner, of the post that compared the tiers: "High has fewer detailed trees than Ultra, and Max has every
        /// tree in detail", where Ultra had drawn High's trees to the tree. It moves the aurora stand's swap from spire to spruce
        /// out to <see cref="StandSpruces.FAR_DETAIL_SWAP_RADIUS"/> from <see cref="StandSpruces.SWAP_RADIUS"/>, and the savanna
        /// treeline's from dome to shrub out to <see cref="SavannaScatter.TREELINE_FAR_DETAIL_SWAP_RADIUS"/> from
        /// <see cref="SavannaScatter.TREELINE_SWAP_RADIUS"/> (#1195), and draws the forest's far stand in its near detail out to its edge
        /// (<see cref="ForestFarStand"/>, #1223) and the lagoon's far trees in theirs (<see cref="TropicalFarStand"/>, #1218), all only
        /// with <see cref="FineMeshes"/>; <see cref="RenderDetail.Maximum"/> still goes past the first two.
        /// Off unless a caller says otherwise: the Testbed's <c>fardetail=</c> and the map editor draw High's reach. What it
        /// costs is in "The stand's spruces" in docs/scenes/aurora.md and "The scrub and the treeline near the lens (#1195)" in
        /// docs/scenes/savanna-trees.md.
        /// </summary>
        public bool FarDetail
        {
            get => _services.FarDetail;
            set => _services.FarDetail = value;
        }

        /// <summary>
        /// Whether the scene shaders may draw their <b>expensive extras</b> — the forest floor's triplanar
        /// normal variation and its procedural tree shadows, and the dream's four. 1 is the authored look;
        /// 0 is the reduced one, and each scene that has a reduced program compiles it as a second technique.
        /// <para>
        /// A plain number rather than a quality enum for <see cref="SupersampleFactor"/>'s reason: the tier
        /// lives in the Game and this library cannot see it, so the host converts. Left at 1, a caller that
        /// never sets it draws the full look, which is what the Testbed and the map editor want — they are
        /// where the scene is tuned and looked at.
        /// </para>
        /// <para>
        /// <b>Measured</b>, front end at 1600×900 on the desktop GPU, dome 13, nocap. Forest: the two extras
        /// together cost <b>2.69 → 2.09 ms</b>, and cutting either one <i>alone</i> saves nothing at all —
        /// 2.71 and 2.72.
        /// </para>
        /// <para>
        /// <b>These scenes are occupancy-bound rather than work-bound</b>, which is the whole reason this is one
        /// switch per scene rather than a dial per feature: only crossing back over the threshold buys
        /// anything, so a pair of removals is the smallest useful step and a third adds nothing.
        /// </para>
        /// <para>
        /// <b>The cavern reads it too (#958)</b>: below it the lake draws no mirror of the hall (a dark ramp and the
        /// clusters' glints instead) and the rock and formations their reduced programs, without the creased joints and
        /// the finest octave. See "The cavern" in docs/scenes.md.
        /// </para>
        /// </summary>
        public float SceneDetail
        {
            get => _sceneDetail;
            set
            {
                if (value == _sceneDetail) return;

                _sceneDetail = value;
                _farField.SceneDetail = value;

                //Selected HERE and not only in ApplyForestParameters (ForestBackdrop's since #580), which runs from the constructor and on a
                //config change and so had already run by the time a host set this — the first wiring set the
                //property, never re-selected, and drew the full-price floor at every tier while looking
                //perfectly correct. Caught by making the reduced technique output flat red for one run: the
                //floor stayed green.
                SelectDetailTechniques();
            }
        }

        private float _sceneDetail = 1f;

        /// <summary>
        /// The volcano's layers, for taking them apart (#540): the flank's terrain, the ash column, the lava jets,
        /// the blaze over the crater and the drifting ash. A <b>measurement dial</b> and nothing else — the Testbed's
        /// <c>volcano=</c> argument and alternation dial set it, and every other caller leaves it at
        /// <see cref="VolcanoLayer.All"/>. It exists because #540 found the volcano the one scene that misses
        /// <c>Low</c>'s budget on the APU and no switch separated what it draws.
        /// </summary>
        public VolcanoLayer VolcanoLayers
        {
            get => _volcano.Layers;
            set => _volcano.Layers = value;
        }

        /// <summary>
        /// The aurora's layers, for taking them apart on the APU (#1027): a measurement dial like <see cref="VolcanoLayers"/>,
        /// set by the Testbed's <c>aurora=</c> alternation dial and left at <see cref="AuroraLayer.All"/> by every other caller.
        /// <see cref="AuroraLayer.Wood"/> is the host's to honour: the planted wood is its own renderer's draw.
        /// </summary>
        public AuroraLayer AuroraLayers
        {
            get => _aurora.Layers;
            set => _aurora.Layers = value;
        }

        /// <summary>
        /// The cavern's layers (#1029), the same kind of measurement dial: the Testbed's <c>cavern=</c> sets it, every other
        /// caller leaves it at <see cref="CavernLayer.All"/>.
        /// </summary>
        public CavernLayer CavernLayers
        {
            get => _cavern.Layers;
            set => _cavern.Layers = value;
        }

        /// <summary>
        /// The meadow's layers (#1028), the same kind of measurement dial: the Testbed's <c>meadow=</c> sets it, every other
        /// caller leaves it at <see cref="MeadowLayer.All"/>.
        /// </summary>
        public MeadowLayer MeadowLayers
        {
            get => _meadow.Layers;
            set => _meadow.Layers = value;
        }

        /// <summary>
        /// The mountain's layers (#1035), the same kind of measurement dial: the Testbed's <c>mountain=</c> sets it, every other
        /// caller leaves it at <see cref="MountainLayer.All"/>.
        /// </summary>
        public MountainLayer MountainLayers
        {
            get => _mountain.Layers;
            set => _mountain.Layers = value;
        }

        /// <summary>
        /// The forest's layers (#1099, #1122), the same kind of measurement dial: the Testbed's <c>forest=</c> sets it, every other
        /// caller leaves it at <see cref="ForestLayer.All"/>. The host's wood is the host's to honour, through
        /// <see cref="ForestScatterRenderer.Layers"/>.
        /// </summary>
        public ForestLayer ForestLayers
        {
            get => _forest.Layers;
            set => _forest.Layers = value;
        }

        /// <summary>
        /// Mars's layers (#1102), the same kind of measurement dial: the Testbed's <c>mars=</c> sets it, every other caller leaves
        /// it at <see cref="MarsLayer.All"/>.
        /// </summary>
        public MarsLayer MarsLayers
        {
            get => _mars.Layers;
            set => _mars.Layers = value;
        }

        /// <summary>
        /// The outback's layers (#1102), the same kind of measurement dial: the Testbed's <c>outback=</c> sets it, every other
        /// caller leaves it at <see cref="OutbackLayer.All"/>.
        /// </summary>
        public OutbackLayer OutbackLayers
        {
            get => _outback.Layers;
            set => _outback.Layers = value;
        }

        #region The sun's shadow map (#469, in every terrain scene since #471)

        //The sun's shadow map (#469, in every terrain scene since #471): rendered by DrawShadowMaps before
        //the scene pass and read by whichever effects include Shadows.fxh. One map, one target, one set of
        //uniforms — what changes per scene is which config asks for it, how the map is fitted and who casts.
        private SunShadowMap _sunShadowMap;
        private bool _shadowsActive;

        //Every receiver's nine parameters (six of the map, three of the ceiling glass), cached at load
        //(BestPractices.md §1 — the by-name indexer looks the name up on every call) and pushed in one indexed loop. An array
        //of the struct rather than named fields per effect: with ten terrain shaders reading the map, a named
        //quintet each (all the map had then) was the shape that made the savanna's version look like a savanna
        //feature instead of the infrastructure it is.
        private ShadowReceiver[] _shadowReceivers;

        //And the scenes this renderer does NOT own (#471): the city and the neon city, whose config, towers
        //and street shader are all the host's, so GetSceneConfig answers null for them. The host states its
        //own dials and its own fit once at load; everything after that is the same path as the other ten.
        private readonly Dictionary<SceneKind, HostShadowScene> _hostShadowScenes = new();

        /// <summary>A backdrop whose shadow dials and fit come from the host rather than from a
        /// <see cref="SceneConfig"/> this renderer holds — see <see cref="SetHostShadowScene"/>.</summary>
        private readonly record struct HostShadowScene(ShadowConfig Shadows, float GroundY, float Below, float Above);

        //And the SHARED instanced effect's (#470), which is the one push that reaches the island, its drain,
        //the gun, the city and every ball at once — the same argument SceneLights makes for its four. It is
        //apart from the array above because the effect is the CALLER's (each executable loads its own
        //Shaders/InstancedModel and hands it to DrawShadowMaps), so it is registered on the first frame one
        //is seen rather than at load, and re-registered if a different effect ever arrives.
        private Effect _instancedShadowEffect;
        private ShadowReceiver _instancedShadowReceiver;

        //The mist the shared instanced effect veils the wood with (SceneFog.fxh, #963): the aurora's, and nothing anywhere
        //else. Handed over in DrawShadowMaps, the one call every host makes each frame with that effect in hand.
        private InstancedFogParameters _instancedFogParameters;
        private bool _instancedFogOn;

        //SceneFog.fxh's uniforms on the shared instanced effect, resolved once (BestPractices §1)
        private sealed class InstancedFogParameters
        {
            public readonly Effect Effect;
            public readonly EffectParameter Density, Drift;

            public InstancedFogParameters(Effect effect)
            {
                Effect = effect;
                Density = effect.Parameters["SceneFogDensity"];
                Drift = effect.Parameters["SceneFogDrift"];
            }
        }

        /// <summary>
        /// The mist on the shared instanced effect this frame: the aurora's (its banks blown on by the backdrop's clock),
        /// or none. The fixed figures go across once when the aurora comes up; after that a frame writes the banks' drift,
        /// and leaving the scene writes one zero.
        /// </summary>
        private void PushInstancedFog(SceneKind scene)
        {
            if (_instancedFogParameters == null) return;

            if (scene == SceneKind.Aurora)
            {
                if (!_instancedFogOn) _aurora.PushFog(_instancedFogParameters.Effect, Vector2.Zero);
                _instancedFogOn = true;
                _instancedFogParameters.Drift?.SetValue(_aurora.FogDrift(_aurora.LastTime));
            }
            else if (_instancedFogOn)
            {
                _instancedFogOn = false;
                _instancedFogParameters.Density?.SetValue(0f);
            }
        }

        //The depth bias in world units, turned into the map's own units each frame off its depth range. About a
        //texel of a 2048 map over 260 units since #642, when the receivers began reading the map from a point
        //lifted off the surface along its normal (Shadows.fxh's SHADOW_NORMAL_OFFSET_TEXELS), which is what keeps a
        //surface off its own texels now. It was 0.45 until then, carrying all of that alone - and 0.45, times up
        //to 3.5 at a slope, is as much as a ball's whole diameter: a ball resting on the stone cast no shadow at
        //its foot and read as levitating.
        private const float SHADOW_BIAS_UNITS = 0.12f;

        /// <summary>
        /// The caster pass's blend (#591): each texel keeps the SMALLEST depth written to it, which is the nearest
        /// caster whatever order they are drawn in — the depth test's own answer, without the depth buffer it needed.
        /// The factors are ignored by a min; they are stated as One so the state reads as what it is. Static, like
        /// every state object (BestPractices.md).
        /// </summary>
        private static readonly BlendState ShadowCasterBlend = new()
        {
            ColorBlendFunction = BlendFunction.Min,
            ColorSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.One,
            AlphaBlendFunction = BlendFunction.Min,
            AlphaSourceBlend = Blend.One,
            AlphaDestinationBlend = Blend.One,
        };

        //How high the sun has to stand (its direction's Y) for a map to be worth drawing: lower and every
        //shadow is a streak the length of the map, and at a dome's dusk the sun term is next to nothing.
        internal const float SHADOW_MIN_SUN_HEIGHT = 0.08f;

        //Slack on both ends of the fitted box (TryShadowFit), so a terrain figure that is a MEAN rather than a
        //maximum — every one of them is — does not clip a hollow out of the bottom of the map or a crown off
        //the top of it. Ten units is under a texel of depth at any of the ranges in play.
        private const float SHADOW_FIT_MARGIN = 10f;

        //How far ahead of the lens the shadow map's square is centred, as a share of its width (#662): 0.3 puts
        //0.8 of it in front of a level camera and 0.2 behind - 208 units of reach at the default 260 instead of
        //130, for the same texels. What stays behind is for the casters standing behind the lens whose shadows
        //fall forward into the picture.
        private const float SHADOW_LOOK_AHEAD = 0.3f;

        //And how far over the island's cap the box must reach whatever the ground does: the gun standing on
        //the stone, which in every scene but the savanna, the forest and the beach is the only thing casting
        //at all. Measured off ArenaIsland.TOP_Y rather than off the terrain, because the island's height is
        //the island's and no scene's.
        private const float SHADOW_ISLAND_HEADROOM = 12f;

        private float _shadowScale = 1f;

        /// <summary>
        /// A map size to build instead of the scene's <c>ShadowConfig.MapSize</c>, or 0 for the scene's own (#484). The
        /// Testbed's <c>shadowmap=</c> dial, so 2048 and 4096 can be photographed and paired in one process: the map
        /// is rebuilt whenever the size it was built at differs, which is what makes the dial alternable.
        /// </summary>
        public int ShadowMapSizeOverride { get; set; }

        /// <summary>
        /// The most texels a side the map may have, or 0 for no cap (#484): the Game's quality tier, which holds a
        /// scene's <c>ShadowConfig.MapSize</c> (4096) under 2048 below High. A cap rather than a tier's own size
        /// because a tier only ever takes away (#298's rule) — a scene authored small must not come out larger on a
        /// lower rung. <see cref="ShadowMapSizeOverride"/> wins over it: the instrument pins, the tier limits.
        /// </summary>
        public int ShadowMapSizeCap { get; set; }

        /// <summary>
        /// What a scene's <c>ShadowConfig.MapSize</c> is multiplied by before <see cref="ShadowMapSizeCap"/>, 1 by
        /// default: the Game's <c>Ultra</c> tier writes 2, the one rung that builds a map LARGER than the authored
        /// 4096 (#484) — 8192, a 268 MB map. A factor rather than a size so a scene authored small stays
        /// proportionally small. <see cref="ShadowMapSizeOverride"/> wins over it as it does over the cap.
        /// </summary>
        public int ShadowMapSizeScale { get; set; } = 1;

        /// <summary>
        /// The size a side of the map the last frame actually drew into, or 0 when no map was drawn (a scene
        /// without one, Low, a sun under the horizon). For the Game's <c>[fps]</c> line, since a map's size is
        /// invisible in a still and a tier that sets it can only be believed if the line says what was built.
        /// </summary>
        public int ActiveShadowMapSize => _shadowsActive && _sunShadowMap != null ? _sunShadowMap.Size : 0;

        /// <summary>
        /// A global multiplier over every scene's <see cref="ShadowConfig.Strength"/>, clamped to 0..1.
        /// <b>0 means exactly what a <c>Strength</c> of 0 means</b> — no target, no caster pass, every
        /// receiver handed 0 and skipping its map reads — so the two spellings of "no shadows" are one code
        /// path and cannot drift apart.
        /// <para>
        /// <b>It exists to be swept, and the sweep is the point.</b> Until it there was no way to measure or
        /// photograph a shadow map against its own absence <i>inside one process</i>: #469, #470 and #471
        /// each had to build a worktree of <c>main</c> and run two executables, which is the setup that
        /// produces a capture pair differing in more than the thing under test — #476 lost a round to exactly
        /// that when a uniform was pushed on a path that had not run yet, and both halves of its "on/off"
        /// comparison were off. With this, <c>alt=shadow=0;shadow=1</c> in the Testbed gives paired windows
        /// on one camera, one scene seed and one build.
        /// </para>
        /// <para>
        /// <b><c>SceneDetail</c> 0 is not a substitute</b>, although it does skip the map: it switches several
        /// scenes to a reduced program at the same time, so a pair taken across it measures a mixture and
        /// says nothing about the shadow.
        /// </para>
        /// <para>
        /// A fraction between is a look dial rather than a measurement one — it dims the shadow without
        /// changing what is drawn or how many taps are paid, so it costs the same as 1 and is useful only for
        /// judging how dark a full shadow should read. <b>The shipped value is 1</b>; nothing in the Game
        /// writes this, and it is not a quality tier (a tier drops effects, and the tier's own lever on
        /// shadows is <c>SceneDetail</c>).
        /// </para>
        /// </summary>
        public float ShadowScale
        {
            get => _shadowScale;
            set => _shadowScale = MathHelper.Clamp(value, 0f, 1f);
        }

        #endregion

        #region The beach's and the savanna's public queries (#580 moved their bodies into their backdrops)

        /// <summary>
        /// Every palm on the beach as a figure — the root, the crown the trunk's bow carries off it, how far the
        /// fronds reach and the trunk's thickness — for a host keeping a camera out of the grove (#559).
        /// </summary>
        public IReadOnlyList<PlantFigure> TropicalPalms => _tropical.Palms;

        /// <summary>The waterline's rocks as figures (their mesh's bounding sphere at the instance), for the same host.</summary>
        public IReadOnlyList<PlantFigure> TropicalRocks => _tropical.Rocks;

        /// <summary>
        /// The meadow's old trees (#609's third round), its bench, bales and low solids as figures, for the same host: the
        /// valley shot flies over the trees, and the bench and bale shots circle at a walker's height (#893).
        /// </summary>
        public MeadowFigures MeadowFigures => _meadow.Figures;

        /// <summary>
        /// How many campfires ring the island, capped to the scene-light budget the shaders' arrays are sized
        /// for. Every caller that walks the fires — the grass's lights, the balls' and island's lights, and
        /// the flame billboards — counts with this one.
        /// </summary>
        public int SavannaCampfireCount => _savanna.CampfireCount;

        /// <summary>
        /// The world position of fire <paramref name="index"/>: evenly spaced around the circle the config's
        /// <c>GroundXZ</c> sits on, starting at it, and lifted to the terrain height where it lands.
        /// <para>
        /// The radius and the ring's rotation both come out of that one config point rather than being fields
        /// of their own, which is what lets a config written when there was a single fire keep placing that
        /// fire exactly where it stood. The Y is derived live, so a terrain edit in the editor moves every
        /// fire with the ground.
        /// </para>
        /// </summary>
        public Vector3 SavannaCampfirePosition(int index) => _savanna.CampfirePosition(index);

        /// <summary>
        /// Where fire <paramref name="index"/>'s light stands for everything drawn through the shared instanced effect
        /// (#885): the island, the gun, the balls. The same bearing and ground as <see cref="SavannaCampfirePosition"/>,
        /// raised <c>CampfireConfig.LightHeightAboveTerrain</c> over the ground instead of
        /// <c>HeightAboveTerrain</c>. The fires burn on the ground, about 3 to 7 units below the island's top plate, and a
        /// light below a surface lights nothing on the surface that faces up: raised to the height the flame stands at
        /// above the plate, it does. The flame and the grass's own light stay on the ground point.
        /// </summary>
        public Vector3 SavannaCampfireLightPosition(int index) => _savanna.CampfireLightPosition(index);

        /// <summary>The campfire point-light range (quadratic distance falloff), shared by every fire.</summary>
        public float SavannaCampfireRange => _savanna.CampfireRange;

        /// <summary>
        /// Everything planted on the savanna — the footprints, the acacias' and the baobabs' figures — for a
        /// host that points a camera at them or keeps one out of them (the chapter intro's prologue, #559).
        /// Null until the scatter has been built.
        /// </summary>
        public SavannaScatter SavannaPlanting => _savanna.Planting;

        /// <summary>
        /// The savanna's ground height at a world point, for a host laying a camera path over the plain
        /// (#559): <see cref="TerrainMirror.Savanna"/>, the mirror the planting stands on, on the live config.
        /// </summary>
        public float SavannaGroundHeight(float x, float z) => _savanna.GroundHeight(x, z);

        /// <summary>
        /// The flickering colour of fire <paramref name="index"/> at a wall-clock time, so its grass light,
        /// its light on the balls and its flame all pulse together.
        /// <para>
        /// <b>Each fire burns on its own clock.</b> The index offsets the time and also stretches the rates by
        /// a few per cent, so the ring never beats in unison — an offset alone would leave eight fires running
        /// the identical pattern a moment apart, which the eye picks up as a rotating wave around the island
        /// the moment two of them are in shot together.
        /// </para>
        /// </summary>
        public Vector3 CampfireColor(float time, int index) => _savanna.CampfireColor(time, index);

        #endregion

        #region Birds (the savanna, the desert, the outback and the beach) and the billboard vertex

        //The flock and its draw, a service since #580 (Render/Scenes/BirdFlock.cs)
        private readonly BirdFlock _birds;

        //One camera-facing quad, its Data carrying (u, v, a per-particle random). The campfire flame, the
        //mountain's snow and the sea's spray are drawn this way; the birds were too, until #235 made them
        //real geometry and they stopped being anything a quad could hold.
        internal struct BillboardVertex : IVertexType
        {
            public Vector3 Position;
            public Vector3 Data;

            public BillboardVertex(Vector3 position, Vector3 data)
            {
                Position = position;
                Data = data;
            }

            public static readonly VertexDeclaration Declaration = new(
                new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
                new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 0));

            readonly VertexDeclaration IVertexType.VertexDeclaration => Declaration;
        }

        #endregion

        #region Snow (shared by the mountain and the aurora)

        //The flake buffer and its draw, shared with the aurora's backdrop through BackdropServices (#580)
        private readonly Snowfall _snowfall;

        #endregion

        #region The backdrops (#580) and what they share

        //Every scene this class draws, each its own Backdrop class (Render/Scenes), indexed by SceneKind; null
        //for the city and the neon city, which the hosts draw. docs/scenes.md, "The backdrop classes", has how
        //they got there.
        private readonly Backdrop[] _backdrops = new Backdrop[SceneCatalog.Count];
        private readonly SeaBackdrop _sea;
        private readonly TropicalBackdrop _tropical;
        private readonly SavannaBackdrop _savanna;
        private readonly SpaceBackdrop _space;
        private readonly DreamBackdrop _dream;
        private readonly CavernBackdrop _cavern;
        private readonly StormBackdrop _storm;
        private readonly GridBackdrop _grid;
        private readonly CircusBackdrop _circus;
        private readonly MoonBackdrop _moon;
        private readonly OutbackBackdrop _outback;
        private readonly DesertBackdrop _desert;
        private readonly PolarBackdrop _polar;
        private readonly AuroraBackdrop _aurora;
        private readonly MarsBackdrop _mars;
        private readonly MountainBackdrop _mountain;
        private readonly MeadowBackdrop _meadow;
        private readonly ForestBackdrop _forest;
        private readonly VolcanoBackdrop _volcano;

        //The device, the full-screen quad, the supersampling factor, the seed offset, the billboard index
        //builder, the terrain grid cache and the island's hole radius, handed to every backdrop.
        private readonly BackdropServices _services;

        //No terrain grid: space replaces the SKY, not the ground, so the whole scene is ONE full-screen pass
        //over a quad already in normalized device coordinates, with the view ray recovered per pixel through
        //the inverse view-projection. Four corners drawn as a triangle strip, built once. Space built it and
        //every sky-replacing pass draws over it (BackdropServices.FullScreenQuad), this class's own included.
        private readonly VertexBuffer _fullScreenQuad;

        //The back-buffer-sized target space, the dream, the cavern and the big top are shaded into before being scaled up
        //into the caller's supersampled one, and the batch that scales them. Built on first use and rebuilt only when
        //the back buffer changes size or another scene asks for another kind — never per frame. See
        //DrawBackdropAtDisplayResolution.
        private RenderTarget2D _backdropTarget;
        private SpriteBatch _backdropBatch;

        private Backdrop BackdropFor(SceneKind kind) => _backdrops[(int)kind];

        #endregion

        /// <param name="content">
        /// A content manager whose root holds the scene shaders under <c>Shaders/</c> (<c>Sea.fx</c>,
        /// <c>Savanna.fx</c>, <c>Birds.fx</c> and the rest, compiled once in <c>Prazsky.Shaders</c> and copied
        /// beside every executable that references it, #618).
        /// </param>
        /// <param name="seedOffset">
        /// Shifts every seeded arrangement in every scene (#: the owner's "let it look different each time").
        /// <b>0 is the arrangement that shipped</b>, to the plant — which is what makes a capture or a
        /// measurement reproducible at all once the default is random: pin it and you are looking at the scene
        /// everything before this was photographed against.
        /// <para>
        /// It is an OFFSET and not a seed, deliberately. Each generator keeps its own constant and adds this,
        /// so the savanna's planting and the palms' clumping stay as unlike each other as they were authored
        /// to be; one shared seed would have made every scene re-roll from the same number and quietly
        /// correlate arrangements that have nothing to do with each other.
        /// </para>
        /// </param>
        public SceneRenderer(GraphicsDevice graphicsDevice, ContentManager content, int seedOffset = 0)
        {
            _graphicsDevice = graphicsDevice;
            _gridCache = new TerrainGridCache(graphicsDevice);

            //--- The full-screen quad every sky-replacing pass draws over (#580: space's until it became a
            //Backdrop) - already in normalized device coordinates, so nothing transforms it
            VertexPosition[] corners =
            {
                new(new Vector3(-1f, 1f, 0f)),
                new(new Vector3(1f, 1f, 0f)),
                new(new Vector3(-1f, -1f, 0f)),
                new(new Vector3(1f, -1f, 0f))
            };
            _fullScreenQuad = new VertexBuffer(graphicsDevice, VertexPosition.VertexDeclaration, corners.Length, BufferUsage.WriteOnly);
            _fullScreenQuad.SetData(corners);

            //--- How this GPU rounds the noise hash (#1134), asked before the first backdrop below places anything on
            //a terrain mirror: the mirrors follow it. Once a process.
            HashRoundingProbe.Run(graphicsDevice, content, _fullScreenQuad);

            //--- The far field (#551): one ring every open-ground scene draws its land over past its own grid.
            _farField = new FarField(graphicsDevice);
            _services = new BackdropServices(graphicsDevice, _fullScreenQuad, seedOffset, _gridCache, _farField);

            //--- Sea and its spray: its own Backdrop since #580 (Render/Scenes), built here where the sea's code
            //stood (the spray, built after the snow until then, is built with it)
            _sea = new SeaBackdrop(_services, content);
            _backdrops[(int)SceneKind.Sea] = _sea;

            //--- Desert: its own Backdrop since #580 (Render/Scenes), built here where
            //its code stood
            _desert = new DesertBackdrop(_services, content);
            _backdrops[(int)SceneKind.Desert] = _desert;

            //--- Polar (#222): its own Backdrop since #580 (Render/Scenes), built here where
            //its code stood
            _polar = new PolarBackdrop(_services, content);
            _backdrops[(int)SceneKind.Polar] = _polar;

            //--- Outback (#112): its own Backdrop since #580 (Render/Scenes), built here where
            //its code stood
            _outback = new OutbackBackdrop(_services, content, _sceneDetail);
            _backdrops[(int)SceneKind.Outback] = _outback;

            //--- Tropical (#244): its own Backdrop since #580 (Render/Scenes), built here where its code stood
            _tropical = new TropicalBackdrop(_services, content);
            _backdrops[(int)SceneKind.Tropical] = _tropical;

            //--- Volcano (#223, #509): its own Backdrop since #580 (Render/Scenes), built here where its code stood
            _volcano = new VolcanoBackdrop(_services, content);
            _backdrops[(int)SceneKind.Volcano] = _volcano;

            //--- Mars (#277): its own Backdrop since #580 (Render/Scenes), built here where its code stood;
            //it picks its ground's program at load, so it is handed the tier the renderer starts at
            _mars = new MarsBackdrop(_services, content, _sceneDetail);
            _backdrops[(int)SceneKind.Mars] = _mars;

            //--- Storm (#219): the seventeenth scene, its own Backdrop since #580 (Render/Scenes), built here
            //where its code stood
            _storm = new StormBackdrop(_services, content);
            _backdrops[(int)SceneKind.Storm] = _storm;

            //--- Savanna: its own Backdrop since #580 (Render/Scenes), built here where its code stood; it picks
            //its grass's program at load, so it is handed the tier the renderer starts at
            _savanna = new SavannaBackdrop(_services, content, _sceneDetail);
            _backdrops[(int)SceneKind.Savanna] = _savanna;

            //--- Birds: one shared rest-pose mesh, each bird's orbit and flap cycle seeded once, and a
            //service since #580 (BirdFlock). Sized to the largest flock any of the four scenes asks for:
            //the scenes share it, and a smaller one would silently cap the others'.
            _birds = new BirdFlock(graphicsDevice, content,
                Math.Max(Math.Max(_savanna.Birds.Count, _desert.Birds.Count),
                    Math.Max(_outback.Birds.Count, _tropical.Birds.Count)));
            _services.Birds = _birds;

            //--- Mountain: its own Backdrop since #580 (Render/Scenes), built here where its code stood
            _mountain = new MountainBackdrop(_services, content);
            _backdrops[(int)SceneKind.Mountain] = _mountain;

            //--- Snow: a static flake buffer, one quad per flake at a fixed point in the unit cube, animated
            //entirely in the shader (built once, never per frame) — shared by the mountain and the aurora
            //since #205, and a service (Snowfall) since #580 so the aurora's backdrop can reach it. The
            //effect is not shared: each scene draws through its own clone, its look pushed once at load.
            VertexBuffer snowVertices = null;
            IndexBuffer snowIndices = null;
            _services.BuildBillboardParticles(_mountain.Snow.FlakeCount, 1207, ref snowVertices, ref snowIndices);
            _snowfall = new Snowfall(_graphicsDevice, snowVertices, snowIndices, _mountain.Snow.FlakeCount);
            _services.Snowfall = _snowfall;

            //--- Meadow: its own Backdrop since #580 (Render/Scenes), built here where its code stood; it picks
            //its program at load, so it is handed the tier the renderer starts at
            _meadow = new MeadowBackdrop(_services, content, _sceneDetail);
            _backdrops[(int)SceneKind.Meadow] = _meadow;

            //--- Forest: its own Backdrop since #580 (Render/Scenes), built here where its code stood; it picks
            //its program at load, so it is handed the tier the renderer starts at
            _forest = new ForestBackdrop(_services, content, _sceneDetail);
            _backdrops[(int)SceneKind.Forest] = _forest;

            //--- Space, the dream and the cavern: the ninth, tenth and eleventh scenes, the three sky-replacing
            //full-screen passes. Each is its own Backdrop since #580 (Render/Scenes), built here where its code
            //stood, so nothing loads or pushes in another order than it did.
            _space = new SpaceBackdrop(_services, content);
            _dream = new DreamBackdrop(_services, content);
            _cavern = new CavernBackdrop(_services, content);
            _backdrops[(int)SceneKind.Space] = _space;
            _backdrops[(int)SceneKind.Dream] = _dream;
            _backdrops[(int)SceneKind.Cavern] = _cavern;

            //--- Moon: the twelfth scene (#125), its own Backdrop since #580 (Render/Scenes), built here where its
            //code stood
            _moon = new MoonBackdrop(_services, content);
            _backdrops[(int)SceneKind.Moon] = _moon;

            //--- Aurora (#205): the eighteenth scene, its own Backdrop since #580 (Render/Scenes), built here
            //where its code stood
            _aurora = new AuroraBackdrop(_services, content);
            _backdrops[(int)SceneKind.Aurora] = _aurora;

            //--- Grid (#393): the twentieth scene, its own Backdrop since #580 (Render/Scenes), built here where
            //its code stood
            _grid = new GridBackdrop(_services, content);
            _backdrops[(int)SceneKind.Grid] = _grid;

            //--- The big top (#690): the twenty-first scene, the seventh that replaces the sky
            _circus = new CircusBackdrop(_services, content);
            _backdrops[(int)SceneKind.Circus] = _circus;

            //Last, because it needs every effect above to exist: the one list of everything that reads the
            //sun's shadow map (#471).
            RegisterShadowReceivers();
        }

        /// <summary>
        /// Collects every effect of this renderer's that includes <c>Shadows.fxh</c> into the one array
        /// <see cref="DrawShadowMaps"/> pushes to, and starts them all at strength 0 — no map until a frame
        /// says otherwise, which is what their <c>[branch]</c> skips their map reads on.
        /// <para>
        /// <b>The list is the feature's inventory</b>: a scene whose terrain shader is missing here draws no
        /// shadow however loudly its config asks for one, and a shader that includes the header but is not
        /// listed reads an unbound texture at whatever strength was last pushed to it. The shared instanced
        /// effect is deliberately not here — it is the caller's, and registers itself on the first frame it
        /// is handed in. A backdrop's receivers are its own to state (<see cref="Backdrop.ShadowReceivers"/>,
        /// #580), beside its fit, so the inventory is the union of the backdrops' — this class lists none of its
        /// own since the savanna moved.
        /// </para>
        /// <para>
        /// Sea and Storm are absent on purpose. The storm draws no ground at all (<c>StormClouds.fx</c> is the
        /// cloud itself, and the island in it stands on nothing a shadow could land on), and the sea is water:
        /// a shadow inside its Fresnel, foam and subsurface terms is a look decision of its own rather than a
        /// line, and one nobody has asked for. The six sky-replacing scenes besides the Moon have no sun over the horizon
        /// and the gate already skips them.
        /// </para>
        /// </summary>
        private void RegisterShadowReceivers()
        {
            List<Effect> effects = new();

            //Every backdrop's own, stated beside its fit (#580)
            foreach (Backdrop backdrop in _backdrops)
                if (backdrop != null) effects.AddRange(backdrop.ShadowReceivers);

            _shadowReceivers = new ShadowReceiver[effects.Count];
            for (int i = 0; i < effects.Count; i++)
            {
                _shadowReceivers[i] = new ShadowReceiver(effects[i]);
                _shadowReceivers[i].Disable();
            }
        }

        /// <summary>
        /// The two cities' sun shadows (#471), registered in one copy for every host: <paramref name="city"/>'s
        /// <see cref="SceneConfig.Shadows"/> over its street level (<see cref="CitySceneConfig.BaseY"/>), the box reaching
        /// <see cref="CitySceneConfig.SHADOW_BELOW"/> under it and <see cref="CitySceneConfig.SHADOW_ABOVE"/> over it. Called
        /// once at load by the Game, the Testbed and the map editor, each with the config its towers are built from; a host
        /// that does not call it gets no map in either city, its casters never run, and nothing in the frame says why.
        /// <para>
        /// Both kinds are registered. The neon city's sun is under <c>SHADOW_MIN_SUN_HEIGHT</c>, so it costs nothing and the
        /// day/night decision stays in that one gate rather than being restated here as "the city only".
        /// </para>
        /// <para>
        /// No receiver is handed in. <c>CityStreets.fx</c> carried one for a session and it came back out: the towers receive
        /// through the shared instanced effect (#470), and a street-level capture showed the pavement barely moving between
        /// <c>shadow=0</c> and <c>shadow=1</c>, because the occupancy term the street already shades a canyon by reads as
        /// shadowed at every sun height ("The city's shadows" in <c>docs/rendering.md</c>).
        /// </para>
        /// </summary>
        public void SetHostCityShadows(CitySceneConfig city)
        {
            SetHostShadowScene(SceneKind.City, city.Shadows, city.BaseY, CitySceneConfig.SHADOW_BELOW,
                CitySceneConfig.SHADOW_ABOVE);
            SetHostShadowScene(SceneKind.NeonCity, city.Shadows, city.BaseY, CitySceneConfig.SHADOW_BELOW,
                CitySceneConfig.SHADOW_ABOVE);
        }

        /// <summary>
        /// Gives a <b>host-owned</b> backdrop a sun shadow map (#471): its dials, where its ground sits and how
        /// far the map's box must reach below and above it, plus whatever of the host's effects receive. Called
        /// once at load, never per frame.
        /// <para>
        /// <b>The city is why this exists and is the only caller today</b>, through <see cref="SetHostCityShadows"/>. It is the one backdrop this
        /// renderer does not own — <see cref="GetSceneConfig"/> answers <c>null</c> for it, its towers are the
        /// host's <see cref="InstancedModelRenderer"/>s and <c>CityStreets.fx</c> is loaded by the host — so
        /// all three parts of a shadow live outside this file. Everything after the registration is the same
        /// path the other ten take: the same map, the same fit, the same filter.
        /// </para>
        /// <para>
        /// The casters are still the host's own business, through <c>DrawShadowMaps</c>'s <c>extraCasters</c>,
        /// exactly as the island, the gun and the forest's wood already are.
        /// </para>
        /// </summary>
        /// <param name="scene">The backdrop. Called once per kind — the city and the neon city are two.</param>
        /// <param name="shadows">Its dials. <see cref="ShadowConfig.Strength"/> 0 leaves it without a map.</param>
        /// <param name="groundY">Where its ground sits in world Y — the street level, for the city.</param>
        /// <param name="below">How far under that the map's box must reach.</param>
        /// <param name="above">And how far over it: the tallest thing that casts, which for the city is a
        /// tower.</param>
        /// <param name="receivers">The host's own effects that include <c>Shadows.fxh</c>.</param>
        public void SetHostShadowScene(SceneKind scene, ShadowConfig shadows, float groundY, float below,
            float above, params Effect[] receivers)
        {
            _hostShadowScenes[scene] = new HostShadowScene(shadows, groundY, below, above);

            if (receivers == null || receivers.Length == 0) return;

            //Appended rather than rebuilt: the load-time list is this renderer's own inventory and a host's
            //effects join it. Two registrations of the same scene (the city and the neon city share a street
            //shader) would otherwise push the same effect twice a frame, which is harmless but is a lie about
            //what the array is, so an effect already in it is skipped.
            for (int i = 0; i < receivers.Length; i++)
            {
                if (receivers[i] == null) continue;

                ShadowReceiver receiver = new(receivers[i]);
                if (!receiver.IsValid || Registered(receivers[i])) continue;

                Array.Resize(ref _shadowReceivers, _shadowReceivers.Length + 1);
                _shadowReceivers[^1] = receiver;
                _shadowReceivers[^1].Disable();
                _hostReceiverEffects.Add(receivers[i]);
            }

            bool Registered(Effect effect) => _hostReceiverEffects.Contains(effect);
        }

        private readonly List<Effect> _hostReceiverEffects = new();

        //The questions about a SceneKind that are facts of the KIND are answered by SceneCatalog since #580, one
        //table with a row per member instead of five parallel ones here. These forwarders keep every existing
        //caller compiling unchanged; new code may ask the catalog directly.

        /// <summary>Forwards to <see cref="SceneCatalog.ReplacesSky"/>, where the classification and its reasoning live.</summary>
        public static bool ReplacesSky(SceneKind kind) => SceneCatalog.ReplacesSky(kind);

        /// <summary>Forwards to <see cref="SceneCatalog.IsSolidTerrainScene"/>, where the classification and its reasoning live.</summary>
        public static bool IsSolidTerrainScene(SceneKind kind) => SceneCatalog.IsSolidTerrainScene(kind);

        /// <summary>Forwards to <see cref="SceneCatalog.OpenBelow"/>: the complement of <see cref="IsSolidTerrainScene"/>.</summary>
        public static bool OpenBelow(SceneKind kind) => SceneCatalog.OpenBelow(kind);

        /// <summary>How many <see cref="SceneKind"/>s there are; forwards to <see cref="SceneCatalog.Count"/>.</summary>
        public static int SceneCount => SceneCatalog.Count;

        /// <summary>The next scene in the enum, wrapping; forwards to <see cref="SceneCatalog.NextScene"/>.</summary>
        public static SceneKind NextScene(SceneKind kind) => SceneCatalog.NextScene(kind);

        /// <summary>The scene's display name; forwards to <see cref="SceneCatalog.DisplayName"/>.</summary>
        public static string SceneName(SceneKind kind) => SceneCatalog.DisplayName(kind);

        /// <summary>Parses a <c>scene=</c> spelling; forwards to <see cref="SceneCatalog.TryParse"/>.</summary>
        public static bool TryParseScene(string name, out SceneKind kind) => SceneCatalog.TryParse(name, out kind);

        /// <summary>Whether a scene's own light rig moves with time; forwards to <see cref="SceneCatalog.AnimatesLightRig"/>.</summary>
        public static bool AnimatesLightRig(SceneKind kind) => SceneCatalog.AnimatesLightRig(kind);

        #region The questions about a scene, asked of its backdrop

        /// <summary>
        /// The sun a scene states for itself, overriding both the dome's and the shared domeless one, and false
        /// for every scene that takes one of those. Only the Moon and the Big Top do: the Big Top's is its spot rig's key (the
        /// canvas hides any sun), and the Moon's (#508) stands LOW, because the
        /// Apollo photograph is long black shadows off every rock and a black crescent in every crater, and the
        /// 35 degrees every domeless scene shares draws those as slivers. <see cref="SkyLightRig"/> asks this
        /// after choosing between the dome's sun and the domeless one, so the island, the cluster, the terrain
        /// and the Earth's phase all answer the one direction.
        /// </summary>
        public bool TryGetSunDirection(SceneKind kind, out Vector3 direction)
        {
            if (BackdropFor(kind) is { } backdrop) return backdrop.TryGetSunDirection(out direction);

            direction = default;
            return false;
        }

        /// <summary>
        /// The light rig a scene states for itself instead of taking the sky dome's, and false when it takes
        /// the dome's like every other one. The <b>sky-replacing</b> scenes state one as a group — space, the
        /// dream and the cavern (<see cref="ReplacesSky"/>) — each with its own colours, and they have to: they
        /// draw no dome, so a dome-derived rig would be a lie — and the specific lie is expensive, because the
        /// darkest dome halves the sun through the key tint and takes the metallic drain beads with it. See
        /// <see cref="SpaceLightingConfig"/> for the argument in full; it was written when space was the only
        /// one and this doc went on saying so for two scenes longer than it was true.
        /// <para>
        /// The caller applies this in its own <c>ApplySkyLighting</c> in place of the four dome-derived
        /// values, and everything else there — the key light's position, the renderers it walks — is unchanged.
        /// </para>
        /// <para>
        /// <b>One of them moves: the aurora's</b> (<see cref="AnimatesLightRig"/>), whose back light follows its
        /// curtains' breath (#963), so <paramref name="wallClock"/> is read there and nowhere else. Every other rig
        /// is a constant of its config and ignores it.
        /// </para>
        /// </summary>
        /// <param name="kind">The scene asked about.</param>
        /// <param name="wallClock">Wall-clock seconds, the clock <see cref="AuroraGlowColor"/> and the scene's
        /// own sky run on — only an animated rig reads it.</param>
        /// <param name="rig">The scene's own rig, when it states one.</param>
        public bool TryGetLightRig(SceneKind kind, float wallClock, out SceneLightRig rig)
        {
            if (BackdropFor(kind) is { } backdrop) return backdrop.TryGetLightRig(wallClock, out rig);

            rig = default;
            return false;
        }

        /// <summary>
        /// Somewhere in this scene worth looking at, and how to stand to see it (#289) — the answer to "show
        /// the player the PLACE", which <c>ChapterIntro</c> asks once at the top of every new chapter.
        /// <para>
        /// <b>Every scene answers, and that is the point of the table rather than an accident of it.</b> The
        /// establishing shot it feeds used to look across the island's far rim on a rolled bearing whatever
        /// the backdrop was, which is a fair shot of a sea and a poor one of a volcano — the cone was as
        /// likely to be behind the camera as in front of it. Half of these scenes have a real landmark and
        /// name it (the crater, the campfire, Phobos, the planet); the other half are the same in every
        /// direction, and for those the honest answer is not "no viewpoint" but "any bearing, at THIS
        /// distance and THIS height" — a meadow wants a low, close look at the flowers and the mountains a
        /// far, raised one at the peaks, and getting that wrong is most of what made the old shot generic.
        /// </para>
        /// <para>
        /// <paramref name="bearing"/> is the caller's own roll, used by the scenes with nothing fixed to
        /// point at and ignored by the ones that have. Figures come off each scene's config wherever the
        /// scene has one, so a feature moved in code moves the viewpoint with it instead of leaving it
        /// pointing where the feature used to be.
        /// </para>
        /// </summary>
        /// <returns>Always true today. It is a Try so that a scene added without a viewpoint is a shot that
        /// falls back to the old generic sweep rather than one that throws or frames the void — the same
        /// safe-default reasoning <c>BallKinds.Removable</c> states for its own "everything but" default.</returns>
        public bool TryGetViewpoint(SceneKind kind, float bearing, out SceneViewpoint viewpoint)
        {
            if (BackdropFor(kind) is { } backdrop) return backdrop.TryGetViewpoint(bearing, out viewpoint);

            switch (kind)
            {
                //THE TWO CITIES LOOK DOWN, and they are the only ones here that do. Everything else in this
                //table is on or above the horizon; the city's own subject is the one thing under it — the
                //arena hangs over a canyon whose towers rise a hundred units out of the street, which is the
                //single fact about this backdrop a player standing on the island cannot see. The shot looks at
                //that street (CitySceneConfig.BaseY, -100 since #399; it looked 50 units under it at -150 while
                //the towers still ran down to -420). Stated in figures rather than read off a config because the
                //city is the CALLER's: this class draws none of it and holds no CitySceneConfig (see
                //ApplyConfig's own case for it).
                case SceneKind.City:
                    viewpoint = new SceneViewpoint(AtBearing(bearing, 55f, -100f), 2.0f, 34f, 135f, "the canyon");
                    return true;

                //The neon city is that same canyon after dark, and what is worth the look is the LIT
                //roofline at the top of the shaft rather than the drop down it — a dark shaft photographs as
                //nothing at night, and the windows are the whole of what this variant is.
                case SceneKind.NeonCity:
                    viewpoint = new SceneViewpoint(AtBearing(bearing, 100f, 24f), 2.0f, 10f, 160f, "the neon roofline");
                    return true;

                default:
                    viewpoint = default;
                    return false;
            }
        }

        //A point out from the arena on a bearing, at a height. The arena is at the world origin, so this is
        //the whole of the conversion — see SceneViewpoint's own remarks.
        internal static Vector3 AtBearing(float bearing, float radius, float y) =>
            new(MathF.Cos(bearing) * radius, y, MathF.Sin(bearing) * radius);

        /// <summary>
        /// The space scene's planetshine, as a scene point light the caller can drop into a slot: the light the
        /// planet throws back onto the island's flank. False when there is no planet, no planetshine or the
        /// scene is not space.
        /// <para>
        /// A point light rather than more ambient, deliberately. Ambient is directionless, so raising it to get
        /// a coloured flank flattens the whole scene instead; and a real light also puts a highlight back into
        /// the drain's gold beads, which being metallic have almost nothing but reflections to show. It stands
        /// far enough off that the falloff barely varies across the island, so it reads as directional.
        /// </para>
        /// </summary>
        public bool TryGetSpacePlanetshine(SceneKind kind, out Vector3 position, out Vector3 color, out float range)
        {
            if (kind == SceneKind.Space) return _space.TryGetPlanetshine(out position, out color, out range);

            position = Vector3.Zero;
            color = Vector3.Zero;
            range = 0f;
            return false;
        }

        /// <summary>
        /// The Moon scene's earthshine, as a scene point light the caller can drop into a slot — the space
        /// planetshine's argument restated for the Earth: a real light rather than more ambient, so it is
        /// directional and the metallic drain beads get a highlight out of it, standing far enough off along
        /// the Earth's own direction that it reads as parallel light. False when there is no Earth, no
        /// earthshine or the scene is not the Moon.
        /// </summary>
        public bool TryGetMoonEarthshine(SceneKind kind, out Vector3 position, out Vector3 color, out float range)
        {
            if (kind == SceneKind.Moon) return _moon.TryGetEarthshine(out position, out color, out range);

            position = Vector3.Zero;
            color = Vector3.Zero;
            range = 0f;
            return false;
        }

        /// <summary>
        /// The active configuration of one of the self-lit scenes — what a level saves as its scene. Returns
        /// null for <see cref="SceneKind.City"/>/<see cref="SceneKind.NeonCity"/>, whose config lives outside
        /// the renderer (the caller owns the <see cref="CitySceneConfig"/>).
        /// </summary>
        public SceneConfig GetSceneConfig(SceneKind kind) => BackdropFor(kind)?.Config;

        /// <summary>
        /// Whether Mars's ground draws the rover's ruts (#745) at this tier: its full program's only, so not where the tier
        /// drops the scene detail (<see cref="SceneDetail"/>). The chapter intro shoots them only where they are drawn (#1115).
        /// </summary>
        public bool MarsDrawsTracks => _mars.DrawsTracks;

        /// <summary>
        /// How high <paramref name="kind"/>'s roof stands straight over (<paramref name="x"/>, <paramref name="z"/>), or
        /// infinity under an open sky (<see cref="Backdrop.RoofAbove"/>): where the ceiling plate's cables end (#896). Both
        /// roofs are drawn without depth, so a cable that ran on would be drawn across the rock or the canvas.
        /// </summary>
        public float RoofAbove(SceneKind kind, float x, float z) => BackdropFor(kind)?.RoofAbove(x, z) ?? float.PositiveInfinity;

        /// <summary>
        /// The storm's lightning envelope at a wall-clock time: 0 between strikes, rising to 1 at a
        /// strike's peak. <b>A pure function of the clock with no state at all</b>, exactly as
        /// <see cref="VolcanoEruption"/> is and for the same reason — the Game, the Testbed and the map
        /// editor then all see the same strike at the same second, nothing has to be saved or synchronised,
        /// and (the reason it is <c>public</c>) a sound can hang off it without owning the schedule.
        /// <para>
        /// The shape is a flash and not a burst: a near-instant attack, a fast decay, and a <b>flicker</b>
        /// over the whole envelope, because real lightning is a train of return strokes and that stutter is
        /// most of what says "lightning" rather than "a light being switched on". Each strike's moment
        /// within its period and its size are hashed off the period's own index, so it never becomes a
        /// metronome — the volcano's own rule.
        /// </para>
        /// <para>
        /// <b>When</b> a strike goes off is all this says, and it stays a pure function of the clock. <b>Where</b>
        /// it goes off has read the camera since #750: the strike is taken among the cells the scene was last drawn
        /// looking at, so that a player sees its channel, and held for the length of the strike.
        /// </para>
        /// </summary>
        public float StormFlash(float time) => _storm.Flash(time);

        /// <summary>
        /// The storm's flash as a scene point light the caller can drop into a slot — the Moon's earthshine
        /// and the space planetshine's own recipe, and the answer to "how does a flash reach the arena when
        /// the deck throwing it is out of the play frame".
        /// <para>
        /// <b>A lamp far along −Y, not a rig override.</b> At this distance <c>dot(N, L)</c> is ≈ 1 on every
        /// downward-facing normal and ≈ 0 on every upward one, which is precisely "the deck below flashed":
        /// the undersides of the balls, the island's coping and the gun's carriage catch it and their tops
        /// keep the dome. It is additive over the dome's own rig by construction, is pushed every frame by
        /// both hosts already, and reaches every instanced surface through the shared effect — including the
        /// drain's gold beads, which have almost nothing but reflections to show.
        /// </para>
        /// <para>
        /// <b>⚠ The range must comfortably exceed the distance or the lamp arrives as literally nothing</b>:
        /// the shader's attenuation is <c>saturate(1 − dist/range)²</c>, which is exactly 0 at
        /// <c>dist ≥ range</c>. Hence the planetshine's 3× recipe, which puts the attenuation at 4/9 over
        /// the arena and varies it by a few per cent across it.
        /// </para>
        /// </summary>
        public bool TryGetStormFlash(SceneKind kind, float time, out Vector3 position, out Vector3 color, out float range)
        {
            if (kind == SceneKind.Storm) return _storm.TryGetFlash(time, out position, out color, out range);

            position = Vector3.Zero;
            color = Vector3.Zero;
            range = 0f;
            return false;
        }

        /// <summary>
        /// A unit direction from elevation above the horizon and azimuth from +Z towards +X, both in
        /// degrees — <see cref="SkyDome"/>'s own <c>SUNS</c> convention (see its <c>DomeNumber</c> setter),
        /// reused here so Mars's moons are placed the same designer-facing way a dome's sun is.
        /// </summary>
        internal static Vector3 DirectionFromElevationAzimuth(float elevationDegrees, float azimuthDegrees)
        {
            float elevation = MathHelper.ToRadians(elevationDegrees);
            float azimuth = MathHelper.ToRadians(azimuthDegrees);
            float horizontal = MathF.Cos(elevation);

            return new Vector3(horizontal * MathF.Sin(azimuth), MathF.Sin(elevation), horizontal * MathF.Cos(azimuth));
        }

        #region The scenes' public queries: the volcano's, the strange scenes' things, the staged events (#580 moved their bodies)

        /// <summary>
        /// The volcano's ground height at a world point, for a host laying a camera path over the cone (the
        /// chapter intro's prologue, #530): <see cref="TerrainMirror.Volcano(float, float, VolcanoSceneConfig)"/> on the live config. The
        /// scoria clinker is missing from it by that mirror's own argument, so a path wants a clearance of a
        /// few units more than the picture suggests.
        /// </summary>
        public float VolcanoGroundHeight(float x, float z) => _volcano.GroundHeight(x, z);

        #region Where the strange scenes' things stand (#559)

        //The chapter intro's prologue (#559) takes each shot of ONE concrete thing a scene builds, and some of
        //the scenes build theirs in a shader: the dream's glass solids and orbs, the icesheet's crevasses and
        //pressure front (the cavern's hall is CPU geometry, CavernChamber, #958). These are the host copies of the shaders'
        //own placement, kept in step by hand exactly as StormCellPosition is with StormClouds.fx — a camera
        //aimed where the shader does not draw frames empty sky. Nothing here runs per frame; the intro asks
        //once when it begins.

        /// <summary>How many glass solids <c>Dream.fx</c> draws (its <c>SHAPE_COUNT</c>, held to it by
        /// DreamSolidsSourceTests).</summary>
        public const int DREAM_SOLID_COUNT = 12;

        /// <summary>How many soft orbs <c>Dream.fx</c> draws (its <c>ORB_COUNT</c>).</summary>
        public const int DREAM_ORB_COUNT = 7;

        /// <summary>
        /// Where the dream's glass solid <paramref name="index"/> stands at a wall-clock time on
        /// <paramref name="shapes"/> (the live config's is <see cref="GetSceneConfig"/>'s): <c>Dream.fx</c>'s
        /// <c>ShapeCenter</c>, with <paramref name="bound"/> the radius its march is gated on (the solid's own radius
        /// × <c>SHAPE_BOUND_IN_RADII</c>), which the morph never leaves. Static and pure, so the intro's shots can be
        /// rolled without a device.
        /// </summary>
        public static Vector3 DreamSolidCenter(DreamShapesConfig shapes, int index, float time, out float bound) =>
            DreamBackdrop.SolidCenter(shapes, index, time, out bound);

        /// <summary>
        /// Where the dream's soft orb <paramref name="index"/> stands at a wall-clock time — <c>Dream.fx</c>'s
        /// orb loop — and its glow radius. An orb is a closest-approach gaussian with no surface, so a lens
        /// near it is inside light, not inside geometry.
        /// </summary>
        public Vector3 DreamOrbCenter(int index, float time, out float radius) => _dream.OrbCenter(index, time, out radius);

        /// <summary>
        /// The cavern's hall (#958): its shell, its lake's bed and where every formation, crystal and shaft stands, built on
        /// the CPU when this renderer was made (waited for, if a caller asks before the build is done). The chapter intro
        /// places its lenses against it and asks it how far a point stands from rock.
        /// </summary>
        public CavernChamber CavernChamber => _cavern.Chamber;

        /// <summary>A cavern crystal cluster's colour (linear), on the config's cyan-magenta axis at its hue.</summary>
        public Vector3 CavernClusterColor(CavernCluster cluster) => _cavern.ClusterColor(cluster);

        /// <summary>
        /// The cavern's clusters whose light reaches the arena (#958), for <see cref="SceneLights"/>: their positions, this
        /// frame's colours and ranges, at most <paramref name="max"/>. Answers how many; none until the hall is built.
        /// </summary>
        public int CavernArenaLights(float time, Vector3[] position, Vector3[] colour, float[] range, int max) =>
            _cavern.ArenaLights(time, position, colour, range, max);

        /// <summary>How many cumulus cells the storm's field was built with.</summary>
        public int StormCellCount => _storm.CellCount;

        /// <summary>The height a strike's channel is halfway down, in a cell whose base stands at
        /// <paramref name="baseY"/> and which is <paramref name="height"/> tall (<see cref="StormCell"/>'s foot and height):
        /// what a lens framing the strike looks at. The channel leaves its cell part-way up it and dives to below its
        /// base (#750).</summary>
        public static float StormBoltMiddleY(float baseY, float height) => StormBackdrop.BoltMiddleY(baseY, height);

        /// <summary>
        /// Storm cell <paramref name="index"/> at a wall-clock time: its foot (the middle of its base, where
        /// <c>StormCellPosition</c> has carried it), its radius and its height. A puff stands up to
        /// the radius × 1.58 out from the middle (the ring plus its own disc) and up to the height plus
        /// about half the radius above the foot — the body a lens has to keep out of.
        /// </summary>
        public Vector3 StormCell(int index, float time, out float radius, out float height) =>
            _storm.Cell(index, time, out radius, out height);

        #endregion

        /// <summary>
        /// A terrain scene's effect and its CPU mirror on the live config, for the Testbed's <c>mirrorcheck</c>
        /// (#590): the effect carries a <c>HeightProbe</c> technique (<c>HeightProbe.fxh</c>) that writes the
        /// shader's own height at a world XZ, and <paramref name="mirror"/> is the <see cref="TerrainMirror"/>
        /// field that claims to copy it. False for a scene with no mirror. Nothing in a frame calls this.
        /// </summary>
        public bool TryGetTerrainProbe(SceneKind scene, out Effect effect, out Func<float, float, float> mirror)
        {
            if (BackdropFor(scene) is { } backdrop) return backdrop.TryGetTerrainProbe(out effect, out mirror);

            effect = null;
            mirror = null;
            return false;
        }

        /// <summary>
        /// The Grid's solids as boxes on the floor, in the order they were placed, for a host framing a camera
        /// on one (the chapter intro's prologue, #559). Empty until the Grid's config has been applied.
        /// </summary>
        public IReadOnlyList<GridSolid> GridSolids => _grid.Solids;

        /// <summary>The Grid's landmark ring as a shape (#559); false when the config has none.</summary>
        public bool TryGetGridRing(out GridRing ring) => _grid.TryGetRing(out ring);

        /// <summary>
        /// How hard the volcano is erupting at a wall-clock time, 0 between bursts and up to 1 at the peak of
        /// one. A function of the clock, and of nothing else but a burst an intro cued (<see cref="CueVolcanoBurst"/>),
        /// so the game, the Testbed and the map editor all see the same eruption at the same second, and so a
        /// burst can drive the jets, the plume and the crater's light off ONE figure rather than three that drift
        /// apart.
        /// <para>
        /// The schedule is irregular by construction: each period contains one burst, but where in the period
        /// it starts and how big it is are hashed off the period's own index, so the eruption never becomes a
        /// metronome — the failure a fixed interval always ends in, and the one #219's lightning has to solve
        /// too. The envelope is a fast attack and a long decay, which is the shape of the thing: a volcano
        /// goes off and then subsides. <b>Light first, sound a beat behind</b>: the boom rides
        /// <see cref="TryGetSceneEvent"/> off the same schedule.
        /// </para>
        /// </summary>
        public float VolcanoEruption(float time) => _volcano.Eruption(time);

        /// <summary>
        /// One burst of the volcano at <paramref name="onset"/>, at its full size, for a shot cut to meet it (#975,
        /// the Eruption chapter's intro); the natural bursts that would start between <paramref name="now"/> and a
        /// while after it give way. See <see cref="VolcanoLava.CueBurst"/>.
        /// </summary>
        public void CueVolcanoBurst(float now, float onset) => _volcano.Lava.CueBurst(now, onset);

        /// <summary>
        /// Cues the desert's featured scorpion (#966), or its featured beetle (#1110), to come up out of the sand at
        /// <paramref name="at"/> (world XZ) at <paramref name="onset"/> on the scene's clock, walking along <paramref name="yaw"/>:
        /// the chapter intro's close shots, which call this on every frame of the shot to keep the creature on the intro's own
        /// clock. An onset in the past has it walking already.
        /// </summary>
        public void CueDesertCritter(Vector2 at, float yaw, float onset, bool scorpion = true) => _desert.Critters.Feature(at, yaw, onset, scorpion);

        /// <summary>
        /// Where the desert's featured scorpion (or beetle) cued at <paramref name="at"/> along <paramref name="yaw"/>
        /// (<see cref="CueDesertCritter"/>) stands <paramref name="sinceOnset"/> seconds after its onset (#1110): its foot on
        /// the sand of <paramref name="config"/>, held at its burrow before it comes up and where it went back in after. A pure
        /// function of the clock, as its life is, so a shot can keep it in frame through its walk.
        /// </summary>
        public static Vector3 DesertFeatureAt(Vector2 at, float yaw, float sinceOnset, DesertSceneConfig config, bool scorpion = true)
        {
            DesertCritters.TryFeaturePose(at, yaw, 0f, Math.Clamp(sinceOnset, 0f, DesertFeatureSeconds(scorpion)),
                (x, z) => TerrainMirror.Desert(x, z, config), out DesertCritters.Pose pose, scorpion);
            return pose.Position;
        }

        /// <summary>The featured scorpion's (or beetle's) whole life from its onset, seconds: up out of the sand, its walk, and back
        /// in (#1110).</summary>
        public static float DesertFeatureSeconds(bool scorpion = true) =>
            DesertFeatureWalkEnds(scorpion) + DesertCritters.BURROW_SECONDS;

        /// <summary>When the featured scorpion's (or beetle's) walk ends and it starts to dig back in, seconds from its onset.</summary>
        public static float DesertFeatureWalkEnds(bool scorpion = true) =>
            DesertCritters.EMERGE_SECONDS + DesertCritters.FeatureWalkSeconds(scorpion);

        /// <summary>How long the featured scorpion (or beetle) takes to come up out of the sand, seconds from its onset.</summary>
        public const float DESERT_FEATURE_EMERGE_SECONDS = DesertCritters.EMERGE_SECONDS;

        /// <summary>
        /// Cues the space scene's saucer (#1117) to pass with its middle at <paramref name="point"/> at <paramref name="closest"/>
        /// on the scene's clock, on a straight run along its loop's way round, and to rejoin the loop after: the chapter intro's
        /// still shot of the planet, which the craft crosses close to the lens, and which calls this on every frame of it. A cue
        /// replaces the one before it, and the loop keeps the phase the last one turned it to; see <c>SaucerPass</c>.
        /// </summary>
        public void CueSpaceSaucer(Vector3 point, float closest) => _space.CueSaucer(SaucerPass.Through(point, closest));

        /// <summary>
        /// The event this scene has staged on its own clock at <paramref name="time"/>, described as the
        /// <b>sound</b> needs it rather than as the light does (#219's thunder, #223's eruption boom): which
        /// event it is, when its LIGHT began, where it happened and how big it is. False for the fifteen
        /// scenes that stage nothing.
        /// <para>
        /// <b>The caller tells one event from the next by <see cref="SceneEvent.Index"/> and never by
        /// watching the envelope.</b> Both envelopes flicker within a single event on purpose — the strike
        /// has return strokes and the eruption has its own shape — so an edge detector on the brightness
        /// would fire several times for one strike and hear thunder as a stutter.
        /// </para>
        /// <para>
        /// It reports the <b>onset of the light</b> and not of the sound, because the delay between the two
        /// is what says how far away the event is, and that is the caller's arithmetic: distance over the
        /// speed of sound. Both figures come out of the same schedule the light rides
        /// (<c>StormStrikeSchedule</c>, <c>VolcanoBurstSchedule</c>), so a flash and its thunder cannot name
        /// two different strikes.
        /// </para>
        /// </summary>
        public bool TryGetSceneEvent(SceneKind kind, float time, out SceneEvent staged)
        {
            if (BackdropFor(kind) is { } backdrop) return backdrop.TryGetSceneEvent(time, out staged);

            staged = default;
            return false;
        }

        //A deterministic hash of a small integer, for the eruption schedule and the storm's strikes
        //(StormBackdrop and VolcanoBackdrop call it). A sine hash is fine here where it would not be in a shader: it runs on
        //one CPU with one rounding, and its argument stays small.
        internal static float Hash01(float n)
        {
            float s = MathF.Sin(n * 12.9898f) * 43758.5453f;
            return s - MathF.Floor(s);
        }

        /// <summary>
        /// A light on the ground that lights the underside of the cloud deck, for the hosts to hand to
        /// <see cref="CloudField.SetGroundGlow"/> every frame (#509): the volcano's crater, swelling with each
        /// burst off the same <see cref="VolcanoEruption"/> figure the jets, the plume and the crater's lamp
        /// ride, so the cloud flares with them. False for every scene with nothing burning under its sky, and
        /// for the volcano with <see cref="VolcanoSceneConfig.DeckGlow"/> at zero.
        /// </summary>
        /// <param name="time">The same wall clock the host feeds <see cref="SceneFrame.Time"/> and the scene lights.</param>
        public bool TryGetGroundGlow(SceneKind kind, float time, out Vector3 position, out Vector3 color, out float range)
        {
            if (BackdropFor(kind) is { } backdrop) return backdrop.TryGetGroundGlow(time, out position, out color, out range);

            position = default;
            color = default;
            range = 1f;
            return false;
        }

        /// <summary>
        /// How many point lights the volcano pushes, capped to the scene-light budget the shaders' arrays are
        /// sized for. Slot 0 is the crater; every other slot rides a river.
        /// </summary>
        public int VolcanoLightCount => _volcano.LightCount;

        /// <summary>
        /// The volcano's flows as figures (#795): the rivers, the vents, the eruption's clock and the lamps that ride the
        /// flows, which every <c>Volcano*</c> query above and below answers from. <see cref="SceneLights"/> reads the
        /// lamps off it, and a host with no renderer builds its own (<see cref="SceneLights.Volcano"/>).
        /// </summary>
        public VolcanoLava VolcanoLava => _volcano.Lava;

        /// <summary>
        /// Whether the volcano draws what stands on the land past its field (#748: the snags, the woods and the village): not
        /// at Low, whose land is its ground alone. The chapter intro shoots the village only where it stands (#1127).
        /// </summary>
        public bool VolcanoCountryDrawn => _volcano.CountryDrawn;

        /// <summary>The big top's real lights (#690): the footlights on the curb that light the island's drum, then the pools
        /// the three island spots throw on its cap - how many, where each is and its colour now, and how far it reaches.
        /// See <see cref="CircusBackdrop.FOOTLIGHT_COUNT"/> and <see cref="CircusBackdrop.POOL_COUNT"/>.</summary>
        public int CircusLightCount => _circus.LightCount;

        /// <inheritdoc cref="CircusLightCount"/>
        public float CircusLightRange(int index) => _circus.LightRange(index);

        /// <inheritdoc cref="CircusLightCount"/>
        public Vector3 CircusLightPosition(int index, float time) => _circus.LightPosition(index, time);

        /// <inheritdoc cref="CircusLightCount"/>
        public Vector3 CircusLightColor(int index, float time) => _circus.LightColor(index, time);

        /// <summary>The volcano's point-light range (quadratic falloff), shared by the crater and the flows.</summary>
        public float VolcanoLightRange => _volcano.LightRange;

        /// <summary>
        /// Where light <paramref name="index"/> stands at a wall-clock time. Slot 0 is the crater and does not
        /// move; every other slot is a <b>flow front travelling downhill</b>, which is the whole reason this
        /// takes a time at all — eight fixed lamps under a scene whose lava visibly moves would read as a lit
        /// set rather than as a burning one.
        /// <para>
        /// Slots 1 and 2 both ride river 0 — the one aimed past the arena — a third of a span apart, so there
        /// is nearly always a front near the play field; the rest take the other rivers in turn. The bearing
        /// mirrors <c>Volcano.fx</c>'s own wander term, so a light sits <i>on</i> its river rather than beside
        /// it: change one and change the other.
        /// </para>
        /// </summary>
        public Vector3 VolcanoLightPosition(int index, float time) => _volcano.LightPosition(index, time);

        /// <summary>
        /// The colour of light <paramref name="index"/> at a wall-clock time. The crater takes the eruption's
        /// envelope on top of its base glow; a flow front swells and dies over its run down the flank, so it
        /// arrives, passes and is gone rather than blinking out when it wraps.
        /// <para>
        /// <b>Everything here is scaled by <see cref="VolcanoSceneConfig.LightStrength"/>, and that is the
        /// readability dial, not a brightness taste.</b> The cluster hangs over this scene with red and orange
        /// balls in it; the dome keeps lighting their tops, and what the ground is allowed to add underneath
        /// has to stay under-light rather than becoming a tint. Turn it up and a red ball stops being one.
        /// </para>
        /// </summary>
        public Vector3 VolcanoLightColor(float time, int index) => _volcano.LightColor(time, index);

        #endregion

        /// <summary>
        /// Points every scene that has a reduced program at it or at its full one — the forest's floor first, whose
        /// measurement this is (ForestBackdrop's pick since #580, with the rest). By <b>technique</b> and not by a
        /// uniform the shader branches on: what the reduced floor gives up is occupancy, and a runtime branch
        /// skips the work while keeping the registers that cost it — measured, a uniform branch saved 0.02 ms
        /// of the 0.60 the separate program saves. See <see cref="SceneDetail"/>.
        /// </summary>
        private void SelectDetailTechniques()
        {
            //The dream's, the cavern's, Mars's, the mountain's, the meadow's and the forest's picks moved into their backdrops
            //with the rest of them (#580)
            foreach (Backdrop backdrop in _backdrops) backdrop?.OnDetailChanged(_sceneDetail);
        }

        /// <summary>
        /// Normalizes a config direction, falling back to <paramref name="fallback"/> for the degenerate zero
        /// vector — these are hand-typed values in a JSON file and in a property grid, where a zero is one
        /// keystroke away, and a NaN direction would take the whole sky with it.
        /// </summary>
        internal static Vector3 SafeNormal(Vector3 direction, Vector3 fallback) =>
            direction.LengthSquared() > 1e-8f ? Vector3.Normalize(direction) : fallback;

        #endregion

        #region The far field (#551)

        //The land past each open-ground scene's own grid, and the fade into the sky: a service since #580
        //(Render/Scenes/FarField.cs), which every terrain draw here and in the backdrops goes through.
        private readonly FarField _farField;

        /// <summary>Where the far ground has become the sky behind it (FarField.fxh's FarFadeToSky). Past the ring's
        /// inner edge everywhere and short of its outer edge, so nothing about where the ring ends can show.</summary>
        public const float FAR_FADE_END = FarField.FAR_FADE_END;

        #endregion

        /// <summary>
        /// States that the host has selected <paramref name="scene"/>: a backdrop that builds itself off the frame (the
        /// cavern's hall, #958) starts its build here, so it is under way while the host loads, and a launch that never
        /// shows the scene builds nothing; the sea's ship and yacht start their passage across the opening view again
        /// (<see cref="SeaTrafficClock"/>, #1125). Cheap to call again. The Game calls it where it sets its scene; the
        /// Testbed and the editor do not (the cavern's queries build its hall themselves, and the sea's vessels keep the wall
        /// clock there, which the Testbed's <c>clock=</c> pins).
        /// </summary>
        public void Prepare(SceneKind scene) => BackdropFor(scene)?.Prepare();

        /// <summary>
        /// Draws the scene's backdrop — its <see cref="Backdrop.Draw"/>, or for space, the dream, the cavern and the big top
        /// at a supersampled frame <c>DrawBackdropAtDisplayResolution</c>, and then its <see cref="Backdrop.DrawBlended"/>. A no-op for
        /// <see cref="SceneKind.City"/>/<see cref="SceneKind.NeonCity"/>, which the caller draws itself. It stands in for the city as the thing the arena glass
        /// shows beneath it; it leaves the alpha-blend / back-face-cull state the rest of the opaque scene wants.
        /// <para>
        /// The two halves in one call, for a host with nothing to draw between them. No executable is such a host: the
        /// Game, the Testbed and the map editor (#1210) all call <see cref="DrawEnvironmentOpaque"/> and
        /// <see cref="DrawEnvironmentBlended"/> themselves, with their own wood and the sky behind the opaque scene between
        /// the two, and lay the island's depth into the frame first where <see cref="EnvironmentFollowsIslandDepth"/> lets
        /// them (#1098).
        /// </para>
        /// <para>
        /// The sky-replacing draws also touch the <b>depth</b> state: space and the dream are backgrounds
        /// rather than geometry, so they draw with <see cref="DepthStencilState.None"/>; the cavern's hall is
        /// meshes that write depth (into its own target under supersampling, then the scene's through
        /// <see cref="Backdrop.DrawDepth"/>); the Moon writes depth with its terrain and then reads it under its
        /// sky quad (<see cref="DepthStencilState.DepthRead"/>) — and every one of them restores
        /// <see cref="DepthStencilState.Default"/> on the way out.
        /// </para>
        /// </summary>
        public void DrawEnvironment(SceneKind scene, in SceneFrame frame, RenderTarget2D sceneTarget = null)
        {
            DrawEnvironmentOpaque(scene, frame, sceneTarget);
            DrawEnvironmentBlended(scene, frame);
        }

        /// <summary>
        /// The first half of <see cref="DrawEnvironment"/> (#1098): the backdrop's <see cref="Backdrop.Draw"/> (through the
        /// display-resolution target where it asks for one) and its <see cref="Backdrop.DrawDepth"/>. Everything in it
        /// writes depth, or is a sky-replacing scene's own whole frame. A host draws its own opaque scatter after it (the
        /// wood), then <see cref="DrawEnvironmentBlended"/>; a host with nothing to draw between the two calls
        /// <see cref="DrawEnvironment"/>. A no-op for the two cities.
        /// </summary>
        public void DrawEnvironmentOpaque(SceneKind scene, in SceneFrame frame, RenderTarget2D sceneTarget = null)
        {
            //The scenes that are their own Backdrop (#580) draw through it. Four whose backdrop is the whole frame (space,
            //the dream, the cavern, the big top) get shaded at the back buffer's own size and scaled up, space all but its
            //stars; every other scene draws straight into whatever the caller bound. See DrawBackdropAtDisplayResolution
            //for what that trades and why it is these four.
            Backdrop backdrop = BackdropFor(scene);
            if (backdrop != null)
            {
                if (sceneTarget != null && SupersampleFactor > 1 && BackdropsAtDisplayResolution && backdrop.DrawsAtDisplayResolution)
                    DrawBackdropAtDisplayResolution(backdrop, frame, sceneTarget);
                else
                {
                    //The display-resolution target is let go as soon as a frame does not use it: the cavern's (four samples, a
                    //depth buffer) is about 340 MB at 3840x1600, and a drop to ssaa 1 or another scene keeps none of it
                    ReleaseBackdropTarget();
                    backdrop.Draw(frame);
                }

                //Into the bound target either way, which is the scene target with its depth (#755)
                backdrop.DrawDepth(frame);
            }
        }

        /// <summary>
        /// The second half of <see cref="DrawEnvironment"/> (#1098): the backdrop's <see cref="Backdrop.DrawBlended"/>, from
        /// the first thing the scene draws without writing depth to its end. After <see cref="DrawEnvironmentOpaque"/> and
        /// after everything it is blended over — the host's own opaque scatter, and the sky: the gap between the two
        /// halves is where a sky drawn after the opaque scene belongs. A no-op for a scene with nothing of the kind, and
        /// for the two cities.
        /// </summary>
        public void DrawEnvironmentBlended(SceneKind scene, in SceneFrame frame) => BackdropFor(scene)?.DrawBlended(frame);

        /// <summary>
        /// Whether the outback's heat shimmer at the skyline is drawn (#1135, <see cref="DrawHorizonRefraction"/>): the host's
        /// tier. The Game sets it from its quality preset (High and Ultra); on until a host says otherwise, so the Testbed
        /// draws it and prices it with its <c>outback=</c> dial. A phone and a multisampled scene target never draw it
        /// whatever this says (<see cref="DrawHorizonRefraction"/>).
        /// </summary>
        public bool HorizonShimmer { get; set; } = true;

        /// <summary>
        /// The passes of <paramref name="scene"/> that read the frame drawn so far through <paramref name="pipeline"/>'s grab
        /// (<see cref="Backdrop.DrawRefraction"/>): the outback's heat shimmer (#1135), which bends the skyline in a strip the
        /// depth test keeps beyond the plain's last fade. A no-op for every other scene, below the tier
        /// (<see cref="HorizonShimmer"/>), on a phone, and on a multisampled scene target (the Testbed's <c>ssaa=1</c>, or the
        /// Game's at High under an <c>ssaa=1</c> override), as <see cref="EnvironmentFollowsIslandDepth"/> is: leaving a
        /// multisampled target resolves it, its far mark averaged into its colour before the copy can weigh the one by the
        /// other, and a near silhouette in the strip would thicken towards the near colour even where nothing moves
        /// (<c>SampleSceneFar</c> in Tonemap.fx).
        /// <para>
        /// <b>Where a host calls it</b>: with the scene target bound, after <see cref="DrawEnvironmentBlended"/> and the sky
        /// behind the opaque scene, and before the island's colour. Everything the strip may show (the far plain, the far
        /// formations, the sky) is in the frame by then and everything that must stand clear of it is drawn after; what is
        /// already in the frame and nearer (the plain, the near formations, the island's laid depth) hides the strip by
        /// depth and is never read into it. From under the ceiling the glass's own copy (#541) is taken after this, so it
        /// holds the shimmer. It puts the device's states back.
        /// </para>
        /// </summary>
        public void DrawHorizonRefraction(SceneKind scene, in SceneFrame frame, PostProcessPipeline pipeline)
        {
            if (!HorizonShimmer || !GraphicsSupport.HorizonShimmer || pipeline?.SceneTarget == null
                || pipeline.SceneTarget.MultiSampleCount > 1) return;

            BackdropFor(scene)?.DrawRefraction(frame, pipeline);
        }

        /// <summary>
        /// Whether a host lays the island's depth into the frame before <paramref name="scene"/>'s environment
        /// (<c>ArenaIsland.DrawIslandDepth</c>) and draws the island itself after it, where it always was (#1098): the
        /// backdrop's <see cref="Backdrop.FollowsIslandDepth"/> (false in the cavern and the dream, which hold why), on a device
        /// and into a target where the pass is taken. True for the two cities, which the host draws itself: towers, roofs
        /// and streets are depth-tested and the island is opaque there.
        /// <para>
        /// <b>Why a host asks.</b> The environment's pixel programs are the dearest in the frame, and the GPU turns away a
        /// pixel behind what earlier draws wrote before its program runs: with the island's depth already in the frame, the
        /// environment is shaded only where the island leaves it showing, and what that saves is what the island covers from the
        /// lens: much from one that looks down on it (the front end's orbit, a level's opening tour, the Testbed's game-mode
        /// camera), little from the Game's play camera, which stands low behind the gun and sees the island as a strip along
        /// the bottom of the frame. The island's colour is drawn where it always was, after the environment, so nothing of the picture
        /// moves: <c>ArenaIsland.DrawIslandDepth</c> has the argument.
        /// </para>
        /// <para>
        /// ⚠ <b>Only on the desktop</b> (<see cref="GraphicsSupport.IslandDepthFirst"/>: a phone never takes it, as it was
        /// never measured to pay on one) <b>and never into a multisampled target</b> (<paramref name="sceneTarget"/>, the
        /// one the frame is drawn into: Medium and Low on Windows, the Testbed at supersampling 1), whatever the scene.
        /// There two frames drawn in one order are not the same picture to the bit, so "no pixel moves" cannot be shown,
        /// and the depth laid first was measured to make the island's top and outline differ by more, mostly by one step
        /// of 255. Without multisampling the two orders are the same picture to the pixel.
        /// </para>
        /// </summary>
        /// <param name="scene">The scene being drawn.</param>
        /// <param name="sceneTarget">The target the scene is drawn into this frame. Passed rather than remembered, for
        /// <see cref="DrawEnvironmentOpaque"/>'s reason.</param>
        public bool EnvironmentFollowsIslandDepth(SceneKind scene, RenderTarget2D sceneTarget) =>
            GraphicsSupport.IslandDepthFirst && sceneTarget.MultiSampleCount <= 1
            && (BackdropFor(scene)?.FollowsIslandDepth ?? true);

        /// <summary>
        /// Whether a host draws the island's colour (<c>ArenaIsland.DrawIsland</c>) right before
        /// <see cref="DrawEnvironmentBlended"/> and not after it (#1267): the sea, whose water writes no depth (#131), so a crest
        /// standing against the island was painted over by the stone behind it, and the platform showed to its foot under every
        /// wave. The sky is in the frame by then and the stone writes its depth either way, so nothing else of the picture
        /// depends on which. False for every other scene, and where no island is drawn (<see cref="TerrainHoleRadius"/> 0).
        /// </summary>
        public bool EnvironmentLapsIsland(SceneKind scene) => BackdropFor(scene)?.LapsIsland ?? false;

        /// <summary>
        /// Draws the foreground weather that belongs after the opaque scene and the cluster — the backdrop's
        /// <see cref="Backdrop.DrawOverlays"/>: falling snow in the mountains and the aurora, blown spray and
        /// spindrift over the sea, drifting ash in the volcano — and on High and Ultra space's saucer's dome of glass
        /// (#1174, <see cref="SaucerFlight.DrawGlass"/>, which says why it is here and what that costs).
        /// Alpha-blended and depth-read (the terrain/water and the cluster occlude the particles behind them)
        /// but writing no depth. A no-op for every other scene.
        /// <para>
        /// The volcano's <i>fountains</i> are deliberately not here: they stand on the far cone, so the
        /// cluster has to occlude them and they belong with the environment (see
        /// <see cref="DrawEnvironment"/>). Only the ash is genuinely in front of everything.
        /// </para>
        /// </summary>
        public void DrawOverlays(SceneKind scene, in SceneFrame frame) => BackdropFor(scene)?.DrawOverlays(frame);

        /// <summary>
        /// Draws the translucent things that <b>stand on the ground</b> — the backdrop's
        /// <see cref="Backdrop.DrawGrounded"/>: the savanna's flames and sparks, the water in the meadow's brook and
        /// pond (#892), whose banks hide its edge and whose shallows show the bed, and the Grid's walls of light (#1116),
        /// which the island painted over where it stood behind one when they were drawn before it. Same states as
        /// <see cref="DrawOverlays"/> (blended, depth-read, no depth write), but a slot of its own, and the reason
        /// is the ceiling's glass: the Game draws this with the setting, before it takes the copy the plate bends
        /// (#541), so a fire seen through the plate is bent with the ground it stands on. As an overlay it came after
        /// the copy and after the plate, which writes no depth — missing from the bent view from under the plate and
        /// painted over the glass unbent from above it (#641, the owner's report). Snow, spray
        /// and ash stay overlays: they fill the air round the lens and are in front of the plate as often as behind
        /// it, and a flake in front of the glass must not be bent (or covered) by it. A no-op for every other scene.
        /// <para>
        /// ⚠ <b>The Game calls it twice a frame</b>, by <see cref="GroundedPart"/> (#1266): with the setting for what stands
        /// behind the arena, and at the frame's close for what stands between the lens and the arena, which the gun and the
        /// cluster would otherwise paint over.
        /// </para>
        /// </summary>
        public void DrawGrounded(SceneKind scene, in SceneFrame frame, GroundedPart part = GroundedPart.All) =>
            BackdropFor(scene)?.DrawGrounded(frame, part);

        /// <summary>
        /// States that the ceiling's glass hangs this frame with its centre at <paramref name="centre"/>, so the
        /// receivers shade what stands under it (#553). <b>Stated per frame, before <see cref="DrawShadowMaps"/></b>,
        /// which consumes it: a frame that does not call this has no plate shadow, so a screen that stops drawing a
        /// plate stops shadowing with it without having to say so.
        /// <para>
        /// The glass is not a caster in the map, and that rule stands (a depth map would cast it as stone — see
        /// "Sun shadows" in <c>docs/rendering.md</c>). What it casts is worked out in every receiver instead
        /// (<c>Shadows.fxh</c>'s <c>CeilingGlassShadow</c>): the plate is one axis-aligned slab, so whether a point's
        /// ray to the sun crosses it is arithmetic, and what the cut does to the light that crosses it is too.
        /// Everything about the slab is read off <paramref name="plate"/> — the renderer <see cref="CeilingPlate"/>
        /// fitted, which carries the outline and the cut the refracting technique traces — so the shadow and the
        /// drawn glass cannot disagree. It follows the map's own gates exactly: no map this frame, no glass shadow.
        /// </para>
        /// </summary>
        /// <param name="plate">The plate's renderer (<see cref="CeilingPlate.Renderer"/>); null states nothing.</param>
        /// <param name="centre">The slab's centre in world space — the translation of the world matrix it is drawn
        /// with. The plate is never rotated.</param>
        public void CastCeilingShadow(InstancedModelRenderer plate, Vector3 centre)
        {
            if (plate == null) return;

            Vector3 half = plate.GlassHalfExtents;
            float crown = plate.GlassCrownInset.W;
            _ceilingShadowCentre = new Vector4(centre, 1f);
            _ceilingShadowSize = new Vector4(half, plate.GlassCornerRadius);
            _ceilingShadowCut = new Vector4(plate.GlassCutPeriod, plate.GlassCutSlope, crown, crown + plate.GlassRim.X);
            _ceilingShadowStated = true;
        }

        //This frame's plate, as CastCeilingShadow stated it; consumed by DrawShadowMaps (#553)
        private Vector4 _ceilingShadowCentre, _ceilingShadowSize, _ceilingShadowCut;
        private bool _ceilingShadowStated;

        //The backdrop DrawShadowMaps last handed BeforeShadowMaps, null where it served none (#1100)
        private Backdrop _shadowPassBackdrop;

        /// <summary>
        /// The shadow pass turns from the backdrop it served last frame, <paramref name="last"/>, to <paramref name="next"/>
        /// (null where it serves none: the host draws no scenery): the one left behind gives back what it holds only while
        /// drawn (<see cref="Backdrop.Leave"/>, #1100: Mars's bake, 171 MiB). Returns the one now served.
        /// </summary>
        internal static Backdrop ServeShadowPass(Backdrop last, Backdrop next)
        {
            if (last != null && !ReferenceEquals(last, next)) last.Leave();
            return next;
        }

        /// <summary>
        /// Renders this frame's sun shadow map and hands it to the receivers' effects. <b>Call it before
        /// binding the scene target</b>: the map is its own render target, and switching away from the scene
        /// target mid-frame to draw it cleared the sky already drawn into it while that target was
        /// <see cref="RenderTargetUsage.DiscardContents"/>. It is preserved since #541 (the ceiling's grab has
        /// to leave it and come back), so the switch would no longer wipe it, but it would still cost a resolve of
        /// a multisampled target for nothing — the order stands. Leaves the back buffer bound; that it leaves the GPU
        /// states as it found them is <i>not</i> promised — the caller states its own before its scene, as
        /// every executable already does once its scene target is bound and cleared.
        /// <para>
        /// <b>It is the scene's own decision since #471</b>, where it was the savanna's alone (#469): the gate
        /// is <see cref="SceneConfig.Shadows"/> on whichever backdrop is up, so a scene opts in by saying so
        /// in its config and this method names no scene to decide <i>whether</i>. The two things that are
        /// genuinely per scene — how the map is fitted (<see cref="TryShadowFit"/>) and what of the scene's own
        /// casts into it — each backdrop answers for itself since #580 (<see cref="Backdrop.TryShadowFit"/>,
        /// <see cref="Backdrop.DrawShadowCasters"/>), so this names no scene at all.
        /// </para>
        /// <para>
        /// A no-op at the Low tier, at <see cref="ShadowConfig.Strength"/> 0, at <see cref="ShadowScale"/> 0,
        /// with the sun at or below
        /// <see cref="SHADOW_MIN_SUN_HEIGHT"/>, in any scene with no fit, and — in the scenes whose casters are
        /// all the host's (no <see cref="Backdrop.HasShadowCasters"/>) — for a caller that passes no <paramref name="extraCasters"/> at all:
        /// in every one of those each receiver is handed a strength of 0 and skips its taps, and no target is
        /// touched.
        /// </para>
        /// <para>
        /// What casts: the backdrop's own planting where it has any (<see cref="Backdrop.DrawShadowCasters"/>) —
        /// the savanna's scatter and hearth stones through <c>Acacia.fx</c>'s <c>ShadowCaster</c>, the beach's
        /// palms and rocks through <c>Palm.fx</c>'s own — and then whatever <paramref name="extraCasters"/> draws: the island, the gun
        /// (#470) and the forest's wood, which are the host's objects and not this renderer's.
        /// </para>
        /// <para>
        /// <b>What receives is everything</b> that includes <c>Shadows.fxh</c>: the terrain shaders listed in
        /// <see cref="RegisterShadowReceivers"/>, and — once <paramref name="instancedEffect"/> is handed in —
        /// the island's cap, the drain, the gun, the city and the balls, which all read the map from that one
        /// push exactly as <see cref="SceneLights"/> reaches them from one. A caller that passes no effect
        /// still gets the scene's own shadows; it simply leaves everything drawn through the shared effect
        /// unshadowed.
        /// </para>
        /// </summary>
        /// <param name="scene">The backdrop being drawn; its config says whether it has a map.</param>
        /// <param name="camera">This frame's camera — the map is fitted round where it stands.</param>
        /// <param name="sunDirection">The direction <b>towards</b> the sun, from the dome's own rig.</param>
        /// <param name="instancedEffect">The shared <c>Shaders/InstancedModel</c> effect, so everything drawn
        /// through it receives. The caller's, and the same instance for the life of the program.</param>
        /// <param name="extraCasters">Draws the host's own casters into the map, handed the map's world →
        /// clip matrix. Called with the target bound and the states set; see
        /// <see cref="ArenaIsland.DrawShadow"/>.</param>
        /// <param name="sceneryCasts">False when the host draws no scenery (the Game's Scenery row off, #808): the backdrop's
        /// own casters stay out of the map, so nothing that is not drawn casts a shadow, and it bakes nothing of its own
        /// (<see cref="Backdrop.BeforeShadowMaps"/>) and gives back what it holds only while drawn (<see cref="Backdrop.Leave"/>).</param>
        public void DrawShadowMaps(SceneKind scene, ICamera camera, Vector3 sunDirection,
            Effect instancedEffect = null, Action<Matrix> extraCasters = null, bool sceneryCasts = true)
        {
            //The shared effect's parameters, cached on the first frame one is handed in (#470). It is the
            //caller's effect, so it cannot be registered at load with the rest (RegisterShadowReceivers).
            if (instancedEffect != null && !ReferenceEquals(instancedEffect, _instancedShadowEffect))
            {
                _instancedShadowEffect = instancedEffect;
                _instancedShadowReceiver = new ShadowReceiver(instancedEffect);
                _instancedShadowReceiver.Disable();
                _instancedFogParameters = new InstancedFogParameters(instancedEffect);
            }

            PushInstancedFog(scene);

            //A backdrop's own off-frame target, before anything else binds one (#967: the outback's baked land shadows), for
            //the scenery the host draws; the one served last frame and not this one gives back what it holds (#1100)
            Backdrop served = sceneryCasts ? BackdropFor(scene) : null;
            _shadowPassBackdrop = ServeShadowPass(_shadowPassBackdrop, served);
            served?.BeforeShadowMaps(sunDirection);

            //Is there anything to cast at all? A scene with planting of its own casts it (Backdrop.HasShadowCasters -
            //the savanna, the beach, the meadow, the volcano, the Moon's rocks and the rest); in the others the casters are
            //all the host's, so a caller that registers none of them would render an empty map and then pay its reads
            //every pixel to learn that everything is lit. Every executable hands a callback in (the map editor since it
            //casts its island and its balls, #1210); the gate is for a caller that does not.
            bool sceneCasts = sceneryCasts && BackdropFor(scene)?.HasShadowCasters == true;

            //Then the gates that cost least to fail first: does this scene ask for a map at all, is the tier
            //high enough, is the sun above the horizon, and does the scene have a ground to fit a map round.
            //The city's config lives outside this renderer, so GetSceneConfig answers null for it.
            bool wanted = false;
            Vector3 centre = Vector3.Zero;
            float yMin = 0f, yMax = 0f;
            ShadowConfig shadows = GetSceneConfig(scene)?.Shadows
                ?? (_hostShadowScenes.TryGetValue(scene, out HostShadowScene hostScene) ? hostScene.Shadows : null);
            if (shadows != null && shadows.Enabled && _shadowScale > 0f
                && (sceneCasts || extraCasters != null)
                && _sceneDetail > 0.5f && sunDirection.Y > SHADOW_MIN_SUN_HEIGHT)
            {
                wanted = TryShadowFit(scene, camera, shadows.Extent, out centre, out yMin, out yMax);
            }

            //The plate is stated per frame; whatever this frame does with it, the next one starts without it
            bool ceilingStated = _ceilingShadowStated;
            _ceilingShadowStated = false;

            if (!wanted)
            {
                if (_shadowsActive)
                {
                    _shadowsActive = false;
                    for (int i = 0; i < _shadowReceivers.Length; i++) _shadowReceivers[i].Disable();
                    _instancedShadowReceiver.Disable();
                }
                return;
            }

            //The scene's own size, scaled up by the Ultra tier and held under a lower tier's cap, unless the
            //instrument pins one outright (#484). The clamp's top is what a card should be asked for rather than
            //what D3D11 allows: at four bytes a texel (a Single target, no depth buffer since #591) 8192 is a 268 MB
            //map, 4096 is 67 MB and 2048 is 16.8 — so Ultra's doubling of the authored 4096 IS that top.
            int size = shadows.MapSize * Math.Max(ShadowMapSizeScale, 1);
            if (ShadowMapSizeCap > 0) size = Math.Min(size, ShadowMapSizeCap);
            if (ShadowMapSizeOverride > 0) size = ShadowMapSizeOverride;
            size = Math.Clamp(size, 256, 8192);

            //⚠ Nothing but the map is disposed here. #476 left the savanna's trail-warp field's Dispose in this
            //block for two days (its home is SavannaBackdrop.Dispose since #580), so the first map a process built — the first
            //shadowed frame after a scene's build — threw away the texture the savanna effect was still bound to.
            if (_sunShadowMap == null || _sunShadowMap.Size != size)
            {
                _sunShadowMap?.Dispose();
                _sunShadowMap = new SunShadowMap(_graphicsDevice, size);
            }

            _sunShadowMap.Fit(centre, sunDirection, shadows.Extent, yMin, yMax);

            _graphicsDevice.SetRenderTarget(_sunShadowMap.Target);
            _graphicsDevice.Clear(Color.White);
            //The nearest caster by the blend rather than by a depth test: the map has no depth buffer (#591). Where
            //there is no min blend (the phone, GraphicsSupport.MinMaxBlend) it has one, and the test keeps the nearest.
            bool minBlend = GraphicsSupport.MinMaxBlend;
            _graphicsDevice.BlendState = minBlend ? ShadowCasterBlend : BlendState.Opaque;
            _graphicsDevice.DepthStencilState = minBlend ? DepthStencilState.None : DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;

            //The backdrop's own planting (#580's hook) — the savanna's and the beach's. The culling stays off
            //for both: two-sided blades, fans and fronds, and a closed solid drawn from both sides cannot
            //peter-pan out of its own shadow. The FOREST's wood is not here because it is no backdrop's: the
            //hosts own their ForestScatterRenderer, so it casts through extraCasters below with the island and
            //the gun. The frame's lens first, which the casters are not handed: a rule by the distance from it casts what the
            //camera's pass draws (#1195, the savanna's ScatterSwaps)
            _services.ShadowLens = camera.Position;
            if (sceneryCasts) BackdropFor(scene)?.DrawShadowCasters(_sunShadowMap.ViewProjection);

            //And whatever the caller casts (#470): the island and the gun, which are the executable's objects
            //and not this renderer's ("the setting, in one copy" — the renderer draws the scene's own scatter
            //and the host draws what stands on it). It draws through InstancedModelRenderer.DrawDepth, which
            //states the technique it needs and puts the main one back.
            extraCasters?.Invoke(_sunShadowMap.ViewProjection);

            _graphicsDevice.SetRenderTarget(null);

            //Hand the map to every receiver: the target, the matrix and the texel (in UV and in world units) off the
            //map itself, the strength, and the bias in the map's own depth units. ⚠ ShadowViewProjection is pushed here AND by the caster pass above (both
            //InstancedModelRenderer.DrawDepth and the scatter's own technique set it): the same matrix and
            //the same uniform, and a caster's write is what a caller drawing into a map of its own would
            //leave behind, so this one is the frame's last word on it.
            float bias = SHADOW_BIAS_UNITS / _sunShadowMap.DepthRange;
            for (int i = 0; i < _shadowReceivers.Length; i++)
                _shadowReceivers[i].Push(_sunShadowMap, shadows.Strength * _shadowScale, bias);

            //The shared instanced effect, which is what makes the island, the gun, the city and the balls
            //receive — one push for all of them (#470).
            _instancedShadowReceiver.Push(_sunShadowMap, shadows.Strength * _shadowScale, bias);

            //And the ceiling's glass, if a plate was stated this frame (#553): in w, how much of the sun its uncut
            //glass takes, 0 when there is none - which is what the receivers skip on. The scene's strength is the
            //receivers' own ShadowStrength, applied over the glass and the map together.
            PushCeilingShadow(ceilingStated ? CeilingPlate.SHADOW_TAKE : 0f);

            _shadowsActive = true;
        }

        /// <summary>The ceiling's glass to every receiver, with <paramref name="take"/> in the centre's <c>w</c> (#553).</summary>
        private void PushCeilingShadow(float take)
        {
            Vector4 centre = _ceilingShadowCentre;
            centre.W = take;
            for (int i = 0; i < _shadowReceivers.Length; i++)
                _shadowReceivers[i].PushCeiling(centre, _ceilingShadowSize, _ceilingShadowCut);
            _instancedShadowReceiver.PushCeiling(centre, _ceilingShadowSize, _ceilingShadowCut);
        }

        /// <summary>
        /// Where this scene's shadow map sits and how tall a box it spans: the camera's own ground position,
        /// and a height range from below the lowest ground the map will cover to above the tallest thing that
        /// casts into it. False for a scene with no ground of its own, which is what keeps a backdrop out of
        /// the feature even if its config asks for shadows.
        /// <para>
        /// <b>The range is computed here rather than authored in <see cref="ShadowConfig"/>, and that is the
        /// decision worth knowing.</b> It is not a designer's number: it follows the scene's own hill height
        /// and dressing, which are dials that get tuned. Written beside them as a figure it would be a second
        /// copy of the terrain's proportions and one that drifts silently — the map keeps rendering, it simply
        /// stops covering what stands in it, and nothing in the frame says why.
        /// </para>
        /// <para>
        /// A box far bigger than it needs to be is not free either: the bias is carried in the map's own depth
        /// units (<c>SHADOW_BIAS_UNITS / DepthRange</c>), so a range stretched to cover a peak two hundred
        /// units away coarsens the bias for the grass under the gun. Hence a scene's own relief rather than
        /// one number for all of them.
        /// </para>
        /// <para>
        /// <b>Which scenes fit a map has to be the same list as which receive one</b>
        /// (<see cref="RegisterShadowReceivers"/>): a scene fitted but not receiving casts into a map nobody
        /// reads, and a scene receiving but not fitted is handed 0 every frame. Sea and Storm are deliberately
        /// in neither — see that method for why. Since #580 every scene states both side by side in its own
        /// <see cref="Backdrop"/> (<see cref="Backdrop.ShadowReceivers"/>, <see cref="Backdrop.TryShadowFit"/>),
        /// and the host-owned city states both through <see cref="SetHostShadowScene"/>; this adds the camera,
        /// the island's headroom and the margin.
        /// </para>
        /// </summary>
        private bool TryShadowFit(SceneKind scene, ICamera camera, float extent, out Vector3 centre, out float yMin, out float yMax)
        {
            centre = Vector3.Zero;
            yMin = yMax = 0f;

            float groundY, below, above;

            //A host-owned backdrop states its own (#471): the city's ground is its street level and its relief
            //is the towers standing on it, neither of which this renderer has ever been told about.
            if (_hostShadowScenes.TryGetValue(scene, out HostShadowScene host))
            {
                groundY = host.GroundY;
                below = host.Below;
                above = host.Above;
            }
            else if (BackdropFor(scene) is not { } backdrop || !backdrop.TryShadowFit(out groundY, out below, out above))
            {
                return false;
            }

            (centre, yMin, yMax) = ShadowBox(camera.Position, camera.Target, extent, groundY, below, above);
            return true;
        }

        /// <summary>
        /// The sun's box <see cref="TryShadowFit"/> lays for a lens at <paramref name="at"/> looking at
        /// <paramref name="target"/>, over a ground a backdrop states (<see cref="Backdrop.TryShadowFit"/>): the square's
        /// centre, <paramref name="extent"/> wide, and the box's bottom and top. Device-free, so a test lays the map a host does.
        /// </summary>
        internal static (Vector3 Centre, float YMin, float YMax) ShadowBox(Vector3 at, Vector3 target, float extent,
            float groundY, float below, float above)
        {
            //Centred AHEAD of the lens, not on it (#662): a square round the camera spent half its texels on what is
            //behind it, and the owner saw the beach's palms stop casting a little way into the picture at every
            //tier. Moved forward along the view by SHADOW_LOOK_AHEAD of the square, scaled by how level the lens
            //looks, so a camera looking straight down keeps it centred under it; the texels are the same, so the
            //shadows reach further for nothing. The light's window is still snapped to whole texels in Fit, so a
            //turning camera slides the window by whole texels and nothing crawls.
            Vector3 look = target - at;
            float lookLength = look.Length();
            Vector2 ahead = new(look.X, look.Z);
            float level = ahead.Length();
            if (lookLength > 1e-4f && level > 1e-4f)
                ahead *= SHADOW_LOOK_AHEAD * extent * (level / lookLength) / level;
            else
                ahead = Vector2.Zero;
            return (new Vector3(at.X + ahead.X, groundY, at.Z + ahead.Y), groundY - below - SHADOW_FIT_MARGIN, ShadowBoxTop(groundY, above));
        }

        /// <summary>
        /// The top of the sun's box over a backdrop's ground (<see cref="Backdrop.TryShadowFit"/>'s <paramref name="groundY"/>
        /// and <paramref name="above"/>), with the island's headroom and the fit's slack: a caster over it is clipped out of
        /// the map.
        /// </summary>
        internal static float ShadowBoxTop(float groundY, float above) =>
            //Whatever the terrain does, the box has to clear the island's cap with the gun standing on it —
            //in every scene but the savanna and the forest those two ARE the casters, and a box fitted to a
            //flat plain would clip the very thing throwing the shadow.
            MathF.Max(groundY + above, ArenaIsland.TOP_Y + SHADOW_ISLAND_HEADROOM) + SHADOW_FIT_MARGIN;

        /// <summary>
        /// Shades a sky-replacing backdrop into a target the size of the <b>back buffer</b> and scales it up
        /// into the caller's supersampled scene target, which is a quarter of the pixels at <c>ssaa 2</c> and a
        /// sixteenth at <c>4</c>. What it gives up is the backdrop's <i>supersampling</i> — not its resolution:
        /// the backdrop still comes out at every pixel the display has, and the balls, the arena and the gun drawn
        /// over it keep every sample they had, because they are still drawn into the full-size target.
        /// <para>
        /// <b>A backdrop of meshes</b> (the cavern since #958) asks for a depth buffer and samples on that target
        /// (<see cref="Backdrop.DisplayResolutionDepth"/>, <see cref="Backdrop.DisplayResolutionMultiSampleCount"/>): the
        /// renderer clears the depth when it binds it, and the samples give the silhouettes back the edges the
        /// supersampling would have smoothed. Its depth stays in that target; what has to occlude the arena it writes
        /// again in <see cref="Backdrop.DrawDepth"/>, which <see cref="BackdropServices.ShadingAtDisplayResolution"/> tells it.
        /// </para>
        /// <para>
        /// <b>Why this and not another feature cut.</b> Measured on the reference 6900 XT at a fixed camera,
        /// 1600×900, when the cavern was one analytic full-screen pass: it cost 1.5 ms at ssaa 1, 5.2 at 2 and 21.0 at 4 — 4.04× for 4× the pixels
        /// across the top step, and a fitted fixed cost of essentially zero. It is pure fill, so pixel count is
        /// the only dial that moves it, which is the same finding #102 reached from the other side when every
        /// individual feature it removed saved nothing. At fullscreen <c>High</c> the scene measured 21.0 ms
        /// against a 6.4 ms frame without it, and <see cref="SceneDetail"/>'s reduced program — the cut #155
        /// asked for, already in the code since #102 — is a 0.715× that lands at 16.8 ms, i.e. 59 FPS. Only the
        /// resolution reaches 75.
        /// </para>
        /// <para>
        /// <b>It is these four</b>: the dream, the cavern and the big top (#1096) are each the whole frame's backdrop,
        /// with nothing of the arena standing in it but what <see cref="Backdrop.DrawDepth"/> writes back into the scene
        /// target (the cavern's formations, the big top's floor, poles, seats and curb). <b>Space is shaded here all but
        /// its stars</b> (#1132) and composes the stars itself (<see cref="Backdrop.ComposeDisplayResolution"/>): a star
        /// shaded once a display pixel and blurred by the scale-up lost 2 to 8 codes of 255 of its peak, so the stars are
        /// drawn over the scale-up at the supersampled size, through the share of them the first half leaves in alpha
        /// ("Cost" in docs/scenes/space.md). The Moon
        /// draws its sky depth-read behind real terrain, so it is not a full-screen pass by the time it is shaded; the
        /// terrain scenes' ground is what the island stands in, and their own way to a cheaper frame is drawing it after
        /// the island's depth (#1097, #1098).
        /// </para>
        /// <para>
        /// <b>Bilinear, not point</b>: with the box resolve after it the scale-up blurs the backdrop slightly (each output
        /// pixel 9/16 its own texel). Point sampling would hand the resolve the display-resolution picture exactly, and
        /// against the supersampled frame it was no closer on the big top: its edges came out stepped
        /// ("Shaded at the display's resolution" in docs/scenes/cavern.md).
        /// </para>
        /// <para>
        /// <b>No island depth here</b> (#1098 lays it into the scene target only): the pass is not depth-tested, and a
        /// texel left unshaded behind the island would bleed into its outline through the bilinear scale-up.
        /// </para>
        /// <para>
        /// The blit restores the states the opaque scene expects, exactly as the direct path does — the
        /// backdrop's own draw does it too, but it does it while the small target is still bound, and
        /// <see cref="SpriteBatch"/> then leaves its own behind.
        /// </para>
        /// </summary>
        private void ReleaseBackdropTarget()
        {
            _backdropTarget?.Dispose();
            _backdropTarget = null;
        }

        private void DrawBackdropAtDisplayResolution(Backdrop backdrop, in SceneFrame frame, RenderTarget2D sceneTarget)
        {
            //The scene target's size without the supersample factor: the back buffer's, or the player's lower resolution
            //(#801), which the backdrop is then drawn at like everything else in the scene
            int width = sceneTarget.Width / Math.Max(SupersampleFactor, 1);
            int height = sceneTarget.Height / Math.Max(SupersampleFactor, 1);

            //A minimized window reports a zero back buffer and a zero-sized target is a device error — the
            //same guard PostProcessPipeline.EnsureTarget carries, for the same reason. Falling through draws
            //the backdrop at full price, which is correct and merely expensive.
            //Linear radiance like the target it feeds. A full-screen pass (the dream) runs with the depth state off and has
            //no edges, so it wants neither depth nor samples; a backdrop of meshes (the cavern, #958) wants both
            DepthFormat depth = backdrop.DisplayResolutionDepth ? DepthFormat.Depth24 : DepthFormat.None;
            int samples = GraphicsSupport.MultiSamples(backdrop.DisplayResolutionMultiSampleCount);
            if (width > 0 && height > 0 && (_backdropTarget == null || _backdropTarget.Width != width || _backdropTarget.Height != height
                || _backdropTarget.DepthStencilFormat != depth || _backdropTarget.MultiSampleCount != samples))
            {
                _backdropTarget?.Dispose();
                _backdropTarget = new RenderTarget2D(_graphicsDevice, width, height, false, SurfaceFormat.HdrBlendable,
                    depth, samples, RenderTargetUsage.DiscardContents);
            }

            if (_backdropTarget == null)
            {
                backdrop.Draw(frame);
                return;
            }

            _graphicsDevice.SetRenderTarget(_backdropTarget);
            if (depth != DepthFormat.None) _graphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Color.Black, 1f, 0);

            _services.ShadingAtDisplayResolution = true;
            backdrop.Draw(frame);
            _services.ShadingAtDisplayResolution = false;

            _graphicsDevice.SetRenderTarget(sceneTarget);

            //Space composes its own (#1132): the stars at the supersampled size over the rest scaled up
            if (!backdrop.ComposeDisplayResolution(_backdropTarget, frame))
            {
                _backdropBatch ??= new SpriteBatch(_graphicsDevice);

                //Opaque because the backdrop is the frame's ground floor and covers every pixel of it; linear
                //clamp because a bilinear stretch of a smooth analytic field is what makes this cost nothing to
                //look at, where point sampling hands the resolve the smaller grid's stepped edges as they are.
                _backdropBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone);
                _backdropBatch.Draw(_backdropTarget, new Rectangle(0, 0, sceneTarget.Width, sceneTarget.Height), Color.White);
                _backdropBatch.End();
            }

            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// The tint the aurora's wood takes from its sky (the hosts' per-frame <c>ApplySkyTint</c> on their aurora
        /// planting): mostly the Moon's white with a little of the curtains' green (#963). Routed per frame rather than
        /// through the daytime forest's tint call, which runs only on a dome or scene switch.
        /// </summary>
        public Vector3 AuroraGlowColor(float wallClock) => _aurora.GlowColor(wallClock);

        /// <summary>
        /// Where the aurora's wood stands (#963): the planting its snow is drifted round, which every host's aurora
        /// <see cref="ForestScatterRenderer"/> draws (its <c>planting</c> argument), so the drifts and the trunks agree.
        /// </summary>
        public ForestScatter AuroraPlanting => _aurora.Planting;

        /// <summary>
        /// Where the daytime forest's wood stands (#962): the planting the backdrop dresses on High and Ultra (the broadleaves'
        /// wood, twigs and leaves, the ferns at their feet; the spruces are the renderer's own), which every host's forest <see cref="ForestScatterRenderer"/>
        /// draws (its <c>planting</c> argument), so the leaves hang on the trees that are drawn.
        /// </summary>
        public ForestScatter ForestPlanting => _forest.Planting;

        /// <summary>
        /// Where the daytime forest's lamps stand round the island (#1166), planned off <see cref="ForestPlanting"/>: every host's
        /// <see cref="ForestLamps"/> draws them from it, and <see cref="ForestLampLights"/> lights the island with them.
        /// </summary>
        public ForestLampLayout ForestLamps => _forest.Lamps;

        /// <summary>
        /// The forest's lamps' lights at <paramref name="time"/> (<see cref="ForestLampLayout.Lights"/>), at most
        /// <paramref name="max"/>, none while the <see cref="ForestLayers"/> dial has <see cref="ForestLayer.Lamps"/> off.
        /// </summary>
        public int ForestLampLights(float time, Vector3[] position, Vector3[] colour, float[] range, int max) =>
            (_forest.Layers & ForestLayer.Lamps) != 0 ? _forest.Lamps.Lights(time, position, colour, range, max) : 0;

        /// <summary>
        /// The aurora's snow as drawn at a world point, the drifts round the planting included (<c>Aurora.fx</c>'s
        /// <c>SnowHeight</c>): what a lens laid over it keeps off (the chapter intro's shots, #963).
        /// </summary>
        public float AuroraGroundHeight(float x, float z) => _aurora.GroundHeight(x, z);

        public void Dispose()
        {
            foreach (Backdrop backdrop in _backdrops) backdrop?.Dispose();
            _fullScreenQuad?.Dispose();

            _backdropTarget?.Dispose();
            _backdropBatch?.Dispose();

            _farField?.Dispose();
            _gridCache.Dispose(); //every terrain grid, each once however many scenes share it (#589); the polar one was missing until #579
            _sunShadowMap?.Dispose();
            _birds?.Dispose();
            _snowfall?.Dispose();
        }
    }
}
