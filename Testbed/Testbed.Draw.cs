using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.BS3D;
using Prazsky.BS3D.GameObjects;
using Prazsky.Core.Render;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using Testbed.Diagnostics;

namespace Testbed
{
    /// <summary>
    /// <b>The frame on the screen</b> — the scene into the HDR target, the resolve, the overlay over it — and
    /// the back buffer it lands in.
    /// </summary>
    /// <remarks>
    /// Split out of <c>Testbed.cs</c> in #73. The draw order here is the file's own decision and most of it is
    /// stated at the call sites: sky, the island's depth (#1098), backdrop, forest, island, gun, balls, smears, then
    /// the three glass surfaces nearest-last, then the snow. Two rules that are easy to break by moving a line: the
    /// <see cref="RasterizerState"/> is <b>stated</b> rather than inherited (the tonemap leaves
    /// <c>CullNone</c> and the overlay's <c>SpriteBatch</c> leaves its own, so what the scene culled used to
    /// depend on which ran last), and <see cref="BallRenderSet.BeginFrame"/> may be opened exactly once a frame
    /// — it advances per-ball state, so a second collection would double-step it while still looking correct.
    /// </remarks>
    public partial class Testbed
    {
        //mirrorcheck (#590) runs on this Draw rather than the first: by then the startup level has set its scene
        //and every scene effect's parameters have been pushed, which is all the probe reads.
        private const int MIRROR_CHECK_FRAME = 3;
        private int _mirrorCheckFrames;

        //The ceiling's pane, a window to the sun's shafts as the Game draws it (#1340, BS3DGame.DrawCeilingGlass)
        private void DrawCeilingPane()
        {
            if (_pipeline.SunShafts != null) GraphicsDevice.BlendState = SunShafts.ColourOnlyBlend;
            _ceilingPlate.Renderer.Draw(_camera, _ceiling.World, _sceneEffectParams);
            if (_pipeline.SunShafts != null) GraphicsDevice.BlendState = BlendState.AlphaBlend;
        }

