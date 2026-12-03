---
title: Lava that remembers how hard it was thrown
date: 2026-12-03T12:00:00Z
topics: [Rendering, Shaders]
summary: Our volcano's fountain grew and shrank like a slide animation, because lava already in the air kept changing its speed. Now each blob flies at the speed it was thrown with.
thumb: /img/blog/thumbs/lava-that-remembers-how-hard-it-was-thrown.jpg
---

<figure class="grid grid-2" data-together>
<div class="cell"><video class="clip" width="544" height="638" muted loop playsinline controls preload="none" poster="/video/blog/lava-that-remembers-how-hard-it-was-thrown/burst-before-poster.jpg" aria-label="A black volcano's crater under a red sky. A burst begins: the whole fountain of glowing lava shoots up to its full height in under a second, then sinks back into the crater slowly, all of it at once."><source src="/video/blog/lava-that-remembers-how-hard-it-was-thrown/burst-before.webm" type="video/webm"><source src="/video/blog/lava-that-remembers-how-hard-it-was-thrown/burst-before.mp4" type="video/mp4"></video><span class="cell-label">Before</span></div>
<div class="cell"><video class="clip" width="544" height="638" muted loop playsinline controls preload="none" poster="/video/blog/lava-that-remembers-how-hard-it-was-thrown/burst-after-poster.jpg" aria-label="The same burst: a low bright dome of lava swells at the crater, climbs out of it for three seconds as a spreading fountain, and its blobs arc over and rain back one by one."><source src="/video/blog/lava-that-remembers-how-hard-it-was-thrown/burst-after.webm" type="video/webm"><source src="/video/blog/lava-that-remembers-how-hard-it-was-thrown/burst-after.mp4" type="video/mp4"></video><span class="cell-label">Now</span></div>
<figcaption>One burst of the volcano, filmed by the game's capture mode at the same moment with the old build and the new one. The same blobs of lava, in real time. 7.5 seconds that loop.</figcaption>
</figure>

Antonín on the old one: "The lava flies out smoothly, then stops at once … It looks more like an amateur PowerPoint animation."

## One number for all the lava

The graphics card keeps no record of the blobs. Each frame it works out where a blob is from its age alone: so fast upwards, for so long, minus the fall.

A burst is one number that jumps to 1 and fades, and every blob's speed was multiplied by what that number was right now. So lava thrown two seconds ago sped up in mid-air when a burst began, and slowed down again as it ended. The whole fountain was one shape being stretched.

## Ask the past

A blob two seconds old was thrown two seconds ago, so it needs the burst as it was then:

```hlsl
// t: the blob's age in seconds
float speed = LaunchSpeed *
  (1 + EruptionAgo(t) * Boost);
```

The game hands the shader the last 3.75 seconds of the eruption as sixteen numbers, and `EruptionAgo` reads between them. There are as many blobs as before, and still no record of them.

The old fountain stood at its highest 0.7 seconds into a burst. The new one takes about three seconds, because the lava has to climb there.

To watch it, pause any level, choose Scene and pick Volcano. A burst comes every 19 seconds or so.
