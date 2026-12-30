using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The grammar of the scene layer dials (<see cref="SceneRenderer.VolcanoLayers"/> and its siblings, the Testbed's
    /// <c>volcano=</c>, <c>mars=</c> and the rest), the arena members' own: names of the enum's flags, each added or, with a
    /// leading '-', removed, left to right, separated by '/' as well as ',' so a list fits in one alternation pin, where ','
    /// already separates pins: <c>alt=volcano=all;volcano=all/-plume;volcano=all/-ash</c>. Case is ignored. <see cref="Unread{T}"/>
    /// says what of a list is no layer, and the Testbed starts nothing over it (#1458). Parsed when a variant is applied, never per frame.
    /// </summary>
    public static class LayerDial
    {
        /// <summary>
        /// The first name of <paramref name="list"/> that is no layer of <typeparamref name="T"/> (the names between separators,
        /// a leading '-' left on it), the list itself where it names nothing, or null where every name is one.
        /// </summary>
        public static string Unread<T>(string list) where T : struct, Enum
        {
            string[] layers = Enum.GetNames<T>();

            foreach (string token in list.Split(',', '/'))
            {
                string name = token.Trim();
                if (!Array.Exists(layers, layer => layer.Equals(name.StartsWith('-') ? name.Substring(1) : name, StringComparison.OrdinalIgnoreCase)))
                    return token;
            }

            return null;
        }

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