        protected override void Draw(GameTime gameTime)
        {
            if (_options.MirrorCheck && ++_mirrorCheckFrames == MIRROR_CHECK_FRAME)
            {
                Environment.ExitCode = TerrainMirrorCheck.Run(GraphicsDevice, _sceneRenderer, _scene);
                Exit();
                return;
            }

            //This frame's ball collection, opened here rather than beside the rest of the scene block below —
            //moved for the balls' own shadow (#470's remaining half): the sun's shadow map is drawn next, and
            //casting the cluster into it needs the buckets already full. The Game never had to move this; its
            //screens already collect before their own BeginSceneDraw, which runs the shadow pass first thing.
            //Gated on _draw exactly as the scene block below is (F6, "Hide/show 3D rendering") and for the same
            //pairing reason: BeginFrame here is closed by the Draw call inside that block, further down, so the
            //two must open and close together or the NEXT frame's BeginFrame throws having found this one still
            //open. A ref struct local by design — see BallRenderSet's remarks — so it cannot leak past this method.
            if (_draw)
            {
                BallDrawFrame frame = _balls.BeginFrame(_camera);

                _collectedBalls = _collector.Collect(frame, (float)gameTime.ElapsedGameTime.TotalSeconds,
                    _physicsBalls, _shotBalls, _fallingBalls);

                CollectMagazineBalls(frame);
            }

            //The sun's shadow maps come first (#469): their own target, drawn before the scene's target is bound
            //(see SceneRenderer.DrawShadowMaps on why the order stands now that target is preserved). The effect
            //makes everything drawn through it RECEIVE, and the callback is what the island, the gun and now
            //the balls CAST with (#470) — they are this program's objects, so the renderer asks rather than
            //reaches.
            //The ceiling's glass shades what hangs and stands under it (#553) - stated per frame, consumed by the
            //shadow pass; glassshadow=0 leaves it out for an A/B in one process
            if (_draw && _ceilingShadowCasting) _sceneRenderer.CastCeilingShadow(_ceilingPlate.Renderer, _ceiling.World.Translation);

            //The casters as a delegate built once: a method group handed over here is a new delegate every frame
            _sceneRenderer.DrawShadowMaps(_scene, _camera, _rig.SunDirection, _instancingEffect, _drawShadowCasters ??= DrawShadowCasters);

            //The clouds run off the same scene clock the balls pulse to (the wall clock, started late by clock=),
            //so the weather keeps moving while the simulation is paused or slowed. Handed to both shaders from the one field, which is what
            //keeps the cloud you look at and the shadow it throws the same cloud. Stated before the scene target is
            //bound, because the sky's own pass needs it there (below).
            //
            //Space is the one scene with no weather at all: the dome is not drawn (Space.fx covers the frame),
            //and the cloud coverage is zeroed on the instanced effect so the balls, island and cannon are not
            //crossed by the shadows of a deck nobody can see - InstancedModel.fx calls CloudSunlight
            //unconditionally, and a gain left standing from the scene before would go on shadowing this one.
            _clouds.Time = SceneClock;

            //The sun's shafts (#1340), told to the sky that marks itself for them and to the resolve that adds them, as in the Game
            SunShafts shafts = _draw ? _sceneRenderer.SunShaftsFor(_scene, BuildSceneFrame(), _clouds) : null;
            _pipeline.SunShafts = shafts;

            bool domed = !SceneRenderer.ReplacesSky(_scene);

            //Behind the opaque scene (#1104) where the Game draws it there (SkyPass.BehindScene: not into a multisampled target,
            //which is ssaa=1 here), unless skyorder= pins first or late. With the 3D hidden (F6) there is no scene block to be
            //behind, and the sky is the frame's one draw either way.
            bool skyBehind = (_skyOrderPin ?? SkyPass.BehindScene(_pipeline.SceneTarget)) && _draw;
            _skyDrawnBehind = skyBehind;

            if (!domed)
            {
                _clouds.SuppressOn(_instancingEffect);

                //No dome this frame, so no target of the sky's own held for it
                _skyPass.Release();
            }
            else
            {
                //The ground's light on the deck (#509), stated every frame so no scene inherits the last one's.
                if (_sceneRenderer.TryGetGroundGlow(_scene, SceneClock, out Vector3 glowAt, out Vector3 glowColor, out float glowRange))
                    _clouds.SetGroundGlow(glowAt, glowColor, glowRange);
                else _clouds.ClearGroundGlow();

                _clouds.ApplyTo(_skyEffect);
                _clouds.ApplyTo(_instancingEffect);

                _skyCameraPositionParam.SetValue(_camera.Position);
                _cloudVolumes?.ApplyToSky(_skyEffect, _clouds, _sceneRenderer.FineMeshes);

                //The sky's work in targets of its own, before the scene's is bound: the heaps of High and Ultra (#989)
                //marched into their display-size layer, and above ssaa=1 the dome shaded once a display pixel into the
                //sky's own target (#1104; skyres=full shades it at every sample, and so do the cities, as the Game's do:
                //SkyPass.DisplayResolutionPays, which skyres=display overrides)
                _skyPass.Prepare(_camera, _clouds, _skyEffect, _sceneRenderer.FineMeshes ? _cloudVolumes : null, _pipeline.SceneTarget,
                    _pipeline.SupersampleFactor, _skyResPinned || SkyPass.DisplayResolutionPays(_scene, sceneryShown: true),
                    marksOpenSky: shafts != null);
            }

            //The scene goes through the HDR target; the crosshair and the text overlay are drawn after the
            //resolve, at native resolution and in display space, so they stay exactly as authored instead
            //of being softened by the downsample and bent by the tonemap curve
            GraphicsDevice.SetRenderTarget(_pipeline.SceneTarget);

            //Clear to the current dome's HORIZON colour (linear), not a fixed blue. At a wide aspect (21:9) the
            //bottom corners look below the horizon past the terrain's finite edge, and there a fixed clear colour
            //showed through as a blue band. Clearing to the horizon colour makes any such gap blend seamlessly
            //with the hazed skyline the terrain and dome both fade to there, so it is never seen as a seam.
            //The sky-replacing scenes (space, the dream) have no dome and no horizon, so they clear to black
            //instead: their pass covers every pixel of the frame, and black is what would show if it ever did not.
            GraphicsDevice.Clear(domed ? new Color(_rig.HorizonLinear) : Color.Black);

            //skyorder=first: the dome over the clear, depth off, as every frame was drawn before #1104
            if (domed && !skyBehind) _skyPass.Draw(_camera, behindScene: false);

            //The sea's submerge fade for missed balls — the lagoon, the lake and the pond included, and a no-op in a scene without water (see SceneRenderer.ApplySeaSubmerge).
            //It takes how far the LENS is under the water: since #159 the fade is released by exactly what the
            //murk at the resolve below takes over, and both read the one answer.
            _sceneRenderer.ApplySeaSubmerge(_instancingEffect, _scene,
                _sceneRenderer.LensSubmergedAmount(_scene, _camera.Position));

            //The kill plane's own fade for a ball about to be culled (#192) — scene-independent and pushed
            //every frame, unlike the sea's own: see SceneRenderer.ApplyKillPlaneFade.
            _sceneRenderer.ApplyKillPlaneFade(_instancingEffect, KILL_PLANE_Y, _scene);

            GraphicsDevice.BlendState = BlendState.AlphaBlend;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;

            //Stated rather than inherited. The last thing to touch the rasterizer in a frame is the
            //SpriteBatch drawing the overlay, which leaves its own state behind, and the tonemap pass
            //before it leaves CullNone - so what the scene culled depended on which of them ran last.
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            if (_draw)
            {
                //The environment — city, sea or terrain — is the backdrop and the thing seen past the island's
                //edge both. Either way the only physics floor is the drain's own mesh (FunnelPhysics.Build);
                //the round stone island is the platform, and stays in every scene.
                SceneFrame sceneFrame = BuildSceneFrame();

                //Scene point lights (campfire / neon / planetshine) onto the shared instanced effect, so the
                //balls, island, cannon and city are lit by them under every dome, on top of the sun and sky.
                //The clock is the one the scene itself is drawn on (SceneFrame.Time, clock= included), so the
                //campfire's light and its flame billboard cannot drift.
                _sceneLights.Apply(_scene, _sceneRenderer, _cityConfig.NeonLook, SceneClock);

                //The aurora's own wood takes the scene's own tint rather than the dome's (SkyLightRig.KeyTint's usual
                //cadence): constant since #963, so ApplySkyTint's value guard encodes it once. Gated on the scene,
                //unlike the forest's unconditional call, because no other scene has this tint to ask for.
                if (_scene == SceneKind.Aurora)
                    _auroraScatter?.ApplySkyTint(_sceneRenderer.AuroraGlowColor(SceneClock));

                //The island's own event (#535): the volcano's eruption on the scene clock, as the Game does it. Before
                //the island's first draw of the frame, which is the depth just below.
                _island.EventGlow = _scene == SceneKind.Volcano ? _sceneRenderer.VolcanoEruption(SceneClock) : 0f;

                //THE ISLAND'S DEPTH, BEFORE THE ENVIRONMENT (#1098), as the Game's BeginSceneDraw lays it. The
                //environment's pixel programs are the dearest in the frame, the GPU turns away a pixel behind what
                //earlier draws wrote before its program runs, and this program's game-mode camera looks down on the
                //island, which stands in front of much of the ground: with the island's depth in first, with no
                //colour, every pixel of the backdrop, the city and the wood that the island stands in front of is
                //turned away unshaded. The island itself is still drawn after them, below, where it always was, which
                //is why no pixel moves (ArenaIsland.DrawIslandDepth has the argument, and Backdrop.FollowsIslandDepth
                //the two scenes left out; never into a multisampled target, which is ssaa=1 here). envorder=
                //pins it on or off whatever the scene and the target say, which is how each of those claims is
                //measured and photographed; a run that isolates the arena draws the environment first (Testbed.cs).
                _islandDepthFirst = _environmentOrder switch
                {
                    EnvironmentOrder.First => false,
                    EnvironmentOrder.Island => true,
                    _ => !_arenaIsolated && _sceneRenderer.EnvironmentFollowsIslandDepth(_scene, _pipeline.SceneTarget)
                };
                if (_islandDepthFirst) _island.DrawIslandDepth(_camera, _sceneEffectParams, _scene);

                if (_scene == SceneKind.City || _scene == SceneKind.NeonCity)
                {
                    bool neon = _scene == SceneKind.NeonCity;
                    _cityRenderer.CityNeon = neon ? 1f : 0f;
                    _cityRenderer.CityWindowBrightness = neon ? _cityConfig.NeonLook.WindowBrightness : _cityConfig.WindowBrightness;
                    //Frustum-culled and ordered near to far, as the game draws it — see City.PrepareVisible
                    int visibleBuildings = _city.PrepareVisible(_camera);
                    _cityRenderer.Draw(_camera, _city.Visible, visibleBuildings, _sceneEffectParams);

                    //The roofs' equipment after the towers it stands on (#436), as the Game draws it
                    _rooftops?.Draw(_camera, neon, SceneClock);

                    //The street level last of the city (#399), as the Game draws it
                    _streets?.Draw(sceneFrame, _cityConfig.Streets, neon, _cityConfig.NeonLook);
                }
                else
                    //The target goes in so space, the dream, the cavern and the big top can be shaded at the back buffer's
                    //size and scaled up (#155, #1096, #1132). Passed rather than remembered, so it cannot be the one the pipeline held
                    //before a resize or a supersample change replaced it.
                    //The backdrop's first half (#1098): everything of it up to its first draw that writes no depth.
                    //The second is drawn after the wood, below.
                    _sceneRenderer.DrawEnvironmentOpaque(_scene, sceneFrame, _pipeline.SceneTarget);

                //The forest's scattered trees, boulders and stumps: after the terrain they stand on (with depth,
                //or they would draw through it) and before the island. The state they need is the opaque scene
                //state stated above — alpha blend, depth test and write, cull counter-clockwise — plus this
                //frame's point lights, already on the shared effect; the component touches none of it, so the
                //island's slices below are unaffected.
                if (_scene == SceneKind.Forest) _forestScatter?.Draw(_camera, _sceneRenderer.FineMeshes, _sceneRenderer.ForestDeadWood);
                if (_scene == SceneKind.Aurora && (_sceneRenderer.AuroraLayers & AuroraLayer.Wood) != 0)
                    _auroraScatter?.Draw(_camera, _sceneRenderer.FineMeshes, _sceneRenderer.ForestDeadWood);

                //The forest's firefly-like blinking lights (#487), on the same scene clock the beacon and the
                //campfire blink and flicker on — off pause, on with the game.
                if (_scene == SceneKind.Forest) _forestFireflies?.Draw(_camera, SceneClock);

                //The old lamps on their poles round the island (#1166), their bulbs on the clock SceneLights lit them on
                if (_scene == SceneKind.Forest) _forestLamps?.Draw(_camera, SceneClock);

                //THE SKY, BEHIND THE OPAQUE SCENE (#1104), as the Game's BeginSceneDraw draws it: the dome and the heaps,
                //depth-read at the far plane, so every pixel the ground, the wood, the city and the island's laid depth
                //already own is turned away before Sky.fx runs. No pixel moves (SkyPass has the argument; skyorder=first
                //is the frame before it, which is how that is shown). It puts the three states stated above the scene
                //block back on its way out, which the second half below needs.
                if (domed && skyBehind)
                {
                    _skyPass.Draw(_camera, behindScene: true);

                    //The band of the city's street whose depth rounds to 1, painted back after the sky took it, as the
                    //Game does (CityStreets.DrawAtFarPlane)
                    if (_scene == SceneKind.City || _scene == SceneKind.NeonCity) _streets?.DrawAtFarPlane();
                }

                //The backdrop's second half (#1098): what it blends over everything above without writing depth, to
                //its end (the sea, the lagoon and its beach, the storm, the fountains, the moons, the desert's
                //creatures), over the sky just drawn. A no-op for the two cities and for a scene with no such half.
                //The sea's water laps the island, so there the stone goes in before it (#1267), as in the Game.
                bool lapped = _sceneRenderer.EnvironmentLapsIsland(_scene);
                if (lapped) _island.DrawIsland(_camera, _sceneEffectParams, _scene);
                _sceneRenderer.DrawEnvironmentBlended(_scene, sceneFrame);

                //The outback's heat shimmer at the skyline (#1135), where the Game's BeginSceneDraw draws it: after the sky and
                //everything far, before the island's colour and the arena. On the scene clock, so clock= and clockstill hold
                //it as they hold the weather; outback=all/-shimmer takes it out
                _sceneRenderer.DrawHorizonRefraction(_scene, sceneFrame, _pipeline);

                //The round island, opaque: its stone cap and concrete drum, over the depth they laid before the
                //environment (the test is LessEqual and the two draws are one call, so every sample passes on its
                //own depth). Then the dark pit shaft behind the drain, which is drawn in the solid-terrain scenes
                //only and brings its own culling with it. Each slice owns the states its own geometry needs; where
                //they sit in the frame is this file's decision, which is the whole reason the component hands them
                //over separately.
                if (!lapped) _island.DrawIsland(_camera, _sceneEffectParams, _scene);
                _island.DrawPit(_camera, _sceneEffectParams, _scene);

                //Into a local because the glazing further down is drawn with the very same pose — it is set into
                //this tube, so the one matrix serves both rather than being built twice a frame
                Matrix barrelWorld = _cannon.BarrelWorld();

                _cannonRig.Draw(_camera, barrelWorld, _sceneEffectParams);
                _cannonRig.DrawCarriage(_camera, _cannon.CarriageWorld(), _cannon.WheelTravel, _cannon.SlideTravel, _sceneEffectParams);

                //Every ball on the scene, put out: one instanced draw call per type and LOD level. Collected
                //further up this method now, before the shadow map — see the comment there — rather than here;
                //this is only the close of the frame BeginFrame opened up there, on the WALL clock so the balls
                //keep breathing while the simulation is paused or slowed.
                //
                //Where this sits in the frame is still this file's: over the opaque scene, so the cluster and the
                //gun are in the depth buffer, and before the shots' additive smears and the drain's glass.
                //What this scene does to the balls (#1353, #1374), stated each frame so no scene change can leave it stale
                _balls.ApplyScene(_scene, _cityConfig.NeonLook, _sceneRenderer);
                _balls.Draw(SceneClock);

                //What the plate hangs from (#896), opaque, with the scene: the cables and the winches
                _ceilingRigging.Draw(_camera, _ceiling.World, _sceneEffectParams, _sceneRenderer, _scene);

                //The launch smears trailing the shots, over the opaque scene (which the depth buffer now holds,
                //so the cluster/cannon/platform occlude them) and additive, so they glow through the glare.
                //It states the three states it needs and puts back exactly what it found, so the frame's
                //translucent baseline - which the two glass draws below depend on - is still standing here.
                _smears.Draw(_camera);

                //The ceiling's plate before the drain from under it and after the drain otherwise, as the Game draws it (#1265)
                bool plateFirst = CeilingPlate.SeenFromUnder(_camera.Position, _ceiling.World);
                if (plateFirst) DrawCeilingPane();

                //The drain's gold beads and then its glass, after the shots' smears: the beads are opaque and
                //belong with the opaque scene, and the glass composites over everything already in the frame.
                _island.DrawGlass(_camera, _sceneEffectParams, _scene);

                if (!plateFirst) DrawCeilingPane();

                //The gun's own glass last of the three, because it is far and away the nearest: the loaded queue
                //is behind it and in the depth buffer by now, and so are the drain's cone and the ceiling's plate
                //the barrel is seen against. Composited first it would let both of those bleed through it.
                _cannonRig.DrawGlass(_camera, barrelWorld, _sceneEffectParams);

                //The savanna's fires, the meadow's water (#892) and the Grid's walls of light (#1116), then falling
                //snow, which settles over everything, so it is drawn last, in front of what it should hide. The
                //Testbed's plate bends nothing, so neither need go before it here.
                _sceneRenderer.DrawGrounded(_scene, sceneFrame);
                _sceneRenderer.DrawOverlays(_scene, sceneFrame);
            }

            //Underwater murk: only the sea has water the camera can get under, and zero (a no-op in the shader)
            //in every other scene. SceneRenderer's answer since #159 rather than this file's own arithmetic — the
            //ball shader's submerge fade is released by the same figure this tint arrives with, and two effects
            //that hand over cannot be reading two copies of one expression (this and the Game's were exactly that).
            float underwater = _sceneRenderer.LensSubmergedAmount(_scene, _camera.Position);

            //And nothing ever takes this frame out of focus: the defocus is the game's end-of-level effect,
            //and the testbed has no level that ends. Zero is a no-op in the shader and its targets are never
            //even built (see PostProcessPipeline.EnsureDefocusChain).
            _pipeline.Resolve(SceneClock, underwater, 0f);

            //The crosshair, in display space after the resolve: in free mode it marks where a shot from the camera
            //goes, so it is simply there (opacity 1); in game mode it appears only as precise aim engages, fading
            //in with PreciseAim.Blend, and marks the impact point the camera converges on - the overview's screen
            //centre points at nothing in particular. Everything else about it, the below-0.01 skip included, is
            //Crosshair's. The elevation clamp's blink (#431) is game mode's alone, the one mode the mouse aims the gun in.
            _crosshair.Draw(_spriteBatch, _gameMode ? _preciseAim.Blend : 1f, null,
                _gameMode ? _cannon.ElevationStrain : 0f, _pulseSeconds);

            base.Draw(gameTime);

            //Last, so it counts a frame that has actually been drawn end to end (the Game logs it from the
            //same place, for the same reason)
            if (_options.LogFrameRate) LogFrameRate((float)gameTime.ElapsedGameTime.TotalSeconds);

            //After the log line, so the idle is never counted as part of the frame it follows: what the cap
            //spends is real time between presents, and the reading has already been taken by here.
            CapFrameRate();

            //And the capture last of all, for the same reason the cap is after the reading: the readback stalls
            //the pipeline and encodes a PNG on this thread, about a tenth of a second, and a frame carrying
            //that must not be the frame a benchmark counts. What it writes is everything above - the resolve,
            //the crosshair and the text overlay - i.e. the frame as presented (#371). The clock is the wall
            //clock the clouds and the pulse run on, so a scheduled shot lands at the same moment whether the
            //simulation is running, slowed or frozen.
            _shots?.Service(_pulseSeconds, _scene);
        }

