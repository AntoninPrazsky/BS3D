using Microsoft.Xna.Framework;
using Prazsky.Core.Tools;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// Which of the arena's five members <see cref="ArenaIsland"/> puts out — a <b>measurement</b> surface, not
    /// a look setting, and the only thing on this type that is not a fixed figure.
    /// <para>
    /// It exists because #151 could not otherwise be answered. The arena measured at roughly 27 ms of a 42 ms
    /// frame on the weakest machine, in every scene, and every candidate for <i>which</i> member carries that
    /// — the stone's seven-octave relief, the triplanar taps, the translucent drain over an opaque pit both
    /// drawn <see cref="RasterizerState.CullNone"/>, the metallic beads — was a suspect with no way to take it
    /// out of the frame and look. #155 is the standing reminder of why guessing is not enough: removing
    /// Cavern's entire second <c>ShadeWall</c> call moved its frame time by 0.03 ms.
    /// </para>
    /// <para>
    /// The Testbed's <c>arena=</c> argument drives it (<c>arena=all,-glass</c> and so on). Nothing else sets
    /// it, so every shipped frame draws <see cref="All"/>.
    /// </para>
    /// </summary>
    [Flags]
    public enum ArenaMembers
    {
        /// <summary>Nothing at all — the arena's whole contribution to the frame, in one subtraction.</summary>
        None = 0,

        /// <summary>The dressed stone top and the coping that finishes it (<see cref="IslandMesh.Cap"/>).</summary>
        Cap = 1,

        /// <summary>The cast-concrete drum under the stone (<see cref="IslandMesh.Body"/>).</summary>
        Drum = 2,

        /// <summary>The dark pit shaft behind the glass — drawn in the solid-terrain scenes only either way.</summary>
        Pit = 4,

        /// <summary>The two polished-gold beads ringing the drain's circles.</summary>
        Rims = 8,

        /// <summary>The translucent glass drain funnel.</summary>
        Glass = 16,

        /// <summary>Every member, which is what the game always draws.</summary>
        All = Cap | Drum | Pit | Rims | Glass
    }

    /// <summary>
    /// The arena the game is played on, drawn: the round stone island — a cast-concrete drum with a dressed
    /// stone top and a moulded coping (<see cref="IslandMesh"/>) — the glass drain funnel bored through its
    /// middle, the two polished-gold beads that ring the drain's circles, and the dark pit shaft that backs
    /// the glass in the solid-terrain scenes. It owns the three meshes, the two procedural
    /// <see cref="SurfaceTexture"/>s, the five <see cref="InstancedModelRenderer"/>s and the world matrix; it
    /// existed value-for-value in the Testbed and in the Game until #75, down to every relief, slab and
    /// specular figure — the only numeric disagreement in the whole piece was the ground-proximity anchor,
    /// which <see cref="TOP_Y"/> now settles.
    /// <para>
    /// <b>The frame sequence does not move in here, and that is the constraint that shaped this API.</b> The
    /// draws come in three slices — <see cref="DrawIsland"/>, <see cref="DrawPit"/>,
    /// <see cref="DrawGlass"/> — precisely so each executable can keep placing them itself. The Testbed runs
    /// all three from one method; the Game splits them so its session can put the gun, the balls and the shot
    /// trails between the pit and the glass, and so its front end can run a frame with nothing between them
    /// at all. Anything that unified the three into one <c>Draw</c> would break both. A fourth,
    /// <see cref="DrawRims"/>, lifts the gold bands out of <see cref="DrawGlass"/> for the caller whose
    /// translucents have to stand in front of them (#888: the Game's fires).
    /// </para>
    /// <para>
    /// <b>Sky-lit enrolment stays the caller's too</b>, for the reasons <see cref="SkyLightRig"/> gives: each
    /// executable has its own list and its own reasons (the Testbed's ceiling is always there, the Game's is
    /// rebuilt per level and may be null). What this class contributes is the four renderers that take the
    /// dome — see <see cref="SkyLitRenderers"/> and <see cref="AppendSkyLitTo"/> — and the pit is
    /// deliberately <b>not</b> among them, so no dome bleaches the inside of a hole in the ground.
    /// </para>
    /// <para>
    /// <b>Every figure is a constant on this type rather than a configurable record</b>, and that is load
    /// bearing rather than lazy: the drop cinematic's <c>const float ISLAND_Y = ArenaIsland.TOP_Y</c> is a
    /// <i>constant expression</i>, which will not compile against a property. Nothing has ever varied any
    /// of these per instance, so a config record would be speculative generality bought by breaking a
    /// consumer.
    /// </para>
    /// <para>
    /// <b>The collision floor is not here</b>, because <c>Prazsky.Core</c> cannot reference BepuPhysics: it is
    /// <c>Prazsky.BS3D.Physics.FunnelPhysics.Build</c>, which wants exactly <see cref="TOP_Y"/>,
    /// <see cref="FUNNEL_BOTTOM_Y"/>, <see cref="FUNNEL_TOP_RADIUS"/>, <see cref="FUNNEL_HOLE_RADIUS"/>,
    /// <see cref="FLOOR_RADIUS"/>, <see cref="DISH_DEPTH"/> and <see cref="FUNNEL_SEGMENTS"/>. Hand it those
    /// and the drawn surface and the collided one cannot drift.
    /// </para>
    /// <para>
    /// The component owns no content: the caller loads <c>Shaders/InstancedModel</c> through its own
    /// <c>ContentManager</c> (the libraries have no content pipeline — see CLAUDE.md) and hands the compiled
    /// effect in, keeping ownership of it. Nothing here looks an effect parameter up by name; all five draws
    /// go through <see cref="InstancedModelRenderer"/>, which caches its own handles at construction.
    /// </para>
    /// </summary>
    public sealed class ArenaIsland : IDisposable
    {
        /// <summary>
        /// The plane the whole assembly is built on, and the one figure both executables now read: the stone
        /// top's <b>outer arris</b> (<see cref="IslandMesh"/>'s y = 0, so this is the translation in the
        /// island's world matrix), from which the walkable top dishes down <see cref="DISH_DEPTH"/> to the
        /// drain — so the drain's rim, its gold bead and the pit's mouth all share the <i>lower</i> plane
        /// <c>TOP_Y - DISH_DEPTH</c>, and the collision floor runs between the two by construction. (The
        /// Testbed's old aliases <c>FUNNEL_TOP_Y</c>/<c>PIT_TOP_Y</c> named a single flush plane; the dish is
        /// why there are two now, and <see cref="DISH_DEPTH"/> is the whole difference between them.)
        /// <para>
        /// It is also the <b>ground-proximity darkening anchor</b> the balls' and the gun's renderers are
        /// given (<see cref="InstancedModelRenderer.GroundHeight"/>), and adopting it there is a
        /// <b>deliberate, visible improvement to the Testbed rather than a no-op — do not "restore" the old
        /// number.</b> The Testbed was handing the ball shader −9.49, a value its own comment admitted was
        /// "kept from the old ground-block layout, whose recessed centre block's top sat at −9.5" — geometry
        /// that has since been deleted, so the referent no longer exists. Measured against the shader's
        /// ground-occlusion range of 2.0: a ball resting on the stone got a proximity of
        /// <c>1 − 0.99/2 = 0.505</c> instead of <c>1.0</c>, i.e. about half the contact darkening it should
        /// have, and the effect faded out at y = −7.49 instead of at −6.5. The Game was already correct.
        /// </para>
        /// <para>
        /// <c>const</c> and not <c>static readonly</c>, because two consumers derive from it in constant
        /// expressions (see the class remarks).
        /// </para>
        /// </summary>
        public const float TOP_Y = -8.5f;

        //The arena is a small round island, not a big square plaza: the drain funnel in the centre, a
        //platform around it out to this radius, then its edge and the scene beyond. Kept just big enough to
        //stand the funnel in — the whole point is that the scene (sea, dunes, city…) fills the frame rather
        //than a plaza. The stone runs from the funnel's rim (FUNNEL_TOP_RADIUS, which is also the bore the
        //drain's mouth fills exactly) out to here.
        public const float RADIUS = 26f;

        /// <summary>Drop from the stone top to the drum's underside. The drop cinematic reads it, because it
        /// treats the platform as the solid it is and needs its underside.</summary>
        public const float EDGE_HEIGHT = 5f;

        /// <summary>
        /// Outer edge of the walkable top — the dish's own arris, the one circle of it at <see cref="TOP_Y"/>:
        /// the coping falls away past it, so this and not <see cref="RADIUS"/> is where a collision floor has
        /// to end — otherwise a ball rests on air over the wash. It is exactly what
        /// <c>FunnelPhysics.Build</c>'s <c>floorRadius</c> wants.
        /// <para>
        /// <c>static readonly</c> and not <c>const</c> only because <see cref="IslandMesh.FloorRadius"/> is a
        /// method call; nothing derives from it in a constant expression.
        /// </para>
        /// </summary>
        public static readonly float FLOOR_RADIUS = IslandMesh.FloorRadius(RADIUS);

        //Twice the drain's facet count. The mouldings are small enough that a coarse ring would show its
        //corners along the bright chamfer lines, which is exactly where the eye is drawn.
        //
        //(Forward-referencing FUNNEL_SEGMENTS is safe because both are const: a static field initialiser
        //only sees the fields declared above it, so a later reorder of a static readonly pair like this
        //would silently leave the island's segment count at zero. That trap is why the Game made the drain's
        //figures const in the first place, and all of them stay const here.)
        public const int SEGMENTS = FUNNEL_SEGMENTS * 2;

        //World units one tile of each procedural texture spans, far finer than the 30 the marble photograph
        //was mapped at — where one tile covered more than half the platform and no grain read at all.
        public const float STONE_SPAN = 4f;
        public const float CONCRETE_SPAN = 3.5f;

        //Under the figure the old flat disc carried, and the reason is worth keeping: the photograph it used
        //to project was black over half its canvas, so it was silently acting as an exposure control. Same
        //vantage, same nominal albedo, only the texture swapped: the top face measured 151 grey with the
        //broken photograph and 181 with a texture whose mean is 1 by construction — half a stop brighter for
        //a number nobody changed. Any albedo carried over from the old surface arrives overexposed.
        public static readonly Vector3 STONE_COLOR = new(0.52f, 0.51f, 0.49f);

        //Concrete: a plain cool concrete grey, within a hair of the cannon's own steel (each executable's
        //CANNON_COLOR) — and deliberately NOT tuned bluer than that. A vertical face in this world comes
        //back distinctly warm, because the key light is carried halfway to the horizon colour
        //(SkyLightRig.SKY_TINT_STRENGTH) and half of the hemisphere ambient it can see is the ground bounce,
        //which is that horizon again. That is the rig doing what it exists to do: measured in the same frame,
        //the cannon's steel reads 89,57,35 and this wall 82,51,31, and the city's facades are the same
        //family. An albedo pushed blue to cancel it would make the platform the one object in the scene that
        //does not take the light everything else does. Not darker than the stone it carries, either — a wall
        //that starts dark as well ends up a black band with no material in it. (See STONE_COLOR for why both
        //albedos read lower than they used to.)
        public static readonly Vector3 CONCRETE_COLOR = new(0.45f, 0.47f, 0.50f);

        /// <summary>
        /// Radius of the island's footprint that the solid-terrain shaders clip out of the ground, a couple
        /// of units inside the rim so the terrain tucks under the stone edge with no gap. Push it into
        /// <see cref="SceneRenderer.TerrainHoleRadius"/>.
        /// <para>
        /// The map editor sets it by its island switch (#1210): this radius with the island shown, <c>0</c> with it off,
        /// so a field with nothing under it hangs over whole ground.
        /// </para>
        /// </summary>
        public const float TERRAIN_HOLE_RADIUS = RADIUS - 2f;

        //The drain funnel that replaces the recessed centre: a glass cone the shot balls fall into and roll
        //down, dropping through the hole at the bottom — below the map, where the caller's kill plane removes
        //them. The top rim sits at the foot of the stone dish (TOP_Y - DISH_DEPTH) and is sized to the old
        //bath, so it catches the balls the dish rolls in; the walls are steep (~55 degrees) so the balls run down to the hole rather
        //than resting.
        public const float FUNNEL_TOP_RADIUS = 14f;   //the mouth; the island's bore is cut to exactly this, and the gold bead rings the junction
        public const float FUNNEL_HOLE_RADIUS = 1.8f; //the hole at the bottom, comfortably wider than a ball
        public const float FUNNEL_BOTTOM_Y = -27.5f;  //~18 below the rim: a wall steep enough to run a ball down
        public const int FUNNEL_SEGMENTS = 64;

        //What the drain is DRAWN at (#423), apart from FUNNEL_SEGMENTS, which is what the physics builds its collision
        //mesh from and so what the balls roll on. At 64 the gold band's outer edge read as a polygon against the stone,
        //a 1.37-unit chord at the mouth. At 256 the chord is 0.34, and the drawn cone stands at most 0.017 off the
        //collision cone's flats (14 x (1 - cos(pi/64))), under a tenth of a ball radius and inside the gold bands'
        //EDGE_SINK (FunnelRimsMesh). The glass's concentric bands are the fix for its fan of wedges; see FunnelMesh's `bands`.
        public const int FUNNEL_DRAWN_SEGMENTS = 256;
        public const int FUNNEL_GLASS_BANDS = 16;

        //How much wider the DRAWN hole is than the collision hole (#762), the drawn mouth staying at FUNNEL_TOP_RADIUS: the
        //glass and its gold hole band stand outside the surface the balls roll on by this much at the tip, tapering to
        //nothing at the mouth. They used to coincide exactly, a sheet of no thickness, so any contact penetration at all
        //put a cap of ball through the glass, and seen from below at the tip - the owner's vantage, the sea's and the drop
        //cinematic's - the balls clipped through it. How deep a ball's surface goes past the wall grows with the pile
        //pressing on it: 0.025 under a 55-ball drop, 0.055 under the 284- and 311-ball drops a Cut lets go in City
        //(2026-10-07, a temporary probe over every falling ball each step), always in the lower third where the pile
        //jams at the hole. 0.1 here left that drop 0.007 short of the drawn glass, so it is 0.2: 0.165 off the wall at the
        //tip (the wall leans 34 degrees off vertical) and about 0.13 a fifth of the way up, where the deepest was measured
        //- over twice it; a ball resting on the wall sits that far off the drawn glass, a sixth of its diameter at the very
        //most. The physics keeps FUNNEL_HOLE_RADIUS (GameplayScreen, FunnelPhysics), so no ball's path changes.
        public const float FUNNEL_GLASS_CLEARANCE = 0.2f;
        public const float FUNNEL_DRAWN_HOLE_RADIUS = FUNNEL_HOLE_RADIUS + FUNNEL_GLASS_CLEARANCE;

        /// <summary>
        /// How far the stone top falls from its outer arris (<see cref="FLOOR_RADIUS"/>, which stays at
        /// <see cref="TOP_Y"/>) to the drain's mouth: the walkable ring is a shallow dish (~6.4° over the
        /// 10.7-unit run), so a ball that lands on the stone rolls into the glass and out through the hole
        /// instead of coming to rest — on a big map most released balls used to land on the flat ring and
        /// simply stay there, and the wider the field the smaller the share the drain ever swallowed. Bepu
        /// spheres carry no rolling resistance (friction resists sliding, not rolling), so this grade is
        /// plenty; the drain's rim, its gold bead and the pit's mouth all sit this far below
        /// <see cref="TOP_Y"/>, and <c>FunnelPhysics.Build</c> must be handed the same figure or balls rest
        /// on air over the drawn stone.
        /// </summary>
        public const float DISH_DEPTH = 1.2f;

        /// <summary>
        /// World Y of the walkable stone at a horizontal distance <paramref name="radius"/> from the
        /// island's centre — which is the world origin: the island never moves, so a world position's own
        /// XZ length is its radius here. <see cref="TOP_Y"/> at and past the outer arris
        /// (<see cref="FLOOR_RADIUS"/>) — beyond it the coping falls away and then nothing, but a gun
        /// orbiting off the island (a big map does that) holds the arris plane, the one plane the eye takes
        /// for the ground there — falling linearly by <see cref="DISH_DEPTH"/> to the drain's mouth
        /// (<see cref="FUNNEL_TOP_RADIUS"/>), and held at the mouth's rim inside it, where there is no stone
        /// at all, only glass. The dish is a single straight lathe span and the cap has no radial
        /// irregularity (only the concrete drum wobbles — see <see cref="IslandMesh"/>), so this <b>is</b>
        /// the drawn surface and the collided one, exactly, to within their faceting.
        /// </summary>
        public static float FloorHeightAt(float radius)
        {
            if (radius >= FLOOR_RADIUS) return TOP_Y;
            if (radius <= FUNNEL_TOP_RADIUS) return TOP_Y - DISH_DEPTH;

            return TOP_Y - DISH_DEPTH * (FLOOR_RADIUS - radius) / (FLOOR_RADIUS - FUNNEL_TOP_RADIUS);
        }

        //The drain funnel is glass; the platform around it is a cast-concrete drum with a dressed stone top
        public static readonly Vector3 FUNNEL_GLASS_COLOR = new(0.42f, 0.62f, 0.72f);

        /// <summary>
        /// More opaque than the glass ceiling plate, so the drain reads clearly as a solid frosted-glass
        /// funnel rather than as an almost-invisible sheet — or as a hole.
        /// </summary>
        public const float FUNNEL_GLASS_ALPHA = 0.55f;

        //A polished-gold band runs around both circles of the funnel (the wide top rim and the small bottom
        //hole), which is what makes the glass drain read at a glance — it rings exactly the junction where
        //the stone meets the glass. Brushed gold let into the stone since #1287 (InstancedModelRenderer.InlaidGold,
        //InstancedModel/InlaidGold.fxh): FUNNEL_RIM_SPECULAR is the alloy, and the metal has no diffuse body.
        //FUNNEL_RIM_COLOR is that body on the Potato path alone, whose program draws the band as the plain
        //metallic material did (Metalness = 1).
        //
        //It lies FLAT on the surface it rings rather than standing proud of it — the top band on the stone
        //dish, the bottom one on the glass cone — see FunnelRimsMesh on why a raised bead was the wrong
        //shape at the one junction every released ball rolls across (#94). The top band also WRAPS the lip,
        //turning the crease and running a little way down over the glass, so no stone can show between the gold
        //and the glass — see FunnelRimsMesh on why burying that edge instead drew the strip it was hiding (#237).
        public static readonly Vector3 FUNNEL_RIM_COLOR = new(0.62f, 0.44f, 0.13f);   //warm gold diffuse (sRGB), Potato only
        public static readonly Vector3 FUNNEL_RIM_SPECULAR = new(1f, 0.83f, 0.48f);   //gold reflectance (sRGB)
        public const float FUNNEL_RIM_SPECULAR_POWER = 80f;                           //polished: a tight highlight

        //Radial widths, carried over from the tori these replaced: each band is as wide as its bead was
        //across, so the gold reads at the size the drain was tuned to look right at.
        public const float FUNNEL_RIM_TOP_WIDTH = 1f;                                 //band width at the mouth
        public const float FUNNEL_RIM_HOLE_WIDTH = 0.6f;                              //band width at the hole

        /// <summary>
        /// Rise per unit of radius of the walkable dish, going outwards from the drain's mouth to the outer
        /// arris — the same straight span <see cref="FloorHeightAt"/> interpolates along, as the one figure
        /// rather than as a second copy of it. It is what lets the top gold band lie on the stone instead of
        /// hovering horizontally over a sloped surface.
        /// </summary>
        public static readonly float DISH_GRADE = DISH_DEPTH / (FLOOR_RADIUS - FUNNEL_TOP_RADIUS);

        //The dark pit shaft behind the glass drain, drawn in the solid-terrain scenes only
        //(SceneRenderer.IsSolidTerrainScene: mountains, meadow, savanna, desert, forest). Those scenes are a
        //flat clearing at the island's foot, so their ground plane would slice straight across the funnel
        //just under its rim; the terrain shaders cut the island's footprint out of it (TERRAIN_HOLE_RADIUS),
        //and without a dark backing the ~55 %-opaque glass would then show the bright sky haze straight
        //through the hole and read as a glass ring lying on the ground, not as a drain. It must HUG the glass
        //funnel — a wide cone would hide behind the disc's stone ring and leave the bright hole showing
        //through the narrow (radius 14) aperture — and since #291 the hug is LITERAL: the shaft is a
        //two-band FunnelMesh polyline sharing the funnel's mouth, running PIT_SHEATH_CLEARANCE outside the
        //glass down to just past its hole, then a narrow throat on down past the caller's kill plane. It
        //was one straight cone from the mouth to PIT_BOTTOM_Y, which — being 18.5 units longer than the
        //glass on the same mouth — sat WIDER than the glass at every depth and read from outside, wherever
        //a vantage gets under a solid scene's terrain (the free camera, the editor, any terrain dip), as a
        //long dark spike nothing inside the drain accounts for: the owner's "outer shell doesn't match the
        //inside". Sheathed, the outside reads as the bowl's own underside with a drain pipe below it — the
        //same object as the view down into it. A ball still runs down the glass into darkness and is culled
        //inside the throat, not against the bright sky. Near-matte (its specular ambient turned right down)
        //so no dome bleaches the well; the gold beads hide the mouth ring it shares with the funnel and the
        //knee at the glass hole. Visual only — the drain's own mesh is the floor. Not drawn in the sea
        //(water fills it), in the two cities (their own canyon falls away below the island) or in the
        //sky-replacing scenes (nothing down there to hide a ball against).
        public const float PIT_BOTTOM_Y = -46f;                                  //below either caller's kill plane, so balls vanish inside the pit
        public const float PIT_HOLE_RADIUS = 1.2f;                               //nearly closed at the bottom: a dark receding throat
        public const float PIT_SHEATH_CLEARANCE = 0.35f;                         //how far outside the glass hole the sheath's knee sits: outside at every depth (the gap grows 0 -> this, mouth to hole), never poking through
        public static readonly Vector3 PIT_COLOR = new(0.03f, 0.03f, 0.035f);    //near-black, a touch cool
        private const float PIT_SPECULAR_POWER = 1f;                             //rough: what is left of the sky in it is the dome's average

        private readonly GraphicsDevice _device;

        //One mesh per shape (#533), all built at load - six pairs of lathes at SEGMENTS facets is nothing -
        //and the one the scene wears re-pointed under the two renderers per draw. Which one is up is kept, so
        //the swap costs a compare on every frame the scene does not change.
        private readonly IslandMesh[] _islandMeshes;
        private IslandShape _shape = IslandShape.Stone;
        private readonly SurfaceTexture _stoneTexture, _concreteTexture;
        private readonly InstancedModelRenderer _capRenderer, _bodyRenderer;

        //The desert's drift (#550): the bank of sand the wind leaves against the drum's windward face, a mesh of
        //its own under its own renderer, drawn after the drum in the desert only (it receives the sun's map and
        //does not cast into it - see DrawShadow). Built once like everything here: the desert's wind is fixed in
        //its config.
        private readonly SandDriftMesh _driftMesh;
        private readonly InstancedModelRenderer _driftRenderer;
        private readonly ModelInstance[] _driftInstance = new ModelInstance[1];

        //The station's thrusters (#954): the pods' shells and their glowing cores, and where the five hang
        private readonly LatheMesh _thrusterMesh, _thrusterCoreMesh;
        private readonly InstancedModelRenderer _thrusterRenderer, _thrusterCoreRenderer;
        private readonly BasicEffectParams _thrusterCoreParams;
        private readonly ModelInstance[] _thrusterInstances = new ModelInstance[THRUSTER_COUNT];
        private bool _driftDrawn;

        private readonly FunnelMesh _funnelMesh;
        private readonly InstancedModelRenderer _funnelRenderer;
        private readonly FunnelRimsMesh _funnelRimsMesh;
        private readonly InstancedModelRenderer _funnelRimsRenderer;
        private readonly BasicEffectParams _funnelRimEffectParams;

        private readonly FunnelMesh _pitMesh;
        private readonly InstancedModelRenderer _pitRenderer;

        //Two matrices, two planes. The island's own mesh is built about the stone top's outer arris (TOP_Y),
        //while the drain family — the glass, its gold beads and the pit — shares the dish's low inner lip
        //(TOP_Y - DISH_DEPTH), each mesh laying its mouth at its own local y = 0. Before the dish all four
        //were flush at TOP_Y and this was one translation; DISH_DEPTH is the whole difference. Built once
        //here and never touched again — nothing in this piece moves.
        private readonly Matrix _world;
        private readonly Matrix _drainWorld;

        //The renderers that take the sky palette, in draw order, as a fixed array built once. The pit is
        //absent on purpose (see the class remarks and SkyLightRig's own).
        private readonly InstancedModelRenderer[] _skyLit;

        /// <summary>
        /// What the island is made of in one scene (#404): the cap's and the drum's albedo (sRGB, the same space
        /// as <see cref="STONE_COLOR"/>), how polished each is (their <c>SpecularAmbientStrength</c>) and how big
        /// the cap's slabs are — read only by the shapes that lay any since #550: the plinth's expansion joints,
        /// the machined disc's panel lines. The authored stone is an outcrop of rock now, not a paved floor.
        /// </summary>
        private readonly record struct IslandLook(Vector3 Cap, Vector3 Drum, float CapPolish, float DrumPolish, float Slab);

        //THE ISLAND PER SCENE (#404). One island design stood in all twenty scenes - the dressed grey stone and
        //concrete that came out of the Testbed - so a desert, a volcano, a polar ice sheet and deep space all
        //stood their cannon on the identical slab. This is the issue's first concrete pass, MATERIAL ONLY: the
        //geometry, the joints, the relief and the detail textures stay, and what changes is the colour, the
        //polish and the slab size, read off the references #441 rendered for the islands and off each scene's
        //own ground. The authored stone stays where it already belonged (the meadow's pale limestone, and the sea's
        //until #536 made it a sea stack), and those scenes draw exactly as before - no tint at all.
        private static readonly IslandLook DEFAULT_LOOK = new(STONE_COLOR, CONCRETE_COLOR, 0.14f, 0.08f, 2f);

        //The dream's island as the Potato path draws it: one pastel tint, since its island has no marble (#779)
        private static readonly IslandLook POTATO_DREAM_LOOK = new(new Vector3(0.78f, 0.67f, 0.78f), new Vector3(0.66f, 0.59f, 0.74f), 0.32f, 0.20f, 2.5f);

        //The dream's island (#779): the scene's own palette, read off its config so the marble cannot drift off the sky it
        //stands in; how strongly the cap and the drum are banded and how much thin film each shows; and the ring of light
        //inlaid in the top, 0.45 inside the floor's arris (a true circle, so the ring is one too), its half-width and its
        //radiance - at the glare's edge, so it glows without blooming the top white.
        private static readonly DreamPaletteConfig DREAM_PALETTE = new DreamSceneConfig().Palette;
        private const float DREAM_CAP_MARBLE = 1f, DREAM_DRUM_MARBLE = 0.6f;
        private const float DREAM_CAP_SHEEN = 0.35f, DREAM_DRUM_SHEEN = 0.7f;
        private const float DREAM_CAP_GLOW = 0f, DREAM_DRUM_GLOW = 0.1f;
        //The recess under the roll the drips run down (IslandMesh's melting shape: its wall stands about 1.05 inside the
        //roll's face and a drip's face 0.14 to 0.4): in shade from 0.55 inside the rim, fully by 1.15
        private static readonly Vector3 DREAM_RECESS = new(RADIUS - 0.55f, RADIUS - 1.15f, 0.55f);
        private static readonly Vector3 DREAM_RING = new(IslandMesh.FloorRadius(RADIUS) - 0.45f, 0.09f, 1.1f);

        //The space station's deck (#954): the ring seams round the drain (the collar's edge, then two rings between the
        //wedge bands), how many wedges the bands are cut into, the hazard arcs inside the floor's arris, and the light strip
        //in the rim's groove - a cool blue at a radiance that blooms, as every reference lights it.
        private static readonly Vector3 STATION_RINGS = new(FUNNEL_TOP_RADIUS + 1.3f, FUNNEL_TOP_RADIUS + 4.6f, FUNNEL_TOP_RADIUS + 8f);
        private static readonly Vector2 STATION_SPOKES = new(16f, 24f);
        private static readonly Vector2 STATION_HAZARD = new(IslandMesh.FloorRadius(RADIUS) - 1.3f, IslandMesh.FloorRadius(RADIUS) - 0.25f);
        private static readonly Vector4 STATION_STRIP = new(TOP_Y + IslandMesh.STATION_GROOVE_TOP + 0.01f,
            TOP_Y + IslandMesh.STATION_GROOVE_BOTTOM - 0.01f, RADIUS - 0.05f, 2.2f);
        private static readonly Vector3 STATION_STRIP_COLOR = new(0.30f, 0.62f, 1.55f);

        //THE STATION'S THRUSTERS (#954): the owner asked for "rocket engines that hold it in place - just simple ones". Five
        //pods hang from the hull's flat ring (IslandMesh.THRUSTER_MOUNT_Y), as both reference models hang them: a mount
        //collar, a housing, a band, a throat and a bell, and inside the bell a glow of the strip's blue, steady (#401: no
        //strobe). Wide and squat: their foot stops about 0.2 above the drop cinematic's clearance under the drum
        //(DropCinematic's STONE_CLEARANCE, 1.5 under EDGE_HEIGHT), so no lens it keeps out of the island stands in a pod,
        //and a pod as long as the references' would reach into it.
        private const int THRUSTER_COUNT = 5;
        private const float THRUSTER_RADIUS = RADIUS - 5.3f;
        private const float THRUSTER_PHASE = 0.3f;
        private static readonly Vector3 THRUSTER_COLOR = new(0.46f, 0.48f, 0.52f);
        private static readonly Vector3 THRUSTER_GLOW = new(0.90f, 1.25f, 1.65f);

        //The pod's outside, the mount at y 0 (a hair up into the hull) to the bell's lip, and the bell's glowing inside
        private static readonly LathePoint[] THRUSTER_SHELL =
        {
            new(0f, 0.05f),
            new(1.58f, 0.05f, crease: true),
            new(1.58f, -0.22f, crease: true),   //the mount collar
            new(1.27f, -0.28f, crease: true),
            new(1.27f, -1.02f, crease: true),   //the housing
            new(1.42f, -1.10f, crease: true),
            new(1.42f, -1.22f, crease: true),   //a band
            new(0.93f, -1.32f, crease: true),
            new(0.69f, -1.40f),                 //the throat
            new(0.93f, -1.60f),
            new(1.20f, -1.80f),
            new(1.32f, -1.90f, crease: true),   //the bell's lip
            new(1.23f, -1.92f, crease: true)
        };
        private static readonly LathePoint[] THRUSTER_CORE =
        {
            new(1.23f, -1.92f, crease: true),
            new(0.90f, -1.66f),
            new(0.60f, -1.44f),
            new(0f, -1.40f)
        };

        //The dunes' pale sand (DesertSceneConfig.SandColorPale, brought to sRGB like STONE_COLOR): the drift's own
        //colour and the film of it on the desert island's top.
        private static readonly Vector3 SAND_DRIFT_COLOR = new(0.86f, 0.70f, 0.50f);

        //The drift's figures (#550): it starts inside the drum's surface so no seam can open whatever the drum's
        //wobble does, stands 2.6 units up the face the wind hits, runs six and a half out onto the clearing's
        //flat sand, and covers 220 degrees of the drum, tapering to nothing at its ends.
        private const float DRIFT_INNER_RADIUS = RADIUS - 1.3f;
        private const float DRIFT_HEIGHT = 2.6f;
        private const float DRIFT_REACH = 6.5f;
        private const float DRIFT_HALF_ARC = 1.9f;

        /// <summary>The scene's island as it is authored: the cap's and the drum's colour (sRGB). For the tests.</summary>
        internal static Vector3[] StoneOf(SceneKind scene)
        {
            IslandLook look = LookFor(scene, potato: false);
            return new[] { look.Cap, look.Drum };
        }

        private static IslandLook LookFor(SceneKind scene, bool potato) => scene switch
        {
            //Polished pale concrete and brushed steel, laid in bigger plates: a plaza on a rooftop
            SceneKind.City => new(new Vector3(0.53f, 0.54f, 0.56f), new Vector3(0.36f, 0.38f, 0.41f), 0.20f, 0.18f, 3f),
            //Dark polished granite, so the neon has something to lie in - and WET since #537, after rain: the
            //polish is what mirrors the towers' signs into the top, and 0.42 was a dry polish.
            SceneKind.NeonCity => new(new Vector3(0.17f, 0.17f, 0.20f), new Vector3(0.14f, 0.14f, 0.17f), 0.62f, 0.40f, 2.5f),
            //Ochre sandstone, and the desert's paler, sun-bleached one
            SceneKind.Savanna => new(new Vector3(0.62f, 0.54f, 0.42f), new Vector3(0.52f, 0.44f, 0.34f), 0.12f, 0.07f, 2f),
            SceneKind.Desert => new(new Vector3(0.74f, 0.62f, 0.46f), new Vector3(0.64f, 0.52f, 0.38f), 0.12f, 0.07f, 2.2f),
            //Blue-grey granite
            SceneKind.Mountain => new(new Vector3(0.50f, 0.52f, 0.55f), new Vector3(0.40f, 0.42f, 0.45f), 0.16f, 0.09f, 2f),
            //Plain grey stone, as every reference of a stone floor in a wood draws it (#1285); the moss is the drum's height band
            //(the dressing's, below). Green over the whole of it read as olive paint under the lamps
            SceneKind.Forest => new(new Vector3(0.47f, 0.475f, 0.46f), new Vector3(0.385f, 0.39f, 0.375f), 0.10f, 0.06f, 2f),
            //Machined plates of pale metal on a dark hull - the station's deck a shade paler since #954, as the references
            //lay it, so its plates read against the hull and the void
            SceneKind.Space => new(new Vector3(0.54f, 0.56f, 0.60f), new Vector3(0.26f, 0.28f, 0.32f), 0.22f, 0.20f, 4f),
            //Polished pastel marble (#779): a pale ground the dream's own technique bands in the scene's palette (the swirl
            //carries the hue, so the base is near white), glassier than any stone. The Potato path, which has no marble,
            //keeps the pastel tint it shipped with.
            SceneKind.Dream => potato ? POTATO_DREAM_LOOK : new(new Vector3(0.84f, 0.82f, 0.86f), new Vector3(0.78f, 0.75f, 0.84f), 0.42f, 0.30f, 2.5f),
            //Wet dark rock - WET since #535: the polish is the river's and the crystals' light standing on the
            //cap as a sheen, which 0.30 read as damp and 0.48 reads as dripping.
            SceneKind.Cavern => new(new Vector3(0.31f, 0.32f, 0.34f), new Vector3(0.25f, 0.26f, 0.28f), 0.48f, 0.36f, 2f),
            //Grey regolith concrete
            SceneKind.Moon => new(new Vector3(0.50f, 0.49f, 0.48f), new Vector3(0.42f, 0.42f, 0.42f), 0.08f, 0.05f, 2.5f),
            //Red sandstone
            SceneKind.Outback => new(new Vector3(0.66f, 0.41f, 0.27f), new Vector3(0.54f, 0.33f, 0.22f), 0.10f, 0.06f, 2f),
            //Pale coral limestone
            SceneKind.Tropical => new(new Vector3(0.80f, 0.78f, 0.72f), new Vector3(0.68f, 0.64f, 0.56f), 0.14f, 0.08f, 2f),
            //A SEA STACK (#536): dark, wet, layered rock out of the sea, where #404 had kept the authored pale
            //limestone - spray keeps the top damp, so the cap mirrors a little more of the sky than dry stone does
            SceneKind.Sea => new(new Vector3(0.50f, 0.47f, 0.42f), new Vector3(0.46f, 0.43f, 0.38f), 0.22f, 0.14f, 2f),
            //Black basalt
            SceneKind.Volcano => new(new Vector3(0.18f, 0.17f, 0.17f), new Vector3(0.14f, 0.13f, 0.13f), 0.14f, 0.08f, 2f),
            //Rust-red rock, the plain's own - and since #538 the top a DARKER WEATHERED CRUST than the fresh rock
            //the drum shows in its beds (the top was the drum's colour a shade up until then)
            SceneKind.Mars => new(new Vector3(0.44f, 0.30f, 0.22f), new Vector3(0.56f, 0.41f, 0.31f), 0.08f, 0.05f, 2.4f),
            //Rain-dark slate
            SceneKind.Storm => new(new Vector3(0.37f, 0.39f, 0.42f), new Vector3(0.30f, 0.32f, 0.35f), 0.18f, 0.12f, 2f),
            //Glacier ice: pale, blue in its depth, polished
            SceneKind.Polar => new(new Vector3(0.80f, 0.87f, 0.93f), new Vector3(0.62f, 0.74f, 0.84f), 0.42f, 0.30f, 3f),
            //Lake ice under the aurora (#534, "ice standing in ice"): darker and greyer than the polar glacier since #963,
            //whose moonlit snow round it is the brightest thing in the picture - the old pale ice outshone the snow it
            //stood in. It was frosted stone until #534. The Potato path's too since its snow is moonlit as well (#1044)
            SceneKind.Aurora => new(new Vector3(0.50f, 0.57f, 0.64f), new Vector3(0.42f, 0.50f, 0.58f), 0.30f, 0.22f, 2f),
            //Glossy black, for the grid's light to run in
            SceneKind.Grid => new(new Vector3(0.14f, 0.15f, 0.19f), new Vector3(0.12f, 0.13f, 0.16f), 0.45f, 0.30f, 3f),
            //The big top's pedestal (#690): a performer's tub at the island's scale - an ivory varnished top on a lacquered
            //circus-red drum, the two colours every reference's ring is painted in
            SceneKind.Circus => new(new Vector3(0.80f, 0.72f, 0.58f), new Vector3(0.62f, 0.14f, 0.11f), 0.30f, 0.34f, 3f),
            _ => DEFAULT_LOOK
        };

        /// <summary>
        /// What the drain's ring is in one scene (#404): the band's albedo, the reflectance it mirrors the sky
        /// in, and how hard it mirrors it (<c>SpecularAmbientStrength</c>) — which is the dial that turned out
        /// to matter. The <b>glass</b> is deliberately not in here; see <see cref="DrainLookFor"/>.
        /// <para>
        /// <b>The desktop's ring is brushed gold since #1287 and reads the polish as the metal's age</b>: below 1 it is an
        /// older, darker gold, which the same three scenes need for the same reason (docs/scenes/drain.md has what it
        /// measures). It does not read the albedo. The figures under <see cref="BLEACHED_SKY_POLISH"/> and
        /// <see cref="DrainLookFor"/> are the plain metallic material's, which the Potato path's band still is.
        /// </para>
        /// </summary>
        private readonly record struct DrainLook(Vector3 Rim, Vector3 RimSpecular, float Polish);

        private static readonly DrainLook DEFAULT_DRAIN = new(FUNNEL_RIM_COLOR, FUNNEL_RIM_SPECULAR, 1f);

        /// <summary>
        /// How hard the ring mirrors the sky in the three scenes below. The default is 1 — the band is
        /// <i>entirely</i> a mirror — and that is what bleaches it under a bright dome; at this the gold's own
        /// diffuse carries the band and the sky only glints off it.
        /// <para>
        /// <b>⚠ It is not a dial to split the difference on: the response is V-shaped and 0.45 is near its
        /// floor.</b> Lowering the polish walks the band from "mirror of a bright sky" towards "its own gold",
        /// and on a pale warm cap the stone's colour lies <i>between</i> those two — so a middling value moves
        /// the band onto the cap rather than off it. Measured on the desert, ring against cap in the frame:
        /// <b>1.0 → 5.7 dE, 0.45 → 5.5, 0.15 → 13.3</b>. The first pass shipped 0.45 and measured no change at
        /// all, which is what sent anyone looking. The beach, whose cap is paler than both endpoints, rises
        /// monotonically instead (7.9 → 16.0 → 23.6) and would have hidden it.
        /// </para>
        /// </summary>
        private const float BLEACHED_SKY_POLISH = 0.15f;

        /// <summary>
        /// THE DRAIN PER SCENE (#404, second pass). It changes <b>three</b> scenes of the twenty, and the
        /// three are not the ones the obvious analysis picked.
        /// <para>
        /// The band's job is fixed: it rings the exact junction where the stone cap meets the glass, and it is
        /// what makes the drain read at a glance (#94, #109, #237). #404's first pass gave nineteen scenes
        /// their own cap colour <i>underneath</i> it without asking whether the gold still separated from what
        /// it is now drawn against.
        /// </para>
        /// <para>
        /// <b>⚠ The albedo analysis gave the wrong answer, and it is recorded because it is convincing.</b>
        /// CIEDE2000 between the ring's authored diffuse and each cap's says gold is weakest on the four warm
        /// rocks — outback 13.0 dE, Mars 13.0, savanna 14.0, desert 16.9 against the meadow's 21.8 — because
        /// gold sits at Lab hue 77° and those are the only chromatic caps near it (desert 78°, savanna 81°).
        /// A whole pass was built on that and it was <b>refuted by sampling the actual frames</b>: over
        /// twenty captures from one fixed camera, ring against cap in the shaded picture reads <b>tropical
        /// 7.9, desert 5.7, savanna 13.1</b> — and <b>Mars 24.1 and outback 24.9</b>, comfortably above the
        /// meadow's 15.8. Two of the four the albedo model condemned are fine, and the beach it cleared at
        /// 30.6 dE is the worst in the game. Albedo is not what the eye gets.
        /// </para>
        /// <para>
        /// <b>The mechanism is the polish, not the hue.</b> The rims run <c>SpecularAmbientStrength</c> 1 with
        /// <c>Metalness</c> 1, so the band is a mirror of the sky tinted by its own reflectance — and under a
        /// bright dome over pale stone it stops being gold: sampled on the tropical beach the band comes back
        /// <c>0.82, 0.76, 0.58</c>, which is bleached sky, against a cap of <c>0.80, 0.76, 0.64</c>. The three
        /// failures are exactly the three brightest, palest caps under the sunniest domes, and the two red
        /// rocks pass because their dimmer, warmer light never blows the mirror out.
        /// </para>
        /// <para>
        /// <b>So the fix is to stop those three mirroring so hard</b> rather than to change the metal: at
        /// <see cref="BLEACHED_SKY_POLISH"/> the gold's own diffuse carries the band again, and the three go
        /// to <b>desert 13.3, savanna 14.4, tropical 23.6</b> while the other seventeen sample
        /// <i>identically</i> in all three builds. Swapping in a cool metal — the albedo analysis's answer —
        /// would have been actively worse here, because steel bleaches paler than gold does. The gold stays
        /// the game's one piece of furniture in all twenty.
        /// </para>
        /// <para>
        /// <b>The glass is deliberately left alone in all twenty.</b> It never has to separate from the cap —
        /// the ring is between them by construction, and behind it is either the dark pit sheath or the scene
        /// itself. Nothing measured says it merges with anything. See "The drain per scene" in
        /// docs/scenes.md for what the #441 references suggested instead and why it is a follow-up: the Mars
        /// island kept its gold by laying a broad steel apron between the red rock and the band, which is
        /// geometry rather than colour.
        /// </para>
        /// </summary>
        private static DrainLook DrainLookFor(SceneKind scene) => scene switch
        {
            //The three brightest, palest caps under the sunniest domes: the band mirrors the sky into the
            //same value as the stone it rings. Same gold, less mirror.
            SceneKind.Tropical or SceneKind.Desert or SceneKind.Savanna =>
                DEFAULT_DRAIN with { Polish = BLEACHED_SKY_POLISH },
            _ => DEFAULT_DRAIN
        };

        //The tint that turns a material authored at STONE_COLOR (or CONCRETE_COLOR) into another albedo:
        //InstancedModelRenderer reduces the material to its luminance and multiplies by 1.25 before applying a
        //tint, so the tint that lands a colour exactly is that colour over the product.
        /// <summary>
        /// THE ISLAND'S SHAPE PER SCENE (#533), resolved where its material is: which of the ten silhouettes
        /// (<see cref="IslandShape"/>) a scene stands its cannon on. The families follow the ground each scene
        /// draws — a block of the volcano's own basalt, a floe on the two ice sheets, a weathered coral platform
        /// where there is a sea, a machined disc on the grid, a space station's deck in space (#954), a melting pearl in
        /// the dream (#779), a poured plinth on the two cities' rooftops, a monolith's stub on the outback's red soil and a
        /// landing pad cut into the Moon's regolith (#538), and the authored stone for every scene whose ground is rock,
        /// sand, snow or grass.
        /// </summary>
        private static IslandShape ShapeFor(SceneKind scene) => scene switch
        {
            SceneKind.Volcano => IslandShape.Basalt,
            SceneKind.Polar or SceneKind.Aurora => IslandShape.Ice,
            SceneKind.Tropical or SceneKind.Sea => IslandShape.Coral,
            SceneKind.Space => IslandShape.Station,
            SceneKind.Grid => IslandShape.Machined,
            SceneKind.City or SceneKind.NeonCity or SceneKind.Circus => IslandShape.Plinth,
            SceneKind.Outback => IslandShape.Monolith,
            SceneKind.Moon => IslandShape.Pad,
            SceneKind.Dream => IslandShape.Melt,
            _ => IslandShape.Stone
        };

        /// <summary>
        /// What a shape's surfaces are cut with (#533): the cap's relief and joint grid and the drum's, per draw
        /// like the material. <c>CapSlab</c> below 0 keeps the material's own slab size (the stone families,
        /// where the coursing is the material's); 0 cuts no joints at all (ice, coral); the machined disc and
        /// the plinth cut their own panel lines. The drum's joints are what make the basalt read as columns —
        /// the grid is cut in world X and Z on every face, so on a vertical wall it is vertical lines.
        /// <c>DrumWarp</c> (#538) bends the drum's grid — the monolith's flutes wander down its side. <c>CapWarp</c>
        /// exists for the same bend on a top and <b>no shape sets it any more</b>: the owner's ruling of 2026-09-24
        /// is that joints between tiles never wander (the ice's "fractures", Mars's and the desert's dusted cracks
        /// and the monolith's top all read as wavy paving), so a top either has the authored stone's straight
        /// coursing or no joints at all.
        /// </summary>
        private readonly record struct IslandRelief(float CapReliefFrequency, float CapReliefStrength,
            float CapJointWidth, float CapJointDepth, float CapSlab,
            float DrumSlab, float DrumJointWidth, float DrumJointDepth, float DrumReliefFrequency, float DrumReliefStrength,
            float CapWarp = 0f, float DrumWarp = 0f);

        //THE AUTHORED STONE IS AN OUTCROP OF ROCK (#550), not a paved floor: no joint grid on the top, and a
        //coarser, deeper relief than the paving's micro-grain had - the undulation a worn rock surface has,
        //which is what breaks the light over a top that no longer has joints to do it. The slab coursing that
        //stood here from the start was never a design: the owner's word (2026-09-24) is that it came out of an
        //early shader of a castle no longer in the game, by accident, and nothing about it needed keeping. The
        //drum's figures are the constructor's, unchanged.
        private static readonly IslandRelief STONE_RELIEF = new(3.5f, 0.022f, 0f, 0f, 0f, 0f, 0f, 0f, 4.5f, 0.012f);

        private static IslandRelief ReliefFor(IslandShape shape) => shape switch
        {
            //Deep joints on both, and the drum coursed in narrow blocks: on the wall those are vertical
            //lines, which is the columns; on the top the block tops.
            IslandShape.Basalt => new(7f, 0.010f, 0.035f, 0.045f, 1.2f, 1.3f, 0.045f, 0.055f, 3f, 0.010f),
            //No joints anywhere, a broad low relief on both. #534 cut "fractures" into the top - the grid at 2.4
            //units bent by 0.9 of a unit - and the owner's ruling took them out again (2026-09-24): a bent grid
            //of joints is wavy paving whatever it is called.
            IslandShape.Ice => new(3f, 0.020f, 0f, 0f, 0f, 0f, 0f, 0f, 2.5f, 0.020f),
            //No joints, a pitted relief on both.
            IslandShape.Coral => new(6f, 0.018f, 0f, 0f, 0f, 0f, 0f, 0f, 5f, 0.020f),
            //Panel lines, thin and sharp, on the top (the material's own plate size) and on the hull; no relief.
            IslandShape.Machined => new(0f, 0f, 0.020f, 0.020f, -1f, 4f, 0.020f, 0.020f, 0f, 0f),
            //Expansion joints on the top, a faint cast relief, the side plain.
            IslandShape.Plinth => new(4f, 0.004f, 0.020f, 0.020f, -1f, 0f, 0f, 0f, 3f, 0.006f),
            //The monolith (#538): one rock, so no joints on the top (the first cut bent the paving into "fractures"
            //there, and they read as wavy tiles - the ruling above), and FLUTES down the side: the drum's grid
            //every 0.9 of a unit, wide and shallow (a runnel worn by water, not a cut joint), bent 0.8 so no two
            //run parallel - a runnel is not a tile.
            IslandShape.Monolith => new(6f, 0.014f, 0f, 0f, 0f, 0.9f, 0.12f, 0.05f, 4f, 0.012f, 0f, 0.8f),
            //The landing pad (#538): no joints anywhere (regolith does not pave), a faint relief. Its craters are
            //in the MESH (IslandMesh.PadCraters), not here: a crater is a hole, not a texture.
            IslandShape.Pad => new(5f, 0.006f, 0f, 0f, 0f, 0f, 0f, 0f, 4f, 0.010f),
            //The station's deck (#954): its own technique cuts the plates, so no grid and no relief here
            IslandShape.Station => new(0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f),
            //The melting solid (#779): no joints and no relief - it is polished, and the dream's own technique draws no
            //height field at all (its swirl is its structure)
            IslandShape.Melt => new(0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f),
            _ => STONE_RELIEF
        };

        /// <summary>
        /// THE ISLAND DRESSED PER FAMILY (#535, the volcanic and underground one first): what its joints put out
        /// and what has settled on its top, beside the material and the shape. <c>CapJointGlow</c> and
        /// <c>DrumJointGlow</c> are linear radiance in the joints' floors (see
        /// <see cref="InstancedModelRenderer.JointGlow"/>), <c>EventGain</c> how much the scene's own event —
        /// the volcano's eruption, through <see cref="EventGlow"/> — adds to them, <c>DustColor</c> the sRGB
        /// albedo of what lies on the top and <c>DustStrength</c> how much of the top it covers.
        /// </summary>
        private readonly record struct IslandDressing(Vector3 CapJointGlow, Vector3 DrumJointGlow, float EventGain,
            Vector3 DustColor, float DustStrength, float Patchiness = 1f,
            Vector3 SideDustColor = default, float SideDustStrength = 0f,
            Vector3 BandColor = default, float BandTopY = 0f, float BandFade = 1f, float BandWet = 0f, float BandStrength = 0f,
            float StrataSpacing = 1f, float StrataStrength = 0f,
            float DustClearRadius = 0f);

        //The water and the sand the coastal family stands in (#536), read off the scenes' own configs rather than
        //restated, so a tide line cannot drift off the sea it marks. The island's foot is at TOP_Y - EDGE_HEIGHT,
        //-13.5: half a unit under the sea's mean level, and exactly on the beach's dry sand.
        private static readonly float SEA_LEVEL_Y = new SeaSceneConfig().LevelY;
        private static readonly float BEACH_SAND_Y = new TropicalTerrainConfig().LevelY;

        private static readonly IslandDressing NO_DRESSING = new(Vector3.Zero, Vector3.Zero, 0f, Vector3.One, 0f);

        private static IslandDressing DressingFor(SceneKind scene) => scene switch
        {
            //Cooling cracks: the joints of the basalt block glow the flows' own dull red (VolcanoSceneConfig's
            //LavaCool at 0.3 - a crust's glow, not a river's; the shader lights a third of the grid, in patches),
            //the columns' joints on the drum dimmer, and every burst of the eruption pushes light up through them. Ash on the top: a warm grey
            //over the black basalt, half the surface, so the block reads as standing in the fallout it stands in.
            SceneKind.Volcano => new(new Vector3(0.26f, 0.036f, 0.004f), new Vector3(0.16f, 0.022f, 0.002f), 1.5f,
                new Vector3(0.44f, 0.43f, 0.41f), 0.5f),
            //Mineral veins: the joints carry a steady teal, the lake's own light (CavernWaterConfig's GlowColor) brought up
            //bright enough to read on the stone - a joint is a crack, and a crack is where the ore is. No dust.
            SceneKind.Cavern => new(new Vector3(0.09f, 0.24f, 0.28f), new Vector3(0.06f, 0.16f, 0.19f), 0f, Vector3.One, 0f),
            //THE BUILT FAMILY (#537): seams in a made thing are lit EVENLY, not in patches (Patchiness 0). The
            //grid's disc carries its plane's own vector palette - the top's seams the line colour a shade up
            //(GridSceneConfig.LineColor is 0.05/0.34/0.52), the hull's panel lines the line colour itself - so
            //the platform is a plate of the world it stands in. Space's station plates carry faint cool running
            //light along their seams, a station's own, well under the grid's: it is lit by a sun, not a vector.
            SceneKind.Grid => new(new Vector3(0.08f, 0.50f, 0.75f), new Vector3(0.05f, 0.34f, 0.52f), 0f, Vector3.One, 0f, 0f),
            SceneKind.Space => new(new Vector3(0.11f, 0.13f, 0.17f), new Vector3(0.08f, 0.10f, 0.13f), 0f, Vector3.One, 0f, 0f),
            //THE COLD FAMILY (#534): RIME on the drum, hoarfrost crusted white on the vertical faces, most of the
            //way to white. The faint cold light #534 put in the cap's fractures went with the fractures (the
            //owner's ruling of 2026-09-24, see IslandRelief): the ice has no joints for it to lie in.
            SceneKind.Polar => new(Vector3.Zero, Vector3.Zero, 0f, Vector3.One, 0f, 0.6f,
                new Vector3(0.90f, 0.93f, 0.97f), 0.7f),
            SceneKind.Aurora => new(Vector3.Zero, Vector3.Zero, 0f, Vector3.One, 0f, 0.6f,
                new Vector3(0.88f, 0.92f, 0.96f), 0.7f),
            //THE COASTAL FAMILY (#536). The sea stack: BEDDING PLANES - the stack is sedimentary rock, and seen from
            //the side that is layers, each a course of its own shade with a dark seam where two meet - and a TIDE
            //LINE: the rock under the splash zone, 1.3 units over the sea's mean level, dark, wet and greened by
            //weed, mirroring four times the sky dry rock does. No joints (the coral shape cuts none).
            SceneKind.Sea => NO_DRESSING with
            {
                BandColor = new Vector3(0.09f, 0.11f, 0.08f), BandTopY = SEA_LEVEL_Y + 1.5f, BandFade = 0.5f,
                BandWet = 3f, BandStrength = 1f,
                StrataSpacing = 0.6f, StrataStrength = 0.6f
            },
            //The coral platform: a WEATHERED BAND round its foot - the grey the old high-water line leaves on coral
            //rock at a beach, damp where the sand still holds the last tide - fading out a unit up, and a little sand
            //blown onto the top. Not the sand crust the issue named first: the beach's own sand (TropicalSceneConfig
            //.SandColor, 0.42/0.37/0.29 linear) is the drum's very tone, so a crust of it photographed as nothing.
            SceneKind.Tropical => NO_DRESSING with
            {
                DustColor = new Vector3(0.86f, 0.79f, 0.62f), DustStrength = 0.2f,
                BandColor = new Vector3(0.44f, 0.42f, 0.36f), BandTopY = BEACH_SAND_Y + 1.0f, BandFade = 0.6f,
                BandWet = 1f, BandStrength = 1f
            },
            //The forest's stone in the forest floor (#983): MOSS climbing the drum from the bank, damp and dark green over
            //the grey, the way every reference drew a stone set in a wood - the lower courses green, the upper ones bare.
            //Full to 2.0 over the foot and gone by 3.2 (BandTopY is where the band fades out), because the bank already
            //covers the first unit and more of the drum; the wander of the line keeps it from reading as a painted stripe.
            SceneKind.Forest => NO_DRESSING with
            {
                BandColor = new Vector3(0.18f, 0.30f, 0.07f), BandTopY = TOP_Y - EDGE_HEIGHT + 3.2f, BandFade = 1.2f,
                BandWet = 0.3f, BandStrength = 1f
            },
            //THE OFF-WORLD AND ARID FAMILY (#538). The Moon: the pad's POWDER - the regolith's pale grey settled over
            //half the top and blown clear in a ring round the drain, three units past the funnel's mouth and fading
            //back over three more (the craters are in the pad's mesh). Mars: a thin film of the plain's fine dust
            //on the crust (MarsSceneConfig.RustColorPale is the dust's tone) and the drum in beds like the mesas'
            //(#536's strata), under the darker crust LookFor gives the top. The outback: nothing lies on Uluru -
            //its flutes are the shape's relief. The desert: a film of the dunes' pale sand over the top - the DRIFT
            //against the drum is geometry since #550 (SandDriftMesh, drawn after the drum), where #538 had drawn
            //it as a band of tint rising on the windward face. The first cut of #538 put the dust and the sand IN
            //THE JOINTS of the authored paving; the paving is gone (#550) and they lie on the rock.
            SceneKind.Moon => NO_DRESSING with
            {
                DustColor = new Vector3(0.64f, 0.63f, 0.62f), DustStrength = 0.55f, DustClearRadius = FUNNEL_TOP_RADIUS + 3f
            },
            SceneKind.Mars => NO_DRESSING with
            {
                DustColor = new Vector3(0.72f, 0.56f, 0.42f), DustStrength = 0.30f,
                StrataSpacing = 0.5f, StrataStrength = 0.5f
            },
            SceneKind.Desert => NO_DRESSING with
            {
                DustColor = SAND_DRIFT_COLOR, DustStrength = 0.35f
            },
            _ => NO_DRESSING
        };

        /// <summary>
        /// The scene's own event this frame, 0..1 — the volcano's eruption envelope
        /// (<see cref="SceneRenderer.VolcanoEruption"/>) — which the dressing's joint glow rides (#535). The
        /// hosts write it before <see cref="DrawIsland"/>, off the same clock their scene lights read, so the
        /// cracks in the island brighten with the crater and the rivers and not on a beat of their own. Zero,
        /// the default, is the steady crust glow.
        /// </summary>
        public float EventGlow { get; set; }

        private static void ApplyHeightBands(InstancedModelRenderer renderer, in IslandDressing dressing, Vector3 albedo)
        {
            renderer.BandStrength = dressing.BandStrength;
            renderer.BandTopY = dressing.BandTopY;
            renderer.BandFade = dressing.BandFade;
            renderer.BandWet = dressing.BandWet;
            renderer.BandTint = dressing.BandStrength > 0f
                ? ColorSpace.SrgbToLinear(dressing.BandColor) / ColorSpace.SrgbToLinear(albedo)
                : Vector3.One;
            renderer.StrataSpacing = dressing.StrataSpacing;
            renderer.StrataStrength = dressing.StrataStrength;
        }

        private static void PushStation(InstancedModelRenderer renderer)
        {
            renderer.StationRings = STATION_RINGS;
            renderer.StationSpokes = STATION_SPOKES;
            renderer.StationHazard = STATION_HAZARD;
            renderer.StationStrip = STATION_STRIP;
            renderer.StationStripColor = STATION_STRIP_COLOR;
        }

        private static void PushDreamPalette(InstancedModelRenderer renderer)
        {
            renderer.DreamPalette[0] = DREAM_PALETTE.A.ToVector3();
            renderer.DreamPalette[1] = DREAM_PALETTE.B.ToVector3();
            renderer.DreamPalette[2] = DREAM_PALETTE.C.ToVector3();
            renderer.DreamPalette[3] = DREAM_PALETTE.D.ToVector3();
        }

        private static Vector3 TintFor(Vector3 wanted, Vector3 authored) =>
            wanted / ((authored.X * 0.299f + authored.Y * 0.587f + authored.Z * 0.114f) * 1.25f);

        //The one-instance arrays the tinted draws go through (the single-world overload takes no tint)
        private readonly ModelInstance[] _capInstance = new ModelInstance[1];
        private readonly ModelInstance[] _drumInstance = new ModelInstance[1];
        private readonly ModelInstance[] _rimsInstance = new ModelInstance[1];

        /// <summary>
        /// Builds the whole assembly here and now — the three meshes, the two procedural textures, the five
        /// renderers with every relief, slab, detail and specular figure, the gold beads' effect-params
        /// override and the one world matrix. There is nothing runtime about any of it (contrast
        /// <see cref="CeilingPlate.Fit"/>, whose footprint is the loaded level's), so it is built once and
        /// never rebuilt, and both executables construct it where they used to build the island by hand.
        /// <para>
        /// <b>The caller must run its own sky lighting after this</b>, as it did before: a fresh
        /// <see cref="InstancedModelRenderer"/> has never been told the dome's palette, so until the caller's
        /// pass reaches the four in <see cref="SkyLitRenderers"/> the island is lit by a white sky through a
        /// rig that was never decoded into radiance.
        /// </para>
        /// </summary>
        /// <param name="device">Graphics device the meshes, textures and instance buffers live on.</param>
        /// <param name="instancingEffect">The shared instancing effect (<c>Shaders/InstancedModel.fx</c>),
        /// compiled by the caller's content pipeline and handed in. Not disposed here — see the class
        /// remarks on content.</param>
        /// <param name="sceneAmbientIntensity">The caller's flat ambient fill for scene objects, which is
        /// all the gold beads' own <see cref="BasicEffectParams"/> needs from the scene: their override
        /// exists to carry <see cref="FUNNEL_RIM_SPECULAR"/> and <see cref="FUNNEL_RIM_SPECULAR_POWER"/>
        /// instead of the scene's white specular, and it must not otherwise light them differently from
        /// everything around them. Both executables pass 0.25.</param>
        public ArenaIsland(GraphicsDevice device, Effect instancingEffect, float sceneAmbientIntensity)
        {
            _device = device;

            //The arena is a small round island: a cast-concrete drum with a dressed stone top and a moulded
            //coping around its rim, the drain funnel bored through the middle (IslandMesh owns the whole
            //cross-section). It replaces the big square marble/glass plaza, whose panels ate the whole lower
            //frame and hid the scene the arena stands in — and, since the plaza, the plain extruded washer
            //that read as a cylinder with a hole in it because every edge of it was a raw 90-degree cut.
            //
            //Both textures are generated rather than loaded, and that is a fix rather than a flourish: the
            //marble photograph this used to project covers only the left half of its canvas and the rest is
            //black, so the triplanar projection multiplied roughly half of the platform by zero at any
            //detail scale — which is what left the wall reading as a dark band. These tile exactly.
            _stoneTexture = SurfaceTexture.Stone(device);
            _concreteTexture = SurfaceTexture.Concrete(device);

            //The island's outline is the longest edge in the frame: the stone and the concrete take fins where a build
            //draws them (#804). NOT the drain's glass and the pit behind it: seen from above the island they are the
            //inside of a cone - no outline of theirs shows, and their rims lie under the gold band - and their thousand
            //rim edges were a third of the fins a frame drew.
            //The Potato path (GamePi's effect, recognised as the renderers recognise it) takes the dream's melting shape cut down
            //(#779): no drips, the stone's facets
            bool potato = instancingEffect.Techniques["PotatoLit"] != null;
            _islandMeshes = new IslandMesh[IslandMesh.SHAPE_COUNT];
            using (EdgeFins.Wanted())
            {
                for (int shape = 0; shape < _islandMeshes.Length; shape++)
                    _islandMeshes[shape] = new IslandMesh(device, FUNNEL_TOP_RADIUS, RADIUS, EDGE_HEIGHT, SEGMENTS, DISH_DEPTH, (IslandShape)shape, potato);
            }
            IslandMesh _islandMesh = _islandMeshes[(int)IslandShape.Stone];

            //The dressed stone: the dished top and the coping that finishes it, coursed into slabs. The detail
            //texture is what selects the technique that reads any of this — without one the renderer falls
            //through to the plain technique and every relief setting here is silently dead. DetailBoost
            //normalises the texture to a mean of 1, so it varies the albedo without dimming it and
            //STONE_COLOR stays the honest colour of the stone.
            _capRenderer = new InstancedModelRenderer(device, _islandMesh.Cap, STONE_COLOR, instancingEffect)
            {
                DetailTexture = _stoneTexture.Texture,
                DetailScale = 1f / STONE_SPAN,
                DetailBoost = 1f / _stoneTexture.LinearMean,
                DetailStrength = 0.5f,

                SurfaceReliefFrequency = 9f,
                SurfaceReliefStrength = 0.008f,

                //The joint grid is laid out in world X and Z whatever the face, so it also breaks the
                //coping's own ring into blocks — which is how a coping is actually laid.
                SlabSize = 2f,
                SlabJointWidth = 0.025f,

                //Shallower than the old flat disc's joints. The grid is cut on every face, so it also runs
                //down the coping's own ring — which is right, a coping is laid in blocks — but a groove on a
                //near-vertical face turns its walls towards the sky, and at the old depth every joint round
                //the rim came back as a bright wire rather than as a seam.
                SlabJointDepth = 0.025f,
                CavityStrength = 0.7f,

                //A floor is seen at a grazing angle almost everywhere except right under your feet, which is
                //exactly where Fresnel puts the sky reflection at full strength. Left at 1 the stone mirrors
                //the sky into a white sheet from the middle distance out.
                //
                //This is also the dial that decides how POLISHED the top reads, and not the albedo: the
                //specular ambient is not multiplied by albedo (a reflection does not care how dark the
                //surface under it is), so halving the stone's colour barely dimmed a top face that was
                //washing out — most of its brightness was this term. Dressed stone is matte.
                SpecularAmbientStrength = 0.14f
            };

            //The concrete drum. No slab joints — it is cast, not laid — and a coarser, deeper relief than
            //the dressed stone above it, which is most of what makes the two read as different materials at
            //a distance where neither texture resolves. Barely reflective, because concrete is not.
            _bodyRenderer = new InstancedModelRenderer(device, _islandMesh.Body, CONCRETE_COLOR, instancingEffect)
            {
                DetailTexture = _concreteTexture.Texture,
                DetailScale = 1f / CONCRETE_SPAN,
                DetailBoost = 1f / _concreteTexture.LinearMean,
                DetailStrength = 0.62f,

                //Kept low: the relief was a sum of sines until #674, and at 0.045 the sum read as the waves it was
                //made of - a regular diagonal weave across the whole drum. It is projected noise now and cannot
                //weave, but the figure stands: the texture carries the roughness, and the relief only has to break
                //the light over it.
                SurfaceReliefFrequency = 4.5f,
                SurfaceReliefStrength = 0.012f,
                SlabSize = 0f,
                CavityStrength = 0.85f,

                //Lower than the stone's, because concrete is rougher and barely reflective. What a vertical
                //face reflects is the horizon rather than the zenith — the brightest, warmest part of the
                //dome, and unmultiplied by albedo — so this term is also what would wash the drum out into
                //one flat sheen and take its material with it.
                SpecularAmbientStrength = 0.08f
            };

            //The drain funnel in the centre, glass. Its rim (FUNNEL_TOP_RADIUS) is flush with the stone
            //dish's low inner lip — TOP_Y - DISH_DEPTH, the plane _drainWorld puts it on — and meets the
            //island's bore directly, so it needs no collar (the 0 argument — the machinery that filled the
            //corners of a square pit is unused here); it descends to the hole the balls fall through, which
            //stays at FUNNEL_BOTTOM_Y whatever the dish takes off the top. Drawn translucent and with
            //culling off (see DrawGlass) so the one-sided cone reads both looking down into it and up
            //through the hole, and it joins the caller's sky-lit list so its sheen takes the dome like
            //everything else.
            float funnelHeight = TOP_Y - DISH_DEPTH - FUNNEL_BOTTOM_Y;

            _funnelMesh = new FunnelMesh(device, FUNNEL_TOP_RADIUS, FUNNEL_DRAWN_HOLE_RADIUS, funnelHeight, FUNNEL_DRAWN_SEGMENTS, 0f,
                FUNNEL_GLASS_BANDS);

            //TwoSidedNormals because the cone is one open single-sided wall drawn CullNone: without it the
            //outside — which the open-below scenes and the drop cinematic's dive film from underneath — is
            //shaded with the inside's normal, and the grazing-angle sky sheen turns the glass into a bright
            //milky sheet (#291). With it the back faces shade as the outside they are, and the glass reads
            //as the same frosted cone from both sides.
            _funnelRenderer = new InstancedModelRenderer(device, _funnelMesh, FUNNEL_GLASS_COLOR, instancingEffect, FUNNEL_GLASS_ALPHA)
            {
                TwoSidedNormals = 1f,

                //Used glass (#640): scuffs where the balls roll, frost where they land, seeds and cord
                DrainGlass = true
            };

            //Both gold bands in one mesh (built in the funnel's own local space), so one renderer draws them
            //and they share the one world matrix. Opaque, so they go down with the opaque scene before the
            //glass the funnel composites over them; brushed gold (see FUNNEL_RIM_* / InlaidGold), with the gold
            //specular riding in as a per-draw effect-params override rather than the scene's white. The dish
            //grade goes in because the top band lies on the stone, which is the one surface here the mesh
            //cannot work out from the funnel's own figures.
            //Drawn with culling off, so its fins (#804) open from either side - but none on its rims, every one of which
            //is sunk into the stone or the glass and would be handed over every frame to be hidden; and on the Potato
            //path its seams with the stone and with the pit are faded by the band itself (FunnelRimsMesh's remarks)
            using (EdgeFins.Wanted(twoSided: true, rims: false))
                _funnelRimsMesh = new FunnelRimsMesh(device, FUNNEL_TOP_RADIUS, FUNNEL_DRAWN_HOLE_RADIUS, funnelHeight,
                    FUNNEL_RIM_TOP_WIDTH, FUNNEL_RIM_HOLE_WIDTH, DISH_GRADE, FUNNEL_DRAWN_SEGMENTS);

            _funnelRimsRenderer = new InstancedModelRenderer(device, _funnelRimsMesh, FUNNEL_RIM_COLOR, instancingEffect)
            {
                Metalness = 1f,
                SpecularAmbientStrength = 1f,
                InlaidGold = true,
                PotatoBand = true
            };

            //The desert's drift (#550), against the face the scene's own wind arrives from. Sand: the stone's
            //grain at a finer scale carries the texture, a soft relief breaks the light, no joints, dull.
            Vec2 wind = new DesertSceneConfig().Wind;
            using (EdgeFins.Wanted())
                _driftMesh = new SandDriftMesh(device, new Vector2(wind.X, wind.Y), DRIFT_INNER_RADIUS, -EDGE_HEIGHT,
                    DRIFT_HEIGHT, DRIFT_REACH, DRIFT_HALF_ARC);
            _driftRenderer = new InstancedModelRenderer(device, _driftMesh, SAND_DRIFT_COLOR, instancingEffect)
            {
                DetailTexture = _stoneTexture.Texture,
                DetailScale = 1f / (STONE_SPAN * 0.6f),
                DetailBoost = 1f / _stoneTexture.LinearMean,
                DetailStrength = 0.35f,
                SurfaceReliefFrequency = 6f,
                SurfaceReliefStrength = 0.008f,
                SlabSize = 0f,
                CavityStrength = 0.6f,
                SpecularAmbientStrength = 0.05f
            };

            _funnelRimEffectParams = new BasicEffectParams(Vector3.One * sceneAmbientIntensity,
                FUNNEL_RIM_SPECULAR, FUNNEL_RIM_SPECULAR_POWER, Vector3.Zero);

            //The dark well behind the glass (solid-terrain scenes only — see the PIT_* remarks): a near-black
            //SHEATH of the glass funnel since #291 — one band from the shared mouth to PIT_SHEATH_CLEARANCE
            //outside the glass hole, then the throat on down past the kill plane — so the drain reads as one
            //object from outside and from above, rather than as a glass bowl over an unrelated spike. It
            //reuses FunnelMesh's polyline form — its wall faces the concave side, so it reads looking down
            //into it — and is drawn opaque and CullNone before the glass, which composites over it (the
            //outside face shades right through TwoSidedNormals, like the glass). Deliberately NOT enrolled
            //in the caller's sky lighting, and near-matte, so no dome bleaches the inside of a hole in the
            //ground; the gold beads hide the mouth ring and the knee it shares with the funnel.
            //The sheath band is cut into the glass's own geometric bands (#423) for the glass's reason - one long
            //trapezoid per facet draws a fan of wedges - and the stations stay on one straight line, so every sub-band
            //carries the same cone normal and the sheath is the same surface it was.
            var pitProfile = new (float Radius, float Y)[FUNNEL_GLASS_BANDS + 2];
            float sheathHole = FUNNEL_DRAWN_HOLE_RADIUS + PIT_SHEATH_CLEARANCE;
            for (int k = 0; k <= FUNNEL_GLASS_BANDS; k++)
            {
                float radius = FUNNEL_TOP_RADIUS * MathF.Pow(sheathHole / FUNNEL_TOP_RADIUS, k / (float)FUNNEL_GLASS_BANDS);
                pitProfile[k] = (radius, -funnelHeight * (FUNNEL_TOP_RADIUS - radius) / (FUNNEL_TOP_RADIUS - sheathHole));
            }
            pitProfile[FUNNEL_GLASS_BANDS] = (sheathHole, -funnelHeight);
            pitProfile[FUNNEL_GLASS_BANDS + 1] = (PIT_HOLE_RADIUS, -(TOP_Y - DISH_DEPTH - PIT_BOTTOM_Y));
            _pitMesh = new FunnelMesh(device, pitProfile, FUNNEL_DRAWN_SEGMENTS);
            _pitRenderer = new InstancedModelRenderer(device, _pitMesh, PIT_COLOR, instancingEffect)
            {
                SpecularAmbientStrength = 0.03f,
                TwoSidedNormals = 1f
            };
            //And matte to the lights, which it was not: a procedural mesh's default highlight is white at an exponent of
            //16, and this renderer, out of the sky lighting, has the default sun in every scene. The highlight stops dead
            //where that sun's terminator runs, which on a cone is a straight line from the rim to the hole.
            _pitRenderer.SetMaterialSpecular(Vector3.Zero, PIT_SPECULAR_POWER);

            _world = Matrix.CreateTranslation(0f, TOP_Y, 0f);
            _drainWorld = Matrix.CreateTranslation(0f, TOP_Y - DISH_DEPTH, 0f);

            //The station's thrusters (#954): brushed steel shells, sky-lit like the hull, and cores lit by their own glow
            _thrusterMesh = new LatheMesh(device, THRUSTER_SHELL, 32);
            _thrusterCoreMesh = new LatheMesh(device, THRUSTER_CORE, 32);
            _thrusterRenderer = new InstancedModelRenderer(device, _thrusterMesh, THRUSTER_COLOR, instancingEffect)
            {
                Metalness = 0.6f,
                SpecularAmbientStrength = 0.35f
            };
            _thrusterCoreRenderer = new InstancedModelRenderer(device, _thrusterCoreMesh, new Vector3(0.05f, 0.05f, 0.06f), instancingEffect);
            _thrusterCoreParams = new BasicEffectParams(Vector3.One * sceneAmbientIntensity, Vector3.Zero, 16f, THRUSTER_GLOW);
            for (int i = 0; i < THRUSTER_COUNT; i++)
            {
                float angle = THRUSTER_PHASE + MathHelper.TwoPi * i / THRUSTER_COUNT;
                var mount = new Vector3(MathF.Cos(angle) * THRUSTER_RADIUS, TOP_Y + IslandMesh.THRUSTER_MOUNT_Y, MathF.Sin(angle) * THRUSTER_RADIUS);
                _thrusterInstances[i] = new ModelInstance(Matrix.CreateTranslation(mount), new Vector4(0f, 0f, 0f, 1f));
            }

            _skyLit = new[] { _capRenderer, _bodyRenderer, _funnelRenderer, _funnelRimsRenderer, _driftRenderer, _thrusterRenderer };
        }

        /// <summary>
        /// The renderers that take the sky palette, in draw order — the stone, the concrete, the glass, the gold, the
        /// desert's drift and the station's thrusters — for a caller whose enrolment pass is change-driven rather than per-frame (the
        /// Game's iterator over its own objects). A fixed array built in the constructor: never rebuilt, and
        /// never an iterator. The pit is deliberately absent (see the class remarks).
        /// <para>
        /// A per-frame caller should use <see cref="AppendSkyLitTo"/> instead, and the reason the two exist
        /// side by side is measured: reading an <see cref="IReadOnlyList{T}"/> through <c>foreach</c>
        /// allocates an enumerator per call, and the Testbed's list is refilled on <i>every frame</i> because
        /// its overcast lerp re-derives the rig every frame. BestPractices.md §3 records that exact incident.
        /// </para>
        /// </summary>
        public IReadOnlyList<InstancedModelRenderer> SkyLitRenderers => _skyLit;

        /// <summary>
        /// Which members the draw slices actually put out. <see cref="ArenaMembers.All"/> in every
        /// shipped frame — only the Testbed's <c>arena=</c> argument moves it, to isolate what #151 measured.
        /// <para>
        /// A member left out is left out of the <i>draw</i> only: it keeps its mesh, its renderer and its
        /// place in <see cref="SkyLitRenderers"/>, so a sweep changes what the frame costs and nothing else
        /// about the run. The five tests cost one predictable branch each per frame.
        /// </para>
        /// </summary>
        public ArenaMembers Members { get; set; } = ArenaMembers.All;

        /// <summary>
        /// How much of the stone cap's authored surface detail is drawn: 1 is the full look, anything below
        /// it the reduced one. A plain number rather than a quality enum for the reason
        /// <see cref="SceneRenderer.SceneDetail"/> states — the tier lives in the Game and this library
        /// cannot see it — and left at 1 for a caller that never sets it, which is what the Testbed and the
        /// map editor want.
        /// <para>
        /// <b>The cap is the arena</b>: 88 % of its cost at a play camera (#151), and the first thing in
        /// this project's quality tier that reaches the arena at all — which is in every scene and on screen
        /// for every second of every level, and which the tier had never touched, because it is not a scene.
        /// Reduced, the cap's height field drops from four relief octaves to two
        /// (<see cref="InstancedModelRenderer.CoarseSurfaceRelief"/>). Measured when they were sines, seven to three:
        /// <b>0.336 ms of a 10.971 ms frame</b> on the reference desktop at the play camera, windowed 1920×1080 at
        /// ssaa 4; the noise octaves #674 put there have not been measured on the weak machine.
        /// </para>
        /// <para>
        /// <b>The cap alone, and deliberately not the drum.</b> The drum is triplanar too and its relief is
        /// most of what makes the two read as different materials at a distance — and it measures at 0.004 ms,
        /// because neither camera the game ever uses sees much of a wall that faces outwards under the coping.
        /// Reducing it would trade a look for nothing.
        /// </para>
        /// </summary>
        public float SurfaceDetail
        {
            get => _surfaceDetail;
            set
            {
                _surfaceDetail = value;
                _capRenderer.CoarseSurfaceRelief = value < 1f;
            }
        }

        private float _surfaceDetail = 1f;

        /// <summary>
        /// #151's measurement probes, on the stone cap alone. Forwards to
        /// <see cref="InstancedModelRenderer.TriplanarProbe"/> on the one member that carries 88 % of the
        /// arena's cost, so a sweep can split that member's pixel shader up rather than only turning members
        /// off. Only the Testbed's <c>capprobe=</c> argument moves it; see <see cref="Members"/> for why an
        /// instrument like this is kept rather than deleted with the answer it gave.
        /// </summary>
        public int CapTriplanarProbe
        {
            get => _capRenderer.TriplanarProbe;
            set => _capRenderer.TriplanarProbe = value;
        }

        /// <summary>
        /// Appends the same four renderers to the caller's own enrolment list, walked by index so the call
        /// allocates nothing at all — for the Testbed, whose list is refilled every frame (see
        /// <see cref="SkyLitRenderers"/> for why that distinction is worth two members).
        /// </summary>
        /// <param name="target">The caller's reused list. Cleared and refilled by the caller, never here.</param>
        public void AppendSkyLitTo(List<InstancedModelRenderer> target)
        {
            for (int i = 0; i < _skyLit.Length; i++) target.Add(_skyLit[i]);
        }

        /// <summary>
        /// The opaque platform: the stone cap, then the concrete drum. Two draws because it is two materials.
        /// <para>
        /// <b>Touches no GPU state, on purpose.</b> The island is a closed solid whose triangles are wound
        /// clockwise seen from outside (see <see cref="LatheMesh"/> and the winding convention in CLAUDE.md),
        /// so it takes the scene's ordinary back-face culling — and drawing it that way is what would
        /// <i>show</i> a winding mistake rather than hide one. Leaves the rasterizer exactly as it found it.
        /// </para>
        /// </summary>
        public void DrawIsland(ICamera camera, BasicEffectParams sceneParams, SceneKind scene)
        {
            //The scene's own material (#404). Read per draw rather than pushed on a scene switch, because the
            //callers set their scene in several places (a startup argument, a level load, the scene page) and a
            //look that one of them forgot to push would stand in the wrong scene; resolving it here costs a
            //switch and four field writes. A scene with the authored look draws exactly as before, untinted.
            IslandLook look = LookFor(scene, _capRenderer.Potato);
            bool authored = look.Equals(DEFAULT_LOOK);

            //The scene's own shape (#533): the lathe under each renderer is swapped when it changes, and the
            //relief and joints that go with the shape are written per draw like the material.
            IslandShape shape = ShapeFor(scene);
            if (shape != _shape)
            {
                _shape = shape;
                _capRenderer.SetMesh(_islandMeshes[(int)shape].Cap);
                _bodyRenderer.SetMesh(_islandMeshes[(int)shape].Body);
            }

            IslandRelief relief = ReliefFor(shape);

            _capRenderer.SpecularAmbientStrength = look.CapPolish;
            _capRenderer.SlabSize = relief.CapSlab < 0f ? look.Slab : relief.CapSlab;
            _capRenderer.SlabJointWidth = relief.CapJointWidth;
            _capRenderer.SlabJointDepth = relief.CapJointDepth;
            _capRenderer.SurfaceReliefFrequency = relief.CapReliefFrequency;
            _capRenderer.SurfaceReliefStrength = relief.CapReliefStrength;

            _bodyRenderer.SpecularAmbientStrength = look.DrumPolish;
            _bodyRenderer.SlabSize = relief.DrumSlab;
            _bodyRenderer.SlabJointWidth = relief.DrumJointWidth;
            _bodyRenderer.SlabJointDepth = relief.DrumJointDepth;
            _bodyRenderer.SurfaceReliefFrequency = relief.DrumReliefFrequency;
            _bodyRenderer.SurfaceReliefStrength = relief.DrumReliefStrength;

            //The dressing (#535): the joints' glow, pushed by the scene's event, and the dust on the top. The
            //dust tint is a ratio in linear light of what lies on the stone to the stone, so the shader's
            //modulation lands the dust's own albedo on the faces it covers.
            IslandDressing dressing = DressingFor(scene);
            float pulse = 1f + dressing.EventGain * EventGlow;
            _capRenderer.JointGlow = dressing.CapJointGlow * pulse;
            _bodyRenderer.JointGlow = dressing.DrumJointGlow * pulse;
            _capRenderer.JointGlowPatchiness = dressing.Patchiness;
            _bodyRenderer.JointGlowPatchiness = dressing.Patchiness;
            _capRenderer.SlabWarp = relief.CapWarp;
            _bodyRenderer.SlabWarp = relief.DrumWarp;
            _bodyRenderer.SideDustStrength = dressing.SideDustStrength;
            _bodyRenderer.SideDustTint = dressing.SideDustStrength > 0f
                ? ColorSpace.SrgbToLinear(dressing.SideDustColor) / ColorSpace.SrgbToLinear(look.Drum)
                : Vector3.One;
            _capRenderer.TopDustStrength = dressing.DustStrength;
            _capRenderer.TopDustTint = dressing.DustStrength > 0f
                ? ColorSpace.SrgbToLinear(dressing.DustColor) / ColorSpace.SrgbToLinear(look.Cap)
                : Vector3.One;

            //The arid family (#538): the top dust blown clear round the drain
            _capRenderer.TopDustClear = new Vector2(dressing.DustClearRadius, 3f);

            //The space station's deck (#954): its own technique on both, the plates, the hazard arcs and the light strip
            bool station = scene == SceneKind.Space;
            _capRenderer.StationSurface = station;
            _bodyRenderer.StationSurface = station;
            if (station)
            {
                PushStation(_capRenderer);
                PushStation(_bodyRenderer);
            }

            //The dream's melting island (#779): its own technique on both, the marble and the film, and the ring on the top
            bool dream = scene == SceneKind.Dream;
            _capRenderer.DreamSurface = dream;
            _bodyRenderer.DreamSurface = dream;
            if (dream)
            {
                PushDreamPalette(_capRenderer);
                PushDreamPalette(_bodyRenderer);
                _capRenderer.DreamMarble = DREAM_CAP_MARBLE;
                _bodyRenderer.DreamMarble = DREAM_DRUM_MARBLE;
                _capRenderer.DreamSheen = DREAM_CAP_SHEEN;
                _bodyRenderer.DreamSheen = DREAM_DRUM_SHEEN;
                _capRenderer.DreamGlow = DREAM_CAP_GLOW;
                _bodyRenderer.DreamGlow = DREAM_DRUM_GLOW;
                _capRenderer.DreamRecess = DREAM_RECESS;
                _bodyRenderer.DreamRecess = DREAM_RECESS;
                _capRenderer.DreamRing = DREAM_RING;
                _bodyRenderer.DreamRing = Vector3.Zero;
            }

            //The coastal family's height bands and bedding planes (#536), on the drum and on the cap's own sides -
            //the cap's nose is a side face too, and a sea stack's layers run up to its top. The band is a ratio
            //against each renderer's own albedo, as the dusts are.
            ApplyHeightBands(_capRenderer, dressing, look.Cap);
            ApplyHeightBands(_bodyRenderer, dressing, look.Drum);

            if ((Members & ArenaMembers.Cap) != 0)
            {
                _capInstance[0] = new ModelInstance(_world, new Vector4(0f, 0f, 0f, 1f));
                _capRenderer.Draw(camera, _capInstance, 1, sceneParams, authored ? null : TintFor(look.Cap, STONE_COLOR));
            }

            if ((Members & ArenaMembers.Drum) != 0)
            {
                _drumInstance[0] = new ModelInstance(_world, new Vector4(0f, 0f, 0f, 1f));
                _bodyRenderer.Draw(camera, _drumInstance, 1, sceneParams, authored ? null : TintFor(look.Drum, CONCRETE_COLOR));
            }

            //The drift (#550) is the desert's alone, and goes with the drum it leans on - in its own colour,
            //untinted.
            //The station's thrusters (#954) go with the hull they hang from
            if (station && (Members & ArenaMembers.Drum) != 0)
            {
                _thrusterRenderer.Draw(camera, _thrusterInstances, THRUSTER_COUNT, sceneParams);
                _thrusterCoreRenderer.Draw(camera, _thrusterInstances, THRUSTER_COUNT, _thrusterCoreParams);
            }

            _driftDrawn = scene == SceneKind.Desert && (Members & ArenaMembers.Drum) != 0;
            if (_driftDrawn)
            {
                _driftInstance[0] = new ModelInstance(_world, new Vector4(0f, 0f, 0f, 1f));
                _driftRenderer.Draw(camera, _driftInstance, 1, sceneParams, null);
            }
        }

        /// <summary>
        /// The island's depth alone (#1098): <see cref="DrawIsland"/>'s own draws with no colour written, for a host that
        /// draws its environment between this and the island itself. The environment's pixel programs are the dearest in
        /// the frame, the GPU turns away a pixel behind what earlier draws wrote before its program runs, and a lens that
        /// looks down on the island has it in front of much of the ground: with its depth already in the frame, the ground
        /// behind it is never shaded. How much that is depends on the lens
        /// (<see cref="SceneRenderer.EnvironmentFollowsIslandDepth"/>).
        /// <para>
        /// <b>Why it changes no pixel.</b> The host goes on to draw the environment and then the island, in the order it
        /// always did (the sea's water after the island, #1267, where the island's colour is simply there first). A sample of the environment that lies behind the island was always painted over by the island's
        /// colour, whatever it was (ground, a tree, steam, a flame): now the depth test turns it away before its program
        /// runs, and the island's colour lands on the same sample. A sample in front of the island is drawn as before,
        /// and the island's own draw is then turned away there as before. Where the two hold the same depth (the line
        /// where the drum stands in the ground) both pass, the test being <c>LessEqual</c>, and the island, drawn last,
        /// wins as it always did. And the island's draw passes on its own depth, because the two draws are one call made
        /// twice, with the same program and the same uniforms, so their depths are the same number. That is why this is
        /// the island's own draw with the colour masked and not the shadow pass's cheaper one (<see cref="DrawShadow"/>),
        /// which is another vertex program: a depth one step nearer than the colour's would cut holes in the stone.
        /// </para>
        /// <para>
        /// ⚠ <b>It holds only while the island is opaque and nothing of the environment that lets what is behind it show
        /// through also writes depth</b>: <c>Backdrop.FollowsIslandDepth</c> names the scene where the second fails, and
        /// the one where the pass was measured not to pay. A draw of the environment with the depth test off (space, the
        /// dream, the big top) is drawn whole as before and painted over by the island as before: the picture holds,
        /// though nothing of that draw is turned away. <b>And it is laid only on the desktop, into a target that is not
        /// multisampled</b>: a multisampled frame is not the same picture twice even in one order, so there the argument
        /// cannot be shown to hold, and the depth was measured to add to the difference
        /// (<see cref="SceneRenderer.EnvironmentFollowsIslandDepth"/>). A host asks that method before it calls this. The
        /// blend state is put back as it was found; nothing else is touched.
        /// </para>
        /// </summary>
        public void DrawIslandDepth(ICamera camera, BasicEffectParams sceneParams, SceneKind scene)
        {
            BlendState blend = _device.BlendState;

            _device.BlendState = NO_COLOR;
            DrawIsland(camera, sceneParams, scene);
            _device.BlendState = blend;
        }

        //Depth and nothing else. Built once: a state object made per frame is a native state that is never let go
        //(BestPractices.md §2)
        private static readonly BlendState NO_COLOR = new() { ColorWriteChannels = ColorWriteChannels.None };

        /// <summary>
        /// Draws the island into the bound sun shadow map (#470): the <b>cap and the drum</b>, which is the
        /// whole of its silhouette against the sun — a stone disc thirty units across on a drum, and until
        /// this existed the biggest solid in the scene threw nothing onto the grass beside it.
        /// <para>
        /// <b>What deliberately does not cast.</b> The drain's glass and its gold beads are translucent and
        /// tiny respectively, and the pit is a hole: a shadow map has no opacity, so a glass funnel drawn
        /// into it would cast as solid stone — the drain would read as a dark disc in the middle of the
        /// island's own shadow, which is the opposite of what glass does. The cap already covers their
        /// footprint from any sun that clears the horizon.
        /// </para>
        /// <para>
        /// <see cref="Members"/> is honoured exactly as in <see cref="DrawIsland"/>, so a Testbed run with
        /// <c>arena=none</c> casts nothing and one with <c>arena=all,-cap</c> casts only the drum — the
        /// isolation argument keeps working on the shadow as well as on the picture.
        /// </para>
        /// </summary>
        /// <param name="shadowViewProjection">The map's world → clip matrix, from
        /// <see cref="SunShadowMap.ViewProjection"/>.</param>
        public void DrawShadow(Matrix shadowViewProjection)
        {
            if ((Members & ArenaMembers.Cap) != 0) _capRenderer.DrawDepth(shadowViewProjection, _world);
            if ((Members & ArenaMembers.Drum) != 0) _bodyRenderer.DrawDepth(shadowViewProjection, _world);
            //The drift does NOT cast (#550): a low sheet under a grazing sun shadows itself through the map's texel
            //step and photographed as a checker of acne over its whole slope. It receives the island's shadow like
            //the ground it lies on, and its own shadow on that ground would be a hand's width of nothing.
        }

        /// <summary>
        /// The dark pit shaft, in the solid-terrain scenes only, before the glass that composites over it.
        /// The classification is <see cref="SceneRenderer.IsSolidTerrainScene"/> — the shared one, hoisted in
        /// #75 out of the private copy each executable kept (the forest was once missing from both).
        /// <para>
        /// The <see cref="RasterizerState.CullNone"/> sandwich is <b>unconditional</b> while the draw inside
        /// it is not, which is deliberate: it is byte-identical to what both executables do today, including
        /// in the scenes that draw no pit at all, so there is no second state path to get wrong. The cone
        /// needs culling off because it is an open surface rather than a closed solid. The framework's
        /// cached statics, never a fresh state object — see BestPractices.md §2.
        /// </para>
        /// <para>
        /// <paramref name="scene"/> is the scene being drawn; the shaft is skipped unless its terrain has the
        /// island's footprint cut out of it.
        /// </para>
        /// </summary>
        public void DrawPit(ICamera camera, BasicEffectParams sceneParams, SceneKind scene)
        {
            _device.RasterizerState = RasterizerState.CullNone;

            if (SceneRenderer.IsSolidTerrainScene(scene) && (Members & ArenaMembers.Pit) != 0)
                _pitRenderer.Draw(camera, _drainWorld, sceneParams);

            _device.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// The drain's metal bands on their own, opaque, for the caller that puts them in the depth buffer
        /// <b>before anything translucent is drawn</b> (#888): straight after <see cref="DrawPit"/>, with the
        /// island. The Game's savanna fires and victory fireworks go down right after the setting, alpha-blended
        /// and writing no depth, so bands still to come are tested against a buffer that holds no flame and paint
        /// over every flame standing nearer the lens than they do - the front end's wide leg stands outside the
        /// fires' ring and looks across it at the funnel, and the gold ring was drawn over the fire.
        /// <para>
        /// <b>A caller that draws the bands here passes <c>drawRims: false</c> to <see cref="DrawGlass"/></b>, or
        /// they go down twice. The one that does not is the Testbed, which draws its fires after all of this and so
        /// never showed the fault, and the Potato path, which draws no fires and keeps its glass-first order (see
        /// <see cref="DrawGlass"/>). The funnel's glass still composites over the bands, and the ceiling glass's
        /// copy of the frame, taken after this, holds them with the rest of the setting they stand behind.
        /// </para>
        /// <para>
        /// One <see cref="RasterizerState.CullNone"/> pair of its own, for <see cref="DrawGlass"/>'s reason (the
        /// bands are closed convex tubes, so the nearest face wins on depth and the winding is moot), restored to
        /// the scene's back-face culling after like <see cref="DrawPit"/>.
        /// </para>
        /// </summary>
        public void DrawRims(ICamera camera, SceneKind scene)
        {
            if ((Members & ArenaMembers.Rims) == 0) return;

            _device.RasterizerState = RasterizerState.CullNone;

            DrawRimBands(camera, scene, UnderPit(scene));

            _device.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// Where the collar's seam is (#804): the pit sheath hugs the glass from below in the solid-terrain scenes
        /// (<see cref="DrawPit"/>), and nowhere else is anything opaque under the collar.
        /// </summary>
        private bool UnderPit(SceneKind scene) =>
            SceneRenderer.IsSolidTerrainScene(scene) && (Members & ArenaMembers.Pit) != 0;

        /// <summary>
        /// The bands' draw, in whatever <see cref="RasterizerState"/> the caller has stated: <see cref="DrawRims"/>
        /// and <see cref="DrawGlass"/> each put their own <see cref="RasterizerState.CullNone"/> round it.
        /// </summary>
        private void DrawRimBands(ICamera camera, SceneKind scene, bool underPit)
        {
            _funnelRimsRenderer.PotatoBandUnderPit = underPit;

            _rimsInstance[0] = new ModelInstance(_drainWorld, new Vector4(0f, 0f, 0f, 1f));
            DrawGold(_funnelRimsRenderer, _rimsInstance, 1, camera, scene);
        }

        /// <summary>
        /// Draws <paramref name="renderer"/> in the ring's own metal as <paramref name="scene"/> has it: the bands above, and
        /// what a caller has fixed to them in the same gold (the laser emitters' seats, #1296). The renderer is the caller's,
        /// made with <see cref="FUNNEL_RIM_COLOR"/> and one of the two gold programs
        /// (<see cref="InstancedModelRenderer.InlaidGold"/>, <see cref="InstancedModelRenderer.InlaidGoldSeat"/>).
        /// </summary>
        public void DrawGold(InstancedModelRenderer renderer, ModelInstance[] instances, int count, ICamera camera, SceneKind scene)
        {
            //The ring's metal, per scene (#404). Mutated rather than rebuilt: BasicEffectParams is a
            //class, so a fresh one per frame would be a per-frame managed allocation (BestPractices.md
            //§3), and this object is the gold's alone.
            DrainLook drain = DrainLookFor(scene);
            _funnelRimEffectParams.SpecularColor = drain.RimSpecular;
            renderer.SpecularAmbientStrength = drain.Polish;

            renderer.Draw(camera, instances, count, _funnelRimEffectParams,
                drain.Rim == FUNNEL_RIM_COLOR ? null : TintFor(drain.Rim, FUNNEL_RIM_COLOR));
        }

        /// <summary>
        /// The drain's metal bands and then its glass, after the frame's opaque work: the bands are opaque, so
        /// they belong to the opaque scene and go down first, while the funnel composites over everything
        /// already in the frame — which is why this is a slice the caller places itself, after its balls and
        /// shot trails.
        /// <para>
        /// <b>One <see cref="RasterizerState.CullNone"/> spanning both, restored after.</b> The Game already
        /// wrapped them that way and the Testbed used two separate pairs; collapsing to one is
        /// image-identical, because the two draws want culling off for <i>different</i> reasons and both are
        /// satisfied by it. The beads are a closed convex tube, so the nearest face wins on depth and the
        /// winding is moot — one less thing to get wrong unseen. The glass is one open, single-sided cone
        /// that has to read both looking down into it and looking up through the hole.
        /// </para>
        /// <para>
        /// <b>The bands can already be down.</b> A caller with translucents that must stand in front of them
        /// (the Game's fires) draws them earlier with <see cref="DrawRims"/> and passes
        /// <paramref name="drawRims"/> false here, which leaves the glass alone in the sandwich (#888). Left true,
        /// as the Testbed leaves it, the bands are drawn here before the glass.
        /// </para>
        /// <para>
        /// <paramref name="scene"/> picks the ring's <b>metal</b> (<see cref="DrainLookFor"/>) — gold in
        /// sixteen scenes and polished steel in the four whose stone is the same hue as gold. It is resolved
        /// per draw for <see cref="DrawIsland"/>'s reason: the callers set their scene in several places, and
        /// a look one of them forgot to push would ring the wrong stone.
        /// </para>
        /// </summary>
        public void DrawGlass(ICamera camera, BasicEffectParams sceneParams, SceneKind scene, bool drawRims = true)
        {
            _device.RasterizerState = RasterizerState.CullNone;

            bool underPit = UnderPit(scene);

            //On the Potato path, in those scenes, the glass goes down FIRST (#804). The band's collar fades out over its
            //last pixel above the glass; drawn before the glass, those half-covered pixels stood in the depth buffer
            //and the glass failed the test on them, so the sheath showed through them unglazed - a row of dark specks
            //along the seam (seen). Drawn after, the fade blends over the glazed sheath. Nothing else moves: the lip and
            //the collar stand above the glass and cover it (#1295). The desktop keeps the order below: it multisamples the cut,
            //and its glare is tuned on the gold going down first.
            bool glassFirst = underPit && _funnelRimsRenderer.Potato;
            if (glassFirst && (Members & ArenaMembers.Glass) != 0) _funnelRenderer.Draw(camera, _drainWorld, sceneParams);

            if (drawRims && (Members & ArenaMembers.Rims) != 0) DrawRimBands(camera, scene, underPit);

            if (!glassFirst && (Members & ArenaMembers.Glass) != 0) _funnelRenderer.Draw(camera, _drainWorld, sceneParams);

            _device.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// The three meshes, both procedural textures <b>and</b> all five renderers — everything this
        /// component made. The instancing effect is the caller's content manager's and is left alone.
        /// <para>
        /// Giving the pair one owner is also what fixes a leak: the Testbed disposed the meshes and the
        /// textures but never the island's, funnel's, rims' or pit's <see cref="InstancedModelRenderer"/>,
        /// each of which holds a native instance buffer. Process exit papered over it, so it had never been
        /// visible. The Game disposed both halves; now there is only one half to get right.
        /// </para>
        /// </summary>
        public void Dispose()
        {
            _capRenderer?.Dispose();
            _bodyRenderer?.Dispose();
            if (_islandMeshes != null)
                foreach (IslandMesh mesh in _islandMeshes) mesh?.Dispose();

            _stoneTexture?.Dispose();
            _concreteTexture?.Dispose();

            _funnelRenderer?.Dispose();
            _funnelMesh?.Dispose();
            _funnelRimsRenderer?.Dispose();
            _driftRenderer?.Dispose();
            _driftMesh?.Dispose();
            _thrusterRenderer?.Dispose();
            _thrusterCoreRenderer?.Dispose();
            _thrusterMesh?.Dispose();
            _thrusterCoreMesh?.Dispose();
            _funnelRimsMesh?.Dispose();

            _pitRenderer?.Dispose();
            _pitMesh?.Dispose();
        }
    }
}
