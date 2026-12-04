"""Encodes the Game's capture frames (#946) for the website: a looping clip as WebM (VP9) and MP4 (H.264) plus a poster JPEG, or, with
--still, one frame as the gallery's pair of JPEGs, or, with --master, the trailer's master (#1177).

Run by Tools/web-capture.ps1, with a Python that has PyAV (its bundled FFmpeg: no ffmpeg is installed) and Pillow:

    python -I Tools/web-capture-encode.py --frames <folder of frame-NNNNNN.png> --fps 60 --out <path without extension>

The frames are decoded once and fed to every encoder. Every video is yuv420p, converted from RGB and tagged as BT.709 (what a
browser assumes of HD video; the default conversion is BT.601, which shifts every colour), has no audio and no loop flag of its
own (the page's <video loop> loops them), and the MP4s carry +faststart so they play while they download.

--master writes <out>-master.mp4 instead of the page's pair: H.264 at the frames' own size, at a quality meant to be cut and uploaded
(YouTube and itch.io, which re-encode it) rather than streamed from the page. With --video-width as well, the page's pair is written
from the same decode, scaled down.

--pattern names the pictures when they are not a capture's (the Blender logo's are logo-NNNN.png, Tools/logo-blender): they are taken
in the order of their sorted names.
"""
import argparse
import glob
import os
import sys

import av
import numpy as np
from av.video.reformatter import Colorspace
from PIL import Image

# CRF is the quality dial: lower is better and bigger. These hold the sky's gradients and the film grain of the game's own picture
# without banding; the sizes a clip comes to are in docs/website.md
VP9 = ("libvpx-vp9", {"crf": "31", "b": "0", "row-mt": "1", "cpu-used": "2", "deadline": "good", "lag-in-frames": "25"}, {})
H264 = ("libx264", {"crf": "21", "preset": "slow", "profile": "high"}, {"movflags": "+faststart"})
# The master (#1177): what is uploaded and cut, not streamed, so its bits are spent - crf 16 is visually lossless for x264 - and its
# keys are YouTube's recommendation for an upload, half the frame rate apart with two B-frames between references
MASTER = ("libx264", {"crf": "16", "preset": "slow", "profile": "high", "bf": "2"}, {"movflags": "+faststart"})


def frame_files(folder, pattern):
    files = sorted(glob.glob(os.path.join(folder, pattern)))
    if not files:
        sys.exit("no %s in %s" % (pattern, folder))
    return files


def open_output(path, fps, width, height, spec, key_seconds=2.0):
    codec, options, container_options = spec
    container = av.open(path, "w", options=container_options)
    stream = container.add_stream(codec, rate=fps)
    stream.width = width
    stream.height = height
    stream.pix_fmt = "yuv420p"
    context = stream.codec_context
    context.options = options
    # A key every two seconds for the page's clips: a clip is short and a loop's restart is a seek
    context.gop_size = max(1, round(fps * key_seconds))
    # BT.709 stated as well as used: primaries, transfer, matrix, and the limited range a browser expects of HD video
    context.color_primaries = 1
    context.color_trc = 1
    context.colorspace = 1
    context.color_range = 1
    return container, stream, path


def read_wav(path):
    """The capture's audio.wav (#1179): 32-bit float stereo, as frames x 2, and its rate."""
    with av.open(path) as container:
        stream = container.streams.audio[0]
        rate = stream.rate
        chunks = [frame.to_ndarray() for frame in container.decode(stream)]
    samples = np.concatenate(chunks, axis=1)  # planar or packed: PyAV gives (channels, n) for planar, (1, n*channels) for packed
    if samples.shape[0] == 1 and stream.channels == 2:
        samples = samples.reshape(-1, 2).T
    return np.ascontiguousarray(samples.T, dtype=np.float32), rate


