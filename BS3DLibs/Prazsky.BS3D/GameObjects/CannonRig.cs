using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;

namespace Prazsky.BS3D
{
    /// <summary>
    /// The gun's <b>hardware</b>: the procedural barrel, the pane of glass glazing its loading window and the
    /// instanced renderers that draw them, with every figure the tube is cut to. It stood in both executables —
    /// the Testbed's <c>LoadContent</c> and the Game's <c>BS3DGame.LoadContent</c> — value-for-value identical
    /// down to the segment count and the steel's colour, until #76.
    /// <para>
    /// The barrel has to stay a <b>tube</b> with only a slit along the top, or it reads as an open trough. The
    /// slit is there for the <b>magazine</b>: the queue of loaded balls nests in the bore and only a strip of
    /// each shows through, which is enough to read its colour — and you cannot aim a shot whose colour you
    /// cannot see. So the slot's width is not a look, it is how much of the queue reads, and it has to keep
    /// reading from a camera that is not straight above the barrel. The slit is <b>glazed</b>, with the front of
    /// the queue notched out of the pane so the round that fires next is never read through glass — which since
    /// #204 means the second round is open as well, so the pane no longer identifies the first on its own and
    /// the breathing mark on slot 0 does (#175, the Game's own <c>MUZZLE_MARK_*</c> in
    /// <c>GameplayScreen.Draw</c>; see "The slot's glazing" below and <see cref="CannonGlassMesh"/>). The
    /// breech — the end the player's camera looks at — is <b>closed</b>: a dome carrying a cascabel knob,
    /// hiding the chamber the freshest round waits out the post-shot glide in (<see cref="CHAMBER_DEPTH"/>),
    /// where an open hole used to mirror the muzzle's.
    /// </para>
    /// <para>
    /// <b>It owns no content.</b> The instancing <see cref="Effect"/> is handed in and is emphatically not
    /// disposed here: it is the shared <c>InstancedModel.fx</c>, one copy per executable, loaded through the
    /// content manager that owns its lifetime and shared with the balls, the city, the island and the ceiling.
    /// Disposing it here would take all of them down with the gun.
    /// </para>
    /// <para>
    /// <b>What deliberately stayed with the callers.</b> The <i>magazine</i> — the queue of
    /// <see cref="GameStructure.BallType"/>s, its slide animation, and in the Game its colour transmutation —
    /// belongs to whichever loop is playing the game, and the two are genuinely different loops; this type is
    /// told only how many slots there are and how far apart, because that is all the tube's length is. The
    /// <i>pose</i> is <see cref="GameObjects.Cannon"/>'s, so what to pass <see cref="Draw"/> comes from there
    /// and not from here. And enrolling <see cref="Renderer"/> in the sky's light rig is the caller's too, for
    /// the reason <c>Prazsky.Core.Render.SkyLightRig</c> gives at length: which renderers take part is each
    /// executable's own list with its own reasons.
    /// </para>
    /// </summary>
    public sealed class CannonRig : IDisposable
    {
        /// <summary>
        /// Inner radius of the tube. A little over the ball radius, so a ball nests <b>entirely inside</b> the
        /// bore with its centre on the axis and nothing protruding — which is what makes the slot the only thing
        /// that shows the queue at all.
        /// </summary>
        public const float BORE_RADIUS = 0.6f;

        /// <summary>Radial thickness of the steel; the outer radius is this plus <see cref="BORE_RADIUS"/>.
        /// Thin, but the slot's cut edges are closed by rim faces so it does not read as paper-thin.</summary>
        public const float WALL_THICKNESS = 0.14f;

        //THE MUZZLE COLLAR (#425): a band of steel ringing the tube just behind the muzzle face, which GLOWS in
        //the colour of the round about to fire. It replaces a camera-facing billboard, and the whole of why is
        //that this is GEOMETRY: it turns with the gun, so what the player sees is the same ring foreshortened,
        //at every traverse and every elevation. The billboard's shape was decided by which part of the quad the
        //barrel's cylinder happened to occlude from the current view - the owner's report was that it "clips
        //through the barrel differently on every rotation", and that was the technique working as designed.
        //
        //It stands PROUD of the muzzle swell and not on the face. From the play camera the gun is seen from
        //behind, so the muzzle FACE points away and a disc set into it would be invisible for most of a level;
        //a band around the outside is seen from every side, and from precise aim - looking along the bore - it
        //is the ring ahead of the eye. The swell crests at BORE_RADIUS + WALL_THICKNESS + 0.055 = 0.795, so the
        //collar's crest clears it by a clear margin rather than fighting it for the silhouette.
        private const float COLLAR_ROOT_RADIUS = 0.78f;
        //SMALLER since #478: the owner found the band blocking the view of where the shot goes from the play
        //camera, which #425 had reasoned about for precise aim only. Half as proud of the tube, and a little
        //over half as long - a mark at the muzzle, not a wheel on it.
        private const float COLLAR_CREST_RADIUS = 0.86f;
        private const float COLLAR_LENGTH = 0.12f;      //along the bore, from the muzzle face backwards
        private const float COLLAR_SHOULDER = 0.05f;    //how much of that length each chamfer takes
        private const int COLLAR_SEGMENTS = 48;

        //Dark steel, so what the eye reads is the emission and not a pale ring wearing a tint. The renderer is
        //deliberately NOT enrolled in the host's sky rig: a band whose whole job is to state a colour must
        //state THAT colour under every one of the twenty domes, and the sky is what would tint it.
        private static readonly Vector3 COLLAR_STEEL = new(0.06f, 0.06f, 0.07f);

        //⚠ THE TINT IS NORMALISED TO ITS OWN PEAK AND THEN PUSHED JUST OVER 1, and both halves were
        //photographed before they were settled. At the tint's own 0..1 the band sits under the glare threshold
        //and comes out as a slightly-tinted ring of steel - the "faint ring nobody reads" the halo it replaces
        //warns about in its own note. At the halo's 3x it is unmistakable and WHITE: three times a saturated
        //colour puts every channel over 1, the tonemap clips them together, and the one thing the band exists
        //to say is the first thing lost. Just over 1 blooms the dominant channel alone, so the ring glows in
        //the round's own hue.
        //
        //Normalising also makes every round's mark the same brightness whatever its colour weighs, which a
        //marker wants and a light does not: the dim browns would otherwise be a duller announcement than the
        //yellows for no reason the player could act on. The floor catches the near-black round, which has no
        //hue to normalise and would otherwise mark the muzzle with nothing at all.
        //
        //1.35 was too much after all (#478): photographed from the play camera with a yellow round loaded, the
        //band came out WHITE - the push over 1 through the tonemap's shoulder had taken the hue with it, the very
        //loss the 3x note above describes, only later. Just over 1 now means just over: the dominant channel
        //still blooms, the others stay where the hue put them.
        //
        //...and one figure for every sky was the next thing wrong (#478, the owner's second look: "the hue
        //round the muzzle could be more pronounced still - it depends on the scene and the climate").
        //Photographed with red, yellow and blue rounds across a noon meadow, a bright city, a desert sunset,
        //space and the neon city, the ring was a PASTEL of the round everywhere - pink for red, grey-blue
        //for blue - and the reason was the hue, not the push: the ball tints are authored with a floor in
        //every channel (red is 1, 0.2, 0.2), and at the band's brightness that 0.2 lands at about half of
        //sRGB, which is pink. So the hue is SATURATED before it is pushed (COLLAR_SATURATION), and the push
        //follows the sky (SetCollarSky) instead of being one figure: a ring that holds its own against a
        //noon dome is a glare blob under a night one, and one tuned for the night vanishes at noon. The
        //shoulder no longer whitens it at the bright end because what the shoulder bleaches is several
        //channels riding it together - which the saturation has taken away for every chromatic round.
        private const float COLLAR_BRIGHTNESS_DIM = 1.0f;
        private const float COLLAR_BRIGHTNESS_BRIGHT = 1.6f;

        //The sky-ambient luminance at and above which the band takes COLLAR_BRIGHTNESS_BRIGHT - the measure
        //and the figure SkyLightRig.ApplyToGlass uses for "a daylight dome", so the two surfaces that follow
        //how bright the sky is agree on what bright means.
        private const float COLLAR_BRIGHT_SKY_LUMINANCE = 0.25f;

        //How far the normalised hue is pushed away from its own luminance before it is renormalised: 1 is the
        //ball's tint as authored, 2 doubles every channel's distance from the grey of the same luminance and
        //clips what falls below zero. Red's 0.2 floor comes out at 0.02, blue's (0.45, 0.6, 1) at
        //(0.22, 0.43, 1) - still the light blue it is and not navy - and yellow keeps its green at 0.70
        //while its blue goes, so it stays yellow rather than turning orange, which a per-channel power would
        //have done. Grey rounds (silver, the floor below) have almost no distance to double and stay grey.
        private const float COLLAR_SATURATION = 2f;
        private const float COLLAR_COLOR_FLOOR = 0.22f;

        /// <summary>
        /// Half-width of the top slot, in radians from straight up — so a ~57° window. Sized by what it has to
        /// show rather than by looks: because the balls sit entirely inside the bore (centres on the axis, radius
        /// <see cref="Constants.HALF"/> against a bore of <see cref="BORE_RADIUS"/>), the near rim occludes them
        /// as soon as the eye is off the slot's own axis. At the original 0.36 (a 41° slot) the loaded queue was
        /// invisible from anywhere but straight above, which is nowhere the game's camera ever stands.
        /// </summary>
        public const float SLOT_HALF_ANGLE = 0.5f;

        #region The slot's glazing

