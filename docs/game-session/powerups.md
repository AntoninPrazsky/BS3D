# Power-ups: the Swap and the Cut

Part of [The game: a session](../game-session.md).

A **special ball is a map kind; a power-up is the player's E/R** (#213, #392). **The Swap is free and the Cut arrives with the Tower** (#1269, the owner's ruling of 2026-11-28): a swap a level was a thing to save and so a thing not used (a second outside player called it useless), and the Cut is first shown on a tall level, where a storey out of the working band drops the most. **There is no Brake** (#1272, the owner's ruling of 2026-11-30): a tool that lifted the glass back one step answered a threat no player felt (#1016), and nothing raises the glass within a level.

## The grants: one constant each, the campaign's shape

| Tool | Key | From block | Charges |
|---|---|---|---|
| Swap | E / pad X | `LevelSet.SWAP_FROM_BLOCK` (3) | **free**: the 1 of `SwapChargesAt` is what its chip stands on and is never spent (`PowerupKinds.Spends`) |
| Cut | R / pad right bumper | `CUT_FROM_BLOCK` (4, the Tower) | 1 a level (`CutChargesAt`) |

- Both are **0 in a set with no blocks and outside the set**. The grant is the campaign's shape, not a field of each level, so no level file changed, `LevelGen` writes nothing, and `ScoreSim` (which never uses them: the *least* helped player, the conservative side for a gate) is unaffected. One new tool per chapter (#705).
- `GrantPowerupCharges(index)` sets the charges at install (a retry is granted again). **A charge is never carried between levels** (`LevelRun`). `powerups=swap:3,cut:1` assigns over it. Whether once a level is the right price is a **play judgement**: the dials are the two constants.
- **`Activate` is the one contract**: a power-up is not a shot, never calls `ScoreKeeper`, never feeds the ceiling's cadence. `CanActivate` refuses with the gun's dry "no" (`PlayShotRefused`) and keeps the charge. Scripted: `swap=`, `cut=` (`<t1,...>`, through the very call the key makes).
- **Taught where the chip first stands** (#705): two chapterless `Tool` lessons in `Tutorial`, queued as the level opens. A chip dims to 42 % when spent ("Cut used") and is never removed (a vanished chip reads as a fault).
- **A `PowerupKind`'s value is an index** into the run's charges (`LevelRun.PowerupCharges`), so the values run without a gap.

## Swap

Exchanges the muzzle slot with the one behind it: no ball, no budget, no ceiling, **and no charge** (#1269): `Activate` spends nothing for it, so the chip never reads "Swap used" and a second press in one level trades the rounds back. What the queue still asks is that one of the next two rounds is played. `Magazine.SwapSlots(a, b, crossFade: true)` exchanges the slots at once, then each dissolves into its new colour over `Magazine.SWAP_FADE_SECONDS` (plain rounds only): what the strip's discs show. **In the bore the two rounds are seen to slide through each other** along it, smeared, under the dither's heaviest cross-fade, with the Swap's own whoosh from the muzzle (#871, [The Swap passes the rounds through each other](../game-feedback/swap-effect.md)); that picture changes nothing here, and a shot fired mid-swap leaves at once as the round now at the muzzle.

**Its chip points at the cure** (#845): while a streak runs, the round in the bore has nowhere to score and the round behind has somewhere, it flashes "Swap · keep ×3" ([the chips](../game-feedback/hud-magazine-and-muzzle.md#the-power-up-chips)). A swap that would load a second round with nowhere to score is no cure, so the chip stays dark then.

## Cut (the cutter round)

**`BallKind.Cutter` is the second shot-only kind**, the wildcard's twin: `BallKinds.InCluster` refuses it (a hanging cutter is unmatchable and no shot could remove it).

- **`Activate`** turns the muzzle round into a cutter (`Magazine.SetKind`). **Refused, charge kept, when the round is already a cutter, is a wildcard or no shot is left.** Fired it is an ordinary shot: spends a ball, counts for the ceiling cadence, takes the streak by the usual rule.
- **It destroys the struck ball's whole STOREY** (#692, the owner's rule: *only the attached balls*, `CutBall` floods the struck level over its neighbours so a separate clump on it stays), then `ResolveDisconnected` drops whatever hung on nothing. The storey scores as **destroyed**, the fall as orphans, a bomb in the storey goes off **after** the walk. **Anything can be cut, the rock included.** A single ball never paid (every ball hangs by up to twelve neighbours).
- ⚠ **At most the lower half of the cluster** (the owner's verdict 2026-10-07; `CutReach.IsProtected`): the struck storey and every one under it may be no more than half the storeys the cluster hangs through. Unguarded, a top-storey strike dropped the whole cluster on most levels. A protected aim is **refused**, as an aim past the elevation clamp was until #1008: `_cutterRefused` from the beam's own hit, `AimStrain` blinks the marks red, `Shoot` gives the dry "no". The protection is asked **at the trigger**, not off the preview (solved a frame before the input); a flight straying into a protected storey takes **only the ball it struck** (`DestroyBall`).
- **It looks like what it does** (#766): a dark steel ball with a circular saw through it, the saw seen face-on (its teeth glowing round a hub on the ball's face, the blade's own teeth round its outline), turning slowly in the bore and faster in flight; in `BasicEffectParamsProvider.CutterAccent`, white-hot, which the strip's disc, the beam, the collar, the rays, the smear, its ring on the cluster profile and its award's number all take ([Special ball kinds](../rendering/ball-kinds.md#the-cutter-cutter-766)). ⚠ Never the zap's look, which it wore first: a player who knows the zap reads a dark ball with arcs as one, and a zap removes a colour.
- **The cutter** is nudged down at `CUT_DROP_SPEED` (at the gun's speed it would plough through the hole), marked loose, listed **before** the cut (the drop cinematic's subject is the last `Released.Total` entries) and **retired on the step it struck** (#823).
- **Using it is a moment** (#767): the round charges in the bore (its saw spins up, its light surges, a rising charge sound, a rising hold under both triggers), the lens pinches as it leaves, the strike is a white-hot slash through the storey with sparks, a slice that rings and a knock, and what it freed falls at full speed with its cut face glowing (no slow motion: the game always runs in real time, #1046). A cut that freed nothing is the severing alone. See [A cut is made](../game-feedback/cut-staging.md).
- **The preview brightens what would be taken** (`CutReach.Measure`, per frame): `PhysicsBall.CutPreviewGlow` rides the ripple's channel, ⚠ which the ceiling's alarm wave shares and **always outranks**. **While a cutter is loaded the aim ghost is hidden** (it would show a cell that will not be there); the beam and crosshair stay (`CutterLoaded`).
- A cut pays only on spindly designs ("What one cut lets go" in `docs/formats-and-tools.md`, `LevelGen --cuts`).
