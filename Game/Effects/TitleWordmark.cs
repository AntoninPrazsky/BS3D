using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.Text;

namespace BS3D.Effects
{
    /// <summary>
    /// The game's name as a <b>3D object standing in the front end's scene</b> (#248): the title set in round
    /// tube letters (<see cref="LetterMesh"/>), one word to a line stacked into the frame's top-right corner
    /// with the last word blown up into a badge, each letter its own colour off a rainbow that flows through
    /// the word, each ringed by a dark keyline, the whole thing breathing and drifting.
    /// <para>
    /// It replaces a static Myra label that the owner's complaint called a whisper: "the title should be
    /// prominent, distinct, unmissable, the main thing, and it currently whispers". The issue offered two
    /// roads — an outlined, rainbow, pulsing <i>2D</i> treatment, or real 3D lettering that lives in the
    /// scene — and the owner chose the second: <i>"it will render as colourful / rainbow 3D objects"</i>. So
    /// the 2D road is not built at all, and the label is gone.
    /// </para>
    /// <para>
    /// <b>It stands in its menu corner from the first frame it is drawn, and nowhere else (#601).</b> From #454
    /// until then it was also what the game's 2D logo turned into: the splash cross-faded the bitmap into these
    /// letters standing in the picture's own layout in the middle of the frame, and the block then flew to the
    /// corner as the menu arrived — a second, opening composition every frame was interpolated towards. The
    /// owner ruled the cross-fade and the fly out, so the opening composition, the move and the arrival swell
    /// that ran under the fading picture are gone, and the splash cuts to a menu this title is already in.
    /// </para>
    /// <para>
    /// <b>It is placed against the FRAME, not against the world</b>, for the reason
    /// <see cref="TrophyPodium"/> is: the front end turns the camera around the island once every ninety
    /// seconds, so anything left standing in the arena swings out of shot. The anchor is stated in normalised
    /// device coordinates and turned into a world offset through the camera's own <b>projection</b>
    /// (<c>d / M11</c>, <c>d / M22</c>), so the wordmark holds its corner at any field of view and any window
    /// shape — which matters more here than for the cup, because the front end runs a 60° lens where gameplay
    /// runs about 43° and the two share one camera object.
    /// </para>
    /// <para>
    /// <b>It is drawn in the HDR scene pass, not in the sharp foreground layer.</b> The cup and the confetti
    /// pay for that layer because the result screen defocuses the frame around them; the front end never
    /// defocuses and never dims (<c>MainMenuPage.DimsFrame</c> is false and no front-end page overrides
    /// <c>FrameBlur</c>), so there is nothing here for a sharp layer to be sharp against — and the layer costs
    /// a permanently allocated supersampled target, a bright pass over it and a full-screen composite on every
    /// frame of a screen the adaptive-quality probe is measuring. In the scene pass the wordmark gets the same
    /// exposure, the same ACES curve and the same film grain as everything else, and its bright pass feeds the
    /// bloom pyramid for free.
    /// </para>
    /// <para>
    /// <b>It stands IN FRONT of the whole scene (#600)</b>: the host draws it last of that pass, after the
    /// weather and the fireworks, over a depth buffer cleared for it (<c>BS3DGame.FinishSceneDraw</c>'s on-top
    /// slot). Until then it shared the scene's depth, and the front end's fly-in carried the balls and the
    /// ceiling's glass through the letters — the owner's ruling was that the name is never intersected by
    /// anything. The depth buffer it gets is its own, so the letters still occlude one another and the
    /// keyline and glow tricks below, which lean on depth, work exactly as they did.
    /// </para>
    /// <para>
    /// <b>A rainbow here is the second deliberate exception to the front end's greyscale rule</b>, and
    /// <c>docs/game-shell.md</c> is explicit that an exception has to argue for itself "or the next accent
    /// gets waved through on its example". Three things make this one admissible where #180's flat rainbow
    /// badge failed — that one was photographed over the meadow and its cyan stop went "very nearly
    /// invisible against the sky", so the badge blinked out for a third of every sweep:
    /// <list type="number">
    /// <item>It is <b>not chrome</b>. It is the game's own name, the one element on the screen whose job is to
    /// be looked at rather than read past, and the owner asked for it in as many words.</item>
    /// <item>It is a <b>lit solid</b>, not a flat glyph. A round tube carries a light-to-dark gradient across
    /// itself, a specular streak down its length and a Fresnel rim on its silhouette, so it reads by shading
    /// and by edge even where its hue matches what is behind it. That is exactly what a flat sprite cannot
    /// do, and it is why the same colour that failed on a 2D badge holds here.</item>
    /// <item>Every letter carries a <b>dark keyline of its own</b> (see <see cref="OUTLINE_WIDTH"/>), so most
    /// of the contrast that makes the word readable comes from something other than its colour.</item>
    /// </list>
    /// <b>That third leg is weaker than it was, and deliberately.</b> The keyline was a constant near-black —
    /// contrast no hue could take away — and the owner ruled it out on seeing it run: it read as ink from a
    /// different game and did not suit the rest of the game's style. It is now thinner and plays the rainbow
    /// itself, a third of a turn ahead of the letter it rings (<see cref="OUTLINE_HUE_SHIFT"/>), held dark
    /// enough (<see cref="OUTLINE_VALUE"/>) that it still separates the letter from what is behind it. What
    /// survives of the guarantee is that the rim is <i>dark</i> whatever it is playing, which holds against a
    /// bright scene; what is given up is the case of a dark scene, where a dark rim has nothing to be dark
    /// against and the glow's floor is what carries the word instead. That is the trade, made with the owner's
    /// eyes on both versions rather than inferred.
    /// </para>
    /// <para>
    /// <b>All of that is now the fallback for a title that is not the logo's.</b> Every tier draws the PNG logo in three
    /// dimensions (#929, on every tier since #981 - the owner: "so that we do not have two different logos"): the logo's
    /// own colour on each letter, its dark violet keylines, its badge on a violet disc, a studio light of its own, colours
    /// written as the picture rather than as light, and a soft light violet veil behind the block (#1376) - see the
    /// constants under "THE LOGO" and <see cref="DrawFine"/>. The Potato path, which has no such effect, draws the logo's
    /// composition through the instanced effect instead: the balloon letters (coarser) in the picture's colours, the dark
    /// keyline round each, the disc lit as the scene is, and the same veil laid into the back buffer.
    /// </para>
    /// </summary>
    public sealed class TitleWordmark : IDisposable
    {
        //=== THE LETTERING ===

        //HALF THE STROKE WEIGHT, in cap heights. 0.13 (a stroke of 0.26) is a heavy mono-line: it gives the
        //word the mass a wordmark needs while leaving B's counter 0.24 of a cap height of daylight, which is
        //about twenty pixels at the size this stands on a 900p frame. Heavier closes the counters of B, O, D
        //and 3 and the word turns into a row of blobs; lighter and the tube stops reading as an inflated
        //object and starts reading as wire.
        private const float TUBE_RADIUS = 0.13f;

        //THE KEYLINE, in cap heights, drawn as a second fatter tube behind each letter. This is the "edges —
        //coloured lines around the letters, an outline" of the owner's brief. It is a CONSTANT fraction of the
        //cap height rather than a pixel width, so it holds its weight from 900p to 4K.
        //
        //It was 0.035 and NEAR-BLACK for one revision, and the owner ruled on both after seeing it running:
        //the black line read as ink from a different game — "it does not suit the rest of the game's style" —
        //and it was too heavy. So it is thinner, and it is COLOURED (see OUTLINE_HUE_SHIFT). What that costs is
        //stated where the rainbow argues its case in the class remarks: a keyline the same near-black behind
        //every letter was contrast the hue could not take away, and a coloured one is a weaker guarantee. It
        //is still the right trade — the owner has seen both — but it is a trade and not a free win.
        private const float OUTLINE_WIDTH = 0.022f;

        //WHERE THE KEYLINE'S OWN COLOUR COMES FROM: the letter's hue advanced a third of the way round the
        //same wheel, so the rims are themselves a rainbow, one step ahead of the letters. A third of a turn
        //rather than a half: the complementary of a colour at a low value is the muddiest thing on the wheel,
        //where a triadic step stays a colour at every stop. And rather than a small shift, which reads as a
        //shaded edge of the same letter instead of as a line playing its own colours.
        private const float OUTLINE_HUE_SHIFT = 1f / 3f;

        //How dark that colour is drawn, as an sRGB scale on the hue. Dark enough that the rim still separates
        //the letter from whatever is behind it - which is the job the black line did and the whole reason a
        //keyline is here at all - and no darker, or the colour it is now supposed to be playing is not
        //readable as a colour. sRGB, so the linear radiance it lands at is nearer a twentieth than a third.
        private const float OUTLINE_VALUE = 0.34f;

        //THE GAP LEFT BETWEEN TWO LETTERS' INK, in cap heights, on top of the two tube radii the tracking has
        //to clear first (see LetterShapes.WordWidth). It has to clear two KEYLINES as well before any daylight
        //is left, which is where the figure comes from: 0.10 less 2 x OUTLINE_WIDTH leaves about 0.056 of real
        //gap, so the letters read as separate without the word falling apart into eleven objects. It was set
        //against a keyline half again as thick and is deliberately not tightened now that one is thinner —
        //the extra daylight is what lets a COLOURED rim be read as a rim rather than as part of its neighbour.
        private const float DAYLIGHT = 0.10f;

        //⚠⚠ FACETS AROUND EVERY TUBE, AND IT IS ONE FIGURE FOR ALL THREE OF THEM BECAUSE THEIR SILHOUETTES
        //HAVE TO NEST. This is the single nastiest trap in this class and it bit twice, both times as a DASHED
        //contour along the letters and both times plainest on the badge — the largest thing on screen, and so
        //where a tessellation fault shows first.
        //
        //Each shell is a POLYGON of this many sides, not a circle, so its silhouette lies somewhere between
        //r·cos(pi/n) and r. Give two neighbouring shells different counts and those two bands interleave: their
        //boundaries cross back and forth, and in the crossings there is a sliver belonging to NEITHER of them.
        //What shows in a sliver is whatever is behind — the sky, the grass — so a one-pixel thread of backdrop
        //runs along inside the outline and breaks it up.
        //
        //It was the keyline against the body first (ten against sixteen), which equal counts fixed. Then it came
        //back between the KEYLINE and the AURA when the aura had to be narrowed to clear the fold (see
        //AURA_WIDTH): at the old width their radii were 0.063 apart and no facet error could bring them
        //together, at the new one they are 0.020 apart and a 12-gon inside a 16-gon crossed it easily. Measured
        //by magnifying the badge's edge to single pixels: body, then a purple keyline, then a ONE-PIXEL GREEN
        //THREAD OF GRASS, then the glow.
        //
        //So: one count, and the three radii (0.130, 0.152, 0.172) keep their cos(pi/16) bands clear of one
        //another — 0.1275-0.130, 0.1491-0.152, 0.1687-0.172, which do not touch. Sixteen is what the letter
        //itself wants (its specular streak runs along it and its silhouette is on show against the sky); the
        //other two would have been happy coarser and cannot be.
        private const int TUBE_SIDES = 16;

        //HOW MUCH BIGGER THE LAST WORD IS. The owner picked the three-line composition with the last word as
        //a big separate badge, out of three offered: one line, two lines, and this. "3D" is the half of the
        //name that says what the game IS, so it is the half that gets to be huge — and being two glyphs it can
        //afford to be, where blowing up a seven-letter word would run off the frame.
        private const float BADGE_SCALE = 1.9f;

        //The gap between two lines' ink, in cap heights, scaled by the TALLER of the two lines it separates.
        //A constant gap reads as tight under the badge and loose under the small lines.
        private const float LINE_GAP = 0.16f;

        //=== WHERE IT SITS IN THE FRAME ===

        //How far in front of the lens the wordmark hangs. It does not set the SIZE — that is solved from the
        //frame below — only the perspective: at this distance the block's far corners are about three quarters
        //of a unit further from the lens than its centre, so the word has a real vanishing point without the
        //wide-angle stretch a closer hang would give it.
        //
        //IT WAS ALSO A DEPTH RELATION until #600. The block hung in the scene's own depth, so anything nearer
        //the lens than this was drawn in front of the game's own name - and the front end's fly-in comes in to
        //within a couple of units of the balls (#261), far inside this figure, so balls and the ceiling's glass
        //cut through the letters. The host now draws the block over a depth buffer of its own, last of the
        //scene, so this figure is perspective and nothing else.
        private const float DISTANCE = 7f;

        //HOW MUCH OF THE FRAME THE BLOCK FILLS. Height binds on every aspect anyone plays at (at 16:9 the
        //width solve comes out about a quarter larger, so it never bites); the width limit is what keeps an
        //unusually tall window — 4:3, a portrait desktop — from pushing the word off both sides. Both are of
        //the FULL frame, not the half.
        //
        //These are the ASKED share, not the delivered one: the perspective term in the fit below spends some
        //of it on the margin the sway needs, so 0.66 lands the resting block at a little over half the frame's
        //height. Photographed rather than reasoned about, at 16:9 and at both ends of the aspect range a
        //window can be dragged to (1104x861 and 1744x721, where the two limits swap over) — the flat 2D label
        //this replaces had its own size measured off a capture for the same reason, that type too big for its
        //frame is a fault nothing in the code can catch.
        private const float BLOCK_HEIGHT_FRACTION = 0.66f;
        private const float BLOCK_WIDTH_FRACTION = 0.62f;

        //=== THE MOTION ===

