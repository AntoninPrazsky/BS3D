using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Scoring;
using Prazsky.Core.Camera;
using Prazsky.Core.Tools;
using System;
using System.IO;

namespace BS3D.Audio
{
    /// <summary>
    /// Procedurally generated sound effects, synthesized from raw 16-bit PCM at startup and played back cheaply
    /// at runtime. No content files, no pipeline step — the <see cref="SoundEffect"/> constructor takes a PCM
    /// buffer directly.
    /// <para>
    /// The synthesis is a small signal chain run entirely on a float buffer: layers of additive-harmonic tones,
    /// low-passed noise transients and a sub-bass weight are mixed, the result is run through a Schroeder
    /// reverb (four parallel comb filters into two series all-passes — the classic Freeverb topology) for a
    /// sense of space, and only then is it quantized to PCM. That chain is what moves the sound off the bare
    /// beep of a first pass and gives it body, weight and a tail.
    /// </para>
    /// <para>
    /// Every play is nudged by a small random pitch, the landed sound is chosen by ball type, and the reverb
    /// decays independently per render — so no two shots and no two landings sound exactly alike.
    /// </para>
    /// <para>
    /// <b>Every sound that has a place in the world is placed there</b> (#75): the shot leaves the
    /// muzzle, a landing sounds at the cell it stuck to, a release at the cell that broke, a shell whistles
    /// and bursts where it actually is, and the ice break, the blasts, the wormhole, the eruption, the Cut,
    /// the ceiling step, the line's cut and touch and a ball going into water sound where they happen. They go through
    /// <see cref="Speak"/> onto a <see cref="VoiceRing"/> and
    /// are positioned by X3DAudio from a real <see cref="AudioEmitter"/> against a real
    /// <see cref="AudioListener"/> posed from the camera — an <i>angle</i> to the source rather than the
    /// hand-rolled projection onto the lens's right axis that came before it. The ones that have no emitting
    /// object — the party popper, the thunder and the dry cues (the UI sounds, the refused shot, the aim stop,
    /// the streak break, the star) — stay fire-and-forget and dead centre, deliberately.
    /// </para>
    /// <para>
    /// <b>Direction from the hardware, distance from the game.</b> X3DAudio's own attenuation is switched off
    /// (see <see cref="DISTANCE_PLATEAU"/>) so it contributes placement and nothing else, and the distance laws
    /// stay exactly where they were written — <see cref="VolumeForDistance"/>'s floor, the shot's flat level and
    /// the burst's near-flat term are all untouched. That is the whole reason to prefer this over handing the
    /// mix to the platform: none of those three is expressible through <c>Apply3D</c> at all.
    /// </para>
    /// </summary>
    public sealed class ProceduralAudio : IDisposable
    {
        /// <summary>
        /// The authored level of the effects mix — what 100 % on the settings rows means. A constant so the
        /// mix keeps its tuning; the player's rows only ever scale it, through <see cref="Gain"/>.
        /// <para>
        /// <b>Raised from 0.7 when the effects went positional, and it buys back only half of what that cost.</b>
        /// X3DAudio's output matrix sums to 1 in every direction — measured, at every distance and on both
        /// stereo and 5.1 — where the pan law it replaces wrote <i>both</i> channels at full for a centred
        /// sound. A centred sound is therefore 6.02 dB quieter through <c>Apply3D</c>, and only 3.10 dB of that
        /// is recoverable, because <see cref="SoundEffectInstance.Volume"/> throws above 1. A sound at the edge
        /// of the field loses nothing (both laws write [0, 1] hard over), so the shift is position-dependent and
        /// no single constant can undo it. If the effects end up sitting too low under the bed and the theme,
        /// the honest fix is the other end — <c>AMBIENCE_VOLUME</c>, <c>MUSIC_VOLUME</c>, <c>MENU_VOLUME</c> and
        /// <c>FANFARE_VOLUME</c> each times ~0.71 — and that is an ear's call, not arithmetic.
        /// </para>
        /// </summary>
        private const float BASE_VOLUME = 1f;

        /// <summary>
        /// What the sounds that never reach an emitter are trimmed by. Exactly the old <see cref="BASE_VOLUME"/>,
        /// and that is the point: the popper, the UI and the other dry cues still play through the platform's
        /// centre-hot pan law, so undoing the lift above leaves them at precisely the level they were authored
        /// and heard at. Without it they would be the only thing in the game to get 3.10 dB <i>louder</i> while
        /// everything else dropped.
        /// </summary>
        private const float NON_SPATIAL_TRIM = 0.7f;

        /// <summary>
        /// The player's volume settings (master × effects), 1 for the authored mix. Written by the host when a
        /// settings row changes. A gain on the <b>next</b> play rather than on sounds already in flight — the
        /// <see cref="FireworkDuck"/> reasoning, and nothing here sounds long enough for the difference to be
        /// heard.
        /// <para>
        /// The spatial sounds do now have handles that could be turned down mid-flight (see
        /// <see cref="VoiceRing"/>), so the reason this stays a next-play gain has changed even though the
        /// behaviour has not: walking 32 burst voices every frame to write a volume that is almost always the
        /// same one is exactly the per-frame work the render-hygiene rules forbid, for a difference that lasts
        /// as long as one report.
        /// </para>
        /// </summary>
        public float Gain { get; set; } = 1f;

        //What every play site multiplies by: the authored level under the player's setting.
        private float Level => BASE_VOLUME * Gain;

        /// <summary>
        /// What the <b>weather's</b> one-shots multiply by instead of <see cref="Level"/> — the thunder and
        /// the eruption's boom (#219, #223). The host sets it to master × the <b>ambience</b> row.
        /// <para>
        /// <b>They are atmosphere, not feedback, and the row is the whole difference.</b> Every other sound in
        /// this file answers something the player did — a shot, a landing, a release, a menu press — and rides
        /// the effects row with it. Thunder answers nothing: it is the scene making a noise at itself, on a
        /// clock the player cannot touch, exactly like the bed under it. A player who turns the atmosphere
        /// down has said something about weather, and chaining these to the effects row would leave the sky
        /// rumbling over a silenced gun.
        /// </para>
        /// </summary>
        public float WeatherGain { get; set; } = 1f;

        /// <summary>
        /// How much of their normal level the fireworks play at, 1 for full. Ducked while a fanfare is
        /// sounding, because the two arrive at the same moment and the reports are broadband and loud enough
        /// to bury a tune underneath them — a bang is an event and the fanfare is the point, so the bang gives
        /// way. Set per frame by the host from <c>GameMusic.IsFanfarePlaying</c>.
        /// <para>
        /// A gain on the <b>next</b> play rather than on the ones already sounding: a burst is short enough that
        /// ducking only what has yet to start is indistinguishable from ducking everything, and the alternative
        /// is a per-frame walk over every voice in the burst ring — see <see cref="Gain"/>.
        /// </para>
        /// </summary>
        public float FireworkDuck { get; set; } = 1f;

        /// <summary>What the fireworks drop to while a fanfare plays.</summary>
        public const float FIREWORK_DUCKED = 0.35f;

        private const int SAMPLE_RATE = 44100;

        //The menu's own sounds, well under the game's: a press is confirmation, not an event. The tick is far
        //quieter still, because a held direction walks the list and the tick repeats with every step.
        private const float UI_CLICK_VOLUME = 0.4f;
        private const float UI_TICK_VOLUME = 0.16f;

        //The star cue sits above the click: it is the reward the level was played for, not a menu noise, and it
        //plays over a stopped world with nothing else sounding.
        private const float STAR_VOLUME = 0.55f;
        private const float STAR_FINAL_LIFT = 1.15f;

        //The gun refusing a shot (#431) sits above a menu press — it answers a trigger pulled in play and has to be
        //heard over the level's own sound — and well under the shot it replaces, because it is a "no", not an event.
        private const float SHOT_REFUSED_VOLUME = 0.5f;

        //The barrel meeting its stop (#811) just under the refusal: it answers a push the player makes again and again, not
        //a trigger pulled, and its beats sit in the mids where the ear is keen, so it needs no more than the low "no" does
        private const float AIM_STOP_VOLUME = 0.45f;

        //A streak breaking (#845) under the aim stop: it rides over a landing's thud or a miss and must never bury it, and
        //its notes sit in the mids where the ear is keen. A lost x3 plays at STREAK_BREAK_LOW_LEVEL of a lost cap's level,
        //so the cap is the louder as well as the longer (StreakBreakSynth plays a note per unit of the multiplier lost)
        private const float STREAK_BREAK_VOLUME = 0.4f;
        private const float STREAK_BREAK_LOW_LEVEL = 0.6f;

        //The last three shots (#1292): a step over the aim stop and the broken streak, which answer something the player did, because
        //this one has to reach a player whose mind is on the next shot; under a shot's own crack and the result's fanfares
        private const float LAST_SHOTS_VOLUME = 0.55f;

        //A new best's glitter and chord (#926): above the earlier star chimes (STAR_VOLUME) and a hair under the last one's
        //(STAR_VOLUME x STAR_FINAL_LIFT) it sounds over, because it is the moment the page is celebrating and not one
        //more step of the count, and under the victory fanfare it plays beside
        private const float NEW_BEST_VOLUME = 0.6f;

        //The big top's celebration (#1401): both play under the victory fanfare, which is the point of the moment, so the jets, two
        //seconds of texture, sit well below it and the puff, one breath, a little over the jets
        private const float SPARK_JETS_VOLUME = 0.42f;
        private const float CONFETTI_PUFF_VOLUME = 0.55f;

        //The cavern's (#1402), under the same fanfare: the ring is the moment itself, the swarm is four seconds of texture under it.
        //How loud all four stand is these and the peaks their synths render them at, which are not the usual 0.9
        private const float CRYSTAL_RING_VOLUME = 0.55f;
        private const float SWARM_RISE_VOLUME = 0.38f;

        private readonly SoundEffect _shoot;

        //The generated sound effects (#482): Sfx/<name>.ogg beside the executable, written by Tools/MusicBake --sfx from
        //a render the owner chose, decoded at load and put through the bake's own loudness law and voices. A file that
        //is not there leaves the procedural bake standing, so the folder can be emptied sound by sound. The landing's
        //signal is kept, because its rows are baked per material, lazily (PrepareLanded).
        private const string SFX_DIRECTORY = "Sfx";
        private readonly float[] _landedSfx;

        //Where on the landing's colour ladder the generated file plays as rendered: the middle of thirteen, so the ends
        //sit one octave either way of it rather than two octaves up
        private const int LANDED_SFX_ROOT_TYPE = 7;

        /// <summary>The gun or a power-up refusing what the player asked (#431, #1008); see <see cref="PlayShotRefused"/>.</summary>
        private readonly SoundEffect _shotRefused;

        /// <summary>Balls going into water (#1419): the takes of one ball's plop, and the one splash of many. Recordings alone, each null
        /// when its file is missing: see <see cref="PlaySplash"/>.</summary>
        private readonly SoundEffect[] _splashOne = new SoundEffect[SplashRule.TAKES];
        private readonly SoundEffect _splashMany;
        private readonly VoiceRing[] _splashOneRings = new VoiceRing[SplashRule.TAKES];
        private readonly VoiceRing _splashManyRing;
        private readonly SplashRule _splashRule = new();

        /// <summary>The barrel pressed into its stop (#811); see <see cref="AimStopSynth"/>.</summary>
        private readonly SoundEffect _aimStop;

        /// <summary>The big top's celebration of a won level (#1401): its jets of cold sparks and its puffs of confetti; see <see cref="CircusShowSynth"/>.</summary>
        private readonly SoundEffect _sparkJets, _confettiPuff;

        /// <summary>The cavern's (#1402): its crystals ringing and its fireflies climbing; see <see cref="CavernShowSynth"/>.</summary>
        private readonly SoundEffect _crystalRing, _swarmRise;

        /// <summary>The last three shots (#1292); see <see cref="LastShotsSynth"/>.</summary>
        private readonly SoundEffect _lastShots;

        /// <summary>
        /// The Cut's own pair (#767): the round in the bore charging, and the slice as it severs a storey. Each is
        /// <c>Sfx/cut-charge.ogg</c> or <c>Sfx/cut-slice.ogg</c> when there is one, and <see cref="CutSynth"/>'s bake
        /// otherwise, which is what ships: the bake is the sound until a recording is chosen.
        /// </summary>
        private readonly SoundEffect _cutCharge, _cutSlice, _toolDisarm;
        private readonly VoiceRing _cutChargeRing, _cutSliceRing, _toolDisarmRing;

        /// <summary>A streak breaking (#845), one per multiplier that can be lost, indexed by it (0 and 1 left empty); see <see cref="StreakBreakSynth"/>.</summary>
        private readonly SoundEffect[] _streakBreak;

        /// <summary>A new best striking onto the result page (#926); see <see cref="NewBestSynth"/>.</summary>
        private readonly SoundEffect _newBest;

        //[style][type]: what a ball of that material in that colour sounds like landing (#314). A row is baked
        //on demand by PrepareLanded and then kept for the life of the process — see that method for why this is
        //not the whole 10 x 13 cross product built at startup, and why it is not built at play time either.
        private readonly SoundEffect[][] _landed;
        private readonly SoundEffect _release;

        /// <summary>Ice breaking (#329) — the first sound a <c>BallKind</c> had of its own.</summary>
        private readonly SoundEffect _iceBreak;
        private readonly SoundEffect _ceilingStep;

        /// <summary>
        /// The blue step's own sound (#726): the glass coming down to feed a tall level. See
        /// <see cref="PlayCeilingStep"/> and <see cref="CeilingFeedSynth"/>.
        /// </summary>
        private readonly SoundEffect _ceilingFeed;

        //Which buffer each step speaks, as the [ceiling] line names it: the recording, or the bake standing in for a missing
        //file. Set once at load, so the line costs no string per step.
        private readonly string _ceilingStepCue;
        private readonly string _ceilingFeedCue;

        /// <summary>The net cutting the cluster that reached the line (#434) — the loss's one sound.</summary>
        private readonly SoundEffect _lineLoss;

        /// <summary>
        /// The net touching a ball that has only swung onto it (#669) — cut from the loss's own signal, so the two are
        /// heard as one laser, and short, because a touch the line forgives is not the level ending.
        /// </summary>
        private readonly SoundEffect _lineTouch;

        //The hum under a lost level's page (#702): its two loops and their voices, and how far up it stands
        private readonly SoundEffect _lineHumA, _lineHumB;
        private SoundEffectInstance _lineHumVoiceA, _lineHumVoiceB;
        private float _lineHumPresence;
        private bool _lineHumHeld;

        //The rescue window's hold on the same loops, and how much of the window is gone (#1334, HoldLineCutting)
        private bool _lineCuttingHeld;
        private float _lineCuttingSpent;
        //What the hum last sounded at while it was wanted: a hum let go fades from there, so a cluster cut free is heard
        //letting go over LINE_HUM_FADE_OUT_SECONDS rather than dropping at once to the page's quieter hum and its pitch
        private float _lineHumLevel = LINE_HUM_LEVEL, _lineHumPitch;

        /// <summary>A bomb going off (#389) — until then it sounded exactly like a big release.</summary>
        private readonly SoundEffect _blast;
        private readonly SoundEffect _fireworkLaunch;
        private readonly SoundEffect _fireworkBurst;
        private readonly SoundEffect _partyPopper;
        private readonly SoundEffect _snore;

        /// <summary>The impossible shot's wormhole (#230): the swirl tearing open, and the pop it shuts with.</summary>
        private readonly SoundEffect _wormholeOpen;
        private readonly SoundEffect _wormholePop;
        private readonly SoundEffect _uiClick;
        private readonly SoundEffect _starEarned;

        //The weather's own two one-shots (#219, #223). They are not feedback — nothing the player did causes
        //either — so they are billed to the ambience row and not to the effects one; see WeatherGain.
        private readonly SoundEffect _thunder;
        private readonly SoundEffect _eruption;
        private readonly Random _random = new();

        //The voices the five positional sounds are spoken through — one ring per buffer, every instance built
        //here and reused for the life of the process. Sizes are in RING SIZES below.
        private readonly VoiceRing _shootRing;
        private readonly VoiceRing[][] _landedRings;
        private readonly VoiceRing _releaseRing;

        /// <inheritdoc cref="_iceBreak"/>
        private readonly VoiceRing _iceBreakRing;
        private readonly VoiceRing _ceilingRing;
        private readonly VoiceRing _ceilingFeedRing;
        private readonly VoiceRing _lineLossRing;

        //The cut that is sounding and the pitch it was struck at, for the slowed beat's drag (#1330, SlowLineLoss)
        private SoundEffectInstance _lineLossVoice;
        private float _lineLossPitch;
        private readonly VoiceRing _lineTouchRing;

        /// <inheritdoc cref="_blast"/>
        private readonly VoiceRing _blastRing;
        private readonly VoiceRing _launchRing;
        private readonly VoiceRing _burstRing;

        //The volley's count ticks on a platform whose voices run out (#1077); null elsewhere, where they are fire-and-forget
        private readonly VoiceRing _volleyTickRing;

        /// <inheritdoc cref="_wormholeOpen"/>
        private readonly VoiceRing _wormholeOpenRing;
        private readonly VoiceRing _wormholePopRing;

        //The eruption is PLACED (the crater is somewhere), so it needs a ring. The thunder is not — the deck
        //is the whole sky in that scene — so it plays straight off its buffer, like the party popper.
        private readonly VoiceRing _eruptionRing;

        //The ears and the mouth: one of each for the whole process, mutated in place and never re-newed. There
        //is exactly one camera in the game, so there is exactly one listener.
        private readonly AudioListener _listener = new();
        private readonly AudioEmitter _emitter = new();

        //The listener's basis, kept beside it because Speak needs it every time and AudioListener stores only
        //what X3DAudio wants. Rebuilt once a frame by UpdateListener.
        private Vector3 _listenerForward = Vector3.Forward;
        private Vector3 _listenerRight = Vector3.Right;
        private Vector3 _listenerUp = Vector3.Up;

        //False until the camera has been posed at least once — see UpdateListener.
        private bool _listenerValid;

        #region Ring sizes

        //How many voices each sound gets. Every one of these is a measured peak of CONCURRENT sounds, not a
        //guess, and the failure mode of being short is the ring cutting its own oldest voice short (audible,
        //recoverable) rather than dropping a sound (neither) — see VoiceRing.Take.

        //A shot is 0.65 s and nothing limits the fire rate: Shoot() is edge-triggered off the key, the mouse
        //and the pad trigger alike, so four voices covers anything up to ~6 shots a second, which is faster
        //than the gun can be usefully aimed.
        private const int SHOOT_VOICES = 4;

        //A landing is 0.30 s and there is one ring PER BALL TYPE, so three each is three simultaneous landings
        //of the same colour — well past what a single shot can cause.
        private const int LANDED_VOICES = 3;

        //One voice a plop's take and one for the splash of many: SplashRule brings a take back only after the others, and a
        //second splash of many only after the first has ended (SplashRule.MOST_VOICES, held over the shipped files by SplashRuleTests)
        private const int SPLASH_VOICES = 1;

        //A release is 0.6 s and only one group can come loose per landing.
        private const int RELEASE_VOICES = 3;

        //Ice breaks at most once per landing too (#329) — every block a group thaws is spoken as ONE break,
        //because it IS one event: the group leaving. Two, not three, because unlike a release it cannot
        //overlap itself: a second landing cannot resolve while the first is still in flight.
        private const int ICE_BREAK_VOICES = 2;

        //Balls going into water (#1419): Sfx/splash-one-1.ogg to -4 and Sfx/splash-many.ogg, every take at one loudness, and
        //the levels they play at, measured as played beside the sounds they follow (docs/game-feedback/sound-effects.md)
        private const string SPLASH_ONE_SFX = "splash-one-", SPLASH_MANY_SFX = "splash-many", SPLASH_ONE_CUE = "splash-one";
        private const float SPLASH_ONE_RMS = 0.07f, SPLASH_MANY_RMS = 0.07f, SPLASH_CEILING = 0.98f;
        private const float SPLASH_ONE_VOLUME = 0.55f, SPLASH_MANY_VOLUME = 0.7f;

        //The ceiling's step (#500), the red one: a step is one event and the next is shots away, so two voices cover a
        //queued step landing on the last one's tail. Quiet by design — it says "look up" under the music and never
        //competes with a shot.
        private const string CEILING_STEP_SFX = "ceiling-step";
        private const int CEILING_VOICES = 2;
        private const float CEILING_LEVEL = 0.5f;

        //The blue step's own sound (#726): a feed bringing a tall level's column back down.
        //Until #726 it was the red step's bass recording at 0.35, and on the owner's monitor speakers, which carry almost
        //nothing under 200 Hz, it was not heard at all. Its own sound is in the mids, so a LOWER level than that is far
        //more audible: measured as played (A-weighted, loudest 400 ms, through a 250 Hz high-pass standing in for the
        //monitor), 12 dB over the old blue step and 9 dB over the red one, yet 5.5 dB under both the 10-ball release a feed
        //usually follows and the shot (docs/game-feedback/ceiling-and-floor-alarms.md).
        //Three voices because a feed is QUEUED: a band that goes can owe several steps, which come down a hold apart
        //(CeilingDescent's CEILING_STEP_HOLD) while the recording lasts a second.
        private const string CEILING_FEED_SFX = "ceiling-feed";
        private const int CEILING_FEED_VOICES = 3;
        private const float CEILING_FEED_LEVEL = 0.25f;

        //The line's cut (#434): one voice, since there is exactly one loss, at most of the master — it is the
        //ending, and the one sound in the game that is meant to be louder than the shot that caused it
        private const int LINE_LOSS_VOICES = 1;
        private const float LINE_LOSS_LEVEL = 0.9f;

        //The net's touch (#669): a ball swung onto the line and back, which the line forgives (#239). One a swing at
        //most, and a swing takes the best part of a second, so two voices cover a touch landing on the last one's tail.
        //Well under the cut: it says "you are on the line", not "you lost".
        private const int LINE_TOUCH_VOICES = 2;
        private const float LINE_TOUCH_LEVEL = 0.5f;

        //The line's hum under the result page (#702): the cut's held body, looped, while the net that ended the level
        //stays lit there (#614). A continuous layer, so authored QUIET - the ambience's first build buried the music
        //and had to be cut to a quarter. Measured through a loopback of the game's output: the level's music plays at
        //about -23 dBFS, and the defeat piece is a sting that is over within seconds, after which this is the page's
        //only sound - so it sat some 12 dB under the music (at 0.12 it stood level with it, which is not a hum). The
        //owner's verdict was "louder" (2026-10-04), and he listens on a monitor's built-in speakers, which carry little
        //under 300 Hz: so the loops are voiced up into the mids (VoiceLineHum, about +10 dB between 300 Hz and 4 kHz at
        //the same loudness) and the level goes from 0.03 to 0.04, about +2.5 dB on any speakers. It comes up over the
        //second the net takes to settle from its flare to its pulse, so it takes over from the cut's own release rather
        //than starting on top of it, and goes in a quarter of a second when the page is left.
        private const float LINE_HUM_LEVEL = 0.04f;
        private const float LINE_HUM_FADE_IN_SECONDS = 1.0f;
        private const float LINE_HUM_FADE_OUT_SECONDS = 0.25f;

        //The net cutting through the rescue window (#1334): the same loops, held while the cluster is under the line and
        //the player has seconds to cut it free - an alarm, so above the music (the hum stood level with it at 0.12) and
        //under the touch that opened it and the cut that ends a loss. In within a moment, and higher as the window runs
        //out, by LINE_CUTTING_RISE octaves at its end, so the time left is heard without a number on the screen.
        private const float LINE_CUTTING_LEVEL = 0.25f;
        private const float LINE_CUTTING_FADE_IN_SECONDS = 0.15f;
        private const float LINE_CUTTING_RISE = 0.4f;