        //envorder= (#1098): whether the island's depth is laid before the environment. Auto asks the scene, as the Game
        //does; a run or an alt= variant pins it on or off
        private EnvironmentOrder _environmentOrder = EnvironmentOrder.Auto;

        //A run that isolates the arena (arena= or capprobe=, Testbed.cs): Auto answers "first" for its whole length
        private bool _arenaIsolated;

        //What the last frame did, which is what the [fps] line names: under Auto nothing else says what the scene answered
        private bool _islandDepthFirst;

        //skyorder= (#1104): null asks SkyPass.BehindScene, as the Game does; true pins the sky behind the opaque scene, false
        //first over the clear. And what the last frame did, which is what the [fps] line names
        private bool? _skyOrderPin;
        private bool _skyDrawnBehind;

        //skyres= named on the command line or in an alt= variant (#1104): the dial is obeyed in every scene, the cities included,
        //so what the display-resolution sky costs there can be measured; left out, the cities answer as the Game's do
        private bool _skyResPinned;

        /// <summary>
        /// What this program casts into the sun's shadow map (#470): the island, the gun, the balls
        /// (#470's own remaining half, behind the <c>ballshadow=</c> dial below) and in the forest the wood
        /// standing round them (#471). Handed to <see cref="SceneRenderer.DrawShadowMaps"/> with the map's
        /// target already bound and its states set.
        /// <para>
        /// <b>It casts exactly what the scene block above draws</b>, on the same conditions — the island
        /// honours <c>arena=</c> inside <see cref="ArenaIsland.DrawShadow"/>, and the gun is drawn in both
        /// modes, so it casts in both. A caster list that drifts from the draw list is a shadow with nothing
        /// standing in it, or a thing standing in the sun with no shadow. The balls follow the same rule
        /// through <c>_draw</c> (F6): this method does not check it directly, but the buckets it reads are
        /// only ever filled while <c>_draw</c> is true — see the collection moved to the top of <c>Draw</c>.
        /// </para>
        /// </summary>
        private Action<Matrix> _drawShadowCasters;

