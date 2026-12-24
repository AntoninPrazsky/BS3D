using BS3D.Audio;
using Prazsky.Core.Render;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// How a won level is celebrated (#1401): with the <see cref="Fireworks"/>, or by the scene itself where it has a show of its
    /// own (<see cref="CelebrationChoice"/>) - the big top's lights, the cavern's beams and fireflies, under a
    /// roof no shell belongs under. The one place that decides between the two and the one thing everything round a win asks:
    /// whether a celebration is still on (<see cref="Active"/>, the result page's look up and its wandering lens), and to stop
    /// it (a level built or torn down).
    /// <para>
    /// On the host for the fireworks' own reason: the show starts with the session's frame and goes on over the result page and
    /// past it. The fireworks draw and sound themselves; a scene's show is drawn by its backdrop, off the clock kept here
    /// (<see cref="SceneRenderer.Celebration"/>), which also says when it sounds, and the sounds are played here.
    /// </para>
    /// </summary>
    internal sealed class VictoryCelebration
    {
        private readonly Fireworks _fireworks;

        //Null on the Potato path, which has no backdrops: the fireworks in every scene
        private readonly SceneRenderer _scenes;

        private readonly ProceduralAudio _audio;

        //The scene whose show the campaign's result page is still owed (AgainOverThePage), or null
        private SceneKind? _again;

        public VictoryCelebration(Fireworks fireworks, SceneRenderer scenes, ProceduralAudio audio)
        {
            _audio = audio;
            _fireworks = fireworks;
            _scenes = scenes;
        }

        /// <summary>Whether a celebration of either kind is still on.</summary>
        public bool Active => _fireworks.Active || _scenes?.Celebration.Running == true || _again != null;

        /// <summary>How the page looks at what is on, or owed to it (<see cref="CelebrationChoice.Look"/>): up, unless a scene's own show asks for more.</summary>
        public CelebrationLook Look =>
            _again is SceneKind owed ? CelebrationChoice.Look(owed)
            : _scenes?.Celebration is { Running: true } show ? CelebrationChoice.Look(show.Scene)
            : CelebrationLook.Up;

        /// <summary>
        /// Whether a win in <paramref name="scene"/> is the scene's own to celebrate, with the scenery drawn or not. A caller
        /// asks because the two do not start at the same moment (<c>GameplayScreen.SCENE_SHOW_LEAD</c>).
        /// </summary>
        public bool ByTheScene(SceneKind scene, bool sceneryShown) =>
            CelebrationChoice.ByTheScene(scene, _scenes != null, sceneryShown);

        /// <summary>
        /// Celebrates a win in <paramref name="scene"/>, the one that is drawn. The three times are the fireworks'
        /// (<see cref="Fireworks.Celebrate"/>); a scene's show begins at once and has its own length.
        /// </summary>
        /// <param name="grand">Whether the win finished a chapter.</param>
        public void Celebrate(SceneKind scene, bool sceneryShown, float seconds, float delay = 0f, float openingSeconds = 0f, bool grand = false)
        {
            if (ByTheScene(scene, sceneryShown) && _scenes.BeginCelebration(scene, grand))
            {
                Console.WriteLine(FormattableString.Invariant(
                    $"[celebration] the scene's own ({scene}), {_scenes.Celebration.Length:F1} s{(grand ? ", grand" : "")}"));
                return;
            }

            _fireworks.Celebrate(seconds, delay, openingSeconds);
            Console.WriteLine(FormattableString.Invariant($"[celebration] fireworks ({scene}), {seconds:F0} s"));
        }

        /// <summary>
        /// The campaign's finale has handed over to the result page: a scene's show that went by behind it is given once more
        /// (<see cref="CelebrationChoice.AgainOverThePage"/>), as soon as the first has run out, so no paper is cut out of the
        /// air. Nothing where the fireworks celebrate: a minute of them outlasts the finale.
        /// </summary>
        public void AgainOverThePage(SceneKind scene, bool sceneryShown)
        {
            if (!ByTheScene(scene, sceneryShown)) return;

            SceneCelebration show = _scenes.Celebration;
            if (CelebrationChoice.AgainOverThePage(show.Running, show.Seconds, show.Length)) _again = scene;
        }

        /// <summary>Ends whatever is on: a level must open under a sky, or in a tent, at rest.</summary>
        public void Stop()
        {
            _again = null;
            _fireworks.Stop();
            _scenes?.Celebration.Stop();
        }

        /// <summary>
        /// The scene drawn is now <paramref name="scene"/>: another scene's show ends with that scene, and a barrage under way
        /// ends where it would go on bursting under a roof. Between scenes with a sky the fireworks go on.
        /// </summary>
        public void SceneChanged(SceneKind scene, bool sceneryShown)
        {
            if (_scenes == null) return;

            if (_again != scene) _again = null;
            if (_scenes.Celebration.Running && !_scenes.Celebration.RunsIn(scene)) _scenes.Celebration.Stop();
            if (ByTheScene(scene, sceneryShown)) _fireworks.Stop();
        }

        /// <summary>
        /// Advances both by a frame. Scenery turned off in the middle of a show (Settings, from the result page) ends it: the
        /// island would dim for lights nobody can see.
        /// </summary>
        public void Update(float elapsed, bool sceneryShown)
        {
            _fireworks.Update(elapsed);

            if (_scenes == null) return;
            if (sceneryShown) _scenes.Celebration.Step(elapsed);
            else
            {
                _scenes.Celebration.Stop();
                _again = null;
            }

            if (_again is SceneKind scene && !_scenes.Celebration.Running)
            {
                _again = null;
                Celebrate(scene, sceneryShown, seconds: 0f, grand: true);
            }

            while (_scenes.Celebration.TakeCue(out CelebrationSound sound)) Play(sound);
        }

        private void Play(CelebrationSound sound)
        {
            switch (sound)
            {
                case CelebrationSound.ConfettiPuff: _audio?.PlayConfettiPuff(); break;
                case CelebrationSound.SparkJets: _audio?.PlaySparkJets(); break;
                case CelebrationSound.CrystalRing: _audio?.PlayCrystalRing(); break;
                case CelebrationSound.SwarmRise: _audio?.PlaySwarmRise(); break;
            }
        }
    }
}
