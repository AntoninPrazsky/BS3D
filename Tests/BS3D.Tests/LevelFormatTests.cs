using MapEditor;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The map and level formats: every shipped level survives a save and a reload unchanged, a ball of a
    /// colour or kind this build does not have is refused (#571), and a legacy map with no field size keeps its
    /// level parity when it is padded (CLAUDE.md, "The ball grid").
    /// </summary>
    public class LevelFormatTests
    {
        public static IEnumerable<object[]> Levels() => Shipped.LevelFileNames();

        [Theory]
        [MemberData(nameof(Levels))]
        public void ShippedLevelSurvivesSaveAndLoad(string file)
        {
            using TempDirectory temp = new();

            Level original = Level.Load(Shipped.Level(file));
            string copy = temp.File(file);
            original.Save(copy);
            Level reloaded = Level.Load(copy);

            Assert.Equal(original.Format, reloaded.Format);
            Assert.Equal(original.Version, reloaded.Version);
            Assert.Equal(original.Name, reloaded.Name);
            Assert.Equal(original.Author, reloaded.Author);
            Assert.Equal(original.SkyDome, reloaded.SkyDome);
            Assert.Equal(original.Scene, reloaded.Scene);
            Assert.Equal(original.Music, reloaded.Music);
            Assert.Equal(original.Balls, reloaded.Balls);
            Assert.Equal(original.Weather, reloaded.Weather);
            Assert.Equal((original.Softness?.Frequency, original.Softness?.Damping),
                (reloaded.Softness?.Frequency, reloaded.Softness?.Damping));

            AssertSameMap(original.Map, reloaded.Map);

            //And the reloaded map is one the game can build: the same field, the same balls in the same cells
            BallsMap a = new(original.Map), b = new(reloaded.Map);
            Assert.Equal((a.StageSizeX, a.StageSizeZ, a.Levels), (b.StageSizeX, b.StageSizeZ, b.Levels));
            Assert.Equal(a.GetBallsCount(), b.GetBallsCount());
            Assert.True(a.GetBallsCount() > 0, $"{file} carries no balls");
        }

        /// <summary>
        /// Levels and the set are committed files and the repository is LF, so their writers state the line ending
        /// themselves (#1417). <b>Only a run on Windows can fail this:</b> elsewhere the platform's own ending, what an
        /// unstated one gives, is LF already (CI runs the tests on both).
        /// </summary>
        [Fact]
        public void SavedLevelAndSetCarryNoCarriageReturn()
        {
            using TempDirectory temp = new();
            string level = temp.File("level.json"), set = temp.File("set.json");

            Level.Load(Shipped.Level("One.json")).Save(level);
            LevelSet.Load(Shipped.Level("Levels.json")).Save(set);

            foreach (string path in new[] { level, set })
            {
                string text = File.ReadAllText(path);
                Assert.Contains("\n", text); //indented, or there would be no line ending to get wrong
                Assert.DoesNotContain("\r", text);
            }
        }

        /// <summary>
        /// A level an older build's editor saved with CRLF (#1417) still loads, and is the same level to the online
        /// boards: <see cref="LevelIdentity"/> drops every CR before it hashes.
        /// </summary>
        [Fact]
        public void LevelWithCarriageReturnsLoadsAndKeepsItsIdentity()
        {
            using TempDirectory temp = new();
            string lf = temp.File("lf.json"), crlf = temp.File("crlf.json");

            Level.Load(Shipped.Level("One.json")).Save(lf);
            File.WriteAllText(crlf, File.ReadAllText(lf).Replace("\n", "\r\n"));

            AssertSameMap(Level.Load(lf).Map, Level.Load(crlf).Map);

            LevelSetEntry entry = new() { File = "One.json" };
            Assert.Equal(LevelIdentity.Of(entry, File.ReadAllBytes(lf)), LevelIdentity.Of(entry, File.ReadAllBytes(crlf)));
        }

        /// <summary>
        /// The map editor's save (#1418): a shipped level opened and saved unedited, here under another file name, is the
        /// file it was. Anything that differs, a renamed level or an array written wider, is a new board to the online
        /// scores, since <see cref="LevelIdentity"/> is taken over the file's bytes.
        /// </summary>
        [Theory]
        [MemberData(nameof(Levels))]
        public void EditorResaveOfShippedLevelKeepsNameBytesAndIdentity(string file)
        {
            using TempDirectory temp = new();
            string source = Shipped.Level(file);
            string copy = temp.File("saved-under-another-name.json");

            Level loaded = Level.Load(source);
            EditorSave(loaded, new BallsMap(loaded.Map), copy);

            Assert.Equal(loaded.Name, Level.Load(copy).Name);
            //Less every CR, as the identity reads them: an old checkout holds these files CRLF
            Assert.Equal(File.ReadAllText(source).Replace("\r", ""), File.ReadAllText(copy));

            LevelSetEntry entry = new() { File = file };
            Assert.Equal(LevelIdentity.Of(entry, File.ReadAllBytes(source)), LevelIdentity.Of(entry, File.ReadAllBytes(copy)));
        }

        /// <summary>
        /// The array is written as the file had it only as far as it holds every ball: one placed below the layout (the
        /// field's empty bottom levels, at either parity) is saved where it was put.
        /// </summary>
        [Fact]
        public void EditorSaveKeepsABallPlacedBelowTheLayout()
        {
            Level loaded = Level.Load(Shipped.Level("One.json"));
            int layoutBottom = loaded.Map.Levels - loaded.Map.Balls.GetLength(2);
            Assert.True(layoutBottom >= 2, "One.json leaves at least two levels of the field below its layout");

            for (int level = 0; level < layoutBottom; level++)
            {
                using TempDirectory temp = new();
                string copy = temp.File("copy.json");

                BallsMap edited = new(loaded.Map);
                edited.PutBallAt(1, 2, (byte)level, BallType.Type3);
                EditorSave(loaded, edited, copy);

                AssertSameBalls(edited, new BallsMap(Level.Load(copy).Map));
            }
        }

        /// <summary>
        /// A ball in any cell of the field is saved where it was put, whatever way the file states its field: not at all (a
        /// legacy layout), with an odd gap under the array (the loader evens it) or wider than the array.
        /// </summary>
        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(2, 2, 7)]
        [InlineData(4, 3, 6)]
        public void EditorSaveKeepsABallPlacedAnywhereInTheField(byte sizeX, byte sizeZ, byte levels)
        {
            using TempDirectory temp = new();
            string copy = temp.File("copy.json");

            BallPositionType[,,] layout = new BallPositionType[2, 2, 2];
            layout[0, 1, 1] = new BallPositionType { Type = BallType.Type1 };
            Level loaded = new()
            {
                Map = new BallPositionTypes { StageSizeX = sizeX, StageSizeZ = sizeZ, Levels = levels, Balls = layout },
            };

            BallsMap field = new(loaded.Map);
            for (byte x = 0; x < field.StageSizeX; x++)
                for (byte z = 0; z < field.StageSizeZ; z++)
                    for (byte level = 0; level < field.Levels; level++)
                    {
                        BallsMap edited = new(loaded.Map);
                        edited.PutBallAt(x, z, level, BallType.Type3);
                        EditorSave(loaded, edited, copy);

                        AssertSameBalls(edited, new BallsMap(Level.Load(copy).Map));
                    }
        }

        /// <summary>An edit inside the layout leaves the array's dimensions as the file had them.</summary>
        [Fact]
        public void EditorSaveOfAnEditedLevelKeepsTheArraysShape()
        {
            Level loaded = Level.Load(Shipped.Level("One.json"));
            BallsMap edited = new(loaded.Map);
            XZLevel top = TopBall(edited);
            edited.RemoveBallAt((byte)top.X, (byte)top.Z, (byte)top.Level);

            using TempDirectory temp = new();
            string copy = temp.File("copy.json");
            EditorSave(loaded, edited, copy);
            Level saved = Level.Load(copy);

            Assert.Equal((loaded.Map.Balls.GetLength(0), loaded.Map.Balls.GetLength(1), loaded.Map.Balls.GetLength(2)),
                (saved.Map.Balls.GetLength(0), saved.Map.Balls.GetLength(1), saved.Map.Balls.GetLength(2)));
            AssertSameBalls(edited, new BallsMap(saved.Map));
        }

        /// <summary>
        /// A level that never had a name, a new map's or a plain map's (nothing loaded) and a level file's with none, is
        /// named after the file it is saved to.
        /// </summary>
        [Fact]
        public void EditorSaveNamesANamelessLevelAfterItsFile()
        {
            using TempDirectory temp = new();
            string fresh = temp.File("Fresh.json"), nameless = temp.File("nameless.json"), copy = temp.File("Renamed.json");

            BallsMap map = new(2, 2, 4);
            map.PutBallAt(0, 0, 3);
            EditorSave(null, map, fresh);
            Assert.Equal("Fresh", Level.Load(fresh).Name);

            File.WriteAllText(nameless, LevelJson(type: 1));
            Level loaded = Level.Load(nameless);
            EditorSave(loaded, new BallsMap(loaded.Map), copy);
            Assert.Equal("Renamed", Level.Load(copy).Name);
        }

        /// <summary>
        /// A level file that names no scene is written back without one, since the editor's backdrop is then only what was
        /// up; once the author picks a scene, it is written.
        /// </summary>
        [Fact]
        public void EditorSaveAddsNoSceneAnAuthorDidNotPick()
        {
            using TempDirectory temp = new();
            string source = temp.File("source.json"), kept = temp.File("kept.json"), picked = temp.File("picked.json");
            File.WriteAllText(source, LevelJson(type: 1));
            Level loaded = Level.Load(source);

            LevelWrite.Compose(loaded, new BallsMap(loaded.Map), kept, SceneKind.Meadow, sceneChosen: false, skyDome: 1,
                BallStyle.Beach).Save(kept);
            Assert.DoesNotContain("\"scene\"", File.ReadAllText(kept));

            LevelWrite.Compose(loaded, new BallsMap(loaded.Map), picked, SceneKind.Meadow, sceneChosen: true, skyDome: 1,
                BallStyle.Beach).Save(picked);
            Assert.Equal(SceneKind.Meadow, Level.Load(picked).Scene);
        }

        //The editor's save of what it holds after opening <paramref name="loaded"/> (MapEditor.ApplyPendingLoad) and editing
        //nothing but the map; null is a new map or a plain map
        private static void EditorSave(Level loaded, BallsMap map, string path) =>
            LevelWrite.Compose(loaded, map, path, loaded?.Scene ?? SceneKind.City, sceneChosen: false,
                loaded?.SkyDome ?? 1, loaded?.Balls ?? BallStyle.Beach).Save(path);

        private static XZLevel TopBall(BallsMap map)
        {
            StaticBall[,,] balls = map.GetStaticBallsArray();
            for (int l = map.Levels - 1; l >= 0; l--)
                for (int x = 0; x < map.StageSizeX; x++)
                    for (int z = 0; z < map.StageSizeZ; z++)
                        if (balls[x, z, l] != null) return new XZLevel(x, z, l);

            throw new InvalidDataException("the map carries no ball");
        }

        //The same field and the same ball, or none, in every one of its cells
        private static void AssertSameBalls(BallsMap expected, BallsMap actual)
        {
            Assert.Equal((expected.StageSizeX, expected.StageSizeZ, expected.Levels), (actual.StageSizeX, actual.StageSizeZ, actual.Levels));

            StaticBall[,,] e = expected.GetStaticBallsArray(), a = actual.GetStaticBallsArray();
            for (int x = 0; x < expected.StageSizeX; x++)
                for (int z = 0; z < expected.StageSizeZ; z++)
                    for (int l = 0; l < expected.Levels; l++)
                    {
                        Assert.Equal(e[x, z, l] == null, a[x, z, l] == null);
                        if (e[x, z, l] != null) Assert.Equal((e[x, z, l].Type, e[x, z, l].Kind), (a[x, z, l].Type, a[x, z, l].Kind));
                    }
        }

        private static void AssertSameMap(BallPositionTypes expected, BallPositionTypes actual)
        {
            Assert.Equal(expected.StageSizeX, actual.StageSizeX);
            Assert.Equal(expected.StageSizeZ, actual.StageSizeZ);
            Assert.Equal(expected.Levels, actual.Levels);

            XZLevel size = XZLevel.FromArray(expected.Balls);
            Assert.Equal(size, XZLevel.FromArray(actual.Balls));

            for (int x = 0; x < size.X; x++)
                for (int z = 0; z < size.Z; z++)
                    for (int l = 0; l < size.Level; l++)
                    {
                        BallPositionType e = expected.Balls[x, z, l], r = actual.Balls[x, z, l];

                        Assert.Equal(e == null, r == null);
                        if (e == null) continue;

                        Assert.Equal((e.Type, e.Kind, e.PositionX, e.PositionY, e.PositionZ),
                            (r.Type, r.Kind, r.PositionX, r.PositionY, r.PositionZ));
                    }
        }

        /// <summary>
        /// A 2×2×3 layout with one ball per cell, as a level file. <paramref name="type"/> and
        /// <paramref name="kind"/> go on the first ball; <paramref name="kind"/> is left out when null, as a
        /// normal ball is written.
        /// </summary>
        private static string LevelJson(int type, int? kind = null, string extra = null)
        {
            string first = kind == null
                ? $"{{\"x\":0,\"y\":0,\"z\":0,\"t\":{type}}}"
                : $"{{\"x\":0,\"y\":0,\"z\":0,\"t\":{type},\"k\":{kind}}}";
            const string ball = "{\"x\":0,\"y\":0,\"z\":0,\"t\":1}";

            return "{\"format\":\"bs3d-level\",\"version\":2," + (extra == null ? "" : extra + ",") + "\"map\":{\"sx\":2,\"sz\":2,\"l\":9,\"b\":["
                + $"[[{first},{ball},{ball}],[{ball},{ball},{ball}]],"
                + $"[[{ball},{ball},{ball}],[{ball},{ball},{ball}]]"
                + "]}}";
        }

        private static BallsMap BuildFromLevelText(string json)
        {
            using TempDirectory temp = new();
            string path = temp.File("level.json");
            File.WriteAllText(path, json);

            return new BallsMap(Level.Load(path).Map);
        }

        [Fact]
        public void LevelWithKnownColoursBuilds() =>
            Assert.Equal(12, BuildFromLevelText(LevelJson(type: 13)).GetBallsCount());

        /// <summary>Colour 14 does not exist: there are thirteen (<see cref="BallType"/>), 1 to 13.</summary>
        [Theory]
        [InlineData(14)]
        [InlineData(0)]
        public void BallOfAnUndefinedColourIsRefused(int type) =>
            Assert.Throws<InvalidDataException>(() => BuildFromLevelText(LevelJson(type)));

        [Fact]
        public void BallOfAnUndefinedKindIsRefused() =>
            Assert.Throws<InvalidDataException>(() => BuildFromLevelText(LevelJson(type: 1, kind: 250)));

        /// <summary>
        /// A soft level (#690) keeps its spring through a save and a reload, and a level that states none writes no
        /// <c>"softness"</c> at all — so every level shipped before the field existed stays the bytes it was, and its
        /// <c>LevelIdentity</c>, which the online boards key by, does not move.
        /// </summary>
        [Fact]
        public void SoftnessSurvivesSaveAndLoadAndIsAbsentWhenUnstated()
        {
            using TempDirectory temp = new();
            string soft = temp.File("soft.json"), stiff = temp.File("stiff.json");
            File.WriteAllText(soft, LevelJson(type: 1, extra: "\"softness\":{\"hz\":6,\"damping\":0.5}"));
            File.WriteAllText(stiff, LevelJson(type: 1));

            Level reloaded = SaveAndReload(Level.Load(soft), temp.File("soft-copy.json"));
            Assert.Equal((6f, 0.5f), (reloaded.Softness.Frequency, reloaded.Softness.Damping));

            string copy = temp.File("stiff-copy.json");
            Assert.Null(SaveAndReload(Level.Load(stiff), copy).Softness);
            Assert.DoesNotContain("softness", File.ReadAllText(copy));
        }

        /// <summary>A file that states the frequency alone is damped critically, the builder's own ratio.</summary>
        [Fact]
        public void SoftnessWithoutDampingIsCriticallyDamped()
        {
            using TempDirectory temp = new();
            string path = temp.File("level.json");
            File.WriteAllText(path, LevelJson(type: 1, extra: "\"softness\":{\"hz\":4}"));

            Assert.Equal(1f, Level.Load(path).Softness.Damping);
        }

        /// <summary>A spring of no frequency or no damping is no spring, and one past half the step rate is not resolved:
        /// refused, like a colour this build does not have.</summary>
        [Theory]
        [InlineData("{\"hz\":0}")]
        [InlineData("{\"hz\":100}")]
        [InlineData("{\"hz\":6,\"damping\":1e-30}")]
        [InlineData("{\"hz\":-3,\"damping\":0.5}")]
        [InlineData("{\"hz\":6,\"damping\":0}")]
        [InlineData("{}")]
        public void SoftnessThatIsNoSpringIsRefused(string softness)
        {
            using TempDirectory temp = new();
            string path = temp.File("level.json");
            File.WriteAllText(path, LevelJson(type: 1, extra: $"\"softness\":{softness}"));

            Assert.Throws<InvalidDataException>(() => Level.Load(path));
        }

        private static Level SaveAndReload(Level level, string path)
        {
            level.Save(path);
            return Level.Load(path);
        }

        /// <summary>
        /// A legacy map carries no <c>sx</c>/<c>sz</c>/<c>l</c>: it gets extra empty levels below, an even
        /// number of them, so every layout level keeps its parity (odd levels are the shifted ones). Layouts of
        /// both an odd and an even number of levels.
        /// </summary>
        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        public void LegacyMapPaddingKeepsLevelParity(int layoutLevels)
        {
            using TempDirectory temp = new();
            string path = temp.File("legacy.json");
            File.WriteAllText(path, LegacyMapJson(layoutLevels));

            BallsMap map = new(path);

            int added = map.Levels - layoutLevels;
            Assert.True(added > 0, "a legacy map gets room to grow below its layout");
            Assert.Equal(0, added % 2);

            //The layout's own level k is at field level k + added, with k's parity: a ball on every layout cell
            StaticBall[,,] balls = map.GetStaticBallsArray();
            for (int k = 0; k < layoutLevels; k++)
            {
                Assert.NotNull(balls[0, 0, k + added]);
                Assert.Equal(k % 2, (k + added) % 2);
            }

            for (int l = 0; l < added; l++) Assert.Null(balls[0, 0, l]);
        }

        /// <summary>
        /// The same guarantee on the sized path: a field whose empty levels below the layout are odd in number
        /// is grown by one, since the layout is hung at the top.
        /// </summary>
        [Fact]
        public void SizedMapWithAnOddGapIsExtendedByOne()
        {
            BallPositionTypes data = new()
            {
                StageSizeX = 2,
                StageSizeZ = 2,
                Levels = 6,
                Balls = new BallPositionType[2, 2, 3],
            };
            for (int x = 0; x < 2; x++)
                for (int z = 0; z < 2; z++)
                    for (int l = 0; l < 3; l++)
                        data.Balls[x, z, l] = new BallPositionType { Type = BallType.Type1 };

            BallsMap map = new(data);

            Assert.Equal(7, map.Levels);
            Assert.Equal(0, (map.Levels - 3) % 2);
        }

        private static string LegacyMapJson(int levels)
        {
            System.Text.StringBuilder column = new("[");
            for (int l = 0; l < levels; l++) column.Append(l == 0 ? "" : ",").Append("{\"x\":0,\"y\":0,\"z\":0,\"t\":2}");
            column.Append(']');

            //2×2 columns; no "sx"/"sz"/"l" - that is what makes it legacy
            return $"{{\"b\":[[{column},{column}],[{column},{column}]]}}";
        }
    }
}