        //THE BLOCK'S OWN DRIFT. Two sways about two axes at two unrelated rates, so they never come back into
        //step and the word never looks like it is on a turntable: it reads as an object hanging in the air.
        //The yaw is what shows the letters' round sides and moves the specular streak along them, which is the
        //whole reason the wordmark is geometry and not a picture. Kept well under the angle at which a letter
        //would start to foreshorten badly - a title that turns edge-on is a title that cannot be read.
        //
        //THE YAW IS BIASED TOWARDS THE FRAME'S CENTRE AND NEVER CROSSES BACK, and that is the owner's ruling
        //on the first revision, where it was a plain symmetric sway about facing straight out. A symmetric
        //sway spends half its time turned the OTHER way, and the wordmark hangs in the top-right CORNER, so
        //half the time it was angled away from everything - "as if it were looking out of the window, and
        //since it is at the edge that does not look good". Turned inwards it reads as a sign angled to face
        //the room rather than the wall behind it.
        //
        //THE SIGN IS THE WHOLE POINT AND IS EASY TO GET BACKWARDS. Block space has +x to screen right and +z
        //towards the lens, and CreateRotationY carries +z to (sin, 0, cos) - so a POSITIVE angle tilts the
        //face towards +x, screen right, off the frame, and a NEGATIVE one turns it towards the centre. Hence
        //the centre angle is negative and the sway is smaller than it, so their sum never reaches zero.
        //
        //TURNED FURTHER TOWARDS THE LENS since #982 (it was -0.20): the block hangs off the lens' axis, up and to the
        //right, so the lens sees it from the left, about 35 degrees off at 16:9 - and at -0.20 its face still looked
        //away from the lens by most of that. The owner: "the logo must be turned more towards us".
        private const float YAW_CENTRE = -0.27f, YAW_SWAY = 0.07f, YAW_RATE = 0.34f;
        private const float PITCH_ANGLE = 0.055f, PITCH_RATE = 0.23f;

        //=== STEPPING ASIDE ===

        //Below this the whole draw is skipped — a presence that has all but reached zero is a block of
        //degenerate sub-pixel matrices nobody can see. A guard on the caller's scalar rather than a state
        //the front end reaches: since the owner's ruling on #261 the flight floors the title at a small
        //corner size rather than nothing, so nothing on the front end asks for zero to-day. The crosshair's
        //own threshold — an eased scalar that has settled at either end is not a draw.
        private const float MIN_PRESENCE = 0.01f;

        //THE WAVE THROUGH THE LETTERS, and the wavelength is not a taste: it is EXACTLY ONE CYCLE across the
        //whole wordmark. At any other figure the letters read as shimmering independently rather than as one
        //word undulating, and per-letter vertical motion is the one motion that touches the alignment a word
        //is read from. Slow, for the same reason.
        private const float WAVE_DEPTH = 0.05f, WAVE_RATE = 0.55f;    //cap heights, cycles a second

        //And each letter's own small turn, on the same one-cycle phase. It is not for the movement — at this
        //angle it is barely visible as movement — it is so the chamfer highlight and the keyline's leading
        //edge crawl continuously along the word. A bevel that never moves relative to the key light is a
        //bevel nobody notices.
        private const float LETTER_YAW = 0.13f;

        //THE DEPTH BOW: the middle of each line stands nearer the lens than its ends, in cap heights. One
        //number, and it is what turns the block's yaw from foreshortening a flat plane into real parallax with
        //real occlusion between letters - the cheapest "this is really three-dimensional" signal there is, and
        //it costs nothing because the scene pass has a depth buffer. Small: it also changes the middle letters'
        //apparent size, and a bow deep enough to see as a bow reads as a fisheye lens.
        private const float BOW_DEPTH = 0.45f;

        //=== THE PULSE ===

        //A breath every two and a bit seconds - slower than a heartbeat, which is deliberate: the balls have
        //the heartbeat (BallRenderSet's own pulse) and #252 was the owner asking for one more thing to STOP
        //sharing it. A wordmark is not a ball.
        private const float BEAT_RATE = 0.45f;                        //cycles a second

        //The pulse has TWO limbs on purpose, because either alone fails on half the game's scenes.
        //The scale breath is visible over any backdrop, bright or dark, since it is motion rather than light.
        //The glow is what makes the word look lit from inside, and it is what carries the pulse over a DARK
        //scene where a 3 % size change on a small object is nearly nothing.
        private const float SCALE_BEAT = 0.030f;

        //THE GLOW, as a Rec. 709 luminance in LINEAR RADIANCE, at the trough and the crest of the beat. The
        //glare pass blooms anything over 0.55, so the crest is over the threshold and the trough is well under
        //it: the word breathes in and out of its own halo, which is the pulse the issue asked for. It is added
        //to every letter at the SAME luminance rather than at the same radiance (see Glow below), so a green
        //letter and a blue one bloom alike - Rec. 709 makes green about ten times brighter than blue at equal
        //radiance, and without the normalisation the word would flare in six different ways as the ramp turned.
        //
        //THE TROUGH IS A FLOOR AND NOT A ZERO, and it was 0.08 for one pass and photographed over the MOON,
        //where that failed outright. A black sky gives the light rig almost nothing to work with, so over the
        //moon and in space the glow is very nearly the only thing lighting the letters - at 0.08 the word went
        //dark and muddy for half of every 2.2-second beat, which is #180's "the badge blinked out for a third
        //of every sweep" arriving through brightness instead of through hue.
        //
        //THE CREST IS NOT PUSHED HIGHER THAN IT HAS TO BE, because the emissive term is FLAT: it is added per
        //pixel without regard to the normal, so every point of the glow is brightness the shading gradient does
        //not get to vary. That gradient is what makes a tube read as round, so a glow big enough to swamp it
        //turns the letters back into the flat stickers this whole approach exists to avoid.
        //
        //⚠ AND RAISING IT IS NOT HOW THE HALOES GET BIGGER — that was tried, on the owner's ask for more of
        //them, and 0.34/1.15 came back PALE: an emissive bright enough to swell the halo dominates the diffuse,
        //and the tonemap's own shoulder desaturates what it is given, so the letters went chalky at the crest of
        //every beat and only their haloes kept the colour. The halo is a shell of its own now (see AURA_WIDTH).
        //
        //WHICH IS ALSO WHY THE LETTERS' OWN SWING IS SMALL. It was 0.22 to 0.60 while this term was the only
        //thing pulsing; the aura carries the beat now, and a letter that breathed as hard as its halo does went
        //pale at every crest for a second time — the bloom is a full-frame pass, so a halo that swells lays its
        //own blurred light back over the letter it came from, and the letter's emissive was adding to that.
        //A quiet floor with a gentle lift over it keeps the hue rich through the whole beat.
        private const float GLOW_REST = 0.20f, GLOW_PEAK = 0.38f;

        //=== THE GHOSTS ===

        //THE AURA: a third tube, fatter again than the keyline, drawn ADDITIVELY behind the letter so what shows
        //of it is a band of coloured light just outside the rim — which the glare pass then blows into the soft
        //coloured halo the owner saw in the verification captures and asked to have more of.
        //
        //IT IS A SEPARATE SHELL RATHER THAN A BRIGHTER LETTER, and that is the whole point of it. The halo can
        //only be fed by pushing something over the bright pass's 0.55 threshold, and pushing the LETTER over it
        //costs the letter its colour and its roundness both (see GLOW_REST above). Pushing a band OUTSIDE the
        //letter over it costs neither: the letters keep the light they were tuned to and the ghosts get as much
        //as they want. Width in cap heights, from the letter's own surface — so the band that shows is this less
        //OUTLINE_WIDTH, and the keyline still separates the letter from its own glow.
        //
        //⚠⚠ AND ITS CEILING IS GEOMETRY, NOT TASTE. It was 0.085, which put the shell's radius at 0.215 against
        //this alphabet's tightest bend of LetterShapes.MIN_BEND_RADIUS = 0.2016 — so the shell FOLDED THROUGH
        //ITSELF on the inside of that bend, and the fold showed as flat coloured patches filling the counters of
        //B, O, D and 3. The owner reported it as looking like a hole or a gap, which is exactly what an
        //inside-out surface looks like. LetterMesh now REFUSES a tube that fat, so this cannot come back
        //silently; the figure below is 85 % of the bend radius less the letter's own, which leaves the counters
        //of B a clear 0.16 of a cap height of daylight (their bars are 0.50 apart, less two shell radii).
        private const float AURA_WIDTH = 0.042f;

        //Its own linear luminance at the trough and the crest of the same beat, and both are well over the 0.55
        //the glare pass blooms at: the band itself is only a few pixels of a 900p frame, so what the eye reads
        //is almost entirely what the bloom pyramid makes of it, and a band that only just crossed the threshold
        //would smear into nothing. The swing is what makes the ghosts breathe with the word.
        //
        //THESE TWO ARE TIED TO AURA_WIDTH BY THEIR PRODUCT, and were doubled when the width was halved to clear
        //the fold above. What the bloom integrates is the LIGHT in the band, which is its width times its
        //radiance — so a band half as wide at twice the radiance makes the same halo, and the halo's SIZE was
        //never the band's anyway, it is the pyramid's. Their old pair (0.50 and 0.85 at a width of 0.085) is
        //the same product as this one, which is why the photographs either side of the fix match.
        //
        //⚠ THE CREST IS BOUNDED BY WHAT THE HALO DOES TO THE LETTERS, not by the halo itself, and this is the
        //third figure that lesson has moved. The bloom is a FULL-FRAME pass: a halo that swells lays its own
        //blurred light back over the letter it came from, that brightening climbs the ACES shoulder, and the
        //shoulder desaturates what it compresses — so the brighter the ghosts, the paler the word inside them.
        //At 1.75 the letters were flooded and their counters filled in; 1.05 kept the counters but still went
        //chalky at every crest. At 0.85 the beat reads as the word breathing between SOLID AND VIVID at the
        //trough and SOFT AND GLOWING at the crest, which is a better pulse than brightness alone would be —
        //but it is a ceiling found by photograph, and anything above it is paid for in the letters' colour.
        private const float AURA_REST = 1.01f, AURA_PEAK = 1.72f;

        //=== THE COLOUR ===

        //A FULL WHEEL ACROSS THE WORDMARK, which is what "rainbow" was asked for, and it TRAVELS - the hue at
        //a given letter walks on, so the word is never twice the same and the eye is caught by the change
        //rather than by the colour. One turn of the wheel every fourteen seconds: slow enough that a glance
        //reads a still image, fast enough that a second glance reads a different one.
        private const float HUE_FLOW = 0.07f;                         //turns a second

        //=== THE DANCE (#230) ===

        //THE KONAMI CODE'S ANSWER: every letter in turn hops, spins once round on the spot and swells a little,
        //its halo flaring as it goes, while the rainbow runs one extra turn through the word - then everything is
        //exactly where it was. Only ever started by Celebrate, which only the main menu's secret code calls.
        //
        //The hop starts travel through the word in READING order, the same order the hue and the wave ride
        //on, so the dance reads as one gesture running along the name rather than eleven letters jumping.
        private const float DANCE_RIPPLE = 1.1f;                      //seconds for the start to cross the word
        private const float HOP_TIME = 0.75f;                         //seconds one letter's hop takes

        //THE LIFT IS IN CAP HEIGHTS AND IS NOT SCALED BY THE LINE, deliberately: a badge letter scaled up with
        //its line would jump straight into the letters above it, where the gap between the two lines is only
        //LINE_GAP of the badge's height. At this figure the badge clears the line above and the top line stays
        //inside the frame's inset.
        private const float HOP_LIFT = 0.28f;
        private const float HOP_SWELL = 0.12f;                        //the size added at the top of a hop
        private const float HOP_FLARE = 0.6f;                         //the halo added at the top of a hop
        private const float DANCE_HUE_TURNS = 1f;                     //WHOLE turns, so the colours land back where they were

        private const float DANCE_SECONDS = DANCE_RIPPLE + HOP_TIME;

        //Saturation is held just off full and every hue is then lerped a sixth of the way to WHITE, which lifts
        //the blue side of the wheel off black: a fully saturated blue is a DARK colour (Rec. 709 gives it 0.07
        //against green's 0.72), and a near-black letter in a rainbow word reads as a hole in the word rather
        //than as a letter. It was a fifth of the way to white for one pass and photographed over the sea, the
        //brightest backdrop in the game, where the whole word came out PASTEL — chalky against a bright sky
        //rather than vivid over it. So the whitening is only as much as the dark side of the wheel needs, and
        //the contrast the word is read by comes mostly from the keyline instead, which is dark against a
        //bright scene whatever hue it happens to be playing.
        private const float SATURATION = 0.94f, WHITEN = 0.16f;

        //The material diffuse every letter mesh is built with. 0.8 rather than 1 because Draw's diffuseTint
        //path multiplies the tint by the material's own luminance and boosts by 1.25 to compensate for
        //"the brightest material being 0.8" - so at exactly 0.8 a tint passes through unchanged, and at 1 it
        //would come out a quarter too bright and clip the hue towards white.
        private static readonly Vector3 BODY_MATERIAL = Vector3.One * 0.8f;

        //THE KEYLINE'S MATERIAL IS BLACK, AND ITS COLOUR ARRIVES AS EMISSIVE INSTEAD. That is not a
        //flourish, it is the only way to get a STABLE colour onto this pass. The keyline is drawn with front
        //faces culled (see Draw), so every pixel of it has a normal pointing away from the lens - which says
        //nothing about where the three directional lights are, so a LIT rim would brighten and darken as the
        //menu's orbit carried the lights round behind it, and a rim that is meant to be one line of one colour
        //would breathe on its own. EmissiveTint is added flat, per pixel, ungoverned by any normal, so a rim
        //authored through it is exactly the colour it was asked for from every bearing and under every one of
        //every dome. The diffuse is therefore held at black and the specular stated small (rather than
        //left zero, which falls back to the renderer's white default) so nothing else can reach it - and the
        //sky reflection is turned off entirely, for the reason in GlyphIndex.
        private static readonly Vector3 OUTLINE_MATERIAL = new(0.008f, 0.008f, 0.010f);

        //=== THE LOGO (#929; every tier since #981) ===