        //A blast's report is 1.8 s, and a chain sets one off per link a CHAIN_STAGGER apart (Blasts) — so one
        //landing wants as many voices at once as its chain is long. Five is the longest chain one landing sets
        //off in the campaign (Sill, Paroxysm); eight is that with room, and it is the effect's own slot count, so
        //every blast that can be drawn at once can also be heard at once.
        private const int BLAST_VOICES = 8;   //Blasts.MAX_BLASTS

        //The whistle is 0.55 s, and it is the OPENING BARRAGE that sizes this rather than the steady state: at
        //the start of a display every shell slot is free, so shells go up at INTERVAL_OPENING (~14 a second)
        //until the slots run out, not at the recycling rate the display settles into. Simulated over the real
        //schedule, the peak is ten whistles at once — and twelve voices let all ten SOUND at once, which at
        //0.08 apiece summed to 0.8 of a burst, in the 1–2.6 kHz band the ear hears best: the very "chorus of
        //kettles" the level was chosen to avoid, and what the owner heard as the whoosh drowning the display
        //(#498). Four voices cap the stack: the fifth launch steals the oldest whistle, which in a barrage is
        //the one nobody can pick out anyway, and four at LAUNCH_LEVEL sum to well under what ONE old whistle was.
        private const int LAUNCH_VOICES = 4;

        //A launch heard from the crowd, not the pad (#498): 0.08 was already "far under the report", and with
        //the barrage stacking ten of them it was not. 0.012 is −16 dB on each, so the capped stack of four sits
        //well under where a single one used to.
        private const float LAUNCH_LEVEL = 0.012f;

        //A report is 2.6 s, and during the barrage all MAX_SHELLS shells report inside one such window — so the
        //peak is the shell count itself, by construction. Its margin is already slightly NEGATIVE: a shell slot
        //can free and refire in RISE_MIN + LIFE_MIN = 2.52 s, inside the 2.6 s report, so in the worst case a
        //report loses its last ~80 ms — which is reverb tail, under everything else in a barrage, and inaudible.
        //A longer burst bake or a shorter shell life eats into real sound, silently. (The recorded report, #482,
        //is a 4 s file whose sound is over in under two: a boom and a short tail, see "The sound".)
        private const int BURST_VOICES = 32;   //Fireworks.MAX_SHELLS

        //What the display may hold of a platform whose voices run out (#1077, Android's 32; VoiceBudget.Share): ten
        //reports and two whistles, so the fanfare, the volley and the result page keep their voices without having to
        //take one. The ring then cuts its own oldest report early, which in a barrage is a boom's tail, and a phone's
        //speaker plays little of a boom (96 % of it is under 200 Hz).
        private const int BURST_SHARE = 10, LAUNCH_SHARE = 2;

        //The volley's count ticks there (#1077): up to forty a second, each the star chime (0.8 s, twice that an octave
        //down), so fire-and-forget they could fill every voice the phone has. Six voices keep every tick's onset, which
        //is the count, and cut the oldest one's ring.
        private const int VOLLEY_TICK_SHARE = 6;

        //The burst's loudness and its softening (#552). The report used to take 0.30 RMS, the bake's own figure, and
        //with a voice per shell that stacked into a pounding wall: measured through a replica of the display's
        //schedule (scratch harness, K-weighted after BS.1770), the stream after the fanfare ran at −4.8 LUFS short-
        //term with its mix peaking +6.6 dBFS — 15 LU over a theme as it plays and clipping the output. At 0.10 the
        //drive is ×2.6 rather than ×6.8 and no sample reaches the tanh's knee, so the boom is scaled, not bent. The
        //low-pass (fourth order at 300 Hz) takes the knock above the boom off; the fade-in rounds the click at its
        //head. See BurstCrowding for the other half: how many of them there are.
        private const float BURST_TARGET_RMS = 0.10f;
        private const float BURST_SOFTEN_HZ = 300f;
        private const float BURST_FADE_IN_SECONDS = 0.008f;

        //A boom is 5.0 s and the volcano stages one burst per period (19 s by default), so two would do. Three
        //is the margin for a config tuned faster in the editor's live panel, which is a thing that happens.
        private const int ERUPTION_VOICES = 3;

        #endregion

        /// <param name="working">
        /// Called now and then while the sounds are made, for the startup's loading screen to draw a frame (#1329): the whole
        /// is half a second on the desktop, one call long. Null for none.
        /// </param>
        public ProceduralAudio(Action working = null)
        {
            //THE PLATEAU, SET ONCE. X3DAudio's own attenuation is a 1/d curve past the emitter's curve scaler,
            //and at the default scaler of 1 a landing 28 units out would come back 29 dB down — which is
            //precisely what VolumeForDistance's floor and the burst's near-flat term were written to avoid.
            //Measured: at this scaler the output matrix sums to exactly 1.0000 from 0 to 500 units and in every
            //direction, so the hardware contributes placement and NOTHING ELSE and every distance law in this
            //file survives verbatim. It is a plateau radius rather than an off switch (the curve does bite, at
            //20 000 units), and varying it per source would quietly put an inverse-square curve back on top of
            //ours — which is why it is written here, once, and nowhere else.
            SoundEffect.DistanceScale = DISTANCE_PLATEAU;

            //Doppler is refused, not merely unused. No velocity is ever written, so the factor would be 1
            //anyway — but the lens is not a head: the ADS lean moves it at ~140 units a second, 40 % of the
            //speed of sound, and the orbit at ~28. A listener velocity would detune everything sounding the
            //instant the player leans in or holds a turn, which is an artifact of a camera and not a sound.
            SoundEffect.DopplerScale = 0f;

            _shoot = FromSfxOrBake("shoot", BakeShoot, targetRms: 0.27f, ceiling: 0.98f);

            //The landings are the one family of sounds that is not baked here: they are (colour x material)
            //since #314, and a LEVEL NAMES ONE MATERIAL, so the row that level needs is the only one worth
            //having. PrepareLanded fills one; the vinyl's is filled now because it is what everything
            //unauthored plays, and because a first level should not pay for its row.
            _landed = new SoundEffect[BallStyleCount][];
            _landedRings = new VoiceRing[BallStyleCount][];
            _landedSfx = TryLoadSfx("landed");
            PrepareLanded(BallStyle.Beach);
            working?.Invoke();

            _release = FromSfxOrBake("release", BakeRelease);
            _iceBreak = BakeIceBreak();
            for (int take = 0; take < _splashOne.Length; take++)
                _splashOne[take] = FromSfxOrSilence(SPLASH_ONE_SFX + (take + 1), SPLASH_ONE_RMS);
            _splashMany = FromSfxOrSilence(SPLASH_MANY_SFX, SPLASH_MANY_RMS);
            //The ceiling's two steps (#500, #726), each saying which of its file and its bake it took, for the [ceiling] line
            _ceilingStep = FromSfxOrBake(CEILING_STEP_SFX, BakeCeilingStep, out _ceilingStepCue);
            _ceilingFeed = FromSfxOrBake(CEILING_FEED_SFX, () => ToSoundEffect(CeilingFeedSynth.Render(SAMPLE_RATE)),
                out _ceilingFeedCue);
            //The cut and its touch (#669) from ONE signal, so the touch is the same laser heard briefly: the file
            //through the report law FromSfxOrBake would give it, or the bake's own signal when there is no file.
            float[] lineLoss = TryLoadSfx("line-loss");
            if (lineLoss != null) Loudness(lineLoss, targetRms: 0.22f, ceiling: 0.98f);
            else lineLoss = BakeLineLoss();
            _lineLoss = ToSoundEffect(lineLoss);
            _lineTouch = ToSoundEffect(LineTouchFrom(lineLoss));
            _lineHumA = ToSoundEffect(LineHumFrom(lineLoss, LINE_HUM_A_FROM_SECONDS, LINE_HUM_A_SECONDS, LINE_HUM_A_CROSSFADE_SECONDS));
            _lineHumB = ToSoundEffect(LineHumFrom(lineLoss, LINE_HUM_B_FROM_SECONDS, LINE_HUM_B_SECONDS, LINE_HUM_B_CROSSFADE_SECONDS));
            working?.Invoke();
            _blast = BakeBlast();
            _fireworkLaunch = BakeFireworkLaunch();
            _fireworkBurst = FromSfxOrBake("firework-burst", BakeFireworkBurst, targetRms: BURST_TARGET_RMS, ceiling: 0.99f,
                prepare: SoftenReport);
            _partyPopper = BakePartyPopper();
            _snore = BakeSnore();
            _wormholeOpen = BakeWormholeOpen();
            _wormholePop = BakeWormholePop();
            _uiClick = BakeUiClick();
            _shotRefused = BakeShotRefused();
            _aimStop = ToSoundEffect(AimStopSynth.Render(SAMPLE_RATE));
            _lastShots = ToSoundEffect(LastShotsSynth.Render(SAMPLE_RATE));
            _sparkJets = ToSoundEffect(CircusShowSynth.RenderJets(SAMPLE_RATE));
            _confettiPuff = ToSoundEffect(CircusShowSynth.RenderPuff(SAMPLE_RATE));
            _crystalRing = ToSoundEffect(CavernShowSynth.RenderRing(SAMPLE_RATE));
            _swarmRise = ToSoundEffect(CavernShowSynth.RenderSwarm(SAMPLE_RATE));
            working?.Invoke();

            //The Cut's charge and slice (#767), each a recording when one is in Sfx and its bake otherwise
            _cutCharge = FromSfxOrBake("cut-charge", () => ToSoundEffect(CutSynth.RenderCharge(SAMPLE_RATE)));
            _toolDisarm = ToSoundEffect(CutSynth.RenderDisarm(SAMPLE_RATE));
            _cutSlice = FromSfxOrBake("cut-slice", () => ToSoundEffect(CutSynth.RenderSlice(SAMPLE_RATE)));
            working?.Invoke();

            //One per multiplier a streak can lose: a handful of short buffers, baked here with the rest so a break never
            //waits on its synthesis
            _streakBreak = new SoundEffect[ScoreKeeper.MaxMultiplier + 1];
            for (int lost = 2; lost <= ScoreKeeper.MaxMultiplier; lost++)
                _streakBreak[lost] = ToSoundEffect(StreakBreakSynth.Render(SAMPLE_RATE, lost));

            //The result page's NEW BEST (#926): one short buffer, baked here with the rest so the word's landing never waits on its synthesis
            _newBest = ToSoundEffect(NewBestSynth.Render(SAMPLE_RATE));
            _starEarned = BakeStarEarned();
            _thunder = BakeThunder();
            _eruption = BakeEruption();

            //The voices, all of them, here — an XAudio2 source voice apiece and a few ms of load. The popper,
            //the thunder and the dry cues need none: they never reach an emitter.
            //Each with what it is worth when the platform's voices run out (#1077, VoiceClass) and its name in the
            //[audio] line that says so.
            _shootRing = new VoiceRing(_shoot, SHOOT_VOICES, VoiceClass.Play, "shot");
            _releaseRing = new VoiceRing(_release, RELEASE_VOICES, VoiceClass.Play, "release");
            _iceBreakRing = new VoiceRing(_iceBreak, ICE_BREAK_VOICES, VoiceClass.Play, "ice-break");
            for (int take = 0; take < _splashOne.Length; take++)
                if (_splashOne[take] != null)
                    _splashOneRings[take] = new VoiceRing(_splashOne[take], SPLASH_VOICES, VoiceClass.Play, SPLASH_ONE_CUE);
            if (_splashMany != null) _splashManyRing = new VoiceRing(_splashMany, SPLASH_VOICES, VoiceClass.Play, SPLASH_MANY_SFX);
            _ceilingRing = new VoiceRing(_ceilingStep, CEILING_VOICES, VoiceClass.Event, "ceiling-step");
            _ceilingFeedRing = new VoiceRing(_ceilingFeed, CEILING_FEED_VOICES, VoiceClass.Event, "ceiling-feed");
            _lineLossRing = new VoiceRing(_lineLoss, LINE_LOSS_VOICES, VoiceClass.Event, "line-loss");
            _lineTouchRing = new VoiceRing(_lineTouch, LINE_TOUCH_VOICES, VoiceClass.Event, "line-touch");
            _blastRing = new VoiceRing(_blast, BLAST_VOICES, VoiceClass.Play, "blast");
            _launchRing = new VoiceRing(_fireworkLaunch, VoiceBudget.Share(LAUNCH_VOICES, LAUNCH_SHARE), VoiceClass.Crowd, "firework-launch");
            _burstRing = new VoiceRing(_fireworkBurst, VoiceBudget.Share(BURST_VOICES, BURST_SHARE), VoiceClass.Crowd, "firework-burst");
            _eruptionRing = new VoiceRing(_eruption, ERUPTION_VOICES, VoiceClass.Play, "eruption");

            //Only where voices run out: elsewhere the ticks stay fire-and-forget, as many as the volley asks
            if (VoiceBudget.Tight) _volleyTickRing = new VoiceRing(_starEarned, VOLLEY_TICK_SHARE, VoiceClass.Crowd, "volley-tick");

            //One Cut a level (#213), so a voice each is plenty; two for the slice, for powerups=cut:n runs
            _cutChargeRing = new VoiceRing(_cutCharge, 1, VoiceClass.Play, "cut-charge");
            _toolDisarmRing = new VoiceRing(_toolDisarm, 1, VoiceClass.Play, "tool-disarm");
            _cutSliceRing = new VoiceRing(_cutSlice, 2, VoiceClass.Play, "cut-slice");

            //One hole at a time (Wormhole), so one voice each
            _wormholeOpenRing = new VoiceRing(_wormholeOpen, 1, VoiceClass.Play, "wormhole-open");
            _wormholePopRing = new VoiceRing(_wormholePop, 1, VoiceClass.Play, "wormhole-pop");
        }

        /// <summary>
        /// The shot leaving the barrel, spoken from the <paramref name="muzzle"/> the ball and the launch smear
        /// are spawned at — so the crack, the round and the streak cannot disagree about where the shot left.
        /// <para>
        /// Its level is deliberately <b>flat</b>, with no distance term: the gun is the player's own hardware
        /// rather than something happening out in the scene, and walking it in and out with W/S must not make
        /// the game's most frequent sound swell and duck. The muzzle sits a dozen-odd units dead ahead of the
        /// lens, so what the placement buys is the barrel's swing — a small, honest drift off centre as the gun
        /// is turned, and nothing more.
        /// </para>
        /// </summary>
        public void PlayShoot(Vector3 muzzle)
        {
            Speak(_shootRing, muzzle, NEAR_WIDEN, Level, NextPitch(0.12f));
        }

        /// <summary>
        /// Bakes the thirteen landing sounds for one material and builds their voices (#314). Call it wherever a
        /// level's <see cref="BallStyle"/> becomes known — a row already baked returns at once, so calling it per
        /// level is free after the first time that material is played.
        /// <para>
        /// <b>Why a row at a time rather than the whole cross product.</b> Ten materials times thirteen colours
        /// is 130 buffers and, at <see cref="LANDED_VOICES"/> apiece, 390 XAudio2 source voices — of which one
        /// level can ever sound thirteen. Baked lazily, a session pays for the one or two materials it actually
        /// plays and holds the 39 voices it always held.
        /// </para>
        /// <para>
        /// <b>And why not lazily at play time.</b> Baking a row is ~13 x 0.2–0.8 s of synthesis plus its reverb;
        /// doing it on the first landing of a level would spend that inside the frame that answers a shot, which
        /// is the one frame in the game that must not stall. <see cref="PlayLanded"/> still falls back to baking
        /// a row nobody prepared — once, ever, per material — because a silent landing is worse than a hitch,
        /// but the caller is expected to have asked at load.
        /// </para>
        /// </summary>
        public void PrepareLanded(BallStyle style)
        {
            int row = (int)style;
            if (row < 0 || row >= BallStyleCount || _landed[row] != null) return;

            LandedMaterial material = MaterialFor(style);

            SoundEffect[] effects = new SoundEffect[BallTypes.Count + 1];      //indexed by BallType value; slot 0 unused
            VoiceRing[] rings = new VoiceRing[effects.Length];

            for (int type = 1; type <= BallTypes.Count; type++)
            {
                effects[type] = _landedSfx != null ? LandedFromSfx(type, material) : BakeLanded(type, material);
                rings[type] = new VoiceRing(effects[type], LANDED_VOICES, VoiceClass.Play, "landing");
            }

            //Rings before effects, so a row is never visible half-built: PlayLanded reads _landed[row] as its
            //own guard, and the two arrays are only ever published together.
            _landedRings[row] = rings;
            _landed[row] = effects;
        }

        /// <summary>
        /// A ball snapping into the lattice. The <paramref name="type"/> selects a tone (one per colour) and the
        /// <paramref name="style"/> selects what it is made of (#314), and the sound is spoken from the cell it
        /// stuck to, so a hit on the left of the field is heard on the left.
        /// <para>
        /// It stays at the solved cell rather than following the ball's own settling glide, and the level still
        /// falls off with the <b>true</b> distance to a floor — the widening below moves the stereo image and
        /// never the loudness.
        /// </para>
        /// </summary>
        public void PlayLanded(BallType type, BallStyle style, Vector3 world)
        {
            int row = (int)style;
            if (row < 0 || row >= BallStyleCount) return;

            //The load-time bake missed this material. See PrepareLanded: a hitch once is the lesser fault.
            if (_landed[row] == null) PrepareLanded(style);

            int index = (int)type;
            if (index < 1 || index >= _landed[row].Length || _landedRings[row][index] == null) return;

            float volume = VolumeForDistance(DistanceTo(world)) * Level;

            //The jitter must stay under half the ladder's whole-tone step (1/12 octave) less a margin the ear
            //can still tell apart, or two neighbouring colours' notes could meet or swap: at the old 0.1 the
            //±1.2-semitone wobble overlapped the 2-semitone step and a low green could land under a high red.
            //It is a fraction of the note and so survives PitchScale unchanged.
            Speak(_landedRings[row][index], world, NEAR_WIDEN, volume, NextPitch(0.06f));
        }

        /// <summary>
        /// A group coming loose (#46): the lattice's snap and the freed balls popping away, one after another.
        /// <paramref name="count"/> is how many balls were cut — matched and orphaned together — and it scales
        /// the sound the way the firework burst's <c>size</c> does: a bigger release is louder and a shade
        /// deeper, which is the whole of how the ear tells a great shot from a good one before the score says
        /// so. Silent path for zero is the caller's business: a plain attach plays only the landing.
        /// </summary>
        /// <remarks>
        /// Spoken from the cell that broke and left there, deliberately, rather than following the group down:
        /// over the 0.6 s the sound lasts the freed balls fall under two units, straight down — and the stereo
        /// image is a horizontal bearing, which height does not enter at all. Tracking it would cost a held
        /// voice and an <c>Apply3D</c> every frame for a difference that cannot be heard.
        /// </remarks>
        public void PlayRelease(Vector3 world, int count)
        {
            //What counts as a FULL-SIZE release: well past this the sound has nothing more to say by getting
            //louder still. Deliberately independent of the drop cinematic's bar, which is a level's own best
            //(DropTrigger.MustBeatBestBy) — the ear has no history, and a fifteen-ball collapse should sound
            //the same whether or not the camera decided it was the biggest one yet.
            const float FULL_COUNT = 15f;
            float size = MathHelper.Clamp(count / FULL_COUNT, 0f, 1f);

            float volume = (0.45f + 0.45f * size) * VolumeForDistance(DistanceTo(world));

            Speak(_releaseRing, world, NEAR_WIDEN, MathHelper.Clamp(volume * Level, 0f, 1f),
                MathHelper.Clamp(NextPitch(0.06f) - size * 0.12f, -1f, 1f));
        }

        /// <summary>
        /// Ice breaking (#329). <paramref name="count"/> is how many blocks this landing thawed and it scales
        /// the sound the way the release's does: more ice is louder and a shade deeper. Silent at zero, which
        /// is nearly every landing.
        /// <para>
        /// <b>One voice for the whole break, however many blocks it was</b>, and that is a ruling rather than
        /// a shortcut. What the player did is clear a group; the ice that opened is one consequence of it, and
        /// nine separate cracks a few milliseconds apart is a noise burst rather than nine events — the ear
        /// cannot count them and would only hear the thing get louder, which is exactly what the count term
        /// does honestly.
        /// </para>
        /// </summary>
        /// <remarks>
        /// Spoken from the landing cell rather than from the ice, on <see cref="PlayRelease"/>'s reason: the
        /// blocks a group thaws are its own neighbours and so within a ball or two of it, which is well inside
        /// what a horizontal stereo image can separate at the stand-off a level is played from.
        /// </remarks>
        public void PlayIceBreak(Vector3 world, int count)
        {
            //What counts as a FULL break. Far lower than the release's fifteen because ice comes in ones and
            //twos: a group rarely touches more than four blocks, and past that the sound has nothing more to
            //say by getting louder still.
            const float FULL_COUNT = 4f;
            float size = MathHelper.Clamp(count / FULL_COUNT, 0f, 1f);

            //Under the release it arrives with, deliberately: see BakeIceBreak on why this is separated by
            //register and not by level.
            float volume = (0.30f + 0.30f * size) * VolumeForDistance(DistanceTo(world));

            Speak(_iceBreakRing, world, NEAR_WIDEN, MathHelper.Clamp(volume * Level, 0f, 1f),
                MathHelper.Clamp(NextPitch(0.08f) - size * 0.10f, -1f, 1f));
        }

        /// <summary>
        /// A bomb going off (#389), spoken from where its body was. <paramref name="size"/> (0…1) is how much the
        /// blast took, and it scales the report the way the release's count does: bigger is louder and a shade
        /// deeper.
        /// <para>
        /// <b>One report per blast, and a chain is a run of them</b>, staggered link by link by the caller
        /// (<c>Blasts</c>) — the opposite ruling to the ice, whose blocks are one event and are spoken as one. A
        /// chain IS several events: each bomb goes off where it stands, and hearing them go is what says a chain.
        /// </para>
        /// <para>
        /// It takes over from the release for the balls a blast took (see <c>GameplayScreen.OnBallLanded</c>). A
        /// landing that completes a group <i>and</i> sets a bomb off still plays both, and the blast is meant to
        /// bury the release there rather than sit politely beside it: the first bake kept the two apart by
        /// register — its debris above the release's pops, as the ice does — and what that bought was a bomb heard
        /// as a glass breaking. See <see cref="RenderBlast"/>.
        /// </para>
        /// <para>
        /// <b>Near-flat with distance, and at full level.</b> It first took a landing's falloff and a size term
        /// starting at 0.72, which put a bomb at the cluster's stand-off at about 60 % — under the gun's own shot,
        /// which plays flat at full level. The loudest event of a level cannot be quieter than the most frequent
        /// one. The distance term is the firework's kind now, which only separates near from far.
        /// </para>
        /// </summary>
        /// <param name="link">How far down its chain this blast is (<c>Detonation.Link</c>); every link past the
        /// first plays at <see cref="BLAST_CHAIN_LEVEL"/>.</param>
        public void PlayBlast(Vector3 world, float size, int link)
        {
            float distance = DistanceTo(world);
            float volume = (0.88f + 0.12f * size) * (0.85f + 0.15f * MathHelper.Clamp(1f - distance / 120f, 0f, 1f));

            if (link > 0) volume *= BLAST_CHAIN_LEVEL;

            Speak(_blastRing, world, NEAR_WIDEN, MathHelper.Clamp(volume * Level, 0f, 1f),
                MathHelper.Clamp(NextPitch(0.05f) - size * 0.12f, -1f, 1f));
        }

        /// <summary>
        /// What a chain's later links play at, as a fraction of the first (#389). Five full-level reports inside a
        /// third of a second sum past full scale in the mix and clip, and what a chain has to say is "again, and
        /// again" rather than the same peak five times over.
        /// </summary>
        private const float BLAST_CHAIN_LEVEL = 0.72f;

