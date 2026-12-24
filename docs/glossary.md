# Glossary: one name for each element of the game

What the owner writes in Czech (a dash: none of his notes names it), the one English word the game's texts and these documents use, and what the word
covers. A text a player reads uses the English column. Code identifiers are named where they differ and keep their
names. A row marked **Open** has no chosen name yet: its candidates are listed, and until the owner chooses, a text
follows the words the texts around it already use.

## The setting

| Czech | English | What it is, and is not |
|---|---|---|
| síť | **the net** | The loss boundary: the cluster has to stay above it, and three seconds under it (`ClusterHang.BELOW_LINE_GRACE`) lose the level. One element in all its parts: the laser net over the island (`LaserGrid`), the four projectors in the funnel (`LaserEmitters`) and the red mark at the bottom of the panel on the left. **The death line** (`ClusterHang.DEATH_Y`) is its height, the number the rule compares a ball's centre with: a word for code and measurements only, as are the *line* in older identifiers (`LineAlarm`, `LineLossCinematic`) and the *floor alarm*, the net lit as a warning. Never a "line" in a player's text; `PlayerTextNamesTests` holds that. |
| ostrov | **the island** (`ArenaIsland`) | The stone disc in the middle of every scene, which the cannon drives round. "Arena" is the island with its drain and glass as one piece of the setting (the Testbed's `arena=`), not the scene round it. |
| strop, sklo | **Open: the glass / the ceiling** (`Ceiling`, `CeilingPlate`, `CeilingDescent`) | The glass plate the cluster hangs from, which steps down. Not the Glass ball. *The glass*: every player's text says it (the Help tab THE GLASS, the cards, the website) and it is what one sees; against it, a kind of ball is also called Glass. *The ceiling*: the owner's *strop* and every code name; against it, the indoor scenes have roofs of their own. |
| trychtýř | **Open: the funnel / the drain** (`FunnelPhysics`, `ArenaIsland`) | The glass cone in the middle of the island, down which balls fall out of play, with the net's projectors in its mouth. No player's text names it. *Funnel*: its shape, the owner's *trychtýř*, the physics class. *Drain*: what it does, the name of its document (`docs/scenes/drain.md`). *Both, each with one meaning*: the funnel is the glass cone, the drain the whole opening with its rim and pit. |
| dělo, kanon | **Open: the cannon / the gun** (`Cannon`, `CannonRig`) | What fires the balls, with its carriage and magazine; not the net's projectors. *Cannon*: the Help page's first sentence, the website, the loading screen, the class. *Gun*: the tutorial's cards, the list of controls, most of these documents. |
| scéna | **scene** (`SceneKind`) | One of the settings round the island, as the menu's *Scene* lists them. *Backdrop* is the code's word for the class that draws one (`Backdrop`) and no player's word. |

## The balls

| Czech | English | What it is, and is not |
|---|---|---|
| cluster | **the cluster** | All the balls hanging together from the glass, a shot one included once it sticks. Not a **group**, which is three or more of one colour touching: what a match takes off. The physics mirror of the cluster (`PhysicsBall[,,]`, `BallsConstraintsBuilder`) is called the *structure* in code and is no player's word. |
| patro | **storey** | One horizontal layer of balls, what a Cutter takes. The code calls the same thing a *level*, the third index of the grid (`[x, z, level]`): in prose it is a storey. |
| hrací plocha | **the field** | The volume of the grid a level is played in, wider and deeper than the balls it starts with. Its width and depth are called the *stage* in the net's and the level generator's notes. |
| zásobník | **the queue** (`Magazine`) | The balls waiting to be fired, shown at the bottom right and in the cannon's tube (the *magazine* is that tube and its class). The number left is **balls left**, at the bottom left; *budget* is the level rule behind it. |
| speciální kuličky | **Open: odd balls / special balls** (`BallKind`) | The balls in a cluster that do not behave as colours do. *Odd balls*: the Help tab ODD BALLS and the website. *Special balls*: the code, these documents, the owner's *speciální*. Not a power-up. |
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
| mapa | **Open: map / cluster / layout** (`BallsMap`) | In code, formats and the editor a *map* is the arrangement of balls a level starts from. The owner also writes *mapa* for the shape as it hangs in play ("velká část mapy"). *Map for the file, cluster for what hangs*: what the code and the player's texts do now. *Map for the hanging shape, layout for the file*: the owner's use, a rename in documents only. |
| kapitola | **chapter** (`LevelSet`'s *block*) | Ten levels in one scene. The Extras' unfinished chapters are chapters too and are not part of the campaign. *Block* is the code's and the set file's word and no player's. |
| kampaň | **the campaign**; **Extras** | The chapters that are the game. Extras holds what is not part of it, the unfinished chapters among it. |
| 2D náhled | **the panel on the left** (`PlayHud.DrawClusterProfile`) | The flat side view of the field at the left edge of the screen: the glass, the balls and the net at its foot. *Side cut* and *cluster profile* are these documents' and the code's words for it. |
| — | **a step** (`CeilingDescent`) | The glass moving: down as pressure (red), back up after a clear on a tall level (blue). |
| — | **the aim beam** (`AimBeam`) | The dashed line from the cannon along its aim. Not the **landing preview**, the pulsing ball where the shot will stick (the *ghost* in the code and some documents). |
| přesné míření | **precise aim** (`PreciseAim`) | The view along the barrel while its button is held. *Lean* is the code's word, *ADS* shorthand in notes. |
| násobitel skóre | **streak** | Matching shots in a row, and the multiplier they build. |
| pohár, hvězdičky | **cup**, **stars** (`Trophy…`) | A cleared level's one to four stars and the cup that shows them. *Trophy* is the code's word. |