        //The owner on the wordmark at High and Ultra: "not detailed and sharp enough, and it does not match the PNG
        //logo"; and later, of the rainbow left below them, "so that we do not have two different logos". So on every
        //tier the title is the logo of Images/logo in three dimensions: the logo's own colour on each letter (PNG_LETTERS), a dark
        //violet keyline round every letter (FINE_KEYLINE_WIDTH) and a soft violet veil behind the block (VEIL_*), the last word sitting
        //on a violet disc (the DISC_* figures), the lines centred over one another as the logo stacks them, and the
        //letters shaded by a studio light of their own (Wordmark.fx) - a crisp white streak along every stroke and the
        //colour running deep into the shade - instead of the scene's rig. Its colours are written as the picture
        //itself and the resolve lays them over the frame without the curve, the grain or the lens's colour fringe
        //(PostProcessPipeline.DisplayReferredLayer), which is most of "sharp": at the frame's corner the fringe
        //alone split a letter's edge into red and blue about two pixels either way at 4K, and the grain is strongest
        //in exactly the mid-tones a saturated letter sits in. The Potato path, which never has this effect, draws the logo's
        //composition through the instanced one (Draw).

        //THE LOGO'S LETTERS ARE BALLOONS (#1323): each one skin over its strokes (BalloonSkin), a shallow valley where two
        //strokes meet rather than the crease two swept tubes cut, as the logo's Blender scene builds them. The figures
        //below are that scene's (Tools/logo-blender/build_logo.py), in cap heights: half the stroke weight (TUBE_RADIUS
        //there) and the gap left between two letters' ink; the kerning comes with the alphabet (LetterShapes.Kern). A skin
        //is a distance field's surface and cannot fold, so unlike the tubes it had no ceiling on the weight but the
        //counters: at this weight the B's keep about 0.05 of a cap height of daylight inside their keylines, which the rim
        //(FINE_RIM_WIDTH, #1383) fills dark.
        private const float FINE_TUBE_RADIUS = 0.17f;
        private const float FINE_DAYLIGHT = 0.04f;

        //The gap between two lines' ink (LINE_GAP there), so the lines stand as far apart as the scene stacks them
        private const float FINE_LINE_GAP = 0.26f;

        //The grid a skin is drawn on, in cap heights: its facets' size, not its smoothness, which is the field's gradient
        //at any spacing. A letter at 0.025 is about 6000 vertices and stands 150 to 250 px tall in the menu at 4K, so a
        //facet is 4 to 6 px and its silhouette departs from the true curve by a fiftieth of a pixel. The rims are flat and
        //only their outlines show (POTATO_CELL is the Potato path's letters, which are lit by the scene's coarser rig).
        private const float FINE_CELL = 0.025f;
        private const float SHELL_CELL = 0.04f;
        private const float POTATO_CELL = 0.035f;

        //THE KEYLINE, from the letter's surface, in cap heights: the thin dark line hugging every letter (KEYLINE_WIDTH in the
        //Blender scene), drawn after the letters, so where two letters overlap on screen the nearer one's keyline is the line
        //between them, as in the 2D logo. The scene's thin violet contour round the words and its glow outside that are NOT
        //drawn here since #1376 (the owner: remove the glow and the thin offset outline, and put a soft centred violet
        //backdrop behind the logo instead, so the logo stands out better): the veil below stands in their place.
        private const float FINE_KEYLINE_WIDTH = 0.030f;

        //THE RIM, from the letter's surface: the dark band round the words, AS THICK ON SCREEN AS THE BADGE'S RIM (#1383, the
        //owner: the violet rims round BUBBLE SHOOTER should be about as thick as round the 3D). The Blender scene and the
        //startup's 2D logo have only the keyline; the menu differs from them on the owner's note. It is drawn BEFORE the
        //letters, which cover it (DrawFine says why), and in the keyline's colour, so the two read as one band.
        private const float FINE_RIM_WIDTH = BADGE_RIM_WIDTH * FINE_BADGE_SCALE;

        //THE VEIL BEHIND THE LOGO (#1376, its shape #1433): a soft light violet laid over the frame behind the letters, so the
        //logo stands on a backdrop of its own. It is the logo's own outline blurred, strongest at the block's middle
        //(VeilShape says why it is not an ellipse), baked once into a texture over the block's space and laid where the block
        //stands on the frame, so it follows the block's sway, its breath and its step aside at any aspect, and ends close
        //round the letters: beside the logo the scene keeps its own contrast. Its colour is
        //written as the picture itself, display-linear (as the letters' are): mixed into the MAPPED frame by the resolve on
        //the desktop (PostProcessPipeline.TitleVeil), and blended straight into the back buffer on the Potato path, whose
        //colours are already the picture there. In display terms rather than as light because a share of light mixed into a
        //bright sky is lost in the curve's shoulder: over the meadow, where the logo most needs the backdrop, a veil of light
        //would barely show. VEIL_STRENGTH is the share of the frame it replaces where it is strongest. It grows in with the
        //title's arrival and does NOT fall when the title steps aside: a small logo needs its backdrop as a large one does.
        //What limits it is the scene seen through it: a quarter of the frame is left at the middle, and all of the light in
        //front of it, the sun's shafts and the bloom, which the resolve lays over the veil as over the letters.
        private static readonly Vector3 VEIL_COLOUR = new(190f / 255f, 150f / 255f, 255f / 255f);
        private const float VEIL_STRENGTH = 0.75f;

        //The badge's letters: flatter than round, as the scene's (BADGE_FLATNESS), with one thick dark rim instead of the
        //keyline (BADGE_RIM_WIDTH, from their surface, in their own units).
        private const float BADGE_FLATNESS = 0.70f;
        private const float BADGE_RIM_WIDTH = 0.085f;

        //The scene's colours (sRGB): the keyline's dark violet, and the dark rim round the badge's letters and its disc
        private static readonly Vector3 FINE_KEYLINE_COLOUR = new(45f / 255f, 5f / 255f, 85f / 255f);
        private static readonly Vector3 BADGE_RIM_COLOUR = new(50f / 255f, 0f, 100f / 255f);

        //EVERY LETTER'S OWN COLOUR, IN READING ORDER, off the PNG logo (the median of each letter's lit pixels, sRGB):
        //each line its own sweep of the wheel, BUBBLE magenta to green and SHOOTER red to violet, and the badge's 3
        //orange and its D cyan. Used when the title has exactly this many drawable letters, which "Bubble Shooter 3D"
        //does; any other title falls back to the rainbow ramp (Hue).
        private static readonly Vector3[] PNG_LETTERS =
        {
            new(251f / 255f, 58f / 255f, 194f / 255f),   //B
            new(253f / 255f, 102f / 255f, 65f / 255f),   //U
            new(252f / 255f, 105f / 255f, 20f / 255f),   //B
            new(255f / 255f, 217f / 255f, 41f / 255f),   //B
            new(159f / 255f, 252f / 255f, 77f / 255f),   //L
            new(59f / 255f, 228f / 255f, 73f / 255f),    //E
            new(243f / 255f, 45f / 255f, 96f / 255f),    //S
            new(253f / 255f, 115f / 255f, 34f / 255f),   //H
            new(255f / 255f, 195f / 255f, 50f / 255f),   //O
            new(189f / 255f, 237f / 255f, 62f / 255f),   //O
            new(31f / 255f, 219f / 255f, 186f / 255f),   //T
            new(0f, 198f / 255f, 255f / 255f),           //E
            new(139f / 255f, 61f / 255f, 255f / 255f),   //R
            new(254f / 255f, 166f / 255f, 57f / 255f),   //3
            new(98f / 255f, 228f / 255f, 254f / 255f),   //D
        };

        //THE DISC, the logo's badge: its two ends of a gradient, magenta-violet at the upper left and blue-violet at
        //the lower right, as the logo shades it (sRGB, sampled).
        private static readonly Vector3 DISC_COLOUR_A = new(215f / 255f, 45f / 255f, 255f / 255f);
        private static readonly Vector3 DISC_COLOUR_B = new(105f / 255f, 50f / 255f, 255f / 255f);
        //The Potato path's disc (#981): how much of its colour it emits, the scene's light not reaching its face
        private const float POTATO_DISC_GLOW = 0.45f;

        //The badge's letters on the disc, as a share of a cap height. Smaller than BADGE_SCALE's blown-up 3D,
        //because the disc is what is big now: at this figure it comes out a little over two cap heights across,
        //against the logo's 1.33 - the owner picked the big badge, so it stays the bolder of the two.
        private const float FINE_BADGE_SCALE = 0.95f;

        //The badge's own gap between its letters' ink: the logo's 3 and D touch at their thick dark rims, and this lets
        //the two (BADGE_RIM_WIDTH each) overlap into one.
        //
        //⚠ THAT OVERLAP HOLDS ONLY WHILE THE TWO STAND STILL AGAINST EACH OTHER, SO THE BADGE MOVES AS ONE PIECE (#1376).
        //While every letter turned about its own centre on its own phase of the wave, the 3's right edge and the D's left
        //edge moved in depth against each other, and twice in each wave the D's body came through the 3's rim (captured on
        //the meadow: the dark band between them gone, the cyan of the D showing through it). The badge's letters now ride
        //the disc's phase of the wave together and turn together about the badge's middle (LetterWorld, _badgeYaw), by an
        //angle that carries the pair's outer edges no further in depth than one letter's own turn carried its edges, so
        //BADGE_LIFT and the fit's reach hold as they were.
        private const float FINE_BADGE_DAYLIGHT = 0.05f;

        //The disc's radius over the half-diagonal of the badge's ink, its half-thickness (the rounded rim is a half
        //round of this radius) and its dark rim's width, in cap heights: AS WIDE AS THE LETTERS' RIMS (#1383, the owner,
        //once the words had theirs: "let's make an equally wide rim round the coin behind 3D too"), so the badge and the
        //words are drawn in one dark band. The disc's top rises DISC_OVERLAP into the line above at the rim's outer edge,
        //so a wider rim sets the disc lower by the difference rather than further into SHOOTER.
        private const float DISC_MARGIN = 1.10f;
        private const float DISC_HALF_THICKNESS = 0.10f;
        private const float DISC_RIM = FINE_RIM_WIDTH;
        private const int DISC_SEGMENTS = 128;

        //How far the disc rises into the line above it (the logo's badge tucks up behind the middle of SHOOTER), and
        //how far behind the letters' plane its face stands, so the letters above stay in front of it: the last must
        //clear the far half of a line's rim (FINE_TUBE_RADIUS + FINE_RIM_WIDTH), which is what draws it, and its turn
        //(LETTER_YAW), so it is that reach and DISC_CLEARANCE beyond it, and a rim made thicker carries the disc back with it
        //(#1383) rather than sinking into its face.
        private const float DISC_OVERLAP = 0.22f;
        private const float DISC_CLEARANCE = 0.10f;
        private const float DISC_BEHIND = FINE_TUBE_RADIUS + FINE_RIM_WIDTH + DISC_CLEARANCE;

        //How far in front of the disc's face the badge's letters stand, per unit of their scale: their outermost
        //rim's radius, their own turn and a little air. Any nearer and the rims' far halves, which are what draws
        //them, would sink behind the disc's face and the badge letters would lose their outline.
        private const float BADGE_LIFT = 0.24f;

        private readonly GraphicsDevice _device;

        //One mesh and one renderer per DISTINCT letter for each of its shells (the rainbow's body, keyline and aura; the
        //logo's own skins are LogoGlyph's). A letter that appears three times (B, in this title) is one mesh drawn three
        //times, and the two O's of "SHOOTER" likewise - which is why the meshes are keyed by character rather than by slot.
        private readonly Dictionary<char, int> _glyphIndex = new();
        private readonly List<LetterMesh> _bodyMeshes = new();
        private readonly List<LetterMesh> _outlineMeshes = new();
        private readonly List<LetterMesh> _auraMeshes = new();
        private readonly List<InstancedModelRenderer> _bodyRenderers = new();
        private readonly List<InstancedModelRenderer> _outlineRenderers = new();
        private readonly List<InstancedModelRenderer> _auraRenderers = new();

        //Every letter of the title that is actually drawn, in reading order. Spaces are not letters: they move
        //the pen and that is all they do.
        private readonly Letter[] _letters;

        //THE COMPOSITION, solved once at construction: one word to a line, right-aligned into the corner, the
        //last word blown up into a badge. Where every letter sits in it, and the size of the whole block in cap
        //heights — the SWEPT box rather than the resting ink: the width is the widest line's ink, the height
        //the whole stack's ink plus the reach of the wave that carries every letter above and below its line,
        //so a letter at the top of the wave is inside the box, which is what makes the fit and the anchor honest.
        private readonly Placement[] _placements;
        private readonly float _blockWidth, _blockHeight;

        //THE KEYLINE PASS IS ONE DRAW A LETTER, like the body pass, and it was eleven INSTANCED draws until
        //the rim took a colour of its own: a colour is a per-DRAW uniform here, so the moment every letter's
        //rim differs there is nothing left to batch. Fifteen draws rather than eleven, on a pass whose whole
        //cost measured under this machine's noise.

        //The one instance the body pass hands over per letter: a body draw is one letter, because its colour
        //is a per-DRAW uniform (InstancedModelRenderer.Draw's diffuseTint) and every letter's is different.
        private readonly ModelInstance[] _oneInstance = new ModelInstance[1];

        //Every letter's world matrix, solved ONCE a frame and read by both passes. The keyline has to sit on
        //exactly the matrix its letter sits on: re-deriving it for the second pass would leave the ring
        //thicker on one side by however much the two computations differ.
        private readonly Matrix[] _letterWorld;

        private readonly BasicEffectParams _bodyParams, _outlineParams, _auraParams;

        //The largest single letter's own span in cap heights, badge scale included: the letter that reaches
        //furthest towards the lens when the per-letter turn is at its extreme.
        private readonly float _widestLetter;

        //How far the composition is held off the frame's edges, as a fraction of the frame's HEIGHT — one
        //figure for both edges. Handed in rather than read off the menu, so this class carries no knowledge of
        //Myra's design units; see the call site for the derivation.
        private readonly float _insetFraction;

