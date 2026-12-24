using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Prazsky.Core.Render;
using System;
using System.Threading.Tasks;

namespace BS3D.Audio
{
    /// <summary>
    /// The scenes' ambient beds (#46): one looping texture per backdrop — surf for the sea, a wind for each
    /// terrain, a traffic rumble for the cities, a near-subliminal drone for space, a shimmer for the dream,
    /// hollow dripping air for the cavern — synthesized from raw PCM at startup like every other sound in
    /// the game, and crossfaded when the scene changes.
    /// <para>
    /// Everything here is <b>filtered noise, never a tone</b>: a bed sits under the music and the effects for
    /// the whole run, and anything with a pitch would either fight the music (whose key changes from recording
    /// to recording) or be noticed — and a bed that is noticed is a bed that is too loud. Each bed is a loop sealed
    /// the menu piece's way (its ring-out folded back onto its head, see <see cref="BakeScene"/>), with every
    /// envelope running a whole number of cycles per loop so nothing jumps at the seam.
    /// </para>
    /// <para>
    /// A bed is baked <b>on demand</b> (#592): the scene named is synthesized and converted on the thread pool,
    /// realized on the frame it lands and kept in a cache of <see cref="CACHED_BEDS"/>; the bed already sounding
    /// plays on until the new one fades in over it.
    /// </para>
    /// <para>
    /// The beds run on the front end as in play — the scene is on screen whether or not a session stands, so
    /// its sound is too, the same rule the clouds and the city's windows follow. <b>Not under the pause over a
    /// level, nor under the Jukebox</b>: the director fades them out there (<see cref="Duck"/>), because only
    /// one music is meant to be heard and nobody is playing (#704, #1243).
    /// </para>
    /// <para>
    /// <b>A bed sits at least <see cref="UNDER_MUSIC_DB"/> under the music of the chapter it plays in</b>, measured
    /// in the 300 Hz–4 kHz band the owner's monitor speakers play (#1243): the bed's band level against the median
    /// band level of the quietest track of the chapter's family, at the theme's level. The desert's wind sat 13.6 dB
    /// under <c>ember-stoner</c> and the owner heard it over the music; the nine beds nobody had picked out kept 18.3 dB
    /// or more. Each target RMS below is the scene's authored level with that margin met.
    /// </para>
    /// </summary>
    public sealed class ProceduralAmbience : IDisposable
    {
        /// <summary>
        /// The authored level of the beds, under everything else — atmosphere, not an event. Retuned by ear
        /// from 0.16 to a quarter of it: at 0.16 the beds sat OVER the theme and buried it, and an ambience
        /// the ear picks out over the music is an ambience that is too loud by definition.
        /// </summary>
        public const float AMBIENCE_VOLUME = 0.04f;

        /// <summary>
        /// The least a chapter's bed sits under its music, in dB, in the 300 Hz–4 kHz band (#1243): the bed's band
        /// level at <see cref="AMBIENCE_VOLUME"/> against the band median of the quietest track its chapter plays, at
        /// the theme's level. Not read by the code — the targets were cut to it — but the figure a new bed or a new
        /// track is measured against (<c>docs/game-feedback/ambience.md</c>).
        /// </summary>
        public const float UNDER_MUSIC_DB = 18f;

        //A scene change sweeps the whole backdrop in one frame; the sound follows over this instead, because
        //an atmosphere that cuts is a light switch and one that drags arrives after the scene has.
        private const float CROSSFADE_SECONDS = 1.5f;

        private const int SAMPLE_RATE = 44100;

        //Long enough that the ear has let go of a swell before the loop returns to it; every envelope below
        //is written in whole cycles of this length, which is half of what makes the seam inaudible.
        private const float LOOP_SECONDS = 16f;

        //How many realized beds are kept (#592). A session plays one scene, or two when a chapter turns, and
        //the scene page clicks through a few; three covers the bed sounding, the one fading out and the one
        //just left, so a player stepping back and forth on the scene page does not re-bake. All twenty were
        //baked and held for the whole run until #592 — ~2.8 MB of PCM a bed, ~56 MB resident (computed), and
        //the twenty SoundEffects realized on the main thread in ONE frame during the splash (measured 148–153
        //ms on the desktop), for a session that hears one or two of them.
        private const int CACHED_BEDS = 3;

        private readonly SoundEffect[] _cache = new SoundEffect[CACHED_BEDS];
        private readonly int[] _cacheScene = new int[CACHED_BEDS];
        private readonly long[] _cacheUsed = new long[CACHED_BEDS];
        private long _useClock;

        //At most one bed bakes at a time, on the thread pool, synthesis AND the float→16-bit conversion alike;
        //only the SoundEffect is made on the main thread, from the finished bytes.
        private Task<(byte[] Pcm, double Milliseconds)> _bake;
        private int _bakeScene = -1;

        //Only the two instances a crossfade needs are ever alive: the one fading out and the one fading in.
        //A bed's instance is made per arrival and disposed once it has fully faded — a scene change is a
        //click on the scene page, not a per-frame path.
        private SoundEffectInstance _from, _to;
        private int _fromScene = -1, _toScene = -1;
        private float _blend = 1f;      //0 = all _from, 1 = all _to

        private int _wanted = -1;
        private float _gain = 1f;
        private bool _volumesDirty;
        //Failed from the start when there is no audio device (#923): no bed is baked, none is played
        private bool _failed = !AudioDevice.Present;

        public ProceduralAmbience() => Array.Fill(_cacheScene, -1);

        /// <summary>
        /// The player's volume settings (master × ambience) — the beds have a row of their own, so taste in
        /// atmosphere is not chained to the effects. Written by the host's <c>ApplyVolumes</c>, the one writer.
        /// </summary>
        public float Gain
        {
            get => _gain;
            set { _gain = value; _volumesDirty = true; }
        }

