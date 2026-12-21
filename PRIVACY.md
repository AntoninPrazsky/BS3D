# Privacy

What Bubble Shooter 3D sends over the internet, where it is kept and how to remove it. Last changed on 21 December 2026.

**In short:** the game sends nothing until you give it a nickname or turn online scores on. From then on it sends your scores, under that nickname, to one server the game's author runs himself. **Remove scores** in the game's Settings deletes them.

## Who runs it

The game and its score server are made and run by one person, Antonín Pražský. There is no company behind them, no advertising and no analytics, and nothing is sold or passed on to anyone.

The server is a Raspberry Pi 5 he runs at home, at `scores.winphonew.eu`. Requests reach it through Cloudflare, which sees the network address they come from, as the network in front of any website does.

To reach him, open an issue in [the game's repository](https://github.com/AntoninPrazsky/BS3D/issues), or use **Write to the Author** on the game's pause menu.

## Nothing is sent until you say so

The first launch asks for a nickname. Entering one turns online scores on; **Skip** leaves them off, and while they are off the game contacts no server at all. **Settings > Online** turns them on or off at any time. The one thing that can go with them off is a note you choose to send (below).

Your progress, your settings and the game's logs stay on your own machine.

## What the game's Settings page says

These six lines are the game's own, word for word, from **Settings > Online** and from About. The rest of this page says the same at more length.

- **Sent.** With online scores on, for each campaign level you clear, and your best attempt at one you have not cleared yet: your nickname, a random player id, the level, its score, stars, shots, time and the game’s version. <!-- settings: Sent -->
- **Where.** scores.winphonew.eu. <!-- settings: Where -->
- **Added there.** When it arrived and a hashed network address. <!-- settings: Added there -->
- **Delete.** Remove scores deletes all of it. <!-- settings: Delete -->
- **Play counts.** Each campaign level’s starts, retries, clears, losses, quits, skips, shots and time go there too, sent and stored without your id or name, so Remove scores cannot find them. <!-- settings: Play counts -->
- **Benchmark.** The benchmark (Extras) runs only with online scores on, and a finished one sends its figures and your computer’s specification there too, without your id or name. <!-- settings: Benchmark -->

## Scores

Scores go for the levels of the campaign. The unfinished chapters under Extras are on no board, and the game sends nothing for their levels: no score and no play count.

A score names its level by the level's file and a fingerprint of its content. The player id is a random number the game makes on your machine. With it goes a random secret that only your copy of the game holds: it proves that a later score, or a removal, comes from the same install. The server keeps a hash of the secret, never the secret.

The server adds the time the score arrived and a hashed network address. Your address is run through a one-way hash with a secret key kept on the server, and only the first sixteen characters of the result are kept; the server never writes the address itself down, in its database or in a log. The hash lets the author see that two players sent from one address without learning the address.

## What everyone can see

The boards and the ranking of players: a nickname, its score, stars and levels, and when the score arrived. Nothing else is shown to anyone: no id and no address in any form.

## Play counts

For each campaign level the game counts starts, retries, clears, losses, quits, skips, shots and time, and the server adds them to one running total for that level. They are sent and kept without an id, a nickname, an address in any form, a version or a time, so nothing ties them to you.

## The benchmark

The benchmark in Extras runs only with online scores on. A finished run sends its frame and physics times and the machine it ran on: the operating system, the processor, the memory, the graphics card and its driver, the resolution, the refresh rate and the quality setting. It goes without your id or nickname, and the server keeps no address with it, hashed or otherwise.

## Notes to the author

**Write to the Author** sends what you typed (at most 1,000 characters), where in the game you were (the build, the operating system, the graphics card, the window's size, the quality setting, the scene and the level, with the shots, score and time so far) and, unless you untick it, a picture of the game at that moment. No file path, user name or address is in any of it.

Pressing Send is the consent for that one note, whether online scores are on or off. If the game holds a nickname of yours (you gave it one and have not removed your scores), the note carries your player id and nickname. The server adds the time and the hashed network address. Notes are read by the author alone and are never shown to anyone else.

## How long it is kept

- **Scores**, each with its hashed address: until you remove them. Nothing deletes them by age.
- **Play counts and benchmark results**: kept. They name nobody.
- **Notes**: until the author deletes them, or until you remove your scores if the note carried your id.
- **The server's list of refused requests**, which can hold a player id or a refused nickname: seven days.
- **Backups of the database**: the nightly copies on the server for 30 days, the copies on a memory card beside it for 365 days, and the encrypted copies at the author's web hosting for up to twelve months. A note's picture is copied to the card alone and leaves it the night after the note is deleted.

So a removed score is off the server at once and out of the last backup within about a year.

## How to remove it

**Settings > Online > Remove scores** deletes your player, every score you sent with its hashed address, and the notes that carried your id, pictures included. The game asks the server first and forgets your id only when the server has answered that it is done, so do it while you are connected. Turning online scores off stops the sending and leaves what was sent.

If you no longer have the game, or the save that holds your id, write to the author (above) with your nickname and a level you played: he can remove a player by hand.

Play counts and benchmark results cannot be removed, since nothing in them says whose they are. A note sent before the game had a nickname of yours carries no id either; the author can delete a note by hand, so write to him and say when you sent it.

## This website

[bs3d.winphonew.eu](https://bs3d.winphonew.eu/) sets no cookies, counts no visitors and loads nothing from anyone else, with one exception that is yours to make: pressing play on the trailer loads the video from YouTube. The pages are served through Cloudflare.

The downloads are hosted by GitHub and by itch.io, which have their own terms.