        //When the dance last started, on the wall clock Draw is handed; far in the past until it first does.
        private float _dancedAt = float.NegativeInfinity;

        //THE LOGO BUILD (#929), null on the Potato path, which has no such effect: the effect, its three
        //techniques and the uniforms set per draw, cached at load.
        private readonly Effect _fineEffect;
        private readonly EffectPass _fineBodyPass, _fineDiscPass, _fineFlatPass;
        private readonly EffectParameter _fineWorldViewParam, _fineProjectionParam, _fineAlbedoParam;

        //THE LOGO'S LETTERS (#1323): one set of balloon skins for every distinct letter, keyed by the character and by
        //whether it stands on the badge (flatter, with its thick rim), and every drawn letter's index into it. Built on
        //both paths: the logo build draws them through its effect, the Potato path through the instanced one
        private readonly List<LogoGlyph> _logoGlyphs = new();
        private readonly int[] _logoGlyph;

        //The disc with its rim
        private readonly LatheMesh _disc, _discRim;
        private readonly float _discRadius;

        //The Potato path's disc and its rim (#981), through the instanced effect; null where the logo build draws them
        private readonly InstancedModelRenderer _potatoDisc, _potatoDiscRim;

        //The logo's composition and every letter's colour in it (sRGB), and whether it stands on the disc
        private readonly Placement[] _finePlacements;
        private readonly float _fineBlockWidth, _fineBlockHeight, _fineWidestLetter;
        private readonly Placement _discPlacement;
        private readonly float _discPhase;
        private readonly float _discParallaxDepth;
        private readonly Vector3[] _fineColours;
        private readonly bool[] _onBadge;

        //THE BADGE AS ONE PIECE (#1376, see FINE_BADGE_DAYLIGHT): the X its letters turn about (the badge's middle, the
        //disc's), and the angle they turn by together, solved at construction so the pair's outer edges move in depth no
        //further than one letter's own LETTER_YAW moved its edges
        private readonly float _badgeAxis, _badgeYaw;

        //The veil's shape (VeilShape, #1433) as a texture, null where no logo is drawn, and half of what its square covers of
        //block space; and the batch that lays it into the back buffer on the Potato path, which holds the picture there (null
        //where the resolve lays it, the logo build)
        private readonly Texture2D _veil;
        private readonly Vector2 _veilHalfSquare;
        private readonly SpriteBatch _potatoVeilBatch;

        /// <summary>
        /// The veil the last <see cref="Draw"/> of the logo build asks the resolve to lay behind the letters (#1376): one light
        /// violet in the logo's own blurred outline (<see cref="VeilShape"/>), placed in the frame's own uv, with the strength
        /// it has this frame. The host hands it on with
        /// the display-referred layer (<c>BS3DGame.MarkDisplayReferredLayer</c>), and reads it only after a <see cref="Draw"/> that
        /// returned true; zero strength after a draw of the rainbow or of the Potato path.
        /// </summary>
        public ScreenVeil Veil { get; private set; }

        /// <summary>
        /// Every renderer the wordmark owns, for the host's sky-lighting enrolment.
        /// <para>
        /// The letters are <b>lit by the scene like everything else in it</b>, which is not the choice
        /// <see cref="TrophyPodium"/> made and is worth stating. A cup is presented for a few seconds and
        /// wants one controlled finish; a wordmark stands over every backdrop under every
        /// domes for as long as the game is not being played, and enrolment is what makes it come out right
        /// on both ends of that range — over the sea at noon the rig is bright and so are the letters, over
        /// space and the Moon the background is black and dim letters read perfectly against it. The glow and
        /// the keyline are the two things that do <i>not</i> follow the dome, and between them they are what
        /// stops a dark dome from taking the word away.
        /// </para>
        /// </summary>
        public IEnumerable<InstancedModelRenderer> Renderers
        {
            get
            {
                foreach (InstancedModelRenderer renderer in _bodyRenderers) yield return renderer;
                foreach (InstancedModelRenderer renderer in _outlineRenderers) yield return renderer;
                foreach (InstancedModelRenderer renderer in _auraRenderers) yield return renderer;
                foreach (LogoGlyph glyph in _logoGlyphs)
                {
                    if (glyph.PotatoBody != null) yield return glyph.PotatoBody;
                    if (glyph.PotatoKeyline != null) yield return glyph.PotatoKeyline;
                    if (glyph.PotatoRim != null) yield return glyph.PotatoRim;
                }
                if (_potatoDisc != null) yield return _potatoDisc;
                if (_potatoDiscRim != null) yield return _potatoDiscRim;
            }
        }

        /// <summary>
        /// One distinct letter of the logo as balloon skins (#1323): its body, its keyline and its rim (#1383). A badge
        /// letter's <see cref="Keyline"/> is its thick dark rim and it has no <see cref="Rim"/>. On the Potato path the
        /// renderers draw them.
        /// </summary>
        private sealed class LogoGlyph : IDisposable
        {
            public char Character;
            public bool OnBadge;
            public BalloonLetterMesh Body, Keyline, Rim;
            public InstancedModelRenderer PotatoBody, PotatoKeyline, PotatoRim;

            public void Dispose()
            {
                PotatoBody?.Dispose();
                PotatoKeyline?.Dispose();
                PotatoRim?.Dispose();
                Body?.Dispose();
                Keyline?.Dispose();
                Rim?.Dispose();
            }
        }

        /// <summary>
        /// One drawn letter, and what rides on reading order rather than on where it sits — so the hue and the
        /// wave travel through the whole word, not through each line on its own.
        /// </summary>
        private readonly struct Letter
        {
            public readonly int Glyph;      //index into the mesh/renderer lists
            public readonly float Advance;  //the glyph's own advance, kept so the draw can centre it
            public readonly float Phase;    //0..1 along the whole wordmark in reading order

            public Letter(int glyph, float advance, float phase)
            {
                Glyph = glyph;
                Advance = advance;
                Phase = phase;
            }
        }

        /// <summary>
        /// Where one letter sits in the composition, in cap heights, measured from the block's <b>centre</b> —
        /// which is what the block turns about.
        /// </summary>
        private readonly struct Placement
        {
            public readonly float X, Y;      //the letter's own centre
            public readonly float Scale;     //its line's scale (1, or BADGE_SCALE on the badge line)
            public readonly float Across;    //-1..+1 across the block's WIDTH: the depth bow
            public readonly float Lift;      //cap heights towards the lens on top of the bow (the logo's badge)

            public Placement(float x, float y, float scale, float across, float lift = 0f)
            {
                X = x;
                Y = y;
                Scale = scale;
                Across = across;
                Lift = lift;
            }
        }

        /// <param name="title">
        /// The game's name. Split on spaces into one word a line, so the composition follows the string rather
        /// than a hardcoded layout: if the title ever gains or loses a word, the stack does too, and the last
        /// word is the badge whatever it is. Set in capitals whatever case it is written in — a wordmark is
        /// louder in caps, and it is the only case this alphabet draws.
        /// </param>
        /// <param name="ambientIntensity">
        /// The scene's flat ambient fill, the figure the rest of the setting is drawn with. Handed in rather
        /// than assumed, so the letters sit in the same light as the island turning behind them.
        /// </param>
        /// <param name="insetFraction">
        /// How far the block is held off the frame's top and right edges, as a fraction of the frame's
        /// <b>height</b> — one figure for both, which is the front end's own rule for its two corners.
        /// </param>
        /// <param name="fineEffect">
        /// <c>Shaders/Wordmark</c>, for the logo build (#929), which every tier draws since #981; null where it does not
        /// exist (the Potato path), and then the logo's composition is drawn through the instanced effect instead.
        /// </param>
        public TitleWordmark(GraphicsDevice device, Effect instancingEffect, string title,
            float ambientIntensity, float insetFraction, Effect fineEffect = null)
        {
            _device = device;
            _insetFraction = insetFraction;
            _fineEffect = fineEffect;

            string[] words = (title ?? string.Empty).ToUpperInvariant()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            //Anything this alphabet cannot set is dropped rather than throwing, in the manner of the level
            //loader and the shot schedule: a wordmark is not a typesetter, and a title that gained a comma
            //should lose the comma, not the front end.
            for (int w = 0; w < words.Length; w++) words[w] = Drawable(words[w]);

            float tracking = 2f * TUBE_RADIUS + DAYLIGHT;

            //=== The letters, in reading order, once. The hue and the wave ride on this order alone. ===
            int totalLetters = 0;
            foreach (string word in words) totalLetters += word.Length;

            List<Letter> letters = new();
            foreach (string word in words)
                foreach (char c in word)
                    letters.Add(new Letter(
                        GlyphIndex(device, instancingEffect, c), LetterShapes.Advance(c),
                        totalLetters > 1 ? letters.Count / (float)totalLetters : 0f));

            _letters = letters.ToArray();
            _letterWorld = new Matrix[_letters.Length];

            //=== And where they sit ===
            Place(words, tracking, out _placements, out _blockWidth, out _blockHeight);

            for (int i = 0; i < _letters.Length; i++)
                _widestLetter = MathF.Max(_widestLetter, _letters[i].Advance * _placements[i].Scale);

            Vector3 ambient = Vector3.One * ambientIntensity;

            //THE LETTERS' FINISH. A hard, glossy dielectric — a blown plastic or a boiled sweet, which is what
            //a bubble shooter's own name should be made of. Metalness stays at zero: a metal's colour IS its
            //reflectance, so a metal letter would mirror the sky rather than show its hue, and the hue is the
            //whole point here. The highlight is white and TIGHT (a high power), because a tight highlight on a
            //round surface is a streak rather than a wash, and a streak running down a tube is the single
            //strongest cue that the letter is round.
            _bodyParams = new BasicEffectParams(ambient, new Vector3(1f, 1f, 1f), 120f, Vector3.Zero);

            //And the keyline's, which wants no highlight at all: a specular glint on the dark ring would read
            //as a crack in the letter.
            _outlineParams = new BasicEffectParams(ambient, new Vector3(0.02f, 0.02f, 0.02f), 8f, Vector3.Zero);

            //The aura's, which wants no LIGHT at all: no ambient either, unlike the two above. It is a band of
            //emitted colour and nothing else, and every term the scene could add to it would be light the
            //frame adds twice.
            _auraParams = new BasicEffectParams(Vector3.Zero, new Vector3(0.001f, 0.001f, 0.001f), 4f, Vector3.Zero);

            //=== The logo's composition (#929), on every path since #981 ===
            PlaceFine(words, 2f * FINE_TUBE_RADIUS + FINE_DAYLIGHT, out _finePlacements, out _fineBlockWidth,
                out _fineBlockHeight, out _discPlacement, out _discRadius);

            for (int i = 0; i < _letters.Length; i++)
                _fineWidestLetter = MathF.Max(_fineWidestLetter, _letters[i].Advance * _finePlacements[i].Scale);

            //Which letters stand on the disc: the last line's, when there is more than one
            _onBadge = new bool[_letters.Length];
            int badgeLetters = words.Length > 1 ? words[^1].Length : 0;
            float phaseSum = 0f;
            for (int i = _letters.Length - badgeLetters; i < _letters.Length; i++)
            {
                _onBadge[i] = true;
                phaseSum += _letters[i].Phase;
            }

            _discPhase = badgeLetters > 0 ? phaseSum / badgeLetters : 0f;

            //The badge as one piece (#1376): its letters turn about its middle, by the angle that carries the pair's outermost
            //edge as far in depth as LETTER_YAW carries the widest of them about its own centre
            _badgeAxis = _discPlacement.X;
            float pairReach = 0f, letterReach = 0f;
            for (int i = _letters.Length - badgeLetters; i < _letters.Length; i++)
            {
                float half = 0.5f * _letters[i].Advance * _finePlacements[i].Scale;
                letterReach = MathF.Max(letterReach, half);
                pairReach = MathF.Max(pairReach, MathF.Abs(_finePlacements[i].X - _badgeAxis) + half);
            }

            _badgeYaw = pairReach > 0f ? MathF.Asin(MathF.Sin(LETTER_YAW) * letterReach / pairReach) : LETTER_YAW;

            //How far in front of the disc's middle the badge's letters stand, on average, for the parallax DrawFine takes out
            float depthSum = 0f;
            for (int i = _letters.Length - badgeLetters; i < _letters.Length; i++)
                depthSum += BOW_DEPTH * (1f - _finePlacements[i].Across * _finePlacements[i].Across) + _finePlacements[i].Lift;
            _discParallaxDepth = badgeLetters > 0 ? depthSum / badgeLetters
                - (BOW_DEPTH * (1f - _discPlacement.Across * _discPlacement.Across) + _discPlacement.Lift - DISC_HALF_THICKNESS) : 0f;

            //The logo's own colour on each letter; the ramp where the title is not the logo's
            _fineColours = new Vector3[_letters.Length];
            for (int i = 0; i < _letters.Length; i++)
                _fineColours[i] = _letters.Length == PNG_LETTERS.Length ? PNG_LETTERS[i] : Hue(_letters[i].Phase);

            if (badgeLetters > 0)
            {
                _disc = new LatheMesh(device, DiscProfile(_discRadius, DISC_HALF_THICKNESS), DISC_SEGMENTS);
                _discRim = new LatheMesh(device, DiscProfile(_discRadius + DISC_RIM, DISC_HALF_THICKNESS + DISC_RIM),
                    DISC_SEGMENTS);
            }

            //=== The logo's letters as balloon skins (#1323), on both paths ===
            bool potato = _fineEffect == null;
            _logoGlyph = BuildLogoGlyphs(device, instancingEffect, potato);

            //=== The Potato path (#981): no Wordmark effect, so the logo's composition through the instanced one - the
            //balloons in the picture's colours, the keyline round each, and the disc lit as everything in the scene is, its
            //rim drawn by its far surface as the keylines are; and the veil behind them (#1376) laid into the back buffer ===
            if (potato)
            {
                if (_disc != null)
                {
                    _potatoDisc = new InstancedModelRenderer(device, _disc, BODY_MATERIAL, instancingEffect)
                    {
                        SpecularAmbientStrength = 0.55f,
                        LinearLightRig = true
                    };
                    _potatoDiscRim = new InstancedModelRenderer(device, _discRim, OUTLINE_MATERIAL, instancingEffect)
                    {
                        SpecularAmbientStrength = 0f,
                        LinearLightRig = true
                    };
                }

                if (_letters.Length == PNG_LETTERS.Length)
                {
                    _veil = VeilTexture(device, words, sprite: true, out _veilHalfSquare);
                    _potatoVeilBatch = new SpriteBatch(device);
                }

                return;
            }

            //=== The logo build (#929): the effect's passes and the disc's gradient ===

            if (_letters.Length == PNG_LETTERS.Length) _veil = VeilTexture(device, words, sprite: false, out _veilHalfSquare);

            _fineBodyPass = _fineEffect.Techniques["Body"].Passes[0];
            _fineDiscPass = _fineEffect.Techniques["Disc"].Passes[0];
            _fineFlatPass = _fineEffect.Techniques["Flat"].Passes[0];
            _fineWorldViewParam = _fineEffect.Parameters["WorldView"];
            _fineProjectionParam = _fineEffect.Parameters["Projection"];
            _fineAlbedoParam = _fineEffect.Parameters["Albedo"];

            if (_disc != null)
            {
                //The gradient runs from the disc's upper left to its lower right. The lathe stands about its own Y and is
                //turned a quarter about X to face the lens (DrawFine), which takes its +Z to the block's -Y, so the
                //block's down-and-right is the lathe's +X +Z; over the diameter, so the dot runs -0.5..+0.5.
                _fineEffect.Parameters["GradientAxis"].SetValue(
                    new Vector2(1f, 1f) / (MathF.Sqrt(2f) * 2f * _discRadius));
                _fineEffect.Parameters["AlbedoB"].SetValue(ColorSpace.SrgbToLinear(DISC_COLOUR_B));
            }
        }

