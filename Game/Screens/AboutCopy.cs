using System.Collections.Generic;

namespace BS3D.Screens
{
    /// <summary>
    /// What the About page says, and in what order (#807), kept apart from the page so a test can hold it: every string to
    /// the typesetting rules (<see cref="CopyRules"/>, "Typesetting" in <c>docs/game-shell/menu-look.md</c>) and the credits
    /// to the list the page has carried since #463, so a shorter page cannot quietly drop a library, a licence or a tool
    /// (<c>AboutCopyTests</c>). One idea a page, each short enough to read without deciding to; whatever does not fit
    /// belongs in the repository, not on the page.
    /// <para>
    /// <b>The page draws <see cref="Pages(string)"/> and nothing else</b>: each page is its name and a list of blocks, and
    /// <c>AboutPage</c> sets every block it is handed, in order, and throws on a kind it has no way to set. So what the test
    /// reads is what the player sees: a credit list, the privacy list or the player cannot leave the page without leaving
    /// this list, where the test sees it go.
    /// </para>
    /// </summary>
    internal static class AboutCopy
    {
        /// <summary>One line of a credit list: what is credited, and what it does in the game.</summary>
        internal readonly record struct Credit(string Name, string Role);

        /// <summary>What one block of a page is, which decides how <c>AboutPage</c> sets it.</summary>
        internal enum BlockKind
        {
            /// <summary>One line standing alone, centred: <see cref="Block.Text"/>.</summary>
            Line,

            /// <summary>A paragraph of the page's own copy at the prose measure: <see cref="Block.Text"/>.</summary>
            Paragraph,

            /// <summary>
            /// The online scores' privacy list as an aside, its labels in a column of their own (#1034). Not this page's
            /// copy: the Settings page reads the same list from the one place both take it (<c>OnlineScores.PrivacyList</c>,
            /// #548), so the two cannot say different things about the same data.
            /// </summary>
            Privacy,

            /// <summary>A credit list, what is credited beside what it does: <see cref="Block.Credits"/>.</summary>
            Credits,

            /// <summary>MonoGame's and BepuPhysics' own logos, side by side (#951), each a link to its project's page (#1399).</summary>
            Logos,

            /// <summary>The original score's player: the piece's name, the spectrum, Play and Next.</summary>
            Player,

            /// <summary>The links to the repository and ACE Music (#1399), and the way to the author (#813).</summary>
            Links,

            /// <summary>The author's e-mail address, a link that opens a message to it (#1400): <see cref="Block.Text"/>.</summary>
            Contact,
        }

        /// <summary>One block of a page: its kind, and the text or the credits the kind sets (null where it sets neither).</summary>
        internal readonly record struct Block(BlockKind Kind, string Text = null, Credit[] Credits = null);

        /// <summary>One page: its name, set between the arrows, and its blocks from the top.</summary>
        internal readonly record struct Page(string Title, Block[] Blocks);

        /// <summary>
        /// The pages, in the order they turn: what the game is and where to write for an answer (#1400), what online scores
        /// send (#1034), what it is built on, what it was made with (the repository and the note to the author under it), and
        /// <b>the player last</b> — the owner's ruling (2026-10-12): it is a small easter egg, waiting at the end for whoever
        /// turns that far, so About opens on what the game is. <paramref name="title"/> is the game's name as the page says it
        /// (<c>BS3DGame.GAME_TITLE</c>).
        /// <para>
        /// The privacy list stood under what the game is until #1034 set it as Settings sets it, its labels in a column of
        /// their own: at the prose measure that is some fourteen lines, and with the paragraph over them the page ran Back
        /// off a 1600x900 window (photographed). One idea a page, as #807 has it, so the list has its page.
        /// </para>
        /// <para>
        /// The address stands on page one because the page with the note's entry on it is the tallest and has no line left at
        /// 1600x900, and page one, the shortest, has: every page is drawn in the tallest's frame, so it costs no height.
        /// </para>
        /// </summary>
        internal static Page[] Pages(string title) => Pages(title, ThisBuild);