        //The window is GLAZED: a pane of deep blue glass fills it, with the head-of-queue ball notched out of
        //the pane's front edge, so the round about to fire is open to the air while the four behind it read
        //through glass (CannonGlassMesh carries the geometry and the reasons). It is the gun saying which ball
        //fires next by covering every ball but that one - no mark on the HUD, and nothing that has to be kept
        //in step with the queue: the notch is cut at the front slot, and the queue glides through it.
        //
        //The glass's COLOUR and ALPHA were CeilingPlate's, by reference, until the pane was looked at from the
        //vantage the game plays from and turned out not to READ: a pale colour at a low alpha subtracts about
        //as much light as it adds back, so the four covered rounds came out very slightly hazed and nothing
        //more. A window nobody notices says nothing about which round fires next, which is the only reason
        //this pane exists. So both are the pane's own now, joining the sky reflection that always was - and
        //they part from the plate's in opposite directions at once, the colour down and the alpha up, which
        //is why one pair of constants could never have served both. See GLASS_COLOR and GLASS_ALPHA below.
        //
        //The plate and the pane are still the same MATERIAL; what differs is the duty. Nothing is read through
        //the plate, so it may be a pale tint that mostly announces itself by its own sheen. Everything about
        //this pane is read through it, so it has to work by TRANSMISSION: what it takes away is the whole
        //signal, and what it adds back is what destroys it.
        //
        //Which is the trap in this material, and the reason a darker colour and a higher alpha go together
        //rather than either alone. The shader decodes the material colour PREMULTIPLIED by alpha
        //(SrgbToLinear(DiffuseColor.rgb), and InstancedModelRenderer.Draw hands it colour x alpha), then
        //AlphaBlend adds it over the frame times (1 - alpha). So the pane is one constant veil plus a fraction
        //of what is behind it. The veil is an ADD, and an add is what flattens hue: a pale veil over a red
        //ball puts as much blue and green into it as red, and the queue's colours are exactly what the next
        //shots are planned on (Magazine's remarks: you cannot aim a shot whose colour you cannot see). The
        //multiply is the safe half - it dims every channel in proportion and leaves the hue alone. Hence a
        //DARK glass at a HIGHER alpha: the darkening does the work, the veil only tints it cold, and a ball
        //under this pane is a dimmer ball of its own colour rather than a bluer ball of no colour.

        //The pane's own diffuse colour: a deep, cold blue where the plate's is a pale one
        //(CeilingPlate.GLASS_COLOR). Dark on purpose and not for taste - it is the veil the paragraph above
        //is about, so every bit of lightness in it is lightness added to a ball whose colour has to survive
        //being read through it. Blue on purpose too, and far more saturated than the plate's: there is little
        //of it, and what there is has to say "glass" rather than "shadow" on its own.
        //
        //What matters is this colour TIMES the alpha, and each channel of it separately, which is the thing
        //that is easy to get wrong here: the shader is handed the product. Deepening the blue while raising
        //the alpha left the blue channel's product almost exactly where it started (0.85 x 0.4 against
        //0.50 x 0.62), so the pane turned markedly bluer and barely darker - measured on a glazed ball, the
        //blue channel moved by four levels out of 173. Every channel has to come down, the blue included; the
        //saturation is in the RATIO the channels keep, not in leaving one of them high.
        //
        //#365 raised the alpha from 0.62 to 0.92, and this moved with it precisely SO THAT its product would
        //not: 0.067 x 0.92 is 0.10 x 0.62 to three places, so the pane's own body is exactly the veil it has
        //always been and the extra darkening is the transmittance's alone. The hue ratio is untouched.
        //
        //And the veil turns out to be worth almost nothing at the vantage the game plays from, which is worth
        //knowing before anyone spends effort here: drawn with this colour AND the sky reflection at zero, the
        //covered queue measured 100.1 against 100.6 with both present - half a level out of 255. Whatever the
        //pane costs the queue, it is not this.
        public static readonly Vector3 GLASS_COLOR = new Vector3(0.067f, 0.128f, 0.229f) * (0.92f / GLASS_ALPHA);

        //How much of the frame behind the pane it keeps out: well over the plate's 0.4, and since #365 well
        //over its own old 0.62 - a covered round keeps 0.08 of the light it would have in open air where it
        //kept 0.38. This is the figure that actually does the job, and it is also the one that costs - it is
        //bounded above by the queue staying legible, not by looks, and the balls dimmest to begin with (the
        //dark types) were thought to bound it: a black round is identified by its white gores alone, and a
        //pane dark enough to swallow those turns its slot from "a black round" into "an empty slot". Retune
        //it against a full magazine and not an empty bore.
        //
        //#365 MEASURED that bound rather than reasoning about it, with a fixed queue standing in for the
        //random one (a temporary override, so the same five rounds could be photographed under both panes),
        //and the bound is not where the paragraph above puts it. At 6x zoom on a COVERED BLACK round the two
        //panes are barely distinguishable: black is already at the bottom of the range, so a smaller multiple
        //of near-nothing is still near-nothing, and its pale top sheen survives both. What the darkening
        //actually spends is the BRIGHT rounds' headroom, which is what there was to spend. Over the same
        //fixed queue the covered band fell 51.5 -> 30.4 (0.41 -> 0.24 of the open notch's luminance) with the
        //dark types loaded, and 135.3 -> ~80 with the bright ones.
        //
        //And retune it knowing WHAT IS ACTUALLY BEHIND IT from the game camera, which is not what the notch
        //suggests. Drawn opaque for a moment as a test, the pane fills the whole slot from that vantage: the
        //barrel hides its own muzzle end, so the open round shows only as the small ellipse of its cap at the
        //very top of the window and everything else in the queue is read THROUGH the glass. So this figure
        //dims the entire queue to buy contrast on one ellipse. That is the trade, and it is why the answer is
        //a pane that is dark and CLEAR rather than one that is merely thick - see GLASS_COLOR above and
        //GLASS_SKY_REFLECTION below, both of which buy the same contrast without spending legibility.
        //
        //Transmittance and screen brightness are NOT the same claim here, and the gap is the tonemap rather
        //than anything about the pane. Halving the transmittance (0.38 -> 0.19) moved the covered band by
        //only a quarter, because the ACES curve compresses what it is handed: on this window the displayed
        //level goes roughly as the transmittance to the power 0.44. Getting the owner's "about half as
        //visible" ON SCREEN is what took 0.62 all the way to 0.92, and it lands at 0.41 of the covered
        //band's old brightness with the dark types loaded. So do not read this figure as "how much light
        //gets through" and expect the frame to follow.
        //
        //#660 took it back to 0.84: the owner, playing, found the pane "almost completely opaque" and asked for
        //the loaded balls to be at least hinted at. 0.84 lets 0.16 through where 0.92 let 0.08 - twice the
        //light, which by the 0.44 power above is about a third brighter on screen - and GLASS_COLOR is scaled
        //by 0.92 / GLASS_ALPHA so the pane's own veil (colour x alpha) stays exactly what #365 left it.
        //
        //⚠ AND ON THE MEADOW, THE MOUNTAINS AND THE FOREST NEITHER FIGURE DID ANYTHING, which #667 found: from #608 the pane was
        //drawn there under BlendState.Opaque, left behind by the scene's PlantPass, so it was a solid surface of its
        //own shading whatever this said - "almost opaque" and different by scene, the savanna being right. Fixed at
        //the source (PlantPass, and BeginSceneDraw restating the baseline), not here: judge this figure on a scene
        //that blends, and check the device's blend state before believing a pane that will not clear.
        public const float GLASS_ALPHA = 0.84f;

        //Radial thickness of the pane. Seated on the bore, so its outer face stands at BORE_RADIUS + this,
        //which has to stay under the slimmest steel the window crosses (the chase dip, outer - 0.075, i.e.
        //0.665 at the shipped bore and wall) or the glass proves proud of the tube it is set into.
        private const float GLASS_THICKNESS = 0.05f;

        //How far the pane runs INTO the steel past both cheeks and the lip the window ends at (#708). It was held
        //0.02 OFF them until then, to keep a glass face from lying flush with a steel one (two coplanar surfaces
        //fight over the depth buffer), and the slit that left, 0.02 across and 0.14 deep, showed the loaded balls
        //at full colour along both cheeks from the azimuths that look along them: a pane that looked badly fitted.
        //Embedded, the window's own edge is the glass's edge and nothing can pass between them. Any positive figure
        //does it and the wall is 0.14 thick, so this one is simply a generous fraction of the pane's own thickness
        //on a bore of 0.6.
        private const float GLASS_EMBED = 0.06f;

        //Steps across the pane, which are also the steps round the notch's ellipse - the oval is the curve the
        //eye reads on this prop, so it gets more of them than the tube's own wall does.
        private const int GLASS_SEGMENTS = 16;

