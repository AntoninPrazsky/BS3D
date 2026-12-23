# Privacy

What Bubble Shooter 3D sends over the internet, where it is kept and how to remove it. Last changed on 23 December 2026.

**In short:** the game sends nothing until you give it a nickname, turn online scores on or send the author a note. With online scores on it sends your scores, under that nickname, and counts of how each level is played, which carry no name, to one server run by the game's author. **Remove scores** in the game's Settings deletes your scores.

## Who runs it

The game and its score server are made and run by one person, Antonín Pražský. There is no company behind them, no advertising and no outside analytics service, and nothing is sold or passed on to anyone.

The score server runs locally, on the author's own hardware, at `scores.winphonew.eu`. Requests reach it through Cloudflare, which sees the network address they come from, as the network in front of any website does.

To reach the author, write to <bs3d@winphonew.eu>. A note sent from the game with **Write to the Author** reaches the author too, but it carries no address to answer to.

## Nothing is sent until you say so

The first launch asks for a nickname. Entering one turns online scores on; **Skip** leaves them off. **Settings > Online** turns them on or off at any time. While they are off, the game contacts the server only for something you do yourself: sending a note to the author, changing the nickname you gave, or removing your scores.

Your progress, your settings and the game's logs stay on your own machine.

## Scores

With online scores on, the game sends a score for each campaign level you clear, and your best attempt at one you have not cleared yet. A score holds your nickname, a random player id, the level, the score, stars, shots and time, and the game's version.

The level is named by its file and a fingerprint of its content. The player id is a random number the game makes on your machine. With it goes a random secret that only your copy of the game holds: it proves that a later score, or a removal, comes from the same install. The server keeps a hash of the secret, never the secret.

The server adds when the score arrived and a hashed network address. Your address is run through a one-way hash with a secret key kept on the server, and only the first sixteen characters of the result are kept; the server never writes the address itself down, in its database or in a log. The hash lets the author see that two players sent from one address without learning the address.

## What everyone can see

The boards and the ranking of players: a nickname, its score, stars and levels, and when the score arrived. Nothing else is shown to anyone: no id and no address in any form.

When the game asks for a board, it sends your player id along so that the answer can include your own place. The server does not store that.

## Play counts

For each campaign level the game counts starts, retries, clears, first clears, losses, quits, skips, shots and time. With online scores on it sends the counts, and the server adds them to one running total for that level. They are sent and stored without your id or nickname, without an address in any form and without the game's version or the time they arrived, so nothing ties them to you.

## The benchmark

The benchmark in Extras runs only with online scores on. A finished run sends its figures (frame times, physics times and how many balls the machine could draw), when it ran, the game's version, and the machine it ran on: the model where the system names one, the operating system, the processor, the memory, the graphics card and its driver, the resolution, the display's scale and refresh rate, and the quality setting. It goes without your id or nickname. The server adds when it arrived and keeps no address with it, hashed or otherwise.

## Notes to the author

**Write to the Author**, in the pause menu, About and Extras, sends what you typed (at most 1,000 characters) and, unless you untick it, a picture of the game at that moment. With them goes where in the game you were: the game's version, the operating system, the graphics card, the window's size, the display's scale, the quality setting, whether online scores are switched on, the scene, the music and the level, with the shots, score and time so far. No file path, computer user name or network address is in any of it.

Pressing Send is the consent for that one note, whether online scores are on or off. If the server cannot be reached, the note waits on your machine and goes the next time the game starts or you send another. If the game holds a nickname of yours (you gave it one and have not removed your scores), the note carries your player id and nickname. The server adds when the note arrived and the hashed network address. Notes are read by the author alone and are never shown to anyone else.

## How long it is kept

- **Scores**, each with its hashed address: until you remove them. Nothing deletes them by age.
- **Play counts and benchmark results**: kept. They name nobody.
- **Notes**: until the author deletes them, or until you remove your scores if the note carried your id.
- **The server's list of refused requests**, which can hold a player id, a hashed network address or a refused nickname: seven days in the database, and in the server's system log until its next restart.
- **Backups**: the server's database is backed up every night. The copies on the server itself are kept for 30 days, and the further copies made of them for up to about a year. A copy stored in another place is encrypted before it leaves. The pictures sent with notes are backed up too, and the copy of a picture is deleted the night after its note.

So a removed score is off the server at once and out of the last backup within about a year.

## How to remove it

**Settings > Online > Remove scores** deletes your player, every score you sent with its hashed address, and the notes that carried your id, pictures included. The game asks the server first and forgets your id only when the server has answered that it is done, so do it while you are connected. Turning online scores off stops the sending and leaves what was sent.

If you no longer have the game, or the save that holds your id, write to <bs3d@winphonew.eu> with your nickname and a level you played. The author can remove a player by hand.

Play counts and benchmark results cannot be removed, since nothing in them says whose they are. A note sent before the game had a nickname of yours carries no id either; the author can delete a note by hand, so write to the same address and say when you sent it.

## This website

[bs3d.winphonew.eu](https://bs3d.winphonew.eu/) sets no cookies, counts no visitors and loads nothing from anyone else, with one exception that is yours to make: pressing play on the trailer loads the video from YouTube. The pages are served through Cloudflare.

The downloads are hosted by GitHub and by itch.io, which have their own terms.