        private void DrawShadowCasters(Matrix shadowViewProjection)
        {

            _island?.DrawShadow(shadowViewProjection);

            if (_cannonRig != null && _cannon != null)
                _cannonRig.DrawShadow(shadowViewProjection, _cannon.BarrelWorld(), _cannon.CarriageWorld(),
                    _cannon.WheelTravel, _cannon.SlideTravel);

            //The cluster (#470's own remaining half). Gated by its own dial rather than shipped bare, on the
            //issue's own instruction: it is the project's heaviest pass, so it gets a measured on/off rather
            //than joining the island and the gun above unconditionally. See "ballshadow=" in ApplyPins.
            if (_ballShadowCasting) _balls?.DrawShadow(shadowViewProjection);

            //The wood, on the same gate the scene block draws it on (#471). It is the host's object like the
            //island is, which is why it casts from here and not from inside the renderer. The aurora's casts under
            //its Moon (#963).
            if (_scene == SceneKind.Forest) _forestScatter?.DrawShadow(shadowViewProjection, _sceneRenderer.FineMeshes, _sceneRenderer.ForestDeadWood, _camera);
            if (_scene == SceneKind.Forest) _forestLamps?.DrawShadow(shadowViewProjection);
            if (_scene == SceneKind.Aurora) _auroraScatter?.DrawShadow(shadowViewProjection, _sceneRenderer.FineMeshes, _sceneRenderer.ForestDeadWood, _camera);

            //And the city's towers (#471). ⚠ ALL of them rather than City.Visible, which is culled to the
            //CAMERA's frustum — a tower just off the side of the screen is exactly the one whose shadow falls
            //across the street being looked at. One instanced draw either way.
            if (_scene == SceneKind.City || _scene == SceneKind.NeonCity)
                _cityRenderer?.DrawDepth(shadowViewProjection, _city.Buildings, _city.Buildings.Length);
        }

