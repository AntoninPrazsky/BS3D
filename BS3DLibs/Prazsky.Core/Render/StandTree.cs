using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// A tree of a far stand as <c>StandTree.fxh</c> takes it: the planted wood's variant it stands for, in its own proportions
    /// (#1282, the forest's since #1223). Its foot and its trunk's height; its crown's height and radius, its leaves' tint and the
    /// share its planted tree has arrived by (0 in the stands' own buffers); its yaw's sine and cosine and how far it leans over a
    /// unit of height.
    /// </summary>
    internal readonly struct StandTree : IVertexType
    {
        public readonly Vector4 Place;
        public readonly Vector4 Shape;
        public readonly Vector4 Stance;

        private StandTree(Vector4 place, Vector4 shape, Vector4 stance)
        {
            Place = place;
            Shape = shape;
            Stance = stance;
        }

        //The world's x axis says how it is turned and its y axis how it leans, a few hundredths of a radian
        private StandTree(Matrix world, float trunk, float crownHeight, float crownRadius, float tint)
        {
            float scale = new Vector3(world.M11, world.M12, world.M13).Length();
            Place = new Vector4(world.M41, world.M42, world.M43, trunk * scale);
            Shape = new Vector4(crownHeight * scale, crownRadius * scale, tint, 0f);
            Vector2 turned = Vector2.Normalize(new Vector2(world.M11, world.M13));
            Stance = new Vector4(turned.Y, turned.X, world.M21 / world.M22, world.M23 / world.M22);
        }

        /// <summary>The far tree of a spruce of <paramref name="variant"/> standing by <paramref name="world"/>.</summary>
        public static StandTree Spruce(int variant, Matrix world, ForestTreeConfig trees)
        {
            ForestScatterRenderer.SpruceVariant spruce = ForestScatterRenderer.CONIFER_VARIANTS[variant];
            float trunk = trees.ConiferTrunkHeight * spruce.Height * (spruce.Stand ? trees.ConiferStandTrunk : 1f);
            return new StandTree(world, trunk, trees.ConiferCrownHeight * spruce.Height, trees.ConiferCrownRadius * spruce.Width,
                ForestScatterRenderer.ConiferTint(variant));
        }

        /// <summary>The far tree of a broadleaf of <paramref name="variant"/> standing by <paramref name="world"/>.</summary>
        public static StandTree Broadleaf(int variant, Matrix world, ForestTreeConfig trees)
        {
            (_, float trunk, float radius, float height) = ForestScatterRenderer.BroadleafFigures(trees, ForestScatterRenderer.BROADLEAF_SHAPES[variant]);
            return new StandTree(world, trunk, height, radius, ForestScatterRenderer.BroadleafLightness(variant));
        }

        /// <summary>A far tree of no planted variant, in the proportions it is given: the jungle's and the palms of the lagoon's far
        /// shore (<see cref="TropicalFarStand"/>).</summary>
        public static StandTree Of(Matrix world, float trunk, float crownHeight, float crownRadius, float tint) => new(world, trunk, crownHeight, crownRadius, tint);

        /// <summary>The same tree giving way to its planted one, which has arrived by <paramref name="share"/>.</summary>
        public StandTree Going(float share) => new(Place, new Vector4(Shape.X, Shape.Y, Shape.Z, share), Stance);

        /// <summary>The same tree a share lighter or darker.</summary>
        public StandTree Tinted(float by) => new(Place, new Vector4(Shape.X, Shape.Y, Shape.Z * by, Shape.W), Stance);

        public static readonly VertexDeclaration Declaration = new(
            new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1),
            new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2),
            new VertexElement(32, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 3));

        VertexDeclaration IVertexType.VertexDeclaration => Declaration;
    }

    /// <summary>
    /// A vertex of a far tree's mesh (<see cref="StandSpruceMesh"/>, <see cref="StandBroadleafMesh"/>): where it stands on a tree of
    /// the planted wood's authored proportions, in crown radii (the shader reads x and z of it; y is there for whatever reads a mesh
    /// by its positions, <c>Tools/WindingCheck</c>), its normal, and its material: x what it is made of (<see cref="BARK"/>, or from
    /// 0, leaves, to 1, what lies on them: snow in the aurora, the light young growth in the forest), y how much light gets to it
    /// through the crown, z the share of the crown's height it belongs to (0 its foot, 1 its tip; below 0 of the trunk's under it,
    /// -1 the ground), w how far above that it stands, in crown radii.
    /// </summary>
    internal readonly struct StandTreeVertex : IVertexType
    {
        /// <summary>The material of the trunk, below every share of what lies on the leaves.</summary>
        public const float BARK = -1f;

        public readonly Vector3 Position;
        public readonly Vector3 Normal;
        public readonly Vector4 Material;

        public StandTreeVertex(Vector3 position, Vector3 normal, Vector4 material)
        {
            Position = position;
            Normal = normal;
            Material = material;
        }

        public static readonly VertexDeclaration Declaration = new(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            new VertexElement(24, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0));

        VertexDeclaration IVertexType.VertexDeclaration => Declaration;
    }
}
