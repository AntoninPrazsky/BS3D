using Microsoft.Xna.Framework;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// A soft ellipse of one display colour laid over the mapped frame (#1376): the Game's veil behind its 3D title, which
    /// the resolve mixes in before the display-referred layer goes over it (<see cref="PostProcessPipeline.TitleVeil"/>).
    /// Its weight at a point is <see cref="Strength"/> times exp(-d²), d being the point's distance from
    /// <see cref="Centre"/> measured in <see cref="Radius"/> on each axis, so it has no edge and falls to a third at one
    /// radius. The default, a zero strength, is no veil.
    /// </summary>
    /// <param name="Centre">Its middle in the frame's uv: 0..1 across, 0..1 down.</param>
    /// <param name="Radius">Where it has fallen to 1/e, in uv on each axis.</param>
    /// <param name="Colour">Its colour as the picture, sRGB.</param>
    /// <param name="Strength">The share of the frame it replaces at its middle, 0..1.</param>
    public readonly record struct ScreenVeil(Vector2 Centre, Vector2 Radius, Vector3 Colour, float Strength);
}