        //How far back along the bore the notch reaches at the pane's centreline, from the front ball's centre.
        //A BALL RADIUS until #204, which put the rim on the seam between the first two rounds at the centreline
        //and on the front ball's own centre plane at the cheeks: the front ball's extent, exactly, which is what
        //it was meant to be and which hid that ball anyway.
        //
        //The mistake was measuring the opening along the BORE when nobody looks along the bore. A player looks
        //from the precise-aim lens, which PreciseAim stands RISE (2) above and BACK (6) behind the front ball's
        //centre - Cannon.MuzzlePosition being that centre and not the muzzle face. From (0, 2, 4) in this
        //frame, with the front ball at (0, 0, -2) and the pane's outer face at BORE_RADIUS + GLASS_THICKNESS
        //(0.65), the sight line grazing the old rim at (0, 0.65, -1.5) passed the ball at a closest approach of
        //0.512 against its radius of 0.5. It MISSED the ball by 0.012, so every part of the round about to fire
        //was read through the pane and none of it through open air.
        //
        //Three ball radii clears it, and the figure is bounded on both sides rather than chosen. Below: the
        //upper silhouette of the front ball, seen from that lens, crosses the pane's outer radius at z = -1.456,
        //so the rim has to sit behind that - which a reach of 1.5 does, landing it at -0.5. Above: the QUEUE is
        //what limits it, not the glass. The same lens's line tangent to the second round's crown (that ball
        //centred at z = -1) descends at 16.47 deg and crosses the outer radius at z = -0.567, so cutting back
        //past roughly there uncovers nothing further - the second ball is already in the way. 1.5 sits just
        //behind it with 0.067 to spare, which is the whole of what can be shown and no more.
        //
        //Expressed against BALL_RADIUS rather than as 1.5 because that is what it means: the seam between the
        //third round and the second, one ball back from where the rim used to be. It necessarily uncovers the
        //second round, and #204 licenses exactly that - "it is fine if it also uncovers the second ball; the key
        //requirement is that the first ball is never hidden". One consequence belongs with the change rather than
        //with whoever finds it: with two rounds open at the top of the window, #175's breathing mark on slot 0
        //stops being a reinforcement of what the pane said and becomes the only thing that says it. That mark is
        //the GAME's, not this rig's - MUZZLE_MARK_BASE/SWING/HZ in GameplayScreen.Draw - so nothing here can
        //keep the two in step, and it must not be removed as redundant on the strength of the pane.
        private const float GLASS_NOTCH_REACH = 3f * BALL_RADIUS;

        //How much of the dome the pane reflects, and the figure that has to be held DOWN while the two above
        //are pushed up. Measured rather than tasted - at the game camera the barrel is seen from behind and
        //slightly above, which is a GRAZING angle across this pane, and grazing is exactly where the shader's
        //Fresnel term takes the sky reflection to its maximum (0.04 head-on, but 0.67 at a cosine of 0.08 and
        //a full mirror edge-on). At the full strength every other surface here takes, the pane came out an
        //opaque blue sheet from the one vantage the game actually plays from: the queue's colours were gone,
        //and a window that hides the queue is a window with no reason to exist (Magazine's remarks). The plate
        //has no such duty - nothing is read THROUGH it - which is why it can keep the full reflection and this
        //cannot.
        //
        //Written as a PRODUCT because the product is what the frame sees. The shader multiplies the reflected
        //environment by the material alpha as well (ShadePixel: "* color.a"), so this dial and GLASS_ALPHA are
        //not independent: the alpha raised to darken the pane would have brightened its sky reflection by the
        //very same factor, and at a grazing angle put back exactly the veil the darkening was meant to take
        //away. Stating the product is what stops that happening by the side door.
        //
        //And it is well down on the 0.22 the pane shipped with, which is the second thing the retune found.
        //From the game camera this reflection, not the glass's own colour, is the LARGEST term the pane adds -
        //at that cosine it is worth more than the whole diffuse body of the pane - and being a reflection of
        //the sky it is achromatic and pale. That is what a pane made of it looks like: not glass but HAZE,
        //balls that read slightly out of focus rather than balls read through something. The tint can only
        //show once the pale wash over it is down, so the darkening and this cut are one change and not two.
        //
        //#365 left it exactly where it stands, having first measured what it is worth on the covered queue
        //and found: nothing to speak of. Zeroed together with GLASS_COLOR the covered band moved by half a
        //level out of 255, which is inside the capture noise. That does NOT retire the paragraph above - it
        //was measured against a pane at 0.22, and the ratio form has held its product constant through two
        //alpha changes since, so what is being measured now is a wash that was already cut to size. It does
        //mean the next person to darken this window should reach for the alpha and leave this alone.
        private const float GLASS_SKY_REFLECTION = 0.13f;

        public const float GLASS_SPECULAR_AMBIENT = GLASS_SKY_REFLECTION / GLASS_ALPHA;

        #endregion

        /// <summary>
        /// How deep the chamber runs behind the breech face — exactly a ball radius, and deliberately so,
        /// because three lengths are this one figure: the dome's inner cavity (nesting the parked round's back
        /// hemisphere, grazing at the apex), the hood the slot stops short of the breech face by (the parked
        /// round's front half hides under it, flush with the slot's back edge), and how far behind its resting
        /// slot the magazine parks the freshest round while the post-shot glide runs
        /// (<see cref="BorePose.SlotPosition"/> clamps its share of the slide on this). The glide is why the
        /// breech used to be open: the fresh round was dealt a whole slot behind the tube and slid in through
        /// the hole. The dome that closed the hole works only because these three agree, so they are one
        /// constant rather than three.
        /// </summary>
        public const float CHAMBER_DEPTH = BALL_RADIUS;

        //Angular segments across the solid wall arc. Enough that the tube's silhouette reads as round at the
        //size it is drawn - it is a foreground prop a few units from the lens, and there is exactly one of it.
        private const int WALL_SEGMENTS = 24;

        //The ball radius, which is what closes the tube flush with the outer surface of the balls at either end:
        //the muzzle lip sits this far ahead of the head-of-queue ball's centre and the breech face this far
        //behind the last one's, so the loaded queue is exactly enclosed with nothing cutting through a ball —
        //the dome and the chamber it hides lie beyond that face.
        private const float BALL_RADIUS = Constants.HALF;

        //Steel grey, in sRGB - the shader linearizes it, like every other material colour in this project.
        public static readonly Vector3 STEEL_COLOR = new(0.42f, 0.44f, 0.48f);

        //Metal takes a good deal of the sky as reflection. There is no UV set on the mesh and so no detail
        //texture: the barrel is plain steel whose whole sheen is this specular ambient reflecting the dome.
        public const float SPECULAR_AMBIENT_STRENGTH = 0.5f;

        #region The carriage's figures

        //The carriage: the frame the barrel's trunnions ride in and the wheels it walks on (W/S — see
        //Cannon.Advance). Everything below is in the carriage's own frame, relative to the trunnions, and
        //the one figure that reaches outside it is the wheels' ground line — which is why TrunnionHeightAt
        //below is defined off these figures rather than the other way round: the gun has no collider, so
        //where the wheels touch is a drawing fact, and the stone they touch is the island's dished top
        //(ArenaIsland.FloorHeightAt). Past the arris there is nothing to stand on at all (on a big map the
        //orbit leaves the island entirely), and there the stance holds the arris plane — the one plane the
        //eye takes for the ground.
        //The wheel is an OMNIDIRECTIONAL one since #129 — two rows of barrel rollers around a pair of plates,
        //so the carriage can roll along its axle as well as across it. The radius is the spoked wheel's,
        //unchanged and deliberately so: TrunnionHeightAt hangs the whole gun off it, so resizing the wheel
        //moves the gun. Everything else here is derived rather than picked; see OmniWheelMesh for the
        //envelope condition the roller profile has to satisfy and the collision condition on the count.
        private const float WHEEL_RADIUS = 1.15f;   //outer radius — the circle the rollers' envelope traces
        private const float HUB_RADIUS = 0.17f;
        private const float WHEEL_TRACK = 1.5f;     //each wheel's centre off the barrel's axis

        //The rollers. ROLLER_RADIUS is the fattest point, so the roller axes ride at WHEEL_RADIUS minus it
        //(1.00); ROLLER_HALF_LENGTH is kept short of where the profile would reach zero (0.568) so a roller
        //ends in a small flat rather than a needle. Six a row is the most the no-collision condition allows
        //at that length — OmniWheelMesh.RollerSeats throws if these are ever moved past it.
        private const float ROLLER_RADIUS = 0.17f;
        private const float ROLLER_HALF_LENGTH = 0.34f;
        private const float ROLLER_ROW_OFFSET = 0.16f;
        private const int ROLLER_ROWS = 2;
        private const int ROLLERS_PER_ROW = 8;
        private const float PLATE_THICKNESS = 0.06f;

        //How many roller instances the pair of wheels draws — one draw, refilled per frame
        private const int ROLLER_INSTANCES = 2 * ROLLER_ROWS * ROLLERS_PER_ROW;

        //⚠ THE AXLE DROP AND THE SETBACK BELOW ARE ONE FIX AND THEY ARE SIZED, NOT PICKED (#287). The gun's
        //player-side end sank through the island's stone, and the arithmetic says why. The cascabel's pole
        //stands CannonMesh.PoleZ behind the trunnions; elevate by θ and it falls PoleZ·sin θ, so with the
        //trunnions at AXLE_DROP + WHEEL_RADIUS over the stone it goes under at
        //
        //    θ = asin((AXLE_DROP + WHEEL_RADIUS) / PoleZ)
        //
        //which at the old 0.95 + 1.15 = 2.10 against a pole 3.24 back is **40.4 degrees** — and the gun's
        //elevation limit is 80.2 (measured in a shipped level, not assumed), where the pole ended up 1.09
        //units UNDER the stone. It was buried for most of the range the game is actually played in.
        //
        //Two figures share the fix rather than one carrying it, because either alone distorts the gun: all
        //of it in the drop stands the trunnions on stilts over unchanged wheels, and all of it in the
        //setback puts the trunnions at the breech face and makes a mortar of a cannon. Together, at 80.2
        //degrees the pole now clears the stone by 0.29.
        private const float AXLE_DROP = 1.45f;      //the axle line below the trunnions
        private const float AXLE_RADIUS = 0.13f;

        /// <summary>
        /// How far the standing carriage reaches from its trunnions towards anything inward of them, whatever way it is
        /// yawed (#874): the circle round the trunnions that holds a wheel's outer face and the front of its disc. Taken
        /// from the wheels' own figures (the plates' outer face, the disc's front) with a hair of margin. The walk's near
        /// end less this is the nearest the wheels come to the drain's axis, which is what the laser emitters inside the
        /// funnel are placed against (<see cref="GameObjects.LaserEmitterRing"/>), and the clearance test holds its model of
        /// the wheels to it.
        /// </summary>
        public static readonly float StandReach = MathF.Sqrt(
            (WHEEL_TRACK + ROLLER_ROW_OFFSET + ROLLER_RADIUS + PLATE_THICKNESS + 0.01f) * (WHEEL_TRACK + ROLLER_ROW_OFFSET + ROLLER_RADIUS + PLATE_THICKNESS + 0.01f)
            + (WHEEL_RADIUS + 0.02f) * (WHEEL_RADIUS + 0.02f));

