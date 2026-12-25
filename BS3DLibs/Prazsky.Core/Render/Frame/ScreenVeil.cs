using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// A soft shape of one display colour laid over the mapped frame (#1376): the Game's veil behind its 3D title, which
    /// the resolve mixes in before the display-referred layer goes over it (<see cref="PostProcessPipeline.TitleVeil"/>).
    /// Its weight at a point is <see cref="Strength"/> times the <see cref="Shape"/> stretched over the rectangle
    /// <see cref="Radius"/> either way of <see cref="Centre"/> (#1433). The default, a zero strength, is no veil.
    /// </summary>
    /// <param name="Centre">Its middle in the frame's uv: 0..1 across, 0..1 down.</param>
    /// <param name="Radius">Half of the rectangle the shape is stretched over, in uv on each axis.</param>
    /// <param name="Colour">Its colour as the picture, sRGB.</param>
    /// <param name="Strength">The share of the frame it replaces where the shape is 1, 0..1.</param>
    /// <param name="Shape">What it weighs where: 0..1 in the red channel as its square root, which the shader squares, so
    /// that 8 bits do not step visibly where the veil is faint over black. Zero along its whole edge, which is
    /// what the frame outside the rectangle reads. The caller's to dispose.</param>
    public readonly record struct ScreenVeil(Vector2 Centre, Vector2 Radius, Vector3 Colour, float Strength, Texture2D Shape);
}