        /// <summary>
        /// Every distinct letter of the logo as balloon skins (#1323), and every drawn letter's index into them. The skins are
        /// built at once on the thread pool (<see cref="BalloonSkin"/> is pure), the GPU buffers here (docs/game-shell/title-wordmark.md).
        /// A word letter gets its body, its keyline and its rim, a badge letter its flatter body and its thick rim. On the
        /// Potato path coarser bodies and the renderers it draws them with.
        /// </summary>
        private int[] BuildLogoGlyphs(GraphicsDevice device, Effect instancingEffect, bool potato)
        {
            int[] index = new int[_letters.Length];
            Dictionary<(char, bool), int> keys = new();

            for (int i = 0; i < _letters.Length; i++)
            {
                (char, bool) key = (_bodyMeshes[_letters[i].Glyph].Character, _onBadge[i]);
                if (!keys.TryGetValue(key, out int at))
                {
                    at = _logoGlyphs.Count;
                    keys[key] = at;
                    _logoGlyphs.Add(new LogoGlyph { Character = key.Item1, OnBadge = key.Item2 });
                }

                index[i] = at;
            }

            //What each glyph is built of: which skin it is (0 the body, 1 the keyline, 2 the rim), its reach from the skeleton,
            //its flatness, its grid and whether it is lit (pulled onto the surface, with the field's normals)
            const float r = FINE_TUBE_RADIUS;
            List<(int Glyph, int Skin, float Radius, float Flatness, float Cell, bool Lit)> jobs = new();

            for (int g = 0; g < _logoGlyphs.Count; g++)
            {
                float flatness = _logoGlyphs[g].OnBadge ? BADGE_FLATNESS : 1f;
                jobs.Add((g, 0, r, flatness, potato ? POTATO_CELL : FINE_CELL, true));

                if (_logoGlyphs[g].OnBadge) jobs.Add((g, 1, r + BADGE_RIM_WIDTH, flatness, SHELL_CELL, false));
                else
                {
                    jobs.Add((g, 1, r + FINE_KEYLINE_WIDTH, 1f, SHELL_CELL, false));
                    jobs.Add((g, 2, r + FINE_RIM_WIDTH, 1f, SHELL_CELL, false));
                }
            }

            BalloonSkin[] skins = new BalloonSkin[jobs.Count];
            System.Threading.Tasks.Parallel.For(0, jobs.Count, n =>
            {
                var job = jobs[n];
                skins[n] = BalloonSkin.Build(_logoGlyphs[job.Glyph].Character, job.Radius, job.Flatness, job.Cell,
                    refine: job.Lit);
            });

            for (int n = 0; n < jobs.Count; n++)
            {
                LogoGlyph glyph = _logoGlyphs[jobs[n].Glyph];
                BalloonLetterMesh mesh = new(device, skins[n]);

                if (jobs[n].Skin == 1) glyph.Keyline = mesh;
                else if (jobs[n].Skin == 2) glyph.Rim = mesh;
                else glyph.Body = mesh;
            }

            if (!potato) return index;

            foreach (LogoGlyph glyph in _logoGlyphs)
            {
                glyph.PotatoBody = new InstancedModelRenderer(device, glyph.Body, BODY_MATERIAL, instancingEffect)
                {
                    SpecularAmbientStrength = 0.55f,
                    LinearLightRig = true
                };

                //The rims' colours arrive as EmissiveTint, for the reason on OUTLINE_MATERIAL
                glyph.PotatoKeyline = new InstancedModelRenderer(device, glyph.Keyline, OUTLINE_MATERIAL, instancingEffect)
                {
                    SpecularAmbientStrength = 0f,
                    LinearLightRig = true
                };

                if (glyph.Rim != null)
                    glyph.PotatoRim = new InstancedModelRenderer(device, glyph.Rim, OUTLINE_MATERIAL, instancingEffect)
                    {
                        SpecularAmbientStrength = 0f,
                        LinearLightRig = true
                    };
            }

            return index;
        }

        /// <summary>
        /// The veil's shape (<see cref="VeilShape"/>, #1433) of this logo as a texture: the lines' ink, rims included, and the
        /// badge's disc with its own. For the Potato path's <paramref name="sprite"/> it is white with the weight as its alpha.
        /// For the resolve it holds the weight's SQUARE ROOT, which the shader squares: the mix is made in linear light there,
        /// where one step of 8 bits in the weight itself is ten codes of blue over a black cave, and the veil's faint end would
        /// be ruled in bands.
        /// </summary>
        private Texture2D VeilTexture(GraphicsDevice device, string[] words, bool sprite, out Vector2 halfSquare)
        {
            int count = _discRadius > 0f ? words.Length - 1 : words.Length;
            Vector4[] lines = new Vector4[count];
            for (int l = 0, letter = 0; l < count; letter += words[l].Length, l++)
            {
                float halfWidth = 0.5f * LetterShapes.WordWidth(words[l], 2f * FINE_TUBE_RADIUS + FINE_DAYLIGHT)
                    + FINE_TUBE_RADIUS + FINE_RIM_WIDTH;
                float halfHeight = 0.5f * LetterShapes.CAP_HEIGHT + FINE_TUBE_RADIUS + FINE_RIM_WIDTH;
                float middle = _finePlacements[letter].Y;
                lines[l] = new Vector4(-halfWidth, middle - halfHeight, halfWidth, middle + halfHeight);
            }

            float[] weights = VeilShape.Weights(lines,
                new Vector3(_discPlacement.X, _discPlacement.Y, _discRadius > 0f ? _discRadius + DISC_RIM : 0f),
                new Vector2(_fineBlockWidth, _fineBlockHeight) * 0.5f, out halfSquare);

            Color[] texels = new Color[weights.Length];
            for (int i = 0; i < texels.Length; i++)
                texels[i] = sprite ? new Color(1f, 1f, 1f, weights[i]) : new Color(new Vector4(MathF.Sqrt(weights[i])));

            Texture2D texture = new(device, VeilShape.SIZE, VeilShape.SIZE);
            texture.SetData(texels);

            return texture;
        }

        /// <summary>
        /// The badge's disc as a lathe profile about Y: from the axis out along the face, round a half-round rim of the
        /// disc's own half-thickness, and back in along the back - the order <see cref="LatheMesh"/> reads as facing
        /// outwards.
        /// </summary>
        private static LathePoint[] DiscProfile(float radius, float halfThickness)
        {
            const int RIM_STEPS = 16;

            LathePoint[] profile = new LathePoint[RIM_STEPS + 3];
            profile[0] = new LathePoint(0f, halfThickness);

            for (int k = 0; k <= RIM_STEPS; k++)
            {
                float angle = MathHelper.PiOver2 - MathHelper.Pi * k / RIM_STEPS;
                profile[k + 1] = new LathePoint(radius - halfThickness + halfThickness * MathF.Cos(angle),
                    halfThickness * MathF.Sin(angle));
            }

            profile[RIM_STEPS + 2] = new LathePoint(0f, -halfThickness);

            return profile;
        }

        /// <summary>
        /// The logo's composition (#929): one word to a line as <see cref="Place"/> lays it, but every line CENTRED over
        /// the next as the PNG stacks them, and the last word set at <see cref="FINE_BADGE_SCALE"/> on a disc that rises
        /// <see cref="DISC_OVERLAP"/> into the line above. Hands back the letters' placements, the block's size, and the
        /// disc's centre (as a placement: its X, Y, the badge's scale for the wave, its bow and its lift) and radius.
        /// </summary>
        private static void PlaceFine(string[] lines, float tracking, out Placement[] placements, out float width,
            out float height, out Placement disc, out float discRadius)
        {
            int badge = lines.Length > 1 ? lines.Length - 1 : -1;
            float badgeTracking = 2f * FINE_TUBE_RADIUS + FINE_BADGE_DAYLIGHT;

            float widest = 0f;
            discRadius = 0f;

            for (int l = 0; l < lines.Length; l++)
            {
                if (l == badge)
                {
                    float inkWidth = (LetterShapes.WordWidth(lines[l], badgeTracking) + 2f * FINE_TUBE_RADIUS) * FINE_BADGE_SCALE;
                    float inkHeight = (LetterShapes.CAP_HEIGHT + 2f * FINE_TUBE_RADIUS) * FINE_BADGE_SCALE;
                    discRadius = DISC_MARGIN * 0.5f * MathF.Sqrt(inkWidth * inkWidth + inkHeight * inkHeight);
                    widest = MathF.Max(widest, 2f * (discRadius + DISC_RIM));
                }
                else widest = MathF.Max(widest, LetterShapes.WordWidth(lines[l], tracking) + 2f * FINE_TUBE_RADIUS);
            }

            //In block space y runs DOWN from 0, the first line's top ink edge, as in Place
            List<Placement> raw = new();
            float inkTop = 0f;
            float discY = 0f;

            for (int l = 0; l < lines.Length; l++)
            {
                bool onDisc = l == badge;
                float scale = onDisc ? FINE_BADGE_SCALE : 1f;
                float track = onDisc ? badgeTracking : tracking;
                float centreY;

                if (onDisc)
                {
                    discY = inkTop + DISC_OVERLAP - DISC_RIM - discRadius;
                    centreY = discY;
                }
                else centreY = inkTop - FINE_TUBE_RADIUS - LetterShapes.CAP_HEIGHT * 0.5f;

                float pen = -LetterShapes.WordWidth(lines[l], track) * scale * 0.5f;
                for (int n = 0; n < lines[l].Length; n++)
                {
                    char c = lines[l][n];
                    float advance = LetterShapes.Advance(c);

                    if (c != ' ')
                        raw.Add(new Placement(pen + advance * 0.5f * scale, centreY, scale, 0f,
                            onDisc ? BADGE_LIFT * scale - DISC_BEHIND : 0f));

                    //The pair's kerning with the advance, as WordWidth counts it (#1323: the O and the T of SHOOTER)
                    float kern = n + 1 < lines[l].Length ? LetterShapes.Kern(c, lines[l][n + 1]) : 0f;
                    pen += (advance + track + kern) * scale;
                }

                if (onDisc) inkTop = discY - discRadius - DISC_RIM;
                else
                {
                    inkTop -= LetterShapes.CAP_HEIGHT + 2f * FINE_TUBE_RADIUS;
                    if (l + 1 < lines.Length && l + 1 != badge) inkTop -= FINE_LINE_GAP;
                }
            }

            //The wave carries a letter WAVE_DEPTH above and below its line, so the swept box is the ink grown by that at
            //both ends; the shift puts its centre at 0
            float reach = WAVE_DEPTH * MathF.Max(1f, FINE_BADGE_SCALE);
            width = widest;
            height = -inkTop + 2f * reach;
            float shift = height * 0.5f - reach;

            placements = new Placement[raw.Count];
            for (int i = 0; i < raw.Count; i++)
            {
                Placement p = raw[i];
                float across = width > 1e-4f ? MathHelper.Clamp(2f * p.X / width, -1f, 1f) : 0f;
                placements[i] = new Placement(p.X, p.Y + shift, p.Scale, across, p.Lift);
            }

            disc = new Placement(0f, discY + shift, FINE_BADGE_SCALE, 0f, -DISC_BEHIND);
        }

