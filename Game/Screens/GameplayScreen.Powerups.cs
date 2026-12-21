using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Physics;
using System.Collections.Generic;
using System;

namespace BS3D.Screens
{
    /// <summary>
    /// The activation contract every power-up hangs on (#392): the grant, <see cref="CanActivate"/> and
    /// <see cref="Activate"/>, which each power-up has its own case in — the Prism (#1273) and the Cut (#213).
    /// </summary>
    internal sealed partial class GameplayScreen
    {
        /// <summary>
        /// Grants this level's starting charges. <b>The Prism from the chapter the set's <c>prismFrom</c> names (the Tower,
        /// the third) and the Cut from its lesson level in it</b> (#1273, #692), by
        /// <see cref="Prazsky.BS3D.Levels.LevelSet.PrismChargesAt"/> and <c>CutChargesAt</c> — rules of
        /// the campaign and not fields of each level, so no shipped file carries one —
        /// and, on top of them, the testing argument
        /// (<c>powerups=prism:1</c>, <see cref="SessionTestOptions.ForcedPowerups"/>) in <c>wildcard=</c>'s own shape,
        /// which is how the mechanism was reachable and verifiable before any level granted it (#392). Called from
        /// <c>BuildLevel</c>, which is also what a retry runs, so a retried level is granted exactly what it was
        /// granted the first time.
        /// <para>
        /// Parsed leniently, the way every testing argument in this file is: an entry naming a kind that does
        /// not exist (a power-up ahead of the issue that adds it, one that has left the game, or a typo) is dropped
        /// rather than thrown over, and the rest of the list still stands.
        /// </para>
        /// </summary>
        private void GrantPowerupCharges(int index)
        {
            //Onto the run's own array (LevelRun.PowerupCharges), which a new level starts at zero by construction.
            //The campaign's own grant first, then the testing argument on top of it — which assigns, so
            //powerups=prism:5 is five and powerups=prism:0 is none.
            _run.PowerupCharges[(int)PowerupKind.Prism] = LevelPrismCharges(index);
            _run.PowerupCharges[(int)PowerupKind.Cut] = LevelCutCharges(index);

            string spec = _test.ForcedPowerups;

            if (!string.IsNullOrEmpty(spec))
            {
                foreach (string entry in spec.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] parts = entry.Split(':');
                    if (parts.Length != 2) continue;

                    if (!Enum.TryParse(parts[0], ignoreCase: true, out PowerupKind kind) || kind == PowerupKind.None)
                        continue;

                    if (int.TryParse(parts[1], out int count) && count >= 0) _run.PowerupCharges[(int)kind] = count;
                }
            }

            _run.PrismOffered = _run.PowerupCharges[(int)PowerupKind.Prism] > 0;
            _run.CutOffered = _run.PowerupCharges[(int)PowerupKind.Cut] > 0;
        }

        /// <summary>
        /// How many Prism charges the level at <paramref name="index"/> is granted by the campaign (#1273), 0 for a level
        /// in no set.
        /// </summary>
        /// <remarks>
        /// What a session is granted is <c>CampaignRules</c>' answer (#1387): an unfinished chapter's level holds a tool only
        /// once the player has reached it in the campaign. The benchmark's play is granted what the set grants, whatever the
        /// save: it is the same picture on every machine.
        /// </remarks>
        private int LevelPrismCharges(int index) =>
            _run.Benchmark ? Game.LevelSet?.PrismChargesAt(index) ?? 0 : Game.LevelPrismCharges(index);

        /// <summary>How many Cut charges the level at <paramref name="index"/> is granted by the campaign (#213), 0 for a level in no set.</summary>
        private int LevelCutCharges(int index) =>
            _run.Benchmark ? Game.LevelSet?.CutChargesAt(index) ?? 0 : Game.LevelCutCharges(index);

        /// <summary>How many charges of <paramref name="kind"/> are left — what the HUD's chip reads for its count (#213).</summary>
        internal int PowerupCharges(PowerupKind kind) => _run.PowerupCharges[(int)kind];

        /// <summary>
        /// Whether this level offers a Prism at all, spent or not (#1273): the chip is drawn on every level that grants
        /// one and on none that does not, so the first chapters show nothing to press. The campaign's grant or the
        /// testing argument's, whichever this level was built with.
        /// </summary>
        internal bool OffersPrism => _run.PrismOffered;

