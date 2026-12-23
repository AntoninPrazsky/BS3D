// The landing page and the blog of Bubble Shooter 3D (#815, #928): Eleventy turns src/ into plain files in _site/, which
// is all the Webglobe hosting serves. How it is built and published: docs/website.md.
const fs = require("node:fs");
const path = require("node:path");
const site = require("./src/_data/site.json");
// renderFile, for the one page whose text lives outside src/: the repository's PRIVACY.md (#1392)
const { EleventyRenderPlugin } = require("@11ty/eleventy");

module.exports = function (eleventyConfig) {
    eleventyConfig.addPlugin(EleventyRenderPlugin);
    eleventyConfig.addPassthroughCopy("src/css");
    eleventyConfig.addPassthroughCopy("src/fonts");
    eleventyConfig.addPassthroughCopy("src/img");
    // The live cannon (#949): its script and the game's meshes Tools/WindingCheck --export-cannon writes
    eleventyConfig.addPassthroughCopy("src/js");
    eleventyConfig.addPassthroughCopy("src/cannon");
    // And the game's sound behind the page's toggle (#950): the game's own files, copied at the build, so the page never keeps
    // a copy that could fall behind them. ⚠ By hand and not by addPassthroughCopy, which watches what it copies: with one
    // watched path above Web/, Eleventy (3.2.0) names every saved file from the folder above ("./Web/src/..."), finds no such
    // file in its cache, and --serve rebuilds the pages from the text they had when it started
    eleventyConfig.on("eleventy.before", ({ directories }) => {
        const audio = path.join(directories.output, "audio");
        fs.mkdirSync(audio, { recursive: true });
        fs.copyFileSync(path.join(__dirname, "../Game/Music/menu.ogg"), path.join(audio, "menu.ogg"));
        fs.copyFileSync(path.join(__dirname, "../Game/Sfx/shoot.ogg"), path.join(audio, "shoot.ogg"));
    });
    // The posts' looping clips (#1042). Only their own folder: src/video is also where Tools/web-capture.ps1 writes its
    // captures, which no page uses yet and which are not to be uploaded
    eleventyConfig.addPassthroughCopy("src/video/blog");
    // And their listening samples (#1363)
    eleventyConfig.addPassthroughCopy("src/audio/blog");

    // A post's date as a reader says it, for the blog (src/blog/*.md, tagged "posts" by blog.11tydata.json)
    eleventyConfig.addFilter("readableDate", (date) =>
        date.toLocaleDateString("en-GB", { day: "numeric", month: "long", year: "numeric", timeZone: "UTC" }));

    // A date as the Atom feed wants it (RFC 3339, UTC)
    eleventyConfig.addFilter("isoDate", (date) => date.toISOString());

    // A post's HTML for the feed: a feed reader shows it away from this site, so every root-relative link and picture
    // is given the site's address (a clip's poster too)
    eleventyConfig.addFilter("absoluteLinks", (html) =>
        String(html)
            .replace(/(href|src|poster)="\/(?!\/)/g, `$1="${site.url}/`)
            .replace(/srcset="([^"]*)"/g, (_, list) => `srcset="${list.replace(/(^|,\s*)\/(?!\/)/g, `$1${site.url}/`)}"`));

    // A post is Markdown and nothing else: no Liquid pass over it, so a brace in a code sample is only a brace
    return { dir: { input: "src", output: "_site" }, markdownTemplateEngine: false };
};
