using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The whole scene's lighting, derived from the sky dome it stands under (issue #39): hemisphere ambient —
    /// the zenith colour from above, the horizon's bounce from below — plus the tinted three-light rig, all in
    /// <b>linear radiance</b>. It existed value-for-value in all three executables until #75, and with it the
    /// four figures below and the sun tint, which was being re-derived at up to three separate sites per
    /// executable (one of them twice per frame).
    /// <para>
    /// The palette comes off the dome's own vertex colours, so it arrives sRGB-encoded and is decoded here.
    /// Everything after the decode scales, tints and lerps it, and none of that means anything until it is
    /// radiance: scaling an sRGB value by <see cref="ZENITH_AMBIENT_SCALE"/> does not make that much more
    /// light. Doing it in display space is what once had the ambient running some 38 % brighter than the rig
    /// asked for — see "Color management" in docs/rendering.md, the one area where a wrong claim about where a
    /// colour is decoded has already caused bugs twice.
    /// </para>
    /// <para>
    /// <b>Which renderers take part is deliberately not this class's business.</b> Each executable keeps its
    /// own enrolment list and its own reasons — the Testbed's ceiling is always there while the Game's is
    /// rebuilt per level and may be null, the map editor lights what its switches may show whether or not they show
    /// it (the island, the ceiling glass and its rigging beside the balls, the city and the wood), and all of them
    /// exclude the drain's pit shaft on purpose so no dome bleaches the inside of a hole in the ground. The
    /// rig is handed a list and never learns what a ceiling or a pit is.
    /// </para>
    /// </summary>
    public sealed class SkyLightRig
    {
        /// <summary>
        /// How far the key/fill lights are carried towards the horizon colour, and the back light towards the
        /// zenith, so the whole rig follows the mood of the sky rather than only the ambient term. The clouds
        /// borrow the same figure — deliberately, so the deck is lit by literally the same light as everything
        /// under it (see <see cref="CloudField"/> and "The weather" in docs/rendering.md). Public because it is
        /// the figure the record reaches for by name to explain a look: why every neutral vertical surface in
        /// this world reads warm (docs/scenes.md), and why a sky-replacing scene has to state its own rig rather
        /// than borrow the darkest dome — that would halve the sun through this very lerp
        /// (<see cref="SpaceLightingConfig"/>). No code outside this assembly reads it, and being a
        /// <c>const</c> it could not be re-pointed at runtime if any did.
        /// </summary>
        public const float SKY_TINT_STRENGTH = 0.5f;

        //The sky above is the stronger half of the hemisphere; bounce light from below is dimmer than the sky
        //it bounced from. Both were unnamed inline literals in all three executables.
        private const float ZENITH_AMBIENT_SCALE = 1.3f;
        private const float GROUND_BOUNCE_SCALE = 0.75f;

        //The "sun" is a POINT light, and this is how far out it stands: close enough for its direction to
        //visibly differ from object to object across the arena, which is what a light forty units away does
        //and a directional light at infinity cannot. Not to be confused with SunDirection, which is the one
        //direction the cloud shadow and the scene shaders are told about.
        private const float KEY_LIGHT_DISTANCE = 40f;

        /// <summary>
        /// The sun a scene with <b>no dome to read one off</b> keeps — the single direction all eighteen skies
        /// shared until #220 gave each its own (<see cref="SkyDome.SunDirectionOver"/>). The sky-replacing
        /// scenes (<see cref="SceneRenderer.ReplacesSky"/>) take it unless they state a sun of their own: they draw no dome at all, and letting the
        /// level's sky byte swing their sun would walk the Moon's Earth through its phases and slide the
        /// planet's terminator across its face on nothing but which palette a hidden dome happens to carry.
        /// </summary>
        public static readonly Vector3 DOMELESS_SUN_DIRECTION = -DefaultLighting.Light0Direction;

        /// <summary>
        /// The sun's own radiance before the dome tints it, in linear radiance and deliberately over 1 — it is
        /// a sun. Two things read it and they must agree: the lit side of a cloud, and the sun colour the
        /// self-lit scene shaders shade their terrain and water with. See
        /// <see cref="SunRadianceTinted"/>, which is that agreement made into one value.
        /// </summary>
        public static readonly Vector3 SUN_RADIANCE = new(1.7f, 1.66f, 1.55f);

        /// <summary>
        /// The sun's direction as the shaders want it — one direction for the whole scene, unlike
        /// <see cref="KeyLightPosition"/>, whose direction fans out from a point forty units away. The cloud
        /// shadow, the drawn sun disc and every scene shader read this one, and since #220 it is the dome's
        /// own, at the height the scene stands it (<see cref="SkyDome.SunDirectionOver"/>;
        /// <see cref="DOMELESS_SUN_DIRECTION"/> where the scene has no dome). It starts at that shared
        /// direction so a caller reading it before its first <see cref="SetSky"/> gets what every caller got
        /// before there was anything to follow.
        /// </summary>
        public Vector3 SunDirection { get; private set; } = DOMELESS_SUN_DIRECTION;

        /// <summary>Where the key light stands: <see cref="SunDirection"/> at <c>KEY_LIGHT_DISTANCE</c>.
        /// Cached rather than recomputed per renderer per call, which is what every executable did.</summary>
        public Vector3 KeyLightPosition { get; private set; } = DOMELESS_SUN_DIRECTION * KEY_LIGHT_DISTANCE;

        /// <summary>
        /// An instrument's pin: the height in degrees the dome's sun stands at instead of the scene's own, from the next
        /// <see cref="SetSky"/> (the Testbed's <c>sunheight=</c>, #1340). Null, which is what the Game and the map editor leave
        /// it at, takes the scene's. A scene with no dome over it (the Moon, the Big Top, whose sun is the renderer's) is not
        /// moved.
        /// </summary>
        public float? SunElevationPin { get; set; }

        /// <summary>The same for its bearing, in degrees from +Z towards +X as <c>SkyDome</c>'s <c>SUNS</c> has it: 180 is
        /// straight ahead of a level's opening view (the Testbed's <c>sunbearing=</c>, #1434).</summary>
        public float? SunAzimuthPin { get; set; }

        //The dome's sun over the scene, kept because Derive() runs again on every overcast step and the dome is only
        //handed over by SetSky.
        private Vector3 _domeSunDirection = DOMELESS_SUN_DIRECTION;

        /// <summary>
        /// Fully overcast ambient, in linear radiance: grey, and no dimmer than the clear sky it replaces. A
        /// cloud deck is a big lit diffuse source, so losing the sun does not darken what arrives from above so
        /// much as spread it out and take the colour out of it.
        /// </summary>
        private static readonly Vector3 OVERCAST_SKY = new(0.62f, 0.64f, 0.68f);

        private static readonly Vector3 OVERCAST_GROUND = new(0.34f, 0.35f, 0.37f);

        /// <summary>Seconds the overcast reading takes to catch up — about how long a sky takes to close over.
        /// It belongs with the palette it drives rather than with the caller that samples the cloud.</summary>
        private const float OVERCAST_RESPONSE_SECONDS = 2.5f;

        //May be null: a caller with no scene renderer simply has no scene that could state its own rig.
        private readonly SceneRenderer _sceneRenderer;

        private SceneKind _scene;

        //The wall clock an animated scene rig was last stepped to (StepSceneLight). Kept so a SetSky or an
        //overcast step in between re-derives the scene's rig at the same moment rather than at zero.
        private float _sceneClock;

        //Whether the last step found the scene's own celebration on (StepSceneLight): the step after it ends has to re-derive the
        //rig once more, or the scene stays at whatever light the show was stopped at
        private bool _celebrated;

        /// <param name="sceneRenderer">The scene renderer whose <c>TryGetLightRig</c> is consulted, or null for
        /// a caller with no scenes. All three executables have one, the map editor included — a level sets its
        /// scene from its own config, and previewing a sky-replacing level under the wrong sun is the one thing
        /// that editor exists to prevent.</param>
        public SkyLightRig(SceneRenderer sceneRenderer = null) => _sceneRenderer = sceneRenderer;

        /// <summary>A scene's own rig, asked when there is no scene renderer to ask (<see cref="SceneRig"/>).</summary>
        public delegate bool SceneRigLookup(SceneKind scene, float wallClock, out SceneLightRig rig);

        /// <summary>A scene's own key direction, asked when there is no scene renderer to ask (<see cref="SceneSun"/>).</summary>
        public delegate bool SceneSunLookup(SceneKind scene, out Vector3 direction);

        /// <summary>
        /// Where a host with no scene renderer gets a scene's own rig from (#829): the Potato path, whose scenes that
        /// replace the sky answer through <see cref="PotatoSceneRig"/>. Consulted only when the renderer is null, so a
        /// host with one is not asked twice.
        /// </summary>
        public SceneRigLookup SceneRig { get; set; }

        /// <summary>The same for the key direction a scene states for itself (the Moon's sun).</summary>
        public SceneSunLookup SceneSun { get; set; }

        /// <summary>The dome's zenith colour, decoded to linear. Never overridden by a scene — see
        /// <see cref="SetSky"/> — and handed to the scene shaders through <see cref="BuildSceneFrame"/>.</summary>
        public Vector3 ZenithLinear { get; private set; }

        /// <summary>The dome's horizon colour, decoded to linear. Never overridden by a scene.</summary>
        public Vector3 HorizonLinear { get; private set; }

        //The table FarField.fxh reads the drawn dome from, over direction.y (#551): its FAR_SKY_STEPS, FAR_SKY_Y0 and
        //FAR_SKY_DY, which must match. Eight steps of 0.05 run from 5.7 degrees below the horizon to 11.5 above it,
        //which holds every direction a far ground reaches the fade in; past either end the shader clamps.
        public const int FAR_SKY_STEPS = 9;
        private const float FAR_SKY_Y0 = -0.10f;
        private const float FAR_SKY_DY = 0.05f;

        /// <summary>
        /// The <see cref="FarSky"/> slot level with the horizon (direction.y 0): the sky as it is drawn at the skyline, which
        /// the forest's murk (#1121) and the volcano's land haze (#748) are made of. Stated off the table's own spacing, so a
        /// change to it moves this too.
        /// </summary>
        public const int FAR_SKY_HORIZON = (int)(-FAR_SKY_Y0 / FAR_SKY_DY + 0.5f);

        /// <summary>The direction.y a <see cref="FarSky"/> slot is the dome at.</summary>
        internal static float FarSkyDirectionY(int slot) => FAR_SKY_Y0 + slot * FAR_SKY_DY;

        /// <summary>
        /// The colour the dome is actually DRAWN in along the lowest directions, in linear radiance, filled by
        /// <see cref="SetSky"/> and handed to the open-ground scenes through <see cref="SceneFrame.FarSky"/> — what
        /// their far ground fades into so it disappears into the sky rather than ending against it (#551). One array
        /// for the rig's life, so a frame carries a reference and allocates nothing.
        /// </summary>
        public Vector3[] FarSky { get; } = new Vector3[FAR_SKY_STEPS];

        /// <summary>Hemisphere ambient from above, after the zenith scale, the overcast lerp and any scene
        /// override.</summary>
        public Vector3 SkyAmbient { get; private set; }

        /// <summary>Hemisphere ambient from below — the ground's bounce — after the same three.</summary>
        public Vector3 GroundAmbient { get; private set; }

        /// <summary>The key/fill tint, or the scene's own if it states one.</summary>
        public Vector3 KeyTint { get; private set; }

        /// <summary>The back light's tint, or the scene's own if it states one.</summary>
        public Vector3 BackTint { get; private set; }

        /// <summary>
        /// <see cref="SUN_RADIANCE"/> already tinted by the dome — the one value the lit side of a cloud
        /// (<c>CloudSunColor</c>) and <see cref="SceneFrame.SunColor"/> both want, and which every executable
        /// used to spell out twice.
        /// <para>
        /// It is derived from the <b>dome's</b> horizon and never from <see cref="KeyTint"/>, even though the
        /// two are the same expression whenever no scene overrides the rig. That is not an oversight and must
        /// not be "unified": a sky-replacing scene states its own key tint precisely because a dome-derived one
        /// would be a lie, and folding that override into the sun's radiance would change what the terrain
        /// shaders are told the sun is. Nothing reads this in those scenes today — they draw no cloud deck and
        /// no terrain — which is exactly why the error would go unnoticed.
        /// </para>
        /// </summary>
        public Vector3 SunRadianceTinted { get; private set; }

        /// <summary>
        /// How much cloud is overhead, 0 clear … 1 solid, smoothed by <see cref="StepOvercast"/>. Stays 0 for
        /// any caller that never steps it, and <c>Lerp(a, b, 0)</c> is bit-exactly <c>a</c>, so an executable
        /// with no weather gets the un-lerped ambient rather than an approximation of it.
        /// </summary>
        public float Overcast { get; private set; }

        /// <summary>
        /// The hook that hands the shared cloud field to an effect, carried into every
        /// <see cref="BuildSceneFrame"/>. Set it <b>once</b>, at load — a caller that assigns
        /// <c>clouds.ApplyTo</c> per frame allocates a fresh delegate per frame, which is what all three
        /// executables were doing on the draw path. Left null when there is no weather to apply, the cloud uniforms then staying
        /// zero so <c>CloudSunlight</c> returns a flat 1; the map editor's hook applies the deck or zeroes its coverage by its
        /// game-sky switch (#1210).
        /// </summary>
        public Action<Effect> CloudHook { get; set; }

        /// <summary>
        /// Reads the dome's palette, decodes it and re-derives the whole rig for the scene it is standing in.
        /// Call it wherever the executables called their own <c>ApplySkyLighting</c>: after every dome switch,
        /// after every scene change, and after any enrolled renderer has been recreated — a fresh renderer
        /// starts with the library's default rig and has never been told the dome's palette, which is what once
        /// left the Game's rebuilt ceiling glass unlit. Then <see cref="ApplyTo(List{InstancedModelRenderer})"/>.
        /// <para>
        /// A scene that states its own rig replaces the ambient and both tints, and <b>bypasses the overcast
        /// lerp with them</b>, which is right: there is no weather out in deep space to go overcast. The reason
        /// it states one at all is not purity — reaching for the darkest dome to get a dark sky halves the sun
        /// through the key tint and takes the drain's metallic gold beads with it. Note the scenes that do this
        /// are the sky-replacing ones as a group, not space alone; several comments and docs still say space.
        /// They keep <see cref="DOMELESS_SUN_DIRECTION"/> too, and for the plainer reason that there is no
        /// dome up there to read a sun off.
        /// </para>
        /// </summary>
        public void SetSky(SkyDome sky, SceneKind scene)
        {
            _scene = scene;

            ZenithLinear = ColorSpace.SrgbToLinear(sky.ZenithColor);
            HorizonLinear = ColorSpace.SrgbToLinear(sky.HorizonColor);
            _domeSunDirection = sky.SunDirectionOver(scene, SunElevationPin, SunAzimuthPin);

            for (int i = 0; i < FAR_SKY_STEPS; i++)
                FarSky[i] = sky.DrawnLinearAt(FarSkyDirectionY(i));

            Derive();
        }

        /// <summary>
        /// Follows the cloud straight over the arena and flattens the ambient towards
        /// <see cref="OVERCAST_SKY"/>/<see cref="OVERCAST_GROUND"/> as it thickens. The caller samples its own
        /// cloud field and steps this every frame, then re-applies.
        /// <para>
        /// <b>Overhead, not along the sun ray, and the difference matters:</b> the sun ray is what decides
        /// whether you are standing in a shadow, which the shader already answers per pixel, while what is over
        /// your head is what decides how much of the sky is still blue air. Sun behind a cloud with the rest of
        /// the sky open should take the shadows away and leave the ambient where it was, and reading both off
        /// one number would not let it. Only the <b>ambient</b> is touched: the key light is dimmed per pixel by
        /// the shader and dimming it here too would count the same cloud twice and darken everything uniformly,
        /// which is precisely the look this exists to avoid. Sun goes, sky stays — overcast reads <i>flat</i>,
        /// not dark.
        /// </para>
        /// <para>
        /// Deliberately not every executable's business: the Game leaves it alone because this palette is
        /// authored for a daylight sky and is brighter than its dusk dome's own, so lerping towards it would
        /// <i>lighten</i> a night city as the weather thickened (docs/game-session.md).
        /// </para>
        /// </summary>
        /// <param name="coverOverhead">How much cloud is over the arena right now, 0–1, averaged over a patch
        /// about as wide as a cloud — what lights the scene from above is how much of the sky is covered, not
        /// what happens to sit over one point of it.</param>
        /// <param name="elapsedSeconds">The frame's own elapsed time. The response is exponential and framed in
        /// seconds rather than as a per-frame constant, so it does not change with the frame rate.</param>
        public void StepOvercast(float coverOverhead, float elapsedSeconds)
        {
            Overcast = MathHelper.Lerp(Overcast, coverOverhead, 1f - MathF.Exp(-elapsedSeconds / OVERCAST_RESPONSE_SECONDS));

            Derive();
        }

        /// <summary>
        /// Steps a scene rig that moves with time — the aurora's, whose back light follows its curtains' breath (#963,
        /// <see cref="SceneRenderer.AnimatesLightRig"/>) — and says whether the rig changed. Call it every
        /// frame; when it returns true, push the rig to the renderers again exactly as after
        /// <see cref="SetSky"/>. A scene's own celebration of a won level (#1401, <see cref="SceneCelebration"/>) moves its rig
        /// too, for as long as it runs and one step after. For every other scene it is two tests and returns false.
        /// <para>
        /// <b>A bool rather than a re-push in here</b>, because which renderers take part is each caller's
        /// (see the class doc), and because the scene steps its rig rather than sliding it: the answer is
        /// false on nearly every frame, so a caller whose walk allocates (the Game's is an iterator) pays for
        /// it about once a second at most, and not sixty times.
        /// </para>
        /// </summary>
        /// <param name="wallClock">Wall-clock seconds — the clock the scene's own sky and its ground are
        /// drawn on, or the island's light and the sky above it fall out of step.</param>
        public bool StepSceneLight(float wallClock)
        {
            bool celebrating = _sceneRenderer?.Celebration.RunsIn(_scene) == true;
            if (!SceneRenderer.AnimatesLightRig(_scene) && !celebrating && !_celebrated) return false;

            _celebrated = celebrating;
            _sceneClock = wallClock;

            Vector3 key = KeyTint, back = BackTint, sky = SkyAmbient, ground = GroundAmbient;
            Derive();

            return KeyTint != key || BackTint != back || SkyAmbient != sky || GroundAmbient != ground;
        }

        private void Derive()
        {
            //Where the light lives, which since #220 is the dome's business rather than one constant's — a
            //blood-red dusk and a bright morning used to throw identical shadows. Ungated on _sceneRenderer,
            //unlike the rig override below: ReplacesSky is a static reading of the SceneKind the caller
            //already stated, not something an instance has to be asked.
            SunDirection = SceneRenderer.ReplacesSky(_scene) ? DOMELESS_SUN_DIRECTION : _domeSunDirection;

            //...unless the scene states a sun of its own, which only the Moon (#508, its low Apollo sun) and the Big Top (its spot rig's key) do.
            if (_sceneRenderer != null && _sceneRenderer.TryGetSunDirection(_scene, out Vector3 sceneSun))
                SunDirection = sceneSun;
            else if (_sceneRenderer == null && SceneSun != null && SceneSun(_scene, out Vector3 statedSun))
                SunDirection = statedSun;

            KeyLightPosition = SunDirection * KEY_LIGHT_DISTANCE;

            //The key/fill lights (the "sun" side) take on the horizon colour, the back light the zenith
            Vector3 domeKeyTint = Vector3.Lerp(Vector3.One, HorizonLinear, SKY_TINT_STRENGTH);

            //Taken off the dome before any override, and the property's own doc says why that is load-bearing
            SunRadianceTinted = SUN_RADIANCE * domeKeyTint;

            KeyTint = domeKeyTint;
            BackTint = Vector3.Lerp(Vector3.One, ZenithLinear, SKY_TINT_STRENGTH);
            SkyAmbient = Vector3.Lerp(ZenithLinear * ZENITH_AMBIENT_SCALE, OVERCAST_SKY, Overcast);
            GroundAmbient = Vector3.Lerp(HorizonLinear * GROUND_BOUNCE_SCALE, OVERCAST_GROUND, Overcast);

            if (_sceneRenderer != null ? _sceneRenderer.TryGetLightRig(_scene, _sceneClock, out SceneLightRig rig)
                : SceneRig != null && SceneRig(_scene, _sceneClock, out rig))
            {
                SkyAmbient = rig.SkyAmbient;
                GroundAmbient = rig.GroundAmbient;
                KeyTint = rig.KeyTint;
                BackTint = rig.BackTint;
            }
        }

        /// <summary>Pushes the rig onto one renderer, and nothing else — at full strength, which it states
        /// explicitly so a renderer moved between this and <see cref="ApplyToGlass"/> carries no leftover.</summary>
        public void ApplyTo(InstancedModelRenderer renderer)
        {
            if (renderer == null) return;

            renderer.LinearLightRig = true;
            renderer.SkyColor = SkyAmbient;
            renderer.GroundColor = GroundAmbient;
            renderer.KeyLightPosition = KeyLightPosition;
            renderer.DirLightStrength = 1f;
            renderer.SetLightTint(KeyTint, BackTint);
        }

        /// <summary>
        /// Sky-ambient luminance (<see cref="ColorSpace.Luminance"/>, in linear radiance) at and above which
        /// glass standing against the sky keeps the full three-light rig — about what a daylight dome's
        /// zenith derives to, so the day scenes are untouched by <see cref="ApplyToGlass"/>. The
        /// sky-replacing scenes' stated rigs sit near a fifth of it and the Moon's near a seventh, which is
        /// what actually dims their glass.
        /// </summary>
        private const float GLASS_FULL_RIG_LUMINANCE = 0.25f;

        /// <summary>
        /// Pushes the rig onto a <b>translucent renderer that stands against the sky itself</b> — the ceiling
        /// glass plate — with the three directional lights scaled by how bright that sky is
        /// (<see cref="SkyAmbient"/>'s luminance over <see cref="GLASS_FULL_RIG_LUMINANCE"/>, saturated).
        /// <para>
        /// What hides the plate's straight edges in a dome scene is not a treatment on the plate but the dome
        /// itself: the glass is lit from the very palette that shows through it, so its 40 % term tracks the
        /// 60 % show-through in hue and brightness. The sky-replacing scenes broke that pact from the other
        /// side — their rigs deliberately keep the sun at full strength so a dark scene does not take the
        /// balls and the drain's gold beads with it (see <see cref="SetSky"/>), and that undimmed key on the
        /// glass made the plate a bright slab over a near-black backdrop, hard box edges and all (#156). This
        /// push restores the pact for the one surface whose backdrop <i>is</i> the sky: opaque objects keep
        /// their authored sun, the glass follows the sky it is seen against. A dusk dome dims its glass the
        /// same way, by the same measure, with no scene knowledge in here.
        /// </para>
        /// <para>
        /// Only the three-light rig is scaled, and through the renderer's own
        /// <see cref="InstancedModelRenderer.DirLightStrength"/> — the tints themselves are the shared
        /// effect's DirLight* colors, one set for the whole scene, so scaling them here would dim every
        /// renderer drawn after the glass (which is exactly what the first cut of this did). The hemisphere
        /// ambient and the Fresnel sky reflection already follow the rig's own colours, the scene point
        /// lights stay at full strength (a cave's own glow still reaches the pane), and the emissive
        /// step-down flash is deliberately untouched — it is added after lighting (see <c>EmissiveTint</c> in
        /// InstancedModel.fx) and reads better, not worse, on a dark pane. Which renderer is "the glass
        /// against the sky" stays the caller's decision, like the enrolment lists themselves: the rig still
        /// never learns what a ceiling is.
        /// </para>
        /// </summary>
        public void ApplyToGlass(InstancedModelRenderer renderer)
        {
            if (renderer == null) return;

            ApplyTo(renderer);

            renderer.DirLightStrength =
                MathF.Min(1f, ColorSpace.Luminance(SkyAmbient) / GLASS_FULL_RIG_LUMINANCE);
        }

        /// <summary>
        /// The floor <see cref="ApplyToPresented"/> holds <see cref="InstancedModelRenderer.SkyColor"/> to, in
        /// linear radiance. Measured against the Moon, which is the worst case by construction: its rig states
        /// the sky half near-black on purpose (the "sky" is airless space, so there is nothing to reflect —
        /// see <see cref="SceneRenderer.TryGetLightRig"/>'s own note on it), and against that a trophy with #232's own dark
        /// metal diffuse read as a near-silhouette, its Fresnel rim the only thing left lit. This is not
        /// "how bright a dome's sky ambient normally runs" — the clear-day domes clear it on their own — it is
        /// "how dim a REWARD may be read at and still be read".
        /// </summary>
        private const float PRESENTED_MIN_SKY_LUMINANCE = 0.35f;

        /// <summary>The ground half's own floor, lower than the sky's — a shadowed underside staying darker
        /// than the lit top is part of what a reflection is, so only the extreme (a dome whose ground half is
        /// ALSO near-black) needs catching here.</summary>
        private const float PRESENTED_MIN_GROUND_LUMINANCE = 0.05f;

        /// <summary>
        /// Below this luminance a colour is too dark for its hue to be trusted (#1310): <see cref="LiftInHue"/> blends
        /// from the colour's own hue at and above it to a flat grey at zero, so a near-black rig's stray impurity is not
        /// scaled into a tint (the Moon's sky is about 0.001).
        /// </summary>
        private const float PRESENTED_HUE_TRUSTED_LUMINANCE = 0.03f;

        /// <summary>
        /// <b>How strongly the scene reaches the presented metal</b> (#1310), one figure for every scene, as the owner's
        /// note asked: 0 is the cup before #1310 less its dark edge (the dark-scene floor a flat grey, no rim light), 1
        /// lifts the floor wholly in the scene's own hue (<see cref="LiftInHue"/>) and draws the rim light at
        /// <see cref="PRESENTED_RIM_GAIN"/>. The Fresnel band mirrors the scene in its own colour at any value (the
        /// shader's split of Schlick, InstancedModel/PolishedMetal.fxh), and the alloy's own part keeps half its hue.
        /// </summary>
        public const float PRESENTED_SCENE_INFLUENCE = 1f;

        /// <summary>
        /// How bright the polished cup's rim light is at full <see cref="PRESENTED_SCENE_INFLUENCE"/>
        /// (<see cref="InstancedModelRenderer.PolishedRimColor"/>, #1310), in linear radiance on the accent's brightest
        /// channel. At 0.45 the aurora's green rim was a pixel nobody would see at 1920x1080.
        /// </summary>
        private const float PRESENTED_RIM_GAIN = 0.7f;

        /// <summary>
        /// How much more saturated the rim's accent is than the rig's back light (#1310), the saturation measured against
        /// its brightest channel and capped at a pure hue. A dome's back light is white lerped half-way to its zenith
        /// (<see cref="SKY_TINT_STRENGTH"/>), pale by construction, and the rim is meant to read as the scene's colour.
        /// </summary>
        private const float PRESENTED_ACCENT_SATURATION = 2f;

        /// <summary>
        /// Pushes the rig onto a renderer that must stay legible whatever dome it is read against — the
        /// trophy cup (#232's second half). <see cref="ApplyTo(InstancedModelRenderer)"/>'s ordinary push is exactly right for most of
        /// every scene: the cup reflects the level's own dome, which is the whole point of enrolling
        /// it at all. It only fails where a dome's rig is <i>itself</i> near-black by design rather than by
        /// mood — the Moon's airless sky, or the cavern's dim bioluminescent one — where a reward that goes
        /// on being <i>read</i> against a scene the player is looking at needs a floor the scene itself does
        /// not have to keep.
        /// <para>
        /// <b>The polished metal is lifted in the scene's own hue</b> (#1310): its sky and ground are scaled up to the
        /// floor's luminance (<see cref="LiftInHue"/>), so the light added under a dark scene is that scene's colour and
        /// the cup's Fresnel band mirrors the aurora's blue-green and the big top's red, and it gets a rim light in the
        /// rig's back light (<see cref="PresentedAccent"/>). Every other presented part (the gems, the crystal) and the
        /// Potato path, which has no polished technique, keep the flat grey lift below: it is well-defined at every input,
        /// costs nothing when a dome already clears the floor, and reads as moonlight added under a scene too dark to
        /// read a reward against. Before #1310 the metal took the grey lift too, and the seven v1.0 scenes all sit
        /// under the sky's floor, so a grey of 0.12 to 0.31 outweighed every scene's own sky in the cup.
        /// </para>
        /// </summary>
        public void ApplyToPresented(InstancedModelRenderer renderer)
        {
            if (renderer == null) return;

            ApplyTo(renderer);

            if (renderer.PolishedMetal && !renderer.Potato)
            {
                renderer.SkyColor = LiftInHue(renderer.SkyColor, PRESENTED_MIN_SKY_LUMINANCE, PRESENTED_SCENE_INFLUENCE);
                renderer.GroundColor = LiftInHue(renderer.GroundColor, PRESENTED_MIN_GROUND_LUMINANCE, PRESENTED_SCENE_INFLUENCE);
                renderer.PolishedRimColor = PresentedAccent(BackTint) * (PRESENTED_RIM_GAIN * PRESENTED_SCENE_INFLUENCE);
                return;
            }

            renderer.SkyColor = FloorLuminance(renderer.SkyColor, PRESENTED_MIN_SKY_LUMINANCE);
            renderer.GroundColor = FloorLuminance(renderer.GroundColor, PRESENTED_MIN_GROUND_LUMINANCE);
        }

        /// <summary>
        /// A colour raised to <paramref name="minLuminance"/> in its own hue when it is darker (#1310): the shortfall is
        /// added as <paramref name="hueShare"/> of the colour's chromaticity at unit luminance and the rest as a flat grey,
        /// and below <see cref="PRESENTED_HUE_TRUSTED_LUMINANCE"/> the share fades to grey. The result's luminance is
        /// exactly the floor either way, as both the chromaticity and the grey have a luminance of one.
        /// </summary>
        public static Vector3 LiftInHue(Vector3 color, float minLuminance, float hueShare)
        {
            float luminance = ColorSpace.Luminance(color);
            float shortfall = minLuminance - luminance;

            if (shortfall <= 0f) return color;

            float share = hueShare * MathHelper.Clamp(luminance / PRESENTED_HUE_TRUSTED_LUMINANCE, 0f, 1f);
            Vector3 hue = share > 0f ? Vector3.Lerp(Vector3.One, color / luminance, share) : Vector3.One;

            return color + hue * shortfall;
        }

        /// <summary>
        /// The scene's accent for the presented metal's rim light (#1310), at unit brightness on its brightest channel:
        /// the rig's back light, the light that grazes a silhouette, in its own hue with <see cref="PRESENTED_ACCENT_SATURATION"/>
        /// times its saturation, capped at a pure hue. For a dome that is its zenith's hue; a scene that states its rig
        /// states it (the aurora's curtains, the big top's warm spots).
        /// </summary>
        public static Vector3 PresentedAccent(Vector3 backTint)
        {
            float brightest = MathF.Max(backTint.X, MathF.Max(backTint.Y, backTint.Z));

            if (brightest <= 0f) return Vector3.Zero;

            Vector3 normalised = backTint / brightest;
            float darkest = MathF.Min(normalised.X, MathF.Min(normalised.Y, normalised.Z));
            float saturation = 1f - darkest;

            if (saturation <= 0f) return Vector3.One;

            float boost = MathF.Min(PRESENTED_ACCENT_SATURATION, 1f / saturation);

            return Vector3.One - (Vector3.One - normalised) * boost;
        }

        private static Vector3 FloorLuminance(Vector3 color, float minLuminance)
        {
            float shortfall = minLuminance - ColorSpace.Luminance(color);

            return shortfall > 0f ? color + Vector3.One * shortfall : color;
        }

        /// <summary>
        /// Pushes the rig onto every renderer in the caller's own enrolment list. Walked by index, so a reused
        /// <see cref="List{T}"/> costs no enumerator even where this runs every frame — which it does wherever
        /// the overcast lerp is being stepped.
        /// </summary>
        public void ApplyTo(List<InstancedModelRenderer> renderers)
        {
            for (int i = 0; i < renderers.Count; i++) ApplyTo(renderers[i]);
        }

        /// <summary>
        /// This frame's <see cref="SceneFrame"/> — the per-frame inputs the self-lit scenes need. Four of its
        /// six values are the rig's own, so the caller hands over only what the rig cannot know: which camera
        /// is looking and what time it is. Allocates nothing: <see cref="SceneFrame"/> is a readonly struct and
        /// <see cref="CloudHook"/> was captured once at load.
        /// </summary>
        /// <param name="camera">This frame's camera.</param>
        /// <param name="time">Wall-clock seconds, not simulation time — the sea, the wind and the campfire keep
        /// moving while the simulation is paused. It must be the same clock the scene's point lights are given,
        /// or the campfire's light and its flame billboard fall out of step.</param>
        public SceneFrame BuildSceneFrame(ICamera camera, float time) =>
            new(camera, SunDirection, ZenithLinear, HorizonLinear, SunRadianceTinted, time, CloudHook, FarSky);
    }
}
