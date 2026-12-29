r"""One ACE Music V1 Flash render as the game's music, and its sidecar (#1364): a WHOLE PIECE (#1431) or a long loop.

Usage:
    generate-music-flash.py --piece --stem bloom-funk --caption "..." --bpm 110 --key "C major" --seed 13641
                            [--duration 95] [--tail 0] [--lyrics-file block.txt] [--meta '{...}'] [--out <dir>]
    generate-music-flash.py --stem lunar-drone --caption "..." --bpm 80 --key "C minor" --seed 13641
                            [--duration 240] [--loop 120 180] [--lyrics-file block.txt] [--meta '{...}'] [--out <dir>]

Flash is installed outside the repository: BS3D_ACEMUSIC_ROOT names its folder (cpp\, models\, src\, venv\), else
BS3D_AI_ROOT\acemusic, else C:\Users\panrd\AI\acemusic. Run this file with any Python that has numpy (the
ComfyUI venv or Flash's own); it starts Flash under Flash's venv itself.

What it does:
1. Renders through `acemusic.generate` with the C++ Vulkan backend. Flash's language model writes a plan before the
   music, and tempo and key written only into the caption are not followed (0 of 15 renders, #1360); the pipeline
   takes `bpm` and `keyscale` options that the command line has no flags for, so the worker half of this file
   (`--worker`) patches them into the options before `generate.main()` runs. Flash has no negative prompt: what a
   brief must not be is said positively in its caption. Instrumental is empty lyrics.
2. Keeps the session's `music.wav` (48 kHz, 24-bit, loudness-normalised to -16 LUFS with a soft knee by Flash itself).

   --piece (the campaign's levels, the owner, 2026-12-29): the untouched render IS the master. It is written as
   `<out>/theme-<stem>~s<seed>.wav` with `theme-<stem>~s<seed>.json` beside it, the names `MusicBake --tracks --masters
   <out>` reads, and the sidecar says `"bake": {"piece": true}`, which is what makes the bake treat it as a piece.
   Nothing is cut here: the bake trims the silence round it and refuses a length outside its band.

   Without it (a menu, a pause or an Extras loop): the render is `<out>/<stem>~s<seed>.raw.wav`, and a whole-bar loop is
   cut from its body with `loop_crossfade.py` inside the `--loop` window (seconds) and written as float32 to
   `<out>/<stem>~s<seed>.wav`, with the same `theme-<stem>~s<seed>.json`.
3. The sidecar holds the exact request, the plan Flash's language model wrote, the render time, and how the music
   ended: `finish_reason`, `music_tokens` (25 a second), `rendered_seconds` and `last_second_db`, the last second's level
   against the whole render's. `stop` is a song the model ended itself. `length` is one that ran into its token ceiling,
   which is the duration asked for (and `--tail` past it), and as a rule it is cut off in the middle of playing: of the
   25 such renders of #1364 and #1365, 20 were within 12 dB of their own level in the last second, against 18 of the 130
   that stopped by themselves. A song the model ends itself can be much shorter than asked (32.6 s and 84.6 s of 240).

`--tail S` lets the model play S seconds past the duration its plan is told, so that a song planned for the duration has
room to end: the token ceiling is raised and the plan is not. Off by default; the campaign's pieces (#1431) are rendered
with `--duration 95 --tail 20`. Measured: `bloom-whistle`, seed 14312, played 99.16 s to its own end with it (2 479 tokens
against the plan's 2 375), and the samples are the ones the batch of that day got by raising the model's token budget
directly, so the same request and seed give the same render.

A render whose master and sidecar exist is skipped, so a batch that calls this per render resumes where it stopped.
"""
import argparse
import json
import math
import os
import pathlib
import re
import shutil
import subprocess
import sys
import time

HERE = pathlib.Path(__file__).resolve().parent

# A little over the 90 s asked for: the bake trims silent ends, and the owner wants them "rather longer than shorter"
PIECE_SECONDS = 95.0
LOOP_RENDER_SECONDS = 240.0


def flash_root():
    if os.environ.get("BS3D_ACEMUSIC_ROOT"):
        return pathlib.Path(os.environ["BS3D_ACEMUSIC_ROOT"])
    if os.environ.get("BS3D_AI_ROOT"):
        return pathlib.Path(os.environ["BS3D_AI_ROOT"]) / "acemusic"
    return pathlib.Path(r"C:\Users\panrd\AI\acemusic")