        /// <summary>
        /// Whether <paramref name="kind"/> can fire right now: a charge left, the same two guards
        /// <c>Shoot</c> already states for itself — not mid a camera takeover
        /// (<see cref="CameraTakeoverEngaged"/>) and not once the level is decided (<see cref="LevelDecided"/>) — and an
        /// ordinary round in the bore to turn (<see cref="PlainRoundLoaded"/>): both tools turn the round into something
        /// else, and neither takes the other's.
        /// </summary>
        internal bool CanActivate(PowerupKind kind) =>
            kind != PowerupKind.None && _run.PowerupCharges[(int)kind] > 0 && !CameraTakeoverEngaged && !LevelDecided
            && PlainRoundLoaded;

        /// <summary>
        /// Whether a press of <paramref name="kind"/>'s key would arm it, the camera aside: a charge left and an ordinary
        /// round in the bore. What the tutorial shows a tool's card by (#1277, <see cref="Tutorial.SetToolReadiness"/>);
        /// a takeover is the tutorial's own to wait out, so it is not asked here.
        /// </summary>
        private bool ToolCanBeArmed(PowerupKind kind) => _run.PowerupCharges[(int)kind] > 0 && PlainRoundLoaded;

        /// <summary>
        /// Whether the round in the bore can be turned into a cutter or a rainbow ball (#213, #1273): an ordinary one, with
        /// shots left. The press asks it, and since #844 a chip shows "not now" while it does not hold, where it used to
        /// look ready and say no. A rainbow ball turned into a cutter, or a cutter into a rainbow ball, would be a charge
        /// spent to lose the other.
        /// </summary>
        private bool PlainRoundLoaded => _magazine.Slot(0).Kind == BallKind.Normal && !_run.Score.OutOfShots;

        /// <summary>
        /// Spends one charge of <paramref name="kind"/> and applies its effect. A no-op, not an exception, on
        /// a kind <see cref="CanActivate"/> already refused — the caller is expected to have asked first,
        /// exactly as <c>Shoot</c>'s own callers check its guards, but the re-check here costs one comparison
        /// and closes the one door a future caller could walk through by mistake.
        /// <para>
        /// <b>Must never call <see cref="Prazsky.BS3D.Scoring.ScoreKeeper.Shot"/>, <c>Landed</c> or
        /// <c>Missed</c>, and must never feed <c>StepCeilingThisShot</c>'s cadence.</b> It is not a shot —
        /// <c>Shoot()</c> is the only method that calls any of the three today, and a power-up routed through
        /// it would silently spend budget and advance the ceiling for an action the player did not fire.
        /// </para>
        /// </summary>
        internal void Activate(PowerupKind kind)
        {
            if (!CanActivate(kind)) return;

            _run.PowerupCharges[(int)kind]--;
            _run.ArmedTool = kind;

            switch (kind)
            {
                case PowerupKind.Prism:
                    //The round in the bore becomes the rainbow ball (BallRenderSet draws it by its kind), which takes the
                    //colour that completes a group where it lands; the aim ghost wears that colour (#1254), and the rainbow
                    //rays turn round the muzzle (#820).
                    _magazine.SetKind(0, BallKind.Wildcard);

                    //And it CHARGES, as the Cut's round does (#767, the owner's ruling on #1273: an effect like the Cut's, in
                    //the rainbow's colours): the rays and the collar flare, the pad's hold rises under both triggers and
                    //the chip flares as its charge goes into the round - PrismStaging, on the wall clock. The sound is the
                    //Cut's charge for now, by the owner's word. It holds nothing back: the round can be fired at any moment.
                    _prismStaging.Press();
                    Game.Audio.PlayCutCharge(_cannon.MuzzlePosition(Game.CannonRig.PivotToFrontBall));
                    _hud.PulsePrismChip();

                    Console.WriteLine(FormattableString.Invariant(
                        $"[prism] press: the round in the bore is a rainbow ball, {_run.PowerupCharges[(int)PowerupKind.Prism]} left;")
                        + FormattableString.Invariant($" charge {CutBeats.CHARGE_SECONDS:F2} s"));
                    _tutorial.Report(Tutorial.Lesson.Prism);
                    break;

                case PowerupKind.Cut:
                    //The round in the bore becomes the cutter: a steel ball with a saw through it (#766, BallRenderSet's
                    //DrawCutters), and the aim ghost goes (it would show a ball that will not land).
                    _magazine.SetKind(0, BallKind.Cutter);

                    //And it CHARGES (#767, the press): its saw spins up from rest and its light surges with the collar and
                    //the rays, the charge sound rises to its "ting" from the muzzle, the pad's hold rises under both
                    //triggers and the chip flares as its charge goes into the round - CutStaging, on the wall clock. It
                    //answers the hand at once and holds nothing back: the round can be fired at any moment of it.
                    _cutStaging.Press();
                    Game.Audio.PlayCutCharge(_cannon.MuzzlePosition(Game.CannonRig.PivotToFrontBall));
                    _hud.PulseCutChip();

                    (float chargeLeft, float chargeRight, float chargeTrigger, _) = CutRumble.Charge(CutBeats.CHARGE_SECONDS - 1e-4f);
                    Console.WriteLine(FormattableString.Invariant(
                        $"[cut] press: the round in the bore is a cutter, {_run.PowerupCharges[(int)PowerupKind.Cut]} left;")
                        + FormattableString.Invariant(
                        $" charge {CutBeats.CHARGE_SECONDS:F2} s, pad hold to L {chargeLeft:F2} R {chargeRight:F2} triggers {chargeTrigger:F2}, click {CutRumble.CHARGED_TRIGGER:F2}"));
                    _tutorial.Report(Tutorial.Lesson.Cut);
                    break;
            }
        }

