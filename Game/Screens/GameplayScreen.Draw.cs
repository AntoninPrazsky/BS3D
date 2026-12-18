using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using Prazsky.BS3D.GameObjects;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace BS3D.Screens
{
    /// <summary>
    /// <b>The balls in the frame</b> — the loaded magazine drawn as real balls inside the bore, and the notes
    /// on the one walk that turns a simulated cluster into instances.
    /// </summary>
    /// <remarks>
    /// The walk itself is <see cref="Prazsky.BS3D.Physics.ClusterCollector"/>'s since #76, and the invariant
    /// it exists to hold is that <b>every ball is visited exactly once a frame</b>: the occlusion ease, the
    /// attach glide and the ripple advance all mutate state that lives on the ball, so a second walk would
    /// double-step all three. Nothing here may add one. Split out of <c>GameplayScreen.cs</c> in #72.
    /// </remarks>
    internal sealed partial class GameplayScreen
    {
        #region The landing preview

        /// <summary>Red, for a crosshair over a shot that will not stick. Display space — the overlay is after the resolve.
        /// It is the crosshair's own <see cref="Crosshair.WARNING"/>, which the elevation clamp's blink uses too (#431).</summary>
        private static readonly Color PREVIEW_REFUSED = Crosshair.WARNING;

        /// <summary>
        /// The gun's <see cref="Cannon.ElevationStrain"/> as the crosshair and the beam show it: nothing while this
        /// screen is covered. A pause stops <see cref="Cannon.Update"/>, which freezes the strain wherever the push
        /// left it, while both marks go on being drawn under the page on the wall clock — a player who paused
        /// mid-push would be blinked at for as long as the page stood.
        /// </summary>
        //A cutter aimed at a protected storey (#692) strains the marks as the clamp does, held for as long as it is aimed there
        private float AimStrain => IsActive ? MathF.Max(_cannon.ElevationStrain, _cutterRefused ? 1f : 0f) : 0f;

        /// <summary>
        /// How far the beam is drawn when the aim reaches nothing at all. Only roughly meaningful: the dashes are
        /// faded out over the tail of it, so what the number decides is where the line has finished dying rather
        /// than where it stops. Comfortably past the cluster from the gun's orbit, so the beam never looks cut off
        /// short of something the player can see.
        /// </summary>
        private const float PREVIEW_OPEN_REACH = 24f;

        /// <summary>
        /// Solves where a shot fired this instant would land, from the barrel's own line. Called once a frame,
        /// after the step, so it reads the poses the player is actually looking at.
        /// </summary>
        /// <remarks>
        /// The origin and direction are taken exactly as <see cref="Shoot"/> takes them, from the same two
        /// properties — if the preview and the shot ever disagreed about where the bore points, everything below is
        /// worthless. The cell then comes from <see cref="ShotPlacement"/>, which is the same call the contact
        /// handler makes when a ball really lands.
        /// <para>
        /// <b>Shown exactly when a shot would actually leave the barrel</b>, which is the rule that keeps it from
        /// promising anything: silent while a camera takeover (the drop cinematic or #267's chapter intro) runs,
        /// because the gun does not answer at all then, and silent once <c>_run.Score.OutOfShots</c> or once the
        /// level is decided — the <i>same</i> tests <see cref="Shoot"/> refuses on, so the two cannot drift
        /// apart. A ghost sitting in the cluster over a spent budget, or over a level already won or lost,
        /// points at a landing the player can no longer buy.
        /// </para>
        /// <para>
        /// The decided level was deliberately <b>not</b> in that list while firing through the collapse was
        /// allowed. #177 stopped allowing it, so this followed in the same change — and it is what takes the
        /// beam and the ghost out of the frame the result screen is read over, rather than leaving a line of
        /// light aimed at a level that is over. It has to be a test and not the stack's doing: this screen is
        /// still updated under that page (#241), and even if it were not, its last frame's answer would go on
        /// being drawn.
        /// </para>
        /// </remarks>
        private void UpdateShotPreview()
        {
            _previewHasCell = false;
            _previewAgainst = null;
            _previewReachesCluster = false;
            _previewBeamVisible = false;
            _cutterRefused = false;

            //The cut's preview is the last frame's until the branch below lights this one's (#692). Held while a cutter is in
            //flight (#767): what it will cut off stays lit until the strike hands the glow on to the cut faces (OnBallLanded)
            if (!CutterInFlight) ClearCutPreview();

            //The join's is never held (#1014): it is this frame's ghost's, or nothing
            ClearJoinPreview();

            //No preview for the benchmark's play either (#1018): its gun aims itself, and a beam would be a pointer nobody holds
            if (CameraTakeoverEngaged || _run.Score.OutOfShots || LevelDecided || _physicsBalls == null || _map == null || _run.Benchmark) return;

            //The shot's own line (FireDirection, #872), so the ghost promises what a shot fired this frame does
            Vector3 muzzle = _cannon.FireMuzzle(Game.CannonRig.PivotToFrontBall);
            Vector3 aim = _cannon.FireDirection;

            _previewMuzzle = muzzle;
            _previewBeamVisible = true;

            //Both radii, because the shot has one: the grown sphere is what the moving ball's surface sweeps.
            //
            //CURVED SINCE #332, and it is the same call on a level with no wells in it — the solver takes the
            //straight path on an empty snapshot and returns byte for byte what it always did. What it needs
            //that the straight one did not is the shot's VELOCITY rather than its direction: how far a well
            //bends a shot depends entirely on how long the shot spends in the field, so the speed is part of
            //the question. It is the same ShotSpeed the gun fires at, from the one property.
            //
            //AND IT FALLS SINCE #696 (worldGravity): the shot does, by 0.03 to 0.06 of a unit over a flight to the cluster
            //(the preview had ignored it on the reasoning that it was four thousandths), which is enough to move a graze from
            //one ball to its neighbour, so the ghost is now the flight the simulation integrates and no longer the straight
            //line from the barrel. The step is the simulation's own; the cost is a stepped walk where a straight sweep was,
            //which a segment's box test against the cluster's bounds keeps to the few steps near the cluster.
            //
            //AND IT LEADS A MOVING CLUSTER SINCE #1192 (lead): a shot pushes what it hits, and the cluster the next shot flies
            //at is often still swinging, so the touch is solved where the struck ball will be when the shot gets there.
            if (!ShotPlacement.TryFindFirstHitCurved(_physicsBalls, muzzle, aim * ShotSpeed,
                    2f * BallsConstraintsBuilder.BALL_RADIUS, _gravityWells, out PhysicsBall hit,
                    out Vector3 contact, _previewPath, _crates, worldGravity: true, lead: true))
            {
                //Nothing out there. The beam still goes up, because in the overview it is the ONLY thing saying
                //where the gun points — but open-ended, so it thins away instead of ending at a phantom.
                _previewBeamEnd = muzzle + aim * PREVIEW_OPEN_REACH;

                //A stepped flight (crates, #257) ends its path wherever the flight budget ran out, a hundred units on:
                //its last leg is cut to the same reach every other open beam has, past the last bounce
                if (_previewPath.Count >= 2)
                {
                    Vector3 from = _previewPath[^2], to = _previewPath[^1];
                    float length = Vector3.Distance(from, to);
                    if (length > PREVIEW_OPEN_REACH) _previewPath[^1] = from + (to - from) * (PREVIEW_OPEN_REACH / length);
                }

                return;
            }

            //Ended at the touch and not at the cell: that is where the ball actually stops, and it puts the
            //line's tip on the surface it strikes rather than pushing it through into the cluster
            _previewBeamEnd = contact;
            _previewBallTouched = hit.BallReference.Pose.Position.ToXna();
            _previewReachesCluster = true;

            //The drift comes back with the cell because the cell alone does not say where anything is: the lattice
            //is where the level HUNG the field, and the cluster is wherever the glass has since dragged it. See
            //_previewDrift, and ShotPlacement.CellWorldPosition for the two things that separate the two.
            _previewHasCell = ShotPlacement.TrySolveAgainstBall(_map, hit, contact, _clusterWorldOffset,
                _ceiling.BodyReference.Pose.Position.ToXna(), out _previewCell, out _previewDrift);
            if (_previewHasCell) _previewAgainst = hit;

            //And the balls the round would join there, lit (#1014), wherever the ghost is drawn: not under a cutter (whose
            //branch below takes the cell away again), and not in a capture that leaves the aim out (Game.HidesAimPreview)
            if (_previewHasCell && !CutterLoaded && !Game.HidesAimPreview) LightJoinPreview(GhostColour);

            //And none for a cutter (#213): it does not land in a cell, so the ghost would show a ball that will not be there.
            //The beam ends at the ball it will strike, which is the promise a cutter can keep - and when that ball stands in
            //a storey the Cut may not strike (more than the lower half of the cluster, #692), the aim is refused as one past
            //the clamp is
            if (CutterLoaded)
            {
                _previewHasCell = false;
                _previewAgainst = null;
                _cutterRefused = BallsConstraintsBuilder.IsCutProtected(hit.ArrayPosition, _map);

                //And what it would cut off, lit before the shot (#692, the owner's ask) - only where the gun would fire
                if (!_cutterRefused) LightCutPreview(hit.ArrayPosition);
            }
        }

        /// <summary>Whether the round in the bore is an anchor cutter (#213): the ghost is hidden and the aim is not "refused" (the beam's and the crosshair's tint both read this).</summary>
        private bool CutterLoaded => _magazine.Slot(0).Kind == BallKind.Cutter;

        /// <summary>
        /// How many rounds the bore shows, and the keyboard's keys as many of them as they stand for
        /// (<see cref="Magazine.READOUT_SIZE"/>): never more than there are shots left to take - the same truth the HUD's
        /// magazine strip holds (<c>PlayHud.DrawMagazine</c>) - and once the unused balls' volley fires them
        /// off (#881), those less the balls already launched (#1075), so the queue drains with the volley and the last spare
        /// ball leaves an empty bore. The queue itself never empties (Magazine's own invariant: Advance always deals a real
        /// colour into the tail), so without the clamp the barrel went on showing five loaded rounds for balls that could
        /// never be fired, and after the volley for balls that already had been.
        /// </summary>
        private int MagazineBallsShown => _run.Score.ShotsRemaining is int shotsLeft
            ? Math.Min(Magazine.SIZE, Math.Max(0, shotsLeft - _spareVolley.Launched))
            : Magazine.SIZE;

        /// <summary>
        /// Whether a fired cutter is still in the air (#767): the preview it was fired on stays lit until it strikes. One that
        /// missed and lies on the scenery (#1343) is not: it stays among the shots for as long as it lies there.
        /// </summary>
        private bool CutterInFlight
        {
            get
            {
                for (int i = 0; i < _shotBalls.Count; i++)
                    if (_shotBalls[i].Kind == BallKind.Cutter && _shotBalls[i].GroundSeconds <= 0f) return true;

                return false;
            }
        }

        /// <summary>
        /// Draws the glass the cluster hangs from, in one of two slots of the scene pass (#1013: before the additive layers
        /// from under the plate, last of the session's objects otherwise). It is translucent, so everything it should be
        /// seen through has to be in the depth buffer and the frame already — and, since #299, it must not WRITE depth
        /// itself, or the victory fireworks burst behind an invisible wall. That is why this goes through the host rather
        /// than touching CeilingRenderer directly; the state and the reasoning live in <c>BS3DGame.DrawCeilingGlass</c>,
        /// in one copy with the front end's preview plate.
        /// </summary>
        private void DrawCeilingPane()
        {
            //Squared, so the glass is unmistakable on the frame it steps and has thinned well before the slide
            //ends — it marks the event rather than colouring the plate for the duration
            Game.CeilingRenderer.EmissiveTint = _ceilingDescent.FlashColor * (_ceilingDescent.Flash * _ceilingDescent.Flash);

            Game.DrawCeilingGlass(Game.CeilingRenderer, _ceiling.World);
        }

        /// <summary>
        /// Draws the aim beam. Coloured by what the far end means — the loaded ball's own tint where the shot
        /// sticks, <see cref="PREVIEW_REFUSED"/> where it certainly will not — and where the shot snaps into a cell its
        /// far dashes widen a little and fade out where the lens sees the beam reach the ball it touches (#1144, #1196); a
        /// cutter's stops there at full strength.
        /// </summary>
        /// <remarks>
        /// This is what gives the <b>overview</b> the refusal signal the crosshair cannot: the crosshair is only
        /// drawn while precise aim is leaning in, so without the beam a player at the overview stand-off would see
        /// the ghost vanish and be told nothing about why. On the wall clock, so the crawl keeps going while a
        /// pause holds the session — the beam is a thing that is there rather than something the session is doing.
        /// </remarks>
        private void DrawShotPreviewBeam()
        {
            if (!_previewBeamVisible) return;

            //sRGB in 0…1 either way, which is what the beam decodes: Color.ToVector3 divides by 255, and the
            //type tints are already in that form — they are what LaunchSmears is handed for the same reason. A cutter's
            //beam is its accent (#766), not the colour hidden under it.
            Vector3 tint = _previewReachesCluster && !_previewHasCell && !CutterLoaded
                ? PREVIEW_REFUSED.ToVector3()
                : LoadedTint(0);

            //Faded out as precise aim leans in, which is the inverse of the crosshair's own opacity: the two are
            //one signal handed between the modes rather than two competing for the same pixels. Measured need
            //rather than taste — foreshortened along the bore the dashes pile up over the exact cell they point
            //at, and in that mode the crosshair on a lens aimed down the shot ray already IS the trajectory.
            float opacity = 1f - _preciseAim.Blend;

            //The elevation clamp's blink (#431), on the crosshair's own colour and wave: this is where the overview
            //hears what the crosshair says leaned in, and a player who never holds the lean would otherwise push
            //into the cap and be told nothing
            float strain = AimStrain;
            tint = Vector3.Lerp(tint, Crosshair.WARNING.ToVector3(), strain);
            opacity *= Crosshair.StrainBrightness(strain, WallClock);

            //And gone while the gun sleeps (#230): the beam leaves along the true aim, and a barrel sagging below
            //it with a line of light running out above its muzzle reads as a fault rather than as a nap
            opacity *= _dozing.Awake;

            //THE FAR END POINTS AT A REGION WHERE THE SHOT SNAPS INTO A CELL (#1144). The beam ends at the touch, and the
            //ghost stands in the free cell beside the ball touched, up to two thirds of a ball off the line: the far dashes
            //widen a little and fade out where the beam reaches that ball on screen (#1196), so the line says "about here",
            //covers nothing, and the ghost says where. A refusal keeps it, in red. A cutter strikes the very ball the beam
            //ends on and has no cell to snap to, so its line stays the plain one at full strength, and it too stops where it
            //reaches that ball on screen rather than running on over it to the touch behind
            AimBeam.FarEnd farEnd = !_previewReachesCluster ? AimBeam.FarEnd.OpenAir
                : CutterLoaded ? AimBeam.FarEnd.Strike
                : AimBeam.FarEnd.Landing;

            //THE BEAM FOLLOWS THE FLIGHT (#332), which on a level with no wells is one segment and exactly what
            //it always was. A shot bent by a well reaches a contact the straight line between muzzle and contact
            //does NOT pass through, so a single straight beam would be telling the truth about where the shot
            //ends and lying about the whole middle of it — which is worse than either, and is the shape of
            //#70's own complaint. AimBeam lays the dashes and the far part along the whole chain, so the crawl runs
            //on through every knot and the far dashes widen and fade once over the flight rather than once per leg.
            ReadOnlySpan<Vector3> path = _previewPath.Count >= 2
                ? CollectionsMarshal.AsSpan(_previewPath)
                : stackalloc Vector3[] { _previewMuzzle, _previewBeamEnd };

            _aimBeam.Draw(Camera, path, tint, WallClock, farEnd, _previewBallTouched, opacity);
        }

        /// <summary>
        /// Adds the ghost to the frame's collection: the colour actually loaded at the muzzle, in the cell it would
        /// land in, beating between <see cref="GhostBeat.LOW"/> of a ball and a whole one (<see cref="GhostBeat"/>).
        /// </summary>
        /// <remarks>
        /// The colour is the magazine's front ball rather than a neutral grey on purpose — the useful question is
        /// not only "does this stick" but "does it stick <i>next to two more of its own</i>", and a grey ghost
        /// answers the first while hiding the second.
        /// <para>
        /// It is drawn <b>at a size</b>, round its own centre, rather than as a whole ball with pixels dithered out of it
        /// (#794: the owner wants that dither kept for the detached balls and the colour cross-fades, and the size for the
        /// ghost alone), which is why the preview needs no blend state, no sorting and no pixel shader work: it is ordinary
        /// opaque geometry. The size travels in the dissolve channel, below <c>-1</c>, where no dither value is
        /// (<see cref="ModelInstance.GhostDissolve"/>), and both vertex shaders and the Potato rim read it from there.
        /// </para>
        /// <para>
        /// <b>It reaches a whole ball every beat and never stands still</b> (#831). A ghost that never got bigger than
        /// three quarters of a ball read as farther away than its pocket; one that stood still at a whole ball would read as
        /// a ball already there. So the size tells the truth at the top of the beat and the motion says "not yet". It never
        /// vanishes either (<see cref="GhostBeat.LOW"/> of a ball at the smallest), because its colour is what it is read for.
        /// </para>
        /// <para>
        /// <b>It casts no shadow</b> (#894), and so <c>Draw</c> collects it <b>after</b> <see cref="BS3DGame.BeginSceneDraw"/>,
        /// whose first act is the sun's shadow pass. A ball that is only a preview is not on the map, and the depth shader
        /// applies the dither of the dissolve channel (#920) but not the ghost's size above, so it would draw a ghost
        /// caster whole, and a ghost collected before the pass threw a whole ball's shadow on its neighbours at every
        /// point of its beat. Collected after it, the ghost is still bucketed and LOD-picked with the cluster and still
        /// receives the sun and the map.
        /// </para>
        /// <para>
        /// Drawn in the cluster's <b>live</b> frame (<see cref="ShotPlacement.CellWorldPosition"/>) and not at the
        /// cell's ideal lattice position, which it was until the descending ceiling proved that those are not the
        /// same thing. The lattice is where <see cref="FitFieldToMap"/> hung the field once; the cluster is
        /// wherever the glass has since dragged it, <see cref="CeilingDescent.CEILING_DESCENT_PER_STEP"/> at a time — so a ghost
        /// pinned to the lattice climbed away from the cluster as a level went on, until on
        /// the eleven descents the hand-drawn <c>Colossus.json</c> took (until #849) it was floating some nine levels
        /// above the pocket it claimed to be
        /// in. It also takes out the stretch the structure hangs with at rest, which is over a level's worth at
        /// the top of the cluster and was already putting the ghost beside its pocket rather than in it.
        /// </para>
        /// <para>
        /// The local drift is taken <i>whole</i> rather than only its vertical part, so the ghost sways with the
        /// pocket it sits in instead of standing still while the balls around it move. That is the point of
        /// measuring it at the ball that was hit: it is the same drift the cell was chosen with, so the ghost
        /// cannot be somewhere the decision did not mean.
        /// </para>
        /// </remarks>
        private void CollectShotPreview(in BallDrawFrame frame)
        {
            if (!_previewHasCell) return;

            Vector3 position = ShotPlacement.CellWorldPosition(_map, _previewCell, _clusterWorldOffset, _previewDrift);

            //The beat (#831): a whole ball at the top of every beat, a third of one at the bottom, on the wall clock
            float scale = GhostBeat.Scale(WallClock);

            //⚠ A wildcard's ghost is drawn as an ORDINARY ball (#330), deliberately not handed over as its kind: the
            //crossing writes the very dissolve channel the beat's size rides in, so routing it would overwrite the size
            //above and leave a whole ball standing still in the cell, which reads as a ball already there. Its colour is
            //THE ONE IT WILL BECOME THERE (#1254, the owner: "it should take the cluster's colour, so the ball's function
            //is seen at once"), and the cycle's only beside nothing matchable, where the landing keeps that too.
            frame.Add(GhostColour, position, Matrix.CreateTranslation(position),
                BallRenderSet.UNOCCLUDED, ModelInstance.GhostDissolve(scale));
        }

        /// <summary>The colour the ghost wears and the round lands as: the loaded colour, or what a wildcard becomes in the cell (#1254).</summary>
        private BallType GhostColour => _magazine.Slot(0).Kind == BallKind.Wildcard ? WildcardGhostColour() : LoadedColour(0);

        //What a wildcard landing in the previewed cell becomes (#1254), asked of the map only when the cell or the map has
        //changed since (BallsMap.Revision): the walk is a flood of each touching colour, cheap but not a per-frame cost. The
        //map object is part of it, as for the join's preview below: a new level's map starts its Revision afresh
        private BallsMap _wildcardGhostMap;
        private XZLevel _wildcardGhostCell;
        private int _wildcardGhostRevision = -1;
        private bool _wildcardGhostJoins;
        private BallType _wildcardGhostType;

        /// <summary>
        /// The colour a wildcard's ghost wears (#1254): the colour <see cref="BallsMap.TryChooseWildcardColour"/> gives the
        /// previewed cell, which is exactly the one the contact handler collapses the ball into when it lands there, or,
        /// beside nothing matchable, the colour the shared cycle is showing, which the landing keeps.
        /// </summary>
        private BallType WildcardGhostColour()
        {
            if (_wildcardGhostMap != _map || _wildcardGhostRevision != _map.Revision || _wildcardGhostCell.X != _previewCell.X
                || _wildcardGhostCell.Z != _previewCell.Z || _wildcardGhostCell.Level != _previewCell.Level)
            {
                _wildcardGhostMap = _map;
                _wildcardGhostCell = _previewCell;
                _wildcardGhostRevision = _map.Revision;
                _wildcardGhostJoins = _map.TryChooseWildcardColour(_previewCell, out _wildcardGhostType, out _);
            }

            return _wildcardGhostJoins ? _wildcardGhostType : LoadedColour(0);
        }

        #endregion

        #region The join's preview (#1014)

        //How brightly the balls the round would join are lit, through the ripple's channel as the cut's preview is
        //(PhysicsBall.JoinPreviewGlow). A join that makes a match (MINIMUM_CLUSTER_SIZE with the round) is lit clearly, since
        //those balls go with the shot; a join too small to match dimly: "these are the ones it would touch, and it is not
        //enough". Both well under the Cut's CUT_PREVIEW_GLOW: this shows nearly every time the player aims, and at the Cut's
        //figure the channel's white washed a green group to mint on the meadow (0.12 to 0.14 kept the colour). They are the
        //crest: each ball pulses from its own colour up to it and back, and a ball newly lit eases in from its own colour
        //(JoinPulse, the owner's note of 2026-12-08, when it had lit at once and only dipped with the ghost)
        private const float JOIN_MATCH_GLOW = 0.14f;
        private const float JOIN_SHORT_GLOW = 0.06f;

        private readonly List<XZLevel> _joinCells = new(64);

        //The balls the last pass lit and the wall clock at which each was first lit (JoinPulse.Onset), and the lists the next
        //pass is built in, swapped: a ball still in the group keeps its moment, so sweeping the aim over one group does not
        //restart it, and a ball new to the group starts from its own colour
        private List<PhysicsBall> _joinLit = new(64), _joinLitNext = new(64);
        private List<float> _joinLitAt = new(64), _joinLitAtNext = new(64);

        //UpdateShotPreview's passes, counted, and the one _joinLit was last lit in: a ball keeps its moment only through passes
        //that light it one after another, so a preview that went out (no cell, a cutter loaded) comes back from nothing
        private int _joinPass;
        private int _joinLitPass = -1;

        //What _joinCells was walked for: asked of the map again only when the cell, the colour or the map has changed. The
        //map itself is part of it: a new level's map starts its Revision afresh and could meet the old one's figure
        private BallsMap _joinMap;
        private XZLevel _joinCell;
        private BallType _joinType;
        private int _joinRevision = -1;
        private bool _joinMatches;

        /// <summary>
        /// Puts out the last pass's join preview, every ball it lit back to 0, and starts this pass. The balls are remembered
        /// for one pass, so those this pass lights again keep the moment they were first lit; after a pass that lit nothing
        /// they are forgotten.
        /// </summary>
        private void ClearJoinPreview()
        {
            _joinPass++;
            for (int i = 0; i < _joinLit.Count; i++) _joinLit[i].JoinPreviewGlow = 0f;

            if (_joinLitPass != _joinPass - 1)
            {
                _joinLit.Clear();
                _joinLitAt.Clear();
            }
        }

        /// <summary>
        /// Lights the balls a round of <paramref name="type"/> landing in the ghost's cell would be matched with (#1014, the
        /// owner's choice of 2026-12-07): the match counts lattice neighbours from the landing, not balls pressed together on
        /// screen, so the game shows its own answer before the shot. The group is the landing's own
        /// (<see cref="BallsMap.CollectJoinedIfPlaced"/>, the glass it would colour included), walked when the cell, the colour
        /// or the map changes and only lit on the frames between, so nothing is allocated. Each ball pulses up from its own
        /// colour (<see cref="JoinPulse"/>), from the moment it joined the group.
        /// </summary>
        private void LightJoinPreview(BallType type)
        {
            if (_joinMap != _map || _joinRevision != _map.Revision || _joinType != type || _joinCell.X != _previewCell.X
                || _joinCell.Z != _previewCell.Z || _joinCell.Level != _previewCell.Level)
            {
                _joinMap = _map;
                _joinCell = _previewCell;
                _joinType = type;
                _joinRevision = _map.Revision;
                _joinMatches = _map.CollectJoinedIfPlaced(_previewCell, type, _joinCells) + 1
                    >= BallsConstraintsBuilder.MINIMUM_CLUSTER_SIZE;
            }

            float peak = _joinMatches ? JOIN_MATCH_GLOW : JOIN_SHORT_GLOW;
            float now = WallClock;

            _joinLitNext.Clear();
            _joinLitAtNext.Clear();
            for (int i = 0; i < _joinCells.Count; i++)
            {
                XZLevel cell = _joinCells[i];
                PhysicsBall ball = _physicsBalls[cell.X, cell.Z, cell.Level];
                if (ball == null) continue;

                //Where the last pass had it: at the same place in the list while the group stands, so the search is walked
                //only on a pass whose group has changed
                int k = _joinLitNext.Count;
                int was = k < _joinLit.Count && _joinLit[k] == ball ? k : _joinLit.IndexOf(ball);
                float litAt = was >= 0 ? _joinLitAt[was] : now;

                ball.JoinPreviewGlow = JoinPulse.Glow(peak, now, litAt);
                _joinLitNext.Add(ball);
                _joinLitAtNext.Add(litAt);
            }

            (_joinLit, _joinLitNext) = (_joinLitNext, _joinLit);
            (_joinLitAt, _joinLitAtNext) = (_joinLitAtNext, _joinLitAt);
            _joinLitPass = _joinPass;
        }

        #endregion

        #region The round that fires next

        //THE ONE THE PLAYER IS ABOUT TO FIRE HAS TO BE THE ONE THEY CAN SEE, and it was the hardest of the five
        //(#175): two testers, independently, read a colour off the wrong ball and fired expecting a match that
        //could not happen. The cause is geometry and it cannot be fixed by geometry. From the stance the game is
        //actually played from — and from precise aim, which is the same stance leant in — the barrel HIDES ITS
        //OWN MUZZLE END: the open round shows only as the small ellipse of its cap at the top of the window,
        //while the ball behind it, under glass, is the large clearly-coloured thing that dominates the opening.
        //Verified by eye before anything was changed, from precise aim on a built level: a thin crescent of the
        //firing round above a full dome of the next one.
        //
        //Nothing could be handed to the notch to fix that. Its reach is already a ball radius, which lands
        //exactly on the seam where the front ball parts from the next (see CannonGlassMesh), and reaching
        //FURTHER back would begin uncovering the second ball — the opposite of the signal wanted. The balls
        //touch by construction (Magazine.SPACING is one diameter, so the queue reads as a full magazine rather
        //than one with gaps in it), so there is no strip of open bore between them to widen either.
        //
        //So the round is MARKED instead, and the channel for it was already wired end to end: ModelInstance's
        //ripple, which the cluster's landing wave rides and which the Game alone switches on (BallRenderSet's
        //`ripples`). A positive ripple adds mostly-white light to a ball — see the shader's own note on why
        //white and not the ball's hue — so slot 0 breathes brighter than its neighbours and the sliver, however
        //small, is the thing in the window that MOVES. A static cue of any kind is what failed here.

        //#236 CHANGED WHAT THE MARK IS MADE OF, and the reason is in the paragraph above: the ripple's positive
        //branch adds mostly-WHITE light, so the round whose colour most needs reading was the one continuously
        //washed towards white while the player aimed. It said "this one" by spending the very thing it was
        //there to reveal. The owner's words: the thing pulses, but the pulse itself is what blurs the colour.
        //
        //So the breath moved OFF the ball and into a mark AROUND it, in the round's own colour. That was a
        //camera-facing billboard for #236 and #321, and it is the gun's own MUZZLE COLLAR since #425: a band of
        //steel ringing the tube's tip, glowing in the colour about to fire. The billboard's visible shape was
        //whatever the barrel's cylinder happened not to occlude from the current view, so it changed with every
        //degree of traverse - the owner's report, and the technique working exactly as built. Geometry bolted to
        //the barrel cannot do that: it turns with the gun, and what the player reads is one ring foreshortened.
        //See CannonRig.DrawMuzzleCollar, which owns the band's figures and its radiance.
        //
        //Two mechanisms were refused before that one and both are MEASURED, so neither is worth retrying: a
        //same-hue flare through this same ripple channel was tried at full strength (0.97) and could not be
        //seen on screen at all, because it piles energy into a channel already at the top of the ACES curve;
        //and the negative-ripple branch that REPLACES a ball's shading with a flat colour is a single uniform
        //per draw call, so it cannot carry one slot's own hue without per-instance data.
        //
        //What did not change is the CADENCE. The rate and the gate below are the ones #175 tuned, deliberately
        //kept: what was wrong with the mark was the channel, not its timing.

        /// <summary>
        /// The mark's strength at rest, 0…1. Where the ripple it replaced had to stay under the glare threshold
        /// to avoid bleaching the ball, this is <b>meant</b> to bloom — the colour is the signal, and a mark
        /// under the threshold is a faint ring nobody reads. <c>CannonRig</c> holds the radiance boost and the
        /// hue normalisation that keeps the bloom the round's own colour instead of white.
        /// </summary>
        private const float MUZZLE_GLOW_BASE = 0.62f;

        /// <summary>How far the breath swings either side of <see cref="MUZZLE_GLOW_BASE"/> — never to zero, so
        /// the round is never briefly unmarked, and never far enough to read as a fault.</summary>
        private const float MUZZLE_GLOW_SWING = 0.38f;

        /// <summary>
        /// How often it breathes. Deliberately its own rate: the balls' own heartbeat is <c>BallRenderSet</c>'s
        /// <c>PULSE_BEATS_PER_SECOND</c> and the landing ghost beats at <see cref="GhostBeat.HZ"/>, so this sits between
        /// them and on neither's harmonic — a marker that beat with the cluster would read as part of it, and one that
        /// beat with the ghost would pulse in lock with it (the same colour, the same clock, the same gate).
        /// </summary>
        private const float MUZZLE_MARK_HZ = 1.6f;

        /// <summary>
        /// What is left of <see cref="MUZZLE_GLOW_BASE"/> once precise aim is fully leaned in (#321) — the
        /// floor, never zero. The muzzle collar (the halo until #425) is the one place the <i>next colour</i> is
        /// stated in 3D, since #236's ruling is that a loaded round does not pulse on its own shading, so
        /// switching it off would take a signal away rather than move it. What lets it come down this far instead
        /// is that the HUD's magazine strip states the same colour in 2D and is on screen throughout: in this
        /// mode the collar may be a mark rather than an announcement.
        /// </summary>
        private const float MUZZLE_GLOW_ADS_STRENGTH = 0.3f;

        //⚠ #321'S OTHER HALF IS GONE WITH ITS SUBJECT (#425). The halo had to SHRINK in precise aim as well as
        //dim, because "a blooming, breathing ring four ball radii across covers the cells the player is leaning
        //in to read" — a disc anchored at the round and sized in ball radii sits over the field whatever its
        //brightness. The collar is on the GUN: a band round the tube's tip, the same size in every mode, and it
        //covers nothing the lens is leaning in to read. So MUZZLE_GLOW_ADS_RADII has no subject any more and is
        //not replaced by a collar equivalent. The strength damping below stays, because that half of the report
        //was about how loud the mark is and a mark on the gun can still be too loud.

        /// <summary>
        /// How strongly the muzzle collar glows this frame, or zero when no shot would leave the barrel at all —
        /// which <c>CannonRig.DrawMuzzleCollar</c> reads as "draw nothing", so the gate lives in one place.
        /// <para>
        /// The gate is <see cref="_previewBeamVisible"/>, which is exactly the question "would a shot leave the
        /// barrel this instant" — the ghost and the aim beam are drawn on the same answer, and it is refused on
        /// the same three things <see cref="Shoot"/> refuses on (a drop cinematic, a spent budget, a decided
        /// level). Marking a round the player can no longer fire would be the same broken promise the ghost was
        /// taken out of the ended level's frame for.
        /// </para>
        /// <para>
        /// On the <b>wall</b> clock, like the ghost's beat and the balls' own breath: it is a thing the round
        /// <i>is</i>, not something the session is doing, so it keeps breathing while a pause holds the frame.
        /// </para>
        /// </summary>
        private float MuzzleGlowStrength()
        {
            if (!_previewBeamVisible) return 0f;

            //⚠ THE BREATH IS DAMPED OUT BY THE LEAN, NOT SCALED WITH THE REST OF IT (#321), and the two halves
            //of the report are two different faults. "Too big" was answered by the halo's radius, which went
            //with the halo (#425, above); "too loud" is answered here, and what makes it loud is the MOVEMENT —
            //a mark that pulses at 1.6 Hz is the one thing in that frame the eye cannot put down, which is
            //precisely why the breath earns its place in the overview. Leaned in, the collar becomes a steady
            //glow: still there, still the round's colour, and no longer asking to be looked at.
            return MuzzleGlowAt(_preciseAim.Blend, WallClock);
        }

        /// <summary>
        /// The collar's strength at a lean and a wall-clock time: the breath and its damping, in one home so the front end's own
        /// gun (<see cref="MenuGun"/>, #1040) glows exactly as the played one does.
        /// </summary>
        internal static float MuzzleGlowAt(float lean, float wallClock)
        {
            float breath = MUZZLE_GLOW_SWING * (1f - lean) * MathF.Sin(MathHelper.TwoPi * MUZZLE_MARK_HZ * wallClock);

            return MUZZLE_GLOW_BASE * MathHelper.Lerp(1f, MUZZLE_GLOW_ADS_STRENGTH, lean) + breath;
        }

        /// <summary>
        /// The muzzle collar in the next round's colour (#425): the gun's own band of steel, glowing at
        /// whatever <see cref="MuzzleGlowStrength"/> says this frame. Drawn with the barrel, opaque, in the
        /// barrel's own pose - so the shape the player reads is the same ring foreshortened at every traverse
        /// and elevation, which is the whole of what this replaced a camera-facing billboard for.
        /// <para>
        /// Its strength comes down with the lean (#321) — a member of the group that consults the mode, with
        /// the aim beam's opacity and the crosshair's: one signal handed between two lenses rather than three
        /// things competing for the middle of the frame. (The halo it replaced also drew its reach in with the
        /// lean; a collar on the gun covers nothing the lens is reading, so that half is gone — see above.)
        /// </para>
        /// </summary>
        /// <remarks>A Cutter's collar is its accent (#820, #766), as its rays are: the colour it was dealt means nothing to a
        /// round that cuts instead of sticking, and a red collar under the rays told the player it was a red ball.</remarks>
        private void DrawMuzzleCollar(Matrix barrelWorld) =>
            Game.CannonRig.DrawMuzzleCollar(Camera, barrelWorld, Game.SceneEffectParams, LoadedTint(0),
                MuzzleGlowStrength() * (1f + CUT_CHARGE_COLLAR_FLARE * ChargeAtMuzzle));

        /// <summary>
        /// How charged the round at the muzzle is (#767, #1273), 0 unless it is a cutter or a rainbow ball the press has
        /// just turned: the Cut's charge for a cutter, the Prism's for a rainbow ball.
        /// </summary>
        private float ChargeAtMuzzle => _magazine.Slot(0).Kind switch
        {
            BallKind.Cutter => _cutStaging.Charge,
            BallKind.Wildcard => _prismStaging.Charge,
            _ => 0f,
        };

        //THE SPECIAL ROUND'S RAYS (#820). The owner met the wildcard in play and did not notice it was special: "whenever
        //I have any special ball loaded (even Cut), I want a strong rotating glow from the cannon, in rays". So a round
        //that is not a plain colour - the wildcard, the Cutter - is announced by a burst turning round the muzzle, on
        //top of the collar, which keeps saying the colour. See MuzzleRays for the shape and why it is bolted to the gun.

        /// <summary>
        /// How far the rays reach from the bore's axis in the overview, world units: three and a half times the collar's
        /// crest radius. 2.3 was tried first, and past the tube each ray was a stub (photographed, #820).
        /// </summary>
        private const float MUZZLE_RAYS_REACH = 3.0f;

        /// <summary>
        /// The reach once precise aim is fully leaned in (#321's lesson for anything at the muzzle: the lens is behind and
        /// above it there, and a burst its overview size would sit over the cells the mode exists to read).
        /// </summary>
        private const float MUZZLE_RAYS_ADS_REACH = 1.35f;

        /// <summary>
        /// The radiance at a broad ray's root before the sky's push (<c>CannonRig.CollarBrightness</c>, 1.0 at night to 1.6
        /// in daylight): over the glare's threshold, so the burst blooms, and short of the tonemap's shoulder, where a hue
        /// goes white (#478). 1.5 was tried first and both bursts came out white at the muzzle (photographed, #820).
        /// </summary>
        private const float MUZZLE_RAYS_RADIANCE = 0.9f;

        /// <summary>What is left of the rays' strength fully leaned in: a mark, no longer an announcement (#321).</summary>
        private const float MUZZLE_RAYS_ADS_STRENGTH = 0.25f;

        /// <summary>How fast the broad rays turn, radians a second: a turn in about nine seconds, a slow wheel and not a spinner.</summary>
        private const float MUZZLE_RAYS_SPIN = 0.7f;

        /// <summary>
        /// The rays for this frame, or nothing: only while a special round is in the bore and a shot would leave it this
        /// instant (<see cref="_previewBeamVisible"/>, the collar's own gate). On the wall clock, like the collar's breath:
        /// it is what the round is, so it turns on while a pause holds the frame.
        /// </summary>
        private void DrawMuzzleRays(in Matrix barrelWorld)
        {
            if (_muzzleRays == null || !_previewBeamVisible) return;

            BallKind kind = _magazine.Slot(0).Kind;
            if (kind != BallKind.Wildcard && kind != BallKind.Cutter) return;

            float lean = _preciseAim.Blend;
            float strength = MathHelper.Lerp(1f, MUZZLE_RAYS_ADS_STRENGTH, lean);
            float reach = MathHelper.Lerp(MUZZLE_RAYS_REACH, MUZZLE_RAYS_ADS_REACH, lean);

            //The Cut's charge flares the burst and throws it further for its second (#767), and the Prism's the rainbow's (#1273)
            float charge = ChargeAtMuzzle;
            strength *= 1f + CUT_CHARGE_RAYS_FLARE * charge;
            reach *= 1f + CUT_CHARGE_RAYS_REACH * charge;

            //The wildcard's burst is a rainbow, one hue a broad ray, because the ball counts as any colour; the shader
            //takes only the brightness of a rainbow's light. The Cutter's is its accent (#766) as the collar under it
            //states it (CannonRig.CollarHue): the burst is linear light, and the accent's authored sRGB handed over raw
            //read paler than the collar beside it (photographed, the review of #766)
            bool rainbow = kind == BallKind.Wildcard;
            Vector3 hue = rainbow ? Vector3.One : CannonRig.CollarHue(BasicEffectParamsProvider.CutterAccent);

            _muzzleRays.Draw(Camera, barrelWorld, Game.CannonRig.MuzzleFaceZ, Game.CannonRig.CollarRadius, reach,
                WallClock * MUZZLE_RAYS_SPIN, hue * (MUZZLE_RAYS_RADIANCE * Game.CannonRig.CollarBrightness * strength), rainbow);
        }

        #endregion

        #region The balls in the frame

        //The walk that gathers the structure, the shots in flight and the balls falling is ClusterCollector's
        //(see the field), and the neighbour-based ambient occlusion it shades them with — a ball buried in the
        //mass is darker than one on the outside, which is what makes the cluster read as one body rather than a
        //heap of spheres — is derived by BallRenderSet.OcclusionTarget, the only thing that can build that
        //vector at all. That is where this game's worst ball bug was: the direction is a SUM of unit vectors,
        //one per occupied neighbour, and this file handed it over undivided, so it was up to twelve times too
        //long, the shader's dot against it saturated over most of the ball and every surface ball wore a hard
        //black crescent instead of the soft inward shading. The division cannot be forgotten now, and it must
        //not be done a second time here.

        /// <summary>
        /// The loaded queue, drawn as real balls inside the bore so they show through the barrel's slot —
        /// the player reads the next colour off them. They take the barrel's own basis: drawn unrotated they
        /// would hold a fixed world orientation while the barrel tilts around them, which reads as each
        /// ball skewing in its slot.
        /// <para>
        /// Into the same open frame the cluster went into, through the same
        /// <see cref="BallDrawFrame.Add"/> — but the loop is this screen's own, because which colours are
        /// loaded, where the bore puts them and the cross-fade below are all questions about this game rather
        /// than about drawing a ball. Taken as <c>in</c> since the frame is a ref struct.
        /// </para>
        /// </summary>
        private void CollectMagazineBalls(in BallDrawFrame frame)
        {
            //Taken once per frame rather than per ball, so each slot's place is a multiply and an add. The queue
            //rides the barrel, recoil included: it sits in the bore, so it goes back with it — off the gun's own
            //stroke since #115 (Pose reads Cannon.DrawnMuzzlePosition), so the balls and the tube cannot
            //disagree. The pose also carries the barrel's own basis, and each slot's matrix takes it with the
            //translation written straight into its fourth row rather than multiplied in (see BorePose.SlotWorld).
            BorePose pose = _magazine.Pose(_cannon, Game.CannonRig.PivotToFrontBall);

            int shown = MagazineBallsShown;

            for (int i = 0; i < shown; i++)
            {
                //Every round lies turned in the bore so the slot shows its figure (#939, BorePose.LOADED_TURN), but for the
                //Cutter, whose saw keeps the barrel's own bearing (#767)
                Matrix world = pose.SlotWorld(i, out Vector3 position, barrelFrame: _magazine.Slot(i).Kind == BallKind.Cutter);

                //NO ball in the barrel carries a ripple any more (#236). Slot 0 used to breathe one — see the
                //region above for what that was for and why the channel was wrong — and the owner's ruling is
                //that no loaded round should pulse at all: whatever says "this one, right now" belongs beside
                //the ball, not on its shading. The muzzle collar does it (the halo until #425), and the strip in
                //the corner says it again in 2D. What is left here is the transmute's dither, which is a different thing entirely.
                const float mark = 0f;

                //And they do not breathe with the cluster either, which is the other half of that ruling and the
                //half the ripple could not carry (#252): the emissive heartbeat is a per-RENDERER uniform, so
                //"this ball is still" has to be a different DRAW rather than a value on the instance. That is
                //what `still` asks BallDrawFrame for. The owner's words, once the halo was in: it is enough that
                //the cannon's tip glows — so the loaded rounds radiate their colour steadily and the pulsing is
                //the gun's, in one place.
                const bool still = true;

                //Slot 0's world position, kept for the halo that was drawn later in the frame — stored rather
                //than recomputed from a second Pose() call, for the reason _previewMuzzle is. Nothing has read
                //it since #425 replaced the halo with the collar, which is drawn in the barrel's own pose.
                if (i == 0) _muzzleBallPosition = position;

                //A ball whose colour was eliminated from the cluster is re-coloured where it sits, and the two
                //colours cross-fade by dithering against each other: the new one arrives (negative) while the
                //old one goes (positive), and the two cuts are exact complements, so every pixel of the sphere
                //is written by exactly one of the two draws. Both stay in the opaque path — no sorting, no
                //muddy overlap. A settled ball is a single draw at zero, which clips nothing.
                //
                //The slot's Transmute counts DOWN from 1 (just re-coloured) to 0 (settled), so the dissolve's own
                //progress is its complement (TransmuteProgress). Feeding the countdown straight in runs the effect
                //backwards: the new colour arrives complete on the frame of the re-colour and the old one is never
                //seen at all.
                MagazineSlot slot = _magazine.Slot(i);

                //A ball in the barrel has nothing packed around it, so it carries the same unoccluded vector a
                //shot in flight does — off the one constant, rather than four literals written out here
                //Both halves of a transmute take the mark, or the muzzle round would flicker between marked and
                //plain across the dither's two complementary cuts while it re-coloured itself
                //A WILDCARD IS NEITHER OF THOSE CASES (#330): it is a crossing that never ends, and its two
                //colours are the game's rather than this slot's — so it is handed over as a kind and the render
                //set draws it, which is what keeps one description of a wildcard for the queue, the ball in
                //flight and the ghost alike. Checked first because a wildcard is never transmuted: the
                //transmute re-colours a slot whose colour has died, and a wildcard has no colour of its own to
                //lose.
                //And where the round stood when the motion blur's shutter opened (#402): carried back by the barrel it
                //rides. Handed to ONE draw of a crossing's two, so the motion record holds the ball once.
                Matrix shutterWorld = RoundShutterWorld(world);

                //And which round it is (#1382), the same through every slide up the barrel: both halves of a crossing
                //take it, so the two cuts of one ball roll one look
                float seed = _magazine.Serial(i);

                if (slot.Kind == BallKind.Wildcard || slot.Kind == BallKind.Cutter)
                {
                    //A cutter (#213) is drawn the same way and for the same reason - its look is the render set's, by kind
                    frame.Add(LoadedColour(i), position, world, BallRenderSet.UNOCCLUDED, 0f, mark, still,
                        slot.Kind, shutterWorld, seed);
                }
                else if (slot.Transmute > 0f)
                {
                    float progress = slot.TransmuteProgress;

                    frame.Add(slot.Type, position, world, BallRenderSet.UNOCCLUDED, -progress, mark, still,
                        shutterWorld: shutterWorld, seed: seed);
                    frame.Add(slot.FadingFrom, position, world, BallRenderSet.UNOCCLUDED, progress, mark, still,
                        seed: seed);
                }
                else frame.Add(slot.Type, position, world, BallRenderSet.UNOCCLUDED, 0f, mark, still,
                    shutterWorld: shutterWorld, seed: seed);
            }
        }

        #endregion

        #region The cluster profile

        /// <summary>
        /// Slots kept in <c>_profileBalls</c> beyond the field's own cell count, for the balls in the air that
        /// no cell holds. Only the shots can exceed the cells (a released group has already left the cluster
        /// array), and the kill plane culls a missed shot a beat after it passes — so this is far past what any
        /// fire rate can hold in flight at once. <see cref="AddBallsInFlight"/> bounds its write regardless.
        /// </summary>
        private const int PROFILE_FLIGHT_HEADROOM = 64;

        /// <summary>
        /// Builds the cluster profile the HUD draws as a side cut, from the live body poses and the ceiling's
        /// current state. Walks <see cref="_physicsBalls"/> exactly the way the loss check and the instance
        /// collection do — same null-check, same XZLevel sizing — so the cut's balls are the cluster the frame
        /// draws, this frame. Writes into the reused <see cref="_profileBalls"/> backing array and returns its
        /// occupied length through <paramref name="count"/>, so the caller can hand the HUD a span of exactly
        /// that — no per-frame allocation on the gameplay path.
        /// <para>
        /// The balls <b>in the air</b> are walked too, off <see cref="_shotBalls"/> and <see cref="_fallingBalls"/>
        /// — the two lists the cluster array by definition does not hold. Without them (#89) a shot was invisible
        /// on the panel for its whole flight and appeared only once it had attached, which is precisely the
        /// stretch the panel is worth watching: the panel's subject is where the glass stands against the
        /// cluster, and a ball on its way to becoming part of that is part of the answer.
        /// </para>
        /// </summary>
        private PlayHud.ClusterProfile BuildClusterProfile(out int count)
        {
            count = 0;

            //No session standing (the one frame the HUD draws over the fallback setting). count stays 0, so the
            //span built at the call site is empty by construction — and `new ReadOnlySpan<T>(null, 0, 0)` is
            //defined to return an empty span, so _profileBalls being null here is safe.
            if (_physicsBalls == null)
                return new PlayHud.ClusterProfile
                {
                    CeilingY = CeilingPlate.CentreYAbove(FIELD_TOP_Y),
                    TopY = CeilingPlate.CentreYAbove(FIELD_TOP_Y),
                    DeathY = CEILING_DEATH_Y,
                    HalfDepth = FieldHalfDiagonal(),
                    CameraRight = _gameplayCameraRight,
                };

            XZLevel size = XZLevel.FromArray(_physicsBalls);

            for (int level = 0; level < size.Level; level++)
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        PhysicsBall ball = _physicsBalls[x, z, level];
                        if (ball == null) continue;

                        //The drawn position — interpolated (#293) and render-offset included, the same position
                        //the instance collection draws, so a ball gliding into its cell glides in the cut too.
                        ball.InterpolatedPose(_renderAlpha, out System.Numerics.Vector3 interpolated, out _);
                        System.Numerics.Vector3 pose = interpolated + ball.RenderOffset;

                        _profileBalls[count++] = new PlayHud.BallMarker
                        {
                            World = new Vector3(pose.X, pose.Y, pose.Z),
                            Type = ball.Type,
                        };
                    }

            AddBallsInFlight(_shotBalls, letGo: false, ref count);
            AddBallsInFlight(_fallingBalls, letGo: true, ref count);

            return new PlayHud.ClusterProfile
            {
                CeilingY = _ceilingDescent.Y,
                CeilingFlash = _ceilingDescent.Flash,
                CeilingFeeding = _ceilingDescent.FlashIsFeed,
                TopY = _ceilingDescent.RestY,
                DeathY = CEILING_DEATH_Y,
                HalfDepth = FieldHalfDiagonal(),
                CameraRight = _gameplayCameraRight,
            };
        }

        /// <summary>
        /// Appends one list of loose balls to the profile: the shots still climbing at the cluster, or the balls
        /// the cluster has let go of on their way to the drain. Marked <see cref="PlayHud.BallMarker.InFlight"/>,
        /// which is what has the HUD draw them as rings rather than as cluster.
        /// <para>
        /// The bound is a guard and not an expectation: <see cref="_profileBalls"/> is sized at load with room
        /// for these (see <c>PROFILE_FLIGHT_HEADROOM</c>), so the check never fires — but the two lists are the
        /// one input to this walk whose length is not fixed by the field, and dropping a marker off the end of
        /// the panel is a far better failure than writing past the array.
        /// </para>
        /// </summary>
        /// <param name="letGo">True for <see cref="_fallingBalls"/>: the cluster let them go, so every one of them came
        /// down to where it is (<see cref="PlayHud.BallMarker.FromAbove"/>).</param>
        private void AddBallsInFlight(List<PhysicsBall> balls, bool letGo, ref int count)
        {
            for (int i = 0; i < balls.Count && count < _profileBalls.Length; i++)
            {
                PhysicsBall ball = balls[i];
                if (ball == null) continue;

                //A ball down on the scenery is out of the panel for good (#1343): it lies far under its floor, where the
                //panel culls it anyway, and up to SceneryLitter.CAP of them would take the headroom the falling ones need
                if (ball.GroundSeconds > 0f) continue;

                //Interpolated for the same reason as the cluster walk above (#293)
                ball.InterpolatedPose(_renderAlpha, out System.Numerics.Vector3 interpolated, out _);
                System.Numerics.Vector3 pose = interpolated + ball.RenderOffset;

                _profileBalls[count++] = new PlayHud.BallMarker
                {
                    World = new Vector3(pose.X, pose.Y, pose.Z),
                    Type = ball.Type,
                    InFlight = true,

                    //A cutter's dealt colour is never shown (#766): its ring is the Cutter's accent
                    Cutter = ball.Kind == BallKind.Cutter,

                    //Where it came from, decided once per ball rather than read off its velocity every frame (#822):
                    //a ball the cluster let go of always came down, and a shot once it has been above the death line,
                    //since one that missed is still in _shotBalls on the way back down. The panel's floor cull turns
                    //on it (#134)
                    FromAbove = letGo || ball.RoseAboveDeathLine,

                    //Going as the ball goes (#1191): zero on every shot and on every released ball still on its time
                    Vanish = ball.Vanish,
                };
            }
        }

        /// <summary>
        /// Half the field's diagonal in world units — the furthest a ball's projection onto the camera's right
        /// axis can reach from the centre, and so the span the HUD's horizontal axis maps across. The same
        /// footprint arithmetic <see cref="FitCannonAndGameCameraToLevel"/> uses to frame the field's corners.
        /// </summary>
        private float FieldHalfDiagonal()
        {
            if (_map == null) return 1f;

            float halfX = CeilingPlate.FootprintFor(_map.StageSizeX) * Constants.HALF;
            float halfZ = CeilingPlate.FootprintFor(_map.StageSizeZ) * Constants.HALF;
            return MathF.Sqrt(halfX * halfX + halfZ * halfZ);
        }

        #endregion
    }
}