        /// <summary>The pages as <paramref name="build"/> shows them, so a test on any one system can read all three.</summary>
        internal static Page[] Pages(string title, Build build) => new Page[]
        {
            new("THE GAME", new Block[]
            {
                new(BlockKind.Paragraph, Game(title)), new(BlockKind.Paragraph, CONTACT), new(BlockKind.Contact, CONTACT_ADDRESS),
            }),
            new("PRIVACY", new Block[] { new(BlockKind.Privacy) }),
            new("BUILT ON", new Block[]
            {
                new(BlockKind.Paragraph, BUILT_ON), new(BlockKind.Logos),
                new(BlockKind.Credits, Credits: build == ThisBuild ? LIBRARIES : Libraries(build)),
            }),
            new("MADE WITH", new Block[]
            {
                new(BlockKind.Paragraph, MADE_WITH),
                new(BlockKind.Credits, Credits: GENERATED),
                new(BlockKind.Links),
            }),
            new("THE ORIGINAL SCORE", new Block[] { new(BlockKind.Line, SCORE), new(BlockKind.Player) }),
        };

        /// <summary>The player's one line, over the piece's name: the page's name already says whose score it is.</summary>
        internal const string SCORE = "Written as code — synthesized the moment it plays.";

        /// <summary>
        /// What the game is, in four sentences. The online scores' privacy list is the next page, from the one place the
        /// Settings page reads it too (<c>OnlineScores.PrivacyList</c>), so it is not copy of this page's.
        /// </summary>
        internal static string Game(string title) =>
            title.Replace(' ', SpaceWrap.TIE) + " is a 3D arcade puzzle. Aim, match, and collapse colour clusters hanging beneath "
            + "a glass ceiling. Matching three or more drops them — severing everything anchored below. The first chapter "
            + "teaches the controls as you play.";

        /// <summary>
        /// The game's contact address (#1400), <b>the one definition in the game</b>. The website has its own in
        /// <c>Web/src/_data/site.json</c> (<c>contact</c>) and <c>PRIVACY.md</c> writes it out, since neither can read this;
        /// <c>ContactAddressTests</c> holds the two to it.
        /// </summary>
        internal const string CONTACT_ADDRESS = "bs3d@winphonew.eu";

        /// <summary>
        /// Over the address: what it is for beside Write to the Author (<c>BS3DGame.NOTE_ENTRY</c>). A note is the quick way,
        /// from inside the game with a picture of the moment, and carries no address, so nobody can answer it; an e-mail is
        /// the way to an answer.
        /// </summary>
        internal const string CONTACT =
            "Something to say? Write to the Author, in the pause menu and in Extras, sends a note with a picture of the game. "
            + "The author has no way to answer a note, so if you want an answer, send an e-mail:";

        /// <summary>Over the libraries: the one thing about how it is built that a player can see.</summary>
        internal const string BUILT_ON =
            "Everything you see — from the spheres to the city — is procedural: no 3D models, only code.";

        /// <summary>
        /// The three builds that compile this file, for the credits that differ between them (#1081): the graphics API
        /// MonoGame draws through, and the native libraries only the OpenGL builds carry. The Windows build used to name
        /// DirectX 11 on the Pi and the phone as well.
        /// </summary>
        internal enum Build { Windows, Linux, Android }

        /// <summary>
        /// The build this process is, read off the system as <c>BuildVersion</c> reads ARM64: GamePi is the one Linux
        /// build. A property rather than a field, so <see cref="LIBRARIES"/>' initializer cannot run before it.
        /// </summary>
        internal static Build ThisBuild => System.OperatingSystem.IsAndroid() ? Build.Android
            : System.OperatingSystem.IsWindows() ? Build.Windows : Build.Linux;

        /// <summary>What this build is built on: <see cref="Libraries"/> for <see cref="ThisBuild"/>.</summary>
        internal static readonly Credit[] LIBRARIES = Libraries(ThisBuild);