        /// <summary>
        /// A shell leaving the ground: the rising whistle, spoken from the point it was fired from. Pitched a little
        /// each time and, because a whistle is a near-pure tone, pitched <i>widely</i> — two shells going up
        /// together on the same note read as one loud shell rather than as two.
        /// </summary>
        public void PlayFireworkLaunch(Vector3 world)
        {
            //FAR under the report. The bang is the event; the launch only says one is coming, and with a shell
            //going up every fraction of a second anything audible enough to identify turns the display into a
            //chorus of kettles. At this level it is a texture — the sense that something went up — rather than
            //a sound the ear stops to listen to. See LAUNCH_LEVEL and LAUNCH_VOICES for how the barrage stacks.
            Speak(_launchRing, world, SKY_WIDEN, LAUNCH_LEVEL * Level * FireworkDuck, NextPitch(0.3f));
        }

        /// <summary>
        /// A shell going off. <paramref name="size"/> (0…1) is how big the burst is: it drives the volume and,
        /// inversely, the pitch — a big shell is a deeper, louder report, which is the whole of how the ear
        /// tells a large firework from a small one at a distance. <paramref name="crowd"/> is how many reports
        /// have gone off lately, the caller's decaying count — see <see cref="BurstCrowding"/>.
        /// </summary>
        public void PlayFireworkBurst(Vector3 world, float size, float crowd)
        {
            //A near-flat distance term. A firework IS far away — that is what it is for — so falling off the
            //way a landing does would make every burst a whisper; this only separates the near from the far.
            float distance = DistanceTo(world);
            float volume = (0.85f + 0.15f * size) * (0.8f + 0.2f * MathHelper.Clamp(1f - distance / 260f, 0f, 1f));

            //And the crowd: see BurstCrowding.
            volume *= BurstCrowding(crowd);

            Speak(_burstRing, world, SKY_WIDEN, MathHelper.Clamp(volume * Level * FireworkDuck, 0f, 1f),
                MathHelper.Clamp(NextPitch(0.12f) - size * 0.28f, -1f, 1f));
        }

        /// <summary>
        /// What a report is turned down by when others went off just before it (#552): 1/√(1 + <paramref name="crowd"/>),
        /// where the crowd is <c>Fireworks</c>' count of recent reports decaying over <c>Fireworks.REPORT_CROWD_SECONDS</c>.
        /// <para>
        /// <b>A voice per shell made the display's loudness its launch rate.</b> The reports sum in power, so the opening
        /// barrage (about thirteen a second) ran some 10 LU over a lone report's loudest moment and the steady phase (about
        /// six) some 7 — measured on the replica — and each of those is a boom, so what the ear got was pounding. Under this law the power of the stream stays
        /// near one report's however dense the sky is, while a lone shell after a quiet spell still lands at full level:
        /// the display's density is <i>seen</i>, not heard as a louder and louder drum.
        /// </para>
        /// </summary>
        public static float BurstCrowding(float crowd) => 1f / MathF.Sqrt(1f + MathF.Max(0f, crowd));

        /// <summary>
        /// The party popper that opens the celebration: one dry crack of paper and confetti, centred — and
        /// centred by construction rather than by arithmetic, since it never reaches an emitter. Deliberately
        /// close where the shells are big and wet, which is what makes the shells read as distant.
        /// </summary>
        public void PlayPartyPopper()
        {
            VoiceBudget.TryPlay(_partyPopper, 0.9f * Level * NON_SPATIAL_TRIM, NextPitch(0.08f), 0f, VoiceClass.Event, "party-popper");
        }

        /// <summary>
        /// The big top's jets of cold sparks (#1401), for as long as they burn: a dry sputter, unplaced because the jets stand all
        /// round the tub and the lens among them.
        /// </summary>
        public void PlaySparkJets()
        {
            VoiceBudget.TryPlay(_sparkJets, SPARK_JETS_VOLUME * Level * NON_SPATIAL_TRIM, NextPitch(0.04f), 0f, VoiceClass.Event, "spark-jets");
        }

        /// <summary>The big top's crown letting go a puff of confetti (#1401), unplaced: it is straight overhead, and stereo has no up.</summary>
        public void PlayConfettiPuff()
        {
            VoiceBudget.TryPlay(_confettiPuff, CONFETTI_PUFF_VOLUME * Level * NON_SPATIAL_TRIM, NextPitch(0.08f), 0f, VoiceClass.Event, "confetti-puff");
        }

        /// <summary>The cavern's crystals ringing as they flare (#1402), unplaced: they stand all round the lake. ⚠ Never off its
        /// pitch: it is in the fanfare's key, and plays under it.</summary>
        public void PlayCrystalRing()
        {
            VoiceBudget.TryPlay(_crystalRing, CRYSTAL_RING_VOLUME * Level * NON_SPATIAL_TRIM, 0f, 0f, VoiceClass.Event, "crystal-ring");
        }

        /// <summary>The cavern's swarm of fireflies leaving and climbing (#1402), unplaced and in key as the ring is.</summary>
        public void PlaySwarmRise()
        {
            VoiceBudget.TryPlay(_swarmRise, SWARM_RISE_VOLUME * Level * NON_SPATIAL_TRIM, 0f, 0f, VoiceClass.Event, "swarm-rise");
        }

        /// <summary>
        /// One breath of the sleeping gun (#230): a soft snore on the way in and a sigh on the way out, once a breath
        /// while nobody touches the level. Unplaced — the gun is in front of the lens, and a nap has no direction
        /// worth hearing. Quiet on purpose, well under a landing: it repeats every few seconds for as long as the
        /// player is away, which makes it a sustained layer rather than an event, and those are the sounds that
        /// grate first when they are pitched like one.
        /// </summary>
        public void PlaySnore()
        {
            VoiceBudget.TryPlay(_snore, SNORE_LEVEL * Level * NON_SPATIAL_TRIM, NextPitch(0.06f), 0f, VoiceClass.Play, "snore");
        }

        /// <summary>How loud a snore plays, against the party popper's 0.9 — see <see cref="PlaySnore"/>.</summary>
        private const float SNORE_LEVEL = 0.22f;

        /// <summary>
        /// The impossible shot's wormhole tearing open (#230), spoken from where it hangs: a cartoon dive of a tone
        /// into a low swirling drone. Warm and round rather than a sci-fi zap — the owner's rule for this game's
        /// sounds is pleasant over credible (bass, no hiss, no grit), and this one is a joke.
        /// </summary>
        public void PlayWormholeOpen(Vector3 world)
        {
            Speak(_wormholeOpenRing, world, NEAR_WIDEN, MathHelper.Clamp(WORMHOLE_OPEN_LEVEL * Level, 0f, 1f), NextPitch(0.05f));
        }

        /// <summary>The wormhole snapping shut (#230): one round bloop, the party popper's size and nowhere near its crack.</summary>
        public void PlayWormholePop(Vector3 world)
        {
            Speak(_wormholePopRing, world, NEAR_WIDEN, MathHelper.Clamp(WORMHOLE_POP_LEVEL * Level, 0f, 1f), NextPitch(0.08f));
        }

        //Against the party popper's 0.9: the opening is a sustained swirl, so it sits under the pop that ends it
        private const float WORMHOLE_OPEN_LEVEL = 0.6f;
        private const float WORMHOLE_POP_LEVEL = 0.8f;

        /// <summary>
        /// A strike's thunder, <paramref name="distance"/> world units away and <paramref name="size"/> (0…1)
        /// as big as the flash that threw it (#219). Called by <c>SceneEventSounds</c> once the sound has had
        /// time to travel; the delay is the caller's, because the delay is the whole of what says "far".
        /// <para>
        /// <b>Unplaced, and that is the scene's own geometry rather than a shortcut.</b> A strike goes off
        /// inside a cloud cell somewhere out in a deck that surrounds and underlies the arena, and by the time
        /// its sound has spread over that deck and back off it there is no direction left in it — which is
        /// what real thunder is, and why one is felt rather than pointed at. Placing it would give the sky a
        /// left and a right that swing as the player turns.
        /// </para>
        /// <para>
        /// Distance is spent on the LEVEL and the PITCH rather than on a delay here: a far strike is quieter
        /// and duller, because the air takes the top off it long before it takes the body. The near end is
        /// still not a crack — <c>StormFlashCenter</c> holds every strike out past the clearing on purpose —
        /// so one roll covers the whole range.
        /// </para>
        /// </summary>
        public void PlayThunder(float distance, float size)
        {
            float near = MathHelper.Clamp(1f - distance / 700f, 0f, 1f);

            float volume = (0.32f + 0.42f * size) * (0.45f + 0.55f * near);

            VoiceBudget.TryPlay(_thunder, MathHelper.Clamp(volume * WeatherGain * NON_SPATIAL_TRIM, 0f, 1f),
                MathHelper.Clamp(-0.34f + 0.42f * near + NextPitch(0.06f), -1f, 1f), 0f, VoiceClass.Play, "thunder");
        }

        /// <summary>
        /// The volcano's boom, from the crater it came out of and <paramref name="size"/> (0…1) as hard as the
        /// burst that threw it (#223, deferred there so it would land with #219's thunder and share this one
        /// mechanism). Called once the sound has crossed the flank; the delay is the caller's.
        /// <para>
        /// <b>Placed, where the thunder is not</b>, and for the mirror-image reason: an eruption has a
        /// <i>somewhere</i>. The cone stands off in one direction and stays there, so a boom that comes from
        /// it tells the player where to look — which is most of what a scene event is for.
        /// </para>
        /// </summary>
        public void PlayEruption(Vector3 world, float size)
        {
            //The firework burst's near-flat law, for its reason: the crater IS far away — a couple of hundred
            //units, by the cone's own config — so a landing's falloff would make every burst a whisper.
            float distance = DistanceTo(world);
            float volume = (0.34f + 0.42f * size) * (0.55f + 0.45f * MathHelper.Clamp(1f - distance / 600f, 0f, 1f));

            Speak(_eruptionRing, world, SKY_WIDEN, MathHelper.Clamp(volume * WeatherGain, 0f, 1f),
                MathHelper.Clamp(NextPitch(0.07f) - size * 0.24f, -1f, 1f));
        }

        /// <summary>
        /// A menu entry being pressed — mouse, pad or keyboard, every path plays this one (#46).
        /// <para>
        /// The three UI sounds are the one group that stays fire-and-forget and unplaced on purpose: the menu
        /// lives at the player's hand, not out in the scene, and the backdrop behind it is orbiting the very
        /// camera a listener would be posed from — so an emitter here would make the game's own clicks sweep
        /// left and right with the scenery.
        /// </para>
        /// </summary>
        public void PlayUiClick()
        {
            VoiceBudget.TryPlay(_uiClick, UI_CLICK_VOLUME * Level * NON_SPATIAL_TRIM, NextPitch(0.03f), 0f, VoiceClass.Event, "ui-click");
        }

        /// <summary>
        /// The focus cursor stepping an entry: the click's own buffer pitched up — faster playback is also a
        /// shorter sound, which is what a step wants — and much quieter (see <see cref="UI_TICK_VOLUME"/>).
        /// </summary>
        public void PlayUiTick()
        {
            VoiceBudget.TryPlay(_uiClick, UI_TICK_VOLUME * Level * NON_SPATIAL_TRIM, 0.55f + NextPitch(0.03f), 0f, VoiceClass.Event, "ui-tick");
        }

        /// <summary>Backing out — Escape or B: the click pitched down, so leaving sounds lower than entering.</summary>
        public void PlayUiBack()
        {
            VoiceBudget.TryPlay(_uiClick, UI_CLICK_VOLUME * Level * NON_SPATIAL_TRIM, -0.3f + NextPitch(0.03f), 0f, VoiceClass.Event, "ui-back");
        }

        /// <summary>
        /// The gun refusing what the player asked: a cutter aimed where the Cut may not strike, and a power-up's key pressed
        /// while it cannot act. It answered the elevation clamp (#431) until #1008 made a shot aimed too high fire along the
        /// clamp instead. Unplaced and dry like
        /// the UI's sounds, for the reason <see cref="BakeShotRefused"/> gives, but billed to the effects row with the
        /// gun: it answers a trigger the player pulled in play. A small pitch nudge only, so it stays one recognisable
        /// "no" however often it is asked.
        /// </summary>
        public void PlayShotRefused()
        {
            VoiceBudget.TryPlay(_shotRefused, SHOT_REFUSED_VOLUME * Level * NON_SPATIAL_TRIM, NextPitch(0.02f), 0f, VoiceClass.Event, "shot-refused");
        }

        /// <summary>
        /// The barrel meeting its stop (#811), once as the player's push into the elevation clamp goes full: two short
        /// technical beats, the second lower, an "uh-uh" (<see cref="AimStopSynth"/>). The sibling of
        /// <see cref="PlayShotRefused"/> - the refusal's figure an octave up and tighter, so the two read as one family
        /// saying two things: pressing into the stop says "uh-uh", pulling the trigger there says no - and dry and unplaced
        /// for the same reason: it is the player's own hand being told, not an event out in the scene. The refusal's own
        /// small pitch nudge: a signal keeps its pitch.
        /// </summary>
        public void PlayAimStop()
        {
            VoiceBudget.TryPlay(_aimStop, AIM_STOP_VOLUME * Level * NON_SPATIAL_TRIM, NextPitch(0.02f), 0f, VoiceClass.Event, "aim-stop");
        }

        /// <summary>
        /// A ball going into the sea, the lagoon, the cavern's lake or the meadow's pond (#1419), told of every one of them:
        /// <see cref="SplashRule"/> says whether it is heard as a plop, starts the one splash of many, or adds nothing to what is already
        /// sounding. Heard from where it went in, on the screen or off it, and falling off with the distance as a landing does.
        /// </summary>
        /// <param name="time">Seconds of the ball's own world, which stand under a pause (<see cref="SplashRule.Enter"/>).</param>
        /// <param name="speed">How fast the ball was falling, world units a second.</param>
        /// <returns>What the rule started, for the run's log.</returns>
        public SplashStart PlaySplash(Vector3 world, float speed, float time)
        {
            SplashStart start = _splashRule.Enter(time, speed, world);
            if (start.Sound == SplashSound.None) return start;

            bool many = start.Sound == SplashSound.Many;
            VoiceRing ring = many ? _splashManyRing : _splashOneRings[start.Take];
            if (ring != null)
                Speak(ring, start.At, NEAR_WIDEN,
                    MathHelper.Clamp((many ? SPLASH_MANY_VOLUME : SPLASH_ONE_VOLUME) * start.Level * VolumeForDistance(DistanceTo(start.At)) * Level, 0f, 1f),
                    start.Pitch);
            return start;
        }

        /// <summary>A new level's world, and its clock from zero: what went into the water before is forgotten.</summary>
        public void ForgetSplashes() => _splashRule.Reset();

        /// <summary>
        /// The round in the bore turning into a cutter (#767): a saw spooling up to a bright "ting" (<see cref="CutSynth"/>),
        /// spoken from the <paramref name="muzzle"/> the round sits behind and flat with distance, as the shot is: it is the
        /// gun answering the player's own hand. The refusal's small pitch nudge, so the rise keeps its shape.
        /// </summary>
        public void PlayCutCharge(Vector3 muzzle)
        {
            Speak(_cutChargeRing, muzzle, NEAR_WIDEN, MathHelper.Clamp(CUT_CHARGE_VOLUME * Level, 0f, 1f), NextPitch(0.02f));
        }

        /// <summary>
        /// An armed tool taken back out of the round (#1277): the charge's blade running down (<see cref="CutSynth.RenderDisarm(int)"/>),
        /// from the <paramref name="muzzle"/> as the charge is spoken and a little under it. The Prism's and the Cut's
        /// alike, as the charge is both tools' for now.
        /// </summary>
        public void PlayToolDisarm(Vector3 muzzle)
        {
            Speak(_toolDisarmRing, muzzle, NEAR_WIDEN, MathHelper.Clamp(TOOL_DISARM_VOLUME * Level, 0f, 1f), NextPitch(0.02f));
        }

        /// <summary>
        /// A cutter severing a storey (#767): the blade's zing and its long ring over a warm thump (<see cref="CutSynth"/>),
        /// spoken from where it struck. <paramref name="size"/> (0 to 1) is how much the cut freed: bigger is louder and a
        /// shade deeper, the release's and the report's rule. Near-flat with distance and near full level, the bomb's law
        /// (<see cref="PlayBlast"/>): the player's one chosen strike of the level cannot be quieter than the gun that fired it.
        /// </summary>
        public void PlayCutSlice(Vector3 world, float size)
        {
            float distance = DistanceTo(world);
            float volume = (0.82f + 0.18f * size) * (0.85f + 0.15f * MathHelper.Clamp(1f - distance / 120f, 0f, 1f));

            Speak(_cutSliceRing, world, NEAR_WIDEN, MathHelper.Clamp(volume * Level, 0f, 1f),
                MathHelper.Clamp(NextPitch(0.03f) - size * 0.08f, -1f, 1f));
        }

        //The charge's level: under the shot that fires the round (full level), over the aim stop (it is an event, not a nudge)
        private const float CUT_CHARGE_VOLUME = 0.7f;

        //The disarm's: an answer to a key, not an event, so under the charge it undoes
        private const float TOOL_DISARM_VOLUME = 0.5f;

        /// <summary>
        /// A streak of <paramref name="lost"/> breaking (#845): a short run of struck notes falling, one per unit of the
        /// multiplier lost (<see cref="StreakBreakSynth"/>), so a lost cap is longer, and louder by
        /// <see cref="STREAK_BREAK_LOW_LEVEL"/>, than a lost ×3. Dry and unplaced like the aim stop: it answers the
        /// readout in the corner, not a place in the scene. The refusal's small pitch nudge, so the run keeps its key.
        /// </summary>
        public void PlayStreakBreak(int lost)
        {
            if (lost < 2) return;

            //A lost x3 (a severity of a half) at the low level, a lost cap at full, in proportion between
            int index = Math.Min(lost, _streakBreak.Length - 1);
            float above = Math.Clamp(BS3D.Screens.StreakCues.Severity(lost) * 2f - 1f, 0f, 1f);
            float level = STREAK_BREAK_LOW_LEVEL + (1f - STREAK_BREAK_LOW_LEVEL) * above;

            SoundEffect run = _streakBreak[index];
            if (run != null)
                VoiceBudget.TryPlay(run, STREAK_BREAK_VOLUME * level * Level * NON_SPATIAL_TRIM, NextPitch(0.02f), 0f, VoiceClass.Event, "streak-break");
        }

        /// <summary>
        /// The last three shots (#1292): one note struck three times (<see cref="LastShotsSynth"/>), with the toast that says so. Dry
        /// and unplaced like the aim stop: it is said to the player and comes from nowhere in the scene.
        /// </summary>
        public void PlayLastShots() =>
            VoiceBudget.TryPlay(_lastShots, MathHelper.Clamp(LAST_SHOTS_VOLUME * Level * NON_SPATIAL_TRIM, 0f, 1f), 0f, 0f,
                VoiceClass.Event, "last-shots");

        /// <summary>
        /// The result page's NEW BEST striking (#926): a rising glitter of bells landing on a chord (<see cref="NewBestSynth"/>), on the frame the
        /// word lands. Dry and unplaced like the star chimes it follows, and in their key, with a small pitch nudge.
        /// </summary>
        public void PlayNewBest() =>
            VoiceBudget.TryPlay(_newBest, MathHelper.Clamp(NEW_BEST_VOLUME * Level * NON_SPATIAL_TRIM, 0f, 1f), NextPitch(0.01f), 0f,
                VoiceClass.Event, "new-best");

        /// <summary>
        /// One of the unused balls counted (#881), <paramref name="progress"/> of the way through the volley: the star chime,
        /// quiet, its pitch climbing with the count.
        /// </summary>
        public void PlayVolleyTick(float progress)
        {
            //The star chime, quiet and climbing: from an octave under its A5 to a fifth over it across the volley, so the count
            //is heard rising as the figure does, in the band the owner's monitor speakers carry (it is the result page's chime)
            float semitones = MathHelper.Lerp(-12f, 7f, MathHelper.Clamp(progress, 0f, 1f));
            float pitch = MathHelper.Clamp(semitones / 12f + NextPitch(0.01f), -1f, 1f);
            float volume = MathHelper.Clamp(VOLLEY_TICK_VOLUME * Level * NON_SPATIAL_TRIM, 0f, 1f);

            //Where voices run out, from a ring of its own share (#1077): never placed, so its Pan is the centre's
            if (_volleyTickRing != null)
            {
                if (_volleyTickRing.HeldOff) return;

                SoundEffectInstance voice = _volleyTickRing.Take();
                voice.Pan = 0f;
                voice.Volume = volume;
                voice.Pitch = pitch;
                _volleyTickRing.Play(voice);
                return;
            }

            VoiceBudget.TryPlay(_starEarned, volume, pitch, 0f, VoiceClass.Crowd, "volley-tick");
        }

        /// <summary>The unused balls' count (#881): a tick each, quieter than a star, as many as thirty a second.</summary>
        private const float VOLLEY_TICK_VOLUME = 0.3f;

        /// <summary>
        /// One star of the result screen's rating landing (#139), <paramref name="index"/> counted from 0 of
        /// <paramref name="total"/> earned. Unplaced like the other UI sounds, and for the same reason.
        /// <para>
        /// <b>The run rises, which is what makes a rating something you HEAR being counted</b> rather than the
        /// same note four times. Unlike the release's pops this one is deliberately a TONE rather than a noise
        /// gesture.
        /// </para>
        /// <para>
        /// <b>#158 tuned it to the fanfare, and #613 took that back.</b> A fixed 880 Hz root stepping by ~2.3
        /// semitones was in no key at all; #158 made the run a major triad and shifted it into the sounding
        /// fanfare's key. The owner's ruling (#613) is that the fanfare has had its moment before the stars
        /// begin, so the run now keeps one fixed key of its own — the caller's <c>CHIME_TRIAD</c>, over this
        /// buffer's A5 — and the triad stays.
        /// </para>
        /// </summary>
        /// <param name="semitones">
        /// How far off the baked A5 to sound it — the caller's chord tone (the result page's rising triad,
        /// #613; the tutorial's praise sounds the root). <b>Clamped to ±12 by the platform</b>:
        /// <c>SoundEffect.Play</c>'s pitch is in octaves over −1…1, so a caller must keep its own arithmetic
        /// inside an octave rather than assume any offset can be reached.
        /// </param>
        public void PlayStarEarned(int index, int total, float semitones)
        {
            float pitch = MathHelper.Clamp(semitones / 12f + NextPitch(0.015f), -1f, 1f);

            //The last star of the run lands a shade louder — an arrival rather than one more step. It is the
            //only thing that separates the fourth star of a four-star clear from the third of a three.
            float volume = STAR_VOLUME * (index == total - 1 ? STAR_FINAL_LIFT : 1f);

            VoiceBudget.TryPlay(_starEarned, MathHelper.Clamp(volume * Level * NON_SPATIAL_TRIM, 0f, 1f), pitch, 0f, VoiceClass.Event, "star");
        }

        #region Where the ear is, and where the sound is

