---
title: Five out of five, blind
date: 2026-12-18T12:00:00Z
topics: [Music, Measurement]
summary: "A blind test of four versions of our music model found no winner. A month later a new model won every pair, and four of those pairs are here to try before the answer."
thumb: /img/blog/thumbs/five-out-of-five-blind.jpg
---

<figure>
  <img src="/img/shots/juggler-800.jpg" srcset="/img/shots/juggler-800.jpg 800w, /img/shots/juggler-1600.jpg 1600w" sizes="(max-width: 1088px) calc(100vw - 32px), 1056px" width="800" height="450" loading="lazy" alt="Inside a circus tent strung with lights, a cluster of yellow, magenta and blue balls hangs from a glass plate over the ring, and a silver cannon points up at it.">
  <figcaption>Juggler, in the Big Top. The first brief below was written for this chapter.</figcaption>
</figure>

The music of Bubble Shooter 3D is generated at home, on a graphics card. Choosing the model that writes it took two blind tests. The first found no winner. In the second, one model won every pair, and four of those pairs are below.

## Take the test

Each pair is the first minute of two instrumental renders of one brief, matched in loudness so that the louder one cannot win. Pick the one you would rather hear in a game, then open the answer. Antonín heard the whole two minutes, and his note is under each; he heard only letters, and the models' names stand in his notes where he wrote A or B.

<figure class="grid grid-2">
  <div class="cell"><audio controls preload="none" src="/audio/blog/five-out-of-five-blind/bigtop-clowns-a.mp3" aria-label="Big Top, clowns: version A"></audio><span class="cell-label">A</span></div>
  <div class="cell"><audio controls preload="none" src="/audio/blog/five-out-of-five-blind/bigtop-clowns-b.mp3" aria-label="Big Top, clowns: version B"></audio><span class="cell-label">B</span></div>
  <figcaption><strong>Big Top, clowns.</strong> Synth-pop, 122 BPM, A minor.<details><summary>Which was which</summary>A is ACE Music V1 Flash, B is ACE-Step 1.5 turbo. Antonín chose A: "Flash sounds thought out and professional. Turbo sounds more amateurish and generated."</details></figcaption>
</figure>

<figure class="grid grid-2">
  <div class="cell"><audio controls preload="none" src="/audio/blog/five-out-of-five-blind/magma-bigbeat-a.mp3" aria-label="Eruption, big beat: version A"></audio><span class="cell-label">A</span></div>
  <div class="cell"><audio controls preload="none" src="/audio/blog/five-out-of-five-blind/magma-bigbeat-b.mp3" aria-label="Eruption, big beat: version B"></audio><span class="cell-label">B</span></div>
  <figcaption><strong>Eruption, big beat.</strong> Heavy rock, 136 BPM, D minor.<details><summary>Which was which</summary>A is ACE Music V1 Flash, B is ACE-Step 1.5 turbo. Antonín chose A: "More realistic and varied, as if a real band were playing."</details></figcaption>
</figure>

<figure class="grid grid-2">
  <div class="cell"><audio controls preload="none" src="/audio/blog/five-out-of-five-blind/pulse-progressive-a.mp3" aria-label="Grid, progressive: version A"></audio><span class="cell-label">A</span></div>
  <div class="cell"><audio controls preload="none" src="/audio/blog/five-out-of-five-blind/pulse-progressive-b.mp3" aria-label="Grid, progressive: version B"></audio><span class="cell-label">B</span></div>
  <figcaption><strong>Grid, progressive.</strong> Progressive house, 126 BPM, A minor.<details><summary>Which was which</summary>A is ACE-Step 1.5 turbo, B is ACE Music V1 Flash. Antonín chose B: "Clearly Flash. Turbo sounds 'beepy' (a word I used before to criticise the music) and amateurish. Flash sounds grown-up, there is variability."</details></figcaption>
</figure>

<figure class="grid grid-2">
  <div class="cell"><audio controls preload="none" src="/audio/blog/five-out-of-five-blind/mirage-dreampop-a.mp3" aria-label="Mirage, dream pop: version A"></audio><span class="cell-label">A</span></div>
  <div class="cell"><audio controls preload="none" src="/audio/blog/five-out-of-five-blind/mirage-dreampop-b.mp3" aria-label="Mirage, dream pop: version B"></audio><span class="cell-label">B</span></div>
  <figcaption><strong>Mirage, dream pop.</strong> Dream pop, 104 BPM, E major.<details><summary>Which was which</summary>A is ACE Music V1 Flash, B is ACE-Step 1.5 turbo. Antonín chose A: "Flash is better. Turbo sounds a bit like a MIDI melody, not thought through."</details></figcaption>
</figure>

## Four versions, no winner

Until December all of the game's generated music came from ACE-Step 1.5, a model of two billion parameters in its fast "turbo" form ([how we chose between its renders](/blog/music-made-at-home-chosen-by-measurement/)). Antonín turned tracks down as amateurish, out of tune or repetitive, and each time we fixed the brief, never the model.

In November we put four hidden versions of five briefs side by side, the turbo among them: the 2B and the bigger 4B XL, each as turbo and as the slower "sft". Antonín picked a best and a worst for each. The turbo was best twice and never worst, the 2B sft best twice and worst three times, XL turbo best once and worst once, XL sft never best. Five picks on one seed each name no winner, and do not prove the four equal. We kept the turbo.

## One model, five pairs

ACE Music V1 Flash, from the same authors, appeared on 11 December. It runs on our Radeon RX 6900 XT through their C++ port over Vulkan: 104 to 155 seconds, loading included, for about two minutes of music, in about 12 GB of the card's memory, twice the turbo's. It composes with a language model of its own, so each pair compares two whole pipelines, not two renders of one score.

It would not take tempo and key from the description alone: of 15 renders, none planned both as asked, and an 84 BPM punk brief came out at 176. Passed as settings of their own, all 15 matched.

Antonín chose Flash on all five briefs (the punk brief is not here), and said it had never happened in a blind test before: it sounds more professional and more human, it develops and has different parts, and he did not feel, as with the turbo, that "something should change now". Then the music of seven chapters, seventy levels, was rendered again with it, and he picked every loop by ear; the other chapters still play the turbo's. Their music is generated with [ACE Music](https://acemusic.ai).
