"""Generate the original seamless Cloudreach wind bed with Python's standard library.

No recordings, network assets, nonstandard packages, or audio playback are used.
Run with Python 3 or Blender 4.4.3's bundled Python.
"""
from array import array
from pathlib import Path
from runpy import run_path
import hashlib
import json
import math
import random
import sys
import wave

SOURCE = Path(__file__).resolve().parent
ROOT = run_path(str(SOURCE / 'project_paths.py'))['PROJECT']
OUTPUT = ROOT / 'Assets' / 'Cloudreach' / 'Audio' / 'Resources' / 'CloudreachWind.wav'
RATE = 44100
SECONDS = 16
COUNT = RATE * SECONDS
SEED = 950503
TARGET_RMS = 0.030
PEAK_LIMIT = 0.12


def generate():
    rng = random.Random(SEED)
    noise = array('d', (rng.uniform(-1.0, 1.0) for _ in range(COUNT)))
    # Smooth wind rather than a bright full-spectrum hiss. Running the identical
    # noise period twice settles the causal filters into their periodic orbit.
    # The second period's boundary is therefore an ordinary filtered sample step.
    fast_alpha = 1.0 - math.exp(-math.tau * 520.0 / RATE)
    slow_alpha = 1.0 - math.exp(-math.tau * 48.0 / RATE)
    soften_alpha = 1.0 - math.exp(-math.tau * 720.0 / RATE)
    fast = slow = soft = 0.0
    values = array('d')
    for period in range(2):
        for i, value in enumerate(noise):
            fast += fast_alpha * (value - fast)
            slow += slow_alpha * (value - slow)
            soft += soften_alpha * ((fast - slow) - soft)
            if period == 1:
                phase = math.tau * i / COUNT
                # Integer-cycle sinusoidal envelopes also wrap continuously.
                envelope = 0.80 + 0.13 * math.sin(phase - 0.4) + 0.05 * math.sin(2.0 * phase + 1.3)
                values.append(soft * envelope)
    mean = math.fsum(values) / COUNT
    values = array('d', (value - mean for value in values))
    assert all(math.isfinite(value) for value in values)
    rms = math.sqrt(math.fsum(value * value for value in values) / COUNT)
    peak = max(abs(value) for value in values)
    gain = min(TARGET_RMS / rms, PEAK_LIMIT / peak)
    pcm = array('h', (round(value * gain * 32767.0) for value in values))
    if sys.byteorder != 'little':
        pcm.byteswap()
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUTPUT), 'wb') as writer:
        writer.setnchannels(1)
        writer.setsampwidth(2)
        writer.setframerate(RATE)
        writer.writeframes(pcm.tobytes())


def verify():
    with wave.open(str(OUTPUT), 'rb') as reader:
        assert reader.getnchannels() == 1
        assert reader.getsampwidth() == 2
        assert reader.getframerate() == RATE
        assert reader.getnframes() == COUNT
        pcm = array('h', reader.readframes(COUNT))
    if sys.byteorder != 'little':
        pcm.byteswap()
    samples = [sample / 32768.0 for sample in pcm]
    peak = max(abs(sample) for sample in samples)
    rms = math.sqrt(math.fsum(sample * sample for sample in samples) / COUNT)
    seam_step = abs(samples[0] - samples[-1])
    steps = sorted(abs(samples[i] - samples[i-1]) for i in range(1, COUNT))
    p99_step = steps[int(len(steps) * 0.99)]
    max_step = steps[-1]
    assert peak < 0.121 and max(abs(sample) for sample in pcm) < 32767
    assert seam_step <= p99_step and seam_step < 0.01
    validation = {
        'status': 'Passed',
        'generator': 'generate_audio.py',
        'seed': SEED,
        'sample_rate_hz': RATE,
        'duration_seconds': SECONDS,
        'channels': 1,
        'pcm_bits': 16,
        'sample_count': COUNT,
        'finite_samples': all(math.isfinite(sample) for sample in samples),
        'clipped_samples': sum(abs(sample) >= 32767 for sample in pcm),
        'peak_normalized': peak,
        'rms_normalized': rms,
        'peak_dbfs': 20 * math.log10(peak),
        'rms_dbfs': 20 * math.log10(rms),
        'dc_offset_normalized': math.fsum(samples) / COUNT,
        'loop_boundary_step': seam_step,
        'adjacent_sample_step_p99': p99_step,
        'adjacent_sample_step_max': max_step,
        'sha256': hashlib.sha256(OUTPUT.read_bytes()).hexdigest(),
        'file': str(OUTPUT.relative_to(ROOT)).replace('\\', '/'),
        'recommended_unity_volume': 0.08,
        'scope': 'PCM and loop-boundary analysis only; audio was not played on the device.',
    }
    (SOURCE / 'audio_validation.json').write_text(json.dumps(validation, indent=2), encoding='utf-8')
    print(json.dumps(validation, indent=2))


if __name__ == '__main__':
    generate()
    verify()
