using System;
using System.Collections.Generic;
using System.IO;

namespace BS3D.Audio
{
    /// <summary>
    /// The order a family's recordings play in (#1270). A level plays the recording at its place in its chapter
    /// (<c>GameMusic.SetTheme</c>, #1200), so this order is which level hears what: a chapter's first level plays the
    /// first recording here.
    /// <para>
    /// The standing order needs no list: the family's bare file, then its variants by name, so a recording is still added
    /// by dropping a file. A family named in <see cref="STATED"/> opens with the recordings listed there, in that order,
    /// and whatever the list leaves out follows in the standing order. A listed recording that is not on disk is simply
    /// passed over; <c>MusicOrderTests</c> fails on one, and on a list that names a recording twice.
    /// </para>
    /// <para>
    /// One copy for <c>GameMusic</c> and the Jukebox page, which shows a family in the order its chapter plays it.
    /// </para>
    /// </summary>
    internal static class MusicOrder
    {
        /// <summary>The families whose order is stated, each by its recordings' file stems, first to last.</summary>
        internal static readonly IReadOnlyDictionary<string, string[]> STATED = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            //Pendant moved from the Desert's fifth place to its third, short and so early (the owner, 2026-12-09), and took
            //its recording with it (Punk 03); Basket and Pendulum, a place later each, kept theirs
            ["ember"] = new[] { "ember", "ember-garage", "ember-punk-03", "ember-punk-01", "ember-punk-02" },

            //The Meadow opens on Pastoral (the owner, 2026-11-28); the main theme follows it, then the rest by name
            ["bloom"] = new[] { "bloom-pastoral" },

            //Five of the owner's picks of #1289 took the places of the recordings they replaced, so each of the Aurora's
            //levels kept its place: Nightdrive the main theme's (the family has no bare file since), Guitarhouse Glacier's,
            //Liquid IDM's, Dubtechno Marimba's, and the new Postrock the old one's on level 39, Guitar
            ["summit"] = new[]
            {
                "summit-nightdrive", "summit-ascent", "summit-deephouse", "summit-downtempo", "summit-guitarhouse",
                "summit-liquid", "summit-dubtechno", "summit-melodictechno", "summit-postrock", "summit-synthwave",
            },

            //Two renders of one French house brief, an italo and a nu-disco joined the family together (#1270): they
            //are spread between the darker synth pieces, so no two disco grooves play on consecutive levels
            ["neon"] = new[]
            {
                "neon", "neon-breaks", "neon-frenchhouse-01", "neon-cyber", "neon-italo", "neon-darksynth", "neon-nudisco",
                "neon-electro", "neon-frenchhouse-02", "neon-fm",
            },

            //Belfry moved from the Tower's sixth place to its last, the chapter's boss level, and Pylon from its seventh to its
            //ninth (the owner, 2026-12-07), Lean from its seventh to its third, early while height is new, and Pagoda from
            //its eighth to its fourth, in the first half (the owner, 2026-12-08); each took its recording with it
            //(Orchestral, which he praised on Belfry, Shoegaze, Trance and Vapor),
            //and every other Tower level keeps the one it had. The Nebula chapter (an Extras chapter, outside v1.0) plays the same
            //family, so its levels' recordings moved with these places
            ["nebula"] = new[]
            {
                "nebula", "nebula-berlin", "nebula-trance", "nebula-vapor", "nebula-chillwave", "nebula-deephouse",
                "nebula-disco", "nebula-piano", "nebula-shoegaze", "nebula-orchestral",
            },
        };

        /// <summary>
        /// Sorts one family's recordings into playing order. The entries may be paths or bare file names, as long as
        /// they share one folder.
        /// </summary>
        public static void Sort(string family, List<string> files)
        {
            STATED.TryGetValue(family, out string[] stated);

            files.Sort((a, b) =>
            {
                string stemA = Path.GetFileNameWithoutExtension(a);
                string stemB = Path.GetFileNameWithoutExtension(b);

                int placeA = Place(stated, stemA);
                int placeB = Place(stated, stemB);
                if (placeA != placeB) return placeA.CompareTo(placeB);

                //The family's bare file before its variants: an ordinal sort alone puts "ember-punk-01.ogg" before
                //"ember.ogg" ('-' sorts under '.'), and a chapter with no stated order is meant to open on the bare one
                bool bareA = string.Equals(stemA, family, StringComparison.OrdinalIgnoreCase);
                bool bareB = string.Equals(stemB, family, StringComparison.OrdinalIgnoreCase);
                return bareA == bareB ? string.CompareOrdinal(a, b) : bareA ? -1 : 1;
            });
        }

        /// <summary>A recording's place in its family's stated order; everything unstated shares the last place.</summary>
        private static int Place(string[] stated, string stem)
        {
            if (stated != null)
                for (int i = 0; i < stated.Length; i++)
                    if (string.Equals(stated[i], stem, StringComparison.OrdinalIgnoreCase)) return i;

            return int.MaxValue;
        }
    }
}