def with_tail(options, tail):
    """The validated options with room to end: the token ceiling follows `duration`, while the plan is told the smaller of
    `duration` and `max_duration` (acemusic's lm/stages.py). Set after the validation, which would clamp the first to the
    second."""
    if tail <= 0:
        return options
    return dict(options, max_duration=options["duration"], duration=options["duration"] + tail)


def worker():
    """Runs under Flash's venv with src\\ as the working directory: the tempo and key go into the plan's options."""
    import acemusic.generate as generate

    validate = generate.validate_options

    def forced(values):
        options = validate(dict(values, bpm=float(os.environ["FORCE_BPM"]), keyscale=os.environ["FORCE_KEY"]))
        return with_tail(options, float(os.environ.get("FORCE_TAIL", "0")))

    generate.validate_options = forced
    sys.argv = [sys.argv[0]] + sys.argv[2:]
    generate.main()


def plan_of(session):
    """The language model's plan and the metadata it settled on, from the session's event stream."""
    plan, metadata = "", {}
    path = session / "events.jsonl"
    if not path.exists():
        return plan, metadata
    for line in path.read_text(encoding="utf-8").splitlines():
        event = json.loads(line)
        if event.get("event") == "metadata":
            # The plan the language model settled on: its own caption, tempo, key and length, and the condition the
            # DiT was given
            plan = event.get("condition", "")
            metadata = dict(event.get("metadata", {}))
        elif event.get("event") == "metadata_preview" and not plan:
            metadata.update(event.get("metadata", {}))
    return plan, metadata


def finish_of(log):
    """Why the music ended and how many tokens it took, from the pipeline's own line in the render's log."""
    found = re.findall(r"music finished \((\w+)\): (\d+) tokens", log)
    return (found[-1][0], int(found[-1][1])) if found else (None, None)


def ending_of(path):
    """The render's length in seconds, and its last second's level against the whole's, in dB."""
    from loop_crossfade import read_wav  # beside this file; imported here because the worker's venv need not read a WAV
    samples, fmt, _ = read_wav(str(path))
    level = lambda x: 10 * math.log10(float((x.astype("float64") ** 2).mean()) + 1e-12)
    return round(len(samples) / fmt["rate"], 2), round(level(samples[-fmt["rate"]:]) - level(samples), 1)