        /// <summary>
        /// Poses the listener from the camera. Called once a frame by the host, unconditionally — the fireworks
        /// and the menu both make noise with no session standing, so the ears cannot belong to the session.
        /// <para>
        /// <b>The lens's own shaken pose</b>, so a report heard while the camera is being knocked about agrees
        /// with the frame it is drawn in. The forward axis is recovered from the target, which for the game's
        /// camera <i>is</i> the post-shake view direction by construction.
        /// </para>
        /// <para>
        /// <b>The up axis is crossed from WORLD up rather than taken from the camera</b>, and that is a decision
        /// rather than an oversight. It costs nothing audible — the largest roll the game produces, the drop
        /// cinematic's dutch tilt, moves a sound at the edge of the field by hundredths of a decibel, because
        /// the stereo image is a horizontal bearing — and it buys two things: the soundfield can never be left
        /// tipped by a roll the camera is still carrying from a screen the player has since left, and the basis
        /// stays the one the HUD's cluster profile is built on.
        /// </para>
        /// </summary>
        public void UpdateListener(ICamera camera)
        {
            Vector3 position = camera.Position;
            Vector3 toTarget = camera.Target - position;

            float length = toTarget.Length();
            if (length <= 1e-4f) return;

            Vector3 forward = toTarget / length;

            //The same basis GameplayScreen builds its cluster profile on: right-handed, crossed against world
            //up, with a fallback for a lens pointed straight down its own up axis.
            Vector3 right = Vector3.Cross(forward, Vector3.Up);
            right = right.LengthSquared() > 1e-6f ? Vector3.Normalize(right) : Vector3.Right;
            Vector3 up = Vector3.Normalize(Vector3.Cross(right, forward));

            //A NaN or an infinity reaching X3DAudio silences the WHOLE audio graph — every voice, permanently,
            //with no exception raised and no way back. So the pose is gated: anything that is not finite leaves
            //the last good one standing rather than being written.
            if (!Finite(position) || !Finite(forward) || !Finite(up)) return;

            _listener.Position = position;
            _listener.Forward = forward;

            //X3DAudio does NOT normalise the orientation it is handed and does not validate it either: an up
            //vector of the wrong length silently skews the whole image, and a degenerate one collapses it to
            //dead centre. The normalisation above is load-bearing — do not "simplify" the cross product away.
            _listener.Up = up;

            _listenerForward = forward;
            _listenerRight = right;
            _listenerUp = up;

            //Only now. Until the camera has been posed once — the first Update of a run, where it still holds
            //its default degenerate pose — there is no trustworthy place to hear from, and Speak plays centred.
            _listenerValid = true;
        }

        /// <summary>
        /// Plays a sound <b>at a place</b>: takes a voice from <paramref name="ring"/>, puts the emitter where
        /// the sound is and hands the pair to X3DAudio.
        /// <para>
        /// <b>The call order is the whole of its correctness.</b> <c>Apply3D</c> writes the voice's output
        /// matrix <i>and</i> its frequency ratio, so the pitch must be set <b>after</b> it or every random
        /// nudge and every size-encoded offset in this file is silently wiped. <c>Volume</c> is a separate
        /// setting and is safe anywhere. <c>Pan</c> must <b>never</b> be written on a placed voice: it writes
        /// the same matrix <c>Apply3D</c> does, so one assignment throws the placement away. The fallback below
        /// writes it precisely because there is <i>no</i> placement to throw away yet — with no listener there
        /// is nothing to place against, and Pan is the only way left to address that matrix.
        /// </para>
        /// <para>
        /// Nothing resets a reused voice's matrix between plays, so <c>Apply3D</c> is re-applied on every take
        /// rather than only when the position has moved — a slot replayed without it would sound at the
        /// <i>previous</i> event's position.
        /// </para>
        /// </summary>
        private SoundEffectInstance Speak(VoiceRing ring, Vector3 world, float widen, float volume, float pitch)
        {
            if (ring.HeldOff) return null;

            SoundEffectInstance voice = ring.Take();

            if (!_listenerValid)
            {
                //No trustworthy pose yet — which today means the first frame of a run and nothing else, since
                //_listenerValid is latched once and never cleared. Pan is the only way to address the output
                //matrix before there is a listener to place against, and it centres the sound; the trim matches
                //the centre-hot law it restores, see NON_SPATIAL_TRIM. If _listenerValid is ever made
                //resettable, note that this branch would then be reached with a placement already on the slot,
                //which Pan does happen to overwrite — but that is not why it is written here.
                voice.Pan = 0f;
                voice.Volume = MathHelper.Clamp(volume * NON_SPATIAL_TRIM, 0f, 1f);
                voice.Pitch = MathHelper.Clamp(pitch, -1f, 1f);
                ring.Play(voice);
                return voice;
            }

            //A coincident emitter is safe (it comes back as an even spread); a non-finite one is not — see the
            //gate in UpdateListener for what a NaN costs.
            _emitter.Position = Finite(world) ? Placed(world, widen) : _listener.Position;

            //A capture recording its sound notes where in the stereo image the voice stands (#1179): the emitter's offset along
            //the listener's right over its distance, which is what X3DAudio's stereo matrix comes from
            if (Capture.CaptureSounds.Recording)
            {
                Vector3 to = _emitter.Position - _listener.Position;
                float distance = to.Length();
                Capture.CaptureSounds.Place(voice, distance > 1e-4f ? Vector3.Dot(to, _listenerRight) / distance : 0f);
            }

            voice.Volume = MathHelper.Clamp(volume, 0f, 1f);

            //OpenAL (GamePi, #790) places a voice only while it holds a source, which it takes at Play: placed first,
            //as below, every sound there played centred. Its placement leaves the pitch alone, so the pitch goes first.
            if (Platform.AudioBackend.PlacesAfterPlay)
            {
                voice.Pitch = MathHelper.Clamp(pitch, -1f, 1f);
                ring.Play(voice);
                voice.Apply3D(_listener, _emitter);
                return voice;
            }

            voice.Apply3D(_listener, _emitter);

            //After Apply3D, always. And still clamped to ±1, even though an instance would accept ten octaves
            //where Play's overload would not: this is the file where a pitch written as a multiplier once put
            //the entire game an octave sharp, and the guard rail that caught it is gone.
            voice.Pitch = MathHelper.Clamp(pitch, -1f, 1f);
            ring.Play(voice);
            return voice;
        }

        /// <summary>
        /// Where to put the emitter so the sound lands where the <i>ear</i> expects it. Two corrections, both
        /// applied in the listener's own frame and both to the bearing alone — the distance every caller
        /// attenuates by is taken from the true position, never from this.
        /// <list type="bullet">
        /// <item><b>The near field is widened</b> by <paramref name="widen"/>, by shortening the leg along the
        /// view axis. A cluster ten units across seen from thirty subtends about twenty degrees, so the honest
        /// bearing of a landing is <i>narrower</i> than the image the mix has had all along; without this the
        /// change would read as the stereo collapsing. Sources at or behind the lens pass through untouched,
        /// since dividing a negative forward leg would swing them through the listener.</item>
        /// <item><b>Overhead is folded towards the middle.</b> A stereo image carries a horizontal bearing and
        /// nothing else, so a shell almost directly above the lens has a bearing decided by a few units of
        /// horizontal offset — it would crack out of one speaker while the player is looking straight up at it.
        /// Scaling the sideways leg by the cosine of the elevation is what every height channel's downmix does,
        /// and it leaves anything near the horizon exactly where it is.</item>
        /// </list>
        /// </summary>
        private Vector3 Placed(Vector3 world, float widen)
        {
            Vector3 to = world - _listener.Position;

            float ahead = Vector3.Dot(to, _listenerForward);
            float side = Vector3.Dot(to, _listenerRight);
            float above = Vector3.Dot(to, _listenerUp);

            //Only ahead of the lens, and only when there is something to widen.
            if (widen > 1f && ahead > 0f) ahead /= widen;

            float length = to.Length();
            if (length > 1e-4f)
            {
                //cos(elevation) from sin, with no trigonometry: 1 on the horizon, 0 straight overhead.
                float sinElevation = MathHelper.Clamp(MathF.Abs(above) / length, 0f, 1f);
                side *= MathF.Sqrt(1f - sinElevation * sinElevation);
            }

            return _listener.Position + _listenerForward * ahead + _listenerRight * side + _listenerUp * above;
        }

        /// <summary>How far the sound is from the ear, in a straight line — the true distance, never the placed one.</summary>
        private float DistanceTo(Vector3 world) => Vector3.Distance(world, _listener.Position);

        /// <summary>Whether every component is a real number. The guard against a silent, permanent global mute.</summary>
        private static bool Finite(Vector3 v)
            => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

        #endregion

        /// <summary>Falls off gently with distance so a far landing is quieter but never inaudible.</summary>
        private static float VolumeForDistance(float distance)
        {
            const float MIN = 0.45f;
            const float FALLOFF = 60f;
            return MIN + (1f - MIN) * MathHelper.Clamp(1f - distance / FALLOFF, 0f, 1f);
        }

        /// <summary>
        /// A small random pitch offset for a play, so a burst of the same effect never sounds flat.
        /// <para>
        /// <b>Centred on ZERO, and that is not a detail.</b> <see cref="SoundEffect.Play(float, float, float)"/>
        /// takes its pitch as an offset in OCTAVES over −1…1, where 0 is the sound as baked and 1 is a full
        /// octave up. This used to return <c>1 + jitter</c> — written as if it were a frequency multiplier —
        /// which pinned every sound in the game at the top of that range: the shot, every landing, the whistle
        /// and the report all played <b>an octave above</b> what they were synthesized as. Everything sounded
        /// thin, toy-like and squeaky, and no amount of retuning the synthesis could have fixed it, because
        /// the synthesis was never what was wrong.
        /// </para>
        /// </summary>
        private float NextPitch(float amplitude) => (float)(_random.NextDouble() * 2.0 - 1.0) * amplitude;

        //How far a source may be before X3DAudio's own 1/d attenuation starts to bite. Enormous on purpose:
        //this is a PLATEAU, not an off switch, and it is what lets every distance law in this file survive the
        //move to positional audio unchanged. See the constructor for the measurement.
        private const float DISTANCE_PLATEAU = 10000f;

        //How much the near field's bearing is exaggerated — the cluster, the muzzle, a release. This replaces
        //PAN_FULL_WIDTH (18) and is the honest form of the same tuning: an angle is scale-invariant where a
        //sideways DISTANCE is not, which is why the old law needed a second constant for the sky and this does
        //not. At 1.9 the edge of the field lands within a fraction of a decibel of the image the mix has always
        //had. Set it to 1 for the plain geometric truth — which is narrower, and was tried.
        private const float NEAR_WIDEN = 1.9f;

        //And the sky's, which is none: a shell really is far out to one side, and the truth up there is already
        //wider than the old SKY_PAN_WIDTH (90) made it. Exaggerating it as well would blow the celebration open.
        private const float SKY_WIDEN = 1f;

        #region The signal chain

        /// <summary>
        /// The shot, layered like a real discharge rather than a single tone. A cannon going off is not one
        /// sound — it is a body of compressed air, the energy of the charge, the friction and the resistance —
        /// and each of those lives in a different part of the spectrum. This bakes five of them together so the
        /// shot reads as massive, present and exciting at <i>any</i> playback volume, which matters because a
        /// game is usually played quieter than a real cannon would be:
        /// <list type="bullet">
        /// <item><b>Boom</b> — a kick-drum pitch drop (150→60 Hz, fast) plus a low rumble. The weight: "boooom".
        /// Dominates the energy, and lives in the band ordinary speakers can reproduce.</item>
        /// <item><b>Zap</b> — a short buzzy sawtooth sweep (400→150 Hz). The energy of the charge itself: "vrrzzzzt".
        /// Adds midrange excitement that the boom alone does not have.</item>
        /// <item><b>Crackle</b> — high band-passed noise with a tremolo, trailing off. The air resistance and
        /// flying debris: "pšššchřchřchř". Crucially this sits in the 1.5–5 kHz band where the ear is most
        /// sensitive, so it keeps the shot audible and cutting even when the volume is turned down low.</item>
        /// <item><b>Thud</b> — the muzzle transient that opens the whole thing.</item>
        /// </list>
        /// Then a reverb tail so the layered report carries and decays like a discharge in a space.
        /// </summary>
        private SoundEffect BakeShoot()
        {
            const float duration = 0.65f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            //Layer 1 — the boom: a fast pitch drop, not a slow sweep. The pitch envelope is the heart of why
            //this reads as a cannon rather than a tube: it crashes down in the first 30 ms and then sustains,
            //so the ear hears an attack followed by a ring instead of a note sliding down.
            const float pitchDropTime = 0.030f;
            const float pitchStart = 150f, pitchEnd = 60f;
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;

                //Pitch falls exponentially over the attack window, then holds at the low note and lets it ring.
                float freq = t < pitchDropTime
                    ? pitchStart * MathF.Pow(pitchEnd / pitchStart, t / pitchDropTime)
                    : pitchEnd;

                phase += 2f * MathF.PI * freq / SAMPLE_RATE;

                //A couple of harmonics for body, but few and quiet: this is not a bright tone.
                float boom = MathF.Sin(phase) + 0.30f * MathF.Sin(2f * phase) + 0.10f * MathF.Sin(3f * phase);

                //A slow amplitude decay so the note rings out and booms rather than going "plick" and vanishing.
                float amp = MathF.Exp(-t * 5f);

                signal[i] += boom * 0.6f * amp;
            }

            //The boom's grit: white noise low-passed to 190 Hz, which is the band that turns the clean tone above
            //into an explosive "rrrmmm". This band is also what small speakers can reproduce, so the weight
            //survives on monitor speakers where a sub-bass would not.
            float[] rumble = LowPassArray(MakeNoiseArray(samples), 190f);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                signal[i] += rumble[i] * 0.55f * MathF.Exp(-t * 4.5f);
            }

            //Layer 2 — the zap: the energy of the charge itself, a short buzzy sawtooth sweep. A sawtooth built
            //additively (eight partials at 1/k) is what gives the buzzy "vrrzzzzt"; a sine here would just be
            //another tone. Kept short — a flash on top of the boom, not a drone — and modest in gain so it is an
            //accent that excites the midrange, never the main event.
            const float zapDuration = 0.09f;
            int zapSamples = Math.Min(samples, (int)(SAMPLE_RATE * zapDuration));
            float zapPhase = 0f;
            for (int i = 0; i < zapSamples; i++)
            {
                float t = (float)i / SAMPLE_RATE;

                //Another fast pitch drop, but in a higher register (400→150 Hz) so it reads as the charge's whine
                //rather than the body's thump.
                float freq = 400f * MathF.Pow(150f / 400f, t / zapDuration);
                zapPhase += 2f * MathF.PI * freq / SAMPLE_RATE;

                float saw = 0f;
                for (int k = 1; k <= 8; k++) saw += MathF.Sin(k * zapPhase) / k;

                //A 4 ms attack ramp then a fast decay: a zap, not a sustained note.
                float env = MathF.Exp(-t * 22f) * MathF.Min(1f, t / 0.004f);
                signal[i] += saw * 0.18f * env;
            }