        /// <summary>
        /// How far behind the tube's own midpoint the trunnions hold it (#287). <b>This is what a gun built
        /// to shoot upwards actually does</b> — a field gun's trunnions sit near its centre because it fires
        /// flat, and a howitzer's sit back towards the breech so the breech has somewhere to go as the tube
        /// comes up. This one fires at a cluster overhead, so it is a howitzer.
        /// <para>
        /// It is folded into <see cref="PivotToFrontBall"/> and nowhere else, which is the whole reason it is
        /// safe: every other figure on the gun is derived from that one — the muzzle face, the breech face,
        /// the slot's end, the glass notch, <see cref="BarrelReach"/>, the magazine's own placement, the
        /// camera's stand-off and the aim check — so moving it moves the tube, the loaded queue, the muzzle
        /// a shot leaves from and the box the camera frames, all together and with no second copy to drift.
        /// </para>
        /// </summary>
        private const float TRUNNION_SETBACK = 0.90f;

        //Where the cheeks hug the tube: round the trunnions only, since #403 — see GunCarriageMesh's class note.
        private const float CHEEK_INNER_X = BORE_RADIUS + WALL_THICKNESS + 0.04f;
        private const float CHEEK_THICKNESS = 0.14f;

        //⚠ THE CHEEKS USED TO HUG THE TUBE ALL THE WAY DOWN, and the breech's base ring — the widest steel on the
        //gun — ran through their lower back quarter from about 36° of elevation to the top, through the trail
        //legs' roots, and through the axle bar outright from 52° (#403, measured by sweeping every elevation and
        //recoil against the carriage's parts on the CPU; the plain boxes before them did the same). So the hug is
        //kept only inside the distance of the trunnions that wide steel never comes nearer than, recoil included
        //(the hub), and everywhere else the plates stand clear of the widest steel. Both are read off the mesh
        //actually built, in the constructor, less these two margins.
        private const float CHEEK_RELIEF_CLEARANCE = 0.02f;  //the relieved plane past the widest steel
        private const float CHEEK_HUB_CLEARANCE = 0.03f;     //the hub's radius short of the nearest wide steel

        //The trunnion pins the cheeks visibly hold the tube by: buried into the barrel's wall (never its bore)
        //and proud of the plates' outer faces by a boss. They are the CARRIAGE's, not the tube's, and that is
        //load-bearing: a pin is coaxial with the elevation axis, so a fixed one looks identical as the tube
        //elevates — but the Game's recoil slides the tube, and pins riding it would visibly tear along the
        //plates that hold them.
        private const float TRUNNION_RADIUS = 0.17f;
        private const float TRUNNION_INNER_X = BORE_RADIUS + 0.02f;                     //inside the wall at every aim
        private const float TRUNNION_BOSS = 0.06f;                                      //the pin's boss past the plate
        //The plates' top above the trunnion axis, which since #403 is the radius of the arch they are rounded to
        //about that axis: twice the pin's radius, so the bearing ring round the pin has plate round it in turn.
        //Under half the tube's outer radius, so a plate never rises into view of the loading window on top.
        private const float CHEEK_TOP_Y = 0.34f;
        private const float CHEEK_HALF_LENGTH = 0.85f;

        //Where the split trail's +X leg ends (mirrored for the other): outward past the wheel, down to just
        //over the wheels' ground plane, and back behind the breech's recoil sweep — the split exists because
        //the breech dips exactly where one central beam would stand (see GunCarriageMesh).
        //
        //⚠ Its drop is DERIVED and must stay derived (#287). It stood as a literal −1.9, which was the
        //wheels' own ground line less a fifth of a unit — true only while the stack under the trunnions was
        //2.10. Raising AXLE_DROP by half a unit with the literal in place would have left the trail hanging
        //that half unit in the air, trading a gun sunk in the stone for a gun standing on nothing.
        private const float TRAIL_GROUND_CLEARANCE = 0.20f;
        private static readonly Vector3 TRAIL_END =
            new(1.55f, -(AXLE_DROP + WHEEL_RADIUS) + TRAIL_GROUND_CLEARANCE, 3.05f);

        /// <summary>
        /// The standing carriage's ground plan, for a camera that has to keep the gun whole in its frame (#1398): the trunnions'
        /// height over the stone under the wheels, how far behind them the trail's feet reach (<see cref="TRAIL_END"/> and the
        /// rake of the spade on it) and how far to either side (and half the spade's width). <see cref="StandReach"/> is the
        /// same for the wheels.
        /// </summary>
        public const float StandHeight = AXLE_DROP + WHEEL_RADIUS;

        /// <inheritdoc cref="StandHeight"/>
        public static readonly float TrailReach = TRAIL_END.Z + 0.15f, TrailSpread = TRAIL_END.X + 0.27f;

        /// <summary>
        /// Where the trunnions belong for the wheels to touch the ground the gun actually stands over: the
        /// stone at its radius (<see cref="ArenaIsland.FloorHeightAt"/> — the walkable top is a dish, not a
        /// plane) plus the stack the carriage hangs below the pins (<see cref="AXLE_DROP"/> +
        /// <see cref="WHEEL_RADIUS"/>). <c>Cannon</c> re-seats its own Y through this on every move, which
        /// makes the wheels' contact true <b>by construction</b> wherever the walk stands — it used to be a
        /// constant cut to the island's outer arris plane, which read as standing only at the arris itself:
        /// everywhere the dish had fallen away below the wheels the gun visibly floated, and the shipped
        /// small maps stand it near the drain, where the fall is the whole <c>DISH_DEPTH</c>. Resizing the
        /// wheels still moves the gun, exactly as it would a real carriage.
        /// </summary>
        public static float TrunnionHeightAt(float orbitRadius) =>
            ArenaIsland.FloorHeightAt(orbitRadius) + AXLE_DROP + WHEEL_RADIUS;

        /// <summary>
        /// The ground's rise per unit of radius under the standing carriage, taken as the <b>secant across
        /// the stance's own footprint</b> — from the wheels' contact at <paramref name="orbitRadius"/> to
        /// the trail's feet <see cref="TRAIL_END"/>.Z further out — rather than the surface's derivative at
        /// a point: a rigid carriage bridging the dish's arris stands at the slope between its two contacts,
        /// so taking the secant eases the pitch across that crease over the carriage's own length instead of
        /// snapping it as the wheels roll over. Positive (the dish rises outward), and exactly the dish's
        /// ~6.4° grade while the whole stance is on it; zero once the whole stance is at or past the arris,
        /// which keeps a big-map orbit — off the island entirely — level, as it always was.
        /// <c>Cannon.CarriageWorld</c> turns it into the stance's basis; the barrel is deliberately not
        /// touched by it (the tube elevates about the trunnions in world frame, wherever the cradle leans).
        /// </summary>
        public static float StanceGradeAt(float orbitRadius) =>
            (ArenaIsland.FloorHeightAt(orbitRadius + TRAIL_END.Z) - ArenaIsland.FloorHeightAt(orbitRadius))
                / TRAIL_END.Z;

        //The ironwork: a darker iron than the barrel's steel for the frame — the barrel keeps its sheen, the
        //undercarriage barely reflects. The wheel used to be a warm matte WOOD, which was half of what read
        //as a historical carriage; it is machined dark metal now (#129).
        public static readonly Vector3 FRAME_COLOR = new(0.30f, 0.30f, 0.33f);
        public const float FRAME_SPECULAR_AMBIENT = 0.22f;

        //The omni wheel's two materials (#1212), and they cost nothing: colour and highlight are per-draw uniforms and
        //the body and the rollers are two draws anyway (they have to turn independently). Machined metal plates, hub and
        //hub face, lighter than the carriage's iron and short of the barrel's steel, round DARK RUBBER rollers - what an
        //omni wheel is, and what keeps the rollers a material of their own: they used to be a pale polymer tuned to the
        //barrel's grey, the lightest part of the gun, under near-black plates.
        //
        //⚠ Both halves of the contrast are load-bearing. The plates are lighter than the rubber so the rollers are told
        //apart from them STANDING STILL, which is what keeps the wheel legible when nothing turns; and the rubber is dark
        //but not black so the helical flutes still shade, which is what shows the rollers turning (OmniRollerMesh's
        //class note). Measured from pixels against a mask of the two parts, the Game at High in the meadow's daylight
        //(the gun at rest, 1920x1080, side-on and from behind the flank, since #1288 darkened the rollers' inner sides): the
        //rollers' mean luma 38 and 28 of 255 with their flutes spread over 92 and 79 (10th to 90th percentile), the plates
        //69 and 57, a step of +31 and +29; in the neon city's night 39 against 101 and 38 against 74. Measure both again
        //before retuning (docs/testbed/cannon.md has the two cameras).
        //
        //The hub face is the body's own material: a colour of its own would be a third draw (with its shadow and
        //motion passes) for a part its shape already sets apart (OmniWheelMesh.AddHubFace).
        private static readonly Vector3 WHEEL_COLOR = new(0.40f, 0.40f, 0.415f);
        private const float WHEEL_SPECULAR_AMBIENT = 0.32f;   //machined metal: some of the sky, under the barrel's 0.5

        //Neutral charcoal, cooled a touch because the key light is not neutral: a grey lit by a golden sun renders warm,
        //and rubber is not bronze. In the meadow it lands at R − B = 15 against the plates' 19 to 24.
        private static readonly Vector3 ROLLER_COLOR = new(0.24f, 0.245f, 0.26f);
        private const float ROLLER_SPECULAR_AMBIENT = 0.08f;  //rubber barely mirrors the sky

