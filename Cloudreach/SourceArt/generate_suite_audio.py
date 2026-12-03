"""Regenerate Harp Garden or prepare offline loops from licensed source MP3s."""
import argparse
from array import array
from dataclasses import dataclass
from pathlib import Path
import hashlib
import json
import math
import subprocess
import sys
import wave

ROOT=Path(__file__).resolve().parents[1]
OUTPUT=ROOT/'Assets'/'Cloudreach'/'Audio'/'Resources'
RATE=22050
SECONDS=36
COUNT=RATE*SECONDS
TAU=math.tau


@dataclass(frozen=True)
class SourceTrack:
    resource: str
    title: str
    source: str
    source_sha256: str
    start: float
    end: float
    overlap: float


SOURCE_TRACKS = (
    SourceTrack(
        'KalimbaRelaxation', 'Kalimba Relaxation Music',
        'https://incompetech.com/music/royalty-free/index.html?Search=Search&isrc=USUAN1900039',
        '96e24b49f4da2956bb626f1d7465b7cd7a0dc1e35565870c001e850b2140c6a0',
        8.0, 80.0, 3.2,
    ),
    SourceTrack(
        'MeditationImpromptu01', 'Meditation Impromptu 01',
        'https://www.incompetech.com/music/royalty-free/index.html?isrc=USUAN1100163',
        'ac1332a12fe020cbeee206c7f33a82e29109d5ce63636e3302454e3bdfc36187',
        1.8, 76.0, 3.0,
    ),
)


def silence():
    return array('d',[0])*COUNT


def add_note(values, when, pitch, strength, length=5.7, soft=False):
    start=round(when*RATE)
    size=round(length*RATE)
    for n in range(size):
        t=n/RATE
        attack=1-math.exp(-t/(.026 if soft else .009))
        tail=min(1,(length-t)/.50)
        envelope=attack*math.exp(-t/(1.55 if soft else 1.05))*tail
        # Harp-like pluck with rapidly softening upper partials.
        sound=math.sin(TAU*pitch*t)
        sound+=.27*math.exp(-t*2.1)*math.sin(TAU*pitch*2*t)
        sound+=.12*math.exp(-t*3.4)*math.sin(TAU*pitch*3*t)
        sound+=.045*math.exp(-t*5)*math.sin(TAU*pitch*4*t)
        values[(start+n)%COUNT]+=strength*envelope*sound


def harp():
    left,right=silence(),silence()
    # Original slow pentatonic phrase, repeated only by the 36-second loop.
    midi=[60,67,72,76,69,64,67,74,79,72,69,64,60,67,76,74,69,67]
    for i,note in enumerate(midi):
        pitch=440*2**((note-69)/12)
        pan=.25+.5*((i%4)/3)
        add_note(left,i*2,pitch,.21*(1-pan),soft=True)
        add_note(right,i*2,pitch,.21*pan,soft=True)
        if i%3==0:
            add_note(left,i*2, pitch*.5,.045,length=6.5,soft=True)
            add_note(right,i*2, pitch*.5,.045,length=6.5,soft=True)
    return circular_echoes(left, right, ((.31, .18), (.67, .11), (1.11, .065)))


def circular_echoes(left, right, taps):
    # Circular echoes carry the decay across the loop boundary.
    dry_left, dry_right = array('d', left), array('d', right)
    for delay, gain in taps:
        offset = round(delay * RATE)
        for i in range(COUNT):
            left[i] += dry_right[(i - offset) % COUNT] * gain
            right[i] += dry_left[(i - offset) % COUNT] * gain
    return left, right


def write_pcm(path, pcm):
    if sys.byteorder != 'little':
        pcm.byteswap()
    with wave.open(str(path), 'wb') as wav:
        wav.setnchannels(2)
        wav.setsampwidth(2)
        wav.setframerate(RATE)
        wav.writeframes(pcm.tobytes())


def save_harp(output):
    channels = harp()
    left,right=channels
    assert len(left)==len(right)==COUNT
    peak=max(max(abs(v) for v in left),max(abs(v) for v in right))
    rms=math.sqrt((math.fsum(v*v for v in left)+math.fsum(v*v for v in right))/(COUNT*2))
    gain=min(.055/rms,.35/peak)
    pcm=array('h')
    for l,r in zip(left,right):
        assert math.isfinite(l) and math.isfinite(r)
        pcm.append(round(l*gain*32767));pcm.append(round(r*gain*32767))
    write_pcm(output / 'HarpGarden.wav', pcm)


