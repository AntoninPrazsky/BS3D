using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The dark outline under the result page's type stands round the letters (#1443, the owner's ruling of 2026-12-29:
    /// "an outline round the letters"). FontStashSharp's stroked glyph is a bitmap the stroke's width larger on every side,
    /// hung by the plain glyph's corner, so a backing drawn where the type is stands that width right of it and under it: a
    /// drop shadow with the letters' left and upper edges bare. Read off the source, as <see cref="MenuFrontSlabTests"/>
    /// reads the menu's shadow (the Game is net10.0-windows and not compiled here).
    /// </summary>
    public class ResultOutlineTests
    {
        [Fact]
        public void The_stroked_backing_is_moved_back_by_its_width()
        {
            string page = Repository.Code("Game", "Screens", "ResultPage.cs");

            //The page asks for the stroke, with no displacement of its own: one would move the outline off the letters again
            Assert.Matches(@"ShadowStyle\(\) => new\(FontSystemEffect\.Stroked, Scaled\(SHADOW_STROKE\), Point\.Zero, TEXT_SHADOW\);", page);

            //And the backing takes back what the library adds, for the stroke as for the blur
            string backing = Repository.Body(Repository.Code("Game", "Screens", "TextBacking.cs"), "internal void Draw(");
            Assert.Matches(@"if \(_style\.Effect != FontSystemEffect\.None\) at -= new Vector2\(_style\.Amount\);\s*context\.DrawRichText\(_layout, at,", backing);
        }
    }
}