        /// <summary>
        /// Lays the whole title out and hands back where every letter sits and the size of the block it came to:
        /// one word to a line, right-aligned against the block, the last line blown up to
        /// <see cref="BADGE_SCALE"/>, <see cref="LINE_GAP"/> between lines.
        /// <para>
        /// It works in block space: <c>x</c> runs LEFT from 0, the right-hand ink edge of the widest line, and
        /// <c>y</c> runs DOWN from 0, the top ink edge of the first line — both negative. The placements handed
        /// back are converted out of it, to the block's own centre, at the end.
        /// </para>
        /// </summary>
        private static void Place(string[] lines, float tracking, out Placement[] placements,
            out float width, out float height)
        {
            float[] lineWidth = new float[lines.Length];
            float widestInk = 0f;
            for (int l = 0; l < lines.Length; l++)
            {
                lineWidth[l] = LetterShapes.WordWidth(lines[l], tracking);
                widestInk = MathF.Max(widestInk, (lineWidth[l] + 2f * TUBE_RADIUS) * LineScale(l, lines.Length));
            }

            //Laid out into block space first, then rebased onto the block's centre once its height is known.
            List<Placement> raw = new();
            float inkTop = 0f;
            float tallestLine = 1f;

            for (int l = 0; l < lines.Length; l++)
            {
                float scale = LineScale(l, lines.Length);
                tallestLine = MathF.Max(tallestLine, scale);

                //Every line's right ink edge sits against the block's
                float pen = -(lineWidth[l] + TUBE_RADIUS) * scale;
                float baseline = inkTop - (LetterShapes.CAP_HEIGHT + TUBE_RADIUS) * scale;

                for (int n = 0; n < lines[l].Length; n++)
                {
                    char c = lines[l][n];
                    float advance = LetterShapes.Advance(c);

                    //A space moves the pen and is not a letter. No word carries one to-day — the title is split
                    //on them — but the alphabet supports it, and a title that gained one should lay out.
                    if (c != ' ')
                        raw.Add(new Placement(
                            pen + advance * 0.5f * scale,
                            baseline + LetterShapes.CAP_HEIGHT * 0.5f * scale, scale, 0f));

                    float kern = n + 1 < lines[l].Length ? LetterShapes.Kern(c, lines[l][n + 1]) : 0f;
                    pen += (advance + tracking + kern) * scale;
                }

                inkTop -= (LetterShapes.CAP_HEIGHT + 2f * TUBE_RADIUS) * scale;

                //The gap to the next line: one figure, scaled by the taller of the two lines it separates
                if (l < lines.Length - 1)
                    inkTop -= LINE_GAP * MathF.Max(scale, LineScale(l + 1, lines.Length));
            }

            width = widestInk;
            height = -inkTop + 2f * WAVE_DEPTH * tallestLine;

            //THE DEPTH BOW'S PHASE IS THE LETTER'S PLACE ACROSS THE BLOCK, not its place in the reading order,
            //and that is the difference between one surface bulging towards the lens and every line bulging on
            //its own — which reads as as many objects as there are lines. Solved here because it needs the
            //block's width, which is not known until every line has been measured.
            placements = new Placement[raw.Count];
            for (int i = 0; i < raw.Count; i++)
            {
                Placement p = raw[i];
                float across = width > 1e-4f ? 1f + 2f * p.X / width : 0f;

                placements[i] = new Placement(p.X + width * 0.5f, p.Y + height * 0.5f, p.Scale,
                    MathHelper.Clamp(across, -1f, 1f));
            }
        }

        /// <summary>
        /// The scale of one line: level everywhere except the last, which is blown up into the menu's badge.
        /// A one-word title has no badge line.
        /// </summary>
        private static float LineScale(int line, int lines) => lines > 1 && line == lines - 1 ? BADGE_SCALE : 1f;

        /// <summary>Keeps only the characters this alphabet can set, so an unsettable title degrades rather than throws.</summary>
        private static string Drawable(string word)
        {
            StringBuilder kept = new(word.Length);
            foreach (char c in word) if (LetterShapes.Supports(c)) kept.Append(c);

            return kept.ToString();
        }

        /// <summary>
        /// The mesh pair and renderer pair for one character, made on first use so a letter appearing three
        /// times is one mesh. Both meshes come off the same skeleton at two radii, which is what makes the
        /// keyline follow the letter instead of being a second drawing of it.
        /// </summary>
        private int GlyphIndex(GraphicsDevice device, Effect effect, char c)
        {
            if (_glyphIndex.TryGetValue(c, out int existing)) return existing;

            int index = _bodyMeshes.Count;
            _glyphIndex[c] = index;

            LetterMesh body = new(device, c, TUBE_RADIUS, TUBE_SIDES);
            LetterMesh outline = new(device, c, TUBE_RADIUS + OUTLINE_WIDTH, TUBE_SIDES);
            LetterMesh aura = new(device, c, TUBE_RADIUS + AURA_WIDTH, TUBE_SIDES);

            _bodyMeshes.Add(body);
            _outlineMeshes.Add(outline);
            _auraMeshes.Add(aura);

            _bodyRenderers.Add(new InstancedModelRenderer(device, body, BODY_MATERIAL, effect)
            {
                //The sky reflected off a glossy letter, at a little under full strength: at full the Fresnel
                //rim on every tube's silhouette washes the hue out at exactly the place the eye reads the
                //letter's shape from.
                SpecularAmbientStrength = 0.55f,
                LinearLightRig = true
            });

            _outlineRenderers.Add(new InstancedModelRenderer(device, outline, OUTLINE_MATERIAL, effect)
            {
                //NO sky reflection on the keyline, and this is not a taste: the keyline is drawn with FRONT
                //faces culled (see Draw), so the normal of every pixel of it points AWAY from the lens, and
                //the shader's Fresnel term reads that as a grazing angle and returns full reflectance. At any
                //strength above zero the ring that is supposed to be near-black would mirror the whole sky and
                //come out as the brightest thing in the frame.
                SpecularAmbientStrength = 0f,
                LinearLightRig = true
            });

            _auraRenderers.Add(new InstancedModelRenderer(device, aura, Vector3.Zero, effect)
            {
                //Nothing lit reaches the aura: its whole colour arrives as EmissiveTint, for the keyline's
                //reason and one more of its own — it is drawn ADDITIVELY, so every term the light rig could
                //give it would be light added to the frame on top of the light it is already adding.
                SpecularAmbientStrength = 0f,
                LinearLightRig = true
            });

            return index;
        }

        /// <summary>
        /// Starts the dance (see <see cref="DANCE_RIPPLE"/>): the main menu's Konami code (#230). Ignored while one
        /// is already running, so a letter in mid-air never jumps back to the ground.
        /// </summary>
        /// <param name="wallClock">The same clock <see cref="Draw"/> is handed.</param>
        public void Celebrate(float wallClock)
        {
            if (wallClock - _dancedAt < DANCE_SECONDS) return;

            _dancedAt = wallClock;
        }

        /// <summary>
        /// How far through its hop a letter is, 0..1, and 0 outside it. Every term the hop drives is zero at both
        /// ends (a sine over the hop, a parabola, a whole turn), so a letter leaves the ground and lands back
        /// exactly where the rest of the motion has it.
        /// </summary>
        private float Hop(float phase, float wallClock)
        {
            float t = (wallClock - _dancedAt - phase * DANCE_RIPPLE) / HOP_TIME;

            return t > 0f && t < 1f ? t : 0f;
        }

        /// <summary>The rainbow's extra run through the word while the dance lasts, in turns.</summary>
        private float DanceHue(float wallClock)
        {
            float s = (wallClock - _dancedAt) / DANCE_SECONDS;

            return s > 0f && s < 1f ? MathHelper.SmoothStep(0f, 1f, s) * DANCE_HUE_TURNS : 0f;
        }