def prepare_licensed_loop(track, source_dir, output):
    source = source_dir / (track.resource + '.mp3')
    if hashlib.sha256(source.read_bytes()).hexdigest() != track.source_sha256:
        raise ValueError(f'{source} does not match the verified artist download')

    duration = track.end - track.start
    decoded = subprocess.check_output([
        'ffmpeg', '-v', 'error', '-ss', str(track.start), '-i', str(source), '-t', str(duration),
        '-af', 'acompressor=threshold=0.09:ratio=3:attack=2:release=140:detection=peak',
        '-ar', str(RATE), '-ac', '2', '-f', 'f32le', '-',
    ])
    samples = array('f')
    samples.frombytes(decoded)
    if sys.byteorder != 'little':
        samples.byteswap()
    if len(samples) != round(duration * RATE) * 2:
        raise ValueError(f'{source} did not decode to the expected frame count')

    overlap_frames = round(track.overlap * RATE)
    tail_start = len(samples) - 2 * overlap_frames
    loop = samples[2 * overlap_frames:tail_start]
    # At the wrap, the crossfaded tail has already reached the opening phrase.
    for frame in range(overlap_frames):
        phase = math.pi * 0.5 * frame / (overlap_frames - 1)
        tail_gain, head_gain = math.cos(phase), math.sin(phase)
        for channel in range(2):
            index = 2 * frame + channel
            loop.append(samples[tail_start + index] * tail_gain + samples[index] * head_gain)

    peak = max(map(abs, loop))
    rms = math.sqrt(math.fsum(sample * sample for sample in loop) / len(loop))
    gain = min(.043 / rms, .32 / peak)
    pcm = array('h', (round(sample * gain * 32767) for sample in loop))
    write_pcm(output / (track.resource + '.wav'), pcm)


def describe_pcm(path):
    with wave.open(str(path), 'rb') as wav:
        if (wav.getnchannels(), wav.getsampwidth(), wav.getframerate()) != (2, 2, RATE):
            raise ValueError(f'Unexpected PCM format for {path}')
        frames = wav.getnframes()
        pcm = array('h')
        pcm.frombytes(wav.readframes(frames))
    if sys.byteorder != 'little':
        pcm.byteswap()
    return {
        'name': path.stem,
        'duration_seconds': frames / RATE,
        'channels': 2,
        'sample_rate_hz': RATE,
        'pcm_bits': 16,
        'peak': max(map(abs, pcm)) / 32768,
        'rms': math.sqrt(math.fsum(value * value for value in pcm) / len(pcm)) / 32768,
        'clipped_samples': sum(value in (-32768, 32767) for value in pcm),
        'boundary_steps': [abs(pcm[channel] - pcm[-2 + channel]) / 32768 for channel in range(2)],
        'sha256': hashlib.sha256(path.read_bytes()).hexdigest(),
    }


def write_manifest(output, manifest):
    tracks = [describe_pcm(output / 'HarpGarden.wav') | {
        'title': 'Harp Garden', 'origin': 'Original procedural synthesis',
    }]
    for track in SOURCE_TRACKS:
        tracks.append(describe_pcm(output / (track.resource + '.wav')) | {
            'title': track.title,
            'artist': 'Kevin MacLeod (incompetech.com)',
            'source': track.source,
            'source_sha256': track.source_sha256,
            'license': 'https://creativecommons.org/licenses/by/4.0/',
            'excerpt_seconds': [track.start, track.end],
            'overlap_seconds': track.overlap,
        })
    manifest.write_text(json.dumps({'tracks': tracks}, indent=2) + '\n', encoding='utf-8')


def generate_suite(output, manifest, source_dir=None):
    output.mkdir(parents=True, exist_ok=True)
    if source_dir is None:
        save_harp(output)
    else:
        for track in SOURCE_TRACKS:
            prepare_licensed_loop(track, source_dir, output)
    write_manifest(output, manifest)


def source_directory():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--licensed-sources', type=Path, help='Directory containing the verified artist MP3s')
    return parser.parse_args().licensed_sources


if __name__ == '__main__':
    generate_suite(OUTPUT, ROOT / 'SourceArt' / 'suite_audio_manifest.json', source_directory())