        //The rubber's highlight: a soft, broad sheen rather than the renderer's default white at 16, under which a dark
        //albedo reads as glossy plastic. Not much less, though: the sheen running along the flutes' crests is a good
        //half of what shows the rollers turning (InstancedModelRenderer.SetMaterialSpecular).
        private static readonly Vector3 ROLLER_SPECULAR = new(0.45f, 0.45f, 0.45f);
        private const float ROLLER_SPECULAR_POWER = 12f;

        #endregion

        #region The metal's wear (#1199)

        //How much of each flaw the gun's metals carry on High and Ultra (MetalWear.Amount: the use - scratches and rubbed
        //edges -, the oxidation, the grime, the patina's mottle; the look of each is InstancedModel/WornMetal.fxh's). The
        //barrel's steel is the handled part: the most scratched and rubbed, less tarnished than the iron under it, which
        //stands nearer the stone and is cleaned least. The wheels' machined plates mostly show their machining's rings.
        //Not the rollers (rubber), the collar (its colour is a statement, #425) or the glass. The laser emitters in the
        //drain take the two figures that are public, as they take the colours (LaserEmitters).

        /// <summary>The barrel's steel's wear, and the emitters' housings' (<see cref="MetalWear.Amount"/>).</summary>
        public static readonly Vector4 STEEL_WEAR = new(1f, 0.85f, 0.8f, 1f);

        /// <summary>The carriage's iron's wear, and the emitters' pedestals' and yokes' (<see cref="MetalWear.Amount"/>).</summary>
        public static readonly Vector4 IRON_WEAR = new(0.7f, 1f, 1f, 1f);

        private static readonly Vector4 WHEEL_WEAR = new(0.8f, 0.5f, 0.9f, 0.6f);

        //How far a corner's wear reaches (MetalWear.Bands), as wide as the step it is on: the barrel's rings stand 0.055
        //proud of the tube and their joins' dirt lies out onto it in front of them; the wheels' hub face and the emitters'
        //collars and ribs are a few hundredths high, and a band as wide as the barrel's covered a whole wheel plate in rings
        private const float BARREL_JOIN_WIDTH = 0.07f;
        private const float BARREL_EDGE_WIDTH = 0.022f;

        /// <summary>A small part's join band (<see cref="MetalWear.Bands"/>): the wheels' hub face, the emitters' housings
        /// and pedestals.</summary>
        public const float SMALL_JOIN_WIDTH = 0.022f;

        /// <summary>A small part's edge band, as <see cref="SMALL_JOIN_WIDTH"/>.</summary>
        public const float SMALL_EDGE_WIDTH = 0.012f;

        //Each part's wear, built once; Worn hands them to the renderers or takes them back
        private readonly MetalWear _barrelWear, _carriageWear, _wheelWear;
        private bool _worn;

        /// <summary>
        /// How old the gun's metal is (#1253, <see cref="MetalWear.Age"/>): 0 almost new, 1 heavily worn,
        /// <see cref="MetalWear.SHIPPED_AGE"/> as #1244 drew it. The Game ages it through the campaign.
        /// </summary>
        public float WearAge
        {
            get => _barrelWear.Age;
            set
            {
                _barrelWear.Age = value;
                _carriageWear.Age = value;
                _wheelWear.Age = value;
            }
        }

        /// <summary>
        /// Whether the gun's metal is drawn <b>worn by use</b> (#1199, <see cref="MetalWear"/>): scratches along the bore,
        /// tarnish and grime in the profile's joins, rubbed crests, a patina, on the barrel, the carriage and the wheels'
        /// plates. The Game turns it on for High and Ultra (<c>QualityPreset.MetalWear</c>) and the Testbed by default
        /// (<c>wear=0</c> takes it off). Off, every part draws the plain material it always did. A plain switch of each
        /// renderer's <see cref="InstancedModelRenderer.Wear"/>, so it may change on any frame.
        /// </summary>
        public bool Worn
        {
            get => _worn;
            set
            {
                _worn = value;
                _renderer.Wear = value ? _barrelWear : null;
                _carriageRenderer.Wear = value ? _carriageWear : null;
                _wheelRenderer.Wear = value ? _wheelWear : null;
            }
        }

        #endregion

        private CannonMesh _mesh;
        private InstancedModelRenderer _renderer;

        private CannonGlassMesh _glassMesh;
        private InstancedModelRenderer _glassRenderer;

        private LatheMesh _collarMesh;
        private InstancedModelRenderer _collarRenderer;

        //The collar's push for the sky it stands under (SetCollarSky). Starts at the daylight figure so a host
        //that never calls it gets the loud end rather than a ring nobody reads.
        private float _collarBrightness = COLLAR_BRIGHTNESS_BRIGHT;

        private GunCarriageMesh _carriageMesh;
        private InstancedModelRenderer _carriageRenderer;
        private OmniWheelMesh _wheelMesh;
        private InstancedModelRenderer _wheelRenderer;
        private OmniRollerMesh _rollerMesh;
        private InstancedModelRenderer _rollerRenderer;

        //The two wheels of one draw, refilled per frame — the array is reused, never reallocated
        private readonly ModelInstance[] _wheelInstances = new ModelInstance[2];

        //And the rollers of a second draw: both wheels' worth, likewise reused. They cannot ride the wheels'
        //own matrices — a roller has to turn about its own axis while the body turns about the axle, and the
        //per-instance Vector4 is the ball technique's dither, so there is nowhere to carry a roller phase
        //through the shared shader. Their own instances is the cheap answer and the one the repo already uses
        //for a two-part prop (the tropical rocks' stone and moss cap).
        private readonly ModelInstance[] _rollerInstances = new ModelInstance[ROLLER_INSTANCES];

        //Where each roller sits in the wheel's frame — constant, so it is solved once and only the spin is
        //multiplied through it per frame
        private Matrix[] _rollerSeats;

        //Which way each roller's surroundings lie in the wheel's frame: what hides it from the sky (#1288)
        private Vector3[] _rollerSurroundings;

        //Scratch for the per-frame spin ∘ seat products, which are the SAME for both wheels (the seats are),
        //so twelve of them are built once a frame and used twice. A field, not a local: this is the gameplay
        //draw path and a fresh array a frame is a managed allocation on it.
        private Matrix[] _rollerSpun;

