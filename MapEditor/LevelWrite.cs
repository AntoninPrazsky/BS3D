using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System;
using System.IO;

namespace MapEditor
{
    /// <summary>
    /// The level F4 and <c>save=</c> write, built from what the editor holds and from the file it opened (#1418): a level
    /// opened and saved unedited is the file it was. The online boards are keyed by a hash of the file's bytes
    /// (<see cref="LevelIdentity"/>), so a level renamed or written differently is a new board. Device-free, so
    /// <c>LevelFormatTests</c> holds the editor's save to every shipped file.
    /// </summary>
    public static class LevelWrite
    {
        /// <summary>
        /// Builds the level to write to <paramref name="filePath"/>. <paramref name="loaded"/> is the level file the editor
        /// opened, null for a new map and a plain map; what the editor neither shows nor edits comes from it.
        /// <paramref name="sceneChosen"/> says the author picked a scene since it was opened.
        /// </summary>
        public static Level Compose(Level loaded, BallsMap map, string filePath, SceneKind scene, bool sceneChosen,
            int skyDome, BallStyle style)
        {
            return new Level
            {
                //A level keeps its name through a save, to its own file or to another; only one that never had a name
                //takes the file's
                Name = string.IsNullOrWhiteSpace(loaded?.Name) ? Path.GetFileNameWithoutExtension(filePath) : loaded.Name,
                Author = loaded?.Author,
                SkyDome = (byte)skyDome,
                //A file naming no scene names none until the author picks one: the backdrop up is only what was up
                Scene = loaded != null && loaded.Scene == null && !sceneChosen ? null : scene,
                Music = loaded?.Music,
                Crates = loaded?.Crates,
                Softness = loaded?.Softness,
                Weather = loaded?.Weather,
                //The default is left out (#258), except by a file that states it
                Balls = style == BallStyle.Beach && loaded?.Balls != BallStyle.Beach ? null : style,
                Map = Layout(map, loaded?.Map),
            };
        }

        /// <summary>
        /// The map laid out as <paramref name="source"/> had it. A file states its field (<c>sx</c>, <c>sz</c>, <c>l</c>)
        /// apart from its array, and the array may be shallower or narrower than the field: <see cref="BallsMap"/> hangs it
        /// at the field's top. So the source's figures and dimensions are kept, and the array is grown only as far as a
        /// ball needs, outwards for one past its edge and downwards for one below it. Without a source the array is the
        /// whole field.
        /// </summary>
        private static BallPositionTypes Layout(BallsMap map, BallPositionTypes source)
        {
            BallPositionTypes field = map.ToBallPositionTypes();
            if (source?.Balls == null) return field;

            int sizeX = source.Balls.GetLength(0), sizeZ = source.Balls.GetLength(1), depth = source.Balls.GetLength(2);

            for (int x = 0; x < field.Balls.GetLength(0); x++)
                for (int z = 0; z < field.Balls.GetLength(1); z++)
                    for (int level = 0; level < field.Levels; level++)
                    {
                        if (field.Balls[x, z, level] == null) continue;

                        sizeX = Math.Max(sizeX, x + 1);
                        sizeZ = Math.Max(sizeZ, z + 1);
                        depth = Math.Max(depth, field.Levels - level);
                    }

            //The levels of the field under the array must be even in number: the loader evens an odd gap by growing the
            //field, since a level's parity is where its balls stand
            if ((field.Levels - depth) % 2 != 0) depth++;

            BallPositionType[,,] balls = new BallPositionType[sizeX, sizeZ, depth];
            int below = field.Levels - depth;

            for (int x = 0; x < sizeX; x++)
                for (int z = 0; z < sizeZ; z++)
                    for (int level = 0; level < depth; level++)
                        balls[x, z, level] = field.Balls[x, z, level + below];

            return new BallPositionTypes
            {
                StageSizeX = source.StageSizeX,
                StageSizeZ = source.StageSizeZ,
                //A legacy layout states no field (l = 0) and is sized off its array, so one grown downwards has to say it
                Levels = source.Levels == 0 && depth > source.Balls.GetLength(2) ? field.Levels : source.Levels,
                Balls = balls,
            };
        }
    }
}