        //The Game's counter restated rather than shared, because there is nothing to share it through: both are
        //a field pair and six lines against their own host's state. What matters is that the LINE is identical
        //in shape, so .claude/skills/benchmark reads either executable with one regex.
        //
        //Deliberately not InfoRenderer.CurrentFPS, which is what the overlay draws: that counter stops
        //advancing while the overlay is hidden (F12), and a benchmark run hides it.
        private float _fpsWindow;
        private int _fpsFrames;

        //Which entry of TestOptions.Alternation the run is currently drawn as. Entry 0 is applied at build
        //time beside the plain arguments, so the first window is already a named variant rather than whatever
        //the single-variant path left standing.
        private int _variant;

        //The line's own pins in the [fps] line's words, put together once
        private string _linePinsText;

        /// <summary>
        /// Switches to the next variant of <see cref="TestOptions.Alternation"/>, or leaves the run alone when
        /// nothing asked for a cycle. Called once per <c>[fps]</c> window and never on a per-frame path.
        /// <para>
        /// The reason it is here rather than in a script: on the integrated-Radeon laptop the CPU and the iGPU
        /// share one package power budget, so the sustained clock drifts between runs far enough to swallow
        /// the thing being measured — two runs of one unchanged variant came 33.6 and 25.7 ms apart, and under
        /// contention the variants compress towards each other, so a sweep read across runs says "nothing
        /// costs anything". Alternating inside a single process puts every variant under the same clock, the
        /// same driver state and the same neighbours, so what is left between two readings a second apart is
        /// what the two variants actually cost — once the GPU has drawn the frames of the variant before, which
        /// is what <see cref="MarkVariantSwitch"/> waits for (#1129).
        /// </para>
        /// <para>
        /// A variant is a list of the command line's own pins (#374), over the pins the line itself gives the run
        /// (<see cref="TestOptions.LinePins"/>). What may be alternated is decided by hysteresis in this program's own
        /// state (<see cref="TestOptions.Dials"/>); the frames still queued for the GPU are the switch's marker's
        /// business, for every dial alike.
        /// </para>
        /// </summary>
        private void AdvanceVariant()
        {
            if (_options.Alternation.Count == 0) return;

            _variant = (_variant + 1) % _options.Alternation.Count;
            ApplyPins(_options.Alternation[_variant].Pins);

            MarkVariantSwitch();
        }

