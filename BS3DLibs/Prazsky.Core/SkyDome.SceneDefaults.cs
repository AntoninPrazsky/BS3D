using Microsoft.Xna.Framework;
using Prazsky.Core.Render;

namespace Prazsky.Core
{
    public partial class SkyDome
    {
        //The sea mirrors the sky, so its whole mood follows the dome and a bright one gives a breezy sea
        //rather than a moody one; the savanna wants the set's warmest gold horizon; the tropical beach
        //wants the brightest blue in the set (dome 1, a clear sunny sky over a warm horizon — white
        //sand and turquoise water are the postcard, and they read as one under it).
        //
        //The sea has a dome built for it (#1171): 22, a dusk under broken cloud - a pale, nearly neutral skyline under a
        //grey-blue sky and a slate zenith, its sun where dome 13's stood (13 degrees, azimuth 135). It stood under 13, whose
        //blue-violet zenith the water multiplies and mirrors, and the owner: "the sea and also the sky ... seem to me too blue
        //... the sea is actually darker, especially when it is overcast". 13 itself stays as it is: the icesheet below, the
        //Game's own default and sixty levels of six chapters stand under it.
        private const byte SEA_DOME = 22;
        private const byte SAVANNA_DOME = 14;
        private const byte TROPICAL_DOME = 1;

        //The volcano wants a sky that stays out of the way, because its ground is the light. Dome 9 is a dim
        //mauve-and-slate dusk with no bright band and no sun disc beside the cone — picked by looking, over
        //the darker-zenithed 16 whose cream horizon and sun both compete with the crater.
        private const byte VOLCANO_DOME = 9;

        //Mars has a dome built for it (#277) rather than a pick among the general-purpose ones — dome 19 IS the
        //Martian sky.
        private const byte MARS_DOME = 19;

        //The storm has a dome built for it too (#219): dome 20 is high air — a deep blue zenith over a PALE
        //BLUE-WHITE horizon, which is the one thing none of the others has. The argument that once forced it was
        //the terrain grid's edge; the storm is a field of billboards now and has no mesh edge, so it stays on the
        //plainer ground that this is what altitude looks like and is what keeps white cloud reading as white cloud.
        private const byte STORM_DOME = 20;

        //And the polar icesheet (#222): dome 13, a teal-grey horizon into indigo with its sun at 13 degrees.
        //Chosen off a photographed sweep rather than by taste, because this scene's content IS the material
        //and the light is what a material shows: at 55 degrees (dome 11) a flat field's ndotl is nearly
        //constant and the sastrugi only read through their own trough shading; at 42 (dome 17) the ice reads
        //white on white, the cyan never firing because transmission needs the sun BEHIND the ice; at 4 with a
        //cream horizon (dome 16) the sheet takes the warm light and reads golden-brown, which is a real look
        //and not this one.
        private const byte POLAR_DOME = 13;

        //The forest (#961): a dark wood wants a dusk that sits with it and not a bright sky over it, and the
        //fireflies want the dusk. It entered under whatever dome was up, and the one the Game starts on, 13, is
        //a flat saturated teal that covered half the sky above the black hills. Dome 15 is the late twilight
        //(sun 11 degrees, so the canopy still throws its shadows), drawn for this wood from references of real dusk
        //over spruce forest (#1165): a pale, nearly neutral strip at the skyline under a blue-grey sky and a deep
        //slate zenith (the warm grey below the horizon is seen by the light rig alone, #1285), the hills going slate
        //blue under it and the broadleaf crowns olive (#1121). ⚠ Not violet: the painted dome it replaced drew a violet
        //skyline (shown at hue 275), and the owner: "in reality the sky would not be so very purple".
        private const byte FOREST_DOME = 15;

        //The outback (#967) has a dome built for it: 21, a deep blue zenith over a warm white skyline and a gold sun
        //at 21 degrees. It took whatever dome was up, and the one the Game starts on, 13, is a teal sky over red
        //ground; a sweep of all twenty on the plain found none that the references of the real place drew (every
        //one garish, flat or a dusk), and the far formations stand DARK against a pale skyline only under this one.
        private const byte OUTBACK_DOME = 21;