            //Layer 3 — the crackle: the air resistance and debris, a high band-passed noise with a tremolo. This
            //is the layer that makes the shot cut through at low volume: it lives in the 1.5–5 kHz band where the
            //ear is most sensitive (Fletcher-Munson), so even quiet it reads as present and exciting. The tremolo
            //at ~45 Hz is what turns steady hiss into the "chřchř" crackle texture.
            float[] air = BandPass(MakeNoiseArray(samples), 1500f, 5000f);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                float tremolo = 0.55f + 0.45f * MathF.Sin(2f * MathF.PI * 45f * t);
                signal[i] += air[i] * 0.22f * tremolo * MathF.Exp(-t * 8f);
            }

            //Layer 4 — the muzzle thud: a short, low-cutoff noise burst that opens the whole thing, kept low so
            //it is a thud rather than the sharp click that made earlier passes read as cheap.
            AddNoiseBurst(signal, window: 0.05f, decay: 25f, gain: 1.0f, cutoff: 1200f);

            //Space: a longer reverb tail so the layered report carries and decays like a discharge in a space.
            ApplyReverb(signal, roomScale: 0.5f, wet: 0.34f, decay: 0.36f);

            //The cannon has the same shape as the firework's report — a crack over a body — so it takes the
            //same treatment and for the same reason: peak-normalising it to the muzzle transient is what kept
            //the boom underneath thin.
            Loudness(signal, targetRms: 0.27f, ceiling: 0.98f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// What a material does to a landing (#314). Every figure a <see cref="BakeLanded"/> has that is not the
        /// colour's note or the arena's room, in one place, so a material is one line of a table rather than a
        /// branch in the synthesis — and so an eleventh one is a row rather than an edit.
        /// <para>
        /// The three things the ear actually identifies a material by, in the order it uses them: <b>how long it
        /// rings</b> (wool is dead on contact, metal sings), <b>where its partials sit</b> (a struck bar's are
        /// inharmonic and beat, a wooden one's are harmonic and thicken), and <b>how bright and hard its contact
        /// is</b> (glass ticks, wool answers with a "pff"). Weight — the sub — is the fourth and it decides
        /// whether the thing has mass: a hollow shell has almost none, a lump of stone is mostly it.
        /// </para>
        /// </summary>
        private readonly struct LandedMaterial
        {
            //Multiplies the whole colour ladder. Small hard things ring high, heavy ones low; the STEP between
            //colours is untouched, which is what keeps the thirteen countable under every material.
            public readonly float PitchScale;

            //e^-t of this on the tone: the whole difference between a ring and a thud, and the figure the
            //buffer's own length is solved from.
            public readonly float RingDecay;

            //The two partials over the fundamental: how loud, and WHERE. Ratios of 2 and 3 are harmonic and
            //thicken the note into a body; anything irrational beats against the fundamental and reads as metal.
            public readonly float Partial2;
            public readonly float Partial3;
            public readonly float Ratio2;
            public readonly float Ratio3;

            //The sub an octave down: its share of the mix against the tone, and how fast it goes. This is MASS.
            public readonly float SubLevel;
            public readonly float SubDecay;

            //The contact itself: how long the noise burst lasts, how fast it dies, how loud it is, and what it
            //is low-passed to. The cutoff is the one the ear reads as HARDNESS.
            public readonly float ClickWindow;
            public readonly float ClickDecay;
            public readonly float ClickGain;
            public readonly float ClickCutoff;

            public LandedMaterial(float pitchScale, float ringDecay, float partial2, float partial3, float ratio2,
                float ratio3, float subLevel, float subDecay, float clickWindow, float clickDecay, float clickGain,
                float clickCutoff)
            {
                PitchScale = pitchScale;
                RingDecay = ringDecay;
                Partial2 = partial2;
                Partial3 = partial3;
                Ratio2 = ratio2;
                Ratio3 = ratio3;
                SubLevel = subLevel;
                SubDecay = subDecay;
                ClickWindow = clickWindow;
                ClickDecay = clickDecay;
                ClickGain = clickGain;
                ClickCutoff = clickCutoff;
            }
        }

        //How many materials there are. Off the enum itself, #152's lesson: a hand-pinned count is how a member
        //ends up existing everywhere except in the one array that has to be indexed by it.
        private static readonly int BallStyleCount = Enum.GetValues<BallStyle>().Length;

        /// <summary>
        /// What each material sounds like landing (#314). One row per <see cref="BallStyle"/>, each stated
        /// against the vinyl — which is the row that was there before this existed, unchanged, and is still what
        /// every unauthored map plays.
        /// <para>
        /// <b>Each is read off the material's own doc comment on <see cref="BallStyle"/> rather than invented
        /// here</b>, because those were written to say what the thing IS: the wool is "the soft one, and the only
        /// one", the bubble "a film around nothing", the marble "has mass", the metal "a turned, brushed alloy",
        /// the lava "a cooling lump". A sound that disagrees with the look is worse than one that is merely
        /// plain, and this is the whole of what keeps them agreeing.
        /// </para>
        /// </summary>
        private static LandedMaterial MaterialFor(BallStyle style) => style switch
        {
            //An air-filled vinyl skin: a mid thunk with a wooden harmonic body and real weight behind it. These
            //are the figures the sound shipped with and they are the reference every row below is stated from.
            BallStyle.Beach => new LandedMaterial(1.00f, 26f, 0.50f, 0.20f, 2f, 3f, 0.55f, 30f, 0.015f, 90f, 0.90f, 4000f),

            //A film around nothing: high, thin, and almost no sub, because there is no mass in a soap bubble to
            //make one. It rings a little because it is glass, and briefly because the shell is a film.
            BallStyle.Bubble => new LandedMaterial(1.90f, 15f, 0.35f, 0.45f, 2f, 3f, 0.14f, 46f, 0.008f, 130f, 0.95f, 9000f),

            //Stone with mass, which is the whole reason it exists beside the vinyl: pitched well down, mostly
            //sub, and its partials kept quiet - a dense solid answers with a dull thud and not a chord.
            BallStyle.Marble => new LandedMaterial(0.72f, 21f, 0.28f, 0.10f, 2f, 3f, 0.80f, 26f, 0.018f, 80f, 0.75f, 2600f),

            //THE SOFT ONE, and it must be the dullest and shortest thing in the set - a ball of yarn hitting
            //another ball of yarn barely sounds at all. Everything is turned down: it dies in a twentieth of a
            //second, has no partials worth the name, and its contact is a "pff" with the tick filtered out of it.
            BallStyle.Wool => new LandedMaterial(0.80f, 58f, 0.14f, 0.00f, 2f, 3f, 0.50f, 62f, 0.020f, 60f, 0.42f, 850f),

            //Anodised alloy, and the ONE row whose partials are inharmonic: 2.76 and 5.40 are a struck bar's
            //first two, so they beat against the fundamental instead of thickening it - which is what a bell is
            //and what no envelope alone can imitate. It sings far longer than anything else here.
            BallStyle.Metal => new LandedMaterial(1.45f, 6f, 0.60f, 0.35f, 2.76f, 5.40f, 0.22f, 34f, 0.006f, 150f, 1.00f, 12000f),

            //Frozen and brittle: bright and hard like glass, but opaque and solid rather than a film, so it
            //keeps some weight the bubble has none of and stops ringing sooner than the gem.
            BallStyle.Ice => new LandedMaterial(1.32f, 19f, 0.42f, 0.28f, 2f, 3f, 0.34f, 38f, 0.009f, 120f, 0.92f, 7000f),

            //A cut stone: small, hard and dense, so the highest ring in the set after the metal's and the
            //sharpest tick. Its partials sit harmonically - a gem is a lump of quartz, not a struck bar.
            BallStyle.Gem => new LandedMaterial(1.70f, 12f, 0.50f, 0.34f, 2f, 3f, 0.20f, 42f, 0.006f, 145f, 1.00f, 11000f),

            //A globe of ionised gas: the one material with no impact to speak of. Almost no sub, a soft short
            //body, and a wide dull contact - what carries it is a slightly detuned upper partial (2.05) that
            //beats a few times a second, which is the nearest a mono buffer gets to a crackle.
            BallStyle.Plasma => new LandedMaterial(1.25f, 32f, 0.26f, 0.16f, 2.05f, 3f, 0.12f, 50f, 0.014f, 70f, 0.55f, 2000f),

            //A cooling lump of rock, and the heaviest thing in the set: the lowest note, the most sub, and a
            //contact filtered almost to a thump. Nothing about lava is bright.
            BallStyle.Lava => new LandedMaterial(0.62f, 30f, 0.24f, 0.08f, 2f, 3f, 0.88f, 24f, 0.022f, 65f, 0.70f, 1500f),

            //Glazed ceramic: hard and high and RINGING - the closest thing here to a struck teacup, which is
            //what it is. Between the ice and the gem in pitch, and it holds its note longer than either.
            BallStyle.Porcelain => new LandedMaterial(1.55f, 10f, 0.55f, 0.30f, 2f, 3f, 0.26f, 40f, 0.007f, 140f, 0.98f, 8500f),

            //An unnamed material draws as vinyl (BallRenderSet's own default) and so sounds as vinyl. This arm
            //exists only because the compiler asks for it: BallStyles.TryParse cannot produce a value outside
            //the enum, and every member above is named.
            _ => MaterialFor(BallStyle.Beach)
        };

        /// <summary>
        /// A landing: a low "thunk" with harmonic content — one base note per ball type, so each colour lands on
        /// its own pitch — fronted by a filtered click of contact and underpinned by a sub thump. Shorter and
        /// duller than the shot: a ball meeting a lattice of its own kind should sound solid, not explosive.
        /// <para>
        /// The <paramref name="material"/> is what it is MADE of (#314), and it moves every figure below except
        /// the note and the room. The note stays the colour's alone, because it is the one thing the ear is
        /// asked to count; the room stays the arena's, because a room is not a property of the ball.
        /// </para>
        /// </summary>
        private SoundEffect BakeLanded(int type, in LandedMaterial material)
        {
            //Long enough that the ring has died into it rather than being cut off at the buffer's end, which is
            //a click. Five time constants is 0.7 % of the peak, and the bounds do the rest: the ceiling stops a
            //metal ball costing a megabyte a colour, and the FLOOR IS THE SHIPPED VINYL'S OWN 0.30 s - it is not
            //the ring that needs it but the REVERB TAIL applied over the whole buffer afterwards, and a dead
            //material solved from its ring alone (wool comes out at 0.086) would have its room cut off with it.
            //That floor is also what keeps the vinyl's row arithmetically identical to the sound that shipped.
            float duration = MathHelper.Clamp(5f / material.RingDecay, 0.30f, 0.80f);
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            //One step per ball type across a low register, adjacent colours exactly a whole tone apart
            //(2^(1/6) per step) rather than a fraction the ear cannot tell apart. The step is the design
            //constant, not the span: thirteen types run 150-600 Hz, still a thunk's register, and another
            //type would simply extend the ladder. (The old ladder divided a fixed 1.5-octave span by the
            //type count in disguise - five more types would either have shrunk every step below audibility
            //or, with the divisor kept, pushed the top types out of the low register entirely.)
            //
            //PitchScale moves the WHOLE ladder and never its step, which is the one thing that must not change:
            //a material is constant for a level, so transposing it costs the colours nothing, while compressing
            //the step would cost the ear the count it is actually being asked for.
            const float root = 150f;
            float freq = root * material.PitchScale * MathF.Pow(2f, (type - 1) / 6f);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                float env = MathF.Exp(-t * material.RingDecay);

                //Additive partials: the fundamental plus two more. WHERE they sit is the material's, and it is
                //most of what says metal rather than stone - a struck bar's partials are inharmonic, so they
                //beat against the fundamental instead of thickening it, and no envelope makes a harmonic stack
                //sound like a bell.
                float tone = 0f;
                tone += MathF.Sin(2f * MathF.PI * freq * t);
                tone += material.Partial2 * MathF.Sin(2f * MathF.PI * freq * material.Ratio2 * t);
                tone += material.Partial3 * MathF.Sin(2f * MathF.PI * freq * material.Ratio3 * t);

                //A sub thump an octave below the fundamental adds the physical weight of contact - which is
                //exactly what a hollow shell has none of and a lump of stone is mostly made of.
                float sub = MathF.Sin(2f * MathF.PI * freq * 0.5f * t) * MathF.Exp(-t * material.SubDecay);

                signal[i] = (tone * (1f - material.SubLevel) * env) + (sub * material.SubLevel);
            }

            //The click of contact, and the other half of what the ear identifies a material by: a hard surface
            //ticks bright and short, a soft one answers with a dull "pff" and almost no tick at all.
            AddNoiseBurst(signal, material.ClickWindow, material.ClickDecay, material.ClickGain, material.ClickCutoff);

            //The room, and it is the ARENA's rather than the ball's: thirteen colours and ten materials all land
            //in the same place, so this is the one figure here that no material may move.
            ApplyReverb(signal, roomScale: 0.4f, wet: 0.26f, decay: 0.22f);

            Normalize(signal, 0.9f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// The menu's click: a short, dry "thock" — a felt hammer on wood, not a beep. Three parts, all inside
        /// 90 ms: a low-passed noise knock (the contact), a fast 900→420 Hz pitch drop (the body — a tone held
        /// at one frequency here reads as a beep, the landing's attack-then-ring idea at a tenth of the scale),
        /// and a touch of 150 Hz weight so the press lands rather than taps. <b>Dry on purpose</b>, the party
        /// popper's reasoning: the UI lives at the player's hand, not out in the scene, so it gets no reverb
        /// and no pan. One buffer serves all three UI sounds — the step and the back are this, repitched (see
        /// <see cref="PlayUiTick"/>/<see cref="PlayUiBack"/>).
        /// </summary>
        private SoundEffect BakeUiClick()
        {
            const float duration = 0.09f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;

                //The body: the pitch crashes down over the first 18 ms and then rings out — briefly.
                float freq = 900f * MathF.Pow(420f / 900f, MathF.Min(1f, t / 0.018f));
                phase += 2f * MathF.PI * freq / SAMPLE_RATE;
                signal[i] += MathF.Sin(phase) * 0.5f * MathF.Exp(-t * 70f);

                //The weight: a quiet sub bump, gone almost at once.
                signal[i] += MathF.Sin(2f * MathF.PI * 150f * t) * 0.25f * MathF.Exp(-t * 90f);
            }

            //The contact: a very short knock, low-passed so it is a "th" rather than a "ts".
            AddNoiseBurst(signal, window: 0.008f, decay: 160f, gain: 0.8f, cutoff: 3200f);

            Normalize(signal, 0.9f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// The gun refusing what the player asked (<see cref="PlayShotRefused"/> says when; #431 made it for the elevation
        /// clamp, which since #1008 fires along the clamp rather than refusing). A soft,
        /// low "bwom-bwoww" — two round notes falling a minor third, the second sagging a further tone as it dies —
        /// so it reads as "no" without a buzzer's edge.
        /// <list type="bullet">
        /// <item><description><b>Warm and low, nothing on top</b>, the owner's standing ruling on this game's
        /// effects: a fundamental with two soft harmonics and a sub octave under it, rolled off twice at 1.4 kHz, no
        /// noise layer (a noise onset hisses) and no drive.</description></item>
        /// <item><description><b>Dry and unplaced, like the menu's clicks.</b> It is the player's own hand being
        /// told no, not an event out in the scene, and placed at the muzzle it would seem to come from the gun
        /// rather than from the rule.</description></item>
        /// <item><description><b>It falls, and falls twice.</b> Every rising gesture in this file is a reward — the
        /// release's run, the stars — and this is the one sound that goes down.</description></item>
        /// </list>
        /// </summary>
        private SoundEffect BakeShotRefused() => ToSoundEffect(SynthShotRefused());

        //The refusal's samples apart from its SoundEffect, so a bake tool can render the very arithmetic the game plays
        private static float[] SynthShotRefused()
        {
            const float duration = 0.5f;
            float[] signal = new float[(int)(SAMPLE_RATE * duration)];

            AddRefusedNote(signal, start: 0f, length: 0.15f, fromHz: 220f, toHz: 208f, decay: 9f);
            AddRefusedNote(signal, start: 0.16f, length: 0.34f, fromHz: 185f, toHz: 165f, decay: 5.5f);

            //Twice, because one pole alone leaves the third harmonic's edge on each attack
            signal = LowPassArray(LowPassArray(signal, 1400f), 1400f);

            Normalize(signal, 0.9f);
            return signal;
        }

        //One note of the refusal, gliding from fromHz to toHz across its length: a fundamental with two soft harmonics
        //and a sub octave, an 8 ms attack so it never clicks on, and a 25 ms fade to silence at its end
        private static void AddRefusedNote(float[] signal, float start, float length, float fromHz, float toHz, float decay)
        {
            int first = (int)(start * SAMPLE_RATE);
            int count = Math.Min((int)(length * SAMPLE_RATE), signal.Length - first);

            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                phase += 2f * MathF.PI * fromHz * MathF.Pow(toHz / fromHz, t / length) / SAMPLE_RATE;

                float envelope = MathF.Min(1f, t / 0.008f) * MathF.Exp(-t * decay) * MathF.Min(1f, (length - t) / 0.025f);

                float tone = MathF.Sin(phase) + 0.3f * MathF.Sin(2f * phase) + 0.1f * MathF.Sin(3f * phase)
                    + 0.35f * MathF.Sin(0.5f * phase);

                signal[first + i] += tone * envelope;
            }
        }

        /// <summary>
        /// A star landing on the result screen: a small struck chime — bright, clean, and over quickly enough
        /// that four of them in a row is a run rather than a chord.
        /// <list type="bullet">
        /// <item><b>Inharmonic partials, not a harmonic stack.</b> Struck metal rings at ratios near a free
        /// bar's (1, 2.76, 5.40, 8.93) and not at whole multiples of the root, and that is the whole
        /// difference between a bell and an organ pipe — a harmonic stack here read as a game-show buzzer.</item>
        /// <item><b>The high partials die first</b>, as they do in real metal, so the sound is bright at the
        /// strike and mellows as it rings out instead of hissing evenly all the way down.</item>
        /// <item><b>Two milliseconds of noise at the front</b> is the hammer meeting the metal. Without it the
        /// tone fades <i>up</i> out of silence however steep the envelope is, which is the one thing that
        /// gives a synthesised bell away.</item>
        /// </list>
        /// </summary>
        private SoundEffect BakeStarEarned()
        {
            const float duration = 0.8f;
            const float root = 880f;

            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            //TUBULAR BELL, not a free bar (#158). The first version used a free bar's ratios (1, 2.76, 5.40,
            //8.93) because they are what "struck metal" means acoustically — and that was right for the sound
            //this was designed to make, which was one played into SILENCE. It is not played into silence: the
            //victory fanfare is still going when the result screen appears, and a stack of inharmonic partials
            //over a tonal piece is dissonant in whatever key that piece rolled. A tubular bell's partials are
            //very nearly 1:2:3, which is the same spectrum a note has, so it can sit inside harmony; the 4.2
            //on top is the one inharmonic term and is what keeps it a bell rather than an organ pipe.
            float[] ratios = { 1f, 2f, 3f, 4.2f };
            float[] gains = { 1f, 0.5f, 0.26f, 0.12f };
            float[] decays = { 5.5f, 8f, 12f, 17f };

            for (int partial = 0; partial < ratios.Length; partial++)
            {
                float frequency = root * ratios[partial];

                for (int i = 0; i < samples; i++)
                {
                    float t = (float)i / SAMPLE_RATE;
                    signal[i] += MathF.Sin(2f * MathF.PI * frequency * t) * gains[partial] * MathF.Exp(-t * decays[partial]);
                }
            }

            //The hammer: a very short, bright tick, so the tone is struck rather than faded up
            AddNoiseBurst(signal, window: 0.002f, decay: 400f, gain: 0.35f, cutoff: 9000f);

            Normalize(signal, 0.9f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// A group coming loose: the snap of the lattice letting go, then the freed balls popping away one
        /// after another — a quick rising run of six pops. The pops are <b>band-passed noise, not tones</b>,
        /// and that is deliberate: the level music changes key from piece to piece (the five recordings of #443
        /// sit in four keys, and the procedural pieces before them transposed per pass), so a
        /// melodic run in any fixed key would land wrong against most of them, where a noise pop's "pitch"
        /// is a gesture the ear reads against nothing. The run rises (release reads as reward, even though the
        /// balls fall), accelerates slightly, and trails off — the group receding as it goes.
        /// </summary>
        private SoundEffect BakeRelease()
        {
            const float duration = 0.6f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            //The snap at the front: one sharp mid-band crack — the constraints letting go — with a low thump
            //under it for the body of the break.
            AddNoiseBurst(signal, window: 0.012f, decay: 120f, gain: 1.0f, cutoff: 5500f);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                signal[i] += MathF.Sin(2f * MathF.PI * 140f * t) * 0.3f * MathF.Exp(-t * 40f);
            }

            //The run: six pops, each a band-passed noise burst with a small sine blip at its centre for body.
            //Centres climb, gaps shrink a touch (an accelerando reads as "away", a ritardando as "stopping"),
            //and the last pops sit a little lower in level.
            float[] noise = MakeNoiseArray(samples);
            float[] centres = { 800f, 1100f, 1450f, 1850f, 2300f, 2800f };
            float at = 0.06f;

            for (int pop = 0; pop < centres.Length; pop++)
            {
                float centre = centres[pop];
                float[] band = BandPass(noise, centre * 0.7f, centre * 1.3f);

                int start = (int)(at * SAMPLE_RATE);
                float gain = 1f - 0.09f * pop;

                for (int i = start; i < samples; i++)
                {
                    float t = (float)(i - start) / SAMPLE_RATE;
                    if (t > 0.12f) break;

                    //A 3 ms attack then a fast decay: a pop, not a hiss.
                    float env = MathF.Exp(-t * 60f) * MathF.Min(1f, t / 0.003f);

                    signal[i] += band[i] * 0.55f * gain * env;
                    signal[i] += MathF.Sin(2f * MathF.PI * centre * t) * 0.18f * gain * env;
                }

                at += 0.062f - 0.004f * pop;
            }

            //In the scene, so it takes the landing's kind of space — a shade drier, being several small events
            //rather than one solid contact.
            ApplyReverb(signal, roomScale: 0.4f, wet: 0.22f, decay: 0.25f);

            Normalize(signal, 0.9f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// Ice breaking (#329): the crack of a block letting go, then the shards falling away — a short,
        /// bright scatter of tinkles well above everything else this game says.
        /// <para>
        /// <b>It is pitched HIGH on purpose and that is the whole design of it.</b> It lands in the same
        /// instant as <see cref="PlayRelease"/>'s snap and run of pops, which are the sound this one has to be
        /// heard through, and those live at 140 Hz to 2.8 kHz. So this sits above them — the crack around
        /// 5 kHz and the shards from 3 to 9 — where nothing else in the mix is, and the ear separates them by
        /// register rather than by level. Making it louder instead would have buried the release it arrives
        /// with, which is the more important of the two: what the player did is the group, and the ice is what
        /// that opened.
        /// </para>
        /// <para>
        /// <b>Tinkles rather than a crash</b>, and no low end at all. A block of ice this size is a few grams;
        /// a bass thump under it would read as masonry. What says "ice" is the short, glassy, slightly
        /// detuned pitches falling away — near-tones, unlike the release's pops, which are band-passed noise
        /// for a reason that does not apply here: a shard rings.
        /// </para>
        /// </summary>
        private SoundEffect BakeIceBreak()
        {
            const float duration = 0.5f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            //The crack: one very short, very bright transient. It is the block letting go, and it has to be
            //ahead of everything else or the shards read as the cause rather than the consequence.
            AddNoiseBurst(signal, window: 0.006f, decay: 300f, gain: 0.85f, cutoff: 11000f);

            //The shards. Eight of them, each a short ringing tone with a breath of noise on its attack, thrown
            //across the first third of the sound and thinning as they go. The pitches are deliberately NOT a
            //chord and not a scale: real ice is a handful of arbitrary sizes, and anything harmonic would read
            //as a bell. They are spread over an octave and a half so no two beat against each other.
            float[] noise = MakeNoiseArray(samples, seed: 7);
            float[] shard = BandPass(noise, 3000f, 9000f);
            float[] pitches = { 6200f, 4300f, 7900f, 5100f, 3400f, 6800f, 4700f, 8600f };
            float at = 0.004f;

            for (int i = 0; i < pitches.Length; i++)
            {
                int start = (int)(at * SAMPLE_RATE);
                float gain = 0.9f - 0.08f * i;

                for (int s = start; s < samples; s++)
                {
                    float t = (float)(s - start) / SAMPLE_RATE;
                    if (t > 0.10f) break;

                    //A 1 ms attack and a fast decay: glass, not a chime. The noise rides only the attack,
                    //which is what makes each one a shard breaking off rather than a synthesiser note.
                    float env = MathF.Exp(-t * 42f) * MathF.Min(1f, t / 0.001f);

                    signal[s] += MathF.Sin(2f * MathF.PI * pitches[i] * t) * 0.22f * gain * env;
                    signal[s] += shard[s] * 0.30f * gain * env * MathF.Exp(-t * 260f);
                }

                //Accelerating, which reads as falling away; the gaps are short because the whole thing is over
                //in a third of a second and eight events have to fit inside it.
                at += 0.026f - 0.002f * i;
            }

            //Drier than the release: a handful of small hard pieces in the open air, not a mass of them
            //coming off a wall.
            ApplyReverb(signal, roomScale: 0.35f, wet: 0.16f, decay: 0.2f);

            Normalize(signal, 0.85f);
            return ToSoundEffect(signal);
        }

        /// <summary>A bomb going off (#389), wrapped for playback. The arithmetic is <see cref="RenderBlast"/>.</summary>
        private SoundEffect BakeBlast() => ToSoundEffect(RenderBlast());

        /// <summary>
        /// A bomb going off in the arena (#389): a big, warm <b>boom</b> and nothing but bass — the deepest and the
        /// loudest thing a level does.
        /// <para>
        /// <b>⚠ Four bakes were rejected in the game on the way here, and the owner's verdicts are the design.</b>
        /// The first was measured as a deep bang and heard as "a mouse dropping a crystal cup": 89.8 % of its energy
        /// under 60 Hz, where a speaker plays next to nothing, and glassy clicks with 2.4–5.2 kHz tones for what was
        /// left. The second fixed those measurements with a noise roar, rubble and a <c>tanh</c> drive and was
        /// "horribly digital, and not booming" — and the ruling came with it: <i>pleasantness and bass, not physical
        /// credibility</i>. The third was a warm boom alone, low-passed at 2.8 kHz and peak-normalised, and was "more
        /// pleasant, but not distinct enough". The fourth put nine shrapnel whizzes back over that boom at a measured
        /// balance, and was refused outright: <i>"take the squealing away completely and leave only maximum
        /// bass"</i>. So:
        /// </para>
        /// <list type="bullet">
        /// <item><b>The boom</b>: an undriven sine dropping 130 → 44 Hz with a soft octave over it. <b>The rumble</b>:
        /// noise through three cascaded low-passes at 200 Hz, 18 dB an octave, so no hiss survives. <b>The
        /// whump</b>: the same under 650 Hz and gone in half a second — the part of the body a speaker with no low
        /// end still plays. <b>The thump</b>: a burst cascaded under 800 Hz, an impact rather than a crack.</item>
        /// <item><b>No top at all</b>: a short fused echo and a modest reverb, then the whole signal low-passed twice
        /// at 1.4 kHz.</item>
        /// <item><b>As loud as it will go without bending the wave</b>: compressed (<see cref="Compress"/>, a slow
        /// look-ahead gain) and peak-limited (<see cref="Limit"/>), never driven. The third bake's lack of presence
        /// was partly the price of plain peak normalisation — its crest factor was 5.29, this one's is 3.37 — and a
        /// <c>tanh</c> is what "digital" was.</item>
        /// </list>
        /// <para>
        /// <b>Rendered apart from the buffer it is wrapped in</b>, so its numbers can be read without an audio
        /// device — the seam <c>Tools/MusicBake</c> uses on the music, from the other side of this folder.
        /// </para>
        /// </summary>
        private static float[] RenderBlast()
        {
            //Three seconds, of which the last 0.6 s is a fade: a boom this long is still sounding where a shorter
            //buffer would end, and a tail that is cut off rather than decayed is a click on every bomb.
            const float duration = 3.0f;
            const float fadeSeconds = 0.6f;
            int samples = (int)(SAMPLE_RATE * duration);

            //The boom, the rumble, the whump and the thump: bass, and nothing over it (see the summary).
            float[] low = new float[samples];

            //THE BOOM: a sine dropping into the low end and ringing there, with a soft octave over it.
            const float dropTime = 0.16f;
            const float startHz = 130f, endHz = 44f;
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;

                float freq = t < dropTime ? startHz * MathF.Pow(endHz / startHz, t / dropTime) : endHz;
                phase += 2f * MathF.PI * freq / SAMPLE_RATE;

                //A 3 ms ramp: a sine that starts on a step starts on a click.
                float attack = MathF.Min(1f, t / 0.003f);

                low[i] += MathF.Sin(phase) * attack * MathF.Exp(-t * 2.2f);
                low[i] += MathF.Sin(2f * phase) * 0.30f * attack * MathF.Exp(-t * 3.6f);
            }

            //THE RUMBLE and THE WHUMP: three cascaded one-pole low-passes each, 18 dB an octave where one gives 6,
            //so nothing of the noise's top survives either. The gains are large because each pole takes most of
            //the level with it.
            float[] rumble = LowPassArray(LowPassArray(LowPassArray(MakeNoiseArray(samples, seed: 6151), 200f), 200f), 200f);
            float[] whump = LowPassArray(LowPassArray(LowPassArray(MakeNoiseArray(samples, seed: 7309), 650f), 650f), 650f);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;

                float rumbleEnvelope = MathF.Min(1f, t / 0.015f) * (0.7f * MathF.Exp(-t * 2.4f) + 0.3f * MathF.Exp(-t * 0.8f));
                float whumpEnvelope = MathF.Min(1f, t / 0.006f) * MathF.Exp(-t * 6f);

                low[i] += rumble[i] * 12f * rumbleEnvelope;
                low[i] += whump[i] * 5f * whumpEnvelope;
            }

            //THE THUMP: noise cascaded under 800 Hz for the first 90 ms — the moment of impact.
            float[] thump = LowPassArray(LowPassArray(MakeNoiseArray(samples, seed: 3313), 800f), 800f);
            int thumpSamples = (int)(SAMPLE_RATE * 0.09f);

            for (int i = 0; i < thumpSamples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                low[i] += thump[i] * 5f * MathF.Min(1f, t / 0.002f) * MathF.Exp(-t * 38f);
            }

            //The room: six taps from 25 ms that fuse into the boom (their copies darker each time) and a modest reverb
            //— then everything over the low end taken off, twice. What leaves is bass, and nothing a speaker can
            //squeal with: the shrapnel that stood over it in the fourth bake was refused outright.
            RollingEcho(low, taps: 6, firstDelaySeconds: 0.025f, spread: 1.4f, feedback: 0.7f, mix: 0.3f);
            ApplyReverb(low, roomScale: 0.85f, wet: 0.2f, decay: 0.5f);
            float[] signal = LowPassArray(LowPassArray(low, 1400f), 1400f);

            //As loud as it will go without bending the wave. To a peak of one first, so the compressor's threshold
            //is a level rather than an accident of the gains; compressed rather than driven (see Compress, and there
            //for the lookahead); the peaks its average cannot see limited away before the final peak is taken, or
            //they would set it (see Limit); and to the final peak.
            Normalize(signal, 1f);
            Compress(signal, threshold: 0.3f, ratio: 3f, attackSeconds: 0.01f, releaseSeconds: 0.25f, lookaheadSeconds: 0.01f);
            Normalize(signal, 1f);
            Limit(signal, ceiling: 0.45f, lookaheadSeconds: 0.005f, releaseSeconds: 0.08f);
            Normalize(signal, 0.95f);

            //Down to silence over the last 0.6 s, smoothstepped so neither end of the fade is a corner.
            int fadeStart = samples - (int)(SAMPLE_RATE * fadeSeconds);

            for (int i = fadeStart; i < samples; i++)
            {
                float u = (float)(i - fadeStart) / (samples - fadeStart);
                signal[i] *= 1f - u * u * (3f - 2f * u);
            }

            return signal;
        }

        /// <summary>
        /// The shell going up: the rising whistle every firework opens with. It is the one sound here that is
        /// almost a pure TONE — a whistling shell is a resonant cavity, not an explosion — and that is what
        /// makes it read against a scene full of broadband noise.
        /// <list type="bullet">
        /// <item><b>The rise is the whole effect.</b> The pitch climbs 620 → 1950 Hz over the flight, which is
        /// what says "going up" without anything on screen having to. It is eased rather than linear so it
        /// slows as the shell does.</item>
        /// <item><b>Vibrato, or it reads as a test tone.</b> A few per cent of wobble at ~7 Hz is the shell
        /// spinning; dead-steady pitch sounds synthetic in a way no amount of harmonics fixes.</item>
        /// <item><b>A thin noise bed</b> band-passed around the tone: the air over the case. Quiet, but
        /// without it the whistle sits outside the scene rather than in it.</item>
        /// </list>
        /// </summary>
        private SoundEffect BakeFireworkLaunch()
        {
            //SHORT. A launch is a shell leaving a tube, not a vehicle going past: at over a second the tone
            //had time to be heard AS a tone, and a sustained tone sweeping slowly upward is a siren.
            const float duration = 0.55f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            //HIGH, and this was got wrong once in each direction. It began at 620→1950 Hz, was reported as
            //squeaky and taken down to 430→1320 — but the squeak was never the synthesis, it was the octave
            //bug in NextPitch (see there), and with that fixed the lowered tone sat in the register of a horn
            //rather than a firework. A whistling shell is genuinely piercing; up here it reads as one, and it
            //is the LEVEL rather than the pitch that keeps it from being shrill.
            const float startHz = 900f, endHz = 2600f;
            const float LAUNCH_WHISTLE = 0f;
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                float u = t / duration;

                //Eased rise: fast at first and flattening, like a shell losing speed against gravity.
                float climb = 1f - (1f - u) * (1f - u);
                float freq = startHz + (endHz - startHz) * climb;

                //The spin — a SHIMMER, not a wobble. At 2.8 % and 7 Hz this was a slow, wide warble that read
                //as "vu-vu-vu-vu" rather than as a whistle: at that rate the ear tracks each swing as its own
                //note instead of hearing one tone with a texture. Shallow and fast is what a spinning shell
                //actually does to a tone.
                freq *= 1f + 0.006f * MathF.Sin(2f * MathF.PI * 16f * t);

                phase += 2f * MathF.PI * freq / SAMPLE_RATE;

                //A whistle is nearly a sine; a little second and third keep it from being a lab tone.
                float tone = MathF.Sin(phase) + 0.22f * MathF.Sin(2f * phase) + 0.06f * MathF.Sin(3f * phase);

                //Straight in and away almost at once. The old envelope held near full for most of a second,
                //which is what let the ear settle on the pitch and hear a siren; fading it from the start
                //means the tone is a departure rather than a note.
                float env = MathF.Min(1f, t / 0.012f) * MathF.Pow(1f - u, 1.6f);

                //The whistle is OUT (#498: 0.5 → 0.15 → 0) — from the crowd a rising tone is the last thing a
                //launch is, and the tone is what stacked into the chorus; the fizz alone says a shell went up.
                //The tone is still synthesized so the day it is wanted again it is one constant, not a rewrite.
                signal[i] += tone * LAUNCH_WHISTLE * env;
            }

            //The fizz, and it now carries the launch rather than accompanying it. A firework leaving the
            //ground is a burning fuse and a jet of gas before it is a tone at all — this is the sparkler the
            //whole thing actually is, and pushing the balance this way is what stops the launch being a horn
            //with a hiss on top. Band-passed high, where a spitting fuse lives.
            //The fizz, and only its lower half (#498: 1.4–9 kHz → 1.4–4.5): the top of a hiss is what carries
            //across a display as "whoosh", and hiss is the one thing the game's sound taste refuses
            float[] air = BandPass(MakeNoiseArray(samples, seed: 7717), 1400f, 4500f);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                float u = t / duration;

                //Thickest at the start, where the motor is doing the most work, and thinning as it climbs
                //away — the reverse of the tone, which is what makes the two read as one object.
                float env = MathF.Min(1f, t / 0.008f) * MathF.Pow(1f - u, 1.2f);
                signal[i] += air[i] * 0.35f * env;
            }

            //Barely any room on this one: the shell is climbing away into open sky, and a long tail on a rising
            //tone smears the pitch into a chord.
            ApplyReverb(signal, roomScale: 0.55f, wet: 0.12f, decay: 0.16f);

            Normalize(signal, 0.92f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// The shell going off, in three parts, because a real report is three things arriving together and
        /// leaving at different rates:
        /// <list type="bullet">
        /// <item><b>The crack</b> — a very short, bright, barely-filtered noise transient. This is the part the
        /// ear times the event by, and it has to be the first sample: any attack ramp at all turns a bang into
        /// a whoomph.</item>
        /// <item><b>The boom</b> — a fast 110 → 38 Hz pitch drop under it, carrying the weight. The same trick
        /// the cannon's boom uses, an octave lower and slower to decay, because this one is meant to sound big
        /// and far away rather than close and sharp.</item>
        /// <item><b>The crackle</b> — the burning stars, and the longest-lived of the three: high band-passed
        /// noise gated by a fast random stutter so it breaks into individual pops rather than hissing. It
        /// outlasts the boom by half a second, which is exactly what makes a firework sound like a firework
        /// and not like a gunshot.</item>
        /// </list>
        /// A long, wet reverb over the lot: this happens a hundred units up over an open scene.
        /// </summary>
        private SoundEffect BakeFireworkBurst()
        {
            const float duration = 2.6f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            //The body. Deep, and it does NOT decay quickly — a big shell's report is felt for the best part of
            //a second before the roll takes over. Two oscillators an octave apart rather than one with a
            //harmonic: the sub carries the chest thump and the fundamental carries the pitch, and keeping them
            //separate lets the sub outlast the note, which is what large explosions do.
            const float pitchDropTime = 0.07f;
            const float pitchStart = 128f, pitchEnd = 33f;
            float phase = 0f, subPhase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;

                float freq = t < pitchDropTime
                    ? pitchStart * MathF.Pow(pitchEnd / pitchStart, t / pitchDropTime)
                    : pitchEnd;

                phase += 2f * MathF.PI * freq / SAMPLE_RATE;
                subPhase += 2f * MathF.PI * (freq * 0.5f) / SAMPLE_RATE;

                signal[i] += MathF.Sin(phase) * 0.85f * MathF.Exp(-t * 2.6f);
                signal[i] += MathF.Sin(subPhase) * 0.95f * MathF.Exp(-t * 1.9f);
            }

            //The blast's own noise, low-passed hard so it is pressure rather than hiss. This is most of what
            //makes the bang read as an explosion instead of as a drum.
            float[] blast = LowPassArray(MakeNoiseArray(samples, seed: 4231), 220f);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                signal[i] += blast[i] * 0.9f * MathF.Exp(-t * 2.2f);
            }

            //The crack: the first few milliseconds, broadband and with no attack ramp at all. Any ramp turns a
            //bang into a whoomph, and this is the part the ear times the whole event by.
            AddNoiseBurst(signal, window: 0.03f, decay: 85f, gain: 1.5f, cutoff: 11000f);

            //The crackling stars. The stutter is what separates this from hiss: a fast, coarse random gate
            //held for a few milliseconds at a time, so the tail breaks into countable little pops.
            float[] stars = BandPass(MakeNoiseArray(samples, seed: 9091), 1700f, 6500f);
            const int holdSamples = 220;   //~5 ms per gate step
            float gate = 0f;

            for (int i = 0; i < samples; i++)
            {
                if (i % holdSamples == 0) gate = Noise(i / holdSamples, 5150) > 0.15f ? 1f : 0.15f;

                float t = (float)i / SAMPLE_RATE;

                //Starts a hair after the crack (the stars have to be thrown before they burn) and decays
                //slowest of everything here. Kept well under the body: the stars garnish the bang, and when
                //they lead it the whole thing reads as a sparkler rather than as a shell.
                float env = MathF.Min(1f, t / 0.04f) * MathF.Exp(-t * 1.7f);
                signal[i] += stars[i] * 0.22f * gate * env;
            }

            //The roll: the report coming back off everything around. This, more than the reverb, is what puts
            //the burst over a landscape instead of in a box.
            //Nine taps starting at 23 ms and stretching by an irrational ratio each time: dense enough at the
            //front to fuse into the bang itself, thinning into a rumble behind it.
            RollingEcho(signal, taps: 9, firstDelaySeconds: 0.023f, spread: 1.37f, feedback: 0.78f, mix: 0.42f);

            ApplyReverb(signal, roomScale: 1.0f, wet: 0.42f, decay: 0.7f);

            //Driven rather than peak-normalised — see Loudness. Normalising this to its crack is exactly what left
            //it a click with a thud behind it. Softened and driven to the recording's own figures (#552), so the
            //bake that stands behind a missing file is not the pounding the recording was taken down from.
            SoftenReport(signal);
            Loudness(signal, targetRms: BURST_TARGET_RMS, ceiling: 0.99f);
            return ToSoundEffect(signal);
        }


        /// <summary>
        /// A roll of thunder: the storm's own voice (#219), and the first sound in this file that answers
        /// nothing the player did.
        /// <list type="bullet">
        /// <item><b>No crack.</b> Every strike in this scene goes off past the clearing
        /// (<c>SceneRenderer.StormFlashCenter</c> holds them out there on purpose, so a bolt is weather in the
        /// distance and not a discharge in the play field), and a hundred-odd units of air has already taken
        /// the leading edge off before it arrives. A crack here would put the strike in the arena.</item>
        /// <item><b>The roll is the point, and a roll is a GATE.</b> Thunder is not a rumble of even loudness
        /// — it surges, because the sound of a channel kilometres long arrives from its near end first and
        /// from its far end last, off a landscape in between. A slow, coarse, irregular gate over a mid band
        /// is what makes it surge; without it this is a hiss with a bass note under it, which is wind.</item>
        /// <item><b>The body is felt rather than heard</b>, so a sub sweeps under the first second and outlasts
        /// the attack — the same two-oscillator split the firework's report uses and for the same reason.</item>
        /// </list>
        /// A long wet reverb and a deep rolling echo over the lot: this is the widest open space in the game.
        /// Authored QUIET (<see cref="Loudness"/> to 0.16 RMS against the shot's 0.27) — it plays under a
        /// bed on the ambience row, and weather that competes with the gun is weather turned up too far.
        /// </summary>
        private SoundEffect BakeThunder()
        {
            const float duration = 4.6f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            //The pressure: noise with everything over ~130 Hz taken off it, swelling rather than banging. A
            //quarter of a second of attack is what separates a distant strike from a near one - the ear reads
            //the SHAPE of the leading edge as distance long before it reads the level.
            float[] body = LowPassArray(MakeNoiseArray(samples, seed: 7717), 130f);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                float attack = MathF.Min(1f, t / 0.26f);

                signal[i] += body[i] * 1.10f * attack * MathF.Exp(-t * 0.85f);
            }

            //The sub, sweeping down as it goes: the channel cooling and the column closing behind it. Under
            //the attack and outlasting it, which is what makes the strike felt in the chest and not only heard.
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                float freq = 46f * MathF.Pow(26f / 46f, MathF.Min(t / 1.4f, 1f));

                phase += 2f * MathF.PI * freq / SAMPLE_RATE;

                signal[i] += MathF.Sin(phase) * 0.55f * MathF.Min(1f, t / 0.18f) * MathF.Exp(-t * 0.72f);
            }

            //THE ROLL. A mid band gated by a slow, coarse, irregular hold - each step a fifth of a second, so
            //the surges are countable the way a real roll's are. The floor is well above zero: thunder does
            //not stop between surges, it only sinks, and a gate that closes turns one roll into several
            //strikes (the ceiling alarm's own lesson, from the other end).
            float[] roll = BandPass(MakeNoiseArray(samples, seed: 3391), 120f, 900f);
            const int holdSamples = 8800;   //~200 ms per gate step
            float gate = 0.5f;

            for (int i = 0; i < samples; i++)
            {
                if (i % holdSamples == 0) gate = 0.32f + 0.68f * Noise(i / holdSamples, 6420);

                float t = (float)i / SAMPLE_RATE;

                signal[i] += roll[i] * 0.62f * gate * MathF.Min(1f, t / 0.32f) * MathF.Exp(-t * 0.58f);
            }

            //Twelve taps and a long first delay: the report coming back off a whole landscape rather than off
            //a wall. This is most of what makes it a roll rather than a burst - the firework's own nine taps
            //at 23 ms fuse into the bang, and these deliberately do not fuse at all.
            RollingEcho(signal, taps: 12, firstDelaySeconds: 0.085f, spread: 1.29f, feedback: 0.82f, mix: 0.55f);

            ApplyReverb(signal, roomScale: 1.0f, wet: 0.58f, decay: 0.88f);

            //Quiet, and driven rather than peak-normalised for the firework's reason: normalising a roll to
            //its loudest surge leaves the rest of it inaudible under a bed.
            Loudness(signal, targetRms: 0.16f, ceiling: 0.90f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// The volcano going off: a deep roar out of the crater (#223, deferred at the time on the explicit
        /// promise that it would land with #219's thunder and share one mechanism — this is that landing).
        /// <para>
        /// <b>It is a roar and not a bang</b>, and that is the whole difference from the firework's report.
        /// A shell's report is over in a moment and its energy is in the attack; an eruption is a column of
        /// gas leaving a hole in the ground for seconds on end, so the attack is slow, the body is long, and
        /// what carries it is a sustained low band rather than a crack. The same three ingredients as the
        /// thunder — pressure, sub, gated band — driven the other way round.
        /// </para>
        /// </summary>
        private SoundEffect BakeEruption()
        {
            const float duration = 5.0f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            //The ground shock: lower than the thunder's and slower to leave. A volcano is heard through the
            //rock as much as through the air.
            float phase = 0f, subPhase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                float freq = 38f * MathF.Pow(22f / 38f, MathF.Min(t / 2.0f, 1f));

                phase += 2f * MathF.PI * freq / SAMPLE_RATE;
                subPhase += 2f * MathF.PI * (freq * 0.5f) / SAMPLE_RATE;

                float attack = MathF.Min(1f, t / 0.30f);

                signal[i] += MathF.Sin(phase) * 0.70f * attack * MathF.Exp(-t * 0.62f);
                signal[i] += MathF.Sin(subPhase) * 0.60f * attack * MathF.Exp(-t * 0.48f);
            }

            //The throat: a broad low band, gated slowly so the column surges rather than pours evenly. Half
            //the thunder's gate rate, because a vent's surges are longer than a channel's.
            float[] throat = BandPass(MakeNoiseArray(samples, seed: 5507), 60f, 620f);
            const int holdSamples = 13200;   //~300 ms per gate step
            float gate = 0.6f;

            for (int i = 0; i < samples; i++)
            {
                if (i % holdSamples == 0) gate = 0.45f + 0.55f * Noise(i / holdSamples, 1177);

                float t = (float)i / SAMPLE_RATE;

                signal[i] += throat[i] * 0.75f * gate * MathF.Min(1f, t / 0.40f) * MathF.Exp(-t * 0.50f);
            }

            //The spatter: the fountain's own hiss, high and thin over the roar and decaying slowest of
            //everything here, because the last thing an eruption does is rain.
            float[] spatter = BandPass(MakeNoiseArray(samples, seed: 8123), 1500f, 5200f);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;

                signal[i] += spatter[i] * 0.16f * MathF.Min(1f, t / 0.55f) * MathF.Exp(-t * 0.44f);
            }

            //Off the flank: fewer taps than the thunder and a shorter first delay, because the cone is one
            //big surface at a stated distance rather than a whole horizon.
            RollingEcho(signal, taps: 8, firstDelaySeconds: 0.062f, spread: 1.33f, feedback: 0.74f, mix: 0.44f);

            ApplyReverb(signal, roomScale: 1.0f, wet: 0.48f, decay: 0.80f);

            Loudness(signal, targetRms: 0.17f, ceiling: 0.92f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// The snore (#230): 2.6 s of breath. In — low band-passed noise fluttered at ~28 Hz, which is what a soft
        /// palate does and what makes a snore a snore rather than wind, swelling over most of a second and cut off
        /// short; out — a higher, smoother sigh, half as loud, falling away. The two are the cartoon's rhythm, and
        /// the flutter is the one part of it that has to be there.
        /// </summary>
        private SoundEffect BakeSnore()
        {
            const float duration = 2.6f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            float[] rasp = BandPass(MakeNoiseArray(samples, seed: 230), 110f, 700f);
            float[] sigh = BandPass(MakeNoiseArray(samples, seed: 231), 450f, 1800f);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;

                //In: up over 0.9 s, held, and gone by 1.25 s — a snore ends on a catch rather than a fade
                float inhale = MathHelper.Clamp(t / 0.9f, 0f, 1f) * MathHelper.Clamp((1.25f - t) / 0.12f, 0f, 1f);
                float flutter = 0.55f + 0.45f * MathF.Sin(2f * MathF.PI * 28f * t);
                signal[i] += rasp[i] * inhale * inhale * flutter;

                //Out: from 1.35 s, a quick rise and a long fall
                float u = t - 1.35f;
                if (u > 0f)
                    signal[i] += sigh[i] * 0.5f * MathHelper.Clamp(u / 0.15f, 0f, 1f) * MathF.Exp(-u * 2.2f);
            }

            Loudness(signal, targetRms: 0.12f, ceiling: 0.9f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// The wormhole opening (#230): 1.7 s. A sine diving from 520 Hz to 85 Hz over the first half second - the
        /// slide whistle's joke, played downwards - that then hangs on as a low drone wobbling in pitch and level at
        /// a swirl's few cycles a second, with a breath of low noise under it, all of it fading away together.
        /// </summary>
        private SoundEffect BakeWormholeOpen()
        {
            const float duration = 1.7f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            float[] air = BandPass(MakeNoiseArray(samples, seed: 2301), 70f, 320f);

            double phase = 0.0, phaseLow = 0.0;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;

                //The dive, exponential so it is heard as an even fall, settling on the drone's note
                float dive = MathF.Min(t / 0.5f, 1f);
                float freq = 85f * MathF.Pow(520f / 85f, 1f - dive * (2f - dive));

                //And the swirl on it: the pitch wobbling by a few percent, faster as the hole spins up
                float wobble = 1f + 0.06f * MathF.Sin(2f * MathF.PI * (4.5f * t + 1.5f * t * t));
                phase += 2.0 * Math.PI * freq * wobble / SAMPLE_RATE;
                phaseLow += 2.0 * Math.PI * freq * 0.5f * wobble / SAMPLE_RATE;

                float attack = MathF.Min(t / 0.012f, 1f);
                float body = attack * MathF.Exp(-t * 1.6f) * (0.75f + 0.25f * MathF.Sin(2f * MathF.PI * 6f * t));

                signal[i] = body * (0.7f * (float)Math.Sin(phase) + 0.45f * (float)Math.Sin(phaseLow))
                    + air[i] * 0.35f * attack * MathF.Exp(-t * 2.2f);
            }

            ApplyReverb(signal, roomScale: 0.5f, wet: 0.2f, decay: 0.3f);
            Loudness(signal, targetRms: 0.16f, ceiling: 0.95f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// The wormhole shutting (#230): 0.45 s. A bubble's bloop - a sine sweeping up from 150 Hz to 720 Hz in
        /// seventy milliseconds and dying as it goes - over a soft low thump, so it pops round rather than cracks.
        /// </summary>
        private SoundEffect BakeWormholePop()
        {
            const float duration = 0.45f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            double phase = 0.0;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;

                float sweep = MathF.Min(t / 0.07f, 1f);
                float freq = 150f * MathF.Pow(720f / 150f, sweep);
                phase += 2.0 * Math.PI * freq / SAMPLE_RATE;

                float attack = MathF.Min(t / 0.003f, 1f);
                signal[i] = attack * ((float)Math.Sin(phase) * 0.8f * MathF.Exp(-t * 16f)
                    + MathF.Sin(2f * MathF.PI * 68f * t) * 0.6f * MathF.Exp(-t * 22f));
            }

            ApplyReverb(signal, roomScale: 0.35f, wet: 0.16f, decay: 0.18f);
            Loudness(signal, targetRms: 0.22f, ceiling: 0.97f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// The party popper that opens the celebration: a dry paper crack and the rustle of confetti after it.
        /// Deliberately close and dry where the shells are big and wet — it is the one sound in the celebration
        /// that happens in the room rather than in the sky, which is what makes the shells read as distant.
        /// </summary>
        private SoundEffect BakePartyPopper()
        {
            const float duration = 0.55f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            //The crack of the paper: bright, hard and over almost at once.
            AddNoiseBurst(signal, window: 0.02f, decay: 130f, gain: 1.0f, cutoff: 9000f);

            //A short body under it so it has a pop rather than a click.
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                float freq = 220f * MathF.Pow(0.45f, t / 0.05f);
                signal[i] += MathF.Sin(2f * MathF.PI * freq * t) * 0.45f * MathF.Exp(-t * 40f);
            }

            //Confetti: a fine, dry rustle falling away. High and quiet, no reverb of its own to speak of.
            float[] confetti = BandPass(MakeNoiseArray(samples, seed: 2718), 3200f, 9000f);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                signal[i] += confetti[i] * 0.20f * MathF.Exp(-t * 6.5f) * MathF.Min(1f, t / 0.02f);
            }

            ApplyReverb(signal, roomScale: 0.35f, wet: 0.18f, decay: 0.18f);

            //Driven rather than peak-normalised, for the reason the burst is: this is a transient with a tail,
            //and scaling it by its own crack leaves the crack loud and everything under it inaudible.
            Loudness(signal, targetRms: 0.24f, ceiling: 0.98f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// Mixes a short burst of low-passed noise into <paramref name="signal"/> at its start. White noise
        /// alone hisses; the one-pole low-pass rounds it into a transient with mass.
        /// </summary>
        private static void AddNoiseBurst(float[] signal, float window, float decay, float gain, float cutoff)
        {
            int windowSamples = (int)(SAMPLE_RATE * window);
            if (windowSamples > signal.Length) windowSamples = signal.Length;

            //One-pole low-pass: a single weighted average of the previous output, cheap and stable enough for a
            //transient. The coefficient comes from the cutoff.
            float dt = 1f / SAMPLE_RATE;
            float rc = 1f / (2f * MathF.PI * cutoff);
            float alpha = dt / (rc + dt);
            float prev = 0f;

            for (int i = 0; i < windowSamples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                float white = Noise(i);

                //Filter the noise in place before mixing it in.
                prev += alpha * (white - prev);
                float filtered = prev;

                signal[i] += filtered * gain * MathF.Exp(-t * decay);
            }
        }

        /// <summary>
        /// The firework report made to sit under the music rather than pound over it (#552): a fourth-order low-pass at
        /// <see cref="BURST_SOFTEN_HZ"/> (two Butterworth sections, a Linkwitz–Riley slope) takes off the knock above the
        /// boom, and a raised-cosine fade over <see cref="BURST_FADE_IN_SECONDS"/> rounds the click at the head. In place,
        /// before <see cref="Loudness"/>. On the shipping render it moves the share of energy between 500 Hz and 2 kHz from
        /// 4.7 % to 2.1 % and leaves under 0.1 % above that; the boom under 200 Hz is untouched.
        /// </summary>
        private static void SoftenReport(float[] signal)
        {
            LowPassBiquad(signal, BURST_SOFTEN_HZ);
            LowPassBiquad(signal, BURST_SOFTEN_HZ);

            int fade = Math.Min(signal.Length, (int)(BURST_FADE_IN_SECONDS * SAMPLE_RATE));
            for (int i = 0; i < fade; i++) signal[i] *= 0.5f - 0.5f * MathF.Cos(MathF.PI * i / fade);
        }

        /// <summary>A second-order Butterworth low-pass (RBJ, Q 1/√2), in place, in doubles for a clean state at a low cutoff.</summary>
        private static void LowPassBiquad(float[] signal, float cutoff)
        {
            double w = 2.0 * Math.PI * cutoff / SAMPLE_RATE, cos = Math.Cos(w), alpha = Math.Sin(w) / (2.0 * 0.70710678);
            double a0 = 1.0 + alpha;
            double b0 = (1.0 - cos) / 2.0 / a0, b1 = (1.0 - cos) / a0, b2 = b0, a1 = -2.0 * cos / a0, a2 = (1.0 - alpha) / a0;

            double z1 = 0.0, z2 = 0.0;
            for (int i = 0; i < signal.Length; i++)
            {
                double x = signal[i], y = b0 * x + z1;
                z1 = b1 * x - a1 * y + z2;
                z2 = b2 * x - a2 * y;
                signal[i] = (float)y;
            }
        }

        /// <summary>
        /// A one-pole low-pass applied to a whole array, returning a new filtered array. Used to shape a noise
        /// layer into a low rumble: white noise low-passed to a few hundred Hz stops hissing and starts to boom.
        /// </summary>
        private static float[] LowPassArray(float[] input, float cutoff)
        {
            float dt = 1f / SAMPLE_RATE;
            float rc = 1f / (2f * MathF.PI * cutoff);
            float alpha = dt / (rc + dt);

            float[] output = new float[input.Length];
            float prev = 0f;
            for (int i = 0; i < input.Length; i++)
            {
                prev += alpha * (input[i] - prev);
                output[i] = prev;
            }

            return output;
        }

        /// <summary>An array of deterministic white noise, for layers that need a sustained (if brief) noise source.</summary>
        private static float[] MakeNoiseArray(int samples) => MakeNoiseArray(samples, seed: 0);

        /// <summary>
        /// <inheritdoc cref="MakeNoiseArray(int)"/>
        /// <para>
        /// The seed matters whenever one bake mixes <b>two</b> noise layers: <see cref="Noise(int, int)"/> is a
        /// function of the sample index, so two unseeded layers are the SAME sequence and only differ by how
        /// they were filtered. Summing two filtered copies of one noise sequence is correlated — it thins out
        /// and starts to sound like a single filtered source rather than like two separate things happening.
        /// </para>
        /// </summary>
        private static float[] MakeNoiseArray(int samples, int seed)
        {
            float[] noise = new float[samples];
            for (int i = 0; i < samples; i++) noise[i] = Noise(i, seed);
            return noise;
        }

        /// <summary>
        /// A one-pole band-pass: low-pass to <paramref name="hi"/> then subtract the low-passed-to-<paramref name="lo"/>
        /// residue, isolating the band between them. Used to confine a noise layer to the ear's most sensitive
        /// range for presence at low playback volume.
        /// </summary>
        private static float[] BandPass(float[] input, float lo, float hi)
        {
            float[] lower = LowPassArray(input, hi);
            float[] band = LowPassArray(lower, lo);

            float[] output = new float[input.Length];
            for (int i = 0; i < input.Length; i++) output[i] = lower[i] - band[i];
            return output;
        }

        /// <summary>
        /// A Schroeder reverb — four parallel comb filters summed and passed through two series all-pass filters
        /// (the Freeverb topology). The combs build the dense tail; the all-passes smear it so it reads as
        /// ambience rather than distinct echoes. Processed in place, adding a "wet" tail to the dry signal.
        /// </summary>
        private static void ApplyReverb(float[] signal, float roomScale, float wet, float decay)
        {
            int length = signal.Length;

            //Comb and all-pass delay lengths in samples (prime-ish, from Freeverb's constants), scaled by the
            //room so a smaller space claps back sooner.
            int[] combDelays =
            {
                (int)(1116 * roomScale), (int)(1188 * roomScale),
                (int)(1277 * roomScale), (int)(1356 * roomScale)
            };
            int[] allpassDelays = { (int)(556 * roomScale), (int)(441 * roomScale) };

            //Feedback gain derived from the decay time: longer tail, higher feedback — but capped short of the
            //point where the comb rings forever.
            float feedback = MathHelper.Clamp(0.7f + decay * 0.25f, 0.5f, 0.84f);

            float[] wetSignal = new float[length];

            //Each comb is a feedback delay line; their staggered lengths are what make the tail dense rather
            //than a single echo.
            foreach (int delay in combDelays)
            {
                if (delay < 1) continue;
                float[] buffer = new float[delay];
                int idx = 0;
                for (int i = 0; i < length; i++)
                {
                    float output = buffer[idx];
                    buffer[idx] = signal[i] + output * feedback;
                    if (++idx >= delay) idx = 0;
                    wetSignal[i] += output;
                }
            }

            //Average the four combs before the all-passes colour them.
            float combScale = 0.25f;
            for (int i = 0; i < length; i++) wetSignal[i] *= combScale;

            //Two all-passes in series smear the comb output into an even wash.
            foreach (int delay in allpassDelays)
            {
                if (delay < 1) continue;
                float[] buffer = new float[delay];
                int idx = 0;
                for (int i = 0; i < length; i++)
                {
                    float buffered = buffer[idx];
                    float output = -wetSignal[i] + buffered;
                    buffer[idx] = wetSignal[i] + buffered * 0.5f;
                    if (++idx >= delay) idx = 0;
                    wetSignal[i] = output;
                }
            }

            //Dry/wet mix. The wet path is scaled down a touch — it is ambience, not the main event.
            float dryGain = 1f - wet * 0.5f;
            for (int i = 0; i < length; i++)
                signal[i] = signal[i] * dryGain + wetSignal[i] * wet;
        }

        /// <summary>
        /// Scales <paramref name="signal"/> so its peak magnitude reaches <paramref name="target"/>. Prevents the
        /// layered sources from clipping when summed, and keeps every effect at a comparable loudness.
        /// </summary>
        private static void Normalize(float[] signal, float target)
        {
            float peak = 0f;
            for (int i = 0; i < signal.Length; i++)
            {
                float a = MathF.Abs(signal[i]);
                if (a > peak) peak = a;
            }

            if (peak < 1e-6f) return;
            float scale = target / peak;
            for (int i = 0; i < signal.Length; i++) signal[i] *= scale;
        }

        /// <summary>
        /// Drives <paramref name="signal"/> to a target RMS and then saturates it softly to
        /// <paramref name="ceiling"/> through a <c>tanh</c>. What a big report needs instead of
        /// <see cref="Normalize"/>.
        /// <para>
        /// <b>Peak normalisation is exactly wrong for an explosion.</b> Its loudest sample is the crack — a few
        /// milliseconds tall and thin — so scaling the peak to 1 scales the <i>body</i> down by whatever that
        /// transient happened to reach, and what is left is a tick with a quiet thud behind it. That is the
        /// difference between a bang and a click, and it is why every explosion sound effect ever made is
        /// compressed rather than normalised. Driving the RMS instead sets how loud the sound actually IS, and
        /// the tanh rounds the transient off rather than clipping it square.
        /// </para>
        /// </summary>
        private static void Loudness(float[] signal, float targetRms, float ceiling)
        {
            double sum = 0.0;
            for (int i = 0; i < signal.Length; i++) sum += signal[i] * (double)signal[i];

            float rms = (float)Math.Sqrt(sum / Math.Max(1, signal.Length));
            if (rms < 1e-6f) return;

            float drive = targetRms / rms;
            for (int i = 0; i < signal.Length; i++) signal[i] = MathF.Tanh(signal[i] * drive) * ceiling;
        }

        /// <summary>
        /// A smooth feed-forward compressor: wherever the signal's level, followed with the given attack and
        /// release, rises over <paramref name="threshold"/>, it is turned down by <paramref name="ratio"/>. What a
        /// sound that has to be louder without being <i>distorted</i> takes instead of <see cref="Loudness"/> (#389).
        /// <para>
        /// <b>The difference from Loudness is the whole reason this exists.</b> A <c>tanh</c> bends the waveform
        /// itself, sample by sample, and the odd harmonics it adds to a low boom are heard as "digital" — the owner's
        /// word for the blast's second bake. A compressor changes a <i>gain</i>, slowly, and leaves the shape of the
        /// wave alone. The level is followed on the squared signal rather than its magnitude, and with an attack in
        /// tens of milliseconds, so that a 44 Hz boom is not itself turned up and down at 44 Hz — which would be the
        /// tanh's fault arriving by another door.
        /// </para>
        /// <para>
        /// <b>It looks ahead</b> by <paramref name="lookaheadSeconds"/>: the level that sets a sample's gain is read
        /// that far in front of it. Without that, a transient on the very first samples — a blast's crack — rises
        /// faster than any attack in tens of milliseconds can follow, sails through untouched, and then holds the
        /// peak that the caller's normalisation divides everything else down by. Measured on the blast's first
        /// two-half bake: crest factor 7.63 and a quieter sound than the bake before it, which had no compressor at
        /// all. Reading ahead is safe in place, since the samples read have not been changed yet.
        /// </para>
        /// </summary>
        private static void Compress(float[] signal, float threshold, float ratio, float attackSeconds, float releaseSeconds,
            float lookaheadSeconds = 0f)
        {
            float attack = MathF.Exp(-1f / (attackSeconds * SAMPLE_RATE));
            float release = MathF.Exp(-1f / (releaseSeconds * SAMPLE_RATE));
            float exponent = 1f - 1f / ratio;
            int lookahead = (int)(lookaheadSeconds * SAMPLE_RATE);
            float squared = 0f;

            for (int i = 0; i < signal.Length; i++)
            {
                float ahead = signal[Math.Min(i + lookahead, signal.Length - 1)];
                float power = ahead * ahead;
                float coefficient = power > squared ? attack : release;
                squared = coefficient * squared + (1f - coefficient) * power;

                float level = MathF.Sqrt(squared);
                if (level > threshold) signal[i] *= MathF.Pow(threshold / level, exponent);
            }
        }

        /// <summary>
        /// A look-ahead peak limiter: no sample leaves above <paramref name="ceiling"/>, and the gain that keeps
        /// it there comes down <i>before</i> the peak arrives and recovers over <paramref name="releaseSeconds"/>
        /// — so a spike is turned down rather than cut off, and the wave keeps its shape (#389).
        /// <para>
        /// <b><see cref="Compress"/> cannot do this job, and the reason is what it listens to.</b> It follows a level
        /// averaged over its attack, and a spike a few samples long barely moves an average. Measured on the blast's
        /// bake with the shrapnel mixed in at a stated RMS balance: the compressor took the body down and let the
        /// noise spikes of the shrapnel's tear straight through, the final peak normalisation divided everything by
        /// them, and the crest factor went to 9.47 — a louder mix on paper and a quieter sound. A limiter reads the
        /// peak itself: each sample's gain is the smallest the next <paramref name="lookaheadSeconds"/> will need,
        /// taken instantly, and allowed back up only slowly.
        /// </para>
        /// </summary>
        private static void Limit(float[] signal, float ceiling, float lookaheadSeconds, float releaseSeconds)
        {
            int lookahead = Math.Max(1, (int)(lookaheadSeconds * SAMPLE_RATE));
            float release = MathF.Exp(-1f / (releaseSeconds * SAMPLE_RATE));
            float gain = 1f;

            for (int i = 0; i < signal.Length; i++)
            {
                //The loudest sample this one's gain has to have made room for by the time it arrives. Bake-time
                //only, so the plain window scan is cheap enough: a few milliseconds per sound.
                float peak = 0f;
                int end = Math.Min(i + lookahead, signal.Length);
                for (int j = i; j < end; j++) peak = MathF.Max(peak, MathF.Abs(signal[j]));

                float needed = peak > ceiling ? ceiling / peak : 1f;

                //Down at once, up slowly.
                gain = needed < gain ? needed : needed + (gain - needed) * release;

                signal[i] *= gain;
            }
        }

        /// <summary>
        /// Slap-back repeats: a few discrete, progressively darker and quieter copies of the signal delayed
        /// behind it. This — not the reverb — is what makes a firework sound like it went off <i>over</i>
        /// something: the report reaches you once through the air and then again off every building, hillside
        /// and water surface around, which the ear reads as a long rolling rumble after the bang. A reverb
        /// alone gives a smooth wash and no roll.
        /// </summary>
        private static void RollingEcho(float[] signal, int taps, float firstDelaySeconds, float spread, float feedback, float mix)
        {
            float[] dry = (float[])signal.Clone();

            //Delays are spaced by an IRRATIONAL ratio and start inside the ear's fusion window. Both matter,
            //and getting them wrong is audible immediately: at four taps 60-85 ms apart the ear resolves each
            //one as its own event and the report comes out as "bum-bum-bum-bum" — a flutter echo, the sound of
            //a corridor, not of a firework over a city. Under ~40 ms and closely spaced they fuse into one
            //event with a tail, and an irrational spacing stops the repeats reinforcing into a pitch.
            for (int tap = 1; tap <= taps; tap++)
            {
                int delay = (int)(SAMPLE_RATE * firstDelaySeconds * MathF.Pow(spread, tap - 1));
                if (delay >= signal.Length) break;

                //Scaled by mix as well as by the decay, and that is what keeps the ATTACK at the front. The
                //first taps land 20-60 ms behind the crack, so at a high gain they add a second wavefront on
                //top of it: the envelope stops peaking on the first sample and climbs to a maximum a tenth of
                //a second in, which the ear hears as a soft "whoomph" instead of a hard "BUM". The roll has to
                //sit clearly UNDER the direct report, not double it.
                float gain = mix * MathF.Pow(feedback, tap);

                //Each repeat is darker than the last: air and distance take the top off first, which is what
                //makes the roll recede rather than just repeat.
                float[] tapSignal = LowPassArray(dry, 2600f / (1f + tap * 0.55f));

                for (int i = delay; i < signal.Length; i++) signal[i] += tapSignal[i - delay] * gain;
            }
        }

        /// <summary>Wraps a float signal as a 16-bit little-endian PCM mono <see cref="SoundEffect"/>.</summary>
        private static SoundEffect ToSoundEffect(float[] signal)
        {
            byte[] pcm = new byte[signal.Length * 2];
            for (int i = 0; i < signal.Length; i++)
            {
                float s = MathHelper.Clamp(signal[i], -1f, 1f);
                short v = (short)(s * short.MaxValue);
                pcm[i * 2] = (byte)(v & 0xff);
                pcm[i * 2 + 1] = (byte)((v >> 8) & 0xff);
            }

            SoundEffect effect = new(pcm, SAMPLE_RATE, AudioChannels.Mono);

            //A capture recording its sound keeps the signal, to play it again in its own mix (#1179); every other run asks one bool
            if (Capture.CaptureSounds.Recording) Capture.CaptureSounds.Register(effect, signal, SAMPLE_RATE);
            return effect;
        }

        #region The ceiling's step (#500)

        /// <summary>
        /// The ceiling's step, spoken from the plate: the one event that moves the whole cluster was seen — the
        /// glass flashes, the wave runs down the balls — and never heard. Placed like a landing and attenuated with
        /// distance to the same floor; quiet by design, it says "look up" and does not compete with a shot or the
        /// music.
        /// <para>
        /// <b>Two sounds, as the flash has two colours (#726).</b> The red step (the pressure) is
        /// <c>Sfx/ceiling-step.ogg</c>, a heavy plate's drone and settle, or <see cref="BakeCeilingStep"/> when the file is
        /// not there. The blue step (<paramref name="feed"/>: a tall level's column brought back into
        /// reach) is <c>Sfx/ceiling-feed.ogg</c>, or <see cref="CeilingFeedSynth"/> when it is not: a rising, tonal sound in
        /// the mids, because it is good news and because the red one's bass, turned down, was not heard at all on the
        /// owner's monitor speakers.
        /// </para>
        /// <para>
        /// <b>A pour climbs.</b> A blue step is played <paramref name="semitones"/> above its written pitch: the session's
        /// <see cref="CeilingFeedPour"/> counts a run of feed steps a hold apart up a semitone a step, to a fifth, so a pour
        /// rises as it pours. Counted there, on the gameplay frame's own clock, because a pause stops the steps and must stop
        /// the pour with them.
        /// </para>
        /// </summary>
        /// <param name="plate">Where the glass is: the sound is placed there.</param>
        /// <param name="feed">A blue step (a tall level's feed) rather than a red one.</param>
        /// <param name="semitones">How far up its pour a blue step is (<see cref="CeilingFeedPour.Step"/>); 0 for a red one.</param>
        /// <returns>
        /// Which buffer spoke and the volume its voice was handed: the <c>[ceiling]</c> line prints them, the one record a
        /// run leaves that the step was heard, in which sound and how loud.
        /// </returns>
        public (string Cue, float Volume) PlayCeilingStep(Vector3 plate, bool feed, int semitones)
        {
            float level = feed ? CEILING_FEED_LEVEL : CEILING_LEVEL;
            float volume = MathHelper.Clamp(level * VolumeForDistance(DistanceTo(plate)) * Level, 0f, 1f);

            //A semitone is a twelfth of an octave, Play's own unit; the blue step's jitter stays well under half of one
            VoiceRing ring = feed ? _ceilingFeedRing : _ceilingRing;
            float pitch = feed ? semitones / 12f + NextPitch(0.02f) : NextPitch(0.04f);
            Speak(ring, plate, NEAR_WIDEN, volume, pitch);

            //Named after the RING that spoke, not after the request, so the log line is a check on the routing: a blue step
            //sent to the red step's voices would print the red step's cue
            return (ring == _ceilingFeedRing ? _ceilingFeedCue : _ceilingStepCue, volume);
        }

        /// <summary>
        /// The step as a bake, for when the file is not there: a heavy plate moving — a hum falling from 70 to
        /// 48 Hz with its second harmonic over a rumble of low-passed noise — and a soft stop where the slide ends
        /// (0.6 units at 1.5 a second, 0.4 s): a 90 Hz thump with a click on its front so it settles rather than
        /// sounds a note. Bass-led and short; it is not the alarm, the flash is.
        /// </summary>
        private static SoundEffect BakeCeilingStep()
        {
            const float duration = 1.4f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                float u = t / duration;
                float freq = 70f - 22f * MathF.Min(1f, t / 0.5f);
                phase += 2f * MathF.PI * freq / SAMPLE_RATE;
                float env = MathF.Min(1f, t / 0.03f) * MathF.Pow(1f - u, 1.4f);
                signal[i] += (MathF.Sin(phase) + 0.35f * MathF.Sin(2f * phase)) * 0.55f * env;
            }

            float[] rumble = LowPassArray(MakeNoiseArray(samples, seed: 5003), 120f);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                float env = MathF.Min(1f, t / 0.02f) * MathF.Max(0f, 1f - t / 0.6f);
                signal[i] += rumble[i] * 0.8f * env;
            }

            int stopAt = (int)(SAMPLE_RATE * 0.42f);
            float thumpPhase = 0f;
            for (int i = stopAt; i < samples; i++)
            {
                float t = (float)(i - stopAt) / SAMPLE_RATE;
                thumpPhase += 2f * MathF.PI * (90f - 30f * MathF.Min(1f, t / 0.15f)) / SAMPLE_RATE;
                signal[i] += MathF.Sin(thumpPhase) * 0.7f * MathF.Exp(-t / 0.12f) + Noise(i) * 0.15f * MathF.Exp(-t / 0.006f);
            }

            ApplyReverb(signal, roomScale: 0.5f, wet: 0.18f, decay: 0.3f);
            Normalize(signal, 0.9f);
            return ToSoundEffect(signal);
        }

        #endregion

        #region The line's cut (#434)

        /// <summary>
        /// The cluster has reached the line and the net is cutting it (#434): the one sound of the loss, started on
        /// the frame the cluster crosses and placed at the crossing point the camera is flying to — so it is also
        /// where the player's ear is sent while their eye is still on its way. Loud on purpose and on a flat law:
        /// this is the level's own ending, there is exactly one of it, and the lens is about to stand thirteen
        /// units from it whatever the stand was at the crossing. The sound is <c>Sfx/line-loss.ogg</c> when the
        /// file is there (#482's route — a laser searing metal, picked by measurement) and <see cref="BakeLineLoss"/>
        /// when it is not. The music is not touched: the ending's own fade is the result page's to make.
        /// </summary>
        public void PlayLineLoss(Vector3 crossing)
        {
            //The cut takes over from a touch still sounding, so the one moment of the loss is not the same laser heard
            //twice at once. A loss comes a whole rescue window after its touch (#1334), which has ended by then, so this
            //is only for a staged loss (lineloss=) or a crossing re-touched at the window's end.
            _lineTouchRing.StopAll();

            _lineLossPitch = NextPitch(0.03f);
            _lineLossVoice = Speak(_lineLossRing, crossing, NEAR_WIDEN, MathHelper.Clamp(LINE_LOSS_LEVEL * Level, 0f, 1f), _lineLossPitch);
        }

        /// <summary>
        /// The cut dragged down with the slowed world (#1330): <paramref name="octaves"/> (0 or less) under the pitch it was
        /// struck at, asked every frame of the loss's beat, so it lowers and lengthens as the world slows and comes back up
        /// as the page arrives. Nothing once the voice has ended or gone to another sound.
        /// </summary>
        internal void SlowLineLoss(float octaves)
        {
            if (_lineLossVoice == null || _lineLossVoice.IsDisposed || _lineLossVoice.State != SoundState.Playing) return;
            _lineLossVoice.Pitch = MathHelper.Clamp(_lineLossPitch + octaves, -1f, 1f);
        }

        /// <summary>
        /// A ball of the cluster has swung onto the line — its surface into the net (#669). The line forgives a swing
        /// (#239), so nothing else happens, and until this nothing was heard either: the owner's note was that the
        /// lasers cutting into the balls sound only the first time, and the first time is the loss, the one moment
        /// that had a sound. Short and well under the cut, from the same signal, placed where the ball touched and
        /// on the cut's flat law; the pitch wanders further than the cut's, since unlike it this can repeat.
        /// </summary>
        public void PlayLineTouch(Vector3 at)
        {
            Speak(_lineTouchRing, at, NEAR_WIDEN, MathHelper.Clamp(LINE_TOUCH_LEVEL * Level, 0f, 1f), NextPitch(0.06f));
        }

        /// <summary>
        /// The net that ended the level stands under the result page (#702): the session says so every frame it does.
        /// A dead man's switch, consumed by <see cref="UpdateLineHum"/> - the hum lives exactly as long as it is said,
        /// so every way off the page (Retry, Next Level, the main menu with the session kept or torn down) silences it
        /// without anyone having to say stop.
        /// </summary>
        internal void HoldLineHum() => _lineHumHeld = true;

        /// <summary>
        /// The cluster is under the line and the player has the rescue window to cut it free (#1334): the net is heard
        /// cutting, the hum's loops at <see cref="LINE_CUTTING_LEVEL"/>, rising by <see cref="LINE_CUTTING_RISE"/> octaves as
        /// <paramref name="spent"/> (the share of the window gone, 0 to 1) runs out. Said every frame the window runs, the
        /// dead man's switch <see cref="HoldLineHum"/> is: a cluster cut free silences it by not asking any more.
        /// </summary>
        internal void HoldLineCutting(float spent)
        {
            _lineCuttingHeld = true;
            _lineCuttingSpent = MathHelper.Clamp(spent, 0f, 1f);
        }

        /// <summary>
        /// The hum, once a frame from the audio director: up over <see cref="LINE_HUM_FADE_IN_SECONDS"/> while it was
        /// held this frame (and the game is not paused), down over <see cref="LINE_HUM_FADE_OUT_SECONDS"/> when not, and
        /// the one looped voice stopped once silent. One voice whatever happens, so three losses in a row cannot stack
        /// three hums.
        /// </summary>
        internal void UpdateLineHum(bool paused, float elapsed)
        {
            bool cutting = _lineCuttingHeld && !paused;
            bool wanted = (_lineHumHeld || _lineCuttingHeld) && !paused;
            _lineHumHeld = false;
            _lineCuttingHeld = false;

            float fadeIn = cutting ? LINE_CUTTING_FADE_IN_SECONDS : LINE_HUM_FADE_IN_SECONDS;
            float step = elapsed / (wanted ? fadeIn : LINE_HUM_FADE_OUT_SECONDS);
            _lineHumPresence = wanted ? MathF.Min(1f, _lineHumPresence + step) : MathF.Max(0f, _lineHumPresence - step);

            if (_lineHumPresence <= 0f)
            {
                if (_lineHumVoiceA != null && _lineHumVoiceA.State != SoundState.Stopped) _lineHumVoiceA.Stop();
                if (_lineHumVoiceB != null && _lineHumVoiceB.State != SoundState.Stopped) _lineHumVoiceB.Stop();
                return;
            }

            _lineHumVoiceA ??= Looped(_lineHumA);
            _lineHumVoiceB ??= Looped(_lineHumB);

            //Smoothstepped, so it neither starts nor stops on a corner; the two loops at equal power, being two takes
            //of a noise and not one signal twice
            float shaped = _lineHumPresence * _lineHumPresence * (3f - 2f * _lineHumPresence);
            if (wanted)
            {
                _lineHumLevel = cutting ? LINE_CUTTING_LEVEL : LINE_HUM_LEVEL;
                _lineHumPitch = cutting ? LINE_CUTTING_RISE * _lineCuttingSpent : 0f;
            }

            float volume = MathHelper.Clamp(_lineHumLevel * Level * shaped * 0.7071f, 0f, 1f);
            float pitch = _lineHumPitch;
            _lineHumVoiceA.Volume = volume;
            _lineHumVoiceB.Volume = volume;
            _lineHumVoiceA.Pitch = pitch;
            _lineHumVoiceB.Pitch = pitch;
            if (_lineHumVoiceA.State != SoundState.Playing) VoiceBudget.TryPlay(_lineHumVoiceA, VoiceClass.Event, "line-hum");
            if (_lineHumVoiceB.State != SoundState.Playing) VoiceBudget.TryPlay(_lineHumVoiceB, VoiceClass.Event, "line-hum");
        }

        private static SoundEffectInstance Looped(SoundEffect effect)
        {
            SoundEffectInstance voice = effect.CreateInstance();
            voice.IsLooped = true;
            if (Capture.CaptureSounds.Recording) Capture.CaptureSounds.RegisterInstance(voice, effect);
            return voice;
        }

        //Where in the cut the hum's loops are taken from (#702), measured on the recording. ONE loop, however smooth its
        //seam, PULSED: a loop repeats its own swells exactly, and the 0.7 s one's 25 ms envelope varied by 32 % and
        //correlated with itself at 0.96 a period on - a beat every 0.7 s. So the hum is TWO loops of incommensurate
        //lengths sounding together, each ridden flat over 80 ms windows (LineHumFrom): the sum's envelope varies by 10 %,
        //and its strongest repeat is 2.65 s on at 0.50 (sampled offline on the recording, and in the game's own output
        //through a loopback). A is the body's steadiest 0.7 s (15 % in 50 ms windows, the least of any stretch that long),
        //B a 0.53 s stretch overlapping it; both and their crossfades end inside the bake's 1.7 s hold too.
        private const float LINE_HUM_A_FROM_SECONDS = 0.4f;
        private const float LINE_HUM_A_SECONDS = 0.7f;
        private const float LINE_HUM_A_CROSSFADE_SECONDS = 0.15f;
        private const float LINE_HUM_B_FROM_SECONDS = 0.55f;
        private const float LINE_HUM_B_SECONDS = 0.53f;
        private const float LINE_HUM_B_CROSSFADE_SECONDS = 0.12f;
        private const float LINE_HUM_FLATTEN_SECONDS = 0.08f;
        private const float LINE_HUM_RMS = 0.2f;

        //The hum's voicing (#702, VoiceLineHum). The cut's body is a mains hum - 100 Hz and its harmonics at 200, 400 and
        //600 - with 89 % of its energy under 300 Hz and 7 % between 300 Hz and 4 kHz (measured on line-loss.ogg's 0.4-1.1
        //s), so on speakers without bass it was all but gone. A fourth-order high-pass at 300 Hz keeps the 400 and 600
        //harmonics, which carry the same pitch to an ear that does not get the fundamental; a second-order low-pass at
        //3.5 kHz keeps the voicing from turning into hiss; a quarter of the untouched loop is mixed back for the body on
        //speakers that have one. Measured on both loops' stretches at one loudness (this code's filters, ported): 300 Hz-4
        //kHz +10.4 dB, under 300 Hz -7.0 dB, over 4 kHz -1.0 dB (the owner wants no hiss in the game's sounds).
        private const float LINE_HUM_HIGH_PASS_HZ = 300f;
        private const float LINE_HUM_LOW_PASS_HZ = 3500f;
        private const float LINE_HUM_DRY = 0.25f;

        /// <summary>
        /// One of the hum's loops out of the cut's own <paramref name="cut"/> signal (#702): <paramref name="seconds"/> of
        /// it from <paramref name="fromSeconds"/>, its first <paramref name="crossfadeSeconds"/> crossfaded at equal power
        /// with what follows its end so the end runs on into the start, then ridden flat - divided by its own RMS over
        /// <see cref="LINE_HUM_FLATTEN_SECONDS"/>, taken round the loop so the seam is ridden like the rest - and
        /// peak-normalised as the touch is. A signal too short for the window gives what it has.
        /// </summary>
        private static float[] LineHumFrom(float[] cut, float fromSeconds, float seconds, float crossfadeSeconds)
        {
            int from = Math.Min((int)(fromSeconds * SAMPLE_RATE), cut.Length - 1);
            int fade = (int)(crossfadeSeconds * SAMPLE_RATE);
            int length = Math.Max(1, Math.Min((int)(seconds * SAMPLE_RATE), cut.Length - from - fade));
            fade = Math.Max(0, Math.Min(fade, cut.Length - from - length));

            float[] loop = new float[length];
            for (int i = 0; i < length; i++)
            {
                float sample = cut[from + i];
                if (i < fade)
                {
                    float t = (i + 0.5f) / fade;
                    sample = sample * MathF.Sin(t * MathF.PI * 0.5f) + cut[from + length + i] * MathF.Cos(t * MathF.PI * 0.5f);
                }
                loop[i] = sample;
            }

            loop = VoiceLineHum(loop);

            //Ridden flat: the running mean square over a window centred on each sample, round the loop
            int window = Math.Max(1, Math.Min((int)(LINE_HUM_FLATTEN_SECONDS * SAMPLE_RATE), length));
            double total = 0.0;
            for (int i = 0; i < length; i++) total += loop[i] * (double)loop[i];
            float meanRms = (float)Math.Sqrt(total / length);

            double windowSum = 0.0;
            for (int k = -window / 2; k < window - window / 2; k++)
            {
                float v = loop[((k % length) + length) % length];
                windowSum += v * (double)v;
            }

            float[] flat = new float[length];
            for (int i = 0; i < length; i++)
            {
                float rms = (float)Math.Sqrt(Math.Max(windowSum, 0.0) / window);
                flat[i] = loop[i] * meanRms / Math.Max(rms, 1e-4f);

                //Slide the window one sample on, round the loop
                float leaving = loop[((i - window / 2) % length + length) % length];
                float entering = loop[((i + window - window / 2) % length + length) % length];
                windowSum += entering * (double)entering - leaving * (double)leaving;
            }

            //To one loudness and not one peak: the two loops have to stand equal or the longer one's beat rides over the
            //other's (peak-normalised, the 0.7 s loop led and the sum still repeated at 0.75 every 0.7 s, in game)
            Loudness(flat, targetRms: LINE_HUM_RMS, ceiling: 0.95f);
            return flat;
        }

        /// <summary>
        /// The hum's loop voiced up into the mids for speakers without bass (#702, see <see cref="LINE_HUM_HIGH_PASS_HZ"/>):
        /// the loop band-passed, matched to the loop's own RMS, plus <see cref="LINE_HUM_DRY"/> of the loop. Every filter
        /// runs round the loop (<see cref="PeriodicBiquad"/>), so the seam stays as clean as the crossfade made it.
        /// </summary>
        private static float[] VoiceLineHum(float[] loop)
        {
            float[] mids = (float[])loop.Clone();
            PeriodicBiquad(mids, LINE_HUM_HIGH_PASS_HZ, highPass: true);
            PeriodicBiquad(mids, LINE_HUM_HIGH_PASS_HZ, highPass: true);
            PeriodicBiquad(mids, LINE_HUM_LOW_PASS_HZ, highPass: false);

            double dry = 0.0, wet = 0.0;
            for (int i = 0; i < loop.Length; i++)
            {
                dry += loop[i] * (double)loop[i];
                wet += mids[i] * (double)mids[i];
            }

            float match = wet > 0.0 ? (float)Math.Sqrt(dry / wet) : 0f;
            for (int i = 0; i < loop.Length; i++) mids[i] = mids[i] * match + LINE_HUM_DRY * loop[i];

            return mids;
        }

        /// <summary>
        /// A second-order Butterworth section (RBJ, Q 1/√2), high- or low-pass, in place, over a signal that LOOPS: one
        /// pass round it first with the output thrown away, so the state the filter starts the kept pass with is the one
        /// the loop's own end leaves - the steady periodic response, with no start-up transient at the head to click at
        /// every seam. The sections here are a few hundred hertz and up, settled in milliseconds, so one lap is plenty.
        /// </summary>
        private static void PeriodicBiquad(float[] loop, float cutoff, bool highPass)
        {
            double w = 2.0 * Math.PI * cutoff / SAMPLE_RATE, cos = Math.Cos(w), alpha = Math.Sin(w) / (2.0 * 0.70710678);
            double a0 = 1.0 + alpha;
            double b0 = (highPass ? (1.0 + cos) : (1.0 - cos)) / 2.0 / a0;
            double b1 = (highPass ? -(1.0 + cos) : (1.0 - cos)) / a0;
            double b2 = b0, a1 = -2.0 * cos / a0, a2 = (1.0 - alpha) / a0;

            double z1 = 0.0, z2 = 0.0;
            for (int lap = 0; lap < 2; lap++)
            {
                for (int i = 0; i < loop.Length; i++)
                {
                    double x = loop[i], y = b0 * x + z1;
                    z1 = b1 * x - a1 * y + z2;
                    z2 = b2 * x - a2 * y;
                    if (lap == 1) loop[i] = (float)y;
                }
            }
        }

        //Where in the cut the touch is taken from (#669): its held body, past the recording's slow rise, where the
        //hum and the sear are both full — with a click-free onset so it bites at once, and a release long enough not
        //to snap off. The window ends before BakeLineLoss's own hold lets go, so it is inside the bake's hold too -
        //keep it so if either moves.
        private const float LINE_TOUCH_FROM_SECONDS = 0.9f;
        private const float LINE_TOUCH_SECONDS = 0.6f;
        private const float LINE_TOUCH_ATTACK_SECONDS = 0.01f;
        private const float LINE_TOUCH_RELEASE_SECONDS = 0.25f;

        /// <summary>
        /// The touch cut out of the cut's own <paramref name="cut"/> signal (#669): <see cref="LINE_TOUCH_SECONDS"/> of
        /// it from <see cref="LINE_TOUCH_FROM_SECONDS"/>, with a linear attack and a raised-cosine release, then
        /// peak-normalised to 0.9 — which on the recording, already through the report law, only trims the window's
        /// peak (×0.92). A signal shorter than the window gives what it has.
        /// </summary>
        private static float[] LineTouchFrom(float[] cut)
        {
            int from = Math.Min((int)(LINE_TOUCH_FROM_SECONDS * SAMPLE_RATE), cut.Length - 1);
            int length = Math.Max(1, Math.Min((int)(LINE_TOUCH_SECONDS * SAMPLE_RATE), cut.Length - from));
            int attack = Math.Max(1, (int)(LINE_TOUCH_ATTACK_SECONDS * SAMPLE_RATE));
            int release = Math.Max(1, (int)(LINE_TOUCH_RELEASE_SECONDS * SAMPLE_RATE));

            float[] touch = new float[length];
            for (int i = 0; i < length; i++)
            {
                float gain = i < attack ? (float)i / attack : 1f;

                int toEnd = length - 1 - i;
                if (toEnd < release) gain *= 0.5f - 0.5f * MathF.Cos(MathF.PI * toEnd / release);

                touch[i] = cut[from + i] * gain;
            }

            Normalize(touch, 0.9f);
            return touch;
        }

        /// <summary>
        /// The cut as a bake, for when the file is not there: a laser going in — a thump with a click as it bites,
        /// then an electric hum (100 Hz and its second and third harmonics, buzzing at 7 Hz) that holds for the
        /// beat the camera holds and lets go — with the sear over it: noise in the 1.2–4 kHz band gated by a
        /// crackle of random impulses, and sparser, brighter ticks for the sparks. The hum leads and the sear sits
        /// well under it, because a sizzle that led would be the hiss the owner hears as "digital" (#498); the whole
        /// is rolled off at 6 kHz for the same reason. Peak-normalised, the report law is for the recording. The
        /// signal and not a buffer, since the touch is cut from the same one (#669).
        /// </summary>
        private static float[] BakeLineLoss()
        {
            const float duration = 2.6f;
            const float hold = 1.7f;
            int samples = (int)(SAMPLE_RATE * duration);
            float[] signal = new float[samples];

            Random random = new(434);
            float phase = 0f, thumpPhase = 0f;
            float lowA = 0f, lowB = 0f, highA = 0f, crackle = 0f, spark = 0f, roll = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SAMPLE_RATE;

                //The bite: a 55→32 Hz thump with a click on its front, gone within a tenth of a second
                float thumpFreq = 55f - 23f * MathF.Min(1f, t / 0.08f);
                thumpPhase += 2f * MathF.PI * thumpFreq / SAMPLE_RATE;
                float thump = MathF.Sin(thumpPhase) * MathF.Exp(-t * 18f) * 0.9f;
                float click = t < 0.004f ? ((float)random.NextDouble() * 2f - 1f) * (1f - t / 0.004f) * 0.5f : 0f;

                //The hum: up in 30 ms, held for the beat, then let go over the rest
                float humEnvelope = MathF.Min(1f, t / 0.03f) * (t < hold ? 1f : MathF.Exp(-(t - hold) * 4f));
                phase += 2f * MathF.PI * 100f / SAMPLE_RATE;
                float buzz = 0.85f + 0.15f * MathF.Sin(2f * MathF.PI * 7f * t);
                float hum = (MathF.Sin(phase) + 0.45f * MathF.Sin(2f * phase) + 0.25f * MathF.Sin(3f * phase)) * buzz * humEnvelope * 0.42f;

                //The sear: band-passed noise gated by a crackle (about 70 impulses a second, each dying in 8 ms)
                float noise = (float)random.NextDouble() * 2f - 1f;
                lowA += (noise - lowA) * 0.45f;
                lowB += (lowA - lowB) * 0.45f;
                highA += (lowB - highA) * 0.16f;
                float band = lowB - highA;
                if (random.NextDouble() < 70.0 / SAMPLE_RATE) crackle = 0.6f + 0.4f * (float)random.NextDouble();
                crackle *= 1f - 1f / (SAMPLE_RATE * 0.008f);
                float sear = band * (0.25f + crackle) * humEnvelope * 0.28f;

                //The sparks: sparser, brighter ticks — a spark is a tick, not a tone
                if (random.NextDouble() < 25.0 / SAMPLE_RATE) spark = 0.5f + 0.5f * (float)random.NextDouble();
                spark *= 1f - 1f / (SAMPLE_RATE * 0.002f);
                float sparks = (noise - lowA) * spark * humEnvelope * 0.35f;

                float sample = thump + click + hum + sear + sparks;

                //Rolled off at about 6 kHz — one pole — for warmth
                roll += (sample - roll) * 0.6f;
                signal[i] = roll;
            }

            Normalize(signal, 0.9f);
            return signal;
        }

        #endregion

        #region The generated effects (#482)

        /// <summary>
        /// A generated effect off disk: <c>Sfx/&lt;name&gt;.ogg</c> beside the executable, decoded through the music's own
        /// decoder and read back as <b>mono</b> — the tool writes both channels the same, and <c>Apply3D</c> takes one.
        /// Null when the file is absent or unreadable, and the caller bakes as before: a missing file is a sound the
        /// player still hears, not a crash, and a load path logs nothing (BestPractices 4).
        /// </summary>
        private static float[] TryLoadSfx(string name)
        {
            string path = Path.Combine(AppContext.BaseDirectory, SFX_DIRECTORY, name + ".ogg");
            if (!ShippedFiles.Exists(path)) return null;

            try
            {
                byte[] pcm;
                using (Stream file = ShippedFiles.OpenRead(path)) pcm = OggTrack.Decode(file, SAMPLE_RATE);
                float[] signal = new float[pcm.Length / 4];
                for (int i = 0; i < signal.Length; i++)
                    signal[i] = (short)(pcm[i * 4] | (pcm[i * 4 + 1] << 8)) / 32768f;
                return signal.Length > 0 ? signal : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// The file if there is one, put through the very law its bake uses, else the bake. A report — the shot at
        /// 0.27 RMS, the firework's burst at <see cref="BURST_TARGET_RMS"/> (0.30 until #552, and softened first) — takes
        /// <see cref="Loudness"/> with its bake's own figures; anything else is peak-normalised to 0.9 as its bake is.
        /// <para>
        /// <b>Why Loudness and not the blast's compressor (#498).</b> The first integration (#482) put a report through
        /// <see cref="Compress"/> and a 0.95 peak, on the reasoning that a <c>tanh</c> is what the owner called "digital"
        /// on the blast — and the burst came out 12 dB under the bake it replaced: −22.9 dBFS against the bake's −10.5,
        /// because a recording's crack sets the peak and a compressor cannot lift the body past it (the strongest
        /// setting tried reached −21.6). Measured on the two files: the bake's Loudness lands the burst at −13.2 dBFS
        /// with a drive of ×4.5 and the shot at −13.1 with ×2.1, and only 0.7 % and 0.2 % of their samples go past 1.5
        /// into the tanh — the crack alone is rounded, the body is scaled linearly. The blast's "digital" was a drive on a
        /// dense roar, where everything saturated; that is not this.
        /// </para>
        /// </summary>
        private static SoundEffect FromSfxOrBake(string name, Func<SoundEffect> bake, float targetRms = 0f, float ceiling = 0f,
            Action<float[]> prepare = null) => FromSfxOrBake(name, bake, out _, targetRms, ceiling, prepare);

        /// <summary>
        /// <see cref="FromSfxOrBake(string, Func{SoundEffect}, float, float, Action{float[]})"/>, saying which of the two it
        /// took in <paramref name="cue"/>: <c>&lt;name&gt;.ogg</c> for the file, <c>&lt;name&gt; bake</c> for the bake. For a
        /// sound whose log line names what was heard (the ceiling's steps, #726), so a run with the file missing says so.
        /// </summary>
        private static SoundEffect FromSfxOrBake(string name, Func<SoundEffect> bake, out string cue, float targetRms = 0f,
            float ceiling = 0f, Action<float[]> prepare = null)
        {
            float[] signal = TryLoadSfx(name);
            cue = signal != null ? name + ".ogg" : name + " bake";
            if (signal == null) return bake();

            //Shaping that belongs before the level is set (the burst's softening, #552): Loudness measures what is
            //left, so a low-pass run after it would take the level down with the knock.
            prepare?.Invoke(signal);

            if (targetRms > 0f) Loudness(signal, targetRms, ceiling);
            else Normalize(signal, 0.9f);

            return ToSoundEffect(signal);
        }

        /// <summary>
        /// The file through the report's law (<see cref="Loudness"/>), or null when it is not there: for a sound with no bake behind it.
        /// The splashes are those: the owner refused the synthesised one (#1361), so a missing recording is silence and never a stand-in.
        /// </summary>
        private static SoundEffect FromSfxOrSilence(string name, float targetRms)
        {
            float[] signal = TryLoadSfx(name);
            if (signal == null) return null;

            Loudness(signal, targetRms, SPLASH_CEILING);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// The generated landing on the bake's own colour ladder: the file resampled by 2^((type − <see cref="LANDED_SFX_ROOT_TYPE"/>)/6),
        /// a whole tone per colour exactly as <see cref="BakeLanded"/> tunes its note, times the material's <c>PitchScale</c>, so a
        /// colour is still told by its pitch and a material by its transposition. What a file cannot carry is the material's
        /// ring, partials and sub (#314): every material lands with the one timbre the owner chose, shifted.
        /// </summary>
        private SoundEffect LandedFromSfx(int type, in LandedMaterial material)
        {
            float ratio = material.PitchScale * MathF.Pow(2f, (type - LANDED_SFX_ROOT_TYPE) / 6f);
            float[] signal = Resample(_landedSfx, ratio);
            Normalize(signal, 0.9f);
            return ToSoundEffect(signal);
        }

        /// <summary>
        /// <paramref name="source"/> played <paramref name="ratio"/> times faster — a pitch shift by resampling, the tape
        /// way, so a higher colour is also a shorter thud, which is what a smaller thing sounds like. Linear interpolation:
        /// a thud has no top end for it to dull.
        /// </summary>
        private static float[] Resample(float[] source, float ratio)
        {
            int length = Math.Max(1, (int)(source.Length / ratio));
            float[] result = new float[length];
            for (int i = 0; i < length; i++)
            {
                float at = i * ratio;
                int index = (int)at;
                if (index >= source.Length - 1) { result[i] = source[^1]; continue; }
                float frac = at - index;
                result[i] = source[index] + (source[index + 1] - source[index]) * frac;
            }
            return result;
        }

        #endregion

        /// <summary>A cheap deterministic noise source for transients — quality is irrelevant for a few ms of crackle.</summary>
        private static float Noise(int i) => Noise(i, 0);

        /// <summary><inheritdoc cref="Noise(int)"/> <paramref name="seed"/> gives an independent sequence — see <see cref="MakeNoiseArray(int, int)"/>.</summary>
        private static float Noise(int i, int seed)
        {
            uint h = (uint)(i * 2654435761u) ^ 0x9E3779B9u ^ (uint)(seed * 374761393);
            h ^= h >> 13;
            h *= 0x85EBCA6Bu;
            h ^= h >> 16;
            return (h / (float)uint.MaxValue) * 2f - 1f;
        }

        #endregion

        public void Dispose()
        {
            //Voices first, buffers second: an instance holds a voice onto the buffer it was made from.
            _shootRing?.Dispose();
            if (_landedRings != null)
                foreach (VoiceRing[] row in _landedRings)
                    if (row != null) foreach (VoiceRing ring in row) ring?.Dispose();
            _releaseRing?.Dispose();
            _iceBreakRing?.Dispose();
            _ceilingRing?.Dispose();
            _ceilingFeedRing?.Dispose();
            _lineLossRing?.Dispose();
            _lineTouchRing?.Dispose();
            foreach (VoiceRing ring in _splashOneRings) ring?.Dispose();
            _splashManyRing?.Dispose();
            _lineHumVoiceA?.Dispose();
            _lineHumVoiceB?.Dispose();
            _blastRing?.Dispose();
            _launchRing?.Dispose();
            _burstRing?.Dispose();
            _volleyTickRing?.Dispose();
            _eruptionRing?.Dispose();
            _wormholeOpenRing?.Dispose();
            _wormholePopRing?.Dispose();
            _cutChargeRing?.Dispose();
            _toolDisarmRing?.Dispose();
            _cutSliceRing?.Dispose();

            _shoot?.Dispose();
            if (_landed != null)
                foreach (SoundEffect[] row in _landed)
                    if (row != null) foreach (SoundEffect effect in row) effect?.Dispose();
            _release?.Dispose();
            _iceBreak?.Dispose();
            _ceilingStep?.Dispose();
            _ceilingFeed?.Dispose();
            _lineLoss?.Dispose();
            _lineTouch?.Dispose();
            foreach (SoundEffect take in _splashOne) take?.Dispose();
            _splashMany?.Dispose();
            _lineHumA?.Dispose();
            _lineHumB?.Dispose();
            _blast?.Dispose();
            _fireworkLaunch?.Dispose();
            _fireworkBurst?.Dispose();
            _partyPopper?.Dispose();
            _snore?.Dispose();
            _wormholeOpen?.Dispose();
            _wormholePop?.Dispose();
            _uiClick?.Dispose();
            _shotRefused?.Dispose();
            _aimStop?.Dispose();
            _lastShots?.Dispose();
            _sparkJets?.Dispose();
            _confettiPuff?.Dispose();
            _crystalRing?.Dispose();
            _swarmRise?.Dispose();
            _cutCharge?.Dispose();
            _toolDisarm?.Dispose();
            _cutSlice?.Dispose();
            if (_streakBreak != null) foreach (SoundEffect breaking in _streakBreak) breaking?.Dispose();
            _starEarned?.Dispose();
            _newBest?.Dispose();
            _thunder?.Dispose();
            _eruption?.Dispose();
        }
    }
}
