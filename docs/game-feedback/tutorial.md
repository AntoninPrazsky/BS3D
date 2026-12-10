# The tutorial: lessons, ladder and save

Part of [The game: feedback](../game-feedback.md). The card's look, device and detection: [the tutorial card](tutorial-card.md).

The first chapter teaches the game **as it is played**, one thing at a time, as a **card over the play HUD** (a keycap, mouse button or trigger, a line of what to do, a smaller line under it); an action lesson is joined by a word of praise when done. Teach **slowly** (a player buried in instructions stops reading), make it **fun** (not a manual), keep an **off switch**, on by default.

- `Game/Screens/Tutorial.cs` owns lessons, order and state and **draws nothing**; `PlayHud.DrawTutorial` draws; `GameplayScreen` feeds it events. Pinned by `TutorialTests` (the real class, walking the shipped set) and `TutorialCardLayoutTests`.
- The second chapter's first two levels teach the score (#666). The power-up cards (`prism`, `cut`): "The tools' cards" in `docs/game-session.md`.

## One thing a step, in plain imperatives (#930)

The owner: players have a short attention span, respond to quick clear instructions and do not enjoy deciphering text; the cards are for ordinary players, not for him or an agent. So:

- **A card says what to do, with the glyph for the hand in use, and nothing about why** (the Help page holds the why). The big line is one imperative ("Hold to look down the barrel", "Match three of a colour"); the small line, when there is one, is a limit or a how in a few words ("As often as you like", "Shoot beside two of the same colour", "Aim low to destroy a whole storey"). ⚠ The Cut's small line was its limit ("One cut a level") and two outside players called the tool useless: where a tool may be aimed and what it then does is the how, and the chip already shows the count (#692). A notice that is not an action (the glass, the line, the score) is one plain statement or an imperative in the same few words.
- **A card never asks two things.** One glyph names one control (or one pair of keys on one axis, A and D, W and S); the lines hold no second clause (no "and", comma, colon or dash joining two thoughts, no second sentence) and few words. `TutorialCopyTests` holds every instructing step of both hands to it, and fires on the strings it replaced. The kind cards (they say what a ball is, checked against the Help page by hand) are not steps; every other card is, the closing one included.
- **A card that has to ask two things is two steps** (`Definition.Second`). Today only the combination (`combine`, Diabolo): step one **"Hold to look down the barrel"** with the right button or left trigger (the same words as the precise-aim card, which taught it four levels before), step two **"Now walk the gun round"** with A D or the left stick sideways. The card **turns in place** to the second step when the hold has been kept 0.35 s and the first step has stood `STEP_MIN_SECONDS` (1.2 s, so a button already down cannot flash it by), with the chime and the whole card's kick; it is **praised ("Together!") and recorded when the second step is done** (the button and a movement on one frame, 0.35 s), and a card left half done times out unrecorded like any action. If the button is let go for `STEP_BACK_SECONDS` (0.5 s) the card goes back to step one, which is the one that says what to hold. The lesson's key is `combine`, unchanged, so a save that taught it before the split is not taught it again. The reel (`tutorial=demo`) shows each step for its clock.

## The ladder

Each lesson has the level it first becomes eligible at; the opener carries only the three that make the game a game. A lesson the player did not get to **follows them into the next level**, and into the next chapter, until the chapter's send-off has been read: deferred, never skipped. Past the second chapter nothing is offered (`Tutorial.TryPlace`; `TUTORIAL_CHAPTERS`, `UNCHAPTERED_LEVELS`).

"7 s" is `INFO_SECONDS`, "0.35 s" `HOLD_SECONDS`; the kinds are explained below. Action and informational cards show when the level opens (after the card before them).

