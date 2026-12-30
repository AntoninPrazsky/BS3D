using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// What a chapter-intro prologue may be built from (#596): the live scene and the things the game planted or
    /// placed for it. The builders take different parts of it — the cities their city, the wood its planting, the
    /// sea and the meadow the dome's sun, the dream and the storm the wall clock their moving subjects will be at — so it is
    /// handed over whole rather than as one argument list per scene.
    /// </summary>
    /// <param name="Renderer">The live scene renderer; null before there is one.</param>
    /// <param name="City">The city being drawn, the day one's or the neon one's.</param>
    /// <param name="Rooftops">The city's roof equipment, for the showcase of one dressed roof (#780); null without a city.</param>
    /// <param name="ForestScatter">The forest's planting.</param>
    /// <param name="AuroraScatter">The aurora's wood.</param>
    /// <param name="SunDirection">The dome's sun, when there is a rig: the sea's glitter path and the side of the trunk the
    /// meadow's crown is looked up into from (#1339).</param>
    /// <param name="WallClock">The game's wall clock now, which the moving subjects are laid out on.</param>
    /// <param name="Clock">The game's wall clock to read later (#975): a shot timed to a scene event re-reads it as it
    /// comes on screen, and a shot posed by it (<see cref="IntroShot.OnTheWallClock"/>, the Grid's ride beside a light cycle,
    /// #1116) every frame it is on screen, because the intro's own clock stops for a pause and a hitch and the wall clock
    /// does not.</param>
    /// <param name="GamePosition">Where the lens stands when the intro hands the camera back: the gameplay pose, or the menu's
    /// orbit for a replayed tour. A shot that lands (<see cref="IntroShot.Lands"/>, #972) ends here.</param>
    /// <param name="GameTarget">What that pose looks at.</param>
    /// <param name="CityReflections">The city's reflection map on the CPU (<see cref="CityReflectionMap.Field"/>) where the
    /// tier draws the windows' reflections, null where it draws none: the city's facades are shot only where the panes
    /// mirror, and judged by the shader's own march (#1119).</param>
    /// <param name="SunSeen">How much of the sun a lens will see past the clouds that many seconds from now, 0 to 1
    /// (<see cref="CloudVolumes.SunSeenAhead"/>), or null where no sun's shafts are drawn: the mountains fly their summit against
    /// the sun only where it is seen (#1442), and the savanna its acacia (#1435).</param>
    internal sealed record IntroContext(SceneRenderer Renderer, City City, CityRooftops Rooftops, ForestScatterRenderer ForestScatter,
        ForestScatterRenderer AuroraScatter, Vector3? SunDirection, float WallClock, Func<float> Clock,
        Vector3 GamePosition, Vector3 GameTarget, CityReflectionField CityReflections, Func<Vector3, float, float> SunSeen);

    /// <summary>
    /// <b>The live scene's own shots to cut together ahead of its chapter tour</b>, or null for a scene with none —
    /// the dispatch over the scenes' builders, out of the host's menu partial where it stood until #596.
    /// <para>
    /// The two cities have them: their street level, plazas and canyons are where no spline round the arena can go,
    /// and they are built off the city this game is drawing right now — so the shots stand in the very streets on
    /// screen (#488). And the volcano (#530): the tour looks at the cone from outside and never over its rim, and
    /// the crater is the one picture every reference of #509 is built round. And the aurora (#531): its wood
    /// stands outside the clearing where the tour's spline never goes, and the shots thread the very spruces this
    /// game planted, off the planting itself. And since #559 the open-ground scenes, each off its own land — the
    /// meadow, the savanna, the forest and the tropical beach through <see cref="IntroGround"/>, off the land's
    /// height mirror and the scene's own planting; three scenes whose things a shader builds: the dream's glass and
    /// orbs, the storm's cells and its strike, the icesheet's crevasses and front, found through the renderer's host
    /// copies of the shaders' own placement (the dream's and the storm's subjects move, so theirs are laid out on the
    /// wall clock they will play in); the cavern, whose hall is geometry the shots are placed against
    /// (<see cref="CavernIntroShots"/>, #958) — and the four scenes off the
    /// Earth, the Moon, Mars, space and the Grid, each shot about one thing the scene builds: a rover's ruts (the
    /// Moon's up to its flag, Mars's to the island), a real mesa, the planet with the saucer cued across it (#1117) and the
    /// drain, a light cycle ridden beside, one cube and the landmark ring.
    /// </para>
    /// <para>
    /// A declarative shot list was considered and is the wrong move (#596's own verdict): each builder
    /// <i>searches</i> its scene's procedural placement with reject-and-retry loops, which is logic rather than
    /// data. What is shared is the small geometry in <see cref="IntroPaths"/>.
    /// </para>
    /// </summary>
    internal static class IntroPrologues
    {
        /// <param name="scene">The scene the tour is flying.</param>
        /// <param name="context">What the builders may be built from.</param>
        /// <param name="fieldOfView">The frame the tour ends on, which each shot widens from.</param>
        /// <param name="random">The intro's own roll.</param>
        internal static IntroShot[] For(SceneKind scene, IntroContext context, float fieldOfView, Random random)
        {
            SceneRenderer renderer = context.Renderer;

            return scene switch
            {
                SceneKind.City or SceneKind.NeonCity => CityIntroShots.Build(context.City, context.Rooftops?.Showcases,
                    scene == SceneKind.NeonCity, context.GamePosition, context.GameTarget, fieldOfView, random, context.CityReflections),
                SceneKind.Volcano => VolcanoIntroShots.Build(renderer, context.WallClock, context.Clock, fieldOfView, random),
                SceneKind.Aurora => AuroraIntroShots.Build(context.AuroraScatter,
                    renderer?.GetSceneConfig(SceneKind.Aurora) as AuroraSceneConfig, renderer == null ? null : renderer.AuroraGroundHeight,
                    fieldOfView, random),
                //#559: the sea, the desert, the outback and the mountains, off their own terrain (TerrainMirror)
                //and, for the sea, the dome's sun, which its swell shot heads into.
                SceneKind.Sea => SeaIntroShots.Build(renderer, context.SunDirection, fieldOfView, random),
                //#1110: the desert's last shot takes off from its scorpion and lands on the pose (DesertLanding)
                SceneKind.Desert => DesertIntroShots.Build(renderer, context.Clock, context.GamePosition, context.GameTarget, fieldOfView,
                    context.SunDirection, random),
                SceneKind.Outback => OutbackIntroShots.Build(renderer, fieldOfView, random),
                SceneKind.Mountain => MountainIntroShots.Build(renderer, fieldOfView, context.SunDirection, context.SunSeen, random),
                //#1107: the meadow lands on the pose as the cities do, its brook home (MeadowLanding). ⚠ Here, for the desert
                //and for the big top no test reaches this hand-over: a wrong pose (one inside the island, or no facing) builds no landing,
                //and the reel quietly falls back to what it had before, with the tour's leg to the pose. The [intro] line
                //tells them apart: a reel that lands ends on its home shot's name, one that fell back goes on to the tour's
                //"map .. out" leg.
                SceneKind.Meadow => MeadowIntroShots.Build(renderer?.GetSceneConfig(SceneKind.Meadow) as MeadowSceneConfig,
                    renderer?.MeadowFigures, context.GamePosition, context.GameTarget, fieldOfView, random, context.SunDirection,
                    //#1406: its butterflies and bees from near only where they are drawn; elsewhere the same place is the pond's
                    renderer?.MeadowDrawsInsects == true ? renderer.CueMeadowInsects : null),
                //#1108: and the savanna, its grass home (SavannaLanding)
                SceneKind.Savanna => SavannaIntroShots.Build(renderer, context.GamePosition, context.GameTarget, fieldOfView,
                    context.SunDirection, context.SunSeen, random),
                SceneKind.Forest => ForestIntroShots.Build(context.ForestScatter,
                    renderer?.GetSceneConfig(SceneKind.Forest) as ForestSceneConfig, renderer?.ForestLamps, renderer?.FineMeshes ?? false,
                    fieldOfView, random),
                SceneKind.Tropical => TropicalIntroShots.Build(renderer, fieldOfView, random),
                SceneKind.Dream => DreamIntroShots.Build(renderer, context.WallClock, fieldOfView, random),
                SceneKind.Cavern => CavernIntroShots.Build(renderer, fieldOfView, random),
                //#752: the big top had no prologue: the canvas, a seat in the stands, the performers' gate; #1118: the gate
                //carries on round the island onto the pose (CircusLanding)
                SceneKind.Circus => CircusIntroShots.Build(renderer, context.GamePosition, context.GameTarget, fieldOfView, random),
                SceneKind.Storm => StormIntroShots.Build(renderer, context.WallClock, fieldOfView, random),
                SceneKind.Polar => PolarIntroShots.Build(renderer, fieldOfView, random),
                //#559: the four off the Earth, on absolute lenses (see GridIntroShots) — the Moon's and Mars's
                //ground through OffworldGround's ceilings, the Grid's solids through the renderer's own record, and its
                //light cycles on the wall clock they ride on (#1116), which the ride beside one is posed by.
                SceneKind.Moon => MoonIntroShots.Build(renderer, random),
                SceneKind.Mars => MarsIntroShots.Build(renderer, random),
                SceneKind.Space => SpaceIntroShots.Build(renderer, context.Clock, random),
                SceneKind.Grid => GridIntroShots.Build(renderer, context.WallClock, context.Clock, random),
                _ => null,
            };
        }
    }
}