def main():
    if len(sys.argv) > 1 and sys.argv[1] == "--worker":
        worker()
        return
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--stem", required=True)
    ap.add_argument("--caption", required=True)
    ap.add_argument("--bpm", type=float, required=True)
    ap.add_argument("--key", required=True, help='e.g. "E minor"')
    ap.add_argument("--seed", type=int, required=True)
    ap.add_argument("--lyrics-file", help="a block of wordless syllables for a voice (#916); omitted = instrumental")
    ap.add_argument("--piece", action="store_true", help="keep the render whole, as a campaign level's recording")
    ap.add_argument("--duration", type=float,
                    help=f"seconds asked for: {PIECE_SECONDS:g} for a piece, {LOOP_RENDER_SECONDS:g} to cut a loop from")
    ap.add_argument("--tail", type=float, default=0.0, metavar="S", help="room to end past the duration")
    ap.add_argument("--loop", type=float, nargs=2, metavar=("MIN", "MAX"), help="the loop's window, 120 180 by default")
    ap.add_argument("--out", type=pathlib.Path, default=pathlib.Path("flash-out"))
    ap.add_argument("--meta", help="JSON object merged into the sidecar (family, chapter, the brief it came from)")
    args = ap.parse_args()
    if args.piece and args.loop:
        ap.error("--loop cuts a loop, and --piece keeps the render whole")
    if args.tail < 0:
        ap.error("--tail is seconds to add")
    duration = args.duration or (PIECE_SECONDS if args.piece else LOOP_RENDER_SECONDS)
    window = args.loop or (120.0, 180.0)

    root = flash_root()
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    name = f"{args.stem}~s{args.seed}"
    raw, loop, sidecar = out / f"{name}.raw.wav", out / f"{name}.wav", out / f"theme-{name}.json"
    master = sidecar.with_suffix(".wav") if args.piece else loop
    if master.exists() and sidecar.exists():
        print(f"skip {name}: its {'piece' if args.piece else 'loop'} exists", flush=True)
        return

    lyrics = pathlib.Path(args.lyrics_file).read_text(encoding="utf-8") if args.lyrics_file else ""
    work = out / "sessions" / name
    if work.exists():
        shutil.rmtree(work)
    work.mkdir(parents=True)
    env = dict(os.environ, PYTHONUTF8="1", ACEMUSIC_CPP_DIR=str(root / "cpp"),
               FORCE_BPM=f"{args.bpm:g}", FORCE_KEY=args.key, FORCE_TAIL=f"{args.tail:g}")
    command = [str(root / "venv" / "Scripts" / "python.exe"), str(pathlib.Path(__file__).resolve()), "--worker",
               "--backend", "cpp", "--bits", "16", "--models", str(root / "models"), "--caption", args.caption,
               "--lyrics", lyrics, "--duration", f"{duration:g}", "--seed", str(args.seed), "--quiet",
               "--out", str(work)]
    start = time.time()
    with open(out / f"{name}.log", "w", encoding="utf-8") as log:
        code = subprocess.run(command, cwd=root / "src", env=env, stdout=log, stderr=subprocess.STDOUT).returncode
    seconds = round(time.time() - start, 1)
    found = sorted(work.glob("*/music.wav"), key=os.path.getmtime)
    if code != 0 or not found:
        raise SystemExit(f"render {name} failed (exit {code}), see {out / (name + '.log')}")
    plan, metadata = plan_of(found[-1].parent)
    reason, tokens = finish_of((out / f"{name}.log").read_text(encoding="utf-8", errors="replace"))
    rendered, last_second = ending_of(found[-1])

    cut = {}
    if not args.piece:
        shutil.copyfile(found[-1], raw)
        done = subprocess.run([sys.executable, str(HERE / "loop_crossfade.py"), str(raw), str(loop), f"{args.bpm:g}",
                               f"{window[0]:g}", f"{window[1]:g}"], capture_output=True, text=True)
        if done.returncode != 0:
            raise SystemExit(f"loop cut of {name} failed: {done.stderr.strip() or done.stdout.strip()}")
        cut_line = done.stdout.strip().splitlines()[-1]
        cut = {"loop_window": list(window),
               "loop_seconds": float(re.search(r": ([\d.]+)s loop", cut_line).group(1)),
               "loop_log": cut_line}

    record = {
        "file": master.name,
        "created": time.strftime("%Y-%m-%dT%H:%M:%S"),
        "generator": "ACE Music V1 Flash v0.1.1 (C++ Vulkan backend, --bits 16), Tools/Generation/generate-music-flash.py",
        "license": "ACE Music v1 Flash Community License; the outputs are ours (section 6.2); credit \"ACE Music\" "
                   "linked to https://acemusic.ai on the About page and the download page (#1364, #1366)",
        "issue": 1431 if args.piece else 1364,
        "request": {"caption": args.caption, "lyrics": lyrics, "bpm": args.bpm, "keyscale": args.key,
                    "duration": duration, **({"tail": args.tail} if args.tail else {}), "seed": args.seed,
                    "instrumental": not lyrics},
        "plan": plan,
        "plan_metadata": metadata,
        "render_seconds": seconds,
        "rendered_seconds": rendered,
        "finish_reason": reason,
        "music_tokens": tokens,
        "last_second_db": last_second,
        **cut,
    }
    meta = json.loads(args.meta) if args.meta else {}
    if args.piece:
        # A batch may copy --meta from the sidecar of the loop this piece replaces: what this render says of itself stands,
        # and a cut, a trim or a rotation in it is that recording's. The tests refuse a piece that carries them (WholePieceTests)
        meta = {key: value for key, value in meta.items() if key not in record}
    record.update(meta)
    if args.piece:
        record = {key: value for key, value in record.items()
                  if not key.startswith("loop") and key not in ("recut", "rotated")}
        record["bake"] = {"piece": True}
    sidecar.write_text(json.dumps(record, indent=1, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    if args.piece:
        # Last: a master without its sidecar would be baked as a loop
        shutil.copyfile(found[-1], master)
    shutil.rmtree(work, ignore_errors=True)
    ended = {"stop": "ended by itself", "length": "stopped at its token ceiling"}.get(reason, "ended for an unknown reason")
    print(f"{name}: {seconds:.0f} s | {rendered:g} s of music, {ended}, its last second {last_second:+.1f} dB against the whole"
          + (f" | {cut['loop_log']}" if cut else ""), flush=True)


if __name__ == "__main__":
    main()