        /// <summary>
        /// Draws the wordmark, anchored to the frame. Called from the front end's own screen while the page on top
        /// shows it (<c>MenuPage.WordmarkPresence</c>: the main menu, Extras, and the splash as it leaves), so it is on
        /// screen exactly there and nowhere else: a page added later shows none unless it asks.
        /// </summary>
        /// <param name="wallClock">
        /// The host's wall clock. A front-end effect has no session, so play time does not exist for it — and
        /// the drift, the wave and the beat all have to keep running while a settings page is open over the
        /// menu, which is the same argument the balls' heartbeat and the clouds' drift make.
        /// </param>
        /// <param name="presence">
        /// How far the title has arrived, 1 fully and 0 not at all: it grows in as the splash leaves. It scales the
        /// block's SIZE, because the letters are opaque geometry with no alpha to fade, and the veil's strength. At or below
        /// <see cref="MIN_PRESENCE"/>, <paramref name="aside"/> included, nothing is drawn at all.
        /// </param>
        /// <param name="aside">
        /// The size a title that is fully there stands at, 1 whole: the front end's fly-in passes its closeness eased down
        /// to a floor, so the word shrinks to a small corner mark in among the balls and comes back up as the lens leaves
        /// (#261; the floor rather than zero is the owner's ruling — the title stays, small). It scales the block and the
        /// veil's extent with it, and NOT the veil's strength, which a small logo needs as much as a large one (#1433).
        /// The caller supplies the easing — this class holds no clock of the flight's.
        /// </param>
        /// <remarks>
        /// <b>The draw states are stated here and put back</b>, which is the contract <c>ArenaIsland</c>'s
        /// slices keep: whatever runs after it is entitled to find the states <c>BeginSceneDraw</c> left for the
        /// scene. Nothing is inherited either — what ran last before this is the fireworks or the weather
        /// (it is the scene's on-top slot, #600), and what a frame starts with depends on which pass finished
        /// the one before it. The depth buffer it tests against is its own: the host clears it first.
        /// <para>
        /// <b>The keyline is drawn with FRONT faces culled</b>, and the whole outline trick turns on that.
        /// Both tubes share an axis and the keyline's is the fatter, so its near surface is <i>nearer the lens
        /// than the letter's</i> and drawing it normally would hide the letter inside it. Culled the other way
        /// round, what is drawn is the keyline's FAR surface, which lies behind the letter — so the letter
        /// paints over it and the dark ring survives only where the letter does not cover it, which is exactly
        /// the ring. It is also why the keyline goes first: with the depth buffer on, either order works, but
        /// the far surface writing depth first means the letters never test against a surface nearer than
        /// themselves.
        /// </para>
        /// </remarks>
        /// <returns>
        /// Whether what was drawn is the logo build (#929), whose colours are display-referred: the host then
        /// has to tell the resolve (<c>PostProcessPipeline.DisplayReferredLayer</c>) this frame, or they are tonemapped
        /// as light.
        /// </returns>
        public bool Draw(ICamera camera, float wallClock, float presence = 1f, float aside = 1f)
        {
            if (_letters.Length == 0) return false;

            //The step aside (#261), eased by the caller; this class only scales
            if (presence * aside <= MIN_PRESENCE) return false;

            //Which build: the logo's through its own effect wherever that exists (#929; every tier since #981), and on the
            //Potato path the logo's composition through the instanced effect - or the rainbow's, for a title that is not
            //the logo's
            bool fine = _fineEffect != null;
            bool logo = fine || _letters.Length == PNG_LETTERS.Length;
            Placement[] placements = logo ? _finePlacements : _placements;
            float blockWidth = logo ? _fineBlockWidth : _blockWidth;
            float blockHeight = logo ? _fineBlockHeight : _blockHeight;
            float widestLetter = logo ? _fineWidestLetter : _widestLetter;

            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;

            Matrix view = camera.View;
            Vector3 right = new(view.M11, view.M21, view.M31);
            Vector3 up = new(view.M12, view.M22, view.M32);
            Vector3 forward = -new Vector3(view.M13, view.M23, view.M33);

            Matrix projection = camera.Projection;

            //The frame's own half-extents at the wordmark's distance, out of the projection rather than out of
            //a viewport or a remembered aspect: at a distance d the half-height is d / M22 and the half-width
            //d / M11, whatever the field of view and whatever the window shape. TrophyPodium's trick, and the
            //front end needs it more than the cup does — this lens is 60 degrees where gameplay's is 43, and
            //they are the same camera object.
            float halfHeight = DISTANCE / projection.M22;
            float halfWidth = DISTANCE / projection.M11;

            //THE SIZE, solved from the frame and not stated: the cap height that makes the block fill its
            //share of the frame, taking whichever of the two limits binds. Height binds at every aspect
            //anyone plays at; the width limit is what stops a tall window pushing the word off both sides.
            //
            //SOLVED AT THE SWAY'S EXTREME, WHICH IS NOT THE SAME AS SOLVED FLAT, and the first version was not
            //and it showed: the sway and the bow between them carry a corner letter up to REACH cap heights
            //nearer the lens than the block's own plane, and a nearer letter projects BIGGER — so a block that
            //fitted its share of the frame at rest put its last letter on the frame's edge a few seconds later
            //(photographed on the meadow, "SHOOTER"'s R and the badge's D both). A perspective divide is
            //linear in the near distance, so the fit has a closed form rather than needing to be iterated:
            //w·cap·D / (D − REACH·cap) ≤ available gives cap ≤ available·D / (w·D + available·REACH).
            //The breath is divided out with it, for the same reason — it is another few per cent of size that
            //arrives after the solve.
            //
            //THE BOW IS DELIBERATELY NOT IN THE REACH, and leaving it in was costing a third of the margin for
            //nothing: what the fit has to survive is the letter nearest the frame's EDGE, and the bow is zero
            //there by construction (it is a parabola across the block, at its full depth in the middle and at
            //nothing at both ends). A bowed middle letter does project outwards a little, but it starts well
            //inside the frame and 0.45 of a cap height out of seven units moves it by six per cent of the way
            //it still has to go.
            float reach = 0.5f * blockWidth * MathF.Sin(MathF.Abs(YAW_CENTRE) + YAW_SWAY)
                + 0.5f * blockHeight * MathF.Sin(PITCH_ANGLE)
                + 0.5f * widestLetter * MathF.Sin(LETTER_YAW);

            float availableHeight = BLOCK_HEIGHT_FRACTION * 2f * halfHeight / (1f + SCALE_BEAT);
            float availableWidth = BLOCK_WIDTH_FRACTION * 2f * halfWidth / (1f + SCALE_BEAT);

            float cap = MathF.Min(
                availableHeight * DISTANCE / (blockHeight * DISTANCE + availableHeight * reach),
                availableWidth * DISTANCE / (blockWidth * DISTANCE + availableWidth * reach));

            //THE INSET, one figure for both edges and both of them in world units off the frame's own extent —
            //the front end's own rule for its two corners ("so the name's distance from its edges and the
            //column's from its own are the same measurement rather than two that drifted apart").
            float inset = _insetFraction * 2f * halfHeight;

            //THE BEAT, and the size breathes with it before anything is placed, so the whole block grows and
            //shrinks about its anchored corner rather than about its middle.
            float beat = 0.5f + 0.5f * MathF.Sin(wallClock * BEAT_RATE * MathHelper.TwoPi);

            //THE STEP ASIDE rides the same line: the anchor below and every placement are in cap heights, so
            //scaling the cap shrinks the whole block about its anchored corner — letters, keylines and auras
            //together — with no second scale to keep in step. Opaque tubes cannot fade, they can only be small.
            cap *= (1f + SCALE_BEAT * (beat * 2f - 1f)) * presence * aside;

            //THE ANCHOR, and it carries the same perspective term the fit above does — for the same reason and
            //with the same arithmetic. The corner has to land ON the inset when it is at its NEAREST, so the
            //frame's usable half-extent is taken at that depth rather than at the block's own plane: the
            //corner's screen place is (centre + half the block) scaled by M11/(D − z), so putting the centre at
            //(halfExtent − inset)·(D − z)/D − half the block makes that come out at exactly the inset. At rest
            //the block therefore sits a little further in than the inset, which is the margin the sway spends.
            float shrink = (DISTANCE - reach * cap) / DISTANCE;

            Vector3 blockCentre = camera.Position
                + forward * DISTANCE
                + right * ((halfWidth - inset) * shrink - blockWidth * cap * 0.5f)
                + up * ((halfHeight - inset) * shrink - blockHeight * cap * 0.5f);

            //Block space to world: x right, y up, z towards the lens — then the block's own two sways, applied
            //BEFORE the basis so they turn the word about its own axes rather than about the world's.
            Matrix blockToWorld =
                Matrix.CreateRotationY(YAW_CENTRE + YAW_SWAY * MathF.Sin(wallClock * YAW_RATE))
                * Matrix.CreateRotationX(PITCH_ANGLE * MathF.Sin(wallClock * PITCH_RATE))
                * new Matrix(
                    right.X, right.Y, right.Z, 0f,
                    up.X, up.Y, up.Z, 0f,
                    -forward.X, -forward.Y, -forward.Z, 0f,
                    blockCentre.X, blockCentre.Y, blockCentre.Z, 1f);

            //=== Every letter's matrix, once, then both passes read it ===
            Vector4 fullyOpen = new(0f, 0f, 0f, 1f);   //no occluder, no ambient occlusion: nothing shades a title

            //The badge's letters as one piece on the logo's composition (#1376): the disc's phase of the wave, turned together
            //about the badge's middle. A title that is not the logo's has no disc and keeps the old way.
            for (int i = 0; i < _letters.Length; i++)
                _letterWorld[i] = logo && _onBadge[i]
                    ? LetterWorld(in _letters[i], in placements[i], _discPhase, _badgeAxis, _badgeYaw, cap, wallClock,
                        Hop(_letters[i].Phase, wallClock), in blockToWorld)
                    : LetterWorld(in _letters[i], in placements[i], _letters[i].Phase, placements[i].X, LETTER_YAW, cap,
                        wallClock, Hop(_letters[i].Phase, wallClock), in blockToWorld);

            //The veil behind the logo (#1376), where the block stands on the frame this frame
            ScreenVeil veil = logo ? BlockVeil(camera, blockWidth, blockHeight, cap, presence, in blockToWorld) : default;

            if (fine)
            {
                Veil = veil;
                DrawFine(camera, wallClock, cap, in blockToWorld);
                return true;
            }

            Veil = default;
            if (_potatoVeilBatch != null && veil.Strength > 0f) DrawPotatoVeil(in veil);

            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;

            //The rainbow's extra run while the dance lasts, zero otherwise, on all three shells alike
            float hueTurns = wallClock * HUE_FLOW + DanceHue(wallClock);

            //=== The rainbow's letters first, one draw each, because the colour is a per-draw uniform (the logo's go
            //after its disc and its rims, below) ===
            //
            //⚠⚠ THE ORDER OF THE RAINBOW'S THREE SHELLS IS LOAD-BEARING, AND IT IS THIS: letter, glow, keyline. The
            //letter goes first because it is the only one that WRITES depth, and everything after it is then
            //rejected by early-Z wherever the letter already covers — which is what keeps the two unlit shells
            //to the few pixels of them that show (see the aura pass below for the 1 ms that is worth).
            //
            //THE KEYLINE GOES LAST AND OVER THE GLOW, WHICH IS WHAT REMOVED A ONE-PIXEL SEAM. While the keyline
            //was drawn before the glow and wrote depth, the glow's inner edge was defined BY the keyline's
            //silhouette — two shells having to meet exactly along a curve, which they cannot: magnifying the
            //badge's edge to single pixels showed a thread of BACKDROP between them, grass at (120,225,100)
            //where the keyline's purple ended and the glow's cyan began, belonging to neither. Drawn this way
            //round the glow runs continuously from the letter's own edge outwards and the keyline is painted on
            //top of it, so there is no boundary two rasterisations have to agree about. Neither unlit shell
            //writes depth, for the same reason and for one more: their bands overlap wherever the word is
            //tight, and one of them writing depth would punch a hole in the other.
            _device.RasterizerState = RasterizerState.CullCounterClockwise;

            float glowLevel = MathHelper.Lerp(GLOW_REST, GLOW_PEAK, beat);

            //THE LOGO'S LETTERS GO AFTER ITS DISC AND ITS RIMS, in the logo build's order and for its reason (DrawFine, #1383).
            //The rainbow's keep the order above.
            if (!logo) DrawPotatoLetters(camera, wallClock, logo, hueTurns, glowLevel, in fullyOpen);

            //=== The badge's disc on the Potato path (#981), lit like the letters, first as the logo build draws its own: it
            //writes depth, so the rims after it test against it and stay in front of its face. Drawn after the rims it
            //painted over the badge's dark rims and every line of SHOOTER that crosses it. ===
            Matrix potatoDiscWorld = Matrix.Identity;
            if (logo && _potatoDisc != null)
            {
                potatoDiscWorld = DiscWorld(camera, wallClock, cap, in blockToWorld);

                //Its face looks at the lens, square to the sun above, so the light alone left it a navy hole: most of its
                //violet arrives as its own glow, as the logo build's display-referred disc does
                _potatoDisc.EmissiveTint = ColorSpace.SrgbToLinear(DISC_COLOUR_A) * POTATO_DISC_GLOW;
                _oneInstance[0] = new ModelInstance(potatoDiscWorld, fullyOpen);
                _potatoDisc.Draw(camera, _oneInstance, 1, _bodyParams, DISC_COLOUR_A);
            }

            //=== The logo's rims by their far surfaces, then its letters over them (#1383). The rims' pixels under the
            //letters are shaded and painted over, with this path's whole lit material: a depth-only pass of the letters
            //first would save them only on a driver that skips the shader of a pass that writes no colour, at fifteen more
            //draws on the weakest processors, and only if both passes came to the same depth on every GL driver. ===
            if (logo)
            {
                _device.DepthStencilState = DepthStencilState.DepthRead;
                _device.RasterizerState = RasterizerState.CullClockwise;

                for (int i = 0; i < _letters.Length; i++)
                {
                    InstancedModelRenderer rim = _logoGlyphs[_logoGlyph[i]].PotatoRim;
                    if (rim == null) continue;

                    rim.EmissiveTint = ColorSpace.SrgbToLinear(FINE_KEYLINE_COLOUR);
                    _oneInstance[0] = new ModelInstance(_letterWorld[i], fullyOpen);
                    rim.Draw(camera, _oneInstance, 1, _outlineParams);
                }

                _device.DepthStencilState = DepthStencilState.Default;
                _device.RasterizerState = RasterizerState.CullCounterClockwise;
                DrawPotatoLetters(camera, wallClock, logo, hueTurns, glowLevel, in fullyOpen);
            }

            //=== Then the ghosts: an additive band of the letter's own colour, running from the letter's own
            //edge outwards, which the glare pass turns into the halo. FRONT faces culled so what is drawn is
            //the shell's FAR surface, behind the letter, and only what lies outside the letter survives. ===
            //
            //⚠ IT WAS DRAWN FIRST OF THE THREE, AND THAT COST 2.6 ms OF A 26 ms FRAME — measured, on the pinned
            //rig, as the only version of this whose cost came out ABOVE the machine's noise. Drawn first there
            //is nothing in the depth buffer yet, so every pixel of every shell is shaded and then thrown away
            //by the letters painted over it; drawn after them, early-Z rejects all of that before the shader
            //runs and only the visible band is paid for. The band is a fraction of the shell, and the shader it
            //pays for is the frame's full lit material — cloud shadow, hemisphere ambient, Fresnel, sky
            //radiance — every term of which is multiplied by a black diffuse and thrown away. The picture is
            //identical either way: additive blending is order-independent, and the only pixels that differ are
            //the ones the depth test removes in both orders.
            _device.BlendState = BlendState.Additive;
            _device.DepthStencilState = DepthStencilState.DepthRead;
            _device.RasterizerState = RasterizerState.CullClockwise;

            float auraLevel = MathHelper.Lerp(AURA_REST, AURA_PEAK, beat);

            for (int i = 0; i < _letters.Length; i++)
            {
                //Not round the logo's balloons (#1323): the rainbow's aura is a tube thinner than they are
                if (logo) break;

                InstancedModelRenderer renderer = _auraRenderers[_letters[i].Glyph];
                float flare = 1f + HOP_FLARE * MathF.Sin(MathF.PI * Hop(_letters[i].Phase, wallClock));
                renderer.EmissiveTint = Glow(logo ? FineColour(i, DanceHue(wallClock)) : Hue(_letters[i].Phase + hueTurns),
                    auraLevel * flare);

                _oneInstance[0] = new ModelInstance(_letterWorld[i], fullyOpen);
                renderer.Draw(camera, _oneInstance, 1, _auraParams);
            }

            //=== And the keyline over it, one draw a letter, each rim its own colour off the same wheel ===
            _device.BlendState = BlendState.Opaque;

            for (int i = 0; i < _letters.Length; i++)
            {
                InstancedModelRenderer renderer = logo ? _logoGlyphs[_logoGlyph[i]].PotatoKeyline : _outlineRenderers[_letters[i].Glyph];

                //Through EmissiveTint and in LINEAR radiance, for the reason on OUTLINE_MATERIAL: this pass
                //has no usable normals, so its colour cannot come from the light. In the logo's composition the
                //logo's dark keyline and its thick dark rim round the badge's letters (#981, #1323).
                renderer.EmissiveTint = ColorSpace.SrgbToLinear(logo
                    ? (_onBadge[i] ? BADGE_RIM_COLOUR : FINE_KEYLINE_COLOUR)
                    : Hue(_letters[i].Phase + hueTurns + OUTLINE_HUE_SHIFT) * OUTLINE_VALUE);

                _oneInstance[0] = new ModelInstance(_letterWorld[i], fullyOpen);
                renderer.Draw(camera, _oneInstance, 1, _outlineParams);
            }

            //=== The badge's disc's rim on the Potato path (#981), by its far surface, as the keylines are ===
            if (logo && _potatoDisc != null)
            {
                _potatoDiscRim.EmissiveTint = ColorSpace.SrgbToLinear(BADGE_RIM_COLOUR);
                _oneInstance[0] = new ModelInstance(potatoDiscWorld, fullyOpen);
                _potatoDiscRim.Draw(camera, _oneInstance, 1, _outlineParams);
            }

            //Put back what BeginSceneDraw stated for the scene, so the glass that follows finds the frame as
            //it left it.
            _device.BlendState = BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;

            return false;
        }

        /// <summary>
        /// The Potato path's letters, one draw each because the colour is a per-draw uniform: the logo's balloons (#1323), or
        /// the rainbow's tubes for a title that is not the logo's. They write depth.
        /// </summary>
        private void DrawPotatoLetters(ICamera camera, float wallClock, bool logo, float hueTurns, float glowLevel,
            in Vector4 fullyOpen)
        {
            for (int i = 0; i < _letters.Length; i++)
            {
                Vector3 hue = logo ? FineColour(i, DanceHue(wallClock)) : Hue(_letters[i].Phase + hueTurns);

                InstancedModelRenderer renderer = logo ? _logoGlyphs[_logoGlyph[i]].PotatoBody : _bodyRenderers[_letters[i].Glyph];
                renderer.EmissiveTint = Glow(hue, glowLevel);

                _oneInstance[0] = new ModelInstance(_letterWorld[i], fullyOpen);
                renderer.Draw(camera, _oneInstance, 1, _bodyParams, hue);
            }
        }