        /// <summary>
        /// How much of the bed the moment lets through, 0–1, on top of the player's <see cref="Gain"/>: the Jukebox
        /// takes it to nothing while it is open (#704), so only its music is heard. Written by the director, which
        /// fades it; a write that changes nothing touches no voice.
        /// </summary>
        public float Duck
        {
            get => _duck;
            set
            {
                if (value == _duck) return;
                _duck = value;
                _volumesDirty = true;
            }
        }

        private float _duck = 1f;

        /// <summary>
        /// Names the scene whose bed should be sounding. Callable before its bed exists — the wish is kept, the
        /// bed is baked off the frame, and it fades in the frame it lands (the bed already sounding, if any,
        /// plays on until then). Called from the host's <c>SetScene</c>, the one scene writer.
        /// </summary>
        public void SetScene(SceneKind scene)
        {
            _wanted = (int)scene;
            if (!_failed) RequestBake();
        }

        /// <summary>Advances the crossfade and realizes the bakes. Called once a frame with wall-clock time.</summary>
        public void Update(float elapsed)
        {
            if (_failed) return;

            //Realized the frame its synthesis finishes. Guarded like the music's: an atmosphere that cannot
            //play must not take the game down with it.
            if (_bake != null && _bake.IsCompleted)
            {
                Task<(byte[] Pcm, double Milliseconds)> ready = _bake;
                int scene = _bakeScene;
                _bake = null;
                _bakeScene = -1;

                try
                {
                    //Stereo since #146. The buffer is already interleaved left-then-right, which is the layout
                    //16-bit PCM wants, so the conversion needs no notion of channels — only this line does.
                    //
                    //Safe HERE and not in ProceduralAudio: a bed plays through a plain SoundEffectInstance, where
                    //the effects are placed by Apply3D, which takes a MONO source. Stereo there would not widen
                    //them, it would take their placement away — so this is not a change to copy across.
                    long start = System.Diagnostics.Stopwatch.GetTimestamp();
                    Store(scene, new SoundEffect(ready.Result.Pcm, SAMPLE_RATE, AudioChannels.Stereo));
                    double realized = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;

                    //A rare event — one line per scene first heard, or heard again after it left the cache.
                    Console.WriteLine($"[audio] ambience bed {(SceneKind)scene} baked off the frame in {ready.Result.Milliseconds:0} ms, realized in {realized:0.00} ms");
                }
                catch (Exception exception)
                {
                    Console.WriteLine($"[audio] the scene bed could not be realized: {exception.Message}");
                    _failed = true;
                    return;
                }

                //The wish may have moved on while this one baked (the scene page clicked through): the next
                //bed starts now, and the one that just landed stays cached for a click back.
                RequestBake();
            }

            //A new scene retargets the fade once its bed exists: the outgoing bed (if one is still fading) is
            //let go where it stands — a hard cut at partial volume, audible only when scenes are clicked through
            //faster than the fade, which is the scene picker and not play — and the current bed becomes the one
            //fading out. Until the new bed lands the current one simply plays on.
            SoundEffect bed;
            if (_wanted >= 0 && _wanted != _toScene && (bed = Cached(_wanted)) != null)
            {
                _from?.Stop();
                _from?.Dispose();
                _from = _to;
                _fromScene = _toScene;

                _to = bed.CreateInstance();
                _to.IsLooped = true;
                _to.Volume = 0f;
                //Music's class (#1077): the bed is played once a scene, so a bed that gave way would stay silent until the next
                VoiceBudget.TryPlay(_to, VoiceClass.Music, "ambience");

                //From silence (first scene of the run) the bed fades IN over the same window; between scenes
                //the weights pick up where the outgoing bed's volume leaves them.
                _blend = _from == null ? 0f : 1f - MathHelper.Clamp(_blend, 0f, 1f);
                _toScene = _wanted;
                _volumesDirty = true;
            }

            if (_blend < 1f)
            {
                _blend = MathF.Min(1f, _blend + elapsed / CROSSFADE_SECONDS);
                _volumesDirty = true;

                if (_blend >= 1f && _from != null)
                {
                    _from.Stop();
                    _from.Dispose();
                    _from = null;
                    _fromScene = -1;
                }
            }

            //Volumes are written only when the fade or the settings moved them — most frames touch nothing.
            if (!_volumesDirty) return;
            _volumesDirty = false;

            //Equal-power: the weights are square roots, so the summed loudness holds through the middle of
            //the fade instead of dipping.
            float level = AMBIENCE_VOLUME * _gain * _duck;
            if (_to != null) _to.Volume = MathHelper.Clamp(MathF.Sqrt(_blend) * level, 0f, 1f);
            if (_from != null) _from.Volume = MathHelper.Clamp(MathF.Sqrt(1f - _blend) * level, 0f, 1f);
        }

        #region The cache (#592)

