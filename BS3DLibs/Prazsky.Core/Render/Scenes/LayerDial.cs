using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The grammar of the scene layer dials (<see cref="SceneRenderer.VolcanoLayers"/> and its siblings, the Testbed's
    /// <c>volcano=</c>, <c>mars=</c> and the rest), the arena members' own: names of the enum's flags, each added or, with a
    /// leading '-', removed, left to right, separated by '/' as well as ',' so a list fits in one alternation pin, where ','
    /// already separates pins: <c>alt=volcano=all;volcano=all/-plume;volcano=all/-ash</c>. Case is ignored and an unread name
    /// is skipped, as the rest of the Testbed's parse leaves a default standing. Parsed when a variant is applied, never per frame.
    /// </summary>
    public static class LayerDial
    {
        /// <summary>The layers <paramref name="list"/> names, from <c>None</c>.</summary>
        public static T Parse<T>(string list) where T : struct, Enum
        {
            long layers = 0;

            foreach (string token in list.Split(',', '/'))
            {
                string name = token.Trim();
                if (name.Length == 0) continue;

                bool remove = name[0] == '-';
                if (remove) name = name.Substring(1);

                if (!Enum.TryParse(name, ignoreCase: true, out T one)) continue;

                long bits = Convert.ToInt64(one);
                layers = remove ? layers & ~bits : layers | bits;
            }

            return (T)Enum.ToObject(typeof(T), layers);
        }
    }
}
