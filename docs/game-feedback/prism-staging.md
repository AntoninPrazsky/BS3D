# The Prism is a moment

Part of [The game: feedback](../game-feedback.md).

Using the Prism is staged as the Cut is (#1273, the owner's ruling of 2026-11-30: "an effect like the Cut's, but a rainbow one, plasma at the impact"): the press, the flight and the impact, each seen and felt. The rules of the tool (what it turns the round into, its charges, when it is refused) are in [Power-ups](../game-session/powerups.md#prism-the-rainbow-ball). ⚠ **Nothing of it slows the world** (#1046), nothing eats an input, and the press holds nothing back: the round can be fired at any moment of it.

The pieces: `Game/Effects/PrismStaging.cs` holds the session's state of the two beats on the wall clock, `PrismBeats` the impact's figures as pure functions of its age, `Blasts`' third style the impact's picture (its slot's age and light in `BlastSlots`, which has no device). **The press belongs to the tool; the flight and the impact belong to the ball**, so a rainbow ball a level deals (`wildcardEvery`) pinches the lens and bursts the same, with no charge at the muzzle.

## The beats

| Beat | Clock | Picture | Sound | Hand |
|---|---|---|---|---|
| **Press** (E) | wall | The round in the bore becomes the rainbow ball; the rainbow rays round the muzzle flare and reach further and the collar flares, over the Cut's own charge curve (`CutBeats.Charge`, `CUT_CHARGE_*`); the Prism chip flares, its halo turning through the spectrum | The Cut's **charge**, from the muzzle | The Cut's hold rising under the charge and its click on both triggers at the top (`CutRumble.Charge`) |
| **Flight** | wall | The lens pinches by `CutBeats.PINCH`, as a cutter's flight does | The shot's own | The shot's own |
| **Impact** | world | `Blasts.Prism`: a short white flash, the **plasma**, the **motes**, a light on the balls round it that turns through the spectrum; the camera heaves a little (`PRISM_RUMBLE` + `PRISM_RUMBLE_GROWTH` × size); the award waits half the plasma's life (`AwardZoom.PRISM_WAIT`, 0.55 s), since born at once it stood zoomed to its largest exactly over the burst | The Cut's **slice**, from the cell, in place of the landing's note | The landing's own tap and release |

- **The size of an impact** is `PrismBeats.Size`: the release rumble's logarithm of what the landing let go (`LandingRumble.Size`), as a cut's is. A rainbow ball that completed nothing still bursts, at the smallest size: the landing is the event.
- **The sounds are the Cut's for now**, by the owner's word ("the sound may be the Cut's for now"). A charge and an impact of the Prism's own are owed.
- **The charge shares the Cut's curve on purpose**: the charge sound tops out at `CutBeats.CHARGE_SECONDS`, and the rays' flare, the pad's click and that sound land on one beat only while the two share it.

## The burst

The impact's figure is `Blast.fx`'s **prism style** (`BlastShape.z` 2), in the blasts' one buffer and one draw, beside the bomb and the blade. Its lifetimes are `PrismBeats`' (`FLASH_SECONDS` 0.28, `PLASMA_SECONDS` 1.1, `SPARK_SECONDS` 0.95), which both `Blast.fx` files repeat and a test reads back.

- **The flash** is white for an instant and a hue after it, under a bomb's size and at a small share of its brightness (`PRISM_FLASH_GAIN`). It is the one part wide enough to hide the cell, and what the player has to see there is the ball taking its colour.
- **The plasma** stands in the fireball's place: a starburst whose broad rays run out from the impact (`PRISM_RAYS`), with bright filaments, the ridges of two drifting noises, winding through and across them. **The hue runs out from the impact**, the whole spectrum once from heart to rim (`PRISM_BANDS`), as light leaves a prism in bands; the angle and a noise only twist the bands, and the bands turn with time. Its outline is torn by noise and it parts into rags as it thins, the fireball's way: nothing here is a circle (#389, #640). Its heart is hollow, more so as it ages (`PRISM_HOLLOW`), so the landed ball shows through the middle of it.
- **The motes** are thrown every way like a bomb's sparks, twice as many (part 3, the buffer's second run, drawn while a blade or a prism burns: `BlastSlots.AnyExtraSparks`), each keeping one hue all its life, lighter than fragments (less drag, a quarter of the gravity) and nearly three times a spark's size.
- **Its light** is the blasts' one `SceneLights` slot (`PrismBeats.LightColour`): it turns through the spectrum as it fades over `LIGHT_SECONDS` (0.8 s), with three tenths of white in it so that a ball of any colour is lit by every hue, and is never under half strength however little the landing let go.
- **Pulled towards the lens by its whole radius**, as the flash is: a rainbow ball lands on a cluster's face, and at the fireball's half radius the balls round the cell hid most of the plasma.
- **Skippable**, as a blade's picture is: a shot that leaves while it burns plays the rest of it `CutBeats.HURRY_RATE` times as fast (`Blasts.HurryBlades`).

⚠ **Every radiance of the prism is a little over 1, where a bomb's and a blade's are 5 to 16.** A hue driven far over the glare's threshold reaches the tonemap's shoulder and comes out white (#478, and the muzzle rays' own note): at 3.6 for the plasma and 8 for the motes the whole burst was a white bloom with pastel specks in it. The burst is additive, so over a bright cluster in daylight it still reads paler than the muzzle rays do against the sky.

⚠ **Three things each made the heart white, and each is switched off at the birth**: the hue turned by the angle alone put every hue at the centre, where the glare summed the pinwheel (so the hue runs outward); two hundred motes are born at one point (so a mote lights up as it leaves, `PRISM_SPARK_RAMP`); and the plasma at its smallest has its bands closest together (so it comes up over its first fifth, under the flash, `PRISM_PLASMA_RAMP`).

**The Potato path** draws the same through GamePi's `Blast.fx` port, where the style is a second 0/1 weight beside the blade's. It has no rays at the muzzle, as before, so the press there is the ball changing, the collar and the chip.

## Looking at it

- A capture run is the way, since its clock is the game's: `capture=<folder> capturefrom=22.4 captureseconds=1.6 capturehud captureaim level=Column prism=20 fire=22.5 quality=high` films the first press's impact on the Tower's first level (the ball lands about frame 11 of the 96). `capturefrom=19.9 captureseconds=1` films the press. `prism=` presses the key at those seconds; a fourth press on a level of three is refused, as a player's is.
- `cutshot=<s1,...>` saves the frames at those seconds after a rainbow ball lands, as after a cutter strikes.
- Each use prints `[prism] press: the round in the bore is a rainbow ball, <n> left; ...` and `[prism] impact: landed as <colour>, released <n>, size <s>`.
