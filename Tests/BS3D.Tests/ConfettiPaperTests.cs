using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The cut and the number of the game's two confetti (#1401, #1404), as the owner judged them on 2026-12-23: strips and not
    /// squares, smaller than they were, fewer in the big top and as many as ever at the campaign's end.
    /// </summary>
    public class ConfettiPaperTests
    {
        public static TheoryData<string, float, float> Pieces() => new()
        {
            //Whose it is, and its piece's half-extents
            { "the big top's", CircusShowParticles.PieceHalfSize.X, CircusShowParticles.PieceHalfSize.Y },
            { "the campaign's", Confetti.PieceHalfSize.X, Confetti.PieceHalfSize.Y },
        };

        /// <summary>Stage confetti is about two by five: much squarer and a half-turned piece is a square again, much thinner and it is a thread.</summary>
        [Theory]
        [MemberData(nameof(Pieces))]
        public void APieceIsAStrip(string whose, float halfLength, float halfWidth) =>
            Assert.True(halfLength / halfWidth is >= 2.5f and <= 4f, $"{whose} piece is {halfLength / halfWidth:F2} times longer than wide");

        [Fact]
        public void APieceIsSmallerThanTheOnesTheOwnerSentBack()
        {
            //Their middling lengths, 0.61 and 0.36 (0.58 and 0.34 by the mean of the sizes they were dealt)
            float middling = ConfettiPaper.Scale(0.5f);
            Assert.Equal(1f, middling, 3);
            Assert.InRange(2f * CircusShowParticles.PieceHalfSize.X * middling, 0.2f, 0.75f * 0.61f);
            Assert.InRange(2f * Confetti.PieceHalfSize.X * middling, 0.2f, 0.75f * 0.36f);
        }

        [Fact]
        public void TheBigTopsAreFewerAndTheCampaignsAsManyAsEver()
        {
            Assert.InRange(CircusShowParticles.PIECES, 1000, 2600 * 3 / 4);

            //A finished chapter's in the proportion they had, 5000 to 2600
            Assert.InRange(CircusShowParticles.GRAND_PIECES / (float)CircusShowParticles.PIECES, 1.85f, 2f);

            Assert.Equal(9000 * 4, Confetti.BuildVertices().Length);
        }

        /// <summary>Every piece of both is dealt a whole quad, a unit axis to turn about and a size of the paper's own spread.</summary>
        [Fact]
        public void EveryPieceIsTheWholeStrip()
        {
            Check(Confetti.BuildVertices().Select(v => (v.Corner, v.Axis)).ToArray());
            Check(CircusShowParticles.BuildConfetti(new CircusSceneConfig()).Select(v => (v.Corner, v.Axis)).ToArray());

            static void Check((Vector4 Corner, Vector4 Axis)[] vertices)
            {
                for (int i = 0; i < vertices.Length; i += 4)
                {
                    float x = 0f, y = 0f;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        (Vector4 at, Vector4 axis) = vertices[i + corner];
                        Assert.Equal(1f, MathF.Abs(at.X));
                        Assert.Equal(1f, MathF.Abs(at.Y));
                        Assert.InRange(at.Z, ConfettiPaper.Scale(0f), ConfettiPaper.Scale(1f));
                        Assert.Equal(1f, new Vector3(axis.X, axis.Y, axis.Z).Length(), 3);
                        x += at.X;
                        y += at.Y;
                    }

                    Assert.Equal((0f, 0f), (x, y));
                }
            }
        }

        /// <summary>
        /// The length lies along the axis the piece turns about, in all three shaders that draw one: across it, a strip would flip
        /// end over end and its length, not its width, would open and close.
        /// </summary>
        [Theory]
        [InlineData("BS3DLibs/Prazsky.Shaders/Content/Shaders/CircusShow.fx", "half2")]
        [InlineData("BS3DLibs/Prazsky.Shaders/Content/Shaders/Confetti.fx", "halfSize")]
        [InlineData("GamePi/Shaders/Confetti.fx", "halfSize")]
        public void AStripTurnsAboutItsLongSide(string shader, string half)
        {
            string code = File.ReadAllText(Repository.Find(shader.Split('/')));
            Assert.Contains($"center + axis * (input.Corner.x * {half}.x) + inPlane * (input.Corner.y * {half}.y)", code);
        }
    }
}