        //The meadow (#1019) is the first chapter's Bliss hill, and every one of its levels names dome 1, the clear
        //sunny blue: a meadow that kept whatever dome was up flew the benchmark under the forest's late twilight just
        //before it, and showed the menu the forest's dusk after a forest level. The owner: "very positive and bright...
        //the sky should be azure"
        private const byte MEADOW_DOME = 1;

        //And its sun stands lower than that dome's own 48 degrees (#1340; the owner, 2026-12-23: "yes, let's put the sun
        //lower"): 32, where an old tree's shadow is 1.6 times its height and lies across the lawn, not 0.9 and at its foot,
        //where only a lens looking against the sun saw it. A sun of the SCENE under the dome, not the dome's: the tropical
        //beach brings dome 1 too, and any scene with no dome of its own can stand under it, and their light is not the
        //meadow's to turn. Only the height is stated; the bearing is the dome's.
        private const float MEADOW_SUN_ELEVATION = 32f;

        //The desert's: the dome all ten of its levels name, a late afternoon (#681). Kept the dome that was up, the menu and
        //the scene picker showed the dunes under the neon city's dusk, whose sun is not the one its shafts are placed for.
        private const byte DESERT_DOME = 6;

        //And its own sun (#1434; the owner, 2026-12-24: the shafts to the other scenes with a bright sun, and "the sun's
        //position in those scenes will have to be adjusted so that the shafts stand out"), stood where he chose it on 2026-12-25
        //from a sheet of five places: straight ahead of a level's opening view, over the gap between the two great pyramids and
        //behind the cluster and the glass (DesertSunTests), so its light comes to the player through the cluster's own gaps.
        //⚠ Not behind a pyramid's tip: with light down both its edges the pyramid read as made of light, or as a mere shadow.
        //⚠ The faces the pyramids turn to the arena are in shade under it, as under any low sun ahead of the opening view.
        private const float DESERT_SUN_ELEVATION = 17f, DESERT_SUN_AZIMUTH = 180f;

        //The mountains': the dome all ten of their levels name, the alpine evening generated for them (#661). Kept the dome that
        //was up, the menu showed the snow deep violet under the neon city's dusk
        private const byte MOUNTAIN_DOME = 8;

        //And its own sun (#1442), 17 up and straight ahead of a level's opening view, behind the cluster and some four
        //degrees over the ridge there (MountainSunTests). Most of its light comes past the cluster's edges and falls on the dark
        //range to the left; some crosses the balls through the cluster's own gaps, and Pylon's middle gap shows the disc itself
        //(docs/scenes/mountains.md). On the dome's own bearing, 155, it stood in open sky beside the cluster
        //with little to cut it, and what shafts there were lay over the balls. ⚠ Low enough to stand under the highest summit's
        //tip from the intro's lens, which flies its shot of it against this sun (MountainIntroShots.Summit).
        private const float MOUNTAIN_SUN_ELEVATION = 17f, MOUNTAIN_SUN_AZIMUTH = 180f;

        //The savanna's own (#1435): as low as those two and fourteen and a half degrees aside, on the left edge of the cluster.
        //⚠ Not behind it: at the sun's height the plain's ten clusters are flat walls, 27 to 31 degrees across from the lens a
        //level is played from (OverviewFocus's, closer than the one it opens on), and a sun on 180 is behind one whole: no disc and
        //no light past the balls until the wall is shot through, only a faint fan in the glass above. On this bearing the balls
        //cut the disc in all ten from that lens, a narrow wall a fifth of it and a wide one four fifths; half a degree in,
        //a sliver is all the wide walls leave, and a degree out the narrow ones miss it (SavannaSunTests). Not the plain's trees
        //either: they are planted anew every launch, and none stands over the skyline there for certain. On the dome's own
        //bearing, 95, the sun is off the frame.
        private const float SAVANNA_SUN_ELEVATION = 17f, SAVANNA_SUN_AZIMUTH = 194.5f;