        /// <summary>
        /// Starts baking the wanted scene's bed unless it is cached or a bake is already running — one at a time,
        /// so a scene page clicked through bakes the scene it ends on next rather than every scene it passed.
        /// </summary>
        private void RequestBake()
        {
            if (_wanted < 0 || _bake != null || Cached(_wanted) != null) return;

            //Only a scene change and a finished bake come here, so neither the closure nor the task is a
            //per-frame allocation.
            SceneKind scene = (SceneKind)_wanted;
            _bakeScene = _wanted;
            _bake = Task.Run(() =>
            {
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                byte[] pcm = ToPcm(BakeScene(scene));
                return (pcm, System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            });
        }

        /// <summary>The scene's realized bed if it is cached (and marks it used), null otherwise.</summary>
        private SoundEffect Cached(int scene)
        {
            for (int i = 0; i < CACHED_BEDS; i++)
            {
                if (_cacheScene[i] != scene) continue;
                _cacheUsed[i] = ++_useClock;
                return _cache[i];
            }

            return null;
        }

        /// <summary>
        /// Keeps a freshly realized bed, evicting the least recently used one that is not sounding. At most two
        /// beds sound at once (the crossfade's pair) against three slots, so there is always one to evict.
        /// </summary>
        private void Store(int scene, SoundEffect bed)
        {
            int slot = -1;

            for (int i = 0; i < CACHED_BEDS; i++)
            {
                if (_cacheScene[i] == -1) { slot = i; break; }
                if (_cacheScene[i] == _toScene || _cacheScene[i] == _fromScene) continue;
                if (slot < 0 || _cacheUsed[i] < _cacheUsed[slot]) slot = i;
            }

            _cache[slot]?.Dispose();
            _cache[slot] = bed;
            _cacheScene[slot] = scene;
            _cacheUsed[slot] = ++_useClock;
        }

        #endregion

        #region The beds

        /// <summary>
        /// One bed per scene. Each is layered band-passed noise under envelopes written as whole cycles per loop,
        /// rendered one second past the loop point and <b>folded back onto the head</b> (equal-power), so the
        /// noise content is continuous across the seam the same way the envelopes are.
        /// </summary>
        private static float[] BakeScene(SceneKind scene)
        {
            int loopSamples = (int)(SAMPLE_RATE * LOOP_SECONDS);
            int tailSamples = SAMPLE_RATE;   //one second of ring past the loop point, folded back below

            float[] mix = NewMix(loopSamples + tailSamples);

            //Seeds are per scene and per layer, because two layers fed the same sequence differ only in how
            //they were filtered, and summing two filtered copies of one sequence is correlated — the
            //celebration sounds learned this first.
            int seed = 100 + (int)scene * 17;

            switch (scene)
            {
                case SceneKind.Sea:
                    //The wash: big low swells, two waves per loop. The foam follows a quarter turn behind —
                    //the hiss of a wave arrives after its weight.
                    //
                    //The width follows the same shape as the sound: the swell's weight is a broad low body of
                    //air and keeps a middle, where the FOAM is the part that is genuinely all around you.
                    AddBand(mix, seed, 0f, 420f, 1.0f, t => Swell(t, 2, 0.35f, 0f), WIDTH_AIR);
                    AddBand(mix, seed + 1, 900f, 3200f, 0.5f, t => Square(Swell(t, 2, 0.15f, -MathF.PI / 2f)), WIDTH_AROUND);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.16f);

                case SceneKind.Savanna:
                    //A warm wind, wandering on two incommensurate-feeling cycles, and the campfire the scene
                    //visibly carries: a crackle of band noise gated by a fast random stutter, the firework
                    //crackle's trick at a hearth's scale.
                    //
                    //The fire is an OBJECT in the scene and the one thing here with a place, so its snaps are
                    //kept to a narrow spread — a hearth a few feet across, not a ring of fires around the
                    //player, which is what a wide scatter of snaps would say.
                    AddBand(mix, seed, 100f, 650f, 1.0f,
                        t => 0.55f + 0.25f * Cycle(t, 3, 0f) + 0.2f * Cycle(t, 5, 1.3f), WIDTH_AIR);
                    AddCrackle(mix, seed + 1, 1500f, 5000f, 0.3f, spread: 0.35f);
                    //0.13 until #1243: 14.7 dB under mural-afrohouse, cut 3.3 dB to UNDER_MUSIC_DB
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.089f);

                case SceneKind.Desert:
                    //A dry, steady wind, thinner than the savanna's, with the faintest whistle over it.
                    AddBand(mix, seed, 250f, 1200f, 1.0f, t => Swell(t, 2, 0.8f, 0f), WIDTH_AIR);
                    AddBand(mix, seed + 1, 1700f, 2100f, 0.18f, t => Square(Swell(t, 3, 0.3f, 2.1f)), WIDTH_AROUND);
                    //0.11 until #1243, when the owner heard it over ember-stoner (13.6 dB under it in the band, where
                    //this wind has nearly all its energy): cut 4.4 dB to UNDER_MUSIC_DB
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.066f);

                case SceneKind.Mountain:
                    //Cold gusts — the swell squared, so the wind arrives in waves rather than breathing — with
                    //thin air hissing on the same gusts. The widest bed in the set: an exposed basin is the one
                    //place here with nothing at all between the player and the weather.
                    AddBand(mix, seed, 80f, 900f, 1.0f, t => Square(Swell(t, 3, 0.25f, 0f)), WIDTH_AROUND);
                    AddBand(mix, seed + 1, 2000f, 6000f, 0.22f, t => Swell(t, 3, 0.4f, 0f), WIDTH_AROUND);
                    //0.14 until #1243: 12.8 dB under summit-synthwave, the least margin of any chapter's bed; cut 5.2 dB
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.077f);