| key | from level | kind | shown on / done when |
|---|---|---|---|
| `aim` | 1 · Pennant | action | aim travelled `AIM_TRAVEL` (~3.5°) |
| `fire` | 1 | action | a shot leaves the barrel |
| `match` | 1 | action | a landing scores |
| `lean` | 2 · Rainbow | action | precise aim held 0.35 s |
| `ceiling` | 2 | contextual | a *pressure* step of the glass (never a feed step); read 7 s |
| `line` | 2 | contextual | the floor alarm's net coming **on** (never a `lasers` run's pinned net); read 7 s |
| `traverse` | 4 · One | action | A/D or left stick held 0.35 s |
| `walk` | 5 · Pinwheel | action | W/S or left stick held 0.35 s |
| `combine` | 6 · Diabolo | action, **two steps** | step 1 precise aim held 0.35 s; step 2 precise aim AND A/D-or-W/S **together** 0.35 s (#460, #930) |
| `streak` | Gallery 1 · Heart | contextual | multiplier first above ×1 after a landing (the badge lights); read 7 s |
| `budget` | Gallery 2 · Smiley | informational, **the time bonus** since #1045: "Clear fast for a bigger bonus" over "The time bonus drains every second" (the key kept, so a player taught the unused balls' card is not taught again) | read 7 s |
| `linerule` | Saturn (chapter end −3) | informational | read 7 s; **the floor net blinks while it is up** ([the net is shown before it warns](ceiling-and-floor-alarms.md#the-net-is-shown-before-it-warns-933)) |
| `throwaway` | Amphora (chapter end −1) | informational, **armed again for its moment** | read 7 s, after `linerule`; again when the net is on and the bore has nowhere to score (#936) |

- **The closing cards are counted from the chapter's END** (`FromLevel` −3 and −1): a literal index drifted when the opening changed. The campaign opens on flat sheets (#603, "The flat opening" in `docs/formats-and-tools.md`), so walking the gun waits for **One**, the first level with a far side.
- **A short chapter crowds its cards rather than cutting any.** `line` says what to do in the moment ("Drop a group to lift the cluster"), `linerule` what to keep above ("Keep the cluster above the red line", the net blinking under it, and every level from it on opening with the emitters turning to their aim and the net lit for a moment): both stand. The `ceiling` caption is built per level from `ceilingStep`; a level whose glass holds still never arms it.
- **The score waits for the second chapter (#666):** under rules v2 the Meadow's gates ask a star and a half a level (`MinStarsAt`), and a clean clear earns two at up to twice par (ScoreSim's slow column), so the multiplier works unexplained. `streak` and `budget` sit on the Gallery's first two levels, **one idea a level**; a lesson names its chapter (`Definition.Chapter`). ⚠ `tutorial` (Force) on a Gallery level replays the first chapter's ladder first.

### The way out of Amphora (#936)

`throwaway` closes the first chapter's ladder on Amphora, the chapter's hardest level. It reads **"Fire a ball into empty space when stuck"** over "Wasting a ball is fine": one instruction, no glyph, the same words for both hands, held to the one-action rule like every instructing card. It replaced the send-off "That’s the basics — you know how to play" (#459), which arrived two levels after the line card it read as the tail of, said nothing new, and told a player whose cluster swings low nothing to *do* about it. A thrown ball forgoes the streak, not the level, and a newcomer holds on to every ball as if it had to count. The score is not taught until the second chapter (#666), so the card names no multiplier; the price is in the Help page (the ceiling section). The rules below still call the ladder's closing card the **send-off**.

- **Its moment (`Definition.Reprise`):** shown when the level opens, and **once more per attempt at the level** when the floor alarm's net is on, a shot is left and the round in the bore has nowhere to score. `GameplayScreen.UpdateLaserWarning` asks `Tutorial.ThrowAwayIsDue(netOn, boreCanScore)`, the bore's answer being `MatchReach`'s certain "none" (`RoundCanScore`, the Prism chip's question), so a wildcard or a cutter never counts and the card never says "throw it away" while a match is to be had. A `lasers` run's pinned net counts, so the moment can be photographed. It is armed only once the opening showing has been read (`_repriseWaits`), so the same card is never shown twice running; a Retry is a new attempt: it skips the opening and arms it at once, so a player who lost the level with the advice on screen meets it again the next time they are stuck.
- **Nothing is shown after it (#605):** a closing card followed by "The glass steps down every 7 shots" is a lie. `Tutorial.NothingAfterTheSendOff` queues any contextual lesson still untaught as a plain card **ahead** of it, **except `line`** (a warning about a moment, false at the start); after it nothing more is taught in the chapter, its own moment excepted. A fresh run's queue on Amphora: `… combine, linerule, ceiling, throwaway`.
- **It closes the first chapter's ladder only.** An owed lesson follows the player into the second chapter (`Tutorial.Eligible`): losing Amphora early means `linerule` and the closing card on Heart. **A later chapter's cards wait for an owed closing card.**
- **Old saves:** the first build's key, `graduated`, is the lesson's `LegacyKey`. A save that holds it counts as having been sent off, so nothing of the chapter is owed on its account and the Gallery's score is not held behind it, but the card itself is new: it is shown as Amphora's own on the next entry into the level and recorded under `throwaway` then.

## Three kinds of lesson, told apart by how they end

- **Action:** stays up until the game reports it done, then is **joined** by its praise word (*Nice!*, *Boom!*, *Perfect!*, *Sharp!*, *Smooth!*, *Closer!*, *Together!*): amber, the score's blurred halo and spring (`PlayHud.KickTutorial`), the rating's chime (`PlayStarEarned`). It **never blocks** and gives up after `ACTION_TIMEOUT` (22 s) **unrecorded**, returning next level.
- **Informational:** holds `INFO_SECONDS`, recorded as read.
- **Contextual** (glass, line, streak, the rainbow ball): armed at the level's start, shown when the event fires. It **interrupts** the card up (`StepAside`: back to the queue's front, unrecorded) and fires at most once a level.

### Praise: joined, held, and nothing already read moves

- ⚠ **Joined, with a minimum (#466).** The card used to *flip*, and the fastest-finished lessons are the first met (a nudge cleared the aim card in a fraction of a second). Now the instruction stands `MIN_READ_SECONDS` from arrival **whatever happens**, the praise holds `PRAISE_SECONDS` from the action, and the card leaves when **both** have run; the action is recorded, and chime and spring fire, on its own frame.
- **The praise goes under the detail** (a row above must be reserved from arrival, or shoves the instruction down).
- ⚠ **When the praise lands, nothing already read moves (#673).** Once it joined the block the card was centred and scaled as, so the block re-centred (17 to 48 px at 1080p), the bob stopped and the kick swelled everything. Now `TutorialCardLayout` lays the instruction out from glyph, caption and detail alone; the praise hangs under it and takes the kick **from the middle of its left edge** (a swell about its centre pushed *Together!* into the glyph's column) with its own strip clamp; the bob keeps its clock; an action done while the card is **still arriving** lets the arrival finish under the praise.

## What the save remembers (#715)

- A completed lesson is written at once to `PlayerProgress.Lessons` (`"lessons"`; an older build ignores it and teaches again) via `BS3DGame.RecordLessonTaught`, and is not offered again as owed.
- **Starting a level shows again the cards that level itself introduces** (`Tutorial.OwnLevel`), while the Tutorial row is on. **Once per entry:** a Retry or Restart remembers (`BuildLevel(index, retry: true)`, from `BS3DGame.RetryLevel` alone), every other start clears. A replayed closing card does not make the player "not yet sent off". **A replay writes nothing** (`Teach` records only what the save lacks, under the lesson's own key).
- **The Tutorial row under CONTROLS** (`GameSettings.Tutorial`) is read **every frame** (`BS3DGame.IsTutorialEnabled`; the page opens from the pause): off takes the card down at once, unrecorded; on resumes it. It hides cards and forgets nothing; **Reset progress** clears the record.

## A card for every kind, the first time it is met (#735)

- Eleven lessons (`Lesson.Kind…`, saved as `kind-bomb`, `-zap`, `-glass`, `-stone`, `-buckshot`, `-acid`, `-frozen`, `-infectious`, `-gravity`, `-heavy`, `-wildcard`; **stable names: a rename re-teaches every player**), each a shortened line of the Help page's entry checked against `BallKind.cs`.
- **They belong to no chapter** (`Definition.Kind`): `BeginLevel` gets the level's kinds (`kindsOnMap`, from `GameplayScreen.ReadKindsOnMap`) and queues a card for each not yet taught, **ahead** of the ladder's, on any level (the first is level 42's glass, the Silhouettes' Umbrella, #736), in campaign order (glass, buckshot, bomb, zap, stone). The send-off's rules are the ladder's alone (`OnLadder`). The wildcard's card is contextual, fired by the first wildcard in the bore's front slot; the Cutter is its tool card's.
- **The ball on the card is live** (a still would age as kinds are redrawn): `HUD_TUTORIAL_BALL` keeps a square where a keycap stands, `PlayHud.TryGetTutorialBall` hands its place to the next frame, `GameplayScreen.CollectTutorialBall` adds a ball `TUTORIAL_BALL_DEPTH` in front of the lens, after the shadow pass.
- ⚠ **It must go into the motion record, pinned** (`_motionPinnedBack`): left out, `MotionBlur.fx` gives an empty velocity pixel the camera's motion at the cluster's depth, and the ball smears while the text stands sharp.
- **Not done:** a LevelGen gate that a level introducing a kind introduces nothing else; the Help page and the cards are kept in step by hand.

## The precise-aim hint (#1012)

The game is faster and more fun from the lean, so a card says the lean is there: *"Hold to aim precisely"* / *"A close-up down the barrel"*, with the right button's glyph (*"Hold the left trigger to aim precisely"* on a pad, *"Right-click to aim precisely"* when precise aim toggles). Two doors put it up:
- **The misses** (the owner's rule, 2026-10-28): **when a shot makes no match more than twice, show the hint to aim with the right button.** The third shot in a row that drops nothing, fired **outside** precise aim.
- **The clock** (the owner's rule, 2026-12-07, #1332): **more than 10 s of play outside precise aim.** Looking at the island, the cluster and the gun from afar stays the player's to choose; the card only reminds, every 10 s of it, that in action play the eye belongs where the shot goes.

- **A hint, not a lesson** (`Definition.Hint`, `Lesson.AimHint`, key `aimhint`). It belongs to no chapter, like a kind or a tool card. It is **never written to the save**, so nothing retires it. `BeginLevel`'s `aimHintArmed` arms it on any level, and the session asks for it once the lean's own card has been taught (`Tutorial.HasBeenTaught(Lesson.LeanIn)`), so it never comes before that card, **and on every level past the ladder's two chapters** whether or not it was: the card is recorded only when the button is held, so a player who let it time out every time, the one the hint is for, never had it armed once the ladder stopped offering it. **`Trigger` leaves it armed**, so it comes back as often as it is due on the same level, but not while it is up or waiting its turn. It **waits behind a card already up** instead of pushing it aside. Holding the button completes it with *Sharp!*. Unheld, it goes after `INFO_SECONDS`, not after an action card's 22 s. The Tutorial row turns it off with the rest.
- **When it is due is `PreciseAimHint`'s**, pure and tested (`PreciseAimHintTests`).
  - **The misses.** The `MISSES_IN_A_ROW`th (3) unscored shot in a row fired outside the lean shows it. A shot that scores, or one fired from the lean, starts the count again: the player is matching, or already doing what the hint says. A shot counts as fired from the lean when precise aim's blend is at least `LEANED_BLEND` (0.5) as it leaves.
  - **The clock** (`NoteFrame`). More than `OUTSIDE_SECONDS` (10) of play with the blend under `LEANED_BLEND` shows it; a frame at or past it starts the clock again. **It starts with the level's first shot**: before it the player is reading the level, the look from afar the owner's note calls valid, and every scripted `shot=` capture past ten seconds would otherwise carry the card. It counts only while the card could come and the lean could be taken: the Tutorial row on, the hint armed, no card up or queued, the "fire" chip down (#925, one nudge at a time), no camera takeover or tour holding the release, the level undecided. Otherwise it **holds** rather than starting again, so a card or a drop cinematic at the ninth second does not buy ten more. A pause and the result page cover the screen, so they stop it too. It runs on the frame's real seconds (#1046).
  - **Showing it starts both counts again**, so the next showing needs a fresh run of misses or a fresh 10 s outside the lean. A player who stays in the overview sees it every 10 s of play plus the card's own time on screen (about 17 s apart, measured on Pendant). Each level starts both counts again too.
  - ⚠ The first rule (until 2026-10-28) waited for 25 shots without a 1 s hold of the button and showed the hint once a level. The owner leans now and then, so he fired miss after miss and never saw it: a dial that silences the hint for a player who uses the lean also silences it for every tester.
- **The doors:** both places a shot resolves call `GameplayScreen.OfferAimHint`, after the streak's break: `OnBallLanded` with whether the award scored, and `OnShotSpent`. It prints `[aimhint] shown at <s> s: 3 shots in a row outside precise aim dropped nothing` once a showing.
  The clock is stepped by `GameplayScreen.StepAimHintClock` once a frame, after the tutorial's own update, and prints `[aimhint] shown at <s> s: 10.0 s of play outside precise aim`.

## The dead weight's card (#1023)

A friend of the owner's saw the balls with pixels missing ([dead weight](dead-weight.md)) and could not tell what they were: the mark had been tuned three times for how it looks and never taught.

- **One card, the first time a ball comes to rest as dead weight** (and has not begun to dissolve away, #1191, which the map no longer draws as the card does): *"This ball is already shot down"* over *"It just hasn’t fallen yet"*. The ball itself stands where a glyph would, drawn as the map draws dead weight: an ordinary ball with `BallRenderSet.DEAD_DISSOLVE` of it dithered out, not breathing, **in the colour of the ball that fired the card** (`Tutorial.NoteDeadWeight`, `CardBallIsDead`).
- `Lesson.DeadWeight`, key `deadweight` (**stable**). It belongs to no chapter (`Definition.DeadBall`). It is armed on every level but the benchmark's until taught (`BeginLevel`'s `deadWeightArmed`), and is informational: it holds `INFO_SECONDS` and is recorded. It says what a ball is, so it is not an instructing card, though its words pass the one-thing rule.
- **It waits behind a card already up**, as the hint does, though the ball it is about may have dissolved away by the time it shows (#1191, [Dead weight](dead-weight.md#it-goes-after-its-time-1191)): the card draws its own ball.
- **The trigger** is `GameplayScreen.OfferDeadWeightCard`, asked every frame; the walk over the released balls is paid only while the card is armed. It fires on the first released ball of kind `Normal` whose `DeadWeight` has reached 1, about 1.15 s after it came to rest (the mark's hold and fade). Only an ordinary ball counts, because only those are dithered (`BallRenderSet.Route`): a stuck special keeps its own look. Never with the Tutorial row off (the card stays armed) or on a decided level. It prints `[deadweight] card fired at <s> s by a <colour> ball`.
- **The Help page says the same** on the Odd balls tab, after the two kinds the cannon holds, under a line of its own, with the same dithered ball (`OddBallCopy.DeadName`, `DeadText`).