        /// <param name="instancingEffect">The shared <c>InstancedModel.fx</c>. Handed in, never disposed — see
        /// the class remarks.</param>
        /// <param name="magazineSize">How many balls the barrel is loaded with. The queue is the caller's; this
        /// is only how long the tube has to be to hold it.</param>
        /// <param name="magazineSpacing">How far apart the loaded balls sit along the bore, in world units (a
        /// ball diameter, as both executables space them).</param>
        public CannonRig(GraphicsDevice graphicsDevice, Effect instancingEffect, int magazineSize, float magazineSpacing)
        {
            //The queue's own half-length, plus the trunnions' setback towards the breech (#287) — the one
            //place that setback is applied, and the reason every figure downstream follows it for free.
            PivotToFrontBall = (magazineSize - 1) * magazineSpacing * Constants.HALF + TRUNNION_SETBACK;

            //Modelled about the TRUNNIONS and not the muzzle: the head-of-queue ball sits PivotToFrontBall ahead
            //of the local origin and the queue recedes behind it, which puts the tube's own midpoint at the
            //origin - so the draw matrix's translation is the pivot and aiming turns the barrel about it (see
            //Cannon.BarrelWorld). Pivoting about the muzzle instead swings the whole barrel and its loaded queue
            //from the tip, which is the one place a gun does not pivot.
            float muzzleZ = -(PivotToFrontBall + BALL_RADIUS);
            MuzzleFaceZ = muzzleZ;
            float breechZ = (magazineSize - 1) * magazineSpacing - PivotToFrontBall + BALL_RADIUS;

            //The slot stops a chamber's depth ahead of the breech face, and the dome behind that face hides a
            //cavity of the same depth: the hood and the nest the parked round waits under (CHAMBER_DEPTH).
            //One local rather than the expression twice: the glazing below has to end at the very lip the
            //window ends at, and two copies of it are two things free to drift.
            float slotEndZ = breechZ - CHAMBER_DEPTH;

            //The barrel and the carriage stand in the middle of the frame, and their outlines take fins where a build draws
            //them (#804). NOT the wheels and their rollers: a roller is drawn several dozen times a frame, and fins on it
            //measured over a million vertices and half the frame again on the laptop, for outlines a few pixels long.
            using (EdgeFins.Wanted())
                _mesh = new CannonMesh(graphicsDevice, BORE_RADIUS, WALL_THICKNESS, muzzleZ, breechZ, SLOT_HALF_ANGLE,
                    slotEndZ, CHAMBER_DEPTH, WALL_SEGMENTS);

            //Since the dome and its cascabel, the breech side outreaches the muzzle side — taken off the mesh
            //actually built, so the tube that is drawn and the box that frames it cannot disagree
            BarrelReach = MathF.Max(-muzzleZ, _mesh.PoleZ);
            BreechCrown = new Vector3(0f, _mesh.BaseRingRadius, _mesh.BaseRingZ);

            //The ground darkens the barrel's underside just as it darkens the ball bellies. No GroundHeight
            //is set here: the gun stands on the island's DISH, so the height it is darkened against is the
            //stone under wherever the walk has it standing — Draw and DrawCarriage anchor it per frame off
            //the pose's own translation, and a load-time value would only be overwritten.
            _renderer = new InstancedModelRenderer(graphicsDevice, _mesh, STEEL_COLOR, instancingEffect)
            {
                SpecularAmbientStrength = SPECULAR_AMBIENT_STRENGTH
            };

            //The muzzle collar (#425), lathed in the barrel's own frame off the barrel's own figures, so the
            //ring that glows and the tube it rings cannot drift apart. The lathe turns about Y and the bore
            //runs along Z, so the profile's Y IS the local Z here and the draw turns it a quarter about X.
            //
            //Ordered from its BACK edge forwards to the muzzle face - DOWN the lathe's axis, since the muzzle is the
            //lower Y - which is what puts the normals outwards: LatheMesh's normal is the ring's tangent crossed into
            //the profile's, and a wall described going up the axis faces the axis (the island's wall is described
            //top to bottom for the same reason). It ran the other way from #425 until #812, with a note here saying
            //it faced outwards, and every build drew the band's FAR INNER wall with the near outer one culled: the
            //same ring seen from behind the gun, and from the side an arc past the tube's far outline with nothing
            //across the near side of it. The band is emissive, so its colour never said, and an open band has no
            //volume for WindingCheck to judge - what said so was #804's fins finding every edge of it concave.
            //Its outline takes fins too (#804): the glowing ring is the brightest edge on the gun
            using (EdgeFins.Wanted())
                _collarMesh = new LatheMesh(graphicsDevice, new[]
                {
                    new LathePoint(COLLAR_ROOT_RADIUS, muzzleZ + COLLAR_LENGTH, crease: true),
                    new LathePoint(COLLAR_CREST_RADIUS, muzzleZ + COLLAR_LENGTH - COLLAR_SHOULDER, crease: true),
                    new LathePoint(COLLAR_CREST_RADIUS, muzzleZ + COLLAR_SHOULDER, crease: true),
                    new LathePoint(COLLAR_ROOT_RADIUS, muzzleZ, crease: true),
                }, COLLAR_SEGMENTS);

            _collarRenderer = new InstancedModelRenderer(graphicsDevice, _collarMesh, COLLAR_STEEL, instancingEffect)
            {
                SpecularAmbientStrength = SPECULAR_AMBIENT_STRENGTH,

                //The band radiates its own colour rather than reflecting one: EmissiveTint carries the round's
                //colour per frame and this is what says how much of it leaves the surface. One, because the
                //tint the caller hands in is already scaled by the breath and by precise aim's damping - two
                //dials for one brightness is two places for it to be turned down twice.
                EmissiveStrength = 1f,
            };

            //The window's glazing, cut to the very figures the window was: the front ball's centre is exactly
            //PivotToFrontBall ahead of the trunnions (which is what that figure means), so the notch is over
            //the round that fires by construction rather than by agreement — and it ends at the same lip.
            _glassMesh = new CannonGlassMesh(graphicsDevice, BORE_RADIUS, GLASS_THICKNESS, GLASS_EMBED,
                SLOT_HALF_ANGLE, slotEndZ, -PivotToFrontBall, BALL_RADIUS, GLASS_NOTCH_REACH, GLASS_SEGMENTS);

            //The pane's own three figures — a deeper blue, a higher alpha and a sky reflection held down
            //against that alpha, all three for the reasons in the region above. Its ground-darkening anchor
            //rides the stone under the gun (DrawGlass).
            _glassRenderer = new InstancedModelRenderer(graphicsDevice, _glassMesh, GLASS_COLOR,
                instancingEffect, GLASS_ALPHA)
            {
                SpecularAmbientStrength = GLASS_SPECULAR_AMBIENT
            };

            //The carriage under the tube: the frame the trunnions ride in and the pair of wheels the advance
            //walk (W/S) rolls. Sized off the barrel's own figures, so a retuned bore moves the cheeks with it.
            //The plates stand clear of the tube's widest steel except round the trunnions, within the distance no
            //such steel comes nearer, recoil included (see CHEEK_RELIEF_CLEARANCE) — both read off the tube built.
            float cheekReliefX = _mesh.WidestRadius + CHEEK_RELIEF_CLEARANCE;
            float cheekHubRadius = _mesh.NearestSteelWiderThan(CHEEK_INNER_X, GameObjects.Cannon.RECOIL_BACK) - CHEEK_HUB_CLEARANCE;

            using (EdgeFins.Wanted())
                _carriageMesh = new GunCarriageMesh(graphicsDevice, CHEEK_INNER_X, cheekReliefX, cheekHubRadius,
                    CHEEK_THICKNESS, CHEEK_TOP_Y,
                    //The axle reaches a plate's thickness past each wheel's centre, so its end is swallowed by the
                    //hub and the joint never shows a crack. It was the spoked wheel's half-hub-width; the omni
                    //wheel's hub is far wider (it spans both plates), so this is buried with room to spare.
                    AXLE_DROP, CHEEK_HALF_LENGTH, AXLE_RADIUS, WHEEL_TRACK + PLATE_THICKNESS, TRAIL_END,
                    TRUNNION_RADIUS, TRUNNION_INNER_X, cheekReliefX + CHEEK_THICKNESS + TRUNNION_BOSS);

            _carriageRenderer = new InstancedModelRenderer(graphicsDevice, _carriageMesh, FRAME_COLOR, instancingEffect)
            {
                SpecularAmbientStrength = FRAME_SPECULAR_AMBIENT
            };

            //The two wheels take fins (#804): two instances, each handed the fins its own side of the eye opens. NOT the
            //rollers below, dozens of instances that would each be handed every fin of the mesh. (EdgeFins.Wheels is a
            //measurement's switch.)
            if (EdgeFins.Wheels)
            {
                using (EdgeFins.Wanted())
                    _wheelMesh = new OmniWheelMesh(graphicsDevice, WHEEL_RADIUS, ROLLER_RADIUS, ROLLER_ROW_OFFSET,
                        HUB_RADIUS, PLATE_THICKNESS);
            }
            else _wheelMesh = new OmniWheelMesh(graphicsDevice, WHEEL_RADIUS, ROLLER_RADIUS, ROLLER_ROW_OFFSET, HUB_RADIUS, PLATE_THICKNESS);

            _wheelRenderer = new InstancedModelRenderer(graphicsDevice, _wheelMesh, WHEEL_COLOR, instancingEffect)
            {
                SpecularAmbientStrength = WHEEL_SPECULAR_AMBIENT,
                Enclosed = true
            };

            _rollerMesh = new OmniRollerMesh(graphicsDevice, WHEEL_RADIUS, ROLLER_RADIUS, ROLLER_HALF_LENGTH);

            //The rubber's own highlight, where every other part of the gun keeps the renderer's default
            _rollerRenderer = new InstancedModelRenderer(graphicsDevice, _rollerMesh, ROLLER_COLOR, instancingEffect)
            {
                SpecularAmbientStrength = ROLLER_SPECULAR_AMBIENT,
                Enclosed = true
            };
            _rollerRenderer.SetMaterialSpecular(ROLLER_SPECULAR, ROLLER_SPECULAR_POWER);

            //Solved once — and this is where a set of figures that would grow the rollers through each other
            //is refused, at load rather than on screen
            _rollerSeats = OmniWheelMesh.RollerSeats(WHEEL_RADIUS, ROLLER_RADIUS, ROLLER_HALF_LENGTH,
                ROLLER_ROW_OFFSET, ROLLER_ROWS, ROLLERS_PER_ROW);
            _rollerSurroundings = OmniWheelMesh.RollerSurroundings(_rollerSeats);
            _rollerSpun = new Matrix[_rollerSeats.Length];

            //The metal's wear (#1199), off until a host asks (Worn): the barrel scratched down its bore and turned about it,
            //the wheels' plates ringed by their machining about the axle, both faces of each from one mirrored profile, and
            //the carriage's plates, which turn about nothing, scratched every way
            _barrelWear = new MetalWear(STEEL_WEAR, Vector3.UnitZ, axis: Vector3.UnitZ, corners: _mesh.WearCorners,
                joinWidth: BARREL_JOIN_WIDTH, edgeWidth: BARREL_EDGE_WIDTH);
            _carriageWear = new MetalWear(IRON_WEAR, Vector3.Zero);
            _wheelWear = new MetalWear(WHEEL_WEAR, Vector3.Zero, aroundAxis: true, axis: Vector3.UnitX, mirrored: true,
                corners: OmniWheelMesh.WearCorners(WHEEL_RADIUS, ROLLER_RADIUS, ROLLER_ROW_OFFSET, PLATE_THICKNESS),
                joinWidth: SMALL_JOIN_WIDTH, edgeWidth: SMALL_EDGE_WIDTH);
        }

        /// <summary>
        /// How far ahead of the trunnions the head-of-queue ball sits: half the loaded queue's length, since the
        /// tube is laid out about its own midpoint. The one figure of the hardware the pose needs — pass it to
        /// <see cref="GameObjects.Cannon.MuzzlePosition"/> — and derived here rather than spelled out by each
        /// caller, so the barrel that was built and the muzzle that is fired from cannot disagree.
        /// </summary>
        public float PivotToFrontBall { get; }

        /// <summary>
        /// How far the barrel reaches from the trunnions at its furthest, whichever end that is — since the
        /// breech dome and cascabel, the breech side. What <c>GameCameraFit</c>'s box around the gun is sized
        /// off (each caller hands it to <c>Solve</c> as <c>cannonReach</c>), so the fit frames the cascabel
        /// rather than cropping it at the bottom of the frame.
        /// </summary>
        public float BarrelReach { get; }

        /// <summary>
        /// The top of the base ring in barrel space — the crown of the thickest steel on the tube, behind the loading
        /// window: the one place on the barrel's top that is neither glass nor dome, so something can sit there. The
        /// Game's birthday hat does (#230). Barrel space is the frame <see cref="Draw"/>'s <c>world</c> carries.
        /// </summary>
        public Vector3 BreechCrown { get; }

        /// <summary>
        /// Where the muzzle face stands along the bore in barrel space (negative: the bore runs along -Z) - the plane the
        /// Game's special-round rays lie in (#820), so they radiate from the very face the collar ends at.
        /// </summary>
        public float MuzzleFaceZ { get; }

