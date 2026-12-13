"""Bake board and completion effects at a shared short-term loudness (NumPy, SciPy)."""
from pathlib import Path
import wave

import numpy as np
from scipy.signal import lfilter, resample_poly


ROOT = Path(__file__).resolve().parents[1]
AUDIO = ROOT / 'Assets' / 'Resources' / 'Audio'
MASTERS = ROOT / 'Design' / 'Audio' / 'Weaving'
RATE = 32000
MASTER_RATE = 48000
# The approved C sweep at normal tension is the reference for all other cues.
SWEEP_GAIN = 10 ** (-7.2 / 20)
PLAYING_TENSION = .87
# Apply once to the complete mix after matching, including the quiet settlement
# detail. YarnScapesRuntime applies the same gain to the original music stream.
OUTPUT_GAIN_DB = 3.0
TAU = 2 * np.pi


def write(name, signal, rate):
    signal = signal * 10 ** (OUTPUT_GAIN_DB / 20)
    assert np.max(np.abs(signal)) < .7
    data = np.rint(signal * 32767).astype('<i2')
    with wave.open(str(AUDIO / (name + '.wav')), 'w') as f:
        f.setparams((data.shape[1], 2, rate, 0, 'NONE', 'NONE'))
        f.writeframes(data.tobytes())


def master(name, rate=MASTER_RATE):
    with wave.open(str(MASTERS / (name + '.wav')), 'rb') as f:
        if (f.getframerate(), f.getnchannels(), f.getsampwidth()) != (rate, 2, 2):
            raise ValueError(f'Expected stereo {rate} Hz PCM16 for {name}')
        frames = f.readframes(f.getnframes())
    return np.frombuffer(frames, dtype='<i2').reshape(-1, 2) / 32767.


def continuous_pull(yarn):
    # C starts with three slower stitches. Repeat only the steady section
    # for the full nine seconds of cruise in RegionPlayback.PlayStitches.
    step = round(.081 * MASTER_RATE)
    start = round(.732 * MASTER_RATE)
    end = start + 29 * step
    body = yarn[start:end]
    theta = np.linspace(0, np.pi / 2, step)[:, None]
    def join(tail, head):
        return tail * np.cos(theta) + head * np.sin(theta)

    # Crossfade over one stitch. The end of the audition includes silence,
    # so the game uses the live release envelope instead of that ending.
    chunks = [yarn[:end-step]]
    for _ in range(4):
        chunks.extend([join(body[-step:], body[:step]), body[step:-step]])
    out = np.concatenate(chunks)
    # Multiple overlapping routes can outlast a single long pull. Bridge
    # the wrap too, with WeavingAudio handling the initial fade from rest.
    out[:step] = join(body[-step:], out[:step])
    return out


def loudest_pass(signal, rate):
    # BS.1770 K weighting at 48 kHz. Compare the strongest 100 ms of each
    # gesture so pauses and long tails do not inflate its playback gain.
    x = resample_poly(signal, MASTER_RATE, rate, axis=0)
    x = lfilter([1.53512485958697, -2.69169618940638, 1.19839281085285],
                [1, -1.69065929318241, .73248077421585], x, axis=0)
    x = lfilter([1, -2, 1], [1, -1.99004745483398, .99007225036621], x, axis=0)
    energy = np.cumsum(np.r_[0., (x*x).sum(axis=1)])
    size = MASTER_RATE // 10
    return np.sqrt(np.max(energy[size:] - energy[:-size]) / size)


def match(signal, rate, reference):
    return signal * (reference / loudest_pass(signal, rate))


def completion(reference):
    # The 4.60 s timeline is shared with the reveal and haptics. Boundaries
    # fall in silence. Keep the 1.32 s detail relative to the other sounds.
    rate = 44100
    audio = master('woven_finish', rate)
    assert len(audio) == round(rate * 4.60)
    for start, end in [(0, .74), (.74, 1.30), (2.50, 4.60)]:
        section = audio[round(rate * start):round(rate * end)]
        section[:] = match(section, rate, reference)
    write('woven_finish', audio, rate)


def cue(seconds, notes, bright):
    # A rounded glass tone with a close pair of upper partials. The same
    # resonances go into every cue. The downward answer is shorter and darker.
    n = round(seconds * RATE)
    t = np.arange(n) / RATE
    out = np.zeros((n, 2))
    for start, midi, amplitude, life, pan in notes:
        hz = 440 * 2**((midi-69)/12)
        age = np.maximum(0, t-start)
        attack = .5 - .5*np.cos(np.pi*np.minimum(age / .017, 1))
        phase = TAU*hz*(age + .00027 * (1-np.exp(-age/.016)))
        for ratio, weight, decay, pos in ((1, 1, 1, pan), (2.004, .30, .70, -pan),
                                         (3.017, .12, .42, pan), (4.18, .047, .30, -pan)):
            part = np.sin(ratio*phase) * np.exp(-age/(life*decay))
            gain = amplitude * weight * (1 if ratio==1 else bright)
            out += (gain*attack*part)[:,None] * [1-pos, 1+pos]
    # Soft scattered reflections retain a little air as the two notes cross.
    dry = out.copy()
    for ms, gain in ((23,.12),(38,.09),(59,.07),(83,.055),(111,.036),(151,.023)):
        step = round(ms*.001*RATE)
        out[step:] += dry[:-step, ::-1]*gain
    taper = .5-.5*np.cos(np.pi*np.clip((seconds-t)/.074,0,1))
    return out*taper[:,None]


if __name__ == '__main__':
    sweep = continuous_pull(master('C')) * SWEEP_GAIN
    reference = loudest_pass(sweep, MASTER_RATE) * PLAYING_TENSION
    write('yarn_sweep', sweep, MASTER_RATE)
    write('stitch_glint', match(master('4'), MASTER_RATE, reference), MASTER_RATE)
    # B4 to G#4. Soft response on a mismatched stitch, with no alarm or buzz.
    mismatch = cue(.29, [(0,71,.90,.049,0),(.077,68,.76,.052,0)],.5)
    pick = cue(.16, [(0,76,1,.037,0)],.53)
    write('stitch_mismatch', match(mismatch, RATE, reference), RATE)
    write('spool_pick', match(pick, RATE, reference), RATE)
    completion(reference)