        //The switch's marker in the GPU's command stream (#1129), made once at the first switch and reused: an
        //occlusion query with no draw between its Begin and End completes when the GPU has worked through every
        //command issued before it, i.e. the last frame of the variant switched away from. Null when nothing switches.
        private OcclusionQuery _switchMarker;

        //True from a switch until the window that follows may open (see SettleAfterSwitch); how many frames that
        //took, which the [fps] line reports; and the frame the marker was seen complete on, -1 before it is.
        private bool _settling;
        private int _settleFrames;
        private int _settleMarkerFrame;
        private float _settleSeconds;
        private bool _settleTimedOut;

        //Frames after the one the marker is first seen complete on that are still left out of the window. The
        //queue's arithmetic needs none (see SettleAfterSwitch); these cover being a frame or two out, because one
        //frame of the variant before costs the window a whole frame's difference and three frames of waiting
        //cost nothing.
        private const int SETTLE_MARGIN_FRAMES = 3;

        //A marker that has not come back in this long never will (a lost device): the window opens anyway and
        //its line says so, rather than the run hanging silently in a settle.
        private const float SETTLE_TIMEOUT_SECONDS = 10f;

        /// <summary>
        /// Drops a marker into the GPU's queue at a variant switch and holds the next <c>[fps]</c> window shut
        /// until the GPU has passed it (#1129). A single-variant cycle never switches and is left alone.
        /// <para>
        /// <b>The CPU runs about forty frames ahead of the GPU here</b>, and that is the whole reason. The Testbed
        /// presents at sync interval 0 through a windowed blt-model swap chain, and on the reference desktop
        /// (RX 6900 XT) about 38 presented frames queue before <c>Present</c> blocks, whatever MonoGame's
        /// <c>MaximumFrameLatency = 1</c> asks (the depth is measured; which layer allows it is not known). A frame's interval on the CPU, which is what
        /// <see cref="LogFrameRate"/> adds up, is then paced by the GPU finishing the frame submitted about 38
        /// frames earlier. Measured with every frame of a window printed: after a switch from the volcano to the
        /// Moon, frames 0 to 37 of the Moon's window ran at the volcano's 13.2 ms and frame 38 stepped to the
        /// Moon's 6.8, and the same 38 the other way round; after a <c>shot=</c>'s readback had emptied the queue,
        /// 41 frames ran at the 1 ms <c>fpscap=1000</c> period while the CPU refilled it. So a window opened on
        /// the switch carried 38 frames of the variant before — half a one-second window at 13 ms a frame — and a
        /// two-variant toggle at the review's pin read almost no difference at all (the outback and Mars, 12.06
        /// and 14.07 ms one scene a process, read 13.12 and 13.14 alternated). Nor is the depth fixed: it is the
        /// variant's own (the volcano queues about 38 frames with its sun shadows and about 50 without), so a
        /// switch that deepens it hands the window free frames and one that shallows it makes the window wait
        /// twice for some, and <c>shadow=0;shadow=1</c> (12.59 and 13.43 alone) read 11.43 and 15.09.
        /// </para>
        /// <para>
        /// Waiting is better than draining. Stalling the CPU on the marker would empty the queue, and the CPU then
        /// refills it at its own pace, which is the shot's cheap window again; and it would leave the GPU idle
        /// for a frame at every switch. Polling it lets the queue stay full, so the window that opens measures what
        /// a window of a single-variant run measures: the GPU's steady pace through frames of one variant.
        /// </para>
        /// </summary>
        private void MarkVariantSwitch()
        {
            if (_options.Alternation.Count < 2) return;

            _switchMarker ??= new OcclusionQuery(GraphicsDevice);
            _switchMarker.Begin();
            _switchMarker.End();

            _settling = true;
            _settleFrames = 0;
            _settleMarkerFrame = -1;
            _settleSeconds = 0f;
            _settleTimedOut = false;
        }

        /// <summary>
        /// One frame of the settle after a switch: counts it, and opens the next window once the switch's marker
        /// has come back and <see cref="SETTLE_MARGIN_FRAMES"/> more frames have gone by.
        /// <para>
        /// Why waiting for the marker is enough: with the queue Q frames deep, the interval the CPU measures for
        /// frame <c>t</c> is the GPU's time for frame <c>t - Q - 1</c> or so, and the marker is seen on the first
        /// frame whose tick came after the GPU finished the switch frame <c>i</c> — no earlier than <c>i + Q + 1</c>.
        /// So the interval of the frame after it is already a frame of the new variant, and
        /// <see cref="SETTLE_MARGIN_FRAMES"/> covers being a frame out either way. Nothing is assumed about Q
        /// itself, which is the point: another machine's driver, or a variant that leaves the GPU waiting on the
        /// CPU or that queues more or fewer frames than the one before, settles at whatever depth is really there.
        /// </para>
        /// </summary>
        private void SettleAfterSwitch(float elapsed)
        {
            _settleFrames++;
            _settleSeconds += elapsed;

            //IsComplete is a GetData that may flush, so it is asked until it answers and never again: it caches
            //its true once it has said it
            if (_settleMarkerFrame < 0 && (_switchMarker.IsComplete || _settleSeconds >= SETTLE_TIMEOUT_SECONDS))
            {
                _settleMarkerFrame = _settleFrames;
                _settleTimedOut = !_switchMarker.IsComplete;
            }

            if (_settleMarkerFrame < 0 || _settleFrames < _settleMarkerFrame + SETTLE_MARGIN_FRAMES) return;

            _settling = false;
            _fpsWindow = 0f;
            _fpsFrames = 0;
        }

