# What each tier draws

Part of [The game: shell](../game-shell.md). The preset table and how a tier is chosen: [The quality tier](quality-tier.md).

A tier is one value (`BS3DGame._quality`), one row of `QualityPreset.Presets` and one derived rule, `QualityLevels.DropsSceneDetail` (`Low` and `Potato`); `BS3DGame.ApplyQuality` writes them out. **Potato is not a lower row but another renderer**, chosen when the process starts (`BS3DGame.PotatoPath`): it has no shadows, no glare and none of the other passes of `PostProcessPipeline`, and draws the scenes in its own simplified form (`PotatoBackdrop.For`). A phone starts at `Medium` and has no `Ultra`, its `High` runs without supersampling and without what is marked *not on a phone*, and no tier of it takes multisamples (`PhoneTiers`, `GraphicsSupport`). **A change to what a tier draws changes this table in the same commit.**

In three steps of the desktop: `Medium` adds to `Low` the full scene programs, the sun's shadows, the country out to the horizon (the Desert and the Outback have it at `Low` too), tufts and leaves, the meadow's insects and standing flowers, the Forest's snags and logs, the Outback's small red stones, the Volcano's village and woods, the glass ceiling's refraction, motion blur and window frames; `High` adds supersampling, the fine models and planting, the meadow's grass blades and detailed insects, clouds as volumes, the cities' window reflections and worn metal; `Ultra` adds only a shadow map twice the size and detailed trees farther from the lens.

