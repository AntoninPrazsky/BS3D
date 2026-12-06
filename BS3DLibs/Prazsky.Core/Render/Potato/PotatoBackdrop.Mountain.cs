using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    //The mountains on the Potato path (#1315): the factory For calls (Mountain) and what only it uses.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        //The mountains' own: finer than the other reliefs, for ridges that read as ridges and not as teeth (#1044); one
        //blended grid, where the 96-cell one was two
        private const int MOUNTAIN_CELLS = 160;

        //The half-widths of the snow's edges on the mountains (#1044): in the normal's height and in world units. Narrow, for
        //the desktop's sharp edge; wide enough that the blend is soft across a cell rather than a triangle's step
        private const float SNOW_EDGE_SLOPE = 0.05f, SNOW_EDGE_HEIGHT = 8f;

        //Where the pixel crosses from rock to snow in the interpolated share: a pixel sharp, as Mountain.fx's edge is
        private static readonly Vector2 SNOW_EDGE = new(0.42f, 0.58f);

        private static PotatoBackdrop Mountain(GraphicsDevice graphicsDevice, Effect potatoEffect, float holeRadius)
        {
            var config = new MountainSceneConfig();
            float Height(float x, float z) => TerrainMirror.Mountain(x, z, config);

            //Mountain.fx's rule at the middle of each of its bands, as the triangles had it: snow where the face is gentler
            //than the middle of RockSlope..SnowSlope and either above the middle of the snowline, on the clearing's floor
            //(#504: the basin is snow), or gentle enough by LowlandSnowSlope to hold it anywhere (#959: the valley floors).
            //Each edge is a narrow smoothstep taken at every vertex, and PotatoVertexLitBlend's pixel crosses from rock to
            //snow where the interpolated share does: the desktop's edge is sharp, near-black rock against bright snow
            //(#504). A triangle's choice made the slopes dark teeth with hard edges; the band's full width, blended at the
            //vertex, turned every slope a beige half-snow
            float slope = (config.RockSlope + config.SnowSlope) * 0.5f;
            float lowlandSlope = slope + config.LowlandSnowSlope;
            float snowline = (config.SnowlineLow + config.SnowlineHigh) * 0.5f;
            float floor = config.ClearingRadius + config.ClearingTransition * 0.3f;
            float Snow(Vector3 position, Vector3 normal)
            {
                float gentle = ShaderMath.SmoothStep(slope - SNOW_EDGE_SLOPE, slope + SNOW_EDGE_SLOPE, normal.Y);
                float high = ShaderMath.SmoothStep(snowline - SNOW_EDGE_HEIGHT, snowline + SNOW_EDGE_HEIGHT, position.Y);
                float basin = 1f - ShaderMath.SmoothStep(floor - SNOW_EDGE_HEIGHT, floor + SNOW_EDGE_HEIGHT, MathF.Sqrt(position.X * position.X + position.Z * position.Z));
                float lowland = ShaderMath.SmoothStep(lowlandSlope - SNOW_EDGE_SLOPE, lowlandSlope + SNOW_EDGE_SLOPE, normal.Y);
                return gentle * MathF.Max(MathF.Max(high, basin), lowland);
            }

            var backdrop = new PotatoBackdrop(graphicsDevice);
            Vector3 rock = Vector3.Lerp(config.RockColor.ToVector3(), config.RockColorLight.ToVector3(), 0.5f);
            backdrop.AddBlendedGround(graphicsDevice, potatoEffect,
                new PotatoTerrainMesh(graphicsDevice, MOUNTAIN_CELLS, MOUNTAIN_EXTENT, holeRadius, Height, blend: Snow), rock, config.SnowColor.ToVector3(),
                SNOW_EDGE);

            return backdrop;
        }
    }
}