                case SceneKind.Meadow:
                    //A gentle breeze and a high insect shimmer under a light, fast tremolo. The insects are a
                    //chorus with no source — the one layer in the set that should have no middle at all.
                    AddBand(mix, seed, 120f, 500f, 0.9f, t => Swell(t, 2, 0.6f, 0f), WIDTH_AIR);
                    AddBand(mix, seed + 1, 3800f, 6500f, 0.16f,
                        t => Swell(t, 1, 0.5f, 0f) * (0.75f + 0.25f * Cycle(t, 128, 0f)), WIDTH_AROUND);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.10f);

                case SceneKind.City:
                    //Distant traffic: a deep rumble that never quite settles, and a mid murmur over it.
                    //
                    //The rumble is held NEAR the middle and the murmur opened out, which is the general rule
                    //for the low bands here: a very low sound gives the ear almost no direction anyway, so
                    //decorrelating it buys little image and costs the most on a mono downmix.
                    AddBand(mix, seed, 0f, 180f, 1.0f, t => Swell(t, 2, 0.7f, 0f), WIDTH_NEAR);
                    AddBand(mix, seed + 1, 150f, 450f, 0.35f, t => Swell(t, 3, 0.75f, 0.9f), WIDTH_AIR);
                    //0.12 until #1243: 14.8 dB under skyline-jazzhouse, cut 3.2 dB to UNDER_MUSIC_DB
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.083f);

                case SceneKind.NeonCity:
                    //The same city a few hours later: the rumble quieter, a steady electric hum in a narrow
                    //band (noise, not a tone — mains hum as texture), and a whisper of neon fizz on top.
                    //The hum stays close: it is a sign a few metres away, not weather.
                    AddBand(mix, seed, 0f, 160f, 1.0f, t => Swell(t, 2, 0.75f, 0f), WIDTH_NEAR);
                    AddBand(mix, seed + 1, 100f, 150f, 0.55f, _ => 1f, WIDTH_CLOSE);
                    AddBand(mix, seed + 2, 3000f, 8000f, 0.08f, t => Swell(t, 5, 0.5f, 0f), WIDTH_AROUND);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.12f);

                case SceneKind.Forest:
                    //Leaves answering gusts: the rustle band swells with the wind (raised to a power, so calm
                    //is genuinely calm) and flutters finely on top; a soft low wind under it. The rustle is the
                    //canopy, which is above and around the player on every side — wide as the mountain's gusts.
                    AddBand(mix, seed, 100f, 400f, 0.6f, t => Swell(t, 2, 0.6f, 0f), WIDTH_AIR);
                    AddBand(mix, seed + 1, 800f, 4200f, 1.0f,
                        t => (0.35f + 0.65f * MathF.Pow(Swell(t, 3, 0f, 0f), 1.5f)) * (0.8f + 0.2f * Cycle(t, 96, 0f)),
                        WIDTH_AROUND);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.12f);

                case SceneKind.Aurora:
                    //The same wood as the daytime forest, gone still: night air moves less than day air, and
                    //there is no one here for it to rustle past loudly — the same two bands, quieter, a
                    //slower swell exponent so calm reads as genuinely calm, and a longer cycle so the canopy
                    //does not breathe on the daytime scene's own rhythm. Under it, the sky's own presence: a
                    //very faint, very slow high shimmer on its own unhurried cycle, unrelated to the wind's —
                    //not meant to read as a literal recording of the aurora (nobody has one), more a
                    //suggestion that what is overhead is not silent the way a plain night sky would be.
                    AddBand(mix, seed, 80f, 320f, 0.5f, t => Swell(t, 2, 0.4f, 0f), WIDTH_AIR);
                    AddBand(mix, seed + 1, 700f, 3200f, 0.55f,
                        t => (0.3f + 0.7f * MathF.Pow(Swell(t, 2, 0f, 0f), 2f)) * (0.85f + 0.15f * Cycle(t, 140, 0f)),
                        WIDTH_AROUND);
                    AddBand(mix, seed + 2, 5500f, 9500f, 0.10f, t => Swell(t, 1, 0.55f, 0.6f), WIDTH_AIR);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.075f);

                case SceneKind.Grid:
                    //An electrical hum standing in for "the power is on" rather than any weather this void
                    //has none of — narrow and nearly steady rather than swelling, because a hum's whole
                    //character is that it does NOT breathe (Swell's own depth is barely open, just enough
                    //to keep the loop from being bit-identical with itself). A very faint high whine rides
                    //over it on its own slow, unrelated cycle — an old CRT's own line frequency, present
                    //rather than pushed forward, since the point of this scene's quiet is that there is
                    //nothing else in it.
                    AddBand(mix, seed, 50f, 130f, 0.9f, t => Swell(t, 1, 0.06f, 0f), WIDTH_CLOSE);
                    AddBand(mix, seed + 1, 8000f, 14000f, 0.06f, t => Swell(t, 1, 0.2f, 1.1f), WIDTH_AIR);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.045f);

                case SceneKind.Space:
                    //The void, one very deep and very slow breath per loop, mixed near-subliminal — the
                    //scene's whole point is silence with weight. It stays nearly a POINT, and that is the
                    //case that says width is not a quality dial: an enveloping void is a contradiction, and a
                    //bed the player suddenly notices is a bed that is too loud whatever its level says.
                    AddBand(mix, seed, 0f, 55f, 1.0f, t => Swell(t, 1, 0.6f, 0f), WIDTH_CLOSE);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.05f);

                case SceneKind.Dream:
                    //The dream: an ethereal shimmer. A deep slow drone and a high glassy hiss breathing in
                    //OPPOSITE phase — as one recedes the other rises, the scene's own contrast — with a mid
                    //band wandering between them. Filtered noise like everything here: the hallucination is
                    //in the motion, never in a tone.
                    //
                    //The width is put on the SAME contrast: the drone stays close and the shimmer is the
                    //widest thing in the bed, so as the pair breathes the image opens and closes with it. This
                    //is the scene that gains most from stereo, because its whole idea was already a pair.
                    AddBand(mix, seed, 0f, 70f, 1.0f, t => Swell(t, 1, 0.45f, 0f), WIDTH_NEAR);
                    AddBand(mix, seed + 1, 2600f, 7000f, 0.35f, t => Swell(t, 1, 0.3f, MathF.PI), WIDTH_AROUND);
                    AddBand(mix, seed + 2, 350f, 900f, 0.3f, t => Swell(t, 3, 0.4f, 1.1f), WIDTH_AIR);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.07f);

                case SceneKind.Cavern:
                    //The cavern: hollow underground air — a deep near-steady body of it — the lake's water as a
                    //soft high trickle, and sparse water DRIPS: the crackle machinery slowed right down, a
                    //few soft taps a second with long tails, which is the sound that says "cave" before
                    //anything else does.
                    //The drips get the WIDEST scatter in the set, and they are the reason this scene wanted
                    //stereo at all: a drip is a point event with a place, so each one landing somewhere new is
                    //what turns a hollow noise into a room with a roof over it. The air itself stays near the
                    //middle — a cave encloses, and widening the body of it would read as being outdoors.
                    AddBand(mix, seed, 0f, 90f, 1.0f, t => Swell(t, 2, 0.75f, 0f), WIDTH_NEAR);
                    AddBand(mix, seed + 1, 900f, 2600f, 0.28f, t => Swell(t, 3, 0.55f, 0.8f), WIDTH_AIR);
                    AddCrackle(mix, seed + 2, 1200f, 4000f, 0.5f, ratePerSecond: 3f, threshold: 0.86f,
                        tailRate: 60f, spread: 0.95f);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.08f);

                case SceneKind.Moon:
                    //Vacuum. Even quieter than space's void and with none of its breath — a near-static
                    //sub-bass presence (the pressure of a helmet, not a wind; wind is the one thing this
                    //scene cannot have) under the faintest, slowest high hiss, more suggestion than sound.
                    //The quietest bed in the set, deliberately: the stillest scene in the game should be the
                    //one the ear notices least.
                    //Both layers stay close, for the reason the scene exists: there is no air out there to
                    //carry a sound around anybody. Space's rule, harder.
                    AddBand(mix, seed, 0f, 45f, 1.0f, t => 0.85f + 0.15f * Cycle(t, 1, 0f), WIDTH_CLOSE);
                    AddBand(mix, seed + 1, 5000f, 9000f, 0.06f, t => Swell(t, 1, 0.6f, MathF.PI / 2f), WIDTH_CLOSE);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.035f);

                case SceneKind.Outback:
                    //Hot, still air over red ground. The wind is thinner even than the Sahara's — there is
                    //nothing out here for it to move — and over it the shrill of cicadas, which is what heat
                    //actually sounds like: a narrow high band under a fast tremolo, the chorus swelling and
                    //dying twice a loop rather than droning flat.
                    //The cicadas are the meadow's insects again and want the same treatment: a chorus with no
                    //source, coming from every direction at once.
                    AddBand(mix, seed, 200f, 900f, 1.0f, t => Swell(t, 2, 0.72f, 0f), WIDTH_AIR);
                    AddBand(mix, seed + 1, 4200f, 5200f, 0.22f,
                        t => Swell(t, 2, 0.25f, 0.7f) * (0.6f + 0.4f * Cycle(t, 160, 0f)), WIDTH_AROUND);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.115f);

                case SceneKind.Tropical:
                    //The lagoon's wash is the sea's at a calm remove — smaller swells arriving no faster,
                    //the foam hiss still a quarter turn behind the weight that made it (the sea's own
                    //shape, gentler weights), and over it the lightest warm breeze of the set. A
                    //sheltered lagoon inside a reef: surf you listen for, not surf you shout over.
                    AddBand(mix, seed, 40f, 380f, 0.9f, t => Swell(t, 2, 0.28f, 0f), WIDTH_AIR);
                    AddBand(mix, seed + 1, 800f, 2800f, 0.32f, t => Square(Swell(t, 2, 0.12f, -MathF.PI / 2f)), WIDTH_AROUND);
                    //The breeze, wandering on two cycles like the savanna's warm wind but thinner —
                    //nothing on this beach resists it but the palms, and they bend.
                    AddBand(mix, seed + 2, 150f, 700f, 0.5f,
                        t => 0.55f + 0.25f * Cycle(t, 3, 0.8f) + 0.2f * Cycle(t, 5, 2.1f), WIDTH_AIR);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.105f);

                case SceneKind.Volcano:
                    //A rumble bed, and it is the deepest and loudest in the set because the ground itself is
                    //the source: a near-steady sub-bass body of moving rock that swells twice a loop, with a
                    //hot hiss of escaping gas over it — the sound a lava field makes at a distance, which is
                    //not a roar but a wide, continuous seethe.
                    //
                    //The rumble is held NEAR: a very low sound gives the ear almost no direction anyway, and
                    //widening it would put the volcano everywhere rather than under everything. The gas hiss
                    //opens right out, because it is coming off flows on every side of the arena.
                    AddBand(mix, seed, 0f, 75f, 1.0f, t => Swell(t, 2, 0.72f, 0f), WIDTH_NEAR);
                    AddBand(mix, seed + 1, 700f, 3400f, 0.30f, t => Swell(t, 3, 0.45f, 1.1f), WIDTH_AROUND);
                    //And it SPITS. The campfire's crackle at a volcano's scale: fewer snaps a second, harder
                    //to trigger and with far longer tails, so each one is a bursting bubble somewhere out on
                    //the flank rather than a twig in a hearth — and scattered wide, since they are.
                    AddCrackle(mix, seed + 2, 300f, 1800f, 0.42f, ratePerSecond: 9f, threshold: 0.80f,
                        tailRate: 34f, spread: 0.9f);
                    //0.145 until #1243: 15.0 dB under magma-metal, cut 3.0 dB to UNDER_MUSIC_DB
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.103f);

                case SceneKind.Mars:
                    //Thin air, not none: unlike the Moon's total vacuum, Mars's ~1% atmosphere still carries
                    //a sound, just barely — a thin, high keening whistle with almost none of a desert
                    //cousin's low end, because there is next to nothing here for a wind to push against.
                    //Under it the faintest grit-blown hiss, dust sanding past the gun rather than surf or
                    //cicadas. Both stay CLOSE, for the Moon's own reason restated at a tenth of its
                    //silence: a wind this thin gives the ear no sense of distance either.
                    AddBand(mix, seed, 500f, 2200f, 1.0f, t => Swell(t, 2, 0.55f, 0f), WIDTH_CLOSE);
                    AddBand(mix, seed + 1, 3000f, 7200f, 0.16f, t => Swell(t, 3, 0.30f, 1.4f), WIDTH_CLOSE);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.05f);

                case SceneKind.Storm:
                    //High-altitude wind over a storm deck — the sound of being ABOVE weather rather than in
                    //it. A wide, steady rush of thin air with none of the desert's grit and none of the
                    //sea's rhythm, because at this altitude there is nothing for the wind to move against;
                    //under it the storm's own body, a very low near-steady swell that is the deck itself
                    //working, deliberately far too slow to read as a rhythm.
                    //
                    //It carries NO thunder: thunder is an EVENT, and this bed is a sealed 16-second loop, so
                    //a bang baked in here would arrive on a fixed interval — a metronome, which is exactly
                    //the failure the flash's own hashed schedule exists to avoid. The thunder hangs off
                    //SceneRenderer.StormFlash instead (see this file's own note on the default arm and
                    //docs/scenes.md's storm section).
                    AddBand(mix, seed, 400f, 3000f, 1.0f, t => Swell(t, 2, 0.42f, 0f), WIDTH_AROUND);
                    AddBand(mix, seed + 1, 0f, 60f, 0.55f, t => Swell(t, 1, 0.55f, 1.3f), WIDTH_NEAR);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.10f);

                case SceneKind.Polar:
                    //The icesheet (#222): a long, flat wind with nothing in its way and the hiss of drifting
                    //snow on top of it. ⚠ Written to sit BESIDE the mountain's without being it, since those
                    //two are the scenes this one has to be told apart from: the mountain is a basin of GUSTS
                    //(its swell is squared, so the wind arrives in waves off the peaks), and a sheet has no
                    //peaks and no shelter, so this one barely breathes at all — a very slow swell over a wide
                    //band, which is what an unbroken fetch sounds like. The hiss above it is spindrift, and
                    //it moves on its own slower clock so the two never pulse together; a bed whose layers
                    //share a period reads as one sound being turned up and down.
                    //
                    //Quieter than the mountain's 0.14 as well. There is nothing out here to make noise except
                    //the air, and the loudest polar bed in this set would say "storm" rather than "cold".
                    AddBand(mix, seed, 120f, 1400f, 1.0f, t => Swell(t, 1, 0.30f, 0f), WIDTH_AROUND);
                    AddBand(mix, seed + 1, 3000f, 7000f, 0.20f, t => Swell(t, 2, 0.35f, 1.9f), WIDTH_AROUND);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.11f);

                case SceneKind.Circus:
                    //The big top between shows (#690): the canvas taking the wind outside, a slow low breath that
                    //comes in waves (the swell squared, the mountain's gusts at a tent's scale, all low because the
                    //canvas filters the rest away), and the hall's own air over it - a soft, wide mid band, the room
                    //tone of a large space with nobody in it yet. Quiet: the place is waiting for the show, and the
                    //show is the music's.
                    AddBand(mix, seed, 50f, 240f, 1.0f, t => Square(Swell(t, 2, 0.35f, 0f)), WIDTH_AIR);
                    AddBand(mix, seed + 1, 280f, 1100f, 0.28f, t => Swell(t, 3, 0.55f, 0.7f), WIDTH_AROUND);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.08f);

                default:
                    //A NEW SCENE LANDS HERE, AND IT IS MEANT TO BE OBVIOUS. This arm was the cavern's until
                    //#125 gave the Moon its own, and it was the Moon's until #112 gave the outback one — each
                    //time, a new scene silently inherited an atmosphere written for somewhere else (cave
                    //drips on the Moon, then vacuum over the outback), which is a fault nobody reports
                    //because it sounds like something. It is a near-silent neutral bed now: audibly missing
                    //rather than plausibly wrong, so the next scene's author hears the gap on the first run.
                    //Narrow as well as quiet: this arm is meant to be conspicuously featureless, and an
                    //enveloping placeholder would be one more thing that sounds deliberate.
                    AddBand(mix, seed, 60f, 900f, 1.0f, t => Swell(t, 2, 0.7f, 0f), WIDTH_CLOSE);
                    return Seal(mix, loopSamples, tailSamples, targetRms: 0.02f);
            }
        }

        #region The stereo image (#146)

        //The beds were baked mono: surf, wind and traffic all arriving from one point between the speakers.
        //They are interleaved stereo now — frame n is mix[2n] left, mix[2n + 1] right.
        //
        //THE MUSIC'S TECHNIQUE DOES NOT WORK HERE, and reaching for it is the trap this was written around.
        //#119 got the music's width by SEATING instruments: pan a voice and it moves. A bed is filtered noise,
        //and panning noise does not widen it — it moves the point it comes from. Two channels carrying the
        //same sequence at different levels are still one source, wherever the ear puts it.
        //
        //Width for noise is DECORRELATION: the two sides have to be genuinely different sequences. That is
        //nearly free here, because Noise(i, seed) is a pure function of the index and two seeds are already
        //uncorrelated by construction — the same property BakeScene already spends a seed per layer for.
        //
        //Each layer therefore draws a SHARED sequence and two sides of its own, and mixes them constant-power:
        //
        //    left  = shared*cos(theta) + uniqueLeft *sin(theta)      theta = width * pi/2
        //    right = shared*cos(theta) + uniqueRight*sin(theta)
        //
        //which gives an inter-channel correlation of exactly cos^2(theta) and, because the three sequences are
        //independent and unit-variance, leaves the power of each channel at 1 for every width. So width is a
        //dial that changes the IMAGE and not the level — which matters more here than anywhere else in the
        //game, the beds' authored level having been settled by ear once already (see AMBIENCE_VOLUME).
        //
        //Width 0 is the old mono bed exactly; width 1 is fully decorrelated. Summing a fully decorrelated bed
        //to mono costs 3 dB against a centred one and cancels nothing, which is the honest trade and is
        //measured rather than assumed.

        /// <summary>How far apart the two sides of a layer are drawn: 0 is the old mono bed, 1 fully decorrelated.</summary>
        private const float WIDTH_MONO = 0f;

        //A drone, a vacuum or a near-silent neutral bed is supposed to read as ENCLOSED. Wide is not
        //automatically better: a bed that suddenly surrounds the player is a bed being noticed, and this
        //file's own rule is that a bed which is noticed is too loud. Space and the Moon stay nearly a point.
        private const float WIDTH_CLOSE = 0.2f;

        /// <summary>An object in the scene rather than the air in it — a hearth, a rumble with a direction.</summary>
        private const float WIDTH_NEAR = 0.45f;

        /// <summary>The default for air: open, but still with a middle to it.</summary>
        private const float WIDTH_AIR = 0.75f;

        /// <summary>Weather that is genuinely all around — surf, gusts, a chorus of insects.</summary>
        private const float WIDTH_AROUND = 0.95f;

        /// <summary>How many stereo frames the mix holds — its length is two floats per frame.</summary>
        private static int Frames(float[] mix) => mix.Length / 2;

        /// <summary>A mix buffer for <paramref name="frames"/> stereo frames.</summary>
        private static float[] NewMix(int frames) => new float[frames * 2];

        /// <summary>
        /// The two gains a width becomes: how much of the shared sequence each side keeps, and how much of its
        /// own it adds. They square to 1 together, so a layer's level is the same at every width.
        /// </summary>
        private static void WidthGains(float width, out float shared, out float unique)
        {
            float theta = MathHelper.Clamp(width, 0f, 1f) * MathF.PI * 0.5f;

            shared = MathF.Cos(theta);
            unique = MathF.Sin(theta);
        }

        /// <summary>Adds a sample to each side of one frame. The one place the interleaving is stated.</summary>
        private static void Add(float[] mix, int frame, float left, float right)
        {
            int offset = frame * 2;

            mix[offset] += left;
            mix[offset + 1] += right;
        }

        #endregion

        /// <summary>A raised cosine running <paramref name="cycles"/> whole cycles per loop, from <paramref name="floor"/> to 1.</summary>
        private static float Swell(float t, int cycles, float floor, float phase)
            => floor + (1f - floor) * (0.5f + 0.5f * MathF.Sin(2f * MathF.PI * cycles * t / LOOP_SECONDS + phase));

        /// <summary>A plain sine of whole cycles per loop, for wander written as a sum of two.</summary>
        private static float Cycle(float t, int cycles, float phase)
            => MathF.Sin(2f * MathF.PI * cycles * t / LOOP_SECONDS + phase);

        private static float Square(float x) => x * x;

        /// <summary>
        /// Adds band-passed noise under an envelope. The band is the difference of two one-pole low-passes —
        /// crude by filter standards and exactly enough for a texture; <paramref name="lowCut"/> of zero
        /// degenerates to a plain low-pass.
        /// </summary>
        /// <param name="width">
        /// How far apart the two sides are drawn (see the stereo region). The filtering runs <b>per side</b>
        /// and not on a summed source: the whole point is that the two channels are different sequences, and
        /// filtering one sequence and splitting it afterwards would put them back to being the same one.
        /// </param>
        private static void AddBand(float[] mix, int seed, float lowCut, float highCut, float gain,
            Func<float, float> envelope, float width = WIDTH_AIR)
        {
            float alphaHigh = Alpha(highCut);
            float alphaLow = Alpha(lowCut);

            float lpHighL = 0f, lpLowL = 0f, lpHighR = 0f, lpLowR = 0f;

            WidthGains(width, out float shared, out float unique);

            //Offsets, not seed + 1: the callers already spend consecutive seeds on their own layers, so a side
            //drawn at seed + 1 would be the very next layer's sequence and the two would be correlated for a
            //reason nobody would ever look for.
            int seedLeft = seed + 5101, seedRight = seed + 9173;

            int frames = Frames(mix);

            for (int i = 0; i < frames; i++)
            {
                float common = Noise(i, seed) * shared;

                float noiseL = common + Noise(i, seedLeft) * unique;
                float noiseR = common + Noise(i, seedRight) * unique;

                lpHighL += alphaHigh * (noiseL - lpHighL);
                lpLowL += alphaLow * (lpHighL - lpLowL);

                lpHighR += alphaHigh * (noiseR - lpHighR);
                lpLowR += alphaLow * (lpHighR - lpLowR);

                float level = gain * envelope((float)i / SAMPLE_RATE);

                Add(mix, i, (lpHighL - lpLowL) * level, (lpHighR - lpLowR) * level);
            }
        }

        /// <summary>
        /// Band noise gated by a random stutter — the firework crackle's trick. At the defaults it is the
        /// savanna's campfire: the gate re-rolled ~47 times a second, which is what turns a steady hiss into
        /// separate burning snaps. Slowed right down (a few rolls a second, a high threshold, a long tail)
        /// the same machinery is the cavern's water drips.
        /// </summary>
        /// <param name="spread">
        /// How far across the field successive snaps land. <b>This one really is panned</b>, unlike the washes
        /// (see the stereo region): a snap is a point event — one burning knot, one falling drop — so it HAS a
        /// place, and giving each its own is worth more than widening the air it happens in. Each snap holds
        /// its side for its whole tail, so a drip does not slide across the room while it rings.
        /// </param>
        private static void AddCrackle(float[] mix, int seed, float lowCut, float highCut, float gain,
            float ratePerSecond = 47f, float threshold = 0.62f, float tailRate = 220f, float spread = 0.7f)
        {
            float alphaHigh = Alpha(highCut);
            float alphaLow = Alpha(lowCut);
            float lpHigh = 0f, lpLow = 0f;
            float gate = 0f;

            int slotSamples = (int)(SAMPLE_RATE / ratePerSecond);

            //Where the snap that is currently ringing sits. Constant power, so a snap at the edge is as loud
            //as one in the middle - otherwise the fire would flicker in level as well as in place.
            float gainLeft = MathF.Sqrt(0.5f), gainRight = MathF.Sqrt(0.5f);

            int frames = Frames(mix);

            for (int i = 0; i < frames; i++)
            {
                float noise = Noise(i, seed);

                lpHigh += alphaHigh * (noise - lpHigh);
                lpLow += alphaLow * (lpHigh - lpLow);

                //A snap opens the gate at once; the gate then falls, so each snap has a tail rather than a
                //square edge.
                int slot = i / slotSamples;
                bool snap = Noise(slot, seed + 9) > threshold;

                if (snap)
                {
                    //Rolled from the slot's own index, so it is stable across bakes and lands differently for
                    //each snap. A third seed, clear of the gate's own seed + 9.
                    float pan = Noise(slot, seed + 4271) * spread;
                    float angle = (pan * 0.5f + 0.5f) * MathF.PI * 0.5f;

                    gainLeft = MathF.Cos(angle);
                    gainRight = MathF.Sin(angle);
                }

                gate = snap ? 1f : gate * (1f - tailRate / SAMPLE_RATE);

                float value = (lpHigh - lpLow) * gain * gate;

                Add(mix, i, value * gainLeft, value * gainRight);
            }
        }

        private static float Alpha(float cutoff)
            => cutoff <= 0f ? 0f : 1f - MathF.Exp(-2f * MathF.PI * cutoff / SAMPLE_RATE);

        /// <summary>A cheap hash noise: a pure function of the index, so two seeds are genuinely uncorrelated.</summary>
        private static float Noise(int i, int seed)
        {
            uint h = unchecked((uint)i * 374761393u + (uint)seed * 668265263u);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 8388607.5f - 1f;
        }

        /// <summary>
        /// Seals the loop and sets its level: the second past the loop point is folded back onto the head
        /// under an equal-power ramp, the result is cut to the loop, and the whole bed is scaled to the
        /// target RMS — plain scaling, these are textures with no transient to protect.
        /// </summary>
        /// <remarks>
        /// <paramref name="loopSamples"/> and <paramref name="tailSamples"/> are counted in <b>frames</b>, so
        /// every index into the interleaved buffer is twice one and the ramp's weight is shared by a frame's
        /// two channels. Fold one channel and not the other and the seam opens <i>in one ear only</i>, which
        /// is markedly harder to notice than a seam in both — the same trap the menu piece's fold sets.
        /// <para>
        /// The level is set from the RMS of the whole interleaved buffer and applied as <b>one scale</b>. Both
        /// halves of that matter: measuring per channel and scaling each to the target would silently undo the
        /// width (it would force the two sides to the same level however differently they were drawn), and it
        /// is what keeps the authored <see cref="AMBIENCE_VOLUME"/> meaning what it meant when it was tuned.
        /// </para>
        /// </remarks>
        private static float[] Seal(float[] mix, int loopSamples, int tailSamples, float targetRms)
        {
            float[] loop = NewMix(loopSamples);
            Array.Copy(mix, loop, loopSamples * 2);

            for (int i = 0; i < tailSamples; i++)
            {
                float w = (float)i / tailSamples;
                float head = MathF.Sqrt(w), tail = MathF.Sqrt(1f - w);

                loop[i * 2] = loop[i * 2] * head + mix[(loopSamples + i) * 2] * tail;
                loop[i * 2 + 1] = loop[i * 2 + 1] * head + mix[(loopSamples + i) * 2 + 1] * tail;
            }

            double sum = 0;
            for (int i = 0; i < loop.Length; i++) sum += loop[i] * loop[i];
            float rms = (float)Math.Sqrt(sum / loop.Length);

            if (rms > 1e-6f)
            {
                float scale = targetRms / rms;
                for (int i = 0; i < loop.Length; i++) loop[i] = MathHelper.Clamp(loop[i] * scale, -0.98f, 0.98f);
            }

            return loop;
        }

        /// <summary>
        /// The float bed as interleaved 16-bit PCM. Runs on the bake's own thread since #592 — it was 28 M
        /// samples converted on the main thread in one frame while all twenty beds were realized at once.
        /// </summary>
        private static byte[] ToPcm(float[] signal)
        {
            byte[] pcm = new byte[signal.Length * 2];

            for (int i = 0; i < signal.Length; i++)
            {
                short sample = (short)(MathHelper.Clamp(signal[i], -1f, 1f) * short.MaxValue);
                pcm[i * 2] = (byte)(sample & 0xFF);
                pcm[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return pcm;
        }

        #endregion

        public void Dispose()
        {
            _failed = true;   //so a late Update cannot resurrect it; a bake still running is simply dropped

            _from?.Dispose();
            _to?.Dispose();
            for (int i = 0; i < CACHED_BEDS; i++) _cache[i]?.Dispose();
        }
    }
}
