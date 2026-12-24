using BS3D.Online;

namespace BS3D.Screens
{
    /// <summary>
    /// A link a page shows (#1399): the words the player reads and the address a press opens. The words always hold the
    /// address itself, so a player knows what a press opens before making it, and can type it elsewhere where nothing
    /// opens it (<c>PageLinksTests</c> holds every one of them to that).
    /// </summary>
    /// <param name="Shown">What the page writes: the address without its scheme (and without a leading <c>www.</c> or a
    /// closing slash), and at most a name before it.</param>
    /// <param name="Address">What is handed to the desktop: a page's <c>https://</c> address, or a <c>mailto:</c>.</param>
    internal readonly record struct PageLink(string Shown, string Address)
    {
        /// <summary>An e-mail address, which opens a message to it in the player's own mail program and sends nothing.</summary>
        internal static PageLink Mail(string address) => new(address, "mailto:" + address);
    }

    /// <summary>
    /// Every page of the web the menus link to (#1399), in one place with no widget in it so a test can read them. The
    /// pages place them (<c>MenuPage.Link</c>, <c>MenuPage.LinkInLine</c>, <c>MenuPage.PictureLink</c>) and
    /// <c>BS3DGame.OpenAddress</c> is the one door they open through.
    /// </summary>
    internal static class PageLinks
    {
        /// <summary>The game's source, on About's Made with.</summary>
        internal static readonly PageLink Repository = new("github.com/AntoninPrazsky/BS3D", "https://github.com/AntoninPrazsky/BS3D");

        /// <summary>
        /// The credit of the model that rendered the newer music (#1364), on About's Made with: the name, and its site spelled
        /// out. A courtesy the owner keeps, not a duty: ACE Music answered on 2026-12-23 that section 3 of the Flash licence
        /// asks no link of a game that ships only finished recordings (#1366).
        /// </summary>
        internal static readonly PageLink AceMusic = new("ACE Music: acemusic.ai", "https://acemusic.ai");

        /// <summary>MonoGame's own site, under its logo on About's Built on.</summary>
        internal static readonly PageLink MonoGame = new("monogame.net", "https://monogame.net");

        /// <summary>
        /// BepuPhysics' site, under its logo: Bepu Entertainment, the library's author's, the owner's choice over the
        /// repository (2026-12-23). The address is the one with <c>www.</c>, which the bare one redirects to.
        /// </summary>
        internal static readonly PageLink BepuPhysics = new("bepuentertainment.com", "https://www.bepuentertainment.com/");

        /// <summary>
        /// The public privacy page (#1392), the last line of the list on Settings' ONLINE. With the closing slash the website
        /// builds the page at, so the browser is not sent round by a redirect.
        /// </summary>
        internal static readonly PageLink Privacy = new(OnlineScores.PrivacyPage, "https://" + OnlineScores.PrivacyPage + "/");
    }
}