**Living things and objects are drawn from `Medium` at the latest, in every scene** (the owner's rule, 2026-12-24, #1420): a butterfly, a beetle, a bale or a boulder is a thing a player sees to be missing, so a tier may draw it more simply, and `Medium` does not leave it out. `Low` keeps what it has. `High` adds fineness only: fine models and planting, standing grass, pollen, shafts of light, clouds as volumes, reflections, wear. So a new living thing or object comes with a simple form for `Medium`, as the meadow's insects have. Where `High`'s own mesh is cheap enough, `Medium` draws that one: the Forest's snags and logs and the Outback's small red stones (#1439) and the Volcano's broadleaves (#1446) are the same meshes on the two (`ObjectsFromMediumTests`). What still starts at `High` with nothing in its place on `Medium`, in all twenty-one scenes, is read as fineness and not as an exception:

- **light, wear and relief of the ground**;
- **more of a kind `Medium` already draws**: the Forest's denser wood (400 more trees and 128 young spruces to its 240, 40 more boulders to its 60, 15 more stumps to its 35), the Cavern's short formations (the stalactites under 8 units and the stalagmites under 4.8) and the Sea's spray;
- **planting among what stands, and what seats it**: the meadow's blades, the Forest's undergrowth (60 young broadleaves, 90 hazels and the ferns) and the roots and banked litter at the feet of its trees.

The question the rule answers (#1420) left detailed models and dense planting to `High`, and named the Cavern's short stalactites in an option the owner did not take.

## The switches

A dash in the Potato column: the switch draws nothing on that path.

| switch | Potato | Low | Medium | High | Ultra | what it does | set in |
|---|---|---|---|---|---|---|---|
| `SceneDetail` | – | reduced | full | full | full | full or reduced scene programs; shadows; the far country; tufts and leaves | `BS3DGame.ApplyQuality` |
| `SurfaceDetail` | – | reduced | full | full | full | the fine relief of the island's stone | `BS3DGame.ApplyQuality` |
| `FineMeshes` | – | no | no | yes | yes | fine meshes and planting, the meadow's blades, pollen and detailed insects, clouds and fires as volumes | `BS3DGame.ApplyQuality` |
| `FarDetail` | – | no | no | no | yes | detailed trees farther out (Aurora, Forest, Savanna, Tropical) | `BS3DGame.ApplyQuality` |
| `SupersampleFactor` | 1 | 1 | 1 | 2 (phone 1) | 2 | the scene's resolution per axis | `BS3DGame.ApplyQuality` |
| `MsaaSamples` | 0 | 2 (phone 0) | 4 (phone 0) | none taken | none taken | edge antialiasing; a supersampled target takes none, nor does a phone's | `BS3DGame.ApplyQuality`, `GraphicsSupport.MultiSamples` |
| `ShadowMapCap` | – | no map | 2048 | no cap | no cap | the largest sun shadow map | `BS3DGame.ApplyQuality` |
| `ShadowMapScale` | – | no map | 1 | 1 | 2 | multiplies the shadow map | `BS3DGame.ApplyQuality` |
| `CeilingRefraction` | – | no | yes | yes | yes | the glass ceiling bends what is behind it | `BS3DGame.RefractsCeiling` |
| `MotionBlur` | – | no | yes | yes | yes | motion blur; the player can turn it off | `BS3DGame.MotionBlurActive` |
| `CityReflections` | – | no | no | yes (not on a phone) | yes | windows mirror the towers across the street | `BS3DGame.ApplyQuality` |
| `HorizonShimmer` | – | no | no | yes (not on a phone) | yes | heat shimmer on the horizon (Outback) | `BS3DGame.ApplyQuality` |
| `MetalWear` | – | no | no | yes (not on a phone) | yes | wear on the cannon and on the net's projectors | `BS3DGame.MetalWorn` |
| `FacadeGrainStrength` | – | 0 | 0.018 | 0.018 | 0.018 | grain of the facades | `BS3DGame.ApplyQuality` |
| `WindowFrameWidth` | – | 0 | 0.1 | 0.1 | 0.1 | window frames | `BS3DGame.ApplyQuality` |
| `CityRadiusBlocks` | – | 14 | 14 | 14 | 14 | the size of the city, the same everywhere | `BS3DGame.ApplyQuality` |
| `CloudVolumesShown` (from `FineMeshes`) | – | no | no | yes (not on a phone) | yes | clouds as volumes | `BS3DGame.CloudVolumesShown` |

## Meadow

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| **LIVING:** butterflies | no | no | simple, to 80 units (not on a phone) | detailed to 14 units, simple to 80 (not on a phone) | as High | `MeadowInsects.ModelFor`, `MeadowBackdrop.DrawsButterflies` |
| bees at the flowers | no | no | simple, to 20 units (not on a phone) | detailed to 11.5 units, simple to 20 (not on a phone) | as High | `MeadowInsects.ModelFor`, `MeadowBackdrop.DrawsBees` |
| dragonflies over the water | no | no | 22, to 90 units (not on a phone) | as Medium | as High | `MeadowBackdrop.DrawsDragonflies` |
| **PROPS:** straw bales (14) | one colour | yes | yes | yes | yes | `MeadowScatter` |
| fences, bench, boulders, stones | one colour | yes | yes | yes | yes | `MeadowScatter` |
| **PLANTS:** standing grass blades | no | no, the grass is painted | no, painted | yes, to 48 units (not on a phone) | as High | `MeadowBackdrop.DrawsBlades` |
| meadow flowers | no | painted | large ones stand to 20 units, painted beyond (phone: painted only) | as Medium | as High | `MeadowBackdrop.DrawsFlowers` |
| grass tufts | no | no | yes | yes | yes | `MeadowScatter` (`detailOnly`) |
| crowns of the old trees | ellipsoids | solid lumps | twigs and leaves | as Medium | as Medium | `MeadowScatter` (`lowOnly`, `detailOnly`) |
| trunks and boughs | a post | coarse | coarse | a grown fork with bark relief | as High | `MeadowScatter.AddWood` |
| roots | no | coarse | coarse | fine, with bark | as High | `MeadowScatter.AddWood` |
| free-standing shrubs | loaf | loaf | loaf | stems, leaf clumps, grass at the foot | as High | `MeadowScatter.SHRUB_DRAWS` |
| reeds | yes | yes | yes | yes | yes | `MeadowScatter` |
| **TERRAIN:** the grass surface | two shades | reduced: no clumps, strokes or relief | full | full | full | `MeadowBackdrop.SelectMeadowTechnique` |
| far hills | no, the ground ends in the haze | no, the ground is lost sooner | yes | yes | yes | `FarField.FarRingDrawn` |
| the brook's banks and the pond's pit | not carved | carved, smooth | soil layers, pebbles | as Medium | as Medium | `MeadowBackdrop.DrawCut` |
| bank round the island | no | yes | yes | yes | yes | `MeadowScatter`, `PotatoBackdrop.AddScatter` |
| **WATER:** brook and pond with lily pads and ripples | flat surface, no lily pads | yes | yes | yes | yes | `MeadowBackdrop.DrawGrounded` |
| rings and drops after a ball | no | yes | yes | yes | yes | `BS3DGame.SplashInWater` |
| **LIGHT:** the sun's shafts through clouds and trees | no | no | no | yes (not on a phone) | yes | `MeadowBackdrop.DrawsShafts` |
| sun shadows | no | no | map of at most 2048 | as authored | authored × 2 | `SceneRenderer.DrawShadowMaps` |
| darker grass under trees and shrubs | no | no | no | yes | yes | `MeadowBackdrop.BindShade` |
| pollen in the air | no | no | no | yes (not on a phone) | yes | `MeadowBackdrop.DrawsPollen` |
| the sun in the bubble balls | no | yes | yes | yes | yes | `BallRenderSet.ApplyScene` |
| **SKY:** heap clouds | flat deck | flat deck | flat deck | volumes (not on a phone) | volumes | `BS3DGame.CloudVolumesShown` |
| the sun's disc and cloud shadows on the ground | no | yes | yes | yes | yes | `BS3DGame.BeginSceneDraw` |
| **INTRO:** the close shot of butterflies and bees | no scene shots play | the pond instead | the pond instead | yes (not on a phone) | as High | `IntroPrologues.For`, `MeadowBackdrop.DrawsInsects` |

The same on every tier: where the trees, shrubs, fences and stones stand; the path (a flat strip on Potato); the hedgerows (loaves of shrubs everywhere).

## Desert

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| **LIVING:** beetles (14) and scorpions (6) | no | coarse models | coarse models | fine jointed models | as High | `DesertBackdrop.DrawBlended`, `DesertCritters.Draw` |
| their shadows, burrows, puffs of sand and prints | no | yes | yes | yes | yes | `DesertCritters.Draw` |
| flock of birds (9) | no | yes | yes | yes | yes | `DesertBackdrop.DrawBlended` |
| **PROPS:** pyramids | flat faces, no blocks | yes | yes | yes | yes | `Pyramids.Draw`, `PotatoBackdrop.Desert` |
| **TERRAIN:** far dunes | yes, coarse | yes | yes | yes | yes | `TerrainPass.RingAtEveryTier`, `PotatoBackdrop.Desert` |
| ripples, grains, glint and dust of the sand | two shades | yes | yes | yes | yes | `DesertBackdrop.Draw` |
| **LIGHT:** shadows of the island, the cluster and the cannon | no | no | map of at most 2048 | as authored | authored × 2 | `SceneRenderer.DrawShadowMaps` |
| dunes mirrored in the beach balls | no | yes | yes | yes | yes | `BallRenderSet.ApplyScene` |
| the sun's shafts past the pyramids and the cluster | no | no | no | yes (not on a phone) | yes | `DesertBackdrop.DrawsShafts` |
| **SKY:** the sun's disc | no | yes | yes | yes | yes | `BS3DGame.BeginSceneDraw` |
| **INTRO:** the beetle and the scorpion of the shots | no scene shots play | coarse | coarse | fine | fine | `DesertIntroShots.Build` |

The same on every tier: where the sun stands, behind the cluster as a level opens; the shape of the near dunes (a coarser mesh on Potato) and the drift of sand at the island. From `Low` to `Ultra` the sky is clear, with no clouds; Potato draws its cloud deck over the desert too.

**The trap:** the pyramids stand past the near grid, so the far ring has to be drawn at `Low` here (`DesertBackdrop.RING_AT_EVERY_TIER`). Where it is not, the far fade is complete inside the grid, and they float over a white band of sky.

## Mountains

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| **LIVING** | none | none | none | none | none | the scene has none |
| **PROPS:** snow bank, scree and stones at the island | no | yes | yes | yes | yes | `IslandBermPlanting`, `MountainBackdrop.Draw` |
| **TERRAIN:** shape of the ridges | coarse grid | grid of 360 | as Low | grid of 720, more crags | as High | `MountainBackdrop.SelectProgram` |
| relief of the rock | one colour | one layer | four layers | three-dimensional, with strata | as High | `Mountain.fx` (`MountainSurface`) |
| far peaks | no | no, the country fades out | yes | yes | yes | `FarField.FarRingDrawn` |
| **LIGHT:** sparkle of the snow | no | no | yes | yes | yes | `Mountain.fx` (`MountainSurface`) |
| sun shadows | no | no | map of at most 2048 | as authored | authored × 2 | `SceneRenderer.DrawShadowMaps` |
| glints of the sun in the ice balls | no | yes | yes | yes | yes | `BallRenderSet.ApplyScene` |
| the sun's shafts past the ridges and the cluster | no | no | no | yes (not on a phone) | yes | `MountainBackdrop.DrawsShafts` |
| **INTRO:** the summit seen against the sun | no scene shots play | from the arena's side | from the arena's side | yes, with no cloud before the sun (not on a phone) | as High | `BS3DGame.SunSeenAhead` |
| **SKY:** falling snow | no | yes | yes | yes | yes | `MountainBackdrop.DrawOverlays` |
| clouds | flat deck | flat deck | flat deck | volumes (not on a phone) | volumes | `BS3DGame.CloudVolumesShown` |
| the sun's disc and cloud shadows | no | yes | yes | yes | yes | `BS3DGame.BeginSceneDraw` |

The same on every tier: where the sun stands, behind the cluster as a level opens; the snow basin and the division into rock and snow.

## Aurora

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| **LIVING** | none | none | none | none | none | `AuroraBackdrop.Draw` |
| **PROPS:** dead trees, logs, boulders, stumps | no | yes | yes | yes | yes | `ForestScatterRenderer.Draw`, `AuroraSceneConfig.Terrain` |
| **PLANTS:** near spruces | cones on trunks | smooth skirts | as Low | separate boughs with needles and snow | as High | `ForestScatterRenderer.Draw` (`FineMeshes`) |
| far forest on the hills | cones | coarse spruces | as Low | whole spruces within 200 units of the lens | within 300 units | `AuroraBackdrop.Draw`, `StandSpruces.SwapRadiusFor` |
| **TERRAIN:** snow banked against the trunks | no | reduced | full | full | full | `AuroraBackdrop.Draw` (collars) |
| snow surface | one colour | drifts, no grains or sparkle | full | full | full | `AuroraBackdrop.Draw` |
| **LIGHT:** the Moon's shadows | no | no | map of at most 2048 | as authored | authored × 2 | `SceneRenderer.DrawShadowMaps`, `BS3DGame.DrawShadowCasters` |
| glow in the marble balls | no | yes | yes | yes | yes | `BallRenderSet.ApplyScene` |
| **SKY:** aurora, Moon, stars | aurora from a texture, its own stars | full | full | full | full | `AuroraBackdrop.Draw`, `PotatoSkyFigure.For` |
| falling snow | no | yes | yes | yes | yes | `AuroraBackdrop.DrawOverlays` |
| ground fog | haze in the distance only | yes | yes | yes | yes | `AuroraBackdrop.PushFog` |

The same on every tier: the number and the places of the near spruces.

## Neon City

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| **LIVING** | none | none | none | none | none | `BS3DGame.BeginSceneDraw` |
| **PROPS:** towers with windows | only within 250 units, windows from a texture | all | all | all | all | `QualityPreset.Presets` (`CityRadiusBlocks`), `PotatoBackdrop.CITY_REACH` |
| window frames and facade grain | no | no | yes | yes | yes | `BS3DGame.ApplyQuality` |
| rooftop gear (masts, dishes, air conditioning) | no | yes | yes | yes | yes | `BS3DGame.BeginSceneDraw` (`CityRooftops.Draw`) |
| far skyline of towers | no | yes | yes | yes | yes | `CityRooftops` |
| streets: cars, lamps, crossings, trees | plain asphalt | yes | yes | yes | yes | `CityStreets.Draw`, `CityStreets.fx` |
| **LIGHT:** windows mirroring the towers opposite | no | no | no | yes (not on a phone) | yes | `BS3DGame.ApplyQuality`, `BS3DGame.RebuildCityReflection` |
| LED strips on a third of the towers | no | yes | yes | yes | yes | `City.fxh` (`NeonStrip`) |
| neon in the metal balls | no | yes | yes | yes | yes | `BallRenderSet.ApplyScene` |
| **SKY:** overcast | flat deck from a texture | flat deck | flat deck | flat deck | flat deck | `CitySceneConfig.Weather` |
| **INTRO:** the shot along the mirroring facades | no scene shots play | no | no | yes (not on a phone) | yes | `IntroPrologues.For` |

The same on every tier: the ring of neon lamps on the island and the balls. Its levels have no sun shadows on any tier: the sun of their dome 16 stands under `SceneRenderer.SHADOW_MIN_SUN_HEIGHT`, below which no map is drawn. Under a dome whose sun is higher, `Medium` and up draw the towers' shadows: in the menu, where the scene stands under whatever dome is up (13 at a launch, or the Settings page's Sky row), and in a level whose player turns that row.

## Cavern

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| **LIVING:** glowworms | yes, as specks | yes, not mirrored | yes, mirrored | as Medium | as Medium | `CavernBackdrop.Draw`, `PotatoBackdrop.Cavern` |
| the win: swarm of fireflies | no, fireworks | yes, not mirrored | yes, mirrored | as Medium | as Medium | `CavernSwarm`, `CelebrationChoice.ByTheScene` |
| **PROPS:** crystals | yes, opaque | yes, translucent | yes | yes | yes | `PotatoBackdrop.Cavern`, `CavernBackdrop.Draw` |
| the win: crystals flare, beams between them | no, fireworks | yes, not mirrored | yes, mirrored | as Medium | as Medium | `CavernBeams`, `CelebrationChoice.ByTheScene` |
| **TERRAIN:** shape of walls and bed, cells along a cube face's edge | 18 | 104 | 104 | 176 | 176 | `CavernGeometry.Detail`, `CavernBackdrop.Meshes` |
| stalactites and stalagmites | columns and at most 50 of the longest | no stalactite under 8 units, no stalagmite under 4.8 | as Low | all, smoother | as High | `CavernGeometry.Detail` (`ShortestHanging`, `MaxHanging`) |
| rock surface | shades in the vertices | no joints, less relief | full | full | full | `CavernBackdrop.Draw` |
| **WATER:** the lake's mirror | no | no, only the crystals' glints | yes | yes | yes | `CavernBackdrop.Draw` (`DrawReflection`) |
| rings and drops after a ball | no | yes, not mirrored | yes | yes | yes | `CavernBackdrop.Draw` |
| **LIGHT:** two shafts of light from the roof | no | yes | yes | yes | yes | `CavernBackdrop.Draw` (`DrawHall`) |
| glowworm sparks in the gem balls | no | yes | yes | yes | yes | `BallRenderSet.ApplyScene` |
| sharpness of the cavern itself | the frame's | 1× | 1× | 1×, island and balls 2× | as High | `SceneRenderer.DrawEnvironmentOpaque` |

The same on every tier: one hall from one seed; the light of the four nearest crystal clusters on the island and the balls. There are no sun shadows on any tier.

## Big Top

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| **LIVING** | none | none | none | none | none | `Circus.fx` (`CircusScene`): the tent between shows |
| the win: confetti, sparks, the light show | no, fireworks | yes, the canvas is tinted instead of light cones | yes, with cones | as Medium | as Medium | `CircusBackdrop.House`, `CircusShowParticles` |
| **PROPS:** wear of the canvas | no | no, clean | yes | yes | yes | `CircusBackdrop.OnDetailChanged`, `Circus.fx` (`ShadeRoof`) |
| worn seats, sawdust, curb, poles | no | no | yes | yes | yes | `Circus.fx` (`ShadeWall`, `ShadeSeats`, `ShadeFloor`, `ShadeCurb`, `ShadePole`) |
| spotlights and the rig above | five glowing lenses only | yes | yes | yes | yes | `Circus.fx` (`ShadeRig`), `PotatoBackdrop.BigTop` |
| the stands with their seats | coarse rows | yes | yes, worn | as Medium | as Medium | `Circus.fx` (`ShadeSeats`), `PotatoBackdrop.BigTop` |
| **LIGHT:** cones of light in the dust | 2, the roving pair | none | 5 | 5 | 5 | `CircusBackdrop.OnDetailChanged`, `PotatoSpotBeams.FIRST_BEAM` |
| footlights and the spots' pools on the island | no | 4 + 3 | 4 + 3 | 4 + 3 | 4 + 3 | `SceneLights.Apply` |
| light on the wool balls | no | yes | yes | yes | yes | `BallRenderSet.ApplyScene` |
| sharpness of the tent itself | the frame's | 1× | 1× | 1×, island and balls 2× | as High | `SceneRenderer.DrawEnvironmentOpaque` |

The same on every tier: the shape of the tent, the ring, the poles and the sixteen strings of bulbs (specks on Potato). There are no sun shadows on any tier.

## The shared setting

This holds in every scene unless a scene's table says otherwise.

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| **LIVING:** flock of birds (Savanna, Desert, Outback, Tropical) | no | yes | yes | yes | yes | `Services.Birds.Draw` in each of the four backdrops |
| **ISLAND:** fine relief of the stone | smooth stone | coarser, 2 layers | full, 4 layers | full | full | `ArenaIsland.SurfaceDetail` |
| dressing (joints, dust, moss, the deck in Space, marble in Dream) | no | yes | yes | yes | yes | `ArenaIsland.DrawIsland` (`LookFor`, `DressingFor`) |
| bank with stones at the island's foot | no | yes | yes | yes | yes | `IslandBermPlanting`, `PotatoBackdrop.AddScatter` |
| metal ring round the funnel | flat band | brushed, inlaid | as Low | as Low | as Low | `ArenaIsland` (`InlaidGold`) |
| **NET:** the laser net | its own form, fainter | yes | yes | yes | yes | `GameplayScreen.UpdateNetReveal` |
| scratches and rust on the four projectors | no | no | no | yes (not on a phone) | yes | `LaserEmitters.Worn` |
| **CEILING:** the glass ceiling bends what is behind it | only transparent | only transparent | yes | yes | yes | `BS3DGame.RefractsCeiling` |
| faint shadow of the glass ceiling (scenes with shadows) | no | no | yes | yes | yes | `BS3DGame.CastCeilingShadow` |
| the menu camera's pass over the glass | no, a pass round the cluster | no, round the cluster | yes, higher over the glass | yes | yes | `BackdropScreen.BeginGlassPass` |
| **CANNON:** worn metal | no | no | no | yes (not on a phone) | yes | `CannonRig.Worn` |
| rays at the muzzle for a special round | no | yes | yes | yes | yes | `GameplayScreen` (`MuzzleRays`) |
| **BALLS:** materials and relief | one glossy ball per style, coarser mesh | full | full | full, relief finest under 2× resolution | as High | `InstancedModelRenderer.PotatoKindLookFor`, `BS3DGame.LoadContent` |
| back wall of a transparent ball | no | yes | yes | yes | yes | `BallRenderSet.DrawShell` |
| look of the special balls | simplified | yes | yes | yes | yes | `InstancedModelRenderer.PotatoKindLookFor` |
| balls fade when they sink or fall away | no | yes | yes | yes | yes | `BS3DGame.BeginSceneDraw` |
| **SCENERY:** the scene round the arena | simplified in 14 scenes, none in 7 | yes | yes | yes | yes | `PotatoBackdrop.For` |
| far country out to the horizon | not from this code | no, but for Desert and Outback | yes | yes | yes | `FarField.FarRingDrawn`, `TerrainPass.RingAtEveryTier` |
| **SKY:** the sun's disc, shadows of drifting clouds | no | yes | yes | yes | yes | `BS3DGame.BeginSceneDraw`, `BS3DGame.BeginPotatoSceneDraw` |
| flat cloud deck | from a texture | yes | yes | yes, giving way to the volumes at the lens | as High | `CloudField.ApplyTo`, `PotatoCloudDeck` |
| clouds as volumes (partly cloudy and cloudy skies only) | no | no | no | yes (not on a phone) | yes | `BS3DGame.CloudVolumesShown` |
| **LIGHT:** sun shadows | no | no | map of at most 2048 | as authored | authored × 2 | `SceneRenderer.DrawShadowMaps` |
| the scene's lamps on the island, the cannon and the balls | neon, lava, crystals and blasts only | yes | yes | yes | yes | `SceneLights.Apply`, `BS3DGame.BeginPotatoSceneDraw` |
| **WATER:** rings and drops after a ball | no | yes | yes | yes | yes | `BS3DGame.SplashInWater` |
| **PICTURE:** smooth edges | drawn rims | 2 samples (phone none) | 4 samples (phone none) | 2× resolution (phone 1×, no samples) | as High | `QualityPreset.Presets`, `PostProcessPipeline.EnsureTarget` |
| glare round bright things | no | yes | yes | yes | yes | `BS3DGame.LoadContent` (no `PostProcessPipeline` on Potato) |
| defocus behind the pause and the result | no | yes | yes | yes | yes | `BS3DGame.BeginOverlayLayer`, `BS3DGame.FinishSceneDraw` |
| motion blur | no | no | yes | yes | yes | `BS3DGame.MotionBlurActive` |
| film grain and aberration | no | the player's choice | the player's choice | the player's choice | the player's choice | `BS3DGame.HasLensLooks` |
| **CELEBRATION:** fireworks | every scene | yes; Cavern and Big Top have shows of their own | as Low | as Low | as Low | `CelebrationChoice.ByTheScene` |
| **INTRO:** the chapter's shots of the scene | no, only a turn round the arena | yes, without what Low does not draw | yes, without the mirroring facades | yes | yes | `IntroPrologues.For` |
| **INTERFACE:** the logo | plain material | its own material | its own material | its own material | its own material | `BS3DGame.LoadContent` (`Wordmark`) |
| Help: a ball partly outside its frame | left out | clipped | clipped | clipped | clipped | `HelpPage.TryPlaceBall` |

The same on every tier, Potato included (there sometimes by a program of its own): the island's shape per scene, the glass funnel and the shaft, the ceiling's cables and winches, the colour cue on the balls, the wave and the pulse through the cluster, the shots' trails, the aim beam, the crosshair, the blasts, the wormhole, confetti and the cup.

**Scenes with one sample a pixel even at High:** Space (but for the stars), Dream, Cavern and Big Top (`SceneRenderer.DrawEnvironmentOpaque`), so `Medium` and `High` differ less there than elsewhere.

## The other fourteen scenes

These are the Extras' scenes. **Potato draws nothing of Sea, Forest, Outback, Tropical, Mars, Storm and Polar ice** (`PotatoBackdrop.For` returns none): the island under a cloudy sky, so their tables have no Potato column.

Across them: sun shadows from `Medium` in Savanna, City, Forest, Moon, Outback, Tropical, Volcano, Mars and Polar ice, none on any tier in Sea, Space, Dream, Storm and Grid (`SceneRenderer.DrawShadowMaps`); the far country from `Medium` in Sea, Savanna, Forest, Tropical, Volcano, Mars and Polar ice, and from `Low` in Outback, as in the campaign's Desert (`FarField.FarRingDrawn`, `TerrainPass.RingAtEveryTier`); clouds as volumes from `High` in Sea, Savanna, Outback and Tropical (`BS3DGame.CloudVolumesShown`).

### Sea

| element | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|
| school of fish (lens under water only) | yes | yes | yes | yes | `SeaBackdrop.DrawBlended` |
| two oil rigs | coarse | coarse | fine within 300 units of the lens | as High | `SeaBackdrop.DrawBlended`, `OilRigs.DrawsFine` |
| waves breaking on the island, particles a hit | 56 | 56 | 128 | 128 | `SeaBreakers.Draw` |
| how often the sun glitters on the water | after the flat deck | after the flat deck | after the cloud volumes, rarer | as High | `CloudField.SunHeaps` |

The same from Low to Ultra: the sea and its foam, the water in the funnel, the rock under a rig, the lighthouse, the ship and the yacht, spray, splashes, the sun's shafts under water.

### Savanna

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| flock of birds | no | yes | yes | yes | yes | `SavannaBackdrop.Draw` |
| eight fires | puffs of light | flat flames | flat flames | fire as a volume (not on a phone) | as High | `SavannaBackdrop.DrawFlames`, `PotatoBackdrop.Savanna` |
| sparks, hearth stones, mounds under the fires | thin smoke only | yes | yes | yes | yes | `SavannaBackdrop.DrawFlames`, `SavannaBackdrop.DrawHearthStones`, `PotatoBackdrop.PotatoSavannaConfig` |
| crowns of acacias and baobabs | solid shapes | solid shapes | leaves | leaves | leaves | `SavannaScatter` (`detailOnly`) |
| acacia trunks | a post | coarse | coarse | grown fork | as High | `SavannaScatter` (`FineMeshes`) |
| bushes | domes | domes | domes | thorn shrubs with leaves | as High | `SavannaScatter` (`FineMeshes`) |
| scrub at the groves | domes | domes | domes | shrubs within 400 units | as High | `ScatterSwap.RadiusFor` |
| trees on the horizon | domes | domes | domes | shrubs within 240 | within 600 | `SavannaBackdrop.SelectSwaps`, `ScatterSwap.RadiusFor` |
| their shadows on the hillside | no | no | clumps of leaf | as Medium | as Medium | `SavannaScatter.CastersFor` |
| the scrub's and the bushes' shadows | no | no | clumps of leaf | their leaves | as High | `SavannaScatter.CastersFor` |
| grass tufts | no | no | yes | yes | yes | `SavannaScatter` (`detailOnly`) |
| mounds of earth at the trees | no | no | yes | yes | yes | `SavannaScatter` (`detailOnly`) |
| grass surface | one colour | no tufts or strokes | full, faint strokes | full | full | `SavannaBackdrop.SelectSavannaTechnique` |
| paths and burnt ground | no | yes | yes | yes | yes | `Savanna.fx` (`SavannaField`) |
| the sun's shafts past the cluster and the crowns | no | no | no | yes (not on a phone) | yes | `SavannaBackdrop.DrawsShafts` |
| **INTRO:** the acacia seen against the sun | no scene shots play | from any side | from any side | yes, with no cloud before the sun (not on a phone) | as High | `BS3DGame.SunSeenAhead` |

The same on every tier: where the sun stands, on the cluster's left edge; palms, termite mounds, boulders, rocks and fallen trunks (the heavy models as simple shapes on Potato).

### City

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| towers | only within 250 units | all | all | all | all | `QualityPreset.Presets` (`CityRadiusBlocks`), `PotatoBackdrop.CITY_REACH` |
| window frames, facade grain | no | no | yes | yes | yes | `BS3DGame.ApplyQuality` |
| windows mirroring the towers opposite | no | the sky only | the sky only | yes (not on a phone) | yes | `BS3DGame.ApplyQuality` |
| the shot along a facade | no scene shots play | no | no | yes | yes | `IntroPrologues.For` |
| rooftops, skyline, streets with cars | no, asphalt | yes | yes | yes | yes | `CityRooftops`, `CityStreets.Draw` |
| windows lighting up and going out | still | yes | yes | yes | yes | `BS3DGame.BeginSceneDraw` (`CityWindowTime`) |

An overcast sky: no cloud volumes on any tier.

### Forest

| element | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|
| fireflies (400) | yes | yes | yes | yes | `BS3DGame.BeginSceneDraw` |
| standing snags (16) and fallen logs (26) | no | yes, in the stumps' bark | yes, furrowed and mossed | as High | `ForestScatter.DeadWoodStands`, `ForestDressing` |
| boulders and stumps | smooth, 60 and 35 | as Low | broken stone, 100 and 50 | as High | `ForestPasses.Select` |
| number of trees | 240 | 240 | 640 and 128 young spruces | as High | `ForestPasses.Select` |
| spruces | stacked cones | stacked cones | boughs with needles | as High | `ForestScatterRenderer.Draw` |
| broadleaves | solid lumps | solid lumps | leaves and twigs | as High | `ForestDressing` |
| young trees, hazels, ferns | no | no | yes | yes | `ForestDressing` |
| roots and banked litter at the feet | no | no | yes | yes | `ForestBackdrop.DrawSeats` |
| forest on the far hills | painted | painted | trees, coarser past 420 units | trees, detailed to the edge | `ForestBackdrop.Draw`, `ForestFarStand.Draw` |
| needle litter and the trees' shade on the ground | no | yes | yes | yes | `ForestBackdrop.SelectForestTechnique` |

The same from Low to Ultra: the old lamps, the wind turbine, the bank with stones. An overcast sky: no cloud volumes. **The trap:** the number of trees, and from `Medium` the snags, are also what a ball that has left the island can stop on, so a tier change moves the colliders (`GameplayScreen.FollowSceneChange`). Such a ball is already decided (a shot past the island's edge is a miss at once), so no rule and no score reads where it stops.

### Space

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| the saucer's crew | no | painted on the dome | painted | three models behind glass | as High | `SaucerFlight.Draw` |
| the saucer | coarse | coarse, lights painted | as Low | fine, with legs, mast and a glass dome | as High | `SaucerFlight.Draw` |
| stars, the Milky Way, nebulae, galaxies | fewer stars, no galaxies | full | full | full | full | `SpaceBackdrop.Draw`, `PotatoSkyFigure.For` |
| planet with bands and storms | coloured in the vertices | full | full | full | full | `PotatoBackdrop.Space` |

### Dream

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| sparks and their trails | no | 4, shorter trail | 14 | 14 | 14 | `DreamBackdrop.OnDetailChanged`, `Dream.fx` |
| background and its reflection in the solids | simpler, not reflected | one layer fewer, reflection one colour | full | full | full | `Dream.fx` (`DreamScene`) |
| glowing orbs | 3 | 7 | 7 | 7 | 7 | `Dream.fx` |

The same on every tier: twelve changing solids (coarse on Potato).

### Moon

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| rocks and boulders | coarse | simple, angular | as Low | broken, worn | as High | `MoonBackdrop.Draw`, `MoonPlanting` |
| rover tracks | two dark bands | pressed ruts | as Low | as Low | as Low | `MoonBackdrop` (`RoverTracks.Push`) |
| flag | the pole; the cloth as an ellipsoid | yes | yes | yes | yes | `MoonPlanting`, `PotatoBackdrop.Moon` |
| Earth and stars | a simpler Earth, fewer stars | full | full | full | full | `PotatoSkyFigure.For` |

The same on every tier: the cratered plain (coarser on Potato and without the drift at the island).

**The trap:** `PotatoBackdrop.AddScatter` draws a mesh of more than `blobOver` vertices, three to a triangle, as an ellipsoid, and the flag's cloth is one.

### Outback

| element | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|
| flock of birds | yes | yes | yes | yes | `OutbackBackdrop.Draw` |
| spinifex, needles a tuft | 50 | 50 | 130 by the arena, 50 farther | as High | `OutbackPlanting` |
| saltbush | domes | domes | stems and leaves | as High | `OutbackPlanting` |
| mulga trees | slabs, coarse wood | leaves, coarse wood | leaves, fine wood | as High | `OutbackPlanting` |
| small red stones (4,600) | no | yes | yes | yes | `OutbackPlanting` (`detailOnly`) |
| cracked ground | no | no | yes | yes | `OutbackBackdrop.Draw` (`OutbackLayer.Crust`) |
| rock formations | coarser discs, map of 1024 | as Low | finer, 2048 | as High | `OutbackBackdrop.Draw`, `OutbackBackdrop.BakeShapes` |
| the rocks' own shadows on the plain | yes, 1024 | yes, 1024 | yes, 2048 | yes, 2048 | `OutbackBackdrop.BeforeShadowMaps` |
| far plain | yes | yes | yes | yes | `TerrainPass.RingAtEveryTier` |
| heat shimmer on the horizon | no | no | yes (not on a phone) | yes | `SceneRenderer.DrawHorizonRefraction` |

The same from Low to Ultra: dead wood on the ground, blocks fallen from the rocks, stones at the island.

### Tropical

| element | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|
| flock of birds | yes | yes | yes | yes | `TropicalBackdrop.DrawBlended` |
| shrubs on the beach | green domes without shadow | as Low | stems and leaves, casting shadow | as High | `TropicalBackdrop` (`DrawTropicalDressing`) |
| jungle on the far shore | painted | painted | thousands of trees and palms | the same, more detailed | `TropicalBackdrop` (`DrawTropicalTerrain`), `TropicalFarStand.Draw` |

The same from Low to Ultra: the palms with their roots, the grass tufts, driftwood, mossy rocks, the lagoon with foam and splashes.

### Volcano

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| village: church and houses | no | no | yes | yes | yes | `VolcanoBackdrop.CountryDrawn` |
| burnt snags, logs and the conifer wood | no | no | yes | yes | yes | `VolcanoCountryPlanting` (`detailOnly`) |
| broadleaves by the village and the river (170) | no | no | yes | yes | yes | `VolcanoBackdrop.CountryDrawn`, `VolcanoCountryPlanting` (`detailOnly`) |
| blocks on the lava's front | no | no | yes | yes | yes | `VolcanoCountryPlanting` |
| blocks and lava bombs on the field | no | angular | angular | broken | broken | `VolcanoPlanting` |
| ash column | few puffs | half as many, denser | full | full | full | `VolcanoBackdrop.DrawLavaFountains`, `VolcanoBackdrop.DrawAsh` |
| steam | puffs at a vent | full | full | full | full | `VolcanoBackdrop.DrawLavaFountains` |
| trickles of lava on the cone, cracks in the field | no | no | yes | yes | yes | `VolcanoBackdrop.SelectProgram` |
| surface of the slope and ground | rough cone, flat lava rivers | reduced | full, coarser grid | full | full | `VolcanoBackdrop.SelectProgram` |
| lava jets, crater glow, drifting ash, the island's pulsing joints | no | yes | yes | yes | yes | `VolcanoBackdrop.DrawLavaFountains`, `VolcanoBackdrop.DrawAsh`, `BS3DGame.BeginSceneDraw` |

The same from Low to Ultra: the streams and the lake of lava, the cinder cones (not on Potato).

### Mars

| element | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|
| rover tracks | no | yes | yes | yes | `MarsBackdrop.DrawsTracks` |
| dark rocks | angular | angular | broken | broken | `MarsBackdrop.Draw` (`FineMeshes`) |
| sand drifts, plates, gravel | no | yes | yes | yes | `MarsBackdrop.SelectMarsTechnique` |
| ground from baked maps (a saving, not a look) | no | yes | yes | yes | `MarsBackdrop.BakeWanted` |

The same from Low to Ultra: craters, mesas, stones at the island, Phobos and Deimos.

### Storm

| element | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|
| storm towers, curtains of rain, lightning | yes | yes | yes | yes | `StormBackdrop.DrawBlended` |

Only the shared setting differs between tiers.

### Polar ice

| element | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|
| research station, wind turbine, vehicle, sledge, mast with a flag | yes | yes | yes | yes | `PolarBackdrop.Draw`, `PolarPlanting` |

Only the shared setting differs between tiers.

### Grid

| element | Potato | Low | Medium | High | Ultra | decided by |
|---|---|---|---|---|---|---|
| floor with lines, solids, ring, three light cycles with their walls | yes, made of boxes | yes | yes | yes | yes | `GridBackdrop.Draw`, `PotatoBackdrop.Grid` |
| the game of Life on the solids' walls | no | yes | yes | yes | yes | `GridBackdrop.Draw` |

Only the shared setting differs between tiers.

What all of this costs is in each scene's own document under [docs/scenes](../scenes.md) and in [What the frame costs](quality-measurements.md).
