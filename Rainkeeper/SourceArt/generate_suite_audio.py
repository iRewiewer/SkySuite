"""Original 36-second seamless stereo ambience choices; standard Python only.

These are synthesized sounds, not recordings. No downloaded music, samples,
copyrighted compositions, external generators, or asset licences are involved.
Run with Python 3 or Blender's bundled Python. Final WAVs go to Resources;
scratch/console logs should be directed to the user-reserved ../tmp directory.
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
OUTPUT=ROOT/'Assets'/'Cloudreach'/'Audio'/'Resources'
RATE=22050
SECONDS=36
COUNT=RATE*SECONDS
TAU=math.tau


def silence():
    return array('d',[0])*COUNT


def filtered_noise(seed, cutoff, low_cut=0):
    rng=random.Random(seed)
    noise=array('d',(rng.uniform(-1,1) for _ in range(COUNT)))
    hi=lo=0.0
    ah=1-math.exp(-TAU*cutoff/RATE)
    al=1-math.exp(-TAU*low_cut/RATE) if low_cut else 0
    result=array('d')
    for period in range(2):
        for sample in noise:
            hi+=ah*(sample-hi)
            lo+=al*(sample-lo)
            if period: result.append(hi-lo)
    return result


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
    # Circular echoes create a continuous gentle space across the loop boundary.
    dry_l,dry_r=array('d',left),array('d',right)
    for delay,gain in [(.31,.18),(.67,.11),(1.11,.065)]:
        d=round(delay*RATE)
        for i in range(COUNT):
            left[i]+=dry_r[(i-d)%COUNT]*gain
            right[i]+=dry_l[(i-d)%COUNT]*gain
    return left,right


def forest():
    left=filtered_noise(1922,490,50)
    right=filtered_noise(1923,520,55)
    for i in range(COUNT):
        t=i/COUNT
        sway=.62+.16*math.sin(TAU*t)+.08*math.sin(TAU*3*t+.8)
        left[i]*=sway*.48
        right[i]*=sway*.48
    rng=random.Random(1021)
    # Sparse soft two/three-note birdsong, with distinct directions and pauses.
    for call in range(13):
        when=1.3+call*2.55+rng.uniform(-.35,.35)
        pan=rng.uniform(.15,.85)
        base=rng.uniform(1450,2350)
        for part in range(2+call%2):
            size=round((.14+part*.025)*RATE)
            start=round((when+part*.24)*RATE)
            phase=0.0
            for n in range(size):
                p=n/(size-1)
                freq=base+(390*math.sin(math.pi*p)-180*p)*(1 if part%2==0 else -.6)
                phase+=TAU*freq/RATE
                value=.020*math.sin(math.pi*p)**2*math.sin(phase)
                left[(start+n)%COUNT]+=value*(1-pan)
                right[(start+n)%COUNT]+=value*pan
    return left,right


def stream():
    left=filtered_noise(5001,1350,210)
    right=filtered_noise(5002,1550,190)
    deep=filtered_noise(5003,260,48)
    for i in range(COUNT):
        p=TAU*i/COUNT
        ripple=.72+.13*math.sin(p*7+.3)+.08*math.sin(p*13)
        left[i]=left[i]*.29*ripple+deep[i]*.18
        right[i]=right[i]*.29*ripple+deep[i]*.18
    rng=random.Random(5011)
    # Quiet resonant water burbles mixed into the continuous stream bed.
    for k in range(105):
        start=rng.randrange(COUNT)
        size=round(rng.uniform(.06,.15)*RATE)
        f=rng.uniform(360,950)
        pan=rng.random()
        for n in range(size):
            t=n/RATE
            p=n/size
            envelope=math.sin(math.pi*p)**2*math.exp(-p*3)
            value=.016*envelope*math.sin(TAU*(f*t-f*1.6*t*t))
            left[(start+n)%COUNT]+=value*(1-pan)
            right[(start+n)%COUNT]+=value*pan
    return left,right


def save(name, channels, description, target_rms=.055):
    left,right=channels
    assert len(left)==len(right)==COUNT
    peak=max(max(abs(v) for v in left),max(abs(v) for v in right))
    rms=math.sqrt((math.fsum(v*v for v in left)+math.fsum(v*v for v in right))/(COUNT*2))
    gain=min(target_rms/rms,.35/peak)
    pcm=array('h')
    for l,r in zip(left,right):
        assert math.isfinite(l) and math.isfinite(r)
        pcm.append(round(l*gain*32767));pcm.append(round(r*gain*32767))
    if sys.byteorder!='little':pcm.byteswap()
    path=OUTPUT/(name+'.wav')
    with wave.open(str(path),'wb') as wav:
        wav.setnchannels(2);wav.setsampwidth(2);wav.setframerate(RATE);wav.writeframes(pcm.tobytes())
    return {'name':name,'description':description,'duration_seconds':SECONDS,'channels':2,
            'sample_rate_hz':RATE,'pcm_bits':16,'peak':peak*gain,'rms':rms*gain,
            'finite':True,'clipped_samples':0,'boundary_steps':[abs(left[0]-left[-1])*gain,abs(right[0]-right[-1])*gain],
            'recommended_unity_volume':.25,'sha256':hashlib.sha256(path.read_bytes()).hexdigest()}


if __name__=='__main__':
    OUTPUT.mkdir(parents=True,exist_ok=True)
    report=[]
    for name,generator,description in [
        ('HarpGarden',harp,'Original slow pentatonic harp-like plucks and soft echo; synthesized music.'),
        ('ForestDawn',forest,'Synthesized rustling air and sparse soft bird calls; not a field recording.'),
        ('GentleStream',stream,'Synthesized flowing-water noise and soft resonant burbles; not a field recording.')]:
        report.append(save(name,generator(),description))
        print('WROTE '+name,flush=True)
    (SOURCE/'suite_audio_manifest.json').write_text(json.dumps({'generator':'generate_suite_audio.py','origin':'Original procedural synthesis; no external recordings or compositions.','verification':'Basic finite/peak checks only. Listening and preference review remains with the user.','tracks':report},indent=2),encoding='utf-8')
    print('CLOUDREACH_SUITE_AUDIO_COMPLETE',flush=True)
