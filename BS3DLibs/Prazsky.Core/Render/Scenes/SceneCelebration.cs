using System;

namespace Prazsky.Core.Render
{
    /// <summary>What a moment of a scene's own celebration sounds like (<see cref="CelebrationCue"/>): the host owns the sounds.</summary>
    public enum CelebrationSound
    {
        /// <summary>The big top's crown letting go a puff of confetti.</summary>
        ConfettiPuff,

        /// <summary>The big top's jets of cold sparks, for as long as they burn.</summary>
        SparkJets,

        /// <summary>The cavern's crystals ringing as they flare.</summary>
        CrystalRing,

        /// <summary>The cavern's fireflies leaving in a swarm and climbing.</summary>
        SwarmRise
    }

    /// <summary>A sound a show makes at a second of its clock: the backdrop says when, and the host plays it.</summary>
    public readonly record struct CelebrationCue(float Seconds, CelebrationSound Sound);

    /// <summary>
    /// The clock of a scene's own celebration of a won level (#1401): a scene with a roof and no sky answers a win with what it
    /// is made of - the big top with its spots and its bulbs - where the others take the host's fireworks
    /// (<see cref="SceneCatalog.CelebratesItself"/>). The host begins it (<see cref="SceneRenderer.BeginCelebration"/>), steps
    /// it once a frame and stops it; the backdrop only READS it (<c>BackdropServices.Celebration</c>).
    /// <para>
    /// <b>A show is a pure function of <see cref="Seconds"/></b>, at rest at 0 and again at <see cref="Length"/>. So there is
    /// nothing to put back: a show that is stopped in the middle, or runs out, leaves the scene exactly as it stood, and
    /// what a backdrop draws with no show running is what it drew before it had one.
    /// </para>
    /// </summary>
    public sealed class SceneCelebration
    {
        /// <summary>
        /// The longest step the clock takes in one frame, in seconds. The first frame after a level is built, or any hitch,
        /// carries all the time it cost, and a show stepped by it would jump over its own opening dim, which is under half a
        /// second long.
        /// </summary>
        public const float MAX_STEP = 0.1f;

        /// <summary>Whether a show is on.</summary>
        public bool Running { get; private set; }

        /// <summary>The scene whose show is on; meaningful only while <see cref="Running"/>.</summary>
        public SceneKind Scene { get; private set; }

        /// <summary>Seconds since the show began, 0 with none on.</summary>
        public float Seconds { get; private set; }

        /// <summary>How long this show is, in seconds: the backdrop's figure (<c>Backdrop.CelebrationSeconds</c>).</summary>
        public float Length { get; private set; }

        /// <summary>Whether the win finished a chapter: a show may answer it with more of itself.</summary>
        public bool Grand { get; private set; }

        //The show's sounds in the order of their seconds, and which is next (TakeCue)
        private CelebrationCue[] _cues = Array.Empty<CelebrationCue>();
        private int _nextCue;

        /// <summary>Whether <paramref name="scene"/>'s show is on: what a host asks about the scene it draws.</summary>
        public bool RunsIn(SceneKind scene) => Running && Scene == scene;

        /// <summary>
        /// Begins <paramref name="scene"/>'s show. Over its own show still running the clock goes on and only the size may
        /// grow, the fireworks' rule: a second call must not cut a celebration short.
        /// </summary>
        /// <param name="cues">The show's sounds in order. A grander show's begin with the ordinary one's.</param>
        internal void Begin(SceneKind scene, float length, bool grand, CelebrationCue[] cues)
        {
            if (RunsIn(scene))
            {
                if (grand && !Grand) _cues = cues;
                Grand |= grand;
                Length = MathF.Max(Length, length);
                return;
            }

            Running = true;
            Scene = scene;
            Seconds = 0f;
            Length = length;
            Grand = grand;
            _cues = cues;
            _nextCue = 0;
        }

        /// <summary>Advances the show by a frame's <paramref name="elapsed"/> seconds and ends it at its length.</summary>
        public void Step(float elapsed)
        {
            if (!Running) return;

            Seconds += MathF.Min(elapsed, MAX_STEP);
            if (Seconds >= Length) Stop();
        }

        /// <summary>
        /// The next sound the clock has reached, each once: the host asks after every <see cref="Step"/> until there is none. A show
        /// that was stopped has none.
        /// </summary>
        public bool TakeCue(out CelebrationSound sound)
        {
            sound = default;
            if (!Running || _nextCue >= _cues.Length || Seconds < _cues[_nextCue].Seconds) return false;

            sound = _cues[_nextCue++].Sound;
            return true;
        }

        /// <summary>Ends the show where it stands: the next frame draws the scene at rest.</summary>
        public void Stop()
        {
            Running = false;
            Seconds = 0f;
            Length = 0f;
            Grand = false;
        }
    }
}