def encode_video(files, fps, base, video_width, master, audio=None):
    with Image.open(files[0]) as first:
        # 4:2:0 pairs its pixels: an odd edge loses one
        source_width, source_height = first.width // 2 * 2, first.height // 2 * 2

    # A narrower video is the frames scaled (by FFmpeg's own scaler, with the colour conversion), keeping the aspect
    width = video_width // 2 * 2 if 0 < video_width < source_width else source_width
    height = round(source_height * width / source_width) // 2 * 2

    # Each output with the size it is encoded at; a frame is converted once for each size
    outputs = []
    if master:
        outputs.append(((source_width, source_height),
                        open_output(base + "-master.mp4", fps, source_width, source_height, MASTER, key_seconds=0.5)))
    if not master or video_width > 0:
        outputs.append(((width, height), open_output(base + ".webm", fps, width, height, VP9)))
        outputs.append(((width, height), open_output(base + ".mp4", fps, width, height, H264)))

    # The game's sound (#1179) goes into the master only, as AAC: the page's loops are silent. Fed a frame's worth after each frame
    sound = sound_stream = None
    if master and audio:
        sound, sound_rate = read_wav(audio)
        sound_stream = outputs[0][1][0].add_stream("aac", rate=sound_rate)
        sound_stream.layout = "stereo"
        sound_stream.bit_rate = 320000
        per_frame = sound_rate / fps
        print("audio: %s, %d samples at %d Hz (%.3f s; the frames %.3f s)" % (audio, len(sound), sound_rate, len(sound) / sound_rate, len(files) / fps))

    for index, path in enumerate(files):
        with Image.open(path) as image:
            pixels = np.ascontiguousarray(np.asarray(image.convert("RGB"))[:source_height, :source_width])
        source = av.VideoFrame.from_ndarray(pixels, format="rgb24")
        converted = {}
        for size, (container, stream, _) in outputs:
            if size not in converted:
                # sRGB-coded RGB in; BT.709 YUV out
                frame = source.reformat(width=size[0], height=size[1], format="yuv420p", dst_colorspace=Colorspace.ITU709)
                frame.pts = index
                converted[size] = frame
            for packet in stream.encode(converted[size]):
                container.mux(packet)
        if sound_stream is not None:
            begin, end = round(index * per_frame), round((index + 1) * per_frame)
            if begin < len(sound):
                chunk = np.ascontiguousarray(sound[begin:end].T)  # planar: channels x samples
                frame = av.AudioFrame.from_ndarray(chunk, format="fltp", layout="stereo")
                frame.sample_rate = sound_rate
                frame.pts = begin
                for packet in sound_stream.encode(frame):
                    outputs[0][1][0].mux(packet)
        if (index + 1) % 120 == 0:
            print("encoded %d of %d frames" % (index + 1, len(files)), flush=True)

    if sound_stream is not None:
        for packet in sound_stream.encode():
            outputs[0][1][0].mux(packet)
    for _, (container, stream, _) in outputs:
        for packet in stream.encode():
            container.mux(packet)
        container.close()

    for size, (_, _, path) in outputs:
        print("%s: %.0f KB, %dx%d" % (path, os.path.getsize(path) / 1024, size[0], size[1]))


def poster(files, number, base):
    number = min(max(number, 1), len(files))
    path = base + "-poster.jpg"
    with Image.open(files[number - 1]) as image:
        image.convert("RGB").save(path, "JPEG", quality=86, optimize=True, progressive=True)
    print("%s: %.0f KB (frame %d)" % (path, os.path.getsize(path) / 1024, number))


def still(files, base):
    with Image.open(files[0]) as image:
        image = image.convert("RGB")
        for width in (1600, 800):
            path = "%s-%d.jpg" % (base, width)
            image.resize((width, round(width * image.height / image.width)), Image.LANCZOS).save(
                path, "JPEG", quality=84, optimize=True, progressive=True)
            print("%s: %.0f KB" % (path, os.path.getsize(path) / 1024))


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--frames", required=True, help="the folder of frame-NNNNNN.png")
    parser.add_argument("--pattern", default="frame-*.png", help="the pictures' names in the folder, taken in sorted order")
    parser.add_argument("--fps", required=True, type=float)
    parser.add_argument("--out", required=True, help="the files' path without an extension")
    parser.add_argument("--video-width", type=int, default=0, help="scale the videos down to this width (0: the frames' own)")
    parser.add_argument("--poster-frame", type=int, default=1, help="the 1-based frame the poster is made of")
    parser.add_argument("--still", action="store_true", help="write the first frame as <out>-1600.jpg and <out>-800.jpg and no video")
    parser.add_argument("--master", action="store_true",
                        help="write <out>-master.mp4 at the frames' size for upload and cutting; the page's pair only with --video-width")
    parser.add_argument("--audio", default=None, help="the capture's audio.wav, muxed into the master as AAC (#1179)")
    arguments = parser.parse_args()

    files = frame_files(arguments.frames, arguments.pattern)
    if arguments.still:
        still(files, arguments.out)
        return

    encode_video(files, round(arguments.fps), arguments.out, arguments.video_width, arguments.master, arguments.audio)
    poster(files, arguments.poster_frame, arguments.out)


if __name__ == "__main__":
    main()
