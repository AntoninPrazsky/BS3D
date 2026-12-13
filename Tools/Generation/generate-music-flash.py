"""One ACE Music V1 Flash render, its long loop and a sidecar (#1364).

Usage:
    generate-music-flash.py --stem bloom-funk --caption "..." --bpm 110 --key "C major" --seed 13641
                            [--lyrics-file block.txt] [--duration 240] [--loop 120 180] [--out <dir>]

Flash is installed outside the repository: BS3D_ACEMUSIC_ROOT names its folder (cpp\, models\, src\, venv\), else
BS3D_AI_ROOT\acemusic, else C:\\Users\\panrd\\AI\\acemusic. Run this file with any Python that has numpy (the
ComfyUI venv or Flash's own); it starts Flash under Flash's venv itself.

What it does:
1. Renders through `acemusic.generate` with the C++ Vulkan backend. Flash's language model writes a plan before the
   music, and tempo and key written only into the caption are not followed (0 of 15 renders, #1360); the pipeline
   takes `bpm` and `keyscale` options that the command line has no flags for, so the worker half of this file
   (`--worker`) patches them into the options before `generate.main()` runs. Flash has no negative prompt: what a
   brief must not be is said positively in its caption. Instrumental is empty lyrics.
2. Copies the session's `music.wav` (48 kHz, 24-bit, loudness-normalised to -16 LUFS with a soft knee by Flash
   itself) to `<out>/<stem>~s<seed>.raw.wav`.
3. Cuts a whole-bar loop from the render's body with `loop_crossfade.py` inside the `--loop` window (seconds) and
   writes it as float32 to `<out>/<stem>~s<seed>.wav`. The owner chose loops of two to three minutes for Flash
   (2026-12-13), so the piece's development survives the cut; ACE-Step's were about a minute.
4. Writes `<out>/theme-<stem>~s<seed>.json`: the exact request, the plan Flash's language model wrote, the render
   time and the loop cut's own line.

A render whose loop exists is skipped, so a batch that calls this per render resumes where it stopped.
"""
import argparse
import json
import os
import pathlib
import re
import shutil
import subprocess
import sys
import time

HERE = pathlib.Path(__file__).resolve().parent


def flash_root():
    if os.environ.get("BS3D_ACEMUSIC_ROOT"):
        return pathlib.Path(os.environ["BS3D_ACEMUSIC_ROOT"])
    if os.environ.get("BS3D_AI_ROOT"):
        return pathlib.Path(os.environ["BS3D_AI_ROOT"]) / "acemusic"
    return pathlib.Path(r"C:\Users\panrd\AI\acemusic")


def worker():
    """Runs under Flash's venv with src\\ as the working directory: the tempo and key go into the plan's options."""
    import acemusic.generate as generate

    validate = generate.validate_options

    def forced(values):
        return validate(dict(values, bpm=float(os.environ["FORCE_BPM"]), keyscale=os.environ["FORCE_KEY"]))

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
    ap.add_argument("--duration", type=float, default=240.0)
    ap.add_argument("--loop", type=float, nargs=2, default=(120.0, 180.0), metavar=("MIN", "MAX"))
    ap.add_argument("--out", type=pathlib.Path, default=pathlib.Path("flash-out"))
    ap.add_argument("--meta", help="JSON object merged into the sidecar (family, chapter, the brief it came from)")
    args = ap.parse_args()

    root = flash_root()
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    name = f"{args.stem}~s{args.seed}"
    raw, loop, sidecar = out / f"{name}.raw.wav", out / f"{name}.wav", out / f"theme-{name}.json"
    if loop.exists() and sidecar.exists():
        print(f"skip {name}: its loop exists", flush=True)
        return

    lyrics = pathlib.Path(args.lyrics_file).read_text(encoding="utf-8") if args.lyrics_file else ""
    work = out / "sessions" / name
    if work.exists():
        shutil.rmtree(work)
    work.mkdir(parents=True)
    env = dict(os.environ, PYTHONUTF8="1", ACEMUSIC_CPP_DIR=str(root / "cpp"),
               FORCE_BPM=f"{args.bpm:g}", FORCE_KEY=args.key)
    command = [str(root / "venv" / "Scripts" / "python.exe"), str(pathlib.Path(__file__).resolve()), "--worker",
               "--backend", "cpp", "--bits", "16", "--models", str(root / "models"), "--caption", args.caption,
               "--lyrics", lyrics, "--duration", f"{args.duration:g}", "--seed", str(args.seed), "--quiet",
               "--out", str(work)]
    start = time.time()
    with open(out / f"{name}.log", "w", encoding="utf-8") as log:
        code = subprocess.run(command, cwd=root / "src", env=env, stdout=log, stderr=subprocess.STDOUT).returncode
    seconds = round(time.time() - start, 1)
    found = sorted(work.glob("*/music.wav"), key=os.path.getmtime)
    if code != 0 or not found:
        raise SystemExit(f"render {name} failed (exit {code}), see {out / (name + '.log')}")
    session = found[-1].parent
    shutil.copyfile(found[-1], raw)
    plan, metadata = plan_of(session)

    cut = subprocess.run([sys.executable, str(HERE / "loop_crossfade.py"), str(raw), str(loop), f"{args.bpm:g}",
                          f"{args.loop[0]:g}", f"{args.loop[1]:g}"], capture_output=True, text=True)
    if cut.returncode != 0:
        raise SystemExit(f"loop cut of {name} failed: {cut.stderr.strip() or cut.stdout.strip()}")
    cut_line = cut.stdout.strip().splitlines()[-1]
    loop_seconds = float(re.search(r": ([\d.]+)s loop", cut_line).group(1))

    record = {
        "file": loop.name,
        "created": time.strftime("%Y-%m-%dT%H:%M:%S"),
        "generator": "ACE Music V1 Flash v0.1.1 (C++ Vulkan backend, --bits 16), Tools/Generation/generate-music-flash.py",
        "license": "ACE Music v1 Flash Community License; the outputs are ours (section 6.2); credit \"ACE Music\" "
                   "linked to https://acemusic.ai on the About page and the download page (#1364, #1366)",
        "issue": 1364,
        "request": {"caption": args.caption, "lyrics": lyrics, "bpm": args.bpm, "keyscale": args.key,
                    "duration": args.duration, "seed": args.seed, "instrumental": not lyrics},
        "plan": plan,
        "plan_metadata": metadata,
        "render_seconds": seconds,
        "rendered_seconds": None,
        "loop_window": list(args.loop),
        "loop_seconds": loop_seconds,
        "loop_log": cut_line,
    }
    try:
        import soundfile
        record["rendered_seconds"] = round(soundfile.info(str(raw)).duration, 1)
    except ImportError:
        pass
    if args.meta:
        record.update(json.loads(args.meta))
    sidecar.write_text(json.dumps(record, indent=1, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    shutil.rmtree(work, ignore_errors=True)
    print(f"{name}: {seconds:.0f} s | {cut_line}", flush=True)


if __name__ == "__main__":
    main()