        /// <summary>
        /// The logo build (#929, every tier but the Potato path's since #981), on the letter matrices <see cref="Draw"/> has
        /// solved. In this order, and the order is the design (#1323, #1383):
        /// <list type="number">
        /// <item>The DISC, which writes depth, so the rims after it test against it and stay in front of its face.</item>
        /// <item>The words' thick RIMS by their far surfaces (#1383), which write no depth, so every letter after them covers
        /// them, its neighbours' too. A rim as thick as the badge's reaches across the gap onto the next letter, and the
        /// depth bow and each letter's own turn stand neighbours at different depths: drawn after the letters, the rim of a
        /// letter nearer the lens came in front of its neighbour's edge and cut a sliver off it, a bead of the neighbour's
        /// colour standing alone in the dark. What this costs is the early-Z that rejected the rims under the letters, a
        /// flat colour.</item>
        /// <item>The letters, which write depth, so early-Z rejects whatever of the keylines lies behind them.</item>
        /// <item>The thin dark KEYLINES and the badge's thick rims by their far surfaces, then the disc's rim. Where two
        /// letters overlap on screen, the nearer one's keyline is the line between them, as in the 2D logo; drawn before
        /// the letters it went, and the two ran into each other.</item>
        /// </list>
        /// Every pass writes a display-referred colour (Wordmark.fx). The veil behind them all (#1376) is the resolve's
        /// (<see cref="Veil"/>).
        /// </summary>
        private void DrawFine(ICamera camera, float wallClock, float cap, in Matrix blockToWorld)
        {
            Matrix view = camera.View;
            _fineProjectionParam.SetValue(camera.Projection);

            //The Konami dance's extra turn of the wheel (#230) runs through the logo's colours too; zero at rest
            float danceTurns = DanceHue(wallClock);

            //The disc rides its letters' mean wave and stands DISC_BEHIND the letters' plane, its face towards the lens
            Matrix discWorld = _disc != null ? DiscWorld(camera, wallClock, cap, in blockToWorld) : Matrix.Identity;

            //=== The disc, behind the letters ===
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;

            if (_disc != null)
            {
                _fineAlbedoParam.SetValue(ColorSpace.SrgbToLinear(DISC_COLOUR_A));
                DrawFineMesh(_disc, _fineDiscPass, in discWorld, in view);
            }

            //=== The words' rims, by their far surfaces ===
            _device.DepthStencilState = DepthStencilState.DepthRead;
            _device.RasterizerState = RasterizerState.CullClockwise;

            Vector3 keyline = ColorSpace.SrgbToLinear(FINE_KEYLINE_COLOUR);
            Vector3 badgeRim = ColorSpace.SrgbToLinear(BADGE_RIM_COLOUR);

            _fineAlbedoParam.SetValue(keyline);
            for (int i = 0; i < _letters.Length; i++)
            {
                BalloonLetterMesh rim = _logoGlyphs[_logoGlyph[i]].Rim;
                if (rim != null) DrawFineMesh(rim, _fineFlatPass, in _letterWorld[i], in view);
            }

            //=== The letters ===
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;

            for (int i = 0; i < _letters.Length; i++)
            {
                _fineAlbedoParam.SetValue(ColorSpace.SrgbToLinear(FineColour(i, danceTurns)));
                DrawFineMesh(_logoGlyphs[_logoGlyph[i]].Body, _fineBodyPass, in _letterWorld[i], in view);
            }

            //=== The keylines, the badge's rims and the disc's rim, by their far surfaces ===
            _device.DepthStencilState = DepthStencilState.DepthRead;
            _device.RasterizerState = RasterizerState.CullClockwise;

            for (int i = 0; i < _letters.Length; i++)
            {
                _fineAlbedoParam.SetValue(_onBadge[i] ? badgeRim : keyline);
                DrawFineMesh(_logoGlyphs[_logoGlyph[i]].Keyline, _fineFlatPass, in _letterWorld[i], in view);
            }

            if (_discRim != null)
            {
                _fineAlbedoParam.SetValue(badgeRim);
                DrawFineMesh(_discRim, _fineFlatPass, in discWorld, in view);
            }

            _device.BlendState = BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// The badge's disc in the world, for both builds: on its letters' mean wave, <see cref="DISC_BEHIND"/> the
        /// letters' plane with its face towards the lens, and slid under its letters as the lens sees them (#982).
        /// </summary>
        private Matrix DiscWorld(ICamera camera, float wallClock, float cap, in Matrix blockToWorld)
        {
            float wave = MathF.Sin((_discPhase - wallClock * WAVE_RATE) * MathHelper.TwoPi);
            float z = BOW_DEPTH * (1f - _discPlacement.Across * _discPlacement.Across) + _discPlacement.Lift
                - DISC_HALF_THICKNESS;

            Vector3 centre = new(_discPlacement.X * cap, (_discPlacement.Y + wave * WAVE_DEPTH * _discPlacement.Scale) * cap,
                z * cap);

            //UNDER ITS LETTERS AS THE LENS SEES THEM (#982). The letters stand in front of the disc, and the lens looks at
            //the block from off its axis, so they project shifted against it by their depth times the slope of the
            //sight line through the block: on the frame's right, at the owner's pose, the D stood out over the disc's
            //right rim. The disc is slid in its own plane to where the sight line through the letters meets it, so
            //"3D" sits in the middle of the ring wherever the block hangs, however it sways and on any aspect.
            Matrix worldToBlock = Matrix.Invert(blockToWorld);
            Vector3 sight = centre - Vector3.Transform(camera.Position, worldToBlock);
            if (sight.Z < -1e-3f)
            {
                float depth = _discParallaxDepth * cap;
                centre.X -= depth * sight.X / sight.Z;
                centre.Y -= depth * sight.Y / sight.Z;
            }

            return Matrix.CreateRotationX(MathHelper.PiOver2)
                * Matrix.CreateScale(cap)
                * Matrix.CreateTranslation(centre)
                * blockToWorld;
        }

        private void DrawFineMesh(IProceduralMesh mesh, EffectPass pass, in Matrix world, in Matrix view)
        {
            _fineWorldViewParam.SetValue(world * view);
            pass.Apply();

            _device.SetVertexBuffer(mesh.VertexBuffer);
            _device.Indices = mesh.IndexBuffer;
            _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, mesh.PrimitiveCount);
        }

        /// <summary>
        /// A letter's colour in the logo build (sRGB): its own off the PNG, turned round the wheel by the dance's extra
        /// turn when one is running (a rotation about the grey axis, which keeps a colour's lightness as it turns).
        /// </summary>
        private Vector3 FineColour(int letter, float turns)
        {
            Vector3 colour = _fineColours[letter];
            if (turns == 0f) return colour;

            (float s, float c) = MathF.SinCos(turns * MathHelper.TwoPi);
            float k = (1f - c) / 3f, r = MathF.Sqrt(1f / 3f) * s;

            return Vector3.Clamp(new Vector3(
                colour.X * (c + k) + colour.Y * (k - r) + colour.Z * (k + r),
                colour.X * (k + r) + colour.Y * (c + k) + colour.Z * (k - r),
                colour.X * (k - r) + colour.Y * (k + r) + colour.Z * (c + k)), Vector3.Zero, Vector3.One);
        }

        /// <summary>
        /// One letter's world matrix. It is centred on its own middle before anything turns it, or the letter
        /// would swing about its bottom-left corner like a flag on a pole rather than turning on the spot.
        /// </summary>
        /// <param name="phase">The phase of the wave it rides: its own, or the disc's for a letter of the badge (#1376).</param>
        /// <param name="axis">The X in block space it turns about: its own centre, or the badge's middle for a letter of the
        /// badge, whose letters turn as one piece (#1376).</param>
        /// <param name="yaw">How far it turns at the wave's extremes, in radians.</param>
        /// <param name="hop">How far through the dance's hop this letter is, 0..1 (see <see cref="Hop"/>).</param>
        private static Matrix LetterWorld(in Letter letter, in Placement at, float phase, float axis, float yaw, float cap,
            float wallClock, float hop, in Matrix blockToWorld)
        {
            //Exactly one cycle of the wave across the whole wordmark - see WAVE_DEPTH.
            float wavePhase = (phase - wallClock * WAVE_RATE) * MathHelper.TwoPi;
            float wave = MathF.Sin(wavePhase);

            //Bowed towards the lens by how far across the BLOCK it stands - see Placement.Across
            float z = BOW_DEPTH * (1f - at.Across * at.Across) + at.Lift;

            //The dance: a jump's parabola, one eased whole turn about its own centre, a swell at the top - all zero at rest
            float lift = HOP_LIFT * 4f * hop * (1f - hop);
            float spin = MathHelper.TwoPi * MathHelper.SmoothStep(0f, 1f, hop);
            float swell = 1f + HOP_SWELL * MathF.Sin(MathF.PI * hop);

            //The turn about the axis: about its own centre the offset is zero and the two turns are one
            return
                Matrix.CreateTranslation(-letter.Advance * 0.5f, -LetterShapes.CAP_HEIGHT * 0.5f, 0f)
                * Matrix.CreateScale(cap * at.Scale * swell)
                * Matrix.CreateRotationY(spin)
                * Matrix.CreateTranslation((at.X - axis) * cap, 0f, 0f)
                * Matrix.CreateRotationY(yaw * MathF.Cos(wavePhase))
                * Matrix.CreateTranslation(axis * cap, (at.Y + wave * WAVE_DEPTH * at.Scale + lift) * cap, z * cap)
                * blockToWorld;
        }

        /// <summary>
        /// The veil behind the logo this frame (#1376): the block's four corners at rest put through the camera, their box on
        /// the frame (in uv, y down) as its centre and, grown by what its square covers past the block, its half-extents, so it
        /// follows the block's sway, breath and step aside. Its strength is the title's <paramref name="arrival"/>, never
        /// how small the block has stepped aside (#1433).
        /// </summary>
        private ScreenVeil BlockVeil(ICamera camera, float width, float height, float cap, float arrival, in Matrix blockToWorld)
        {
            Matrix viewProjection = blockToWorld * camera.View * camera.Projection;
            Vector2 half = new Vector2(width, height) * (0.5f * cap);
            Vector2 min = new(float.MaxValue), max = new(float.MinValue);

            for (int k = 0; k < 4; k++)
            {
                Vector4 clip = Vector4.Transform(
                    new Vector4((k & 1) == 0 ? -half.X : half.X, (k & 2) == 0 ? -half.Y : half.Y, 0f, 1f), viewProjection);
                if (clip.W <= 1e-4f) return default;

                Vector2 uv = new(0.5f + 0.5f * clip.X / clip.W, 0.5f - 0.5f * clip.Y / clip.W);
                min = Vector2.Min(min, uv);
                max = Vector2.Max(max, uv);
            }

            Vector2 past = _veilHalfSquare / (new Vector2(width, height) * 0.5f);

            return new ScreenVeil((min + max) * 0.5f, (max - min) * 0.5f * past, VEIL_COLOUR,
                VEIL_STRENGTH * MathHelper.Clamp(arrival, 0f, 1f), _veil);
        }

        /// <summary>
        /// The Potato path's veil (#1376), laid straight into the back buffer before the letters: the Potato path writes the
        /// picture there, so blending the veil's colour by its shape is the same mix the desktop's resolve makes. The
        /// sampler the batch states is put back for the letters' effect.
        /// </summary>
        private void DrawPotatoVeil(in ScreenVeil veil)
        {
            Viewport viewport = _device.Viewport;
            SamplerState sampler = _device.SamplerStates[0];

            Vector2 size = new Vector2(viewport.Width, viewport.Height);

            _potatoVeilBatch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            _potatoVeilBatch.Draw(_veil, veil.Centre * size, null, new Color(new Vector4(veil.Colour, veil.Strength)), 0f,
                new Vector2(VeilShape.SIZE * 0.5f), veil.Radius * size * 2f / VeilShape.SIZE, SpriteEffects.None, 0f);
            _potatoVeilBatch.End();

            _device.SamplerStates[0] = sampler;
        }

        /// <summary>
        /// One stop of the ramp as an <b>sRGB</b> colour, which is the space <c>diffuseTint</c> is read in —
        /// the shader decodes it (<c>SrgbToLinear(DiffuseColor.rgb)</c>), so handing it linear radiance would
        /// be a double decode and every letter would come out darker than it was authored.
        /// <para>
        /// A plain HSV wheel at full saturation, lerped a fifth of the way to white: see
        /// <see cref="WHITEN"/> for why the blue side of the wheel cannot be left where it is.
        /// </para>
        /// </summary>
        private static Vector3 Hue(float turns)
        {
            float h = turns - MathF.Floor(turns);
            float sector = h * 6f;
            int i = (int)sector % 6;
            float f = sector - MathF.Floor(sector);

            float p = 1f - SATURATION;
            float q = 1f - SATURATION * f;
            float t = 1f - SATURATION * (1f - f);

            Vector3 pure = i switch
            {
                0 => new Vector3(1f, t, p),
                1 => new Vector3(q, 1f, p),
                2 => new Vector3(p, 1f, t),
                3 => new Vector3(p, q, 1f),
                4 => new Vector3(t, p, 1f),
                _ => new Vector3(1f, p, q),
            };

            return Vector3.Lerp(pure, Vector3.One, WHITEN);
        }

        /// <summary>
        /// The glow for one letter: its own hue, decoded to <b>linear radiance</b> (which is the space
        /// <c>EmissiveTint</c> is added in — it is the one term on this material the shader neither decodes nor
        /// premultiplies), then scaled so its Rec. 709 luminance is exactly <paramref name="level"/>.
        /// <para>
        /// The normalisation is the point of this function. Without it one radiance means six different
        /// brightnesses round the wheel — Rec. 709 weights green at 0.72 and blue at 0.07 — so the word would
        /// cross the glare threshold in six places at six different times and read as flickering rather than
        /// as breathing.
        /// </para>
        /// </summary>
        private static Vector3 Glow(Vector3 srgbHue, float level)
        {
            Vector3 linear = ColorSpace.SrgbToLinear(srgbHue);

            return linear * (level / MathF.Max(ColorSpace.Luminance(linear), 1e-3f));
        }

        public void Dispose()
        {
            foreach (InstancedModelRenderer renderer in _bodyRenderers) renderer?.Dispose();
            foreach (InstancedModelRenderer renderer in _outlineRenderers) renderer?.Dispose();
            foreach (InstancedModelRenderer renderer in _auraRenderers) renderer?.Dispose();
            _potatoDisc?.Dispose();
            _potatoDiscRim?.Dispose();
            _veil?.Dispose();
            _potatoVeilBatch?.Dispose();
            foreach (LetterMesh mesh in _bodyMeshes) mesh?.Dispose();
            foreach (LetterMesh mesh in _outlineMeshes) mesh?.Dispose();
            foreach (LetterMesh mesh in _auraMeshes) mesh?.Dispose();
            foreach (LogoGlyph glyph in _logoGlyphs) glyph.Dispose();
            _disc?.Dispose();
            _discRim?.Dispose();
        }
    }
}
