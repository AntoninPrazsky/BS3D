"""The drums of one BS3D music loop, for measuring how loud they stand against the mix (`drum-share.py --pairs`).

    separate-drums.py <track.ogg|wav> <drums.wav>      (the Demucs venv's python, C:/Users/panrd/AI/stems/venv)

Reads a seamless loop (48 kHz stereo), separates its drums with Demucs on the CPU and writes them as a float
WAV of EXACTLY the loop's length, aligned to it sample for sample. A measurement only: from #495 to #1303 the game
played such a stem turned down under its recording, and the owner heard that as "low-res" and "without bass", so
nothing separated is ever shipped or mixed into the game's music again (#1303).

The loop is separated THREE TIMES OVER, end to end, and the middle copy kept: a loop has no start and no end, and
the model judges each moment by what is around it, so the copy in the middle is separated with the seam heard from
both sides. That alone does not make it wrap (#1289): the model works in stretches that fall elsewhere in each copy,
so the middle copy's end runs on into the THIRD copy's start and not into its own, and five stems stepped by
0.8 to 2.8 % of full scale there. What does run into the middle
copy's start is the first copy's end, so the last WRAP_SECONDS are faded over to it. The model runs at its own 44.1 kHz; the resampling there and back is julius's, which
is linear phase, so nothing is shifted against the full mix it will be subtracted from.

Prints the loop's RMS, the drums' RMS and the residual's (full - drums), in dB, and how much the residual's
onset strength (positive spectral flux) fell against the full mix - a number for "the beat is gone", since nobody
in this pipeline can listen.
"""
import sys
import time

import julius
import numpy as np
import soundfile as sf
import torch
from demucs.apply import apply_model
from demucs.pretrained import get_model


WRAP_SECONDS = 0.05


def db(x):
    return 20 * np.log10(max(float(x), 1e-12))


def rms(a):
    return float(np.sqrt(np.mean(np.square(a, dtype=np.float64))))


def onset_strength(mono, rate):
    """Mean positive spectral flux over 2048-sample frames - how much the spectrum jumps up from frame to frame."""
    hop, size = 512, 2048
    window = np.hanning(size)
    frames = 1 + (len(mono) - size) // hop
    previous = None
    total = 0.0
    for i in range(frames):
        spectrum = np.abs(np.fft.rfft(mono[i * hop:i * hop + size] * window))
        if previous is not None:
            total += float(np.maximum(spectrum - previous, 0.0).sum())
        previous = spectrum
    return total / max(frames - 1, 1)


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 2

    source, destination = argv[1], argv[2]
    model_name = argv[argv.index('--model') + 1] if '--model' in argv else 'htdemucs'

    full, rate = sf.read(source, dtype='float32', always_2d=True)
    if full.shape[1] != 2:
        print(f'expected stereo, found {full.shape[1]} channels')
        return 3

    n = full.shape[0]
    torch.set_num_threads(max(1, torch.get_num_threads()))
    model = get_model(model_name)
    model.eval()

    clock = time.time()
    wrapped = torch.from_numpy(np.concatenate([full, full, full], axis=0).T.copy())
    at_model = julius.resample_frac(wrapped, rate, model.samplerate)

    reference = at_model.mean(0)
    mean, std = reference.mean(), reference.std()
    with torch.no_grad():
        sources = apply_model(model, ((at_model - mean) / std)[None], device='cpu', shifts=1, split=True,
                              overlap=0.25, progress=False)[0]
    sources = sources * std + mean

    drums_at_model = sources[model.sources.index('drums')]
    drums = julius.resample_frac(drums_at_model, model.samplerate, rate)

    if drums.shape[1] < 3 * n - 4:
        print(f'resampled length {drums.shape[1]} against {3 * n}')
        return 4

    drums = drums.numpy().T
    first, drums = drums[:n], drums[n:2 * n].copy()
    fade = int(WRAP_SECONDS * rate)
    to_first = (0.5 - 0.5 * np.cos(np.pi * (np.arange(fade) + 1) / fade))[:, None]
    drums[-fade:] = (1 - to_first) * drums[-fade:] + to_first * first[-fade:]
    drums = drums.astype(np.float32)
    seconds = time.time() - clock

    residual = full - drums
    peak = float(np.max(np.abs(drums)))
    residual_peak = float(np.max(np.abs(residual)))

    flux_full = onset_strength(full.mean(axis=1), rate)
    flux_rest = onset_strength(residual.mean(axis=1), rate)

    sf.write(destination, drums, rate, subtype='FLOAT')

    print(f'{n} frames ({n / rate:.2f} s) in {seconds:.1f} s; rms full {db(rms(full)):.1f} dB, drums {db(rms(drums)):.1f} dB, '
          f'rest {db(rms(residual)):.1f} dB; peak drums {peak:.3f}, rest {residual_peak:.3f}; '
          f'onset strength of the rest {100 * flux_rest / flux_full:.0f} % of the full mix')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