        /// <summary>
        /// The dome a scene brings with it, or 0 when it states none and keeps whatever dome is up (#595).
        /// <para>
        /// One table for every executable. It stood as private constants in the Game (<c>BS3DGame.SetScene</c>)
        /// and again in the Testbed (<c>DefaultSkyDome</c>), whose own remark said they agreed "today; nothing
        /// makes them" — and a scene has to stand under the same sky in the instrument that judges it and in the
        /// game that ships it.
        /// </para>
        /// <para>
        /// Space deliberately states none, although its dome is inert: it is neither drawn (Space.fx covers the
        /// whole frame) nor read (SpaceLightingConfig states the light rig instead), so changing the player's dome
        /// behind their back to no visible effect would be a silent side effect rather than a setting.
        /// </para>
        /// </summary>
        public static byte SceneDefault(SceneKind scene) => scene switch
        {
            SceneKind.Sea => SEA_DOME,
            SceneKind.Savanna => SAVANNA_DOME,
            SceneKind.Tropical => TROPICAL_DOME,
            SceneKind.Volcano => VOLCANO_DOME,
            SceneKind.Mars => MARS_DOME,
            SceneKind.Storm => STORM_DOME,
            SceneKind.Polar => POLAR_DOME,
            SceneKind.Forest => FOREST_DOME,
            SceneKind.Outback => OUTBACK_DOME,
            SceneKind.Meadow => MEADOW_DOME,
            SceneKind.Desert => DESERT_DOME,
            SceneKind.Mountain => MOUNTAIN_DOME,
            _ => 0,
        };

        /// <summary>
        /// Where the sun stands over a scene under a dome, elevation and azimuth in degrees, without a device: the dome's own
        /// (<c>SUNS</c>), except over a scene that states a sun of its own under the dome it brings (<see cref="StatedSun"/>).
        /// Under any other dome such a scene takes that dome's sun: a dusk's palette and a low day's sun would not be one sky.
        /// <para>
        /// Here beside <see cref="SceneDefault"/>, and not in the scene's config, because the light rig asks it on every path:
        /// the Potato path has no scene renderer and so no configs (<see cref="SkyLightRig.SceneSun"/> is asked for scenes
        /// that replace the sky alone).
        /// </para>
        /// </summary>
        internal static (float Elevation, float Azimuth) SunOver(SceneKind scene, int domeNumber)
        {
            return domeNumber == SceneDefault(scene) && StatedSun(scene) is { } stated ? stated : SUNS[domeNumber - 1];
        }

        /// <summary>
        /// The sun a scene states for itself, elevation and azimuth in degrees as <c>SUNS</c> has them, or null for the sun of
        /// whatever dome is up. One line a scene, and everything reads it: the light, the sun's map, the disc, the clouds, the
        /// intro and the Potato path all take their sun from the rig, and the rig takes it from here.
        /// </summary>
        private static (float Elevation, float Azimuth)? StatedSun(SceneKind scene) => scene switch
        {
            SceneKind.Meadow => (MEADOW_SUN_ELEVATION, SUNS[MEADOW_DOME - 1].Azimuth),
            SceneKind.Desert => (DESERT_SUN_ELEVATION, DESERT_SUN_AZIMUTH),
            SceneKind.Mountain => (MOUNTAIN_SUN_ELEVATION, MOUNTAIN_SUN_AZIMUTH),
            SceneKind.Savanna => (SAVANNA_SUN_ELEVATION, SAVANNA_SUN_AZIMUTH),
            _ => null,
        };

        /// <summary>
        /// Towards the sun over a scene under the dome that is up, normalized by construction. The light rig alone reads it
        /// (<see cref="SkyLightRig.SetSky"/>) and is where callers take the sun from: the light, the shadows, the clouds and
        /// the disc <c>Sky.fx</c> draws are then one sun, and a scene that replaces the sky gets the rig's own. A dome states a
        /// sun of its own since #220 (<c>SUNS</c>, where what an elevation and an azimuth each decide is written); before that
        /// one constant lit all eighteen, so nothing in a frame said whether it was morning or dusk but the two palette colours.
        /// </summary>
        /// <param name="elevationPin">The height in degrees to stand it at instead: an instrument's
        /// (<see cref="SkyLightRig.SunElevationPin"/>). Null everywhere else.</param>
        /// <param name="azimuthPin">The bearing in degrees to stand it on instead, likewise
        /// (<see cref="SkyLightRig.SunAzimuthPin"/>).</param>
        public Vector3 SunDirectionOver(SceneKind scene, float? elevationPin = null, float? azimuthPin = null)
        {
            (float elevation, float azimuth) = SunOver(scene, _domeNumber);

            return SceneRenderer.DirectionFromElevationAzimuth(elevationPin ?? elevation, azimuthPin ?? azimuth);
        }
    }
}