        /// <summary>The collar's crest radius, barrel space: where anything that radiates from the collar starts (#820).</summary>
        public float CollarRadius => COLLAR_CREST_RADIUS;

        /// <summary>
        /// How hard the collar pushes its colour under this sky (<see cref="SetCollarSky"/>), for a mark that radiates
        /// from it and has to be as loud as it is in the same light (#820).
        /// </summary>
        public float CollarBrightness => _collarBrightness;

        /// <summary>
        /// The renderer, exposed for the one thing <see cref="Draw"/> cannot do for a caller: enrolling it in
        /// that executable's sky light rig. Nothing else needs it.
        /// </summary>
        public InstancedModelRenderer Renderer => _renderer;

        /// <summary>
        /// The glazing's renderer, for the same sky-lighting enrolment as <see cref="Renderer"/> — and it wants
        /// it more than the steel does: a pane of glass is mostly the sky it reflects, and one left out of the
        /// rig would hold a white dome's palette under every scene.
        /// </summary>
        public InstancedModelRenderer GlassRenderer => _glassRenderer;

        /// <summary>The carriage frame's renderer, for the same sky-lighting enrolment as <see cref="Renderer"/>.</summary>
        public InstancedModelRenderer CarriageRenderer => _carriageRenderer;

        /// <summary>The wheel bodies' renderer, for the same sky-lighting enrolment as <see cref="Renderer"/>.</summary>
        public InstancedModelRenderer WheelRenderer => _wheelRenderer;

        /// <summary>
        /// The wheels' rollers' renderer, which wants the same enrolment as <see cref="WheelRenderer"/> — it is
        /// a separate draw only because the rollers turn on their own axes, not because they are lit any
        /// differently. A host that enrols the one and forgets the other gets a wheel whose rollers do not
        /// take the sky.
        /// </summary>
        public InstancedModelRenderer RollerRenderer => _rollerRenderer;

        /// <summary>Draws the barrel, as a single instance so it takes the same hemisphere ambient, positional
        /// key light and per-pixel shading as the instanced balls around it.</summary>
        /// <param name="world">This frame's pose, from <see cref="GameObjects.Cannon.BarrelWorld"/>.</param>
        public void Draw(ICamera camera, Matrix world, BasicEffectParams effectParams)
        {
            //The ground-darkening anchor rides the stone actually under the gun: the walk carries the
            //carriage down the island's dish, and against the fixed arris plane this used to anchor to, a
            //gun standing at the drain's mouth sat the whole DISH_DEPTH below the anchor and the darkening
            //term saturated over everything below the trunnions. The pose's translation is where the gun
            //stands, so the floor is read off it rather than grown into a parameter every caller must pass.
            _renderer.GroundHeight =
                ArenaIsland.FloorHeightAt(MathF.Sqrt(world.M41 * world.M41 + world.M43 * world.M43));

            _renderer.Draw(camera, world, effectParams);
        }

        /// <summary>
        /// Draws the muzzle collar in the colour of the round about to fire (#425) - the band around the tube's
        /// tip, glowing at <paramref name="strength"/>. Nothing is drawn at zero, so the gate lives in the
        /// caller's one answer to "would a shot leave the barrel this instant" rather than being spelled here.
        /// <para>
        /// It takes the <b>same</b> pose the barrel was drawn with this frame, recoil stroke and all, for
        /// <see cref="DrawGlass"/>'s reason: a collar drawn against anything else slides along the tube it
        /// rings. The quarter turn about X is the lathe's axis meeting the bore's - see the mesh's own note.
        /// </para>
        /// </summary>
        /// <param name="tint">The round's colour, already scaled by whatever breath or damping the caller
        /// applies. Linear, as everything this renderer takes is.</param>
        public void DrawMuzzleCollar(ICamera camera, Matrix world, BasicEffectParams effectParams,
            Vector3 tint, float strength)
        {
            if (strength <= 0f) return;

            _collarRenderer.GroundHeight =
                ArenaIsland.FloorHeightAt(MathF.Sqrt(world.M41 * world.M41 + world.M43 * world.M43));

            _collarRenderer.EmissiveTint = CollarHue(tint) * (_collarBrightness * strength);

            _collarRenderer.Draw(camera, Matrix.CreateRotationX(MathHelper.PiOver2) * world, effectParams);
        }

        /// <summary>
        /// The round's tint as the collar states it: normalised to its own peak, then saturated
        /// (<see cref="COLLAR_SATURATION"/>) and renormalised, so the brightest channel is 1 and the others are
        /// what the colour is rather than what its authored floor adds to it. Public for the muzzle's rays (#766), which
        /// light in the same hue as the collar under them.
        /// </summary>
        public static Vector3 CollarHue(Vector3 tint)
        {
            float peak = MathF.Max(tint.X, MathF.Max(tint.Y, tint.Z));
            if (peak <= COLLAR_COLOR_FLOOR) return new Vector3(COLLAR_COLOR_FLOOR);

            Vector3 hue = tint / peak;
            float grey = ColorSpace.Luminance(hue);
            hue = Vector3.Max(Vector3.Zero, new Vector3(grey) + (hue - new Vector3(grey)) * COLLAR_SATURATION);

            return hue / MathF.Max(hue.X, MathF.Max(hue.Y, hue.Z));
        }

        /// <summary>
        /// Sets how hard the muzzle collar pushes its colour from how bright this sky is (#478): from
        /// <see cref="COLLAR_BRIGHTNESS_DIM"/> under a night or sky-replacing rig to
        /// <see cref="COLLAR_BRIGHTNESS_BRIGHT"/> at a daylight dome's <see cref="COLLAR_BRIGHT_SKY_LUMINANCE"/>,
        /// linearly in the sky ambient's luminance between. Call it wherever the host pushes the sky rig to its
        /// renderers - a dome or scene switch, and the aurora's moving rig - with the rig's
        /// <see cref="SkyLightRig.SkyAmbient"/>. The collar itself stays out of the rig (see
        /// <see cref="COLLAR_STEEL"/>): the sky decides how LOUD the band is, never what colour.
        /// </summary>
        public void SetCollarSky(Vector3 skyAmbient)
        {
            float daylight = MathHelper.Clamp(ColorSpace.Luminance(skyAmbient) / COLLAR_BRIGHT_SKY_LUMINANCE, 0f, 1f);
            _collarBrightness = MathHelper.Lerp(COLLAR_BRIGHTNESS_DIM, COLLAR_BRIGHTNESS_BRIGHT, daylight);
        }

        /// <summary>
        /// Draws the pane that glazes the loading window. <b>Translucent, so where it goes in the frame is the
        /// caller's and it does not go with <see cref="Draw"/></b>: everything it is meant to be seen through —
        /// the loaded queue above all — has to be in the depth buffer and in the frame first, under
        /// <see cref="BlendState.AlphaBlend"/>. Both executables draw it last of their translucent surfaces,
        /// after the drain's glass and the ceiling's, because it is far and away the nearest of the three and a
        /// nearer pane composited first is a nearer pane the farther ones bleed through.
        /// </summary>
        /// <param name="world">The <b>same</b> pose the barrel was drawn with this frame, recoil stroke and all
        /// (<see cref="GameObjects.Cannon.BarrelWorld"/>) — pass anything else and the glass slides along the
        /// tube it is set into. Which is why callers take the matrix into a local and hand it to both.</param>
        public void DrawGlass(ICamera camera, Matrix world, BasicEffectParams effectParams)
        {
            //The same per-frame ground anchor as Draw's, off the same translation and for the same reason: the
            //pane is part of the gun, so it has to be darkened against the stone the gun stands on and not
            //against one the walk has left behind
            _glassRenderer.GroundHeight =
                ArenaIsland.FloorHeightAt(MathF.Sqrt(world.M41 * world.M41 + world.M43 * world.M43));

            _glassRenderer.Draw(camera, world, effectParams);
        }

        /// <summary>
        /// Draws the carriage under the barrel: the frame as one instance, the two wheels as one two-instance
        /// draw, spun by how much ground the advance walk has covered. Drawn with the barrel, wherever the
        /// caller draws that.
        /// </summary>
        /// <param name="carriageWorld">This frame's pose, from <see cref="GameObjects.Cannon.CarriageWorld"/> —
        /// seated on the stone it stands over, yawed with the aim, and since #115 carrying the recoil's own
        /// smaller, later shove: the tube slides in the cradle and the undercarriage answers a beat behind it.</param>
        /// <param name="wheelTravel"><see cref="GameObjects.Cannon.WheelTravel"/>: signed ground covered,
        /// positive toward the field — the advance walk's stroke plus the recoil's backward shove, so the
        /// wheels roll with everything that actually moves them (#115). The angle is <c>travel / radius</c>,
        /// so they turn as fast as the ground passes and slow into the walk's rubber ends with it. (The travel
        /// is the horizontal step; on the dish's ~6.4° grade the true rolled arc is ~0.6 % longer, which no
        /// eye reads off a spoked wheel.)</param>
        /// <param name="orbitTravel"><see cref="GameObjects.Cannon.SlideTravel"/>: signed ground covered
        /// <b>sideways</b> by the orbit walk. It spins the rollers, which is the whole point of them — the
        /// carriage crabs along its own axle there, and until #129 the wheels simply stood still through it.
        /// No recoil term, unlike <paramref name="wheelTravel"/>: the shot's shove is back along the heading,
        /// which is the other axis.</param>
        public void DrawCarriage(ICamera camera, Matrix carriageWorld, float wheelTravel, float orbitTravel,
            BasicEffectParams effectParams)
        {
            //Same per-frame ground anchor as Draw's, off the same translation, for the same reason
            float ground = ArenaIsland.FloorHeightAt(
                MathF.Sqrt(carriageWorld.M41 * carriageWorld.M41 + carriageWorld.M43 * carriageWorld.M43));
            _carriageRenderer.GroundHeight = ground;
            _wheelRenderer.GroundHeight = ground;
            _rollerRenderer.GroundHeight = ground;

            _carriageRenderer.Draw(camera, carriageWorld, effectParams);

            PoseWheels(carriageWorld, wheelTravel, orbitTravel);

            _wheelRenderer.Draw(camera, _wheelInstances, 2, effectParams);
            _rollerRenderer.Draw(camera, _rollerInstances, ROLLER_INSTANCES, effectParams);
        }

