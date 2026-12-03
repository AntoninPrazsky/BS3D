using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// One instanced draw of the savanna scatter: a mesh, a static buffer of its instances, and the per-draw
    /// material <c>Acacia.fx</c> shades them with. The instances are uploaded <b>once</b>, at build — the
    /// scatter never moves, so the one shared dynamic buffer the acacias used to re-upload on every draw
    /// (#202) was a per-frame copy of data that never changed, thirty times a frame once the plain had
    /// thirty kinds of thing on it.
    /// </summary>
    public sealed class ScatterBucket : IDisposable
    {
        public IProceduralMesh Mesh { get; }

        /// <summary>
        /// What casts into the sun's map, <see cref="Mesh"/> unless a planting says otherwise: the fine rocks (#777) cast the
        /// same rock at the next coarser sampling (<see cref="FracturedRockSet"/>), since a rock is a few texels of the map and
        /// its triangles are paid for at the primitive rate, not by the texel. The coarser skin lies inside the finer one, so
        /// a rock never shades itself where its caster stands short of it.
        /// </summary>
        public IProceduralMesh CasterMesh { get; }
        public VertexBuffer Instances { get; private set; }
        public int Count { get; }

        /// <summary>The material's colour (linear), and the drier shade an instance's dryness leans it towards.</summary>
        public Vector3 Diffuse { get; }
        public Vector3 DiffuseDry { get; }

        /// <summary>How strongly the leaf mottle breaks the colour up (0 on wood and stone).</summary>
        public float Dapple { get; }

        /// <summary>How strongly the bark's fissures ridge it (0 on foliage and stone).</summary>
        public float Bark { get; }

        /// <summary>Drawn only at full <see cref="SceneRenderer.SceneDetail"/> — the grass tufts, which are
        /// the most draws for the least silhouette and the first thing the Low tier can spare.</summary>
        public bool DetailOnly { get; }

        /// <summary>
        /// Drawn only BELOW full <see cref="SceneRenderer.SceneDetail"/> (#610) — the acacias' plate crowns, which
        /// the Low tier keeps and every other tier replaces with <see cref="AcaciaMesh.Leaves"/>.
        /// </summary>
        public bool LowOnly { get; }

        /// <summary>
        /// Drawn only when <see cref="SceneRenderer.FineMeshes"/> is this (#758): <c>true</c> for High and Ultra's finer mesh
        /// of a thing (an acacia's <see cref="AcaciaMesh.FineWood"/>, a bush's <see cref="ThornBushMesh"/>, #883, a meadow shrub's
        /// <see cref="MeadowShrubMesh"/>, #890, and the savanna scrub's and treeline's near the lens, #1195, <see cref="Swap"/>), <c>false</c>
        /// for the coarser one Low and Medium draw instead off the same instances (the bush's lobed dome), <c>null</c> for every
        /// tier. The Moon's and the volcano's rocks are the same switch (#777): <see cref="FracturedRockMesh"/>'s blocks and boulders
        /// for High and Ultra, <see cref="VolcanoPlanting.BlockMesh"/> and <see cref="RockMesh"/> for Low and Medium.
        /// On screen and into the sun's map alike, or a tree would cast two shadows; the Potato path draws the coarse one.
        /// </summary>
        public bool? FineMeshes { get; }

        /// <summary>Whether a bucket of <paramref name="fineMeshes"/> (<see cref="FineMeshes"/>) is drawn while
        /// <see cref="SceneRenderer.FineMeshes"/> is <paramref name="fine"/>: on screen and into the sun's map alike.</summary>
        internal static bool DrawnAt(bool? fineMeshes, bool fine) => fineMeshes is not bool meshes || meshes == fine;

        /// <summary>
        /// Whether it casts into the sun's map. By default everything but a <see cref="LowOnly"/> bucket does; the
        /// meadow's old trees keep their thin twigs out of it (#697).
        /// </summary>
        public bool CastsShadow { get; }

        /// <summary>
        /// 1 for leaf-spray cards (#610): <c>Acacia.fx</c> cuts the leaflets out of each card, shades both sides and
        /// lets the sun through; drawn <c>CullNone</c>. 2 for the meadow's old trees (#609's third round) and its shrubs (#890),
        /// whose cards are cut into twigs of broad leaves instead (<see cref="MeadowTreeMesh"/>, <see cref="MeadowShrubMesh"/>).
        /// 3 for the tropical beach's sea grapes (#753): the same twigs, the leaves round. 0 for every other mesh.
        /// </summary>
        public float Leaves { get; }

        /// <summary>The instances as planted, on the CPU — what <see cref="Instances"/> was uploaded from.</summary>
        public IReadOnlyList<ModelInstance> Placed { get; }

        /// <summary>
        /// A standing trunk, whose foot takes the plain's bare earth up the bark (#670). Not a fallen log (it lies in
        /// the band the stain is drawn over, and its bleached wood would go red along half its length) and not a
        /// termite mound (it is the earth already).
        /// </summary>
        public bool Earthed { get; }

        /// <summary>
        /// How deep a rock's own surface goes (#777), 0 on everything else: <c>Acacia.fx</c>'s stone tilts the normal by a
        /// relief of dents, grain and pits, mottles the colour, darkens hairline cracks and dusts the foot and the top with
        /// <see cref="FootDust"/>, so no face of the rock is one flat tone. Only <see cref="PlantPass"/> states it; the fine
        /// rocks of the Moon and the volcano (<see cref="FracturedRockMesh"/>) carry it, with <see cref="Dapple"/> and
        /// <see cref="Bark"/> at 0, since the stone does their work.
        /// </summary>
        public float Stone { get; }

        /// <summary>
        /// A round bale's straw (#971), 0 on everything else: <c>Acacia.fx</c> paints the ends' spiral of layers round a
        /// loose core and the side's straws and twine on the bale's own UV (<see cref="BaleGeometry"/>). Only
        /// <see cref="PlantPass"/> states it; the meadow's bales carry it at 1 with <see cref="Bark"/> at 0.
        /// </summary>
        public float Straw { get; }

        /// <summary>
        /// The bark's relief (#980), 0 on everything else: <c>Acacia.fx</c> gives the bark plates parted by fissures, lit
        /// through a tilted normal. Only <see cref="PlantPass"/> states it; the meadow's oaks carry it at 1 on their fine
        /// wood, which only High and Ultra draw.
        /// </summary>
        public float BarkRelief { get; }

        /// <summary>
        /// How a stem with <see cref="BarkRelief"/> darkens going up into its crown (#1224), zero for one that stands in the open: the
        /// height over the foot where it begins and one over the height it takes, in the tree's own units, and the shade it comes to.
        /// The forest's spruces, whose trunk and crown's stem are one mesh, carry it. Only <see cref="PlantPass"/> states it.
        /// </summary>
        public Vector3 CrownShade { get; }

        /// <summary>How much of the lichen a bark with <see cref="BarkRelief"/> keeps off (#1224): 0 wears it whole, as the meadow's oaks do.
        /// It is pale grey-green, and a dark spruce under all of it is bleached white. Only <see cref="PlantPass"/> states it.</summary>
        public float LichenLess { get; }

        /// <summary>Whether what is on the foot (<see cref="FootDust"/>) is moss (#1224): in patches and thickest on what faces the sky, where
        /// earth and dust are an even stain. Only <see cref="PlantPass"/> states it.</summary>
        public bool Mossy { get; }

        /// <summary>
        /// Light the bucket gives off of its own (linear radiance), added after the sky's and the sun's - black on everything but
        /// the volcano's village windows (#748), lamps behind glass. Only <see cref="PlantPass"/> states it, through
        /// <c>Acacia.fx</c>'s <c>AddedLight</c>, and puts black back after the bucket.
        /// </summary>
        public Vector3 Emissive { get; }

        /// <summary>The ground's colour (linear) a <see cref="Stone"/> rock is dusted with at its foot and on its top; black for none.
        /// Its height over the ground is read off the instance's <see cref="ModelInstance.Custom"/> <c>z</c>, the ground over the pivot.</summary>
        public Vector3 FootDust { get; }

        /// <summary>
        /// The sectors the instances are laid out by round the arena's axis (#1099), so <see cref="PlantPass"/> draws only the runs
        /// a frustum meets; null for a bucket drawn whole, which every planting but the forest's dressing is. <see cref="Placed"/> and
        /// the buffer are in the cells' order.
        /// </summary>
        public InstanceCells Cells { get; }

        /// <summary>
        /// The distance swap this bucket is one side of (#1195), null for every bucket drawn whole: the savanna's scrub and treeline
        /// masses, whose dome (<see cref="FineMeshes"/> <c>null</c>) draws on High and Ultra only the plants beyond the swap's radius
        /// from the lens and whose shaped shrub (<see cref="FineMeshes"/> <c>true</c>) only those within it (<see cref="ScatterSwap.For"/>).
        /// Below High the dome draws all of them, and the Potato path takes the dome as a bucket like any other.
        /// </summary>
        public ScatterSwap Swap { get; }

        /// <summary>Which of its <see cref="Swap"/>'s shrubs a shaped bucket draws (<see cref="ScatterSwap.ShapeOf"/>); 0 for the dome.</summary>
        public int SwapShape { get; }

        internal ScatterBucket(GraphicsDevice device, IProceduralMesh mesh, List<ModelInstance> instances,
            Vector3 diffuse, Vector3 diffuseDry, float dapple, float bark, bool detailOnly,
            bool lowOnly = false, float leaves = 0f, bool earthed = false, bool? castsShadow = null, bool? fineMeshes = null,
            float stone = 0f, Vector3 footDust = default, IProceduralMesh casterMesh = null, float straw = 0f, float barkRelief = 0f,
            Vector3 emissive = default, bool cells = false, ScatterSwap swap = null, int swapShape = 0, Vector3 crownShade = default, float lichenLess = 0f, bool mossy = false)
        {
            Mesh = mesh;
            Swap = swap;
            SwapShape = swapShape;
            Emissive = emissive;
            CasterMesh = casterMesh ?? mesh;
            Stone = stone;
            Straw = straw;
            BarkRelief = barkRelief;
            CrownShade = crownShade;
            LichenLess = lichenLess;
            Mossy = mossy;
            FootDust = footDust;
            FineMeshes = fineMeshes;
            Earthed = earthed;
            LowOnly = lowOnly;
            CastsShadow = castsShadow ?? !lowOnly;
            Leaves = leaves;
            Count = instances.Count;
            Diffuse = diffuse;
            DiffuseDry = diffuseDry;
            Dapple = dapple;
            Bark = bark;
            DetailOnly = detailOnly;
            ModelInstance[] placed = instances.ToArray();

            //Laid out by cell (#1099) where asked; otherwise as planted and drawn whole
            if (cells)
            {
                var centres = new Vector3[placed.Length];
                var radii = new float[placed.Length];
                BoundingSphere local = mesh.BoundingSphere;
                if (CasterMesh != mesh) local = BoundingSphere.CreateMerged(local, CasterMesh.BoundingSphere);
                for (int i = 0; i < placed.Length; i++)
                {
                    Matrix world = placed[i].World;
                    centres[i] = Vector3.Transform(local.Center, world);
                    radii[i] = local.Radius * MathF.Sqrt(world.M11 * world.M11 + world.M12 * world.M12 + world.M13 * world.M13);
                }
                Cells = InstanceCells.Build(centres, radii, out int[] order);
                var sorted = new ModelInstance[placed.Length];
                for (int k = 0; k < order.Length; k++) sorted[k] = placed[order[k]];
                placed = sorted;
            }

            Placed = placed;
            if (device == null) return;     //a planting with no device (SavannaScatter's own note): its instances alone

            Instances = new VertexBuffer(device, ModelInstance.VertexDeclaration, placed.Length, BufferUsage.WriteOnly);
            Instances.SetData(placed);
        }

        public void Dispose()
        {
            Instances?.Dispose();
            Instances = null;
        }
    }

    /// <summary>
    /// Where everything on the savanna stands and what it is (#451): the acacias in their four kinds, the
    /// bushes, the scrub, the grass tufts, the termite mounds, the kopjes, the fallen trees and the treeline
    /// at the horizon — every mesh variant of every kind, planted on the terrain in one deterministic pass
    /// off one seed and one occupancy list, and handed back as <see cref="Buckets"/> for
    /// <see cref="SceneRenderer"/> to draw on the acacia's instanced path.
    /// <para>
    /// <b>Where + what live here; with stays the renderer's</b>, the forest's split (<c>ForestScatter</c> /
    /// <c>ForestScatterRenderer</c>): the effect, its cached parameters and the frame's light are the
    /// <see cref="SceneRenderer"/>'s, and this class touches no GPU state and knows no camera. What it owns
    /// is the meshes and the instance buffers, and it disposes them.
    /// </para>
    /// <para>
    /// <b>The variety is in the mesh, the colour and the size, in that order.</b> Each kind is built in a few
    /// variants at rolled proportions and its own structural seed (the eye counts a repeated silhouette
    /// before it counts the trees — the forest's lesson, #108), each instance carries its own dryness and
    /// brightness in <see cref="ModelInstance.Custom"/> so one variant is several shades, and a uniform scale
    /// and a free yaw do the rest. Non-uniform scale is never used: the shader turns normals by the world
    /// matrix itself.
    /// </para>
    /// <para>
    /// The reference savannas rendered for #451 (and #281 before it) all say the same three things about
    /// what makes the plain read: the trees are <i>thin flat layers</i> wide against their height with the
    /// bough structure showing beneath; the ground between them carries <i>things</i> — bunches of grass,
    /// scrub, mounds, rock, deadwood — rather than only grass; and the horizon closes on a <i>dark wooded
    /// edge</i> in the haze. Each of those is a planting here.
    /// </para>
    /// </summary>
    public sealed class SavannaScatter : IDisposable
    {
        //The bank round the island (#608): tufts against the wall, stones at its foot
        private const int BERM_TUFTS = 90, BERM_STONES = 18;

        /// <summary>The scatter seed the savanna shipped with in #202; the same seed always plants the same plain.</summary>
        public const int DEFAULT_SEED = 90125;

        /// <summary>
        /// How trodden the ground under a plant may be before the site is refused (#476), on
        /// <see cref="SavannaTrails.Trodden(float, float, IReadOnlyList{ScatterSpacing.Footprint}, SavannaSceneConfig)"/>'s 0…1 — 1 being the bare middle of a path and 0 the grass
        /// beside it. Low, because it is the <b>worn earth</b> that nothing should be standing in, and the
        /// outermost fringe of the band is grass that has merely been walked on.
        /// <para>
        /// It costs next to nothing to be strict here. A path is about four world units wide against a plain
        /// some seven hundred across, so only a few per cent of the ground is refused, and a plant gets
        /// <see cref="ScatterSpacing.TRIES"/> proposals — all eight landing on a track is a case that does
        /// not arise. A constant rather than a dial on the config for that reason: unlike the warp's reach,
        /// which is an authored judgement about how early a person steps aside, there is nothing here to
        /// tune towards. Nothing grows in the middle of a worn path.
        /// </para>
        /// </summary>
        public const float TRAIL_REFUSE = 0.12f;

        /// <summary>
        /// How many times the plain is planted (#476). The first sweep finds out where the paths will run
        /// and the rest plant clear of them — see the sweep loop, where the argument that forced the shape
        /// is recorded. A sweep is arithmetic and nothing else: the meshes and the instance buffers, which
        /// are what a scatter build actually costs, are made once however many sweeps there are.
        /// <para>
        /// <b>Three, measured</b> — plants left standing on a path, over six scene seeds (trees and the
        /// like + ground cover, out of some 230 + 255):
        /// </para>
        /// <list type="table">
        /// <item><description>1 sweep, which is no test at all — <b>19+14, 19+15, 19+17, 12+15, 16+13, 17+9</b></description></item>
        /// <item><description>2 sweeps — 3+2, 6+8, 6+5, …</description></item>
        /// <item><description><b>3 sweeps — 1+0, 5+1, 3+2, 1+0, 0+0, 4+0</b></description></item>
        /// <item><description>4 and 5 — no better: 2+0, 6+4, 3+1 and 1+0, 2+1, 2+0, which straddle three</description></item>
        /// </list>
        /// <para>
        /// ⚠ <b>It does not converge to nothing, and it is not supposed to.</b> Each sweep moves a few
        /// plants, and moving a plant moves the paths near it — so a sweep both clears offenders and makes
        /// a couple of new ones, and past three the two roughly balance. What is left is a handful of stems
        /// at the <i>fringe</i> of a track on a plain of some 480 plants — 14 of them over those six seeds
        /// against 102 with one sweep, a seventh of what the untested planting leaves.
        /// </para>
        /// <para>
        /// The cost is the planting's own arithmetic, three times over: <b>10 ms for one sweep, 18 for two,
        /// 24 for three</b> on this project's slow machine (Vega 10 APU), at scene load and in the editor's
        /// re-plant, which rebuilds twenty-five meshes in the same breath.
        /// </para>
        /// </summary>
        private const int PLANTING_SWEEPS = 3;

        /// <summary>
        /// How many points round a trunk's base ring the ground is sampled at to find the lowest (#658), the centre being
        /// one more. Eight is a point every 45 degrees: the ground is a handful of long sines, so between two of them
        /// it is a straight line and the lowest point of the ring is at one of the eight to within a hair.
        /// </summary>
        private const int BASE_RING_SAMPLES = 8;

        /// <summary>
        /// How deep the dressing with a flat underside is pressed into what it rests on (#938), as shares of its underside's
        /// radius: a termite mound's apron and the small stones round the island's bank. (A lone boulder keeps its old depth, 0.3 of its
        /// sphere; a kopje's rocks round the foot a quarter of <c>KopjeRockSize</c>, and its base rock 0.3 of its height.)
        /// <see cref="GroundSettling.RestHeight"/> puts the whole rim at least this far under, so none of it shows a flat underside over
        /// the grass.
        /// </summary>
        private const float MOUND_BURIAL = 0.12f, BERM_STONE_BURIAL = 0.15f;

        /// <summary>How far a kopje's shoulder rock is set into the base rock it perches on, as a share of its own height (#938).</summary>
        private const float KOPJE_SHOULDER_EMBED = 0.25f;

        /// <summary>
        /// How far out a rock's underside rim is taken to reach, as a share of its nominal radius (#938). The lathe wobbles each ring
        /// by up to a third of the radius, so a rock's flat bottom reaches past its nominal circle in places, and a tipped one lifts
        /// that edge: rested by the nominal rim, the lumps showed their orange undersides over the grass.
        /// </summary>
        private const float ROCK_RIM_REACH = 1.25f;

        /// <summary>
        /// A fallen log's underside against its pivot's line, and how far it is pressed into the ground at the lowest point of
        /// its run (#938), as shares of its thickness at the root: the log's axis stands 0.7 to 0.75 of its radius over the pivot
        /// and its wall is 0.5 to 1 of it, so its underside is about 0.15 under the line, and a quarter of a log's thickness is
        /// in the ground, as it always was ("sunk a quarter of their thickness").
        /// </summary>
        private const float LOG_UNDERSIDE = 0.15f, LOG_SINK = 0.12f;

        /// <summary>
        /// How many positions a plant on the plain may try before it settles for the roomiest (#653).
        /// <see cref="ScatterSpacing.TRIES"/> is the footprint rule's budget, measured on a forest, and it is not enough for the
        /// two rules together in a dense grove: asked to clear its neighbours' trunks and crowns as well as their footprints, a
        /// plant that tried eight sites in the same crowded clump had none that fit. The search is cheap (a scan of what stands,
        /// once a proposal) and stops at the first site that clears, so the budget is only ever spent where a site is genuinely
        /// hard to find. The far treeline keeps the footprint rule's own budget among its own masses, and is pushed out of the plain's rocks
        /// rather than placed round them (#1157).
        /// </summary>
        private const int SAVANNA_TRIES = ScatterSpacing.TRIES * 4;

        /// <summary>
        /// How far a mass or a tree of the treeline is pushed out at a time when it would stand in one of the plain's rocks, and how
        /// many times at the most (#1157): the band runs out to <see cref="SavannaDressingConfig.TreelineMaxRadius"/>, past what the
        /// plain's rocks reach, and the most a mass has to go to clear a kopje is its own width and the kopje's.
        /// </summary>
        private const float TREELINE_PUSH = 2f;
        private const int TREELINE_PUSH_STEPS = 40;

        /// <summary>How far a tuft on the bank steps along it at a time out of a stone the bank's stones landed on it with, and how
        /// many steps each way it may take (#1157): the stones are a third of a unit to a unit and a half across.</summary>
        private const float BANK_TUFT_STEP = 0.25f;
        private const int BANK_TUFT_STEPS = 12;

        /// <summary>A tuft's root, as shares of its height and of its blades' reach (#1157): the blades start within 0.12 of the reach
        /// of its middle (<see cref="GrassTuftMesh"/>) and fan out from there.</summary>
        private const float TUFT_ROOT_HEIGHT = 0.4f, TUFT_ROOT_REACH = 0.3f;

        /// <summary>Keeps the planting's dice clear of the mesh variants' — the two are rolled off the same
        /// seed and must not be the same sequence.</summary>
        private const int PLANTING_STREAM = 0x5CA7;

        //The thorn bushes (#883): how many thorn meshes stand in for each dome mesh, their own dice, and each one's size as a
        //share of its dome's (a roll between the two): how far it reaches, of the dome's radius, how high it stands, of its own
        //reach, and never over THORN_HEIGHT_CAP of the dome's height. Smaller than the dome on purpose, and these are what keep
        //it inside the volume the dome was planted by (the slab: 0.9 of the dome's radius, the dome's whole height); the reach
        //and the height are of the whole bush, cards included, which is what ThornBushTests holds over the whole roll
        internal const int THORN_PER_DOME = 3;
        internal const float THORN_REACH_MIN = 0.78f, THORN_REACH_SPREAD = 0.10f;
        internal const float THORN_HEIGHT_MIN = 0.75f, THORN_HEIGHT_SPREAD = 0.22f, THORN_HEIGHT_CAP = 0.8f;
        private const int THORN_STREAM = 0x883;

        /// <summary>
        /// The size of a thorn bush standing in for a dome of <paramref name="domeRadius"/> and <paramref name="domeHeight"/> (its full
        /// height, twice the half-height the dome is built with), from two rolls on 0 to 1 (#883): how far it reaches and how high it
        /// stands, at scale 1. The one rule, so the planting and the test that holds the bush inside the dome's volume cannot part.
        /// </summary>
        internal static (float Reach, float Top) ThornSize(float domeRadius, float domeHeight, float reachRoll, float heightRoll)
        {
            float reach = domeRadius * (THORN_REACH_MIN + THORN_REACH_SPREAD * reachRoll);
            float top = MathF.Min(reach * (THORN_HEIGHT_MIN + THORN_HEIGHT_SPREAD * heightRoll), domeHeight * THORN_HEIGHT_CAP);
            return (reach, top);
        }

        //The scrub and the treeline masses as shrubs of stems and leaf clumps near the lens on High and Ultra (#1195): how many
        //shapes stand in for each dome mesh (its instances dealt round them in turn, as the thorn bushes' are), their own seeds (no
        //roll of the planting moves), and how far from the lens, horizontally, a plant is drawn shaped on High and on Ultra
        //(ScatterSwap). The scrub's: past the plain's whole reach from any pose the play camera takes (the plain is
        //AcaciaConfig.MaxRadius, 340, round the axis, the play lens stands within some 40 of it and the front end's orbit within
        //55 in a square window), so neither ever swaps one, and
        //only a chapter intro's lens far out on the plain sees the far side's scrub as domes, 400 off, some 30 pixels across a
        //3840-wide frame (the largest 55). The treeline's: High keeps the domes everywhere the play camera and the front end's
        //orbit stand (the band starts 300 out; the orbit's wide leg, which the result page hands its camera to, stands 46.5 out in
        //the owner's half-screen window and 54.5 in a square one, so a mass is over 245 away) and shapes the masses a chapter
        //intro flies near; Ultra shapes every mass from any of those poses (the band and its masses pushed out of the rocks end
        //within 480 of the axis) and leaves the domes to the intro's far side, 600 off and two thirds of the way into the
        //plants' haze. SavannaShapedScrubTests holds every one of those poses off both radii
        internal const int SCRUB_SHAPES = 3, TREELINE_SHAPES = 3;
        private const int SCRUB_SHAPE_SEED = 11950, TREELINE_SHAPE_SEED = 11960;
        internal const float SCRUB_SWAP_RADIUS = 400f, SCRUB_FAR_DETAIL_SWAP_RADIUS = 400f;
        internal const float TREELINE_SWAP_RADIUS = 240f, TREELINE_FAR_DETAIL_SWAP_RADIUS = 600f;

        //The shaped scrub's and treeline mass's leaf card against its clump and its clumps' cover (the meadow's shrub is 0.55 and 2.4)
        internal const float SCRUB_CARD = MeadowShrubMesh.SHRUB_CARD, SCRUB_COVER = MeadowShrubMesh.SHRUB_COVER;
        internal const float TREELINE_CARD = 0.9f, TREELINE_COVER = 2f;

        //Where their clumps are laid and their stems leave the ground (MeadowShrubMesh.ShrubForm): the scrub a thicket whose leaf comes
        //down nearly to the grass over a few stems out of one spot, the references' (C:\Users\panrd\AI\sd\out\1195-*); a treeline mass
        //a wide, low mass of many small clumps standing on the ground the mass is sunk in (TREELINE_SINK of its size, the form's
        //Ground, stated where the config's size is known), its rim down to the grass, on a stand of trunks spread under it, not one
        //giant shrub's vase. The meadow's dome stands at 0.62 of the height, 0.42 of it half-high, its lowest clumps at -0.7 of that,
        //13 to 17 clumps 0.3 to 0.4 of the reach, and its stems leave 0.06 of the reach apart
        internal static readonly MeadowShrubMesh.ShrubForm SCRUB_FORM = new(DomeCentre: 0.45f, DomeHalf: 0.5f, DomeLowest: -0.9f, RootSpread: 0.12f,
            Clumps: 15, ClumpMin: 0.28f, ClumpMax: 0.36f, FootSlope: SCRUB_FOOT_SLOPE);
        internal static readonly MeadowShrubMesh.ShrubForm TREELINE_FORM = new(DomeCentre: 0.5f, DomeHalf: 0.5f, DomeLowest: -0.8f, RootSpread: 0.3f,
            Clumps: 34, ClumpMin: 0.12f, ClumpMax: 0.17f, TwigsMin: 1, TwigsMax: 2, FootSlope: TREELINE_FOOT_SLOPE);

        //The steepest ground each is planted on with its pivot at the ground under its axis (the form's FootSlope: every stem's foot
        //is carried that much deeper the further out it leaves the ground, #658's and #938's fault otherwise, a trunk's end in the
        //air on a hillside's downhill side). The band's slopes reach 0.39 (the plain's rolling hills, TerrainMirror.SavannaPlain); the
        //scrub stands where they rise out of the clearing, 0.55 at the steepest, and leans up to SCRUB_LEAN besides
        //(SavannaShapedScrubTests holds both and every planted foot under the ground)
        internal const float SCRUB_FOOT_SLOPE = 0.65f, TREELINE_FOOT_SLOPE = 0.4f;

        //How far off vertical a scrub may lean, in radians (a lean rolled up to this per plant)
        internal const float SCRUB_LEAN = 0.08f;

        //How deep a treeline mass's pivot is set under the ground, a share of TreelineSize (the planting's sink), so the ground stands
        //this high over the pivot in the mass's own units whatever its scale
        internal const float TREELINE_SINK = 0.2f;

        //Acacia.fx's LeafStrength for the shaped scrub's and treeline's cards: the meadow shrub's broad leaves (BroadLeafMask), the
        //dark evergreen thicket the references draw, not the thorn bush's silver-green tufts
        private const float BROAD_LEAVES = 2f;

        //Acacia.fx's LeafStrength for the acacias' and the thorn bushes' sprays (#964): twiglets of twice-pinnate leaves (its
        //TuftMask), not the fern frond (1) the baobab's tufts keep
        private const float ACACIA_TUFTS = 4f;

        //The thorn bushes' colours, graded off the trees' so a level that repaints the canopy or the trunks repaints them (#883): how
        //far the canopy's colours are taken towards their own grey (silver-green leaf, not the trees' green; at 0.6 and brightened
        //a quarter the shaded cards photographed teal, at 0.4 and a third brighter the sunlit ones near white at a distance), how far
        //the trunk's are (and how much brighter), and how strongly the bark's fissures and lichen show on a wiry twig
        private const float THORN_LEAF_GREY = 0.35f;
        private const float THORN_WOOD_GREY = 0.6f, THORN_WOOD_GAIN = 2f;
        private const float THORN_BARK = 0.3f;

        //The tufts at the trees' feet (#670): their own dice, how many round a tree (and round a baobab), and how far
        //out from the trunk's foot they stand, as multiples of its radius
        private const int FOOT_STREAM = 0x670;
        private const int FOOT_TUFTS_MIN = 4;
        private const int BAOBAB_FOOT_TUFTS_MIN = 6;
        private const float FOOT_TUFT_NEAR = 0.7f;
        private const float FOOT_TUFT_FAR = 1.5f;

        //The heaps of earth at the trees' feet (#670): how far a heap reaches, in foot radii, for an acacia and a doum
        //and for a baobab (whose foot is already its buttresses' spread, so its heap is a lower, flatter apron), and
        //how tall a heap and a flat heap stand in their own radii
        private const float HEAP_REACH = 2.7f;
        private const float BAOBAB_HEAP_REACH = 1.35f;
        private const float HEAP_HEIGHT = 0.26f;
        private const float FLAT_HEAP_HEIGHT = 0.1f;

        /// <summary>
        /// Every shrub the scrub and the treeline masses are drawn as near the lens (#1195), with its dome and what it was built from,
        /// so a test rebuilds its very geometry with no device (<see cref="MeadowShrubMesh.Build"/>) and holds it inside its dome.
        /// Declared before <see cref="Buckets"/>, so <c>Tools/WindingCheck</c> names each shrub by its place here, not by a bucket's.
        /// </summary>
        internal List<ShapedPlant> Shaped { get; } = new();

        /// <summary>One shaped shrub (<see cref="Shaped"/>): the dome it stands in for, its own mesh, and the arguments it was built with.</summary>
        internal readonly record struct ShapedPlant(string Kind, FoliageMesh Dome, MeadowShrubMesh Shrub, float Reach, float Top, int Seed,
            float Card, float Cover, MeadowShrubMesh.ShrubForm Form);

        /// <summary>Every draw of the scatter, in draw order. Never empty buckets — a kind with a count of
        /// zero simply has none.</summary>
        public ScatterBucket[] Buckets { get; private set; }

        /// <summary>
        /// The distance swaps among <see cref="Buckets"/> (#1195): the scrub's and the treeline masses', each one dome mesh's
        /// instances drawn as shrubs near the lens and as the dome beyond on High and Ultra. A pass selects each one
        /// (<see cref="ScatterSwap.Select"/>) before drawing the buckets that carry it.
        /// </summary>
        public ScatterSwap[] Swaps { get; private set; } = Array.Empty<ScatterSwap>();

        /// <summary>
        /// Everything the planting put on the ground, with its own footprint radius - the list
        /// <see cref="ScatterSpacing"/> kept plants out of each other with, handed on rather than thrown
        /// away. <see cref="TrailWarpField"/> reads it to know what a worn path has to go round (#476); the
        /// hearths the caller reserved are in it too, which is right - nobody walks through a campfire.
        /// <para>
        /// The planting reads the paths back the other way round as it goes, through
        /// <see cref="SavannaTrails"/> and <see cref="TRAIL_REFUSE"/>: what a path bends round and what may
        /// stand on a path are two questions, and the answers differ. A tuft of grass is too small for a
        /// track to go round - it is walked straight through - but it is also the very thing a worn path is
        /// worn out OF, so a tuft standing in the bare middle of one is exactly the artefact. Hence the
        /// asymmetry: the warp is built from what is big enough to walk round
        /// (<see cref="SavannaSceneConfig.TrailAvoidMinRadius"/>), the refusal applies to everything planted.
        /// </para>
        /// </summary>
        public IReadOnlyList<ScatterSpacing.Footprint> Standing { get; private set; }

        /// <summary>
        /// The living acacias of the plain (mature and broken, the umbrella-crowned ones — not the young, the
        /// dead or the far treeline's), each with its crown's own figure: what the chapter intro's prologue
        /// takes a shot of (#559). Only the last sweep's, like the buckets.
        /// </summary>
        public IReadOnlyList<PlantFigure> Acacias { get; private set; }

        /// <summary>The baobabs, each with its whole figure — the plain's biggest single things (#559).</summary>
        public IReadOnlyList<PlantFigure> Baobabs { get; private set; }

        /// <summary>
        /// Every instance of every mesh planted, the far treeline's included, as the sphere round its mesh at
        /// the instance (a tree twice over: its wood's sphere and its canopy's) — what a camera path is held
        /// clear of (#559). ⚠ Not <see cref="Standing"/>: a footprint is the SPACING radius, and a bush's
        /// crown overhangs its own; a lens kept clear of the footprints photographed as a frame of foliage.
        /// </summary>
        public IReadOnlyList<PlantFigure> Solids { get; private set; }

        /// <summary>
        /// Every tree planted (every acacia, the young and the dead included, every baobab and every doum palm) as its own
        /// outline (<see cref="PlantOutline"/>: its meshes as a stack of upright discs), where <see cref="Solids"/> holds each
        /// of its meshes as a sphere that is loose round a tree: an acacia's wood's reaches 31 round a tree whose crown reaches
        /// 17, and down under the ground. What a lens flying low among the trees is kept off where the spheres leave it no way
        /// (the chapter intro's grass home, #1108).
        /// </summary>
        public IReadOnlyList<PlantOutline> TreeOutlines { get; private set; }

        /// <summary><see cref="Solids"/> less the trees' meshes, which <see cref="TreeOutlines"/> holds: the bushes, the scrub,
        /// the grass, the rocks, the mounds, the logs, the far treeline and the bank round the island.</summary>
        public IReadOnlyList<PlantFigure> SolidsBesideTrees { get; private set; }

        private readonly List<IDisposable> _meshes = new();

        /// <summary>
        /// What each mesh the plain is planted with is made of, as slabs at scale 1 in the mesh's own space (#1157), keyed by the mesh
        /// a bucket draws: a tree's coarse wood (its <c>Volume</c>, trunk and crown), a bush's dome, a scrub, a mound, a fallen log
        /// (<see cref="DeadwoodMesh.Body"/>), a tuft's root and a treeline mass. The rocks are not here: a rock is its own mesh
        /// (<see cref="RockMesh.Off"/>). What a test holds the plain's rocks against.
        /// </summary>
        internal Dictionary<IProceduralMesh, (string Kind, Slab[] Body)> Bodies { get; } = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Every site the last sweep settled for at negative clearance (#1157): where none of a thing's proposals stood clear, the
        /// plain keeps the least crowded one, and this says how far each of the three answers fell short there (see
        /// <see cref="CrowdedSite"/>). What a test holds the plain's crowding against.
        /// </summary>
        internal List<CrowdedSite> Crowded { get; } = new();

        /// <summary>A site settled for at negative clearance, and its three answers there: the spacing footprints'
        /// (<see cref="ScatterSpacing.Clearance"/>), the volumes' (<see cref="PlantVolumes.Clearance"/>; positive infinity for a
        /// thing with no slabs) and the rocks' (<see cref="PlantVolumes.StoneClearance"/>; positive infinity where the thing does
        /// not ask or no stone is near).</summary>
        internal readonly record struct CrowdedSite(float X, float Z, float HalfWidth, float Footprint, float Volume, float Stone);

        /// <param name="device">The device the meshes and instance buffers live on; null plants the very same plain with
        /// nothing uploaded, every mesh its lists and bounds alone: what a test reads the planting's figures off without a
        /// device (the chapter intro's landing over the plain, #1108). Nothing so planted can be drawn.</param>
        /// <param name="config">The savanna's config: the acacias' and the dressing's counts, sizes and colours.</param>
        /// <param name="terrainHeight">The ground under (x, z) — <c>TerrainMirror.Savanna</c>,
        /// the C# mirror of the shader's field, so a plant stands on the ground it is drawn over.</param>
        /// <param name="reserved">Ground already taken before anything is planted: the campfires and their
        /// hearths, which nothing may land in.</param>
        /// <param name="seed">Scatter seed; the same seed always plants the same savanna.</param>
        public SavannaScatter(GraphicsDevice device, SavannaSceneConfig config, Func<float, float, float> terrainHeight,
            IReadOnlyList<ScatterSpacing.Footprint> reserved, int seed = DEFAULT_SEED)
        {
            AcaciaConfig ac = config.Acacia;
            SavannaDressingConfig dr = config.Dressing;
            Random rng = new(seed);
            var buckets = new List<ScatterBucket>();

            //--- The meshes: a few variants of every kind, each at rolled proportions and its own structural seed.
            const int MATURE = 4, BROKEN = 1, YOUNG = 2, DEAD = 2, BUSH = 2, SCRUB = 2, TUFT = 3, MOUND = 2, ROCK = 3, LOG = 2, TREELINE = 2, BAOBAB = 2, DOUM = 2;

            var trees = new List<AcaciaMesh>();
            for (int m = 0; m < MATURE; m++)
            {
                float w = 0.8f + 0.45f * (float)rng.NextDouble();
                float h = 0.85f + 0.4f * (float)rng.NextDouble();
                trees.Add(Own(new AcaciaMesh(device, AcaciaKind.Mature, ac.Width * ac.TreeSize * 0.09f * w, ac.Height * ac.TreeSize * h, ac.Width * ac.TreeSize * w, 4100 + m)));
            }
            for (int m = 0; m < BROKEN; m++)
            {
                float w = 0.9f + 0.3f * (float)rng.NextDouble();
                trees.Add(Own(new AcaciaMesh(device, AcaciaKind.Broken, ac.Width * ac.TreeSize * 0.09f * w, ac.Height * ac.TreeSize * (0.9f + 0.2f * (float)rng.NextDouble()), ac.Width * ac.TreeSize * w, 4110 + m)));
            }
            for (int m = 0; m < YOUNG; m++)
            {
                float w = 0.7f + 0.3f * (float)rng.NextDouble();
                trees.Add(Own(new AcaciaMesh(device, AcaciaKind.Young, ac.Width * ac.TreeSize * 0.055f * w, ac.Height * ac.TreeSize * (0.55f + 0.15f * (float)rng.NextDouble()), ac.Width * ac.TreeSize * 0.9f * w, 4120 + m)));
            }
            for (int m = 0; m < DEAD; m++)
            {
                float w = 0.8f + 0.4f * (float)rng.NextDouble();
                trees.Add(Own(new AcaciaMesh(device, AcaciaKind.Dead, ac.Width * ac.TreeSize * 0.085f * w, ac.Height * ac.TreeSize * (0.8f + 0.3f * (float)rng.NextDouble()), ac.Width * ac.TreeSize * 0.85f * w, 4130 + m)));
            }

            //What each dressing mesh is made of, as slabs at scale 1 (#653): a foliage blob is one cylinder as wide as the blob and
            //as tall as it is, a mound a wide foot under a narrow spire, a boulder one squat cylinder inside its sphere
            var bushes = new FoliageMesh[BUSH];
            var bushVolume = new Slab[BUSH][];
            var bushRadius = new float[BUSH];
            var bushHeight = new float[BUSH];
            for (int m = 0; m < BUSH; m++)
            {
                float br = ac.Width * (0.5f + 0.2f * (float)rng.NextDouble());
                float bh = ac.Height * (0.22f + 0.08f * (float)rng.NextDouble());
                bushes[m] = Own(new FoliageMesh(device, br, bh, centreY: bh, seed: 4200 + m));
                bushVolume[m] = new Slab[] { new(0f, 2f * bh, br * 0.9f) };
                bushRadius[m] = br;
                bushHeight[m] = 2f * bh;
            }

            //The thorn bushes High and Ultra draw in the dome's place (#883): smaller than the dome, so inside the volume the dome
            //was planted by, and several to a dome (the bushes of one dome mesh are dealt out among THORN_PER_DOME of them, below),
            //so six shapes stand where two domes did. Their own dice: not one roll of the planting's moves
            var thorns = new ThornBushMesh[BUSH * THORN_PER_DOME];
            var thornDice = new Random(seed * 883 + THORN_STREAM);
            for (int m = 0; m < thorns.Length; m++)
            {
                (float reach, float top) = ThornSize(bushRadius[m / THORN_PER_DOME], bushHeight[m / THORN_PER_DOME],
                    (float)thornDice.NextDouble(), (float)thornDice.NextDouble());
                thorns[m] = Own(new ThornBushMesh(device, reach, top, 4250 + m));
            }

            var scrub = new FoliageMesh[SCRUB];
            var scrubVolume = new Slab[SCRUB][];
            var scrubFit = new (float Reach, float Top)[SCRUB];
            for (int m = 0; m < SCRUB; m++)
            {
                float r = dr.ScrubSize * (0.8f + 0.4f * (float)rng.NextDouble());
                float hh = r * (0.55f + 0.2f * (float)rng.NextDouble());
                scrub[m] = Own(new FoliageMesh(device, r, hh, centreY: hh * 0.8f, seed: 4300 + m, FoliageStyle.Scrub));
                scrubVolume[m] = new Slab[] { new(0f, 1.8f * hh, r * 0.9f) };
                scrubFit[m] = MeadowScatter.FineShrubSize(r, hh, hh * 0.8f, 4300 + m);
            }

            //The shrubs High and Ultra draw near the lens in the scrub's place (#1195): the meadow's shrub (#890), stems and clumps
            //of broad-leaf cards, fitted to the dome it stands in for as the meadow's and the beach's are (MeadowScatter.FineShrubSize:
            //its reach and its top), SCRUB_SHAPES of them to a dome. Off seeds of their own, so not one roll of the planting moves
            var scrubShapes = new MeadowShrubMesh[SCRUB * SCRUB_SHAPES];
            for (int m = 0; m < scrubShapes.Length; m++)
            {
                (float reach, float top) = scrubFit[m / SCRUB_SHAPES];
                scrubShapes[m] = Own(new MeadowShrubMesh(device, reach, top, SCRUB_SHAPE_SEED + m, SCRUB_CARD, SCRUB_COVER, SCRUB_FORM));
                Shaped.Add(new ShapedPlant("scrub", scrub[m / SCRUB_SHAPES], scrubShapes[m], reach, top, SCRUB_SHAPE_SEED + m, SCRUB_CARD,
                    SCRUB_COVER, SCRUB_FORM));
            }

            var tufts = new GrassTuftMesh[TUFT];
            var tuftBody = new Slab[TUFT][];
            for (int m = 0; m < TUFT; m++)
            {
                float r = dr.TuftSize * (0.8f + 0.4f * (float)rng.NextDouble());
                float th = r * (1.1f + 0.4f * (float)rng.NextDouble());
                tufts[m] = Own(new GrassTuftMesh(device, r, th, 4400 + m));

                //What a tuft is held clear of a rock by (#1157): its root, where the blades leave the ground, and not their reach,
                //since grass leaning over a stone is what grass round a stone does; a root inside one grows out of the rock
                tuftBody[m] = new Slab[] { new(0f, th * TUFT_ROOT_HEIGHT, r * TUFT_ROOT_REACH) };
            }

            var mounds = new TermiteMoundMesh[MOUND];
            var moundVolume = new Slab[MOUND][];
            for (int m = 0; m < MOUND; m++)
            {
                //The references' mounds are spires: three to four times as tall as their column is wide.
                float h = dr.MoundHeight * (0.85f + 0.3f * (float)rng.NextDouble());
                float foot = h * 0.18f * (0.9f + 0.2f * (float)rng.NextDouble());
                mounds[m] = Own(new TermiteMoundMesh(device, foot, h, irregularityPhase: 1.3f * m));
                moundVolume[m] = new Slab[] { new(0f, 0.45f * h, foot * 1.3f), new(0.45f * h, h, foot * 0.8f) };
            }

            //Rounder than the forest's flattened boulders: a kopje's rocks are eggs of granite as tall as they
            //are wide, and the same three meshes serve the lone boulders at a fraction of the size.
            var rocks = new RockMesh[ROCK];
            for (int m = 0; m < ROCK; m++)
            {
                float r = dr.KopjeRockSize * (0.75f + 0.12f * m);
                rocks[m] = Own(new RockMesh(device, r, r * (0.85f + 0.3f * (float)rng.NextDouble()), 16, irregularityPhase: 1.7f * m + 0.4f));
            }
            var rockVolume = new Slab[ROCK][];
            for (int m = 0; m < ROCK; m++)
            {
                BoundingSphere sphere = rocks[m].BoundingSphere;
                rockVolume[m] = new Slab[] { new(sphere.Center.Y - sphere.Radius * 0.8f, sphere.Center.Y + sphere.Radius * 0.9f, sphere.Radius * 0.9f) };
            }

            var logs = new DeadwoodMesh[LOG];
            for (int m = 0; m < LOG; m++)
            {
                float len = dr.LogLength * (0.8f + 0.4f * (float)rng.NextDouble());
                logs[m] = Own(new DeadwoodMesh(device, len, len * 0.1f * (0.8f + 0.4f * (float)rng.NextDouble()), 4500 + m));
            }
            var logBody = new Slab[LOG][];
            for (int m = 0; m < LOG; m++) logBody[m] = DeadwoodMesh.Body(logs[m].Length, logs[m].Radius, 4500 + m);

            var baobabs = new BaobabMesh[BAOBAB];
            for (int m = 0; m < BAOBAB; m++)
                baobabs[m] = Own(new BaobabMesh(device, dr.BaobabHeight * (0.85f + 0.3f * (float)rng.NextDouble()), 4700 + m));

            var doums = new DoumPalmMesh[DOUM];
            for (int m = 0; m < DOUM; m++)
                doums[m] = Own(new DoumPalmMesh(device, dr.DoumPalmHeight * (0.85f + 0.3f * (float)rng.NextDouble()), 4800 + m));

            var treeline = new FoliageMesh[TREELINE];
            var treelineBody = new Slab[TREELINE][];
            var treelineFit = new (float Reach, float Top)[TREELINE];
            for (int m = 0; m < TREELINE; m++)
            {
                float r = dr.TreelineSize * (0.8f + 0.4f * (float)rng.NextDouble());
                float hh = r * (0.35f + 0.15f * (float)rng.NextDouble());
                //Its body (#1157): the mass stands from under the ground (its middle sinks into it) to 1.6 of its half-height
                treelineBody[m] = new Slab[] { new(0f, 1.6f * hh, 0.9f * r) };
                treeline[m] = Own(new FoliageMesh(device, r, hh, centreY: hh * 0.6f, seed: 4600 + m, FoliageStyle.Scrub));
                treelineFit[m] = MeadowScatter.FineShrubSize(r, hh, hh * 0.6f, 4600 + m);
            }

            //And the treeline's masses near the lens (#1195): the same shrub fitted to the mass, its leaf down under the ground the
            //mass is sunk in and its stems spread into a stand of trunks under it (TREELINE_FORM)
            var treelineShapes = new MeadowShrubMesh[TREELINE * TREELINE_SHAPES];
            MeadowShrubMesh.ShrubForm treelineForm = TREELINE_FORM with { Ground = TREELINE_SINK * dr.TreelineSize };
            for (int m = 0; m < treelineShapes.Length; m++)
            {
                (float reach, float top) = treelineFit[m / TREELINE_SHAPES];
                treelineShapes[m] = Own(new MeadowShrubMesh(device, reach, top, TREELINE_SHAPE_SEED + m, TREELINE_CARD, TREELINE_COVER,
                    treelineForm));
                Shaped.Add(new ShapedPlant("treeline", treeline[m / TREELINE_SHAPES], treelineShapes[m], reach, top, TREELINE_SHAPE_SEED + m,
                    TREELINE_CARD, TREELINE_COVER, treelineForm));
            }

            //--- The instance lists, one per mesh (a tree's canopy and wood share one).
            var treeInstances = new List<ModelInstance>[trees.Count];
            for (int m = 0; m < trees.Count; m++) treeInstances[m] = new List<ModelInstance>();
            var bushInstances = Lists(BUSH);
            var scrubInstances = Lists(SCRUB);
            var tuftInstances = Lists(TUFT);
            var moundInstances = Lists(MOUND);

            //Two heaps for the thorn trees and the palms, one flatter apron for the baobabs (#670)
            var heaps = new SoilHeapMesh[]
            {
                Own(new SoilHeapMesh(device, HEAP_HEIGHT, irregularityPhase: 0.4f)),
                Own(new SoilHeapMesh(device, HEAP_HEIGHT, irregularityPhase: 2.1f)),
                Own(new SoilHeapMesh(device, FLAT_HEAP_HEIGHT, irregularityPhase: 3.7f)),
            };
            var heapInstances = Lists(heaps.Length);
            var rockInstances = Lists(ROCK);
            var logInstances = Lists(LOG);
            var baobabInstances = Lists(BAOBAB);
            var doumInstances = Lists(DOUM);
            var treelineInstances = Lists(TREELINE);
            var acaciaFigures = new List<PlantFigure>();
            var baobabFigures = new List<PlantFigure>();
            Acacias = acaciaFigures;
            Baobabs = baobabFigures;

            //Cluster centres the plants gather around, so the savanna reads as groves rather than an even
            //scatter. A minority of plants are placed solo.
            float[] clusterX = new float[ac.Clusters];
            float[] clusterZ = new float[ac.Clusters];
            for (int c = 0; c < ac.Clusters; c++)
            {
                float ca = (float)rng.NextDouble() * MathHelper.TwoPi;
                float cr = ac.MinRadius + (float)rng.NextDouble() * (ac.MaxRadius - ac.MinRadius);
                clusterX[c] = MathF.Cos(ca) * cr;
                clusterZ[c] = MathF.Sin(ca) * cr;
            }

            //What is already standing, so the next thing can be kept out of it — ScatterSpacing's rule, one
            //copy with the forest's (#108). One list for the whole plain: a mound does not stand inside a
            //tree, and nothing stands in a hearth.
            var standing = new List<ScatterSpacing.Footprint>(reserved);
            Standing = standing;

            //And the subset of it a worn path goes ROUND (#476) — what the trail test below bends the paths
            //by. It holds the PREVIOUS sweep's finished plain rather than the one being planted; see the
            //sweep loop for why, and note that TrailWarpField filters by the same radius when it bakes the
            //texture the shader samples, so the two sides mean the same thing by "worth going round".
            var bendBy = new List<ScatterSpacing.Footprint>();

            //Which site is being placed, counted from the start of each sweep: it is what keys a site's own
            //stream of dice (see Propose), so the n-th plant of one sweep is the n-th plant of the next.
            int sitesPlaced = 0;

            //What is standing, as volumes (#653): the second half of the rule, beside `standing`'s footprints. Reset with it.
            var placedVolumes = new List<PlantVolumes.Placed>();

            //And the rocks as they stand (#1157): each of a kopje's rocks and each lone boulder, as its own mesh, so what is planted
            //after them is held clear of the stone itself and not of the slab round the kopje, which its rocks round the foot
            //reach past (the bank's stones join them once they are laid). Reset with the rest every sweep.
            var stones = new List<PlantVolumes.Stone>();
            var stonePoints = new List<Vector3>();

            //One proposal of a spot: near a cluster centre (denser towards it) or anywhere in the ring.
            //
            //⚠ It draws from the SITE's own stream, not from the planting's (#476). A site that needs a
            //second proposal must not shift the dice for everything planted after it: the sweep below
            //plants the same plain several times over and keeps the last, and that only converges if a
            //plant moved in one sweep moves ALONE. On a shared stream it would not — one extra proposal
            //re-rolls every plant after it, and each sweep would be a fresh savanna tested against the
            //paths of a plain that no longer exists.
            (float, float) Propose(Random site, float minR, float maxR, float clusterShare, float spread)
            {
                float cx, cz;
                if (site.NextDouble() < clusterShare)
                {
                    int c = site.Next(ac.Clusters);
                    float off = (float)site.NextDouble();
                    float d = off * off * spread;
                    float da = (float)site.NextDouble() * MathHelper.TwoPi;
                    cx = clusterX[c] + MathF.Cos(da) * d;
                    cz = clusterZ[c] + MathF.Sin(da) * d;
                }
                else
                {
                    float a = (float)site.NextDouble() * MathHelper.TwoPi;
                    float r = minR + (float)site.NextDouble() * (maxR - minR);
                    cx = MathF.Cos(a) * r;
                    cz = MathF.Sin(a) * r;
                }
                //Keep clear of the island, and inside the ring.
                float dist = MathF.Sqrt(cx * cx + cz * cz);
                if (dist > 0.01f && (dist < minR || dist > maxR))
                {
                    float to = MathHelper.Clamp(dist, minR, maxR);
                    cx *= to / dist;
                    cz *= to / dist;
                }
                return (cx, cz);
            }

            //A plant's own frame: a small lean off vertical (a leaning tree reads as a tree, a tilted one as a
            //felled one — the forest's TREE_LEAN), a free yaw, the uniform size, and planted on the ground.
            //Scale first so it stays uniform, then the tilt and spin, then the translation. The instance's own
            //dryness and brightness ride in Custom (Acacia.fx reads them).
            //Whatever is planted near the island stands ON its bank (#608), not inside it
            float Stand(float x, float z) => MathF.Max(terrainHeight(x, z), IslandBerm.SurfaceY(terrainHeight, seed, x, z));

            //The lowest ground under a trunk's flat underside (#658). A trunk stands on a disc at its pivot, and on a
            //slope the ground under the downhill half of that disc is LOWER than at its centre: planted at the
            //centre's height (as every tree was), a baobab's downhill side hung in the air - measured on the shipped
            //plain over four seeds, the ground under a trunk's ring lay 0.09 to 0.13 below its centre for the median
            //tree and up to 1.1 below it for the worst, the owner's "levitating". Planted at the lowest point under
            //the ring instead, the downhill side touches and the uphill side is buried, which is what a tree on a
            //hillside is. Nothing is sampled when the base has no radius (the bushes, the mounds, the rocks - round
            //things that settle into the ground by their own shape), so they are planted exactly as they were.
            float LowestUnder(float x, float z, float baseRadius)
            {
                float lowest = Stand(x, z);
                if (baseRadius <= 0f) return lowest;

                for (int k = 0; k < BASE_RING_SAMPLES; k++)
                {
                    float around = k * (MathHelper.TwoPi / BASE_RING_SAMPLES);
                    lowest = MathF.Min(lowest, Stand(x + MathF.Cos(around) * baseRadius, z + MathF.Sin(around) * baseRadius));
                }
                return lowest;
            }

            ModelInstance Plant(float x, float z, float scale, float lean, float sink, float dryness, float jitter, float baseRadius = 0f)
            {
                (float yaw, float leanDir) = Turn();
                return Planted(PlantWorld(x, z, scale, lean, sink, baseRadius, yaw, leanDir), x, z, dryness, jitter);
            }

            //The two dice Plant rolls for a plant's frame, in its order: the yaw, then the direction of the lean. Rolled ahead of
            //the site where the site is asked how the plant will stand among the rocks (#1157); the site's own stream is not this
            //one, so the plain's dice stay in the order they always were.
            (float Yaw, float LeanDir) Turn() => ((float)rng.NextDouble() * MathHelper.TwoPi, (float)rng.NextDouble() * MathHelper.TwoPi);

            Matrix PlantWorld(float x, float z, float scale, float lean, float sink, float baseRadius, float yaw, float leanDir) =>
                Matrix.CreateScale(scale)
                * Matrix.CreateFromAxisAngle(new Vector3(MathF.Cos(leanDir), 0f, MathF.Sin(leanDir)), lean)
                * Matrix.CreateRotationY(yaw)
                * Matrix.CreateTranslation(x, LowestUnder(x, z, baseRadius) - sink, z);

            //Custom.z: how far the ground at the trunk's centre stands above its pivot (#670) — a tree planted at
            //the lowest ground under its ring (#658) or sunk has its pivot under the ground the eye sees, by up to a
            //unit and more on a slope, and the bark's earth and darkened foot are measured from that ground
            ModelInstance Planted(Matrix world, float x, float z, float dryness, float jitter) =>
                new(world, new Vector4(dryness, jitter, Stand(x, z) - world.M42, 0f));

            //How far a thing of this body planted so clears the rocks standing so far (#1157), negative where it stands in one
            float StoneClear(Matrix world, Slab[] body) => PlantVolumes.StoneClearance(world, body, stones, Stand, stonePoints);

            //A thing with a flat underside (a rock, a termite mound), planted with the dice Plant rolls — its yaw, then the
            //direction of its lean — and stood where its whole underside rim is under the ground, whatever the slope and the lean (#938).
            //Planted at the ground under its centre and tipped, as every one was, the downhill side hung in the air and the lean
            //showed the flat underside over the grass. The rim is the underside's radius at scale 1, and so is the burial
            ModelInstance PlantResting(float x, float z, float scale, float lean, float rimRadius, float burial, float dryness, float jitter)
            {
                float yaw = (float)rng.NextDouble() * MathHelper.TwoPi;
                float leanDir = (float)rng.NextDouble() * MathHelper.TwoPi;
                Matrix orientation = Matrix.CreateScale(scale)
                    * Matrix.CreateFromAxisAngle(new Vector3(MathF.Cos(leanDir), 0f, MathF.Sin(leanDir)), lean)
                    * Matrix.CreateRotationY(yaw);
                float y = GroundSettling.RestHeight(Stand, x, z, rimRadius, orientation, burial * scale);
                Matrix world = orientation * Matrix.CreateTranslation(x, y, z);
                return new ModelInstance(world, new Vector4(dryness, jitter, Stand(x, z) - world.M42, 0f));
            }

            //A fallen log's frame, laid along the ground it lies on (#938): pitched to the slope under it and sunk, where it lay level
            //at the height of its middle with a random lean — an end in the air and the other buried to the axis on any slope (36 of
            //60 logs over five seeds had an end 0.3 and more over the ground). Its yaw is the first of the two dice Plant rolls
            //(Turn); the direction of the lean is rolled and not used, since a log is laid by its slope, not tipped across its length
            Matrix LogWorld(float x, float z, float scale, DeadwoodMesh log, float yaw)
            {
                (float pitch, float y) = GroundSettling.LayLog(Stand, x, z, yaw, log.Length * scale, -LOG_UNDERSIDE * log.Radius * scale, LOG_SINK * log.Radius * scale);
                return Matrix.CreateScale(scale) * Matrix.CreateRotationZ(pitch) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(x, y, z);
            }

            float Jitter() => (float)(rng.NextDouble() - 0.5) * 0.24f;

            //Everything on the plain, in one sweep — and the plain is planted SEVERAL TIMES OVER (#476).
            //The shape is odd enough to be worth the paragraph, because a measurement forced it rather than
            //taste choosing it.
            //
            //A path bends round what stands on the plain, so "is this site on a path?" cannot be answered
            //until the plain is planted — and the answer moves the plants. The two depend on each other.
            //Bending the paths by whatever happened to be standing already (the obvious way: one sweep, the
            //list growing as it goes) fixed the GROUND COVER, which goes in last when nearly everything is
            //already in, and did next to nothing for the TREES, which go in FIRST, when there is nothing
            //for a path to bend round yet — measured over three seeds, trees on a path went 23 → 12,
            //22 → 20 and 14 → 15. The trees are what the owner's report is about.
            //
            //So the first sweep plants the plain with no trail test at all, and what it puts down is what
            //the paths are bent by in the next, which plants the same plain again from the same dice and
            //this time declines the sites those paths run through. Only the last sweep's instances are
            //kept; the ones before it exist to find out where the tracks will be. PLANTING_SWEEPS carries
            //the count and what each one is worth.
            void PlantThePlain(bool avoidTrails)
            {
                //The same dice every sweep, so each one is the last with its offenders moved rather than a
                //fresh savanna. Reset here and not at the top: the meshes and the cluster centres above are
                //rolled once and stay.
                rng = new Random(seed ^ PLANTING_STREAM);
                sitesPlaced = 0;

                standing.Clear();
                standing.AddRange(reserved);
                placedVolumes.Clear();
                stones.Clear();
                Crowded.Clear();

                for (int m = 0; m < treeInstances.Length; m++) treeInstances[m].Clear();
                Clear(bushInstances); Clear(scrubInstances); Clear(tuftInstances); Clear(moundInstances);
                Clear(rockInstances); Clear(logInstances); Clear(baobabInstances); Clear(doumInstances);
                acaciaFigures.Clear();
                baobabFigures.Clear();

                //The best of a few proposals against what stands already: the first clear one, else the
                //least crowded. Records the footprint and returns where it landed.
                //
                //"Clear" is two questions since #476 — room to stand, and NOT ON A PATH. The second is the
                //belt and braces behind TrailWarpField: the path already bends round what is planted, and
                //this refuses the sites where the bend could not carry it clear (a dense clump, or a track
                //threading between two trunks). In the first sweep there are no paths to answer to yet.
                //
                //And since #1157, clear of the rocks standing so far, for a thing planted after them: stoneClearance says how far the
                //thing standing at a site would clear them (StoneClear over the frame it will be planted in), the third answer, and
                //a site in a rock is refused as one in a neighbour is. It is asked only of a site a stone could reach, stoneReach
                //being how far the thing reaches from it (NearAStone): working out the frame is the dear part. Every die of such
                //a thing is rolled before its site, in the order it always was, so asking moves no plant whose site was clear.
                (float x, float z) Place(float halfWidth, float minR, float maxR, float clusterShare, float spread,
                    Slab[] slabs = null, float scale = 1f, float sink = 0f, Func<float, float, float> stoneClearance = null, float stoneReach = 0f)
                {
                    Random site = new(seed * 397 + sitesPlaced++);

                    float x = 0f, z = 0f;
                    float bestClearance = float.NegativeInfinity;
                    float bestFoot = 0f, bestVolume = 0f, bestStone = 0f;
                    bool bestOnPath = true;     //nothing is chosen yet, and anything at all beats that
                    for (int attempt = 0; attempt < SAVANNA_TRIES; attempt++)
                    {
                        (float cx, float cz) = Propose(site, minR, maxR, clusterShare, spread);
                        float foot = ScatterSpacing.Clearance(cx, cz, halfWidth, standing);

                        //And the volumes: the worse of the two answers, so a site has to be clear of its neighbours' trunks and
                        //crowns as well as of their footprints (#653). Only a thing that has slabs asks the second question.
                        float volume = slabs != null
                            ? PlantVolumes.Clearance(cx, cz, Stand(cx, cz) - sink, scale, slabs, placedVolumes)
                            : float.PositiveInfinity;
                        float stone = stoneClearance != null && PlantVolumes.NearAStone(cx, cz, stoneReach, stones)
                            ? stoneClearance(cx, cz)
                            : float.PositiveInfinity;
                        float clearance = MathF.Min(foot, MathF.Min(volume, stone));

                        //⚠ The STEM, not the crown: the trodden ground is tested at the one point the thing
                        //actually stands on, and deliberately not over the spacing footprint, which is the
                        //crown's reach. A path running under a canopy is what a path does — people walk
                        //under trees — and refusing every site whose crown oversails a track would empty
                        //the groves along every path on the plain. What is nonsense is the TRUNK in the
                        //worn earth.
                        float trodden = avoidTrails ? SavannaTrails.Trodden(cx, cz, bendBy, config) : 0f;

                        bool onPath = trodden > TRAIL_REFUSE;

                        //⚠ Two keys, and the PATH is the first of them — not a penalty added to the
                        //clearance, which is what this was until it was measured. Where no proposal is both
                        //clear and off a path, a priced trail loses to elbow room every time: a tree with
                        //twenty units of space on a track beat one that had to interlace a crown to stand
                        //beside it, and 16 to 19 plants a seed were put back onto a path that way, against
                        //19 to 25 still standing on one at the end — nearly all of what was left. And in
                        //not one case were all eight proposals on a track: there was always somewhere else
                        //to stand. Ranking the path first costs little, and the measurement says how much:
                        //it is the gap between the roomiest proposal and the roomiest off-path one, and
                        //only about one proposal in ten is on a path at all.
                        if ((bestOnPath && !onPath) || (onPath == bestOnPath && clearance > bestClearance))
                        {
                            bestOnPath = onPath;
                            bestClearance = clearance;
                            (bestFoot, bestVolume, bestStone) = (foot, volume, stone);
                            x = cx;
                            z = cz;
                        }
                        if (clearance >= 0f && !onPath) break;
                    }
                    if (bestClearance < 0f) Crowded.Add(new CrowdedSite(x, z, halfWidth, bestFoot, bestVolume, bestStone));
                    standing.Add(new ScatterSpacing.Footprint(x, z, halfWidth));
                    if (slabs != null)
                    {
                        placedVolumes.Add(new PlantVolumes.Placed(x, z, Stand(x, z) - sink, scale, slabs));
                    }

                    return (x, z);
                }

                //--- The acacias and the bushes: #202's planting, with the trees split across their kinds.
                for (int i = 0; i < ac.Count; i++)
                {
                    //Rolled BEFORE the position, because the position depends on how wide this plant is: a bush
                    //needs a third of a tree's room and should not be pushed out as though it needed all of it.
                    float rand = (float)rng.NextDouble();
                    bool isBush = rng.NextDouble() < ac.BushFraction;

                    if (isBush)
                    {
                        float sizeScale = 0.7f + 0.6f * rand;

                        //The variant is rolled before the site now, because the site is chosen by what the variant is made of.
                        //The dice are the same in the same order: the site's own stream is not this one.
                        int bush = rng.Next(BUSH);
                            (float x, float z) = Place(ac.Width * 0.5f * sizeScale, ac.MinRadius, ac.MaxRadius, 0.82f, ac.ClusterSpread, bushVolume[bush], sizeScale);
                        bushInstances[bush].Add(Plant(x, z, sizeScale, 0.06f * (float)rng.NextDouble(), 0f, (float)rng.NextDouble(), Jitter()));
                        continue;
                    }

                    //Which kind of tree: the fractions are of the trees, taken in turn.
                    float kindRoll = (float)rng.NextDouble();
                    AcaciaKind kind = kindRoll < ac.DeadFraction ? AcaciaKind.Dead
                        : kindRoll < ac.DeadFraction + ac.YoungFraction ? AcaciaKind.Young
                        : kindRoll < ac.DeadFraction + ac.YoungFraction + ac.BrokenFraction ? AcaciaKind.Broken
                        : AcaciaKind.Mature;

                    int first = kind switch { AcaciaKind.Mature => 0, AcaciaKind.Broken => MATURE, AcaciaKind.Young => MATURE + BROKEN, _ => MATURE + BROKEN + YOUNG };
                    int count = kind switch { AcaciaKind.Mature => MATURE, AcaciaKind.Broken => BROKEN, AcaciaKind.Young => YOUNG, _ => DEAD };
                    int variant = first + rng.Next(count);

                    float treeScale = 0.8f + 0.5f * rand;
                    float halfWidth = ac.Width * ac.TreeSize * treeScale * (kind == AcaciaKind.Young ? 0.6f : 1f);
                    {
                            (float x, float z) = Place(halfWidth, ac.MinRadius, ac.MaxRadius, 0.82f, ac.ClusterSpread, trees[variant].Volume, treeScale);
                        //A dead tree is one shade of bleached wood; the living ones each lean their own way towards dry.
                        float dryness = kind == AcaciaKind.Dead ? 0f : (float)rng.NextDouble();
                        float lean = (kind == AcaciaKind.Broken ? 0.10f : 0.06f) * (float)rng.NextDouble();
                        ModelInstance planted = Plant(x, z, treeScale, lean, 0f, dryness, Jitter(), trees[variant].BaseRadius * treeScale);
                        treeInstances[variant].Add(planted);

                        //The umbrella-crowned ones, for a camera to point at (#559): the canopy's own sphere.
                        if (trees[variant].Canopy != null && (kind == AcaciaKind.Mature || kind == AcaciaKind.Broken))
                            acaciaFigures.Add(PlantFigure.Of(trees[variant].Canopy.BoundingSphere, planted.World, ac.Width * ac.TreeSize * 0.09f));
                    }
                }

                //--- The scrub: thickets round the groves (a tighter spread than the trees') and the odd one alone.
                for (int i = 0; i < dr.ScrubCount; i++)
                {
                    float s = 0.7f + 0.6f * (float)rng.NextDouble();
                    int shrub = rng.Next(SCRUB);
                    (float x, float z) = Place(dr.ScrubSize * s, ac.MinRadius, ac.MaxRadius, 0.7f, ac.ClusterSpread * 0.8f, scrubVolume[shrub], s);
                    scrubInstances[shrub].Add(Plant(x, z, s, SCRUB_LEAN * (float)rng.NextDouble(), 0f, (float)rng.NextDouble(), Jitter()));
                }

                //--- The termite mounds: alone in the open, never in a grove, sunk a little into the earth they are made of.
                for (int i = 0; i < dr.MoundCount; i++)
                {
                    float s = 0.7f + 0.6f * (float)rng.NextDouble();
                    int mound = rng.Next(MOUND);
                    (float x, float z) = Place(dr.MoundHeight * 0.4f * s, ac.MinRadius + 20f, ac.MaxRadius, 0f, 0f, moundVolume[mound], s, 0.15f * s);
                    float moundLean = 0.05f * (float)rng.NextDouble();
                    float moundDry = 0.3f * (float)rng.NextDouble();
                    moundInstances[mound].Add(PlantResting(x, z, s, moundLean, mounds[mound].FootRadius, MOUND_BURIAL * mounds[mound].FootRadius, moundDry, Jitter()));
                }

                //--- The kopjes: a pile of boulders each, the biggest at the middle and set into the ground, the
                //rest round it and one or two up on the big one - a heap, which is what a kopje is.
                for (int k = 0; k < dr.KopjeCount; k++)
                {
                    int rockCount = dr.KopjeRocksMin + rng.Next(Math.Max(1, dr.KopjeRocksMax - dr.KopjeRocksMin + 1));
                    float pileRadius = dr.KopjeRockSize * 2.2f;
                    (float kx, float kz) = Place(pileRadius, ac.MinRadius + 40f, ac.MaxRadius, 0f, 0f, new Slab[] { new(0f, dr.KopjeRockSize * 2.4f, pileRadius * 0.85f) });
                    float baseHeight = 0f, baseY = 0f, baseScale = 1f;
                    RockMesh baseRock = null;

                    //The base rock's own surface where the lesser rocks stand on it, as the ground they rest on (#938)
                    float BaseSurface(float px, float pz)
                    {
                        float radial = MathF.Sqrt((px - kx) * (px - kx) + (pz - kz) * (pz - kz)) / (baseRock.Radius * baseScale);
                        return radial >= 1f ? float.NegativeInfinity : baseY + baseRock.SurfaceAt(radial) * baseScale;
                    }

                    for (int r = 0; r < rockCount; r++)
                    {
                        int variant = rng.Next(ROCK);
                        float s, x, z, burial, tilt;
                        if (r == 0)
                        {
                            s = 0.9f + 0.2f * (float)rng.NextDouble();
                            x = kx; z = kz;
                            baseHeight = rocks[variant].BoundingSphere.Radius * 0.9f * s;
                            burial = baseHeight * 0.3f;
                            tilt = 0.05f + 0.1f * (float)rng.NextDouble();
                        }
                        else if (r < 3)
                        {
                            //Up on the base rock, smaller, tipped over its shoulder.
                            s = 0.45f + 0.25f * (float)rng.NextDouble();
                            float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                            float d = dr.KopjeRockSize * (0.3f + 0.4f * (float)rng.NextDouble());
                            x = kx + MathF.Cos(a) * d; z = kz + MathF.Sin(a) * d;
                            burial = rocks[variant].Height * s * KOPJE_SHOULDER_EMBED;
                            tilt = 0.15f + 0.3f * (float)rng.NextDouble();
                        }
                        else
                        {
                            //Round the foot, half-buried.
                            s = 0.4f + 0.4f * (float)rng.NextDouble();
                            float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                            float d = dr.KopjeRockSize * (1.0f + 0.6f * (float)rng.NextDouble());
                            x = kx + MathF.Cos(a) * d; z = kz + MathF.Sin(a) * d;
                            burial = dr.KopjeRockSize * s * 0.25f;
                            tilt = 0.1f + 0.25f * (float)rng.NextDouble();
                        }
                        float yaw = (float)rng.NextDouble() * MathHelper.TwoPi;
                        float tiltDir = (float)rng.NextDouble() * MathHelper.TwoPi;
                        Matrix orientation = Matrix.CreateScale(s)
                            * Matrix.CreateFromAxisAngle(new Vector3(MathF.Cos(tiltDir), 0f, MathF.Sin(tiltDir)), tilt)
                            * Matrix.CreateRotationY(yaw);

                        //Every rock rests where its whole flat underside rim is under the ground: the base rock and the ones round the
                        //foot, set into it (at a fixed height over the middle's ground, as they were, the downhill side of a kopje floated
                        //and a lean showed the underside); the two on the shoulder perch on the base rock's top, set into it, and overhang
                        //where it falls away, hung at a fixed height over the ground they did not touch (#938)
                        float y = float.NaN;
                        if (r >= 1 && r < 3) y = GroundSettling.PerchHeight(BaseSurface, x, z, rocks[variant].Radius, orientation, burial);
                        if (float.IsNaN(y)) y = GroundSettling.RestHeight(terrainHeight, x, z, rocks[variant].Radius * ROCK_RIM_REACH, orientation, burial);
                        if (r == 0) { baseRock = rocks[variant]; baseY = y; baseScale = s; }
                        Matrix world = orientation * Matrix.CreateTranslation(x, y, z);
                        rockInstances[variant].Add(new ModelInstance(world, new Vector4(0.4f * (float)rng.NextDouble(), Jitter(), 0f, 0f)));
                        stones.Add(new PlantVolumes.Stone(rocks[variant], world));
                    }
                }

                //--- The baobabs: alone in the open like the mounds, never in a grove, and big - the footprint is
                //the crown's reach, so nothing else stands under one.
                for (int i = 0; i < dr.BaobabCount; i++)
                {
                    int variant = rng.Next(BAOBAB);
                    float s = 0.85f + 0.3f * (float)rng.NextDouble();
                    float lean = 0.03f * (float)rng.NextDouble(), dryness = (float)rng.NextDouble(), jitter = Jitter();
                    (float yaw, float leanDir) = Turn();
                    Slab[] body = baobabs[variant].Volume;
                    float foot = baobabs[variant].BaseRadius * s;
                    (float x, float z) = Place(dr.BaobabHeight * 0.45f * s, ac.MinRadius + 30f, ac.MaxRadius, 0f, 0f, body, s,
                        stoneClearance: (cx, cz) => StoneClear(PlantWorld(cx, cz, s, lean, 0f, foot, yaw, leanDir), body), stoneReach: PlantVolumes.BodyReach(body) * s);
                    ModelInstance planted = Planted(PlantWorld(x, z, s, lean, 0f, foot, yaw, leanDir), x, z, dryness, jitter);
                    baobabInstances[variant].Add(planted);
                    BoundingSphere whole = BoundingSphere.CreateMerged(baobabs[variant].Wood.BoundingSphere, baobabs[variant].Foliage.BoundingSphere);
                    baobabFigures.Add(PlantFigure.Of(whole, planted.World, dr.BaobabHeight * 0.2f));
                }

                //--- The doum palms: in clumps of two or three, the way they grow, each clump placed as a whole
                //and its palms kept out of each other inside it.
                for (int i = 0; i < dr.DoumPalmCount;)
                {
                    int clump = Math.Min(2 + rng.Next(2), dr.DoumPalmCount - i);

                    //Every palm's dice before the clump's site (#1157), in the order they were always rolled: where each stands off
                    //the clump's middle, its size, its mesh (the variant first, as it was rolled first before), its lean, shade and frame
                    var palms = new (float Dx, float Dz, float S, int Palm, float Lean, float Dryness, float Jitter, float Yaw, float LeanDir)[clump];
                    for (int p = 0; p < clump; p++)
                    {
                        float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                        float d = p == 0 ? 0f : dr.DoumPalmHeight * (0.25f + 0.25f * (float)rng.NextDouble());
                        float s = 0.8f + 0.4f * (float)rng.NextDouble();
                        int palm = rng.Next(DOUM);
                        float lean = 0.08f * (float)rng.NextDouble(), dryness = (float)rng.NextDouble(), jitter = Jitter();
                        (float yaw, float leanDir) = Turn();
                        palms[p] = (MathF.Cos(a) * d, MathF.Sin(a) * d, s, palm, lean, dryness, jitter, yaw, leanDir);
                    }
                    float clumpReach = 0f;
                    foreach (var palm in palms)
                        clumpReach = MathF.Max(clumpReach, new Vector2(palm.Dx, palm.Dz).Length() + PlantVolumes.BodyReach(doums[palm.Palm].Volume) * palm.S);
                    Matrix PalmWorld(int p, float cx, float cz) => PlantWorld(cx + palms[p].Dx, cz + palms[p].Dz, palms[p].S, palms[p].Lean, 0f,
                        doums[palms[p].Palm].BaseRadius * palms[p].S, palms[p].Yaw, palms[p].LeanDir);
                    float ClumpClear(float cx, float cz)
                    {
                        float clear = float.PositiveInfinity;
                        for (int p = 0; p < palms.Length; p++) clear = MathF.Min(clear, StoneClear(PalmWorld(p, cx, cz), doums[palms[p].Palm].Volume));
                        return clear;
                    }

                    (float x, float z) = Place(dr.DoumPalmHeight * 0.5f, ac.MinRadius + 10f, ac.MaxRadius, 0.5f, ac.ClusterSpread,
                        new Slab[] { new(0f, dr.DoumPalmHeight * 1.05f, dr.DoumPalmHeight * 0.45f) }, stoneClearance: ClumpClear, stoneReach: clumpReach);
                    for (int p = 0; p < clump; p++, i++)
                        doumInstances[palms[p].Palm].Add(Planted(PalmWorld(p, x, z), x + palms[p].Dx, z + palms[p].Dz, palms[p].Dryness, palms[p].Jitter));
                }

                //--- The lone boulders: the kopjes' own meshes at a smaller size, each alone and half-buried.
                for (int i = 0; i < dr.BoulderCount; i++)
                {
                    int variant = rng.Next(ROCK);
                    float s = dr.BoulderSize / dr.KopjeRockSize * (0.6f + 0.5f * (float)rng.NextDouble());
                    float r = rocks[variant].BoundingSphere.Radius * s;
                    (float x, float z) = Place(r, ac.MinRadius, ac.MaxRadius, 0.4f, ac.ClusterSpread, rockVolume[variant], s, r * 0.3f);
                    float boulderLean = 0.1f + 0.2f * (float)rng.NextDouble();
                    float boulderDry = 0.4f * (float)rng.NextDouble();
                    ModelInstance boulder = PlantResting(x, z, s, boulderLean, rocks[variant].Radius * ROCK_RIM_REACH, 0.3f * rocks[variant].BoundingSphere.Radius, boulderDry, Jitter());
                    rockInstances[variant].Add(boulder);
                    stones.Add(new PlantVolumes.Stone(rocks[variant], boulder.World));
                }

                //--- The fallen trees: in the open and at the groves' edges alike, sunk a quarter of their thickness.
                for (int i = 0; i < dr.LogCount; i++)
                {
                    float s = 0.8f + 0.4f * (float)rng.NextDouble();
                    //Every die before the site (#1157), in the order they were always rolled: the site is asked where the log will lie
                    int log = rng.Next(LOG);
                    rng.NextDouble();   //what the lean's roll was, kept so the plain's dice stay where they were
                    float logDry = 0.5f * (float)rng.NextDouble(), jitter = Jitter();
                    (float yaw, _) = Turn();
                    (float x, float z) = Place(dr.LogLength * 0.5f * s, ac.MinRadius, ac.MaxRadius, 0.5f, ac.ClusterSpread,
                        stoneClearance: (cx, cz) => StoneClear(LogWorld(cx, cz, s, logs[log], yaw), logBody[log]), stoneReach: PlantVolumes.BodyReach(logBody[log]) * s);
                    logInstances[log].Add(Planted(LogWorld(x, z, s, logs[log], yaw), x, z, logDry, jitter));
                }

                //--- The tufts: everywhere, nearest the island of anything, and cheap to lose (DetailOnly).
                for (int i = 0; i < dr.TuftCount; i++)
                {
                    float s = 0.7f + 0.6f * (float)rng.NextDouble();
                    //Every die before the site (#1157), in the order they were always rolled: the site is asked where the root will be
                    int tuft = rng.Next(TUFT);
                    float lean = 0.1f * (float)rng.NextDouble(), dryness = (float)rng.NextDouble(), jitter = Jitter();
                    (float yaw, float leanDir) = Turn();
                    (float x, float z) = Place(dr.TuftSize * s, dr.TuftMinRadius, dr.TuftMaxRadius, 0.3f, ac.ClusterSpread,
                        stoneClearance: (cx, cz) => StoneClear(PlantWorld(cx, cz, s, lean, 0f, 0f, yaw, leanDir), tuftBody[tuft]), stoneReach: PlantVolumes.BodyReach(tuftBody[tuft]) * s);
                    tuftInstances[tuft].Add(Planted(PlantWorld(x, z, s, lean, 0f, 0f, yaw, leanDir), x, z, dryness, jitter));
                }
            }

            for (int sweep = 0; sweep < PLANTING_SWEEPS; sweep++)
            {
                PlantThePlain(avoidTrails: sweep > 0);

                //What the next sweep's paths bend round: this sweep's finished plain, whole, rather than a
                //list that grew as it went. A path is bent by the whole plain or it is bent by an accident
                //of planting order, and the texture the shader samples is built from the whole plain too.
                bendBy.Clear();
                for (int i = 0; i < standing.Count; i++)
                    if (standing[i].Radius >= config.TrailAvoidMinRadius) bendBy.Add(standing[i]);
            }

            //--- The feet (#670): tufts of grass against every trunk, the references' plainest word on where a tree
            //meets the plain — grass grows up round a trunk rather than stopping short of it. Planted once the plain
            //is final and off their own dice, so every site above, and the treeline below, is the one it was; and
            //they stand in nobody's footprint, because they are the tree's own.
            var footDice = new Random(seed ^ FOOT_STREAM);
            void FootTufts(List<ModelInstance> trunks, float footRadius, int least, bool baobab)
            {
                for (int t = 0; t < trunks.Count; t++)
                {
                    Matrix at = trunks[t].World;
                    float treeScale = new Vector3(at.M11, at.M12, at.M13).Length();
                    float foot = footRadius * treeScale;

                    //The heap of earth the trunk rises out of, first (#670): centred on the trunk, half-way between the
                    //ground at its middle and the lowest ground under its rim, so on a slope its downhill side still
                    //meets the plain and its uphill side runs into it. Its own dice, drawn whether it stands or not.
                    int heapMesh = baobab ? 2 : footDice.Next(2);
                    float heapRadius = foot * (baobab ? BAOBAB_HEAP_REACH : HEAP_REACH) * (0.85f + 0.3f * (float)footDice.NextDouble());
                    float heapYaw = (float)footDice.NextDouble() * MathHelper.TwoPi;
                    float heapY = 0.5f * (Stand(at.M41, at.M43) + LowestUnder(at.M41, at.M43, heapRadius * 0.9f));
                    heapInstances[heapMesh].Add(new ModelInstance(
                        Matrix.CreateScale(heapRadius) * Matrix.CreateRotationY(heapYaw) * Matrix.CreateTranslation(at.M41, heapY, at.M43),
                        new Vector4((float)footDice.NextDouble(), (float)(footDice.NextDouble() - 0.5) * 0.2f, 0f, 0f)));

                    int count = least + footDice.Next(3);
                    float bearing = (float)footDice.NextDouble() * MathHelper.TwoPi;
                    for (int k = 0; k < count; k++)
                    {
                        //Every die first, so a tuft refused below leaves the stream as it would have been
                        float a = bearing + MathHelper.TwoPi * k / count + (float)(footDice.NextDouble() - 0.5) * 0.9f;
                        float d = foot * (FOOT_TUFT_NEAR + (FOOT_TUFT_FAR - FOOT_TUFT_NEAR) * (float)footDice.NextDouble());
                        float x = at.M41 + MathF.Cos(a) * d, z = at.M43 + MathF.Sin(a) * d;
                        float s = 0.9f + 0.7f * (float)footDice.NextDouble();
                        float yaw = (float)footDice.NextDouble() * MathHelper.TwoPi;
                        int variant = footDice.Next(TUFT);
                        var custom = new Vector4((float)footDice.NextDouble(), (float)(footDice.NextDouble() - 0.5) * 0.24f, 0f, 0f);

                        //Not in a path's worn middle (#476's refusal, which holds for everything planted): a tree at a
                        //path's fringe stands where the plain allows, and its tufts reach two units further in
                        if (SavannaTrails.Trodden(x, z, bendBy, config) > TRAIL_REFUSE) continue;

                        //On the heap where it reaches, not under it
                        float ground = MathF.Max(terrainHeight(x, z), heapY + heapRadius * heaps[heapMesh].SurfaceAt(d / heapRadius) - 0.05f);
                        Matrix world = Matrix.CreateScale(s) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(x, ground, z);

                        //And not out of a rock (#1157): a trunk may stand against a kopje's stone, and a tuft round it would grow out of it
                        if (StoneClear(world, tuftBody[variant]) < 0f) continue;
                        tuftInstances[variant].Add(new ModelInstance(world, custom));
                    }
                }
            }
            for (int m = 0; m < treeInstances.Length; m++) FootTufts(treeInstances[m], trees[m].BaseRadius, FOOT_TUFTS_MIN, baobab: false);
            for (int m = 0; m < baobabInstances.Length; m++) FootTufts(baobabInstances[m], baobabs[m].BaseRadius, BAOBAB_FOOT_TUFTS_MIN, baobab: true);
            for (int m = 0; m < doumInstances.Length; m++) FootTufts(doumInstances[m], doums[m].BaseRadius, FOOT_TUFTS_MIN, baobab: false);

            //--- The treeline: its own band beyond the plain and its own occupancy, the masses first and the far acacias between
            //them. Its band starts inside the plain's outer edge, so a kopje or a lone boulder can stand where it lands (#1157): a
            //mass or a tree whose body would stand in one is pushed straight out from the arena, the band's way, until it clears
            //the stone. Its spacing among the masses is asked where it was rolled, so a pushed one moves no other.
            (float X, float Z) OutOfTheRocks(float x, float z, float scale, Func<float, float, Matrix> worldAt, Slab[] body)
            {
                if (!PlantVolumes.NearAStone(x, z, PlantVolumes.BodyReach(body) * scale, stones)) return (x, z);
                float from = MathF.Sqrt(x * x + z * z), ux = x / from, uz = z / from;
                for (int step = 1; step <= TREELINE_PUSH_STEPS && StoneClear(worldAt(x, z), body) < 0f; step++)
                {
                    x = ux * (from + step * TREELINE_PUSH);
                    z = uz * (from + step * TREELINE_PUSH);
                }
                return (x, z);
            }

            var farStanding = new List<ScatterSpacing.Footprint>();
            for (int i = 0; i < dr.TreelineCount; i++)
            {
                float s = 0.7f + 0.6f * (float)rng.NextDouble();
                float x = 0f, z = 0f, best = float.NegativeInfinity;
                for (int attempt = 0; attempt < ScatterSpacing.TRIES; attempt++)
                {
                    float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                    float r = dr.TreelineMinRadius + (float)rng.NextDouble() * (dr.TreelineMaxRadius - dr.TreelineMinRadius);
                    float cx = MathF.Cos(a) * r, cz = MathF.Sin(a) * r;
                    float clearance = ScatterSpacing.Clearance(cx, cz, dr.TreelineSize * s, farStanding);
                    if (clearance > best) { best = clearance; x = cx; z = cz; }
                    if (clearance >= 0f) break;
                }
                farStanding.Add(new ScatterSpacing.Footprint(x, z, dr.TreelineSize * s));

                //The dice in the order Plant rolled them, the mesh first
                int mass = rng.Next(TREELINE);
                float dryness = 0.5f * (float)rng.NextDouble(), jitter = Jitter();
                (float yaw, float leanDir) = Turn();
                float sink = dr.TreelineSize * s * TREELINE_SINK;
                (x, z) = OutOfTheRocks(x, z, s, (px, pz) => PlantWorld(px, pz, s, 0f, sink, 0f, yaw, leanDir), treelineBody[mass]);
                treelineInstances[mass].Add(Planted(PlantWorld(x, z, s, 0f, sink, 0f, yaw, leanDir), x, z, dryness, jitter));
            }
            for (int i = 0; i < dr.TreelineTreeCount; i++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                float r = dr.TreelineMinRadius + (float)rng.NextDouble() * (dr.TreelineMaxRadius - dr.TreelineMinRadius);
                float s = 1.3f + 0.5f * (float)rng.NextDouble();
                int tree = rng.Next(MATURE);
                float dryness = (float)rng.NextDouble(), jitter = Jitter();
                (float yaw, float leanDir) = Turn();
                (float x, float z) = OutOfTheRocks(MathF.Cos(a) * r, MathF.Sin(a) * r, s, (px, pz) => PlantWorld(px, pz, s, 0f, 0f, 0f, yaw, leanDir), trees[tree].Volume);
                treeInstances[tree].Add(Planted(PlantWorld(x, z, s, 0f, 0f, 0f, yaw, leanDir), x, z, dryness, jitter));
            }

            //--- The bank round the island (#608's reference pass): dry grass leaning on the stone along its top, and
            //pale rocks scattered at its foot and a little way out, as the references drew the savanna's
            var bankTufts = new List<(int Variant, int Index)>(BERM_TUFTS);
            for (int i = 0; i < BERM_TUFTS; i++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                float d = ArenaIsland.RADIUS + 0.2f + 1.4f * (float)rng.NextDouble();
                float s = 0.8f + 0.6f * (float)rng.NextDouble();
                int tuft = rng.Next(TUFT);
                tuftInstances[tuft].Add(Plant(MathF.Cos(a) * d, MathF.Sin(a) * d, s, 0.15f * (float)rng.NextDouble(), 0f, (float)rng.NextDouble(), Jitter()));
                bankTufts.Add((tuft, tuftInstances[tuft].Count - 1));
            }
            for (int i = 0; i < BERM_STONES; i++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                float d = ArenaIsland.RADIUS + 1.5f + 4f * (float)rng.NextDouble();
                float s = 0.05f + 0.1f * (float)rng.NextDouble();
                int stone = rng.Next(ROCK);
                float stoneLean = 0.2f * (float)rng.NextDouble();
                float stoneDry = 0.4f * (float)rng.NextDouble();
                ModelInstance laid = PlantResting(MathF.Cos(a) * d, MathF.Sin(a) * d, s, stoneLean, rocks[stone].Radius * ROCK_RIM_REACH, BERM_STONE_BURIAL * rocks[stone].Radius, stoneDry, Jitter());
                rockInstances[stone].Add(laid);
                stones.Add(new PlantVolumes.Stone(rocks[stone], laid.World));
            }

            //A tuft the bank's stones landed on steps along the bank out of the stone (#1157): the stones are rolled after the
            //grass, so the grass cannot be planted round them without moving every die after it, and a tuft out of a pebble is
            //the fault. BANK_TUFT_STEP at a time, either way round in turn, BANK_TUFT_STEPS each way at the most; one with no
            //clear ground that near is taken up, last first so the indices of the ones before it stand.
            for (int t = bankTufts.Count - 1; t >= 0; t--)
            {
                (int variant, int index) = bankTufts[t];
                ModelInstance tuft = tuftInstances[variant][index];
                if (StoneClear(tuft.World, tuftBody[variant]) >= 0f) continue;

                float d = new Vector2(tuft.World.M41, tuft.World.M43).Length(), a = MathF.Atan2(tuft.World.M43, tuft.World.M41);
                bool moved = false;
                for (int step = 1; step <= 2 * BANK_TUFT_STEPS && !moved; step++)
                {
                    float along = (step + 1) / 2 * BANK_TUFT_STEP * (step % 2 == 0 ? -1f : 1f);
                    Matrix world = tuft.World;
                    world.M41 = MathF.Cos(a + along / d) * d;
                    world.M43 = MathF.Sin(a + along / d) * d;
                    world.M42 = Stand(world.M41, world.M43);
                    if (StoneClear(world, tuftBody[variant]) < 0f) continue;
                    tuftInstances[variant][index] = new ModelInstance(world, tuft.Custom);
                    moved = true;
                }
                if (!moved) tuftInstances[variant].RemoveAt(index);
            }

            //--- The buckets, in draw order: a tree's canopy then its wood, then everything else by kind.
            var swaps = new List<ScatterSwap>();
            Vector3 canopy = ac.CanopyColor.ToVector3();
            Vector3 canopyDry = ac.CanopyDry.ToVector3();
            Vector3 trunk = ac.TrunkColor.ToVector3();
            Vector3 deadwood = ac.DeadwoodColor.ToVector3();
            Vector3 deadwoodDry = deadwood * 1.2f;
            for (int m = 0; m < trees.Count; m++)
            {
                if (treeInstances[m].Count == 0) continue;
                AcaciaMesh tree = trees[m];
                if (tree.Canopy != null)
                {
                    //The plate for the Low tier, the leaf sprays for every other (#610) — the same instances
                    buckets.Add(new ScatterBucket(device, tree.Canopy, treeInstances[m], canopy, canopyDry, dapple: 0.6f, bark: 0f,
                        detailOnly: false, lowOnly: true));
                    buckets.Add(new ScatterBucket(device, tree.Leaves, treeInstances[m], canopy, canopyDry, dapple: 0.35f, bark: 0f,
                        detailOnly: true, leaves: ACACIA_TUFTS));
                }
                //The wood: Low and Medium's tubes, and High and Ultra's grown fork (#758) — the same instances
                bool dead = tree.Kind == AcaciaKind.Dead;
                buckets.Add(new ScatterBucket(device, tree.Wood, treeInstances[m], dead ? deadwood : trunk, dead ? deadwoodDry : trunk * 1.15f,
                    dapple: 0f, bark: 0.6f, detailOnly: false, earthed: true, fineMeshes: false));
                buckets.Add(new ScatterBucket(device, tree.FineWood, treeInstances[m], dead ? deadwood : trunk, dead ? deadwoodDry : trunk * 1.15f,
                    dapple: 0f, bark: 0.6f, detailOnly: false, earthed: true, fineMeshes: true));
            }
            //The thorn bushes' instances: each dome mesh's, dealt out round the thorn meshes in turn (the dome's own lists are
            //whole, and Low, Medium and the Potato path draw them)
            var thornInstances = Lists(thorns.Length);
            for (int m = 0; m < BUSH; m++)
                for (int k = 0; k < bushInstances[m].Count; k++)
                    thornInstances[m * THORN_PER_DOME + k % THORN_PER_DOME].Add(bushInstances[m][k]);

            //The dome for Low and Medium (and the Potato path), the thorn bush for High and Ultra, off the same instances (#883, as an
            //acacia's two woods). The bushes' colours run the other way from the trees' (the dome's base is the dry one: a bush's
            //dryness leans it GREEN): a relabelling, since dryness is rolled evenly on 0 to 1 and the same shades come out either way, left
            //as it is so no pixel of the tiers that draw the dome moves. The thorn bush takes the trees' order, so dryness means
            //one thing across the plain
            Add(buckets, device, bushes, bushInstances, canopyDry, canopy, dapple: 0.5f, bark: 0f, detailOnly: false, fineMeshes: false);
            Vector3 bushLeaf = Greyed(canopy, THORN_LEAF_GREY), bushLeafDry = Greyed(canopyDry, THORN_LEAF_GREY);
            Vector3 bushWood = Greyed(trunk * THORN_WOOD_GAIN, THORN_WOOD_GREY);
            for (int m = 0; m < thorns.Length; m++)
            {
                if (thornInstances[m].Count == 0) continue;
                buckets.Add(new ScatterBucket(device, thorns[m].Wood, thornInstances[m], bushWood, bushWood * 1.2f, dapple: 0f, bark: THORN_BARK,
                    detailOnly: false, fineMeshes: true));
                buckets.Add(new ScatterBucket(device, thorns[m].Leaves, thornInstances[m], bushLeaf, bushLeafDry, dapple: 0.35f, bark: 0f,
                    detailOnly: false, leaves: ACACIA_TUFTS, fineMeshes: true));
            }
            Vector3 scrubColor = dr.ScrubColor.ToVector3();
            AddSwapped(buckets, swaps, device, scrub, scrubShapes, SCRUB_SHAPES, scrubInstances, scrubColor, scrubColor * new Vector3(1.5f, 1.25f, 0.9f),
                SCRUB_SWAP_RADIUS, SCRUB_FAR_DETAIL_SWAP_RADIUS, trunk * SHAPED_WOOD);
            Vector3 moundColor = dr.MoundColor.ToVector3();
            Add(buckets, device, mounds, moundInstances, moundColor, moundColor * new Vector3(1.15f, 1.2f, 1.3f), dapple: 0f, bark: 0.45f, detailOnly: false);

            //The heaps at the trees' feet (#670): the plain's own bare earth, mottled, and a detail the Low tier goes without
            Vector3 heapColor = config.GrassBare.ToVector3();
            Add(buckets, device, heaps, heapInstances, heapColor, heapColor * new Vector3(1.25f, 1.2f, 1.15f), dapple: 0.4f, bark: 0f, detailOnly: true);
            Vector3 rockColor = dr.RockColor.ToVector3();
            //The stone takes a little of the foliage's mottle: lichen, the patches every reference boulder wears.
            Add(buckets, device, rocks, rockInstances, rockColor, rockColor * new Vector3(1.1f, 1.05f, 0.95f), dapple: 0.35f, bark: 0f, detailOnly: false);
            Add(buckets, device, logs, logInstances, deadwood, deadwoodDry, dapple: 0f, bark: 0.6f, detailOnly: false);
            Vector3 baobabColor = dr.BaobabColor.ToVector3();
            for (int m = 0; m < BAOBAB; m++)
            {
                if (baobabInstances[m].Count == 0) continue;
                buckets.Add(new ScatterBucket(device, baobabs[m].Wood, baobabInstances[m], baobabColor, baobabColor * 1.08f, dapple: 0f, bark: 0.25f, detailOnly: false, earthed: true));
                //The tufts for the Low tier, the leaf sprays for every other (#610)
                buckets.Add(new ScatterBucket(device, baobabs[m].Foliage, baobabInstances[m], canopy, canopyDry, dapple: 0.5f, bark: 0f,
                    detailOnly: false, lowOnly: true));
                buckets.Add(new ScatterBucket(device, baobabs[m].Leaves, baobabInstances[m], canopy, canopyDry, dapple: 0.35f, bark: 0f,
                    detailOnly: true, leaves: 1f));
            }
            for (int m = 0; m < DOUM; m++)
            {
                if (doumInstances[m].Count == 0) continue;
                buckets.Add(new ScatterBucket(device, doums[m].Wood, doumInstances[m], trunk, trunk * 1.15f, dapple: 0f, bark: 0.6f, detailOnly: false, earthed: true));
                buckets.Add(new ScatterBucket(device, doums[m].Fronds, doumInstances[m], canopy * new Vector3(1.1f, 1.15f, 0.9f), canopyDry, dapple: 0.4f, bark: 0f, detailOnly: false));
            }
            Vector3 tuftColor = dr.TuftColor.ToVector3();
            Add(buckets, device, tufts, tuftInstances, tuftColor, tuftColor * new Vector3(0.6f, 0.8f, 0.6f), dapple: 0.8f, bark: 0f, detailOnly: true);
            Vector3 treelineColor = dr.TreelineColor.ToVector3();
            AddSwapped(buckets, swaps, device, treeline, treelineShapes, TREELINE_SHAPES, treelineInstances, treelineColor, treelineColor * 1.6f,
                TREELINE_SWAP_RADIUS, TREELINE_FAR_DETAIL_SWAP_RADIUS, trunk * SHAPED_WOOD, dapple: 0.4f);
            Swaps = swaps.ToArray();

            //The bank the island sits in (#608): dry grass over packed earth, one instance where it was built
            var bermAt = new List<ModelInstance> { new(Matrix.Identity, new Vector4(0.3f, 0f, 0f, 0f)) };
            IProceduralMesh bermEarth = Own(IslandBerm.Build(device, terrainHeight, seed, 0, IslandBerm.EARTH_TO));
            IProceduralMesh bermTurf = Own(IslandBerm.Build(device, terrainHeight, seed, IslandBerm.EARTH_TO, IslandBerm.RINGS - 1));
            buckets.Add(new ScatterBucket(device, bermEarth, bermAt, config.GrassBare.ToVector3(), config.GrassBare.ToVector3() * 1.2f,
                dapple: 0.6f, bark: 0f, detailOnly: false));
            buckets.Add(new ScatterBucket(device, bermTurf, bermAt, config.GrassDry.ToVector3(), config.GrassDry.ToVector3() * 1.1f,
                dapple: 0.6f, bark: 0f, detailOnly: false));

            Buckets = buckets.ToArray();

            for (int m = 0; m < trees.Count; m++) Bodies[trees[m].Wood] = ("acacia", trees[m].Volume);
            for (int m = 0; m < BUSH; m++) Bodies[bushes[m]] = ("bush", bushVolume[m]);
            for (int m = 0; m < SCRUB; m++) Bodies[scrub[m]] = ("scrub", scrubVolume[m]);
            for (int m = 0; m < MOUND; m++) Bodies[mounds[m]] = ("mound", moundVolume[m]);
            for (int m = 0; m < BAOBAB; m++) Bodies[baobabs[m].Wood] = ("baobab", baobabs[m].Volume);
            for (int m = 0; m < DOUM; m++) Bodies[doums[m].Wood] = ("doum", doums[m].Volume);
            for (int m = 0; m < LOG; m++) Bodies[logs[m]] = ("log", logBody[m]);
            for (int m = 0; m < TUFT; m++) Bodies[tufts[m]] = ("tuft", tuftBody[m]);
            for (int m = 0; m < TREELINE; m++) Bodies[treeline[m]] = ("treeline", treelineBody[m]);

            //The trees as their outlines, and every other mesh as Solids holds it
            var outlines = new List<PlantOutline>();
            var treeMeshes = new HashSet<IProceduralMesh>(ReferenceEqualityComparer.Instance);
            for (int m = 0; m < trees.Count; m++)
            {
                foreach (ModelInstance instance in treeInstances[m]) outlines.Add(new PlantOutline(trees[m].Profile, instance.World));
                treeMeshes.UnionWith(new[] { trees[m].Wood, trees[m].FineWood, trees[m].Canopy, trees[m].Leaves });
            }
            for (int m = 0; m < BAOBAB; m++)
            {
                foreach (ModelInstance instance in baobabInstances[m]) outlines.Add(new PlantOutline(baobabs[m].Profile, instance.World));
                treeMeshes.UnionWith(new[] { baobabs[m].Wood, baobabs[m].Foliage, baobabs[m].Leaves });
            }
            for (int m = 0; m < DOUM; m++)
            {
                foreach (ModelInstance instance in doumInstances[m]) outlines.Add(new PlantOutline(doums[m].Profile, instance.World));
                treeMeshes.UnionWith(new[] { doums[m].Wood, doums[m].Fronds });
            }
            TreeOutlines = outlines;

            var solids = new List<PlantFigure>();
            var besideTrees = new List<PlantFigure>();
            foreach (ScatterBucket bucket in Buckets)
            {
                //A shaped scrub or treeline mass (#1195) stands inside its dome's sphere (SavannaShapedScrubTests), which is here
                //already: a lens kept out of the one is out of the other, and the chapter intro's flights are the ones they were
                if (bucket.Swap != null && bucket.FineMeshes == true) continue;
                foreach (ModelInstance instance in bucket.Placed)
                {
                    PlantFigure solid = PlantFigure.Of(bucket.Mesh.BoundingSphere, instance.World, 0f);
                    solids.Add(solid);
                    if (!treeMeshes.Contains(bucket.Mesh)) besideTrees.Add(solid);
                }
            }
            Solids = solids;
            SolidsBesideTrees = besideTrees;
        }

        private static void Clear(List<ModelInstance>[] lists)
        {
            for (int i = 0; i < lists.Length; i++) lists[i].Clear();
        }

        private static List<ModelInstance>[] Lists(int count)
        {
            var lists = new List<ModelInstance>[count];
            for (int i = 0; i < count; i++) lists[i] = new List<ModelInstance>();
            return lists;
        }

        private static void Add<T>(List<ScatterBucket> buckets, GraphicsDevice device, T[] meshes, List<ModelInstance>[] instances,
            Vector3 diffuse, Vector3 diffuseDry, float dapple, float bark, bool detailOnly, bool? fineMeshes = null) where T : IProceduralMesh
        {
            for (int m = 0; m < meshes.Length; m++)
            {
                if (instances[m].Count == 0) continue;
                buckets.Add(new ScatterBucket(device, meshes[m], instances[m], diffuse, diffuseDry, dapple, bark, detailOnly, fineMeshes: fineMeshes));
            }
        }

        //The shaped scrub's and treeline's wood (#1195): the trees' trunk, darkened, a thicket's stems seen in its own shade. And their
        //leaf against the dome's colours: the cards are lit through and on both sides (Acacia.fx), and at the dome's own colours the
        //mass photographed about 16 % lighter in sRGB than the dome it replaced (the treeline's median foliage pixel 94
        //against 81 at the chapter intro's baobab shot), where the references' thickets are darker than the field
        private const float SHAPED_WOOD = 0.55f, SHAPED_LEAF = 0.72f;

        /// <summary>
        /// The domes of a kind drawn as they always were, each now one side of a <see cref="ScatterSwap"/> (#1195), and after them
        /// the <paramref name="perDome"/> shrubs each dome's instances are dealt round in turn (instance i of dome m wears shape
        /// <c>m * perDome + i % perDome</c>), their wood and their leaf on the swap's near side: the dome's bucket is the one it
        /// was, in the same place in the list, so Low, Medium and the Potato path draw what they drew. The leaf takes the dome's
        /// colours (<see cref="SHAPED_LEAF"/> of them), a broad leaf (<see cref="BROAD_LEAVES"/>) with no mottle of its own, and casts;
        /// the stems do not (too thin to cast anything the leaf over them does not, the meadow's rule).
        /// </summary>
        private static void AddSwapped(List<ScatterBucket> buckets, List<ScatterSwap> swaps, GraphicsDevice device, FoliageMesh[] domes,
            MeadowShrubMesh[] shapes, int perDome, List<ModelInstance>[] instances, Vector3 diffuse, Vector3 diffuseDry, float radius,
            float farDetailRadius, Vector3 wood, float dapple = 0.5f)
        {
            for (int m = 0; m < domes.Length; m++)
            {
                if (instances[m].Count == 0) continue;
                BoundingSphere local = domes[m].BoundingSphere;
                for (int k = 0; k < perDome; k++)
                    local = BoundingSphere.CreateMerged(local, shapes[m * perDome + k].Wood.BoundingSphere);
                var swap = new ScatterSwap(device, instances[m], perDome, local, radius, farDetailRadius);
                swaps.Add(swap);

                buckets.Add(new ScatterBucket(device, domes[m], instances[m], diffuse, diffuseDry, dapple, bark: 0f, detailOnly: false, swap: swap));
                for (int k = 0; k < perDome; k++)
                {
                    MeadowShrubMesh shape = shapes[m * perDome + k];
                    List<ModelInstance> dealt = ScatterSwap.Dealt(instances[m], perDome, k);
                    buckets.Add(new ScatterBucket(device, shape.Wood, dealt, wood, wood * 1.15f, dapple: 0f, bark: 0.35f, detailOnly: false,
                        castsShadow: false, fineMeshes: true, swap: swap, swapShape: k));
                    buckets.Add(new ScatterBucket(device, shape.Leaves, dealt, diffuse * SHAPED_LEAF, diffuseDry * SHAPED_LEAF, dapple: 0f, bark: 0f,
                        detailOnly: false, leaves: BROAD_LEAVES, fineMeshes: true, swap: swap, swapShape: k));
                }
            }
        }

        /// <summary>A linear colour taken <paramref name="amount"/> of the way to the grey of its own luminance.</summary>
        private static Vector3 Greyed(Vector3 colour, float amount)
        {
            float luminance = 0.2126f * colour.X + 0.7152f * colour.Y + 0.0722f * colour.Z;
            return Vector3.Lerp(colour, new Vector3(luminance), amount);
        }

        private T Own<T>(T mesh) where T : IDisposable
        {
            _meshes.Add(mesh);
            return mesh;
        }

        public void Dispose()
        {
            if (Buckets != null) foreach (ScatterBucket bucket in Buckets) bucket.Dispose();
            Buckets = null;
            foreach (ScatterSwap swap in Swaps) swap.Dispose();
            Swaps = Array.Empty<ScatterSwap>();
            foreach (IDisposable mesh in _meshes) mesh.Dispose();
            _meshes.Clear();
        }
    }
}