        /// <summary>
        /// One line a second: the frame rate and every setting that changes what it means, so two runs — or two
        /// machines, or this executable against the Game — can be compared without remembering how each was
        /// launched. The arena's members are on it for the same reason the Game puts the city's drawn/total
        /// count on its own: it is a measurement run's whole subject, and a number taken with a member missing
        /// means something different from one taken with all five.
        /// </summary>
        private void LogFrameRate(float elapsed)
        {
            //Nothing counts while the GPU is still drawing the variant before the last switch (#1129)
            if (_settling)
            {
                SettleAfterSwitch(elapsed);
                return;
            }

            _fpsWindow += elapsed;
            _fpsFrames++;

            if (_fpsWindow < 1f) return;

            //Divided by the window actually measured rather than assumed to be a second: at the frame rates
            //this exists to measure, one frame overshoots it by more than a tenth
            //The live factor rather than the argument's, which a variant moves: the line has to say what was
            //actually shaded or it misreports the one setting that moves the number most
            //The island's LIVE members and probe, not the ones the command line asked for: under "alt=" they
            //change every window, and the line is what says which variant a reading belongs to
            bool alternating = _options.Alternation.Count > 0;
            int capProbe = _island.CapTriplanarProbe;

            //The line's own pins this window stood on (#1458), one its variant pins itself being in the variant's text instead
            _linePinsText ??= TestOptions.Describe(_options.LinePins);
            string pins = alternating ? _options.Alternation[_variant].Held : _linePinsText;

            //The frame time beside the rate (#374): every measurement written into docs/ or the journal is a
            //millisecond figure, and until this was on the line each one was a hand conversion of the rate -
            //an arithmetic step between the instrument and the record, done once per quoted number.
            float milliseconds = _fpsWindow / _fpsFrames * 1000f;

            //The sample count is on the line for the same reason ssaa is: an A/B that varies it can only be
            //believed if the run says which half it was, and MSAA is invisible in a still (#298).
            Console.WriteLine($"[fps] {_fpsFrames / _fpsWindow:F1} ({milliseconds:F2} ms) — {_scene}, dome {_skyModelNumber}, ssaa {_supersampleFactor}x"
                + $", msaa {_pipeline.SceneTarget?.MultiSampleCount ?? 0}x (asked {(_supersampleFactor > 1 ? 0 : _pipeline.MsaaSamples)})"
                + $", target {_pipeline.SceneTarget?.Width ?? 0}x{_pipeline.SceneTarget?.Height ?? 0} (rscale {_pipeline.RenderScale:0.##})"
                + $", detail {(_sceneRenderer.SceneDetail > 0.5f ? "full" : "reduced")}"
                //Only when it is NOT the shipped 1 (#471): a capture taken with the sun shadows turned down or
                //off has to say so on its own face, and a line that said "shadow 1" on every ordinary run would
                //be one more column to read past in every sweep that is not about shadows.
                + (_sceneRenderer.ShadowScale < 1f ? $", shadow {_sceneRenderer.ShadowScale.ToString("0.##", CultureInfo.InvariantCulture)}" : string.Empty)
                //Likewise only when the backdrops that ask to be shaded at display resolution are not (#1096: bdres=0)
                + (_sceneRenderer.BackdropsAtDisplayResolution ? string.Empty : ", bdres 0")
                + (_sceneRenderer.TerrainDepthFirst ? string.Empty : ", terraindepth 0")
                + (_sceneRenderer.LeafDepthFirst ? string.Empty : ", leafdepth 0")
                + $", {GraphicsDevice.PresentationParameters.BackBufferWidth}x{GraphicsDevice.PresentationParameters.BackBufferHeight}"
                + $", vsync {(_options.UncappedFps ? "off" : "on")}{(_options.FpsCap > 0 ? $" (cap {_options.FpsCap})" : "")}, arena {_island.Members}{(alternating || capProbe > 0 ? $", capprobe {capProbe}" : "")}, balls {_collectedBalls}"
                //Whether the window's last frame laid the island's depth before the environment (#1098: envorder=, or
                //under auto the scene's own answer, which nothing else on the line says) - before "variant", which the
                //sweep's reader takes to the line's end
                + $", envorder {(_islandDepthFirst ? "island" : "first")}"
                //Where the sky was drawn (#1104: skyorder=), for the same reason
                + $", skyorder {(_skyDrawnBehind ? "late" : "first")}"
                //And at what resolution the window's last frame shaded it (#1104: skyres=; "display" only above ssaa=1)
                + $", skyres {(_skyPass.DrawsAtDisplayResolution ? "display" : "full")}"
                //The dials nothing else on the line speaks of, pinned for the run - before "settled" and "variant", which
                //alt-paired.py reads from the line's end
                + (pins.Length > 0 ? $", pins {pins}" : string.Empty)
                //How long the window waited after its switch for the GPU to finish the variant before (#1129):
                //what says the reading is the variant's own, so .claude/skills/benchmark/alt-paired.py refuses a
                //cycling log without it, and what shows the queue's depth in frames on every line
                + (_switchMarker != null ? (_settleTimedOut ? ", NOT settled (the switch's marker never came back)" : $", settled after {_settleFrames} frames") : string.Empty)
                //The variant's own text last, in the caller's words rather than restated from the live
                //settings: a sweep is read by grouping the lines that carry the same name, and a dial the
                //rest of this line does not print (a ball material, an exposure) would otherwise leave two
                //variants looking identical in the log they are compared in.
                + (alternating ? $", variant {_options.Alternation[_variant].Spec}" : string.Empty));

            //Switch AFTER the line is written, so no window is a mixture of two variants on the CPU's side; the
            //switch's marker then keeps the next window shut until the GPU's side agrees (MarkVariantSwitch)
            AdvanceVariant();

            _fpsWindow = 0f;
            _fpsFrames = 0;
        }

        //When the next frame may be presented, on the wall clock, under fpscap=N. Stopwatch and not GameTime,
        //because what the cap spends is REAL time between presents; MonoGame's own fixed time step was the
        //other candidate and was refused, since it feeds Update a synthetic elapsed and runs it more than once
        //per Draw to catch up - which changes what the physics and every animation here are handed, in the one
        //mode whose whole purpose is to leave the frame alone and only measure it.
        private long _capNextFrameDue;

        /// <summary>
        /// Idles out the rest of the frame's period under <see cref="TestOptions.FpsCap"/>, so a scene cheaper
        /// than the cap stops running the card flat out (see that property for whose machine that crashed).
        /// A frame that already overran the period is never delayed and never made to pay it back: the debt
        /// would come out of the NEXT frame's idle and print a cheap frame as an expensive one.
        /// </summary>
        private void CapFrameRate()
        {
            if (_options.FpsCap <= 0) return;

            long period = Stopwatch.Frequency / _options.FpsCap;
            long now = Stopwatch.GetTimestamp();

            if (now >= _capNextFrameDue)
            {
                _capNextFrameDue = now + period;
                return;
            }

            //A SPIN, and deliberately never Thread.Sleep. Windows' default timer resolution is 15.6 ms, so
            //Sleep(1) hands the thread back at the next tick and costs about six milliseconds - measured here,
            //a 300 FPS cap slept its way down to 143 and a 400 FPS cap to 209, which is the instrument reading
            //its own idle instead of the frame. Spinning burns one core of twelve for the rest of the period,
            //in a mode that only ever runs under a benchmark, and holds the plateau on the cap itself.
            while (Stopwatch.GetTimestamp() < _capNextFrameDue) Thread.SpinWait(64);
            _capNextFrameDue += period;
        }

        /// <summary>
        /// Adds the magazine's queued balls to this frame's collection along the cannon axis: index 0 at the
        /// muzzle (the spawn point), the rest receding back towards the breech, so the player sees the colour
        /// that will fire and the ones behind it. Drawn as real balls — the same shader, pattern and emission as
        /// every other ball, through the same buckets — and unoccluded, a ball in the bore having nothing packed
        /// around it.
        /// <para>
        /// The magazine deliberately stayed with the callers when the rest of the ball drawing was hoisted:
        /// which colours are loaded, where the bore puts them and (in the Game) the transmute cross-fade are
        /// three different questions, and none of them is <see cref="BallRenderSet"/>'s.
        /// </para>
        /// </summary>
        /// <param name="frame">The collection <see cref="Draw"/> opened, passed along as <c>in</c> rather than
        /// reopened — a second <see cref="BallRenderSet.BeginFrame"/> in one frame is exactly the double-advance
        /// this type refuses.</param>
        private void CollectMagazineBalls(in BallDrawFrame frame)
        {
            //One read of the barrel's pose for the whole queue rather than one per ball, and taken AFTER the gun
            //has been updated this frame - a pose read before the barrel moves makes the queue lag a frame behind
            //the tube it is supposed to be inside, which reads as jitter. The balls take the barrel's own basis,
            //which is what stops them skewing in their slots, and the slide is already applied per slot. The
            //Testbed animates no recoil, so it passes none.
            BorePose pose = _magazine.Pose(_cannon, _cannonRig.PivotToFrontBall);

            //BallDrawFrame.Add rather than AddOriented: BorePose.SlotWorld has already built the matrix, writing
            //the slot's translation into the barrel's own basis rather than multiplying one in, and it hands the
            //position back because the LOD is picked by distance and reading a translation out of a matrix to
            //measure one is what goes wrong the day something is scaled.
            for (int slot = 0; slot < Magazine.SIZE; slot++)
            {
                Matrix world = pose.SlotWorld(slot, out Vector3 position);

                frame.Add(_magazine.Peek(slot), position, world, BallRenderSet.UNOCCLUDED, seed: _magazine.Serial(slot));
            }
        }

        private void SetGraphics(bool windowed = false)
        {
            _graphics.PreferredBackBufferWidth = windowed ? _options.WindowWidth : GraphicsDevice.DisplayMode.Width;
            _graphics.PreferredBackBufferHeight = windowed ? _options.WindowHeight : GraphicsDevice.DisplayMode.Height;
            _graphics.IsFullScreen = !windowed;

            //Borderless, not a DXGI mode switch - the Game's #157 fix, which never reached this copy (#400):
            //minimizing exclusive fullscreen tears down the swap chain's fullscreen state and the window never
            //came back. The back buffer is the display's size above either way, so the picture is the same.
            _graphics.HardwareModeSwitch = false;

            _graphics.SynchronizeWithVerticalRetrace = !_options.UncappedFps;

            _graphics.ApplyChanges();

            //Null-conditional for the constructor's call, which runs before LoadContent has built the
            //pipeline (the old in-class EnsureSceneTarget guarded on GraphicsDevice == null the same way)
            _pipeline?.EnsureTarget();

            IsMouseVisible = false;
            IsFixedTimeStep = false;
        }

        private void Graphics_PreparingDeviceSettings(object sender, PreparingDeviceSettingsEventArgs e)
        {
            e.GraphicsDeviceInformation.PresentationParameters.PresentationInterval = _options.UncappedFps ? PresentInterval.Immediate : PresentInterval.One;
            e.GraphicsDeviceInformation.GraphicsProfile = GraphicsProfile.HiDef;

            //The 3D scene never reaches the back buffer any more — it goes through the HDR target and
            //arrives as one already-resolved full-screen quad — so multisampling the back buffer would
            //cost memory and antialias nothing. Any MSAA now belongs on the scene target itself.
            e.GraphicsDeviceInformation.PresentationParameters.MultiSampleCount = 0;
        }

        private void Window_ClientSizeChanged(object sender, EventArgs e)
        {
            _camera.AspectRatio = GraphicsDevice.Viewport.AspectRatio;
            _info.RecomputeScale();
            _pipeline?.EnsureTarget();
            //The frustum's width just changed, and the fit is checked on both axes — keeping the walk, since the
            //window changing shape is not the gun being placed
            FitCannonAndGameCameraToMap(keepStance: true);
        }
    }
}