        /// <summary>
        /// Draws the whole gun into the motion blur's open velocity pass (#402), each piece at this frame's pose and
        /// at the pose it had when the shutter opened — so a barrel swung while it is aimed smears most at the muzzle
        /// and hardly at all at the trunnions, which is what a turning tube does and what no one stretch of the whole
        /// thing could draw (the reason #402's first half stopped at the balls).
        /// <para>
        /// Everything set into the tube — the glazed window, the collar — rides the barrel's pair of poses, and the
        /// wheels and rollers ride the carriage's: each is its pose now carried back by its parent's motion over the
        /// shutter, which leaves the wheels' own roll out of the smear. A wheel's roll over a thirtieth of a second is
        /// a few degrees of a round rim, and the rim's silhouette does not change under it.
        /// </para>
        /// </summary>
        /// <param name="barrelWorld">The barrel's pose, as <see cref="Draw"/> took it this frame.</param>
        /// <param name="barrelShutter">The barrel's pose when the shutter opened.</param>
        /// <param name="carriageWorld">The carriage's pose, as <see cref="DrawCarriage"/> took it.</param>
        /// <param name="carriageShutter">The carriage's pose when the shutter opened.</param>
        /// <param name="collar">Whether the muzzle collar was drawn this frame (<see cref="DrawMuzzleCollar"/>
        /// draws nothing at zero strength, and a collar in the velocity pass that is not in the picture would smear
        /// the sky beside the muzzle).</param>
        public void DrawMotion(MotionBlur blur, Matrix barrelWorld, Matrix barrelShutter, Matrix carriageWorld,
            Matrix carriageShutter, bool collar)
        {
            blur.Draw(_renderer, barrelWorld, barrelShutter);
            blur.Draw(_glassRenderer, barrelWorld, barrelShutter);

            if (collar)
            {
                Matrix collarLocal = Matrix.CreateRotationX(MathHelper.PiOver2);
                blur.Draw(_collarRenderer, collarLocal * barrelWorld, collarLocal * barrelShutter);
            }

            blur.Draw(_carriageRenderer, carriageWorld, carriageShutter);

            //The wheels and rollers as DrawCarriage last posed them this frame (the arrays are filled there), each
            //carried back by the carriage's own motion: world * inverse(carriage now) * carriage then
            Matrix back = Matrix.Invert(carriageWorld) * carriageShutter;

            for (int i = 0; i < 2; i++)
                _wheelMotion[i] = new MotionInstance(_wheelInstances[i].World, _wheelInstances[i].World * back);

            for (int i = 0; i < ROLLER_INSTANCES; i++)
                _rollerMotion[i] = new MotionInstance(_rollerInstances[i].World, _rollerInstances[i].World * back);

            blur.Draw(_wheelRenderer, _wheelMotion, 2);
            blur.Draw(_rollerRenderer, _rollerMotion, ROLLER_INSTANCES);
        }

        private readonly MotionInstance[] _wheelMotion = new MotionInstance[2];
        private readonly MotionInstance[] _rollerMotion = new MotionInstance[ROLLER_INSTANCES];

        /// <summary>
        /// Draws the gun into the bound sun shadow map (#470): the barrel, the carriage, the wheels and their
        /// rollers, at this frame's pose — which is what finally puts the gun <i>on</i> the island's stone
        /// rather than over it.
        /// <para>
        /// <b>The glazed loading window deliberately does not cast.</b> A shadow map has no opacity, so a
        /// pane of dark blue glass drawn into it would throw the same solid shadow the breech does, and the
        /// window would read as a slab. The barrel around it already casts.
        /// </para>
        /// <para>
        /// It poses the wheels a second time this frame (<see cref="PoseWheels"/>), because the shadow pass
        /// runs before the scene's and the arrays it fills have not been written yet. Twenty-six small matrix
        /// multiplies against a pass that exists to be drawn into twice; sharing the arrays across the two
        /// passes would mean the shadow silently used the <i>previous</i> frame's pose.
        /// </para>
        /// </summary>
        /// <param name="shadowViewProjection">The map's world → clip matrix, from
        /// <see cref="Prazsky.Core.Render.SunShadowMap.ViewProjection"/>.</param>
        /// <param name="barrelWorld">The barrel's pose, as <see cref="Draw"/> takes it.</param>
        /// <param name="carriageWorld">The carriage's pose, as <see cref="DrawCarriage"/> takes it.</param>
        /// <param name="wheelTravel">How far the gun has walked, for the wheels' roll.</param>
        /// <param name="orbitTravel">How far it has traversed, for the rollers' spin.</param>
        public void DrawShadow(Matrix shadowViewProjection, Matrix barrelWorld, Matrix carriageWorld,
            float wheelTravel, float orbitTravel)
        {
            _renderer.DrawDepth(shadowViewProjection, barrelWorld);
            _carriageRenderer.DrawDepth(shadowViewProjection, carriageWorld);

            PoseWheels(carriageWorld, wheelTravel, orbitTravel);

            _wheelRenderer.DrawDepth(shadowViewProjection, _wheelInstances, 2);
            _rollerRenderer.DrawDepth(shadowViewProjection, _rollerInstances, ROLLER_INSTANCES);
        }

        /// <summary>
        /// Fills <see cref="_wheelInstances"/> and <see cref="_rollerInstances"/> with this frame's poses —
        /// the two omnidirectional wheels on their axle and every roller in its seat on both of them. Shared
        /// by <see cref="DrawCarriage"/> and <see cref="DrawShadow"/> so the gun's shadow is posed by the
        /// same arithmetic as the gun, and a change to the roll cannot reach one and miss the other.
        /// </summary>
        private void PoseWheels(Matrix carriageWorld, float wheelTravel, float orbitTravel)
        {
            //Walking toward the field is motion along local -Z; rolling with it takes the wheel's top the same
            //way, which about the +X axle is a negative rotation. Wrapped per circumference before the divide,
            //so a long session's travel cannot walk the angle out into float noise.
            float roll = -(wheelTravel % (MathHelper.TwoPi * WHEEL_RADIUS)) / WHEEL_RADIUS;

            //One rotation built once; each wheel writes its own place on the axle into the fourth row and the
            //pair composes with the carriage pose — the two genuine matrix multiplies this prop costs per frame
            Matrix wheel = Matrix.CreateRotationX(roll);
            wheel.M42 = -AXLE_DROP;

            wheel.M41 = -WHEEL_TRACK;
            Matrix leftWheel = wheel * carriageWorld;
            _wheelInstances[0] = new ModelInstance(leftWheel, new Vector4(0f, 0f, 0f, 1f));

            wheel.M41 = WHEEL_TRACK;
            Matrix rightWheel = wheel * carriageWorld;
            _wheelInstances[1] = new ModelInstance(rightWheel, new Vector4(0f, 0f, 0f, 1f));

            //The rollers. Their spin is the SIDEWAYS ground over a roller's own radius, exactly as the body's
            //roll is the forward ground over the wheel's — same rule, other axis. Wrapped per circumference
            //before the divide for the same reason, and negative for the same one: the surface in contact has
            //to travel backwards against the way the carriage is going, or the wheel reads as skidding.
            //
            //ALL of them turn together rather than only whichever is at the bottom. A free roller coasts at
            //what it last had, which is this same rate, and picking out "the one in contact" would leave the
            //other eleven visibly dead — the fiction costs nothing and the honesty would.
            float rollerSpin = -(orbitTravel % (MathHelper.TwoPi * ROLLER_RADIUS)) / ROLLER_RADIUS;
            Matrix spin = Matrix.CreateRotationX(rollerSpin);

            //Built once and used for both wheels: the seats are the same on either side, so this half of the
            //chain is shared and only the wheel's own matrix differs
            for (int i = 0; i < _rollerSeats.Length; i++) _rollerSpun[i] = spin * _rollerSeats[i];

            for (int i = 0; i < _rollerSeats.Length; i++)
            {
                //The same on both wheels: they stand on one axle and roll as one
                Vector4 surroundings = new(Vector3.TransformNormal(_rollerSurroundings[i], leftWheel), 1f);

                _rollerInstances[i] = new ModelInstance(_rollerSpun[i] * leftWheel, surroundings);
                _rollerInstances[_rollerSeats.Length + i] = new ModelInstance(_rollerSpun[i] * rightWheel, surroundings);
            }
        }

        /// <summary>
        /// Releases the barrel's buffers and the renderer's instance buffer. <b>Not</b> the effect, which the
        /// content manager owns and everything else in the scene shares.
        /// </summary>
        public void Dispose()
        {
            _mesh?.Dispose();
            _mesh = null;
            _renderer?.Dispose();
            _renderer = null;

            _glassMesh?.Dispose();
            _glassMesh = null;
            _glassRenderer?.Dispose();
            _glassRenderer = null;

            _carriageMesh?.Dispose();
            _carriageMesh = null;
            _carriageRenderer?.Dispose();
            _carriageRenderer = null;

            _wheelMesh?.Dispose();
            _wheelMesh = null;
            _rollerMesh?.Dispose();
            _rollerMesh = null;
            _wheelRenderer?.Dispose();
            _wheelRenderer = null;
        }
    }
}