        /// <summary>
        /// The tool armed in the bore right now (#1277): the one whose press made the round what it still is. What its chip
        /// reads to say "cancel", and what a second press of its key takes back. <see cref="PowerupKind.None"/> for a round
        /// as it was dealt (a rainbow ball the level dealt is not the Prism's to take back) and once the round has gone.
        /// </summary>
        internal PowerupKind ArmedTool => _run.ArmedTool switch
        {
            PowerupKind.Prism when _magazine.Slot(0).Kind == BallKind.Wildcard => PowerupKind.Prism,
            PowerupKind.Cut when _magazine.Slot(0).Kind == BallKind.Cutter => PowerupKind.Cut,
            _ => PowerupKind.None,
        };

        /// <summary>
        /// Whether a press of <paramref name="kind"/>'s key takes it back (#1277): it is the tool armed in the bore, and the
        /// press is one <see cref="CanActivate"/> would hear, not mid a camera takeover and not once the level is decided.
        /// </summary>
        internal bool CanDisarm(PowerupKind kind) =>
            kind != PowerupKind.None && ArmedTool == kind && !CameraTakeoverEngaged && !LevelDecided;

        /// <summary>
        /// Takes an armed tool back out of the round in the bore (#1277, the owner: "the same key should cancel it while I
        /// have not fired it"): the round is the ordinary ball it was, in the colour it kept (<see cref="Magazine.SetKind"/>
        /// leaves the colour alone, and the transmute went on re-colouring it under the tool), and the charge is returned.
        /// Like <see cref="Activate"/> it is not a shot: no budget, no ceiling cadence, no score.
        /// </summary>
        internal void Disarm(PowerupKind kind)
        {
            if (!CanDisarm(kind)) return;

            _run.ArmedTool = PowerupKind.None;
            _run.PowerupCharges[(int)kind]++;
            _magazine.SetKind(0, BallKind.Normal);

            Vector3 muzzle = _cannon.MuzzlePosition(Game.CannonRig.PivotToFrontBall);

            if (kind == PowerupKind.Prism)
            {
                _prismStaging.Disarm();
                _hud.PulsePrismChip();
            }
            else
            {
                //What the cutter would have taken is lit no longer, and its refusal goes with it
                _cutStaging.Disarm();
                ClearCutPreview();
                _hud.PulseCutChip();
            }

            Game.Audio.PlayToolDisarm(muzzle);

            Console.WriteLine(FormattableString.Invariant(
                $"[{(kind == PowerupKind.Prism ? "prism" : "cut")}] disarmed: the round in the bore is {_magazine.Peek(0)} again, {_run.PowerupCharges[(int)kind]} left"));
        }

