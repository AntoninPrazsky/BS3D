# Glossary: one name for each element of the game

What the owner writes in Czech (a dash: none of his notes names it), the one English word the game's texts and these documents use, and what the word
covers. A text a player reads uses the English column. Code identifiers and file names are named where they differ and
keep their names. An element with no chosen name yet gets a row marked **Open** with its candidates, for the owner to
choose from; until he does, a text follows the words the texts around it already use.

## The setting

| Czech | English | What it is, and is not |
|---|---|---|
| síť | **the net** | The loss boundary: the cluster has to stay above it, and three seconds under it (`ClusterHang.BELOW_LINE_GRACE`) lose the level. One element in all its parts: the laser net over the island (`LaserGrid`), the four projectors in the funnel (`LaserEmitters`) and the red mark at the bottom of the panel on the left. **The death line** (`ClusterHang.DEATH_Y`) is its height, the number the rule compares a ball's centre with: a word for code and measurements only, as are the *line* in older identifiers (`LineAlarm`, `LineLossCinematic`) and the *floor alarm*, the net lit as a warning. Never a "line" in a player's text; `PlayerTextNamesTests` holds that. |
| ostrov | **the island** (`ArenaIsland`) | The stone disc in the middle of every scene, which the cannon drives round. "Arena" is the island with its funnel as one piece of the setting (the Testbed's `arena=`), not the scene round it. |
| strop, sklo | **the glass ceiling** (`Ceiling`, `CeilingPlate`, `CeilingDescent`) | The glass plate the cluster hangs from, which steps down. Said whole at each naming, a pronoun after it: never *the glass* alone, which is also a kind of ball, and never *the ceiling* alone, since a cave and a tent have one of their own. The bare words are still met in the code's names and comments and in these documents. `PlayerTextNamesTests` holds the player's texts to it. |
| trychtýř | **the funnel** (`FunnelPhysics`, `ArenaIsland`) | The glass cone in the middle of the island, down which balls fall out of play, with the net's projectors in its mouth. No player's text names it. *Drain* is its older name, still met in code (`DrainGlass`, `CANNON_DRAIN_CLEARANCE`), in these documents and in a file's name ([The drain funnel](scenes/drain.md)). |
| dělo, kanon | **the cannon** (`Cannon`, `CannonRig`) | What fires the balls, with its carriage and magazine; not the net's projectors. *Gun* is its older name, still met in code (`GunPass`, `MenuGun`, the `menugun=` argument) and in most of these documents, never in a player's text: `PlayerTextNamesTests` holds that. |
| scéna | **scene** (`SceneKind`) | One of the settings round the island, as the menu's *Scene* lists them. *Backdrop* is the code's word for the class that draws one (`Backdrop`) and no player's word. |

## The balls

| Czech | English | What it is, and is not |
|---|---|---|
| cluster | **the cluster** | All the balls hanging together from the glass ceiling, a shot one included once it sticks. Not a **group**, which is three or more of one colour touching: what a match takes off. The physics mirror of the cluster (`PhysicsBall[,,]`, `BallsConstraintsBuilder`) is called the *structure* in code and is no player's word. |
| patro | **storey** | One horizontal layer of balls, what a Cutter takes. The code calls the same thing a *level*, the third index of the grid (`[x, z, level]`): in prose it is a storey. |
| hrací plocha | **the field** | The volume of the grid a level is played in, wider and deeper than the balls it starts with. Its width and depth are called the *stage* in the net's and the level generator's notes. |
| zásobník | **the queue** (`Magazine`) | The balls waiting to be fired, shown at the bottom right and in the cannon's tube (the *magazine* is that tube and its class). The number left is **balls left**, at the bottom left; *budget* is the level rule behind it. |
| speciální kuličky | **special balls** (`BallKind`) | The balls in a cluster that do not behave as plain colours do. Not a power-up; the two balls the power-ups load, the rainbow ball and the Cutter, stand beside them on the Help page's SPECIAL BALLS. *Odd balls* is the older name, still met in code (`OddBallCopy`), never in a player's text: `PlayerTextNamesTests` holds that. |
| skleněná kulička (Glass) | **Glass, Stone, Frozen, Infectious** (`Transparent`, `Rock`, `Frozen`, `Infectious`) | The Help page's names for four kinds; the owner's notes name only the first. A card may describe one in plain words (*ice*, a *sick ball*) but gives it no second name. |
| duhová koule, chameleon | **the rainbow ball** (`BallKind.Wildcard`, `WildcardCycle`) | A round that cycles colours and takes the one that completes a group. *Wildcard* is the code's word. |
| power-up | **power-up** (`PowerupKind`) | A charge the player spends on the round in the cannon: **Prism** and **Cut**. Not a ball in the cluster, and never sharing a word with one. |
| Prism | **Prism** | The power-up that turns the round into a rainbow ball. |
| Cut | **Cut**; **Cutter** | **Cut** is the power-up, **Cutter** the ball it loads, which takes a whole storey (`BallKind.Cutter`). |
| sestřelená kulička | **shot down** | A ball nothing holds up any more that has not left yet. The code's *dead weight*. |

## Levels and play

| Czech | English | What it is, and is not |
|---|---|---|
| level | **level** (`Level`, an entry of `LevelSet`) | One puzzle: its map, scene, sky, weather and rules; what is cleared or lost. Not the grid's `level` index (a storey). |
| mapa | **map** (`BallsMap`) | The stored arrangement of balls a level starts from: the word of the code, the file formats and the editor. What hangs in the game is **the cluster**, also where the owner's note says *mapa* for it ("velká část mapy"). |
| kapitola | **chapter** (`LevelSet`'s *block*) | Ten levels in one scene. The Extras' unfinished chapters are chapters too and are not part of the campaign. *Block* is the code's and the set file's word and no player's. |
| kampaň | **the campaign**; **Extras** | The chapters that are the game. Extras holds what is not part of it, the unfinished chapters among it. |
| 2D náhled | **the panel on the left** (`PlayHud.DrawClusterProfile`) | The flat side view of the field at the left edge of the screen: the glass ceiling, the balls and the net at its foot. *Side cut* and *cluster profile* are these documents' and the code's words for it. |
| — | **a step** (`CeilingDescent`) | The glass ceiling moving: down as pressure (red), and on a tall level down after what was cleared (blue). |
| — | **the aim beam** (`AimBeam`) | The dashed line from the cannon along its aim. Not the **landing preview**, the pulsing ball where the shot will stick (the *ghost* in the code and some documents). |
| přesné míření | **precise aim** (`PreciseAim`) | The view along the barrel while its button is held. *Lean* is the code's word, *ADS* shorthand in notes. |
| násobitel skóre | **streak** | Matching shots in a row, and the multiplier they build. |
| pohár, hvězdičky | **cup**, **stars** (`Trophy…`) | A cleared level's one to four stars and the cup that shows them. *Trophy* is the code's word. |
