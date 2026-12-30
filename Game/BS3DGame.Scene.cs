using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace BS3D
{
    /// <summary>
    /// The host's half of <b>the setting</b> — the sky, the backdrops, the city, the island and its
    /// drain, the forest scatter, the clouds, the light rig and the scene's own lamps. All of it outlives a
    /// session, which is why it is the host's and not <see cref="Screens.GameplayScreen"/>'s (#65), and since
    /// #75 the drawn things themselves live in <c>Prazsky.Core</c> in one copy — what is here is the wiring:
    /// which scene is standing, what the rig derives from the dome, and the frame's slices.
    /// </summary>
    /// <remarks>
    /// <see cref="BeginSceneDraw"/>, <see cref="DrawSettingGlass"/> and <see cref="FinishSceneDraw"/> are
    /// deliberately three calls rather than one <c>DrawScene</c>: gameplay draws <i>inside</i> that sequence
    /// (the cluster and the gun go between the opaque setting and its glass), so each bottom screen runs the
    /// sequence with its own work in the gaps. Split out of <c>BS3DGame.cs</c> in #71.
    /// </remarks>
    public partial class BS3DGame
    {
        #region Scene

        //Dome 13 is the violet/teal dusk. The neon city reads best under a dark sky — the facades stay dark
        //under any dome, so a bright one only fights the neon it is meant to set off. It is the default the
        //game starts on; the sky setting cycles the whole set, and twelve scenes bring a dome of their own (SkyDome.SceneDefault).
        internal const byte SKY_DOME_COUNT = SkyDome.Count;
        private const byte DEFAULT_SKY_DOME = 13;

        //Which dome a scene brings with it is SkyDome.SceneDefault's since #595, one table for this and the
        //Testbed, with each dome's reasoning written beside it there.

        private byte _skyDome = DEFAULT_SKY_DOME;

        /// <summary>
        /// Which setting the frame stands in — the backdrop the menu's camera orbits and the
        /// one the game is then played in, since the player picks it from the menu and it stays picked. The
        /// city and the neon city are the procedural <see cref="City"/> under two lightings; the others
        /// are the shared <see cref="SceneRenderer"/>'s self-lit backdrops, the same ones the Testbed and the
        /// map editor draw. The count is <see cref="SceneRenderer.SceneCount"/>, which is where to read it.
        /// </summary>
        private SceneKind _scene = SceneKind.NeonCity;

        /// <summary>
        /// How far the open ground round the island reaches in the scene up now (#1039): the city's clearing, the nearest
        /// tower's footprint (<see cref="City.OpenRadius"/>; the Potato path's own city on that path); the forest's lamps
        /// (#1166, <see cref="ForestLampLayout.OpenGroundRadius"/>, the nearest a pole's shade reaches, wherever the planting put
        /// the poles), where the desktop draws them; and infinite in every other scene. The front end's orbit keeps its lens
        /// inside it.
        /// </summary>
        internal float OpenGroundRadius => _scene switch
        {
            SceneKind.City or SceneKind.NeonCity => _city?.OpenRadius ?? _potatoBackdrop?.OpenRadius ?? float.PositiveInfinity,
            SceneKind.Forest when _forestLamps != null => ForestLampLayout.OpenGroundRadius,
            _ => float.PositiveInfinity,
        };

        //How many scenes there are, and what each is called, are SceneRenderer's since #75:
        //SceneRenderer.SceneCount and SceneRenderer.SceneName, both in the declared order of SceneKind, so the
        //scene page still indexes its labels by the enum's own value. The count stood here as a literal 11 and
        //the name list existed twice, here and in the Testbed.

        //Frames since the trophy or the confetti last drew into the presentation layers, and how many it takes before
        //they are released (#591): a few seconds at any frame rate worth playing at, and a count rather than a clock
        //because a hitch must not throw away a layer that is about to be drawn into again.
        private int _framesWithoutPresentation;
        private const int PRESENTATION_RELEASE_FRAMES = 300;

        private SceneRenderer _sceneRenderer;

        private SkyDome _sky;
        private Effect _skyEffect;

        //The dome and the heaps drawn behind the opaque scene (#1104), built with the dome; none on the Potato path, whose
        //frame draws its own dome first (BeginPotatoSceneDraw)
        private SkyPass _skyPass;

        /// <summary>
        /// The whole scene's lighting derived from the dome it stands under — the palette decoded to linear
        /// radiance, the hemisphere ambient and the tinted three-light rig — shared with the Testbed and the
        /// map editor since #75, and with it the sun's direction and radiance and the sky tint strength that
        /// used to stand here. Built in <see cref="LoadContent"/>, after the scene renderer it consults for the
        /// scenes that state a rig of their own.
        /// <para>
        /// <b>The game deliberately never steps the overcast lerp</b> (<see cref="SkyLightRig.StepOvercast"/>),
        /// which the Testbed does: that overcast palette is authored for a daylight sky and is brighter than
        /// this dusk dome's own, so lerping towards it would <i>lighten</i> a night city as the weather
        /// thickened. The half that matters is the shader's, which takes the sun away per pixel where cloud
        /// covers it. So <see cref="SkyLightRig.Overcast"/> stays 0 here — and <c>Lerp(a, b, 0)</c> is
        /// bit-exactly <c>a</c>, so this gets the un-lerped ambient rather than an approximation of it.
        /// </para>
        /// </summary>
        private SkyLightRig _rig;

        //The weather. Clouds live on a flat plane at a finite altitude rather than as a texture on the dome,
        //which is what lets the same field be both the cloud you look at and the shadow it throws: the sky
        //shader crosses the plane with the view ray, the ball/city/island shader with the sun ray. One field,
        //handed to both shaders from here, so the two cannot be tuned apart by accident.
        private readonly CloudField _clouds = new();

        //The cloud look values that used to stand here — the shadowed colour, the detail strength, the opacity,
        //the horizon fade, the sun step, both absorptions, both silver-lining figures and the harder tint the
        //shadowed side takes — are CloudField's own since #75. They were identical to the Testbed's to the last
        //digit, which is the drift a shared field should never have been able to have. The weather's shape
        //(plane, scale, wind, coverage) was already the field's, and the one direction both shaders are
        //shadowed along is SkyLightRig.SunDirection — the dome's since #220, over its scene, so it goes out with the
        //colours rather than once at load. The LIT side's radiance went to the rig rather than to CloudField,
        //because it is the sun's and not the cloud's: SkyLightRig.SUN_RADIANCE, handed over as ApplyDome's
        //argument so that it is bit-for-bit the number SceneFrame carries.

        private static readonly float SCENE_AMBIENT_INTENSITY = 0.25f;

        //Zero specular here keeps each mesh's own material specular; the ambient is the scene's flat fill.
        private readonly BasicEffectParams _sceneEffectParams =
            new(Vector3.One * SCENE_AMBIENT_INTENSITY, Vector3.Zero, 0f, Vector3.Zero);

        internal BasicEffectParams SceneEffectParams => _sceneEffectParams;

        /// <summary>
        /// The level's crates as they are drawn (#257), set by the session with each level and null without any. Held
        /// here only so the sky-lit enrolment reaches renderers the session makes after the scene's lighting has run.
        /// </summary>
        internal BS3D.Effects.CrateField SessionCrates { get; set; }

        /// <summary>
        /// The session's four laser emitters inside the drain's funnel (#874): their renderers join the sky-lit walk for as long as
        /// they stand, as the crates' do, so a renderer made after the scene's lighting is not drawn under the library's default rig.
        /// Handed in, they take the tier's wear as the gun does (#1199, <see cref="MetalWorn"/>), and
        /// <see cref="ApplyQuality"/> keeps it.
        /// </summary>
        internal BS3D.Effects.LaserEmitters SessionEmitters
        {
            get => _sessionEmitters;
            set
            {
                _sessionEmitters = value;
                if (value != null)
                {
                    value.Worn = MetalWorn;
                    value.WearAge = _wearAge;
                }
            }
        }

        private BS3D.Effects.LaserEmitters _sessionEmitters;

        //THE GUN AGES THROUGH THE CAMPAIGN (#1253, the owner's easter egg): almost new on the first level, heavily scratched
        //and rusty on the last (MetalWear.AgeOfLevel), and on the front end as worn as the player's progress has made it (the
        //level after the furthest one cleared). Only what the metal draws on High and Ultra changes. Decided once a frame and
        //handed down only when what it rests on moves: which level stands, or the stars the progress has (a clear). The
        //emitters take it as they are handed in.
        private float _wearAge = MetalWear.SHIPPED_AGE;
        private int _wearAgeKey = int.MinValue;

        private void UpdateWearAge()
        {
            bool inSession = _gameplayScreen != null && _gameplayScreen.IsBuilt && _screens.Contains<Screens.GameplayScreen>();
            int key = inSession ? _gameplayScreen.LevelIndex : -2 - TotalStars;
            if (key == _wearAgeKey) return;
            _wearAgeKey = key;

            _wearAge = _launchWearAge ?? (inSession ? LevelWearAge(key) : ProgressWearAge());

            if (_cannonRig != null) _cannonRig.WearAge = _wearAge;
            if (_sessionEmitters != null) _sessionEmitters.WearAge = _wearAge;
        }

        //A level's age: where it stands in its own part of the set (#1387), so the gun goes from new to worn over the
        //campaign's seventy levels, and over the Extras' seventy again rather than starting them worn out
        private float LevelWearAge(int index)
        {
            if (!LevelInSet(index)) return MetalWear.SHIPPED_AGE;

            LevelPartRange(IsExtraLevel(index), out int first, out int count);
            return MetalWear.AgeOfLevel(index - first, count);
        }

        //The front end's age: the campaign level after the furthest one the player has cleared, or the first's
        private float ProgressWearAge()
        {
            int campaign = CampaignLevelCount;
            int furthest = -1;
            for (int i = 0; i < campaign; i++)
                if (LevelStars(i) > 0) furthest = i;

            return MetalWear.AgeOfLevel(Math.Min(furthest + 1, Math.Max(campaign - 1, 0)), campaign);
        }

        private Effect _instancingEffect;

        /// <summary>The shared instanced effect, for a renderer the session makes of its own (#257's crates).</summary>
        internal Effect InstancingEffect => _instancingEffect;

        private readonly CitySceneConfig _cityConfig = new();

        //Fixed, so the skyline is the same city every launch — and so a quality tier that rebuilds it at a
        //smaller radius produces the same towers, minus the outer rings, rather than a different city
        private const int CITY_SEED = 20260720;

        private City _city;

        //THE SCENE'S PROCEDURAL ROLL (the owner's "let it look different each time"). One offset, rolled
        //once per launch and added to every seeded arrangement in the program: both cities, their roofs, the
        //forest's wood, the aurora's, the savanna's planting, the beach's palms and the Grid's boards.
        //
        //Rolled ONCE rather than per build, so a quality step or a scene change re-runs a generator and gets
        //the SAME city back - a skyline that rearranged itself because the player opened Settings would read
        //as a fault rather than as variety. Pinned by sceneseed=, and that argument is not a nicety: a
        //capture pair or a measured A/B has to look at the same arrangement on both halves. 0 is what shipped.
        internal int SceneSeedOffset => _sceneSeedOffset;
        private readonly int _sceneSeedOffset;

        //Which of the two cities _city currently holds, so a scene change that does not cross between them
        //rebuilds nothing (#471's follow-up).
        private bool _cityIsNeon;

        //How many of the city's buildings the last frame actually drew, for the logfps line. A frame's worth of
        //diagnostics, not state anything renders from.
        private int _cityVisible;
        private BoxMesh _unitBox;
        private InstancedModelRenderer _cityRenderer;

        //The masts, dishes, 5G poles and air conditioning on the city's roofs (#436), dressed on _city's own
        //buildings and redressed whenever that city is rebuilt (ApplyQuality)
        private CityRooftops _rooftops;

        //The street level the towers stand on (#399), following _city's grid and rebuilt with it (ApplyQuality)
        private CityStreets _streets;

        //The whole arena the gun stands on: the round island's stone cap and concrete drum, the glass drain
        //bored through its middle, the two gold beads that ring the drain's circles, and the dark pit shaft
        //that backs the glass in the solid-terrain scenes. Every mesh, procedural texture, renderer, world
        //matrix and figure of it is ArenaIsland's since #75 — the Testbed had a copy of the lot, value for
        //value, under ARENA_*/FUNNEL_*/PIT_* names against these ISLAND_*/FUNNEL_*/PIT_* ones. The figures the
        //rest of this executable still reads are constants on that type: ArenaIsland.TOP_Y (the old ISLAND_Y,
        //which the session's precise-aim floor and the drop cinematic derive from in constant expressions),
        //RADIUS, EDGE_HEIGHT, TERRAIN_HOLE_RADIUS and the drain's four figures the session's collider wants.
        //
        //The frame sequence stays here: the DrawIsland/DrawPit/DrawRims/DrawGlass slices are placed by hand
        //below, which is what lets the session put its gun, balls and shot trails between the bands and the glass.
        private ArenaIsland _island;

        /// <summary>The island, for what the session fixes to its gold ring (the laser emitters' seats, #1296).</summary>
        internal ArenaIsland Island => _island;

        //The forest scene's scattered trees, rocks and stumps: every procedural texture, mesh variant,
        //renderer, matte material and encoded tint of them is ForestScatterRenderer's since #75 — the piece
        //stood in this file alone, which is the whole reason the Testbed and the map editor drew the forest as a
        //bare clearing on the very same shared terrain. Built once (a fixed default forest, like the city is a
        //fixed default city), and it needs no stone texture handed to it: ArenaIsland's copy is that
        //component's private business and SurfaceTexture.Stone is deterministic, so the one the scatter builds
        //for its boulders is the very same 512² tile — one more copy in memory and not a pixel of difference.
        //
        //What stays this file's: where the draw sits in the frame, the if (_scene == SceneKind.Forest) gate on
        //it, and the sky-lit enrolment below.
        private ForestScatterRenderer _forestScatter;

        //A second, independent planting of the same shared wood for the aurora scene (#205) - its own
        //config (AuroraSceneConfig.Terrain), its own meshes and tints. See AuroraSceneConfig's class doc.
        private ForestScatterRenderer _auroraScatter;

        //The forest's handful of firefly-like blinking lights (#487), planted over the same floor.
        private ForestFireflies _forestFireflies;

        //The forest's old lamps on their poles round the island (#1166): drawn from the backdrop's layout, lit by their own
        //light through SceneLights. Null on the Potato path, which has no forest
        private ForestLamps _forestLamps;

        //The clouds as volumes on High and Ultra (#989), over the deck. Null on the Potato path, which has no deck to stand on.
        private CloudVolumes _cloudVolumes;

        //The scene's own point lights (the neon city's ring of magenta and cyan around the island, the
        //savanna's campfire, space's planetshine) pushed onto the shared instanced effect each frame, so the
        //balls, the island, the gun and the city all take them on top of the sun and the dome. The slots, the
        //three arrays and the change gate are SceneLights' own since #75 — this and the Testbed held a copy
        //each. The neon ring's figures live in _cityConfig.NeonLook.
        private SceneLights _sceneLights;

        //What the cluster hangs from: a translucent glass plate over the play field, and CeilingPlate's since
        //#75 (it stood line for line here and in the Testbed). The MESH AND RENDERER are the host's — the glass
        //is lit with the rest of the scene, and SkyLitRenderers has to reach it — while the kinematic BODY it is
        //drawn from belongs to the session (GameplayScreen), which is the split the issue warned about. Fitted
        //per level at the field's footprint, so before the first level its Renderer is null and SkyLitRenderers
        //tolerates that.
        private CeilingPlate _ceilingPlate;

        //The menu's own plate, over the backdrop's PREVIEW map instead of a played field. A second instance
        //rather than a refit of the one above, because a kept session (Continue) never reinstalls its level:
        //refitting the shared plate for a preview would leave that session drawing glass cut to another
        //field's footprint. Fitted at whatever the backdrop last rolled, so like the session's it starts
        //without a renderer and only the backdrop's own draw ever asks for it (#249).
        private CeilingPlate _menuCeilingPlate;

        //What each plate hangs from (#896): the cables up to a crane nobody sees and the winches that pay them out, one
        //rigging per plate and fitted with it. Built once, so the sky-lit enrolment lists the same renderers all along
        private CeilingRigging _ceilingRigging, _menuCeilingRigging;

        //The menu plate's opacity: clearly present glass rather than the played field's whisper. The menu
        //camera looks at the field almost level and from well outside the island, so a 0.4 slab against a
        //bright sky all but disappears — and the owner's ask was that this ceiling BE seen. (The stand-off
        //was a fixed 44 when this was set and is solved per map since #254, which moves it but does not
        //change the argument: the wide leg is still a look across the scene from outside it.)
        private const float MENU_CEILING_ALPHA = 0.7f;

        /// <summary>
        /// The glass plate's renderer, or null before the first level is installed: the session reaches through
        /// it for <see cref="InstancedModelRenderer.EmissiveTint"/> — how the glass flashes on the frame the
        /// ceiling steps down — and draws it from its own kinematic body's pose.
        /// </summary>
        internal InstancedModelRenderer CeilingRenderer => _ceilingPlate.Renderer;

        /// <summary>
        /// The menu plate's renderer, or null before the backdrop has rolled a map. The backdrop is also its
        /// only drawer — the session never sees this plate, it has the one its own level fitted.
        /// </summary>
        internal InstancedModelRenderer MenuCeilingRenderer => _menuCeilingPlate.Renderer;

        /// <summary>The session plate's cables and winches (#896), drawn by the session from its kinematic body's pose.</summary>
        internal CeilingRigging CeilingRigging => _ceilingRigging;

        /// <summary>The menu plate's cables and winches (#896), drawn by the backdrop with its preview plate.</summary>
        internal CeilingRigging MenuCeilingRigging => _menuCeilingRigging;

        #endregion

        /// <summary>
        /// The city and the island it leaves a clearing for, plus everything the island carries: the glass
        /// drain, its gold beads, the dark pit shaft behind it and the glass plate the cluster will hang
        /// from. One unit box under a different instance matrix per building, so the whole skyline is a
        /// single instanced draw call.
        /// <para>
        /// All of it is scene, not session: it stands whether a game is being played or the menu's camera is
        /// merely orbiting it, which is why the ceiling's <i>mesh and renderer</i> live on the host while its
        /// kinematic <i>body</i> belongs to the session and is built with the rest of the world.
        /// </para>
        /// </summary>
        private void BuildScene()
        {
            //Both cities take the launch's roll too, so a new session is a new skyline (#: procedural
            //scenes). Applied to the CONFIG rather than at the call, because every rebuild - a quality
            //step, a scene change - reads it back and has to get the same city. On the Potato path too:
            //PotatoBackdrop lays its cities out from this config.
            _cityConfig.Seed += _sceneSeedOffset;
            _cityConfig.NeonLayout.Seed += _sceneSeedOffset;

            //None of the host's city on the Potato path (#897): the towers, their roofs and the street level are
            //scenery, which that path never draws (SceneryShown), and the street's shader is SM 5.0. Its own city is
            //PotatoBackdrop's. Built anyway, every Potato start generated the neon city and dressed its roofs for
            //nothing, and every switch between the two cities generated the other. Null there, and every reader checks.
            if (!PotatoPath)
            {
                _unitBox = new BoxMesh(GraphicsDevice, 1f, 1f, 1f);
                _city = new City(_cityConfig, neon: _scene == SceneKind.NeonCity, ArenaIsland.RADIUS);
                _cityIsNeon = _scene == SceneKind.NeonCity;

                //The neon flags are what SetScene switches between the two city lightings; these are only the
                //values they start at, and are overwritten before the first frame is drawn.
                _cityRenderer = new InstancedModelRenderer(GraphicsDevice, _unitBox, Vector3.One, _instancingEffect)
                {
                    CityConfig = _cityConfig,
                    CityNeon = 1f,
                    CityWindowBrightness = _cityConfig.NeonLook.WindowBrightness,

                    //The specular ambient is not multiplied by albedo, and almost every facade of a city seen
                    //from inside it is at a grazing angle where Fresnel is near 1 — left alone it bleaches the
                    //whole skyline into a white cliff with the windows lost in it.
                    SpecularAmbientStrength = 0.07f
                };

                //The towers from above, for the windows' reflections (#1065); taken by the draw at High and Ultra
                RebuildCityReflection();
                _cityRenderer.CityReflectionStrength = QualityPreset.Presets[(int)_quality].CityReflections ? 1f : 0f;
                LoadingDone("Switching on the city");

                //The equipment on the roofs (#436), placed on the buildings the city above just made
                _rooftops = new CityRooftops(GraphicsDevice, _instancingEffect, _city, _cityConfig, SCENE_AMBIENT_INTENSITY,
                    CityRooftops.DEFAULT_SEED + _sceneSeedOffset);
                LoadingDone("Bolting dishes to the roofs");

                //The street level under them (#399), on the same grid
                Effect streetEffect = Content.Load<Effect>("Shaders/CityStreets");
                _streets = new CityStreets(GraphicsDevice, streetEffect, _city);
                LoadingDone("Paving the streets");
            }

            //The city's sun shadows (#471). It is the one backdrop SceneRenderer does not own — this config
            //and those towers are this file's — so the dials and the fit are handed over rather than found:
            //the config's own Shadows over its street level, in the renderer's one copy of the registration
            //(SetHostCityShadows, which says why both kinds are registered and no receiver is handed in).
            _sceneRenderer?.SetHostCityShadows(_cityConfig);

            //The arena the gun stands on, all of it: the island's stone cap and concrete drum, the glass drain
            //bored through the middle, its two gold beads and the dark pit shaft that backs the glass where the
            //terrain has the island's footprint cut out of it. Meshes, procedural textures, renderers and the
            //one world matrix are the component's; the ambient is the scene's, so it is handed in.
            _island = new ArenaIsland(GraphicsDevice, _instancingEffect, SCENE_AMBIENT_INTENSITY)
            {
                //Seeded here as well as written by ApplyQuality, for the reason SceneDetail beside it is: the
                //tier is applied once in LoadContent BEFORE this exists, so a startup at Low would otherwise
                //draw the full-price cap until the next tier change — which on a pinned tier never comes. Low
                //alone, as ApplyQuality has it (and Potato below it, #788); "anything but High" until #484 put
                //Ultra above High.
                SurfaceDetail = _quality.DropsSceneDetail() ? 0f : 1f
            };
            LoadingDone("Raising the island");

            //No Potato backdrop here (#829): the startup's SetScene follows this build and makes the first one. Built here
            //too, it was the backdrop of _scene's initial value - the neon city's 3,950 towers - built and dropped on every
            //Potato start (found in the Windows twin's log by the ThinkPad session, 2026-10-14)

            //The forest's scattered trees, rocks and stumps, all of it: both procedural textures, the fifteen
            //mesh variants, the twenty-five renderers with their bark, foliage, stone and sawn-wood dressing,
            //the matte materials and the tints encoded once from the config. The config is the SceneRenderer's
            //own instance and is read at build time only — nothing edits a scene config at runtime anywhere since
            //#522 took the map editor's live grid, the one caller that needed a Replant. No stone texture handed
            //in: the component builds its own, since ArenaIsland's is that component's private business. The
            //ambient is the scene's, so it is handed over as it is to the island.
            //None of the three on the Potato path (#789): they are planted from the scene renderer's configs, which it
            //does not build, and drawn only as the desktop's scenery. The aurora's stand that path does draw is
            //PotatoBackdrop's own planting on the same seed, a cone on a stem per spruce. Null there, and every reader checks.
            if (!PotatoPath)
            {
                //The planting is the backdrop's (#962), which dresses it on High and Ultra and draws the broadleaves in leaf there
                _forestScatter = new ForestScatterRenderer(GraphicsDevice, _instancingEffect,
                    (ForestSceneConfig)_sceneRenderer.GetSceneConfig(SceneKind.Forest), SCENE_AMBIENT_INTENSITY,
                    planting: _sceneRenderer.ForestPlanting, woodDressed: true);
                LoadingDone("Scattering stones and stumps");

                //The aurora's own wood, a second planting from its own config - see AuroraSceneConfig's class doc. The planting
                //is the backdrop's (#963), which drifts the snow round it, so this draws the trees the drifts were made for.
                _auroraScatter = new ForestScatterRenderer(GraphicsDevice, _instancingEffect,
                    ((AuroraSceneConfig)_sceneRenderer.GetSceneConfig(SceneKind.Aurora)).Terrain, SCENE_AMBIENT_INTENSITY,
                    planting: _sceneRenderer.AuroraPlanting);
                LoadingDone("Planting the spruces");

                _forestFireflies = new ForestFireflies(GraphicsDevice, _instancingEffect,
                    (ForestSceneConfig)_sceneRenderer.GetSceneConfig(SceneKind.Forest), SCENE_AMBIENT_INTENSITY,
                    seed: ForestScatterRenderer.DEFAULT_SEED + _sceneSeedOffset);
                LoadingDone("Catching fireflies");

                _forestLamps = new ForestLamps(GraphicsDevice, _instancingEffect, _sceneRenderer.ForestLamps, SCENE_AMBIENT_INTENSITY);
                LoadingDone("Lighting the lanterns");

                //Not where the device has no 3D textures (#1059, the phone): the sky keeps its deck, as below the tier that shows them
                if (GraphicsSupport.VolumeTextures(GraphicsDevice)) _cloudVolumes = new CloudVolumes(GraphicsDevice, Content);
                LoadingDone("Fluffing up the clouds");
            }

            //Note the glass the cluster hangs from is NOT built here: its footprint is the loaded level's
            //field, so RebuildCeilingRenderer fits it (and refits it on every level) — which is why the
            //glass push tolerates a null renderer and ApplySkyLighting runs again after a load.
        }

        /// <summary>
        /// Refits the drawn glass plate to the loaded field's footprint, called by the session as it installs a
        /// level. The renderer is recreated, so it starts without the sky palette —
        /// <see cref="ApplySkyLighting"/> has to run after this, exactly as it does after the Testbed's
        /// <c>FitCeilingToMap</c>. The margin, the thickness and the glass itself are
        /// <see cref="CeilingPlate"/>'s; the plate is drawn from the session's kinematic body's own pose, so
        /// the glass and the collidable cannot disagree.
        /// </summary>
        internal void RebuildCeilingRenderer(float stageSizeX, float stageSizeZ)
        {
            _ceilingPlate.Fit(stageSizeX, stageSizeZ);
            _ceilingRigging.Fit(stageSizeX, stageSizeZ);
        }

        /// <summary>
        /// <see cref="RebuildCeilingRenderer"/> for the menu's plate: refits the backdrop's glass to the preview
        /// map's footprint, at the menu's own opacity — the played field's (<see cref="CeilingPlate.GLASS_ALPHA"/>) whispers
        /// under a nearly level camera against a bright sky, and this plate is a display piece, not furniture (#249). The same
        /// sky-lighting caveat applies — <see cref="ApplySkyLighting"/> has to run after this, and the backdrop
        /// does so as it rolls.
        /// </summary>
        internal void RebuildMenuCeilingRenderer(float stageSizeX, float stageSizeZ)
        {
            _menuCeilingPlate.Fit(stageSizeX, stageSizeZ, MENU_CEILING_ALPHA);
            _menuCeilingRigging.Fit(stageSizeX, stageSizeZ);
        }

        /// <summary>
        /// How clear the menu's plate is this frame (#1214): 0 its display opacity (<see cref="MENU_CEILING_ALPHA"/>), 1 the
        /// played glass's (<see cref="CeilingPlate.GLASS_ALPHA"/>). The display opacity answers a camera looking at the plate
        /// nearly level against a bright sky; the pass over the glass looks down through it at the cluster, where that opacity
        /// is a milky lid over the very thing the cut bends, so the backdrop clears it as the lens comes over. Stated every
        /// frame the backdrop draws, so no frame inherits a pass's value.
        /// </summary>
        internal void SetMenuCeilingClarity(float clarity)
        {
            if (_menuCeilingPlate.Renderer != null)
                _menuCeilingPlate.Renderer.MaterialAlpha = MathHelper.Lerp(MENU_CEILING_ALPHA, CeilingPlate.GLASS_ALPHA, clarity);
        }

        /// <summary>
        /// Every renderer that takes its lighting from the sky dome <b>at full strength, unadjusted</b>. Two
        /// are deliberately not among them, each taking the rig through its own push in
        /// <see cref="ApplySkyLighting"/> instead: the ceiling glass, which stands against the sky itself
        /// (<see cref="SkyLightRig.ApplyToGlass"/>), and the trophy cup, which must stay legible even under a
        /// dome whose own rig is near-black by design (<see cref="SkyLightRig.ApplyToPresented"/>, #232).
        /// </summary>
        private IEnumerable<InstancedModelRenderer> SkyLitRenderers()
        {
            //Sky-lit enrolment is the one thing BallRenderSet exposes its renderers for, and deliberately so:
            //which renderers take part is each executable's own list with its own reasons, which is why this
            //walk is here and not in the component.
            foreach (InstancedModelRenderer ballRenderer in _balls.Renderers) yield return ballRenderer;

            yield return _cannonRig.Renderer;
            yield return _cannonRig.GlassRenderer;
            yield return _cannonRig.CarriageRenderer;
            yield return _cannonRig.WheelRenderer;
            yield return _cannonRig.RollerRenderer;

            //The birthday hat, on the one day it is built (#230); it sits in the gun's light
            if (_partyHat != null)
                foreach (InstancedModelRenderer renderer in _partyHat.Renderers) yield return renderer;

            //The level's crates (#257), made with each level and so after the scene's lighting ran
            if (SessionCrates != null)
                foreach (InstancedModelRenderer renderer in SessionCrates.Renderers) yield return renderer;

            //The laser emitters inside the drain's funnel (#874), made with the session's first level
            if (SessionEmitters != null)
                foreach (InstancedModelRenderer renderer in SessionEmitters.Renderers) yield return renderer;

            //The plates' cables and winches (#896): steel in the scene's light, not glass, so the full rig and not the
            //glass push
            foreach (InstancedModelRenderer renderer in _ceilingRigging.Renderers) yield return renderer;
            foreach (InstancedModelRenderer renderer in _menuCeilingRigging.Renderers) yield return renderer;

            //The city and every kind of rooftop equipment, or a dish would stand flat white against a skyline lit by the
            //dome. Neither on the Potato path (#897), which builds no city of the host's
            if (_cityRenderer != null) yield return _cityRenderer;
            if (_rooftops != null)
                foreach (InstancedModelRenderer renderer in _rooftops.Renderers) yield return renderer;

            //The island's stone cap and concrete drum, the drain's glass and its two gold beads — but
            //deliberately not its pit shaft, which is a hole in the ground no dome may bleach. Dereferenced
            //unconditionally, unlike the ceiling below: BuildScene makes the island and runs in LoadContent
            //BEFORE the startup SetScene, which is what first calls ApplySkyLighting, and every other way here
            //(the scene page, the sky setting, a level's own dome, the session after a refit) is later still.
            //A guard would be reassurance about something that cannot happen.
            foreach (InstancedModelRenderer renderer in _island.SkyLitRenderers) yield return renderer;
            if (_potatoBackdrop != null)
                foreach (InstancedModelRenderer renderer in _potatoBackdrop.Renderers) yield return renderer;

            //The forest scatter, present only in the forest scene but always built. Every variant of every kind
            //takes part — the one flat array the component exposes for exactly this — or a spruce of the variant
            //this missed would stand under the light rig of whatever dome was up when it was made. Dereferenced
            //unconditionally like the island's, and for the same reason: BuildScene makes it well before the
            //startup SetScene, which is what first calls ApplySkyLighting. Except on the Potato path (#789), which
            //builds no wood at all.
            if (_forestScatter != null)
                foreach (InstancedModelRenderer renderer in _forestScatter.Renderers) yield return renderer;

            //The forest's lamps (#1166), likewise: their poles and ironwork stand in the light the wood stands in
            if (_forestLamps != null)
                foreach (InstancedModelRenderer renderer in _forestLamps.Renderers) yield return renderer;

            //The aurora's own wood, present only in that scene but always built - same reasoning, same
            //unconditional dereference, the same construction-order guarantee, the same Potato exception.
            if (_auroraScatter != null)
                foreach (InstancedModelRenderer renderer in _auroraScatter.Renderers) yield return renderer;

            //The 3D title over the front end (#248), letters and keylines both. It takes the dome's light like
            //everything else in the frame ON PURPOSE — argued on TitleWordmark.Renderers, a wordmark stands
            //over every backdrop under every dome and has to come out right at both ends of
            //that range. Dereferenced unconditionally like the two above — it is built in LoadContent
            //immediately before the startup SetScene, and for this very reason.
            foreach (InstancedModelRenderer renderer in _titleWordmark.Renderers) yield return renderer;

            //The trophy cup is deliberately NOT here (#232's second half) — it takes the rig through
            //SkyLightRig.ApplyToPresented instead, in ApplySkyLighting below, the same way the ceiling glass
            //takes ApplyToGlass rather than the plain push this walk feeds everything else.
        }

        /// <summary>
        /// Derives the whole scene's lighting from the dome: hemisphere ambient plus a tinted key light, in
        /// linear radiance. The derivation itself is <see cref="SkyLightRig"/>'s since #75 — palette decode,
        /// scale factors, tints and the sky-replacing scenes' own rig alike — and it stood here, in the Testbed
        /// and in the map editor. Which renderers take part stays this file's business, which is why the walk
        /// is here. Internal because the session re-runs it after rebuilding the ceiling's renderer, which
        /// starts without the palette.
        /// </summary>
        internal void ApplySkyLighting()
        {
            _rig.SetSky(_sky, _scene);

            //The menu's glass edges lean into the scene's hue (#1305): the dome's back light made vivid, the accent the
            //result page's cup takes its rim in (#1310), laid lightly over the edges' white. The neon city's back light is
            //its overcast's brownish grey, nothing of the cyan and magenta the city is lit in, so its edges take the city's
            //own pair (#1368): cyan along the top, magenta along the foot, the foot lifted to the top's light. The edges
            //only: the balls' rim and the cup's keep the rig's back light.
            Color sceneTint = RoundedBrush.SceneEdgeTint(SkyLightRig.PresentedAccent(_rig.BackTint), MENU_EDGE_SCENE_SHARE);
            bool neonPair = _scene == SceneKind.NeonCity;
            RoundedBrush.EdgeTintTop = neonPair
                ? RoundedBrush.SceneEdgeTint(SkyLightRig.PresentedAccent(_cityConfig.NeonLook.Cyan.ToVector3()), MENU_EDGE_SCENE_SHARE)
                : sceneTint;
            RoundedBrush.EdgeTintFoot = neonPair
                ? RoundedBrush.SceneEdgeTint(SkyLightRig.PresentedAccent(_cityConfig.NeonLook.Magenta.ToVector3()), MENU_EDGE_SCENE_SHARE)
                : sceneTint;
            RoundedBrush.EdgeFootGain = neonPair ? MENU_EDGE_PAIRED_FOOT_GAIN : 1f;

            foreach (InstancedModelRenderer renderer in SkyLitRenderers()) _rig.ApplyTo(renderer);

            //The glass push (SkyLightRig.ApplyToGlass holds the why — the plate stands against the sky,
            //#156). Null through a level load's refit window; the push tolerates it, and the session
            //re-runs this once the plate is refitted.
            _rig.ApplyToGlass(_ceilingPlate.Renderer);

            //The menu's glass with it (#249) — the same sky it stands against, the same refit-window null,
            //the same tolerance on the push.
            _rig.ApplyToGlass(_menuCeilingPlate.Renderer);

            //The trophy's own push (#232's second half — ApplyToPresented holds the why): it reflects the
            //level's dome like everything else, floored so a dome whose own rig runs near-black (the Moon's
            //airless sky, the cavern's dim one) cannot take the reward down with it.
            foreach (InstancedModelRenderer renderer in _trophy.Renderers) _rig.ApplyToPresented(renderer);

            //And the winners' podium the same cups stand on (#827), presented as they are
            foreach (InstancedModelRenderer renderer in _winners.Renderers) _rig.ApplyToPresented(renderer);

            //The muzzle collar stays out of the rig - it states the round's colour under every dome - but how
            //hard it pushes that colour follows the sky (CannonRig.SetCollarSky, #478)
            _cannonRig.SetCollarSky(_rig.SkyAmbient);

            //And the wood's own pigments, which the rig above cannot reach — see ForestScatterRenderer.
            //ShiftTowardsSky (#108). Guarded inside on the tint, so it is free every frame but a dome switch.
            _forestScatter?.ApplySkyTint(_rig.KeyTint);

            //The aurora's own wood takes the scene's glow colour instead (below, alongside the scene lights),
            //not the rig's key tint pushed here: it is another scatter, and the tint is the scene's own.

            //The clouds' own colours follow the dome as well, and the lit side is handed the very radiance the
            //rig gives the scene — one sun, one number (see SkyLightRig.SunRadianceTinted). Since #220 the
            //sun's DIRECTION rides along, the dome having its own: the drawn disc, the deck's silver lining
            //and the shadow the instanced shader throws are all re-aimed in this one call.
            //On the Potato path only the sky's deck takes them (#1044): PotatoModel throws no cloud shadow
            _clouds.ApplyDome(_skyEffect, PotatoPath ? null : _instancingEffect, _rig.SunDirection,
                _rig.SunRadianceTinted, _rig.ZenithLinear, _rig.HorizonLinear);
        }

        /// <summary>
        /// Puts the scene into the frame: the backdrop's own lighting defaults, the dome that suits it and
        /// the city's day-or-neon switch. The one place a scene change happens, shared by the random pick at
        /// startup, the scene menu, a loaded level that carries a scene of its own, and since #405 the level
        /// picker's preview of the level its focus rests on (<c>BackdropScreen.RequestPreview</c>).
        /// </summary>
        internal void SetScene(SceneKind scene)
        {
            _scene = scene;

            //A scene that builds itself off the frame (the cavern's hall, #958) starts here, ahead of its first draw
            _sceneRenderer?.Prepare(scene);

            //A celebration belongs to the scene it is drawn in (#1401), before the rig below is derived off its clock
            _celebration?.SceneChanged(scene, SceneryShown);

            //The Potato path's ground and scatter for this scene (#829), before the rig below lights them - built only
            //when the scene is not the one already up (#897)
            EnsurePotatoBackdrop();

            //The scene's own sound follows the scene, on the one writer's rule, and so does anything the OLD
            //scene had in flight (#219) — see AudioDirector.SetScene. Null-conditional because the startup pick
            //runs before LoadContent has built the audio; that first pick is handed over there.
            _audioDirector?.SetScene(scene);

            //Neither city is drawn by the SceneRenderer — the city is one instanced box mesh under the shared
            //shader's city technique, and its two lightings are a flag and a brightness on the renderer.
            bool neon = scene == SceneKind.NeonCity;

            //⚠ AND THE TWO ARE DIFFERENT CITIES, so the generator has to be re-run when the scene crosses
            //between them (#471's follow-up). They shared one layout until the owner reported it: same
            //buildings, same places, same sizes, lit twice. Rebuilt rather than held as two, because it costs
            //one generator pass at a scene change — a load moment already — against two of everything for the
            //life of the program, and nothing here is on a per-frame path.
            //Neither on the Potato path (#897), which builds no city of the host's.
            EnsureCityLayout(neon);

            //And what this scene does to the balls (#1353, #1374): its chapter's own light on its chapter's ball style
            //(BallRenderSet.ApplyScene names each), nothing elsewhere. The first pick is at the end of LoadContent, after
            //the balls and the scene renderer are built
            _balls?.ApplyScene(scene, _cityConfig.NeonLook, _sceneRenderer);

            if (_cityRenderer != null)
            {
                _cityRenderer.CityNeon = neon ? 1f : 0f;
                _cityRenderer.CityWindowBrightness = neon ? _cityConfig.NeonLook.WindowBrightness : _cityConfig.WindowBrightness;
            }

            //The dome the scene brings with it, if it states one (the sea, the savanna, the beach, the volcano,
            //Mars, the storm, the icesheet, the forest, the outback, the meadow, the desert and the mountains — see SkyDome.SceneDefault for why each); every other scene keeps
            //whatever dome is up, including the neon city, whose default IS the dusk.
            byte sceneDome = SkyDome.SceneDefault(scene);
            if (sceneDome != 0) _skyDome = sceneDome;

            //And the sky the scene stands under (#221). It is the scene's own default here; a level says
            //what it is like TODAY and overrides this a moment later, in BuildLevel, which is the same
            //order the dome and the music arrive in. SetWeather fades, so walking the scene picker leaves
            //one sky closing over into the next rather than cutting between them.
            ApplySceneWeather();

            //Re-derives the whole light rig from the dome, which every scene needs whether its dome changed
            //or not: the renderers were told nothing until now. Re-selecting the dome that is already up
            //costs a 92-vertex recolour and a palette re-read.
            SetSkyDome(_skyDome);
        }

        /// <summary>
        /// Puts the sky the current scene asks for over it (#221), unless a level has overridden it. The two
        /// arrive in the order the dome and the music do: <see cref="SetScene"/> states the scene's own
        /// weather, and a level built a moment later says what it is like today instead.
        /// <para>
        /// <paramref name="levelWeather"/> is the level file's word, or null for a level that names none —
        /// and an unrecognised word is null too, which is the leniency the scene and the music take: a typo
        /// is a level under its scene's usual sky rather than a level that will not open.
        /// </para>
        /// </summary>
        internal void ApplySceneWeather(string levelWeather = null)
        {
            //The city's own config is the HOST's and not the scene renderer's — the two cities are drawn
            //through the shared instanced technique rather than by a scene shader, which is why
            //GetSceneConfig answers null for both of them. Reading it from the right place is what stops the
            //city being the one scene with no authored sky (it asks for overcast, and it was getting
            //scattered by falling through this).
            SceneConfig config = _scene is SceneKind.City or SceneKind.NeonCity
                ? _cityConfig
                : _sceneRenderer?.GetSceneConfig(_scene);

            _clouds.SetWeather(WeatherLooks.ForLevel(levelWeather, config?.Weather));
        }

        /// <summary>
        /// Loads a sky dome and re-derives the whole scene's lighting from it — the one place a dome change
        /// happens, shared by <see cref="SetScene"/>, the sky setting and a loaded level's own dome.
        /// </summary>
        internal void SetSkyDome(byte number)
        {
            _skyDome = number;
            _sky.DomeNumber = number;

            ApplySkyLighting();
        }

        /// <summary>
        /// The per-frame inputs the shared <see cref="SceneRenderer"/> needs. The rig holds five of the six and
        /// its cloud hook was captured once at load, so this allocates nothing — it used to build a fresh
        /// delegate and re-derive the sun's tint on every frame of the draw path.
        /// </summary>
        private SceneFrame BuildSceneFrame() => _rig.BuildSceneFrame(_camera, _wallClock);

        #region The setting's slices (the pipeline the bottom screens run)

        /// <summary>
        /// The setting on its own — the whole pipeline with both gameplay slots empty. Since #249 it is only
        /// what the <see cref="Screens.GameplayScreen"/> falls back to on the one frame it is still on the stack with
        /// no session left to draw: the front end itself has outgrown it, the backdrop slicing the pipeline
        /// open to hang a preview cluster in the slot.
        /// <para>
        /// <b>It opens a ball frame with nothing in it, and that is load-bearing (#672).</b> The first thing
        /// <see cref="BeginSceneDraw"/> does is the sun's shadow pass, which casts <see cref="Balls"/>' buckets
        /// (#470) and throws on a frame nobody opened — and this was a frame nobody opened: the one it runs on is
        /// the frame after the result page's Main Menu, pressed with the keyboard or a pad, tore the session down.
        /// That crashed every such exit on any tier with sun shadows from v0.2.0 on. An empty collection is also
        /// simply what this frame is: no cluster, no gun, nothing in flight.
        /// </para>
        /// </summary>
        internal void DrawSetting()
        {
            _balls.BeginFrame(_camera);

            SceneFrame sceneFrame = BeginSceneDraw();

            DrawTranslucentsBehindGlass(sceneFrame);

            //Closes the frame the shadow pass read; with nothing collected it draws nothing
            _balls.Draw(_wallClock);

            DrawSettingGlass();
            FinishSceneDraw(sceneFrame);
        }

        /// <summary>
        /// The sharp foreground layer this frame filled, waiting to be composited — or null when nothing
        /// presented itself. <see cref="FinishSceneDraw"/> records it and <see cref="CompositeForegroundLast"/>
        /// spends and clears it, which is why it can never carry a stale target into the next frame.
        /// <para>
        /// It exists because #242 moved the composite to the very end of the host's <c>Draw</c>, past the Myra
        /// desktop: the owner wanted the confetti falling over the UI and the cup allowed to cover a panel, and
        /// "last" then means later than the frame's own close.
        /// </para>
        /// </summary>
        private RenderTarget2D _foregroundToComposite;

        /// <summary>
        /// Where the presented glass bends the eye this frame (#426), composited with <see cref="_foregroundToComposite"/>
        /// - or null when nothing presented refracts. Spent and cleared with it.
        /// </summary>
        private RenderTarget2D _refractionToComposite;

        //A page drew into the layer this frame (#856, DrawPageForeground), for FinishSceneDraw to hand it to the composite
        private bool _pageForegroundDrawn;

        /// <summary>
        /// A page's own foreground (#856, <see cref="Screens.MenuPage.DrawForeground"/>) into the sharp foreground layer,
        /// in the backdrop's frame after its balls and glass: the layer is bound, cleared transparent with its depth,
        /// drawn into in the scene's own states, cut to the page's <see cref="Screens.MenuPage.ForegroundClip"/>, and left
        /// for <see cref="FinishSceneDraw"/> to hand to the composite at the end of the host's Draw (#242) — over the UI,
        /// which is the point: the page's plate stands between the scene and the player, and a ball drawn in the scene
        /// would be seen through it. The scene target is taken back afterwards; it is preserved across a re-bind since
        /// #541, the way <c>GrabScene</c> leaves it and comes back. The layer is the cup's and the confetti's, and the
        /// three never present together (the result page's two against a menu page's one), so its one bind a frame holds.
        /// The Potato path has no layer: there the page draws straight over the finished frame, from
        /// <see cref="CompositeForegroundLast"/>.
        /// </summary>
        internal void DrawPageForeground()
        {
            if (PotatoPath || _screens.Active is not Screens.MenuPage { PresentsForeground: true } page) return;

            BlendState blend = GraphicsDevice.BlendState;
            DepthStencilState depth = GraphicsDevice.DepthStencilState;
            RasterizerState raster = GraphicsDevice.RasterizerState;

            RenderTarget2D layer = _pipeline.ForegroundTarget;
            GraphicsDevice.SetRenderTarget(layer);

            //Transparent, not black: the target's alpha is the coverage the composite blends by (the cup's rule above)
            GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Color.Transparent, 1f, 0);

            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            page.DrawForeground();

            //Outside the page's clip the layer is written back to nothing - an opaque write of zero coverage over the four
            //bands round it - so what the page drew past a scroller's edge is cut as the scroller cuts its text. In the
            //layer's own pixels, which are the back buffer's times the supersampling.
            Rectangle clip = page.ForegroundClip;
            if (clip != Rectangle.Empty)
            {
                int factor = _pipeline.SupersampleFactor;
                clip = new Rectangle(clip.X * factor, clip.Y * factor, clip.Width * factor, clip.Height * factor);
                int width = layer.Width, height = layer.Height;

                _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
                _spriteBatch.Draw(_scrimTexel, new Rectangle(0, 0, width, Math.Max(0, clip.Top)), Color.Transparent);
                _spriteBatch.Draw(_scrimTexel, new Rectangle(0, clip.Bottom, width, Math.Max(0, height - clip.Bottom)), Color.Transparent);
                _spriteBatch.Draw(_scrimTexel, new Rectangle(0, clip.Top, Math.Max(0, clip.Left), clip.Height), Color.Transparent);
                _spriteBatch.Draw(_scrimTexel, new Rectangle(clip.Right, clip.Top, Math.Max(0, width - clip.Right), clip.Height), Color.Transparent);
                _spriteBatch.End();
            }

            GraphicsDevice.SetRenderTarget(_pipeline.SceneTarget);
            GraphicsDevice.BlendState = blend;
            GraphicsDevice.DepthStencilState = depth;
            GraphicsDevice.RasterizerState = raster;

            _pageForegroundDrawn = true;
        }

        /// <summary>
        /// Puts the frame's sharp foreground layer over everything, the UI included — the last picture the frame
        /// draws (#242). Called from the host's <c>Draw</c> after the desktop has rendered and <b>before</b> the
        /// screenshot writer reads the back buffer, or a capture would miss the thing the page is about.
        /// </summary>
        internal void CompositeForegroundLast()
        {
            if (PotatoPath)
            {
                DrawPotatoForeground();
                return;
            }

            if (_foregroundToComposite == null)
            {
                //The refraction belongs to the layer it bends, so it is spent with it even when there is none to spend
                _refractionToComposite = null;
                return;
            }

            _pipeline.CompositeForeground(_foregroundToComposite, _refractionToComposite);
            _foregroundToComposite = null;
            _refractionToComposite = null;
        }

        /// <summary>
        /// Opens the frame's overlay layer (#438): binds the pipeline's <see cref="PostProcessPipeline.OverlayTarget"/>
        /// and clears it transparent, so what the session draws next — its HUD and its crosshair, through
        /// <see cref="OverlayBatch"/> exactly as it draws them onto the back buffer — lands in a layer
        /// <see cref="EndOverlayLayer"/> takes out of focus and <see cref="CompositeOverlayLayer"/> puts back
        /// over the resolved frame, softened with it. Call it <b>before</b> <see cref="BeginSceneDraw"/>, for
        /// the foreground layer's reason (see there): a target is bound once a frame and the back buffer last
        /// of all, so the layer and its blur have to be finished before the scene is ever bound.
        /// </summary>
        /// <returns>False, with nothing bound, while the window is minimized and there is no target to draw
        /// into — the caller then draws its overlay straight onto the frame, as on any unblurred one.</returns>
        internal bool BeginOverlayLayer()
        {
            //No layer on the Potato path (#789): the HUD goes straight onto the frame, unblurred
            if (PotatoPath) return false;

            RenderTarget2D layer = _pipeline.OverlayTarget;
            if (layer == null) return false;

            GraphicsDevice.SetRenderTarget(layer);

            //Transparent, not black, and stated: the alpha is the coverage the composite blends by, so it has
            //to say "nothing here" everywhere the HUD is not — and the clear MonoGame gives a discarded target
            //on binding it is an opaque purple
            GraphicsDevice.Clear(Color.Transparent);

            return true;
        }

        /// <summary>
        /// Closes the overlay layer: takes what was drawn into it out of focus by <paramref name="blur"/>,
        /// through the pipeline's own defocus chain, while the scene target is still unbound.
        /// </summary>
        internal void EndOverlayLayer(float blur) => _pipeline.DefocusOverlay(blur);

        /// <summary>
        /// Lays the frame's overlay layer over the resolved frame, softened by <paramref name="blur"/> — after
        /// <see cref="FinishSceneDraw"/>, in the slot the session's direct overlay draw takes on a sharp frame.
        /// </summary>
        internal void CompositeOverlayLayer(float blur) => _pipeline.CompositeOverlay(blur);

        /// <summary>
        /// Lays the frame's overlay layer over the resolved frame at <paramref name="opacity"/>, sharp (#693) — the
        /// HUD fading back in as a chapter's opening tour hands the camera home. The layer holds premultiplied colour
        /// (the overlay is drawn into it through SpriteBatch's premultiplied AlphaBlend), so a tint of white times the
        /// opacity scales its colour and its coverage together: one translucent readout rather than each piece of it
        /// faded over the others.
        /// </summary>
        internal void FadeOverlayLayer(float opacity)
        {
            RenderTarget2D layer = _pipeline.OverlayTarget;
            if (layer == null) return;

            OverlayBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            OverlayBatch.Draw(layer, Vector2.Zero, Color.White * opacity);
            OverlayBatch.End();
        }

        /// <summary>
        /// Everything up to the frame's first gameplay slot: binds the HDR scene target, clears it to the
        /// dome's horizon, hands the clouds and the camera to the shaders, draws the sky, the backdrop and
        /// the island with its pit, and returns the <see cref="SceneFrame"/> the closing slices need. The
        /// gameplay screen draws its gun, cluster and trails after this; the backdrop goes straight on to
        /// <see cref="DrawSettingGlass"/>.
        /// <para>
        /// The order inside it: <b>the island's depth</b> (#1098, so the environment is shaded only where the island leaves
        /// it showing), the environment's opaque half and the host's wood, <b>the sky</b> behind them (#1104, so it is shaded
        /// only where nothing opaque stands), the environment's blended half, then the island itself, its pit and the
        /// drain's bands (a water that laps the island goes in after its stone, #1267). The heaps of High and Ultra are marched before the scene target is bound. The body holds why at
        /// each step.
        /// </para>
        /// </summary>
        internal SceneFrame BeginSceneDraw()
        {
            //GamePi's own frame (#789): see BS3DGame.Potato.cs
            if (PotatoPath) return BeginPotatoSceneDraw();

            //The won cup (#183), drawn since #225 into the pipeline's SHARP FOREGROUND target rather than
            // the scene, and FIRST — before the scene target is bound — for a reason that cost a black
            // result screen to learn: binding a target whose usage is DiscardContents CLEARS it (that is
            // MonoGame's discard), so re-binding the scene mid-frame to route around the cup wiped
            // everything already drawn into it. Drawing the cup before the scene's own bind keeps every
            // target on the one bind-draw-unbind lifecycle the framework promises: the foreground is
            // resolved the moment the scene takes its place, the scene is cleared only ahead of the sky
            // the way it always was, and nothing is ever bound twice in one frame. (The SCENE target is the
            // exception since #541, and made preserved for it: the ceiling's glass and the outback's heat shimmer
            // (#1135) each read a copy of the frame, and PostProcessPipeline.GrabScene and GrabSceneFar leave the
            // scene target to take it and come back, twice in one frame when the plate is in view over the outback
            // at High; the copy they share is preserved on the desktop for the same reason. The foreground target
            // the cup goes into is still discarded, so the order below still has to hold.)
            //
            //Why a separate target at all: the result page's defocus takes everything the HDR pass holds,
            // and the one object it must not take is the cup being presented. Out here the blur is built
            // from a scene the cup is not in — so no blurred copy of it stands behind the sharp one — and
            // the cup is composited back over the resolved frame in FinishSceneDraw, through the same
            // exposure, curve and grain, losing nothing but the softening; its glints still glare, because
            // the resolve feeds the foreground layer's own bright pass into the bloom pyramid. One thing
            // the layer does flip: the weather and the celebrations stay in the HDR scene and are
            // therefore BEHIND the cup, where the cup's old place in the pass had snow and confetti cross
            // in front of it — the presented object reads as the nearest thing either way, which is what
            // #225 asked for. States are stated rather than inherited, for the reason the Testbed states
            // its rasterizer before the scene — what ran last here is last frame's resolve and it does not
            // promise anything (see the winding note in CLAUDE.md). WHICH states is the cup's own call
            // since #228: only it knows whether the tier up is a solid metal or a pane of crystal, and the
            // two want different blending and different depth (see TrophyPodium.Draw). What stays here is
            // the save and restore around it, because the frame that follows is this file's.
            //THE CONFETTI IS IN THIS LAYER TOO SINCE #242, for the cup's own reason: it fell inside the HDR
            // pass, which is exactly what the result page's defocus reads, so the campaign's last celebration
            // dissolved into bokeh along with the arena — the owner's words, it should stay sharp like the
            // trophy. Three consequences, all accepted rather than missed:
            //
            //  - IT LOSES SCENE OCCLUSION. Out here the depth buffer is not the scene's, so the island and
            //    the cluster no longer hide a chip falling behind them. Cheap at the moment it plays: the
            //    camera has been released onto its orbit and the page is going out of focus, so what the
            //    paper would have been occluded BY is soft and receding anyway.
            //  - it is drawn BEFORE the cup, so the cup still covers it. That is #225's ruling that the
            //    presented object reads as the nearest thing, and this issue did not ask to change it.
            //  - it had to become PREMULTIPLIED to live here (Confetti.fx and Confetti.cs both), because
            //    this target is cleared transparent and composited by coverage rather than drawn over an
            //    opaque scene.
            //
            //What it does NOT lose is being tonemapped with the frame — the composite runs it through the
            // same exposure, curve and grain — so the paper still reads as lit rather than luminous, which
            // was the reason it sat in the HDR pass in the first place (#215).
            //
            //And before ANY of it, the sun's shadow maps (#469): their own target, drawn while nothing of
            // this frame's is bound, for the same discard reason - the map is read by the scene pass, so it
            // has to exist before the scene target is bound and cannot be made between two binds of it.
            // The effect is what makes everything drawn through it RECEIVE, and the callback is what the
            // island and a live session's gun CAST with (#470).
            //The casters as a delegate built once: a method group handed over here was a new 64-byte delegate every frame,
            //most of the Game's whole per-frame allocation (BestPractices.md §3)
            _sceneRenderer.DrawShadowMaps(_scene, _camera, _rig.SunDirection, _instancingEffect, _drawShadowCasters ??= DrawShadowCasters,
                sceneryCasts: SceneryShown);

            //No copy of this frame for the ceiling's glass yet (#541) - see _ceilingGlassBehind
            _ceilingGlassBehind = null;

            bool trophyUp = TrophyShown;
            bool confettiUp = _confetti != null && _confetti.Active;

            //The third presenter (#856): a page drawing into the layer from the backdrop's frame (DrawPageForeground)
            bool pagePresents = _screens.Active is Screens.MenuPage { PresentsForeground: true };

            //The two presentation layers are hundreds of megabytes at 4K; once nothing has been presented for a few
            //seconds they are let go and rebuilt by the next page that presents (#591)
            if (trophyUp || confettiUp || pagePresents) _framesWithoutPresentation = 0;
            else if (++_framesWithoutPresentation == PRESENTATION_RELEASE_FRAMES) _pipeline.ReleasePresentationLayers();

            if (trophyUp || confettiUp)
            {
                BlendState blend = GraphicsDevice.BlendState;
                DepthStencilState depth = GraphicsDevice.DepthStencilState;
                RasterizerState raster = GraphicsDevice.RasterizerState;

                GraphicsDevice.SetRenderTarget(_pipeline.ForegroundTarget);

                //Transparent, not black: the target's alpha is the coverage the composite blends by, and
                //it has to say "nothing presented here" everywhere the cup is not — and, for the crystal
                //tier, how much of the cup is there everywhere it is
                GraphicsDevice.Clear(Color.Transparent);

                if (confettiUp) _confetti.Draw(_camera);
                if (trophyUp) _trophy.Draw(_camera);

                //The crystal's bend (#426), into a target of its own after the layer it belongs to, and before the scene
                //takes its bind - the DiscardContents rule above, which this keeps: each target is bound once a frame.
                //Cleared to zero, which is "no glass here, no shift".
                if (trophyUp && _trophy.Refracts)
                {
                    GraphicsDevice.SetRenderTarget(_pipeline.RefractionTarget);
                    GraphicsDevice.Clear(Color.Transparent);
                    _trophy.DrawRefraction(_camera);
                    _refractionToComposite = _pipeline.RefractionTarget;
                }

                GraphicsDevice.BlendState = blend;
                GraphicsDevice.DepthStencilState = depth;
                GraphicsDevice.RasterizerState = raster;
            }

            //The sky-replacing scenes (space, the dream, the cavern, the Moon) have no dome: their own pass is their sky.
            //With the Scenery row off (#808) every scene stands under the dome: a sky-replacing scene's
            //sky is its backdrop, and without it the frame was a black void round the island.
            bool sceneSky = SceneRenderer.ReplacesSky(_scene) && SceneryShown;

            //The weather runs off the same wall clock the balls pulse to, so it keeps drifting whatever the
            //game does. Handed to both shaders from the one field, which is what keeps the cloud the player
            //looks at and the shadow it throws across the cluster the same cloud. Stated before the scene target is
            //bound, because the sky's own pass needs it there (below), and after the cup, which draws with the
            //instanced effect as the frame before left it.
            //
            //Space is the one scene with no weather at all: its dome is not drawn (Space.fx covers the frame),
            //and the cloud coverage is zeroed on the instanced effect so the cluster, island and gun are not
            //crossed by the shadows of a deck nobody can see — InstancedModel.fx calls CloudSunlight
            //unconditionally, and a gain left standing from the scene before would go on shadowing this one.
            _clouds.Time = _wallClock;

            //The sun's shafts (#1340), asked once a frame and told to both ends of it: the sky that marks itself for them, below,
            //and the resolve that adds them. None without the scenery, which is what they come through
            SunShafts shafts = SceneryShown ? _sceneRenderer.SunShaftsFor(_scene, BuildSceneFrame(), _clouds) : null;
            _pipeline.SunShafts = shafts;

            //Whether the dome goes in behind the opaque scene (#1104, below) or as the frame's first draw (a phone, and Medium
            //and Low, whose target is multisampled: SkyPass.BehindScene holds why)
            bool skyBehind = SkyPass.BehindScene(_pipeline.SceneTarget);

            if (sceneSky)
            {
                _clouds.SuppressOn(_instancingEffect);

                //No dome this frame, so no target of the sky's own held for it
                _skyPass.Release();
            }
            else
            {
                //The ground's light on the deck (#509), stated every frame so no scene inherits the last one's.
                if (_sceneRenderer.TryGetGroundGlow(_scene, _wallClock, out Vector3 glowAt, out Vector3 glowColor, out float glowRange))
                    _clouds.SetGroundGlow(glowAt, glowColor, glowRange);
                else _clouds.ClearGroundGlow();

                _clouds.ApplyTo(_skyEffect);
                _clouds.ApplyTo(_instancingEffect);

                _skyCameraPositionParam.SetValue(_camera.Position);

                //The deck gives way to the volumes where they stand (#989): stated every frame, off wherever none are drawn
                _cloudVolumes?.ApplyToSky(_skyEffect, _clouds, CloudVolumesShown);

                //The sky's work in targets of its own, before the scene's is bound: the heaps of High and Ultra (#989)
                //marched into their display-size layer, and on the tiers that supersample (High and Ultra) the dome shaded
                //once a display pixel into the sky's own target (#1104, SkyPass.DISPLAY_RESOLUTION), except under the cities'
                //towers, where it is dearer than at every sample behind them (SkyPass.DisplayResolutionPays)
                _skyPass.Prepare(_camera, _clouds, _skyEffect, CloudVolumesShown ? _cloudVolumes : null, _pipeline.SceneTarget,
                    _pipeline.SupersampleFactor, SkyPass.DisplayResolutionPays(_scene, SceneryShown), marksOpenSky: shafts != null);
            }

            GraphicsDevice.SetRenderTarget(_pipeline.SceneTarget);

            //Cleared to the dome's horizon colour rather than a fixed one: at a wide aspect the bottom
            //corners can look below the horizon past both the dome and the island, and there any other
            //colour shows up as a band instead of blending into the hazed skyline.
            //The sky-replacing scenes clear to black instead: their pass covers every pixel of the frame, and black is
            //what would show if it ever did not.
            GraphicsDevice.Clear(sceneSky ? Color.Black : new Color(_rig.HorizonLinear));

            //A phone and a multisampled target draw the dome first, over the clear, as every frame did before #1104
            if (!sceneSky && !skyBehind) _skyPass.Draw(_camera, behindScene: false);

            //The sea's submerge fade for missed balls — the lagoon, the lake and the pond included, and a no-op in a scene without water (see SceneRenderer.ApplySeaSubmerge).
            //It takes how far the LENS is under the water, because since #159 the fade is released by exactly what
            //the tonemap's murk takes over (the same call answers both, at the resolve below).
            _sceneRenderer.ApplySeaSubmerge(_instancingEffect, _scene, LensUnderwater, seaShown: SceneryShown);

            //The kill plane's own fade for a ball about to be culled (#192) — scene-independent and pushed every
            //frame, including on the front end, which has no ball anywhere near it: see
            //SceneRenderer.ApplyKillPlaneFade and GameplayScreen.KILL_PLANE_Y's own remarks on why this asks the
            //screen for the value rather than keeping a second copy of it here.
            _sceneRenderer.ApplyKillPlaneFade(_instancingEffect, Screens.GameplayScreen.KILL_PLANE_Y, _scene);

            GraphicsDevice.BlendState = BlendState.AlphaBlend;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;

            //Stated rather than inherited, for the same reason: the scene's cull mode must not depend on
            //what the previous frame's last pass happened to leave behind.
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            //The setting: the backdrop, then the island standing in it. The two cities are the procedural
            //skyline under the shared shader's city technique; the other five are the SceneRenderer's
            //self-lit terrain and water, which need this frame's camera, sun and sky handed over.
            SceneFrame sceneFrame = BuildSceneFrame();

            //A scene's own celebration (#1401) takes the island, the gun and the balls down with the house lights and brings them
            //back: the rig stepped here, before anything is lit by it. False at once with no show on. The aurora steps its rig
            //for itself, after the sky (below).
            if (_scene != SceneKind.Aurora && _rig.StepSceneLight(_wallClock)) ApplySkyLighting();

            //The scene's own point lights (the neon ring, the savanna's campfire, space's planetshine) onto the
            //shared instanced effect, so the island, the gun and the balls take them as well as the towers. The
            //clock is the balls' own, so the campfire's light and its flame billboard cannot drift.
            _sceneLights.Apply(_scene, _sceneRenderer, _cityConfig.NeonLook, _wallClock);

            //The island's own event (#535): the volcano's eruption, off the wall clock the scene lights and the
            //thunder read, so the cracks in the basalt brighten with the crater. Zero in every other scene. Before the
            //island's first draw of the frame, which is the depth just below.
            _island.EventGlow = _scene == SceneKind.Volcano ? _sceneRenderer.VolcanoEruption(_wallClock) : 0f;

            //THE ISLAND'S DEPTH, BEFORE THE ENVIRONMENT (#1098). The environment's pixel programs are the dearest in the
            //frame, the GPU turns away a pixel behind what earlier draws wrote before its program runs, and the
            //island stands in front of the ground wherever the lens looks down on it (the front end's orbit and a level's
            //opening tour most of all; the play camera sees the island as a strip along the bottom of the frame, so play
            //saves the least): so the island's depth goes in first, with no colour, and every
            //pixel of the backdrop, the city and the wood that the island stands in front of is turned away unshaded.
            //The island itself is still drawn after them, below, where it always was, which is why no pixel moves
            //(ArenaIsland.DrawIslandDepth has the argument, and Backdrop.FollowsIslandDepth the two scenes left out: the
            //cavern, whose crystals blend and write depth, and the dream, where it does not pay). Not with the Scenery
            //row off (#808), when there is no environment to turn away, not on a phone, and never into a multisampled
            //target (Medium and Low on Windows): the renderer's answer takes the target and holds the reasons.
            //ONLY THE ISLAND: the gun and the cluster hide ground too, but their depth cannot go in first. From under
            //the plate the ceiling's glass bends a copy of the frame taken before they are drawn (#541), and that copy
            //has to hold the environment behind them.
            if (SceneryShown && _sceneRenderer.EnvironmentFollowsIslandDepth(_scene, _pipeline.SceneTarget))
                _island.DrawIslandDepth(_camera, _sceneEffectParams, _scene);

            //The Scenery row off (#808): none of the setting's own world - the backdrop or the city here, the wood, the
            //aurora's stand, what stands on the ground, the shaft under the drain and the weather below - only the sky,
            //the island and what plays on it. The lights and the light rig stay the scene's.
            if (!SceneryShown) { }
            else if (_scene == SceneKind.City || _scene == SceneKind.NeonCity)
            {
                //The city's windows keep their own rhythm off the wall clock — a city's lamps do not stop
                //because the game is paused
                _cityRenderer.CityWindowTime = _wallClock;

                //Culled to the frustum and ordered near to far first. The ordering is what pays: the city's
                //pixel shader is the most expensive in the frame, and in generator order most of what it
                //shades is a facade another tower is standing in front of. See City.PrepareVisible.
                _cityVisible = _city.PrepareVisible(_camera);
                _cityRenderer.Draw(_camera, _city.Visible, _cityVisible, _sceneEffectParams);

                //The roofs' equipment after the towers it stands on, in the same opaque state; the neon city
                //adds its extra pieces and the dishes' neon rings, and the beacons flash on the wall clock
                _rooftops.Draw(_camera, _scene == SceneKind.NeonCity, _wallClock);

                //The street level last of the city (#399): every pixel of it a tower stands in front of is
                //rejected by the depth test before the shader runs
                _streets.Draw(sceneFrame, _cityConfig.Streets, _scene == SceneKind.NeonCity, _cityConfig.NeonLook);
            }
            //The target goes in so space, the dream, the cavern and the big top can be shaded at the back buffer's
            //size and scaled up (#155, #1096, #1132). Passed rather than remembered, so it cannot be the one the pipeline held before a
            //resize, a fullscreen switch or a quality step replaced it.
            //The backdrop's first half (#1098): everything of it up to its first draw that writes no depth. The second
            //is drawn after the wood, below.
            else _sceneRenderer.DrawEnvironmentOpaque(_scene, sceneFrame, _pipeline.SceneTarget);

            //The forest's scattered trees, rocks and stumps, drawn after the forest terrain they stand on and
            //before the island: one draw per kind per mesh variant, and per material within a tree. The scene
            //gate stays here because the component draws the wood whenever it is called — where it sits in the
            //frame and whether this frame wants it at all are this file's business, not its.
            if (_scene == SceneKind.Forest && SceneryShown) _forestScatter.Draw(_camera, _sceneRenderer.FineMeshes, _sceneRenderer.ForestDeadWood);

            //The forest's firefly-like blinking lights (#487), on the same wall clock the roof beacon and the
            //campfire blink and flicker on.
            if (_scene == SceneKind.Forest && SceneryShown) _forestFireflies?.Draw(_camera, _wallClock);

            //The old lamps on their poles round the island (#1166), their bulbs on the clock SceneLights lit them on above
            if (_scene == SceneKind.Forest && SceneryShown) _forestLamps?.Draw(_camera, _wallClock);

            //THE SKY, BEHIND THE OPAQUE SCENE (#1104): the dome and the heaps over it, depth-read at the far plane, so every
            //pixel the ground, the wood, the city and the island's laid depth already own is turned away before Sky.fx, one
            //of the dearest programs in the frame, runs. No pixel moves: everything drawn since the clear is opaque and
            //writes its depth, and everything the environment blends over the sky is its second half, next (SkyPass has
            //the argument). Not later: from under the plate the ceiling's glass bends a copy of the frame taken before the
            //gun and the cluster are drawn (#541), and it has to hold the sky. SkyPass puts the three states stated above
            //back on its way out, which the second half needs.
            if (!sceneSky && skyBehind)
            {
                _skyPass.Draw(_camera, behindScene: true);

                //The one thing a lens sees cross the far plane is the city's street, and the band of it whose depth rounds
                //to 1 the sky just took: painted back, exactly that band (CityStreets.DrawAtFarPlane has the argument)
                if (SceneryShown && (_scene == SceneKind.City || _scene == SceneKind.NeonCity)) _streets.DrawAtFarPlane();
            }

            //The aurora AFTER the sky, though its wood is opaque: the wood stands only with the Scenery row on, when the aurora
            //is its own sky and no dome is drawn, so nothing it hides is shaded either way. What the place decides is the light
            //rig's step: with the row off the aurora stands under the dome, and a step re-pushes the dome's colours and sun
            //(ApplySkyLighting, through CloudField.ApplyDome). Taken after the dome, a step reaches the sky on the next frame,
            //as it does where the dome is drawn first or shaded before the scene target is bound (SkyPass.Prepare); taken
            //before it, the late dome at every sample would show a step a frame ahead of those and of the heaps marched in
            //Prepare.
            if (_scene == SceneKind.Aurora)
            {
                //Re-tinted here rather than in ApplySkyLighting (see there), on the scene's own tint: constant since
                //#963, so ApplySkyTint's value guard encodes the wood once and every later frame is a compare.
                _auroraScatter.ApplySkyTint(_sceneRenderer.AuroraGlowColor(_wallClock));

                //And the island, the gun, the balls and the wood take the curtains' light through the scene's own rig,
                //its back light following the arcs' breath on the same clock. The rig steps rather than slides
                //(SceneRenderer.AnimatesLightRig), so the re-light — whose walk is an iterator — runs only on a step.
                if (_rig.StepSceneLight(_wallClock)) ApplySkyLighting();

                if (SceneryShown) _auroraScatter.Draw(_camera, _sceneRenderer.FineMeshes, _sceneRenderer.ForestDeadWood);
            }

            //The backdrop's second half (#1098): what it blends over everything above without writing depth, to its end
            //(the sea, the lagoon and its beach, the storm, the fountains, the moons, the desert's creatures), over the sky
            //just drawn. A no-op for the two cities and for a scene with no such half. The sea's water laps the island, so
            //there the stone goes in before it (#1267, SceneRenderer.EnvironmentLapsIsland) and not where it is drawn below.
            bool lapped = SceneryShown && _sceneRenderer.EnvironmentLapsIsland(_scene);
            if (lapped) _island.DrawIsland(_camera, _sceneEffectParams, _scene);
            if (SceneryShown) _sceneRenderer.DrawEnvironmentBlended(_scene, sceneFrame);

            //THE HEAT SHIMMER AT THE SKYLINE (#1135): the outback's far horizon read again from a copy of the frame at wavering
            //angles. Here, because everything it may show is in the frame (the far plain and formations, the sky just drawn)
            //and everything that must stand clear of it comes after (the island's colour, the gun, the cluster); what is in
            //the frame already and nearer hides it by depth, the island's laid depth included, and its copy never reads them.
            //Before the ceiling glass's copy (#541), which therefore holds it. A no-op in every other scene and below High.
            if (SceneryShown) _sceneRenderer.DrawHorizonRefraction(_scene, sceneFrame, _pipeline);

            //The round island, opaque: its stone cap and concrete drum, over the depth they laid before the environment
            //(the test is LessEqual and the two draws are one call, so every sample passes on its own depth). Then the
            //dark well behind the glass drain, which is drawn in the solid-terrain scenes only — it fills the hole those
            //shaders cut in the ground, so the drain reads as a deep shaft rather than as a glass ring over bright sky
            //haze — and which brings the culling its open cone needs with it. Each slice owns the states its own
            //geometry wants; where they sit in the frame is this file's decision, which is the whole reason
            //ArenaIsland hands them over separately.
            if (!lapped) _island.DrawIsland(_camera, _sceneEffectParams, _scene);
            if (SceneryShown) _island.DrawPit(_camera, _sceneEffectParams, _scene);

            //The drain's gold bands with the island (#888), opaque and written into the depth buffer BEFORE the fires and
            //the fireworks, which every screen draws next, translucent and writing no depth: bands drawn after them were
            //tested against a buffer with no flame in it and painted the ring over a flame standing nearer the lens (the
            //front end's wide leg looks across the fires' ring at the funnel). The funnel's glass stays in DrawSettingGlass,
            //so the glass still goes over the bands. The ceiling glass's copy of the frame is taken after this, so it holds them.
            _island.DrawRims(_camera, _scene);

            //THE TRANSLUCENT BASELINE, STATED AGAIN ON THE WAY OUT (#667). Everything the caller draws after this -
            //the drain's glass, the ceiling's, the gun's window pane - inherits these three, and they were stated at
            //the top of this method, BEFORE the environment. A backdrop that leaves another behind changes how every
            //one of those looks, in its own scene only, with nothing to say so: PlantPass left Opaque on the meadow, the
            //mountains and the forest from #608 until #667, and the window pane came out a solid sheet there while it read as
            //glass on the savanna. Restated here, the baseline is this method's promise rather than every backdrop's.
            GraphicsDevice.BlendState = BlendState.AlphaBlend;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            return sceneFrame;
        }

        /// <summary>
        /// Re-runs the city generator when the scene crosses between the day city and the neon one, and does
        /// nothing at all otherwise. <b>They are two different cities</b> — a second seed and a skyline of its
        /// own — rather than one city under two lightings, which is what they were until the owner reported
        /// that the buildings stood in the same places at the same sizes in both.
        /// <para>
        /// The roofs and the street level follow the buildings they dress, through their own <c>Rebuild</c>;
        /// the renderer survives, so nothing needs re-lighting. Called from <see cref="SetScene"/> only — the
        /// one place a scene change happens. Nothing on the Potato path, which has no <c>_city</c> (#897).
        /// </para>
        /// </summary>
        private void EnsureCityLayout(bool neon)
        {
            if (_city == null || neon == _cityIsNeon) return;

            _cityIsNeon = neon;
            _city = new City(_cityConfig, neon, ArenaIsland.RADIUS);
            _rooftops.Rebuild(_city, _cityConfig);
            _streets?.Rebuild(_city);
            RebuildCityReflection();
        }

        //The map of the towers the windows mirror (#1065), with each city the scene builds, while the tier reflects (High and
        //Ultra): 12 MB the other tiers would never read, and its CPU copy (Field, 3.6 MB) the chapter intro frames the
        //facades by (#1119), so a tier without it shoots no facades. None under OpenGL ES, whose reflect technique is the
        //plain program (GraphicsSupport.CityReflections)
        private CityReflectionMap _cityReflection;

        private void RebuildCityReflection()
        {
            if (_cityRenderer == null) return;

            _cityReflection?.Dispose();
            _cityReflection = GraphicsSupport.CityReflections && QualityPreset.Presets[(int)_quality].CityReflections
                ? new CityReflectionMap(GraphicsDevice, _city) : null;
            _cityRenderer.CityReflection = _cityReflection;
        }

        /// <summary>
        /// What this program casts into the sun's shadow map (#470): the island, always — it is the host's
        /// and stands in every scene, front end included — the gun, which is a <b>session's</b> and is
        /// therefore cast by whatever <see cref="StandingGun"/> the session put there (or the front end's own, #1040), in the
        /// forest and the aurora the wood standing round both (#471, #963), and in the two cities the towers. <b>And the balls</b> (#470's own remaining half): every
        /// bucket <see cref="Balls"/> collected this frame <b>before</b> <see cref="BeginSceneDraw"/> — the cluster,
        /// the shots in flight, the loaded queue, the front end's preview. Not the balls a screen collects
        /// <b>after</b> it, on purpose, because they are not on the map: the landing ghost (#894), whose size beats
        /// where the depth pass would draw it whole, and the kind card's ball (#735).
        /// <para>
        /// The forest's and the aurora's stands are the host's objects the way the island is, which is why they cast from
        /// here and not from inside <see cref="SceneRenderer"/> with the savanna's scatter and the beach's palms. The
        /// aurora's casts under its Moon, that scene's key light.
        /// </para>
        /// <para>
        /// <b>Safe unconditionally</b> because every caller of <see cref="BeginSceneDraw"/> opens the frame's
        /// ball collection <b>before</b> it — <c>GameplayScreen.Draw</c> and <c>BackdropScreen.Draw</c> filled,
        /// <see cref="DrawSetting"/> empty — and that call runs the shadow pass first thing (see the long comment
        /// there): by the time this is reached, the buckets already hold this frame's balls and not the
        /// previous one's. <see cref="Prazsky.BS3D.BallRenderSet.DrawShadow"/> is a no-op on an empty bucket, so
        /// the empty frame simply casts nothing. ⚠ A new caller that skips the <c>BeginFrame</c> throws here —
        /// <see cref="DrawSetting"/> was one, and every keyboard exit from a result page crashed on it (#672).
        /// </para>
        /// </summary>
        private Action<Matrix> _drawShadowCasters;

        private void DrawShadowCasters(Matrix shadowViewProjection)
        {
            _island?.DrawShadow(shadowViewProjection);
            (StandingGun ?? MenuGun)?.CastShadow(shadowViewProjection);
            _balls?.DrawShadow(shadowViewProjection);

            //Scenery only where it is drawn (#808): the wood and the towers stay out of the map with the Scenery row off
            if (_scene == SceneKind.Forest && SceneryShown) _forestScatter?.DrawShadow(shadowViewProjection, _sceneRenderer.FineMeshes, _sceneRenderer.ForestDeadWood, _camera);
            if (_scene == SceneKind.Forest && SceneryShown) _forestLamps?.DrawShadow(shadowViewProjection);

            //The aurora's wood under its Moon (#963): the spruces' long shadows across the snow
            if (_scene == SceneKind.Aurora && SceneryShown) _auroraScatter?.DrawShadow(shadowViewProjection, _sceneRenderer.FineMeshes, _sceneRenderer.ForestDeadWood, _camera);

            //And the city's towers (#471). ⚠ ALL of them, not City.Visible: that set is culled to the
            //CAMERA's frustum, and a tower just off the side of the screen is exactly the one whose shadow
            //falls across the street the player is looking at. It is one instanced draw of some 1800 boxes
            //into the map either way, so the cull would buy nothing and cost the shadows that matter most.
            if ((_scene == SceneKind.City || _scene == SceneKind.NeonCity) && SceneryShown)
                _cityRenderer?.DrawDepth(shadowViewProjection, _city.Buildings, _city.Buildings.Length);
        }

        /// <summary>
        /// The gun a live session has standing on the island, or null while there is no session: set by
        /// <c>GameplayScreen</c>'s build and cleared by its teardown, because the gun's <i>pose</i> is the session's
        /// and not this host's — the host owns the rig, the session owns where it stands. <b>Both</b> what the shadow
        /// pass casts and what the front end draws come from it (#650), so a session that is kept for Continue —
        /// off the stack, with the main menu over the backdrop — has its gun drawn in the menu wherever its shadow
        /// falls, and no session means neither. The frame's gun, in order: <see cref="IStandingGun.CollectBalls"/>
        /// before <see cref="BeginSceneDraw"/>, <see cref="IStandingGun.Draw"/> after the ceiling's background grab,
        /// <see cref="IStandingGun.DrawGlass"/> after the ceiling's glass — the slots <c>GameplayScreen.Draw</c> uses.
        /// <para>
        /// An interface rather than a reach into the screen stack: the shadow pass runs at the top of
        /// <see cref="BeginSceneDraw"/>, before any screen has drawn.
        /// </para>
        /// </summary>
        internal IStandingGun StandingGun { get; set; }

        /// <summary>
        /// The front end's own gun (#1040), for the span of the backdrop's frame and no longer: <c>BackdropScreen.Draw</c> sets it
        /// when no session's gun stands and clears it once the frame is closed, so the shadow pass casts it exactly when the
        /// frame draws it — the frame <see cref="DrawSetting"/> runs after a teardown draws no gun and so casts none.
        /// <see cref="StandingGun"/>, a session's, always wins.
        /// </summary>
        internal IStandingGun MenuGun { get; set; }

        /// <summary>
        /// The air a session hangs its level in, over the scene being drawn: none, unless <c>wind=</c> asked for the testing
        /// table (<see cref="SceneWind.ForSession"/>, #1427). A session reads it once, when it builds a level's physics — after
        /// the level has applied its scene — and samples its gust every step.
        /// </summary>
        internal Prazsky.BS3D.Physics.WindField SessionWind(float? testingScale) => SceneWind.ForSession(_scene, _sceneRenderer, testingScale);

        /// <summary>
        /// What of the scene being drawn a ball comes down on or stops against (#1343, #1344,
        /// <see cref="SceneRenderer.TryGetSolids"/>), for the session's physics world: read when it builds a level's
        /// physics, after the level has applied its scene, and again when the scene or the Scenery row changes under the
        /// level (<c>GameplayScreen.FollowSceneChange</c>). False for a scene with no collider, and <b>false with the
        /// scenery off</b> (<see cref="SceneryShown"/>, the Scenery row): a ball must not come to rest on what is not drawn.
        /// <b>The Potato path answers with the ground it draws</b> (<see cref="PotatoBackdrop.Solids"/>, #1345), not the
        /// desktop's.
        /// </summary>
        internal bool TryGetSceneSolids(out SceneSolids solids) => TryGetSceneSolids(_scene, out solids);

        /// <summary>
        /// The water of the scene on the screen a ball can fall into (#1361, <see cref="SceneRenderer.TryGetWater"/>), asked when
        /// <see cref="TryGetSceneSolids(out SceneSolids)"/> is. False with the scenery off, and on the Potato path the cavern's lake
        /// and the meadow's pond alone (<see cref="PotatoBackdrop.TryGetWater"/>).
        /// </summary>
        internal bool TryGetSceneWater(out SceneWater water)
        {
            water = null;
            if (PotatoPath)
            {
                EnsurePotatoBackdrop();
                return _potatoBackdropScene == _scene && _potatoBackdrop?.TryGetWater(out water) == true;
            }

            return SceneryShown && _sceneRenderer != null && _sceneRenderer.TryGetWater(_scene, out water);
        }

        /// <summary>
        /// A ball went into the scene's water (#1361): the ring and the drops, where this path draws them (the Potato path draws none), and
        /// what is heard of it on every path (#1419, <see cref="BS3D.Audio.ProceduralAudio.PlaySplash"/>): the whole fall is one event, so most balls
        /// of a big one start nothing.
        /// </summary>
        /// <param name="at">Where it went through the surface.</param>
        /// <param name="speed">How fast it was falling, world units a second.</param>
        /// <param name="lived">When, on the clock of the world the ball is in, which stands under a pause as the ball does.</param>
        /// <returns>What was started for it, for the run's log.</returns>
        internal Prazsky.BS3D.SplashStart SplashInWater(Vector3 at, float speed, float lived)
        {
            if (!PotatoPath) _sceneRenderer?.Splash(_scene, at, speed, _wallClock);
            return Audio.PlaySplash(at, speed, lived);
        }

        /// <summary>
        /// Whether the scene draws High and Ultra's planting (<see cref="SceneRenderer.FineMeshes"/>): the forest's and the
        /// aurora's wood is the tier's (#1345), the daytime forest's with more trees than Medium's and the aurora's the same
        /// trees in other crowns, so a level's colliders follow a tier changed under it
        /// (<c>GameplayScreen.FollowSceneChange</c>).
        /// </summary>
        internal bool SceneFineMeshes => _sceneRenderer?.FineMeshes == true;

        /// <summary>
        /// Whether the forest being drawn has its snags (<see cref="SceneRenderer.ForestDeadWood"/>, from Medium, #1439), which a
        /// level's colliders follow as they do <see cref="SceneFineMeshes"/>: a snag is solid. False in every other scene, where
        /// the line between Low and Medium moves nothing a ball meets and the colliders are not built again for it.
        /// </summary>
        internal bool SceneDeadWood => _scene == SceneKind.Forest && _sceneRenderer?.ForestDeadWood == true;

        /// <summary>The tier whose planting is drawn, by name, for the <c>[colliders]</c> line: the tier's own whatever scene is up, so
        /// a change of scene alone does not read as one of tier.</summary>
        internal string ScenePlanting => SceneFineMeshes ? "High" : _sceneRenderer?.ForestDeadWood == true ? "Medium" : "Low";

        /// <summary>
        /// The same of any scene: the benchmark's physics segment hangs a level whose scene is not the one on screen.
        /// <para>
        /// <b>A city's towers are this class's own to hand out</b> (#1344): no backdrop holds a city, the Game does
        /// (<see cref="_city"/>), so its outline is taken from the city itself, the towers whose roofs stand over the kill
        /// plane (the streets lie under it). The city on screen where it is the one asked; the other city is laid out
        /// for the asking, which only the benchmark does. The Potato path lays out a city of its own (<c>PotatoBackdrop.CityOf</c>).
        /// </para>
        /// </summary>
        internal bool TryGetSceneSolids(SceneKind scene, out SceneSolids solids)
        {
            solids = null;

            //The Potato path's own backdrop, which draws another ground (#1345): the one on screen, built now if the scene
            //has just changed and the frame has not drawn it yet; another scene laid out for the asking (the benchmark)
            if (PotatoPath)
            {
                if (scene == _scene)
                {
                    EnsurePotatoBackdrop();
                    solids = _potatoBackdropScene == scene ? _potatoBackdrop?.Solids(Screens.GameplayScreen.KILL_PLANE_Y) : null;
                }
                else solids = PotatoBackdrop.SolidsOf(scene, _sceneSeedOffset, _cityConfig, ArenaIsland.TERRAIN_HOLE_RADIUS,
                    Screens.GameplayScreen.KILL_PLANE_Y);
                return solids != null;
            }

            if (!SceneryShown || _sceneRenderer == null) return false;

            if (scene is SceneKind.City or SceneKind.NeonCity)
            {
                if (_city == null) return false;

                bool neon = scene == SceneKind.NeonCity;
                City city = neon == _cityIsNeon ? _city : new City(_cityConfig, neon, ArenaIsland.RADIUS);
                solids = SceneSolids.City(city, Screens.GameplayScreen.KILL_PLANE_Y);
                return solids != null;
            }

            return _sceneRenderer.TryGetSolids(scene, out solids);
        }

        /// <summary>
        /// The drain's glass, after the frame's opaque work: the funnel composites over everything drawn so far —
        /// including the gameplay screen's balls, which is why this is a separate slice the session calls after its
        /// own 3D. The scene goes in because it picks which metal rings the drain (#404).
        /// <para>
        /// <b>The gold bands are not drawn here</b> but in <see cref="BeginSceneDraw"/>, with the island (#888), so
        /// they are in the depth buffer when the fires are drawn. The Potato path is the exception: there the bands are
        /// drawn here, after the fires' puffs, in the glass-first order their collar needs
        /// (<see cref="ArenaIsland.DrawGlass"/>).
        /// </para>
        /// </summary>
        internal void DrawSettingGlass() => _island.DrawGlass(_camera, _sceneEffectParams, _scene, drawRims: PotatoPath);

        /// <summary>
        /// How far the lens is under the sea this frame, 0 to 1: <see cref="SceneRenderer.LensSubmergedAmount"/>, the one
        /// figure the balls' submerge fade, the tonemap's murk and the fireworks all read (#159). And 0 with the Scenery row
        /// off (#808), which draws no water to be under.
        /// </summary>
        private float LensUnderwater => SceneryShown ? _sceneRenderer.LensSubmergedAmount(_scene, _camera.Position) : 0f;

        /// <summary>
        /// The translucent things that stand behind the ceiling's glass — the savanna's fires beyond the arena
        /// (#641, <see cref="SceneRenderer.DrawGrounded"/>, with the meadow's water and the Grid's walls of light) and the
        /// victory fireworks (#689) — drawn by a screen straight after <see cref="BeginSceneDraw"/>, with the setting and
        /// <b>before</b> <see cref="GrabCeilingBackground"/>, so the copy the ceiling's glass bends holds them. Every screen
        /// that draws the setting calls it.
        /// <para>
        /// The fireworks were drawn in <see cref="FinishSceneDraw"/>, last of the scene, until #689: after the pane and
        /// after both places the pane's copy can be taken, so no burst was ever in what the glass bends, and one behind
        /// the plate was painted over it afterwards, sharp — the pane reads depth without writing it since #299. Still
        /// inside the HDR pass here, so they bloom as before, and still drawn by the host's own call from whichever screen
        /// draws the setting, so they go on once the result page covers the session.
        /// </para>
        /// <para>
        /// ⚠ <b>Only what stands behind the arena</b> (<see cref="GroundedPart.BehindArena"/>): drawn before the cluster and the
        /// gun and writing no depth, it is painted over by both wherever they overlap. The play camera stands inside the
        /// fires' ring and sees every fire past the arena, but a flight home or the front end's wide leg stands outside it and
        /// looks at the arena across a fire or two, and the gun was painted over their flames (#1266). Those are drawn by
        /// <see cref="FinishSceneDraw"/>, after everything the screen draws. The shells are not parted: they go up from a ring
        /// 34 to 110 units out and burst 44 to 122 units up, over the arena, and by then the field is clear.
        /// </para>
        /// <para>
        /// <b>The drain's gold bands are in the depth buffer by now</b> (#888: <see cref="BeginSceneDraw"/> draws them
        /// with the island), so a flame standing nearer the lens than the ring is drawn over it and one behind it is
        /// hidden. ⚠ Drawn after this, with the glass, they paint over every flame the camera sees them across — the
        /// front end's wide leg, outside the fires' ring — because a flame writes no depth to be tested against.
        /// </para>
        /// </summary>
        internal void DrawTranslucentsBehindGlass(in SceneFrame sceneFrame)
        {
            //The Potato path (#789) has no scene renderer and no water to go under: the fireworks alone
            if (PotatoPath)
            {
                _fireworks?.Draw(_camera, 1f);
                return;
            }

            if (SceneryShown) _sceneRenderer.DrawGrounded(_scene, sceneFrame, GroundedPart.BehindArena);

            //Gone under the water (#761), fading with the murk as the lens goes down; the sea is the only scene with
            //water a lens can get under, and everywhere else the figure is 0
            _fireworks?.Draw(_camera, 1f - LensUnderwater);
        }

        /// <summary>
        /// Adds one short light to the <b>next</b> frame's scene lights (#389) — a blast lighting the cluster, the
        /// island and the gun around it. Stated per frame by whoever wants it, before <see cref="BeginSceneDraw"/>,
        /// and consumed there; see <see cref="SceneLights.SetFlash"/>.
        /// </summary>
        internal void SetSceneFlash(Vector3 position, Vector3 color, float range) =>
            _sceneLights.SetFlash(position, color, range);

        /// <summary>
        /// States that a ceiling plate hangs at <paramref name="plateWorld"/> this frame, so the sun's shadow pass
        /// shades what stands under its glass (#553). Stated per frame by the screen that draws the plate,
        /// <b>before</b> <see cref="BeginSceneDraw"/> (whose shadow pass consumes it), exactly as
        /// <see cref="SetSceneFlash"/> is; see <see cref="SceneRenderer.CastCeilingShadow"/>. Gated as the map is,
        /// so the scenes and the tier without a map carry no glass shadow either.
        /// </summary>
        internal void CastCeilingShadow(InstancedModelRenderer renderer, Matrix plateWorld) =>
            _sceneRenderer?.CastCeilingShadow(renderer, plateWorld.Translation);

        /// <summary>
        /// The ceiling's glass plate, drawn <b>without writing depth</b> — the session's plate from
        /// <c>GameplayScreen</c> and the front end's preview plate from <c>BackdropScreen</c> both come through
        /// here, so the state is stated once rather than in each of them.
        /// </summary>
        /// <remarks>
        /// <b>#299: the plate is translucent, so it must not leave an opaque silhouette in the depth buffer.</b>
        /// The whole scene pass runs under <see cref="DepthStencilState.Default"/> (stated in
        /// <see cref="BeginSceneDraw"/>), and the plate simply inherited it — it blended correctly on the frame
        /// and then wrote its depth like a wall. Everything drawn afterwards under
        /// <see cref="DepthStencilState.DepthRead"/> was then tested against that wall, and the victory
        /// fireworks are exactly that: they go in after the scene's own draws (see <see cref="FinishSceneDraw"/>)
        /// under <c>DepthRead</c> and additive blending. So every shell that burst beyond the glass from the
        /// camera's viewpoint was discarded, and from the play camera — low behind the gun, the plate filling
        /// the top of the frame over the cluster — that is most of the sky the display uses. The bursts
        /// appeared only once the released post-win camera had swung out to a vantage with no glass in the way,
        /// which is precisely how the fault was reported.
        /// <para>
        /// Reading depth is kept: the plate must still go behind the island, the cluster and the gun, all of
        /// which are opaque and in the buffer by the time this runs. Only the WRITE is dropped. The trophy's
        /// crystal tier already draws on exactly this pair of states, for the same reason.
        /// </para>
        /// <para>
        /// The state is restored to <see cref="DepthStencilState.Default"/> on the way out rather than left,
        /// because the scene pass is not finished here — the gun's own glass is still to come, and the next
        /// frame's opaque setting must not inherit a read-only buffer from this one.
        /// </para>
        /// <para>
        /// <b>The drain's glass (<see cref="DrawSettingGlass"/>) and the gun's window pane still write depth</b>,
        /// which is the same latent shape. Neither is between the lens and a burst — the funnel is below the
        /// island and the pane is a hand's width of the frame at the muzzle — so neither was touched here; the
        /// note is so that whoever meets the fault a third time can recognise it.
        /// </para>
        /// </remarks>
        internal void DrawCeilingGlass(InstancedModelRenderer renderer, Matrix world)
        {
            //#541: the frame the glass bends - taken here, just before the pane, unless the caller took it earlier
            //through GrabCeilingBackground, which it does from under the plate, the only place the difference shows.
            //Before the depth state below: the grab is a pass of its own and puts back what it found. Cleared after
            //the draw, so the next renderer through here cannot bend a copy that is not its own.
            if (RefractsCeiling && CeilingInView(renderer, world)) renderer.GlassBehind = _ceilingGlassBehind ??= _pipeline.GrabScene();

            GraphicsDevice.DepthStencilState = DepthStencilState.DepthRead;

            //A window to the sun's shafts (#1340): the pane that bends the frame writes its pixels whole, an alpha of 1, which
            //their mask would read as a wall. Without its alpha the mask keeps what stands behind the glass. The Potato
            //path draws this pane with no pipeline at all (#789), so the pipeline is asked null-safely (#1411)
            if (_pipeline?.SunShafts != null) GraphicsDevice.BlendState = SunShafts.ColourOnlyBlend;

            renderer.Draw(_camera, world, _sceneEffectParams);

            if (_pipeline?.SunShafts != null) GraphicsDevice.BlendState = BlendState.AlphaBlend;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;

            renderer.GlassBehind = null;
        }

        /// <summary>
        /// The cables and winches a plate hangs at <paramref name="plateWorld"/> by (#896), drawn on the side of its glass the
        /// camera sees them on. A screen that draws a plate calls this twice a frame and it draws in one of the two: with the
        /// setting, straight after <see cref="BeginSceneDraw"/> (<paramref name="overGlass"/> false), and after the pane
        /// (true).
        /// <para>
        /// From under the plate the rigging stands behind the glass, so it goes in with the setting: before the copy the pane
        /// bends (<see cref="GrabCeilingBackground"/>), and before <see cref="DrawTranslucentsBehindGlass"/>, whose fires and
        /// shells write no depth, so an opaque cable drawn after them would be painted over a flame standing in front of it.
        /// From level with the plate or above it, the copy is taken at the pane, where the winches standing in front of the
        /// glass would be bent into it beside themselves: so they are drawn after the pane, whose depth they are tested
        /// against. The line is the one <see cref="GrabCeilingBackground"/> draws, the plate's underside.
        /// </para>
        /// </summary>
        internal void DrawCeilingRigging(CeilingRigging rigging, Matrix plateWorld, bool overGlass)
        {
            if (CameraUnderCeiling(plateWorld) == overGlass) return;

            rigging.Draw(_camera, plateWorld, _sceneEffectParams, _sceneRenderer, _scene);
        }

        /// <summary>
        /// The copy of the frame the ceiling's glass bends this frame (#541), or null until one is taken - reset at
        /// the top of <see cref="BeginSceneDraw"/>, taken by <see cref="GrabCeilingBackground"/> or failing that by
        /// <see cref="DrawCeilingGlass"/>, which is how a frame bends exactly one copy and never last frame's.
        /// </summary>
        private Texture2D _ceilingGlassBehind;

        /// <summary>A run that said "plainceiling": the glass drawn unbent, for a paired cost measurement (#541).</summary>
        private readonly bool _plainCeiling;

        /// <summary>
        /// Whether the ceiling's glass bends what is behind it this frame (#541): the tier's answer
        /// (<see cref="QualityPreset.CeilingRefraction"/>), unless the run said "plainceiling".
        /// </summary>
        internal bool RefractsCeiling => !_plainCeiling && QualityPreset.Presets[(int)_quality].CeilingRefraction;

        /// <summary>
        /// Tells the host that everything drawn so far stands <b>behind</b> the ceiling's glass hanging at
        /// <paramref name="plateWorld"/> - true of the setting when the camera is under the plate - so the copy the
        /// glass bends is taken now, before the caller draws what hangs in front of it (#541). Call it straight
        /// after <see cref="BeginSceneDraw"/>, from a screen that will draw a plate this frame.
        /// <para>
        /// The point of taking it early is what the copy must NOT hold. From under the plate, the cluster, the gun
        /// and everything the session draws are between the lens and the glass; a copy taken at the pane would
        /// hold them, and a pixel of glass beside a ball would bend that ball into the pane - the classic leak of a
        /// screen-space refraction. Taken here, the copy is the sky and the backdrop, which is all that stands
        /// behind the plate from below. From level with the plate or above it the setting is no longer everything
        /// behind it - from above, the cluster is under the glass and must be bent with the rest - so this does
        /// nothing and <see cref="DrawCeilingGlass"/> takes the copy at the pane, where from above everything in
        /// the frame is beneath the glass.
        /// </para>
        /// <para>
        /// What it gives up, knowingly: something the caller draws after this that stands ABOVE the plate is not
        /// in the copy, and the pane, which writes its pixels whole, covers it where it passes behind the glass.
        /// Nothing the game draws between the two stands there. What stands BELOW the plate and holds no depth would
        /// be covered the same way - the additive layers, the aim beam among them - which is why the session draws
        /// its pane before those layers whenever <see cref="CameraUnderCeiling"/> says this copy was the one taken
        /// (#1013: the aim beam vanished wherever the plate stood behind it).
        /// </para>
        /// </summary>
        internal void GrabCeilingBackground(InstancedModelRenderer renderer, Matrix plateWorld)
        {
            if (!RefractsCeiling || renderer == null || !CeilingInView(renderer, plateWorld)) return;

            if (!CameraUnderCeiling(plateWorld)) return;

            _ceilingGlassBehind = _pipeline.GrabScene();
        }

        /// <summary>
        /// Whether the camera stands under the underside of the ceiling's glass hanging at <paramref name="plateWorld"/>:
        /// from there everything the session hangs under the glass stands between the lens and the pane, which is when
        /// <see cref="GrabCeilingBackground"/> takes its copy early (#541), the session draws its pane before the layers
        /// that hold no depth (#1013), and both screens draw theirs before the drain's glass (#1265).
        /// </summary>
        internal bool CameraUnderCeiling(Matrix plateWorld) => CeilingPlate.SeenFromUnder(_camera.Position, plateWorld);

        /// <summary>
        /// Whether any of the plate can be on screen this frame (#541) — the slab's own box, the one the renderer was
        /// fitted to, against the camera's frustum. The copy and the traced pane are paid only for a plate that can be
        /// seen: over a tall cluster the play camera frames the plate out of the top of the picture, and most levels
        /// are that. A box and not the slab's bounding sphere, measured: a sphere round a plate eleven units wide
        /// reaches several units past the pane's own faces, so over Icicle, the plate framed clean out of the top of
        /// the picture, it still said "in view" and the copy went on costing its 1.5 ms for nothing. Cached rather
        /// than built per frame, the frustum being a class (BestPractices.md).
        /// </summary>
        private bool CeilingInView(InstancedModelRenderer renderer, Matrix world)
        {
            _ceilingFrustum.Matrix = _camera.View * _camera.Projection;

            Vector3 centre = world.Translation, half = renderer.GlassHalfExtents;
            return _ceilingFrustum.Intersects(new BoundingBox(centre - half, centre + half));
        }

        private readonly BoundingFrustum _ceilingFrustum = new(Matrix.Identity);

        /// <summary>
        /// Called from <see cref="FinishSceneDraw"/>'s on-top slot when what it drew wrote display-referred colour (#929:
        /// the logo wordmark, whose <c>Draw</c> says so), so this frame's resolve lays it over the mapped frame
        /// instead of tonemapping it as light, with the veil it stands on (#1376). See
        /// <c>PostProcessPipeline.DisplayReferredLayer</c> and <c>PostProcessPipeline.TitleVeil</c>.
        /// </summary>
        internal void MarkDisplayReferredLayer(ScreenVeil veil)
        {
            if (_pipeline == null) return;

            _pipeline.DisplayReferredLayer = true;
            _pipeline.TitleVeil = veil;
        }

        /// <summary>
        /// The frame's close: what stands between the lens and the arena (a fire of the savanna's) and the scene's foreground
        /// weather (the mountain's snow, the sea's spray) settle over everything, and the resolve takes the HDR target to the back
        /// buffer. Display space from here on.
        /// </summary>
        /// <param name="drawMotion">The session's velocity pass (#402), run after the last of the scene and before
        /// the resolve when this frame is motion-blurred (<see cref="MotionBlurActive"/>); null from every screen that
        /// has nothing moving worth blurring, which is all of them but the session.</param>
        /// <param name="drawOnTop">What stands in FRONT of the whole scene (#600): drawn last of the HDR pass, after the
        /// weather and the fireworks, over a depth buffer cleared for it — so nothing the scene drew can cut into it, and
        /// it still takes the frame's bloom, and its exposure, curve and grain unless it marks itself display-referred
        /// (<see cref="MarkDisplayReferredLayer"/>, the logo wordmark on every tier but the Potato path's, #929, #981). The front end's 3D wordmark is
        /// the one caller. Not meant to be combined with <paramref name="drawMotion"/>: what stands on top is in no velocity pass, so the
        /// reconstruction would drag the moving scene's streaks across it. Nothing asks for both — the session, the only
        /// screen that blurs, has nothing to stand on top, and the front end passes no velocity pass.</param>
        internal void FinishSceneDraw(SceneFrame sceneFrame, Action<MotionBlur> drawMotion = null, Action drawOnTop = null)
        {
            if (PotatoPath)
            {
                FinishPotatoSceneDraw(drawOnTop);
                return;
            }

            //The cup's layer, filled by BeginSceneDraw if a cup is up this frame. Asked for here rather
            // than carried in a field: the pair of slices is one pipeline, and what the frame's close
            // consumes is what its opening produced.
            //The same two tests BeginSceneDraw opened the layer on, and they have to stay the same two: a
            //layer filled and not composited is a celebration drawn into a target nobody reads, and one
            //composited without being filled is last frame's contents blended over this one.
            //- or by DrawPageForeground, a page's own draw into it from the backdrop's frame (#856), spent here with it
            RenderTarget2D foreground = TrophyShown || (_confetti != null && _confetti.Active) || _pageForegroundDrawn
                ? _pipeline.ForegroundTarget
                : null;
            _pageForegroundDrawn = false;

            if (SceneryShown)
            {
                //The fires between the lens and the arena, over the gun, the cluster and every glass of theirs (#1266): the
                //rest went with the setting (DrawTranslucentsBehindGlass)
                _sceneRenderer.DrawGrounded(_scene, sceneFrame, GroundedPart.BeforeArena);

                //A no-op in the two cities and the desert, which carry no overlay weather
                _sceneRenderer.DrawOverlays(_scene, sceneFrame);
            }

            //The victory display is not drawn here since #689: it goes with the setting, before the ceiling glass's copy
            //is taken, so the glass bends a burst behind it (DrawTranslucentsBehindGlass) - still inside the HDR pass.

            //And what stands in front of all of it (#600), over a depth buffer of its own. A depth CLEAR rather than a
            //depth state that ignores the scene, because the caller still needs depth among its own surfaces (the
            //wordmark's letters occlude one another and hide their own keylines' far halves); and LAST, after the
            //weather, because anything drawn after the clear would test against the caller's depth
            //alone and show through the island. The copy the ceiling's glass bends (#541) was taken before this, so it
            //cannot hold the caller either. Nothing after it reads the scene's depth: the resolve samples colour only.
            //Whether the resolve has a display-referred layer to lay over the frame (#929): off unless the caller says
            //so this frame, through MarkDisplayReferredLayer, so a frame without the logo pays nothing for the read
            _pipeline.DisplayReferredLayer = false;
            _pipeline.TitleVeil = default;

            if (drawOnTop != null)
            {
                GraphicsDevice.Clear(ClearOptions.DepthBuffer, Vector4.Zero, 1f, 0);
                drawOnTop();
            }

            //The confetti used to be drawn HERE, after the shells and inside the same HDR pass — #242 moved it
            //out to the sharp foreground layer, where BeginSceneDraw now draws it and where the argument for the
            //move is written down. What it gave up in leaving: it no longer covers a firework it crosses (the
            //shells stay in the scene, so they are behind the whole layer), and the island no longer occludes
            //it. What it kept: the tonemap, which is what made the paper read as lit rather than luminous and
            //was the reason it sat in this pass at all (#215).

            //How far under the sea the lens is. Only the sea has water to get under, and only the drop cinematic
            //ever takes the camera down there — the play camera stands on the island. Zero everywhere else, which
            //is a no-op in the shader.
            //
            //It is SceneRenderer's answer since #159, not this file's arithmetic: the ball shader's submerge fade
            //is released by the same figure the murk arrives with (see ApplySeaSubmerge above), and two effects
            //that have to hand over cannot be reading two copies of one expression — this one and the Testbed's
            //were already two.
            float underwater = LensUnderwater;

            //And how far the frame has gone out of focus — the ACTIVE screen's answer and nobody else's,
            //amount and shape together (Screens.IFrameBlurSource: a page blurs the whole frame, the session
            //blurs precise aim's periphery only, #214). Asked here rather than tracked in a field of this
            //class: the ramp belongs to the screen whose moment it is, and that screen is also the only one
            //still being updated while it runs. The foreground layer goes in with it — not for the defocus,
            //which never sees it, but for the glare, whose pyramid it still feeds.
            float defocus = 0f, defocusFocus = 0f;
            if (_screens.Active is Screens.IFrameBlurSource focusSource)
            {
                defocus = focusSource.FrameBlur;
                defocusFocus = focusSource.FrameBlurFocus;
            }

            //The motion blur's velocity pass (#402), now that the scene is complete: it binds a target of its own, and
            //the resolve straight after is leaving the scene target anyway, so this costs the scene nothing extra.
            //The resolve consumes it; a frame that opens none resolves exactly as before.
            if (drawMotion != null && MotionBlurActive && _pipeline.MotionBlur != null) drawMotion(_pipeline.MotionBlur);

            //The benchmark's probe of the HDR scene (#988), on the one frame a segment it asks for, for the same reason
            CopyBenchmarkHdr();

            _pipeline.Resolve(_wallClock, underwater, defocus, defocusFocus, foreground);

            //And the layer back on top of the resolved frame, in display space now but through the same curve,
            //so the only difference from its old life inside the HDR pass is that the defocus stopped
            //reaching it.
            //
            //IT IS NOT COMPOSITED HERE ANY MORE (#242). This used to be the first thing after the resolve, and
            //the reason written down was that "the HUD, the page and its panels belong over the cup". The owner
            //ruled the other way on both halves of it — the sparkles should fall over the UI, and the cup may
            //cover a panel — so the composite is deferred to the END of the host's Draw, after the Myra desktop
            //has rendered and before the screenshot writer reads the back buffer. What is recorded here is only
            //THAT there is a layer to composite: the frame's close cannot do it itself once "last" means later
            //than the frame's close.
            //
            //Which does introduce the field the comment above deliberately avoided, and honestly so: while both
            //halves lived in this file, "what the frame's close consumes is what its opening produced" held
            //locally. The composite now happens in a third place, so the state has to be somewhere both can
            //see. It is cleared by the composite itself, so a frame that never reaches here cannot leave a
            //stale target for the next one to blend.
            _foregroundToComposite = foreground;
        }

        #endregion
    }
}