        /// <summary>
        /// The press of the Prism's key (E, or the pad's X) (#1273): turns the round in the bore into a rainbow ball when it
        /// can, <b>takes it back when the Prism is what is armed there</b> (#1277), and says no when this level offers a
        /// Prism and it can do neither — spent, the round a cutter or a rainbow ball the level dealt, or no shot left to fire
        /// it with (the charge is kept). Silent on a level that offers none: a first-chapter player pressing E has nothing
        /// to be refused.
        /// </summary>
        private void PressPrism()
        {
            if (CanDisarm(PowerupKind.Prism)) Disarm(PowerupKind.Prism);
            else if (CanActivate(PowerupKind.Prism)) Activate(PowerupKind.Prism);
            else if (_run.PrismOffered && !CameraTakeoverEngaged && !LevelDecided) Game.Audio.PlayShotRefused();
        }

        /// <summary>
        /// The press of the cut key (or the pad's right bumper) (#213): turns the round in the bore into a cutter when it can,
        /// <b>takes it back when the cutter is what is armed there</b> (#1277), and says no when this level offers a cut and
        /// it can do neither — spent, the round a rainbow ball, or no shot left to fire it with (the charge is kept). Silent
        /// on a level that offers none.
        /// </summary>
        private void PressCut()
        {
            if (CanDisarm(PowerupKind.Cut)) Disarm(PowerupKind.Cut);
            else if (CanActivate(PowerupKind.Cut)) Activate(PowerupKind.Cut);
            else if (_run.CutOffered && !CameraTakeoverEngaged && !LevelDecided) Game.Audio.PlayShotRefused();
        }

        /// <summary>Whether this level offers an anchor cut at all, spent or not (#213) - <see cref="OffersPrism"/>'s twin for the Cut.</summary>
        internal bool OffersCut => _run.CutOffered;

        #region The Prism's hint (#845, #1273)

        //"Has a round of this colour anywhere to score?", kept per colour until the field changes (BallsMap.Revision, or
        //another map): MatchReach surveys the whole field for it, a fraction of a millisecond on the frame a landing changes
        //the field and nothing to spend on every frame. Kept by COLOUR rather than by magazine slot, so the queue moving
        //on asks nothing again. 0 is not asked yet, 1 nowhere, 2 somewhere.
        private readonly MatchReach _matchReach = new();
        private readonly byte[] _scoringByType = new byte[BallRenderSet.TYPE_COUNT + 1];
        private BallsMap _scoringMap;
        private int _scoringRevision;

        /// <summary>
        /// Whether the Prism chip flashes this frame (#845, #1273): <see cref="StreakCues.PrismIsTheCure"/> over this
        /// session's state. The cheap questions are asked first, so a frame with no Prism to spend never reaches the field.
        /// </summary>
        private bool PrismIsTheCure()
        {
            bool canAct = _map != null && CanActivate(PowerupKind.Prism);
            if (!canAct) return false;

            bool boreCanScore = RoundCanScore(0);
            return StreakCues.PrismIsTheCure(canAct, boreCanScore, !boreCanScore && AnotherColourCanScore(_magazine.Slot(0).Type));
        }

        /// <summary>
        /// Whether the round in <paramref name="slot"/> has an open landing that would score: always for a round that needs
        /// no match (<see cref="StreakCues.NeedsAMatch"/>), otherwise <see cref="ColourCanScore"/>.
        /// </summary>
        private bool RoundCanScore(int slot)
        {
            MagazineSlot round = _magazine.Slot(slot);
            return !StreakCues.NeedsAMatch(round.Kind) || ColourCanScore(round.Type);
        }

