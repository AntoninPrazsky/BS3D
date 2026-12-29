using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// One instanced draw of a scene's planting, which <see cref="PlantPass"/> draws: a mesh, a static buffer of its
    /// instances, and the per-draw material <c>Acacia.fx</c> shades them with. Built for the savanna's scatter, and since
    /// then what every scene that plants through <c>Acacia.fx</c> is made of. The instances are uploaded <b>once</b>, at
    /// build — a planting never moves, so the one shared dynamic buffer the acacias used to re-upload on every draw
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
        /// the most draws for the least silhouette and the first thing the Low tier can spare, and the outback's gibber (#1439).</summary>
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
        /// for High and Ultra, <see cref="VolcanoPlanting.BlockMesh(GraphicsDevice, Random)"/> and <see cref="RockMesh"/> for Low and Medium.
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
}