        /// <summary>
        /// What a build is built on, with the typefaces' licence, as a list rather than one 50-word sentence. The Pi's adds
        /// SDL and OpenAL Soft and the phone's OpenAL Soft, the native libraries under MonoGame that only those packages
        /// carry. Every licence, and every library too small to credit here, is in THIRD-PARTY-NOTICES.txt beside the game.
        /// </summary>
        internal static Credit[] Libraries(Build build)
        {
            var credits = new List<Credit>
            {
                new(".NET\u00A010", "the runtime"),
                new("MonoGame\u00A03.8.6.1 (" + GraphicsApi(build) + ")", "graphics, sound and input"),
            };

            if (build == Build.Linux) credits.Add(new("SDL\u00A02", "the window and the input"));
            if (build != Build.Windows) credits.Add(new("OpenAL\u00A0Soft", "the sound"));

            credits.Add(new("BepuPhysics\u00A02.5", "the physics"));
            credits.Add(new("Myra", "the interface"));
            credits.Add(new("FontStashSharp", "the text"));
            credits.Add(new("NVorbis", "the music"));
            credits.Add(new("Anton, Inter, PromptFont", "the typefaces, all SIL\u00A0OFL\u00A01.1"));
            return credits.ToArray();
        }

        /// <summary>The graphics API a build's MonoGame draws through: WindowsDX, DesktopGL or MonoGame's Android backend.</summary>
        internal static string GraphicsApi(Build build) => build switch
        {
            Build.Windows => "DirectX\u00A011",
            Build.Linux => "OpenGL",
            _ => "OpenGL\u00A0ES",
        };

        /// <summary>
        /// Over the tools: that the original game is the author's own code, written without AI, that what it has gained
        /// since 2026 was made with Claude, and that everything else was generated on the author's own machine (#866: the
        /// sentence before it read as if Claude had written all of it from the start).
        /// </summary>
        internal const string MADE_WITH =
            "The original game is the author’s own code, written without AI. Since 2026 it has been extended with Claude "
            + "(Anthropic), through Claude Code — the shaders, the level designs, the tools and the documentation among "
            + "them. The rest was generated locally:";

        /// <summary>
        /// What was generated locally, and what for. Stable Audio 3 Small-SFX made every recording in <c>Game/Sfx</c> (#482,
        /// the fanfares included) and was missing here until #1256, so this list and the itch.io page's AI disclosure did
        /// not say the same thing. ACE Music V1 Flash rendered the recordings regenerated since #1364, ACE-Step 1.5 the rest,
        /// so both stay; the "ACE Music" link is the page's second link (<see cref="PageLinks.AceMusic"/>), and
        /// never on the gameplay screen (the owner, 2026-12-13; its authors ask for none in the game, 2026-12-23). Every model here whose output ships has a row in the
        /// notices' Generated content section, with its licence (<c>ThirdPartyNoticesTests</c>, #1366): the last line,
        /// the development tools, is the one that has none, and the test tells it by the words of its role.
        /// </summary>
        internal static readonly Credit[] GENERATED =
        {
            new("ACE\u00A0Music\u00A0V1\u00A0Flash", "the newer music recordings"),
            new("ACE-Step\u00A01.5", "the earlier music recordings"),
            new("Stable\u00A0Audio\u00A03", "the recorded sound effects"),
            new("Z-Image-Turbo", "the intro logo and design references"),
            new("RealESRGAN", "the logo’s upscale"),
            new("Gemma, nomic-embed", "small models, as development tools"),
        };

        /// <summary>
        /// Every string the pages draw of their own, read off <see cref="Pages(string)"/> — the names, the lines and paragraphs, and
        /// every credit list's names and roles — so it is what the test holds to the rules and searches for the credits.
        /// </summary>
        internal static IEnumerable<string> Copy(string title) => Copy(title, ThisBuild);

        /// <summary><see cref="Copy(string)"/> as <paramref name="build"/> shows it.</summary>
        internal static IEnumerable<string> Copy(string title, Build build)
        {
            foreach (Page page in Pages(title, build))
            {
                yield return page.Title;

                foreach (Block block in page.Blocks)
                {
                    if (block.Text != null) yield return block.Text;
                    if (block.Credits == null) continue;

                    foreach (Credit credit in block.Credits)
                    {
                        yield return credit.Name;
                        yield return credit.Role;
                    }
                }
            }
        }
    }
}