        /// <summary>
        /// Whether a ball of <paramref name="colour"/> has an open landing that would complete a group
        /// (<see cref="MatchReach.HasScoringLanding"/>), asked once per colour while the field stands as it is.
        /// </summary>
        private bool ColourCanScore(BallType colour)
        {
            if (!ReferenceEquals(_scoringMap, _map) || _scoringRevision != _map.Revision)
            {
                _scoringMap = _map;
                _scoringRevision = _map.Revision;
                Array.Clear(_scoringByType);
            }

            int type = (int)colour;
            if (type < 0 || type >= _scoringByType.Length) return true;

            if (_scoringByType[type] == 0)
            {
                bool canScore = _matchReach.HasScoringLanding(_map, colour, BallsConstraintsBuilder.MINIMUM_CLUSTER_SIZE);
                _scoringByType[type] = canScore ? (byte)2 : (byte)1;

                if (_test.LogShots)
                    Console.WriteLine($"[prismhint] {colour}: {(canScore ? "can score" : "nowhere to score")}");
            }

            return _scoringByType[type] == 2;
        }

        /// <summary>
        /// Whether any colour still hanging, other than <paramref name="dead"/>, has somewhere to score: what a rainbow
        /// ball would take, so a Prism spent now is not spent on a second dead round. The census (<c>_ballsOfType</c>) says
        /// which colours hang; each is asked once while the field stands (<see cref="ColourCanScore"/>).
        /// </summary>
        private bool AnotherColourCanScore(BallType dead)
        {
            //The census is indexed from the first colour: entry i counts BallType i + 1
            for (int i = 0; i < _ballsOfType.Length; i++)
            {
                BallType colour = (BallType)(i + 1);
                if (colour == dead || _ballsOfType[i] <= 0) continue;
                if (ColourCanScore(colour)) return true;
            }

            return false;
        }

        #endregion

        #region The cut's preview (#692)

        //How brightly the balls a loaded cutter would cut off are lit, through the ripple's channel (RIPPLE_STRENGTH times
        //this is added to the ball's linear colour): well under a landing wave's peak, since a strike can light hundreds at
        //once and the wave's own history (#244) is what a few hundred bright balls do to the glare
        private const float CUT_PREVIEW_GLOW = 0.32f;

        //And how it breathes, so a lit set reads as "these, if you fire" rather than as a colour the balls have: the glow
        //dips by this share once every period
        private const float CUT_PREVIEW_BREATH = 0.35f;
        private const float CUT_PREVIEW_PERIOD = 1.1f;

        private readonly CutReach _cutReach = new();
        private readonly List<PhysicsBall> _cutLit = new(256);

        /// <summary>
        /// The ripple hook the cluster's walk is built with (<see cref="ClusterCollector"/>): the landing wave's own flare,
        /// or the cut's or the join's preview where that is brighter (#1014), the alarm wave always kept
        /// (<see cref="ClusterRipple.WithCutPreview"/>). Static, so the collector holds one delegate for good.
        /// </summary>
        private static float RippleOrCutPreview(PhysicsBall ball, float elapsed)
        {
            float ripple = ClusterRipple.Advance(ball, elapsed);
            return ClusterRipple.WithCutPreview(ripple, MathF.Max(ball.CutPreviewGlow, ball.JoinPreviewGlow));
        }

        /// <summary>Puts out the last frame's preview: every ball it lit back to 0.</summary>
        private void ClearCutPreview()
        {
            for (int i = 0; i < _cutLit.Count; i++) _cutLit[i].CutPreviewGlow = 0f;
            _cutLit.Clear();
        }

        /// <summary>
        /// Lights what a cutter striking <paramref name="struck"/> would cut off (#692, the owner's ask: brighten the balls
        /// that will be cut off, before the shot): its storey and everything that would no longer reach the glass
        /// (<see cref="CutReach"/>). Asked on every frame the preview is, which is a walk over the cluster's cells and
        /// nothing allocated; a bomb's blast is not foretold.
        /// </summary>
        private void LightCutPreview(XZLevel struck)
        {
            _cutReach.Measure(_map, struck);

            float breath = 0.5f + 0.5f * MathF.Cos(WallClock * MathHelper.TwoPi / CUT_PREVIEW_PERIOD);
            float glow = CUT_PREVIEW_GLOW * (1f - CUT_PREVIEW_BREATH * breath);

            List<XZLevel> cells = _cutReach.Cells;
            for (int i = 0; i < cells.Count; i++)
            {
                XZLevel cell = cells[i];
                PhysicsBall ball = _physicsBalls[cell.X, cell.Z, cell.Level];
                if (ball == null) continue;

                ball.CutPreviewGlow = glow;
                _cutLit.Add(ball);
            }
        }

        #endregion
    }
}
