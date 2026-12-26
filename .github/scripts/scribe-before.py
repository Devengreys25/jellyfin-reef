#!/usr/bin/env python3
"""What can be done to the sound before an engine hears it? The scenes of scribe-stereo.py, first as Scribe hears them today
(AudioFocus.cs), then with one thing more: the voices brought to one level, the noise taken out by a small network, the voice
pulled out of the music. Whisper and Parakeet hear each, and the words they get wrong are counted, with what it costs in time.
  scribe-before.py whisper-cli model.bin parakeet-folder models-folder way [way ...]
A cleaner sound to our ear isn't always one an engine hears better: it learnt from sound with noise in it."""
import importlib.util, json, os, subprocess, sys, time
import numpy as np
import soundfile as sf

models, ways = sys.argv[4], sys.argv[5:]
sys.argv = [sys.argv[0], sys.argv[1], sys.argv[2], "", sys.argv[3]]
spec = importlib.util.spec_from_file_location("ear", os.path.join(os.path.dirname(__file__), "scribe-second-ear.py"))
ear = importlib.util.module_from_spec(spec)
spec.loader.exec_module(ear)
stereo, RATE = ear.stereo, ear.RATE
CORES = os.cpu_count()


def ffmpeg(source, filters, path, rate=RATE, channels=1):
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", source, "-filter_complex", filters, "-ac", str(channels), "-ar", str(rate), "-c:a", "pcm_f32le", path], check=True)
    return sf.read(path, dtype="float32", always_2d=channels > 1)[0]


def cleaner(name):
    import sherpa_onnx as s
    path = f"{models}/{name}.onnx"
    model = s.OfflineSpeechDenoiserModelConfig(num_threads=CORES, provider="cpu", debug=False)
    if name.startswith("gtcrn"):
        model.gtcrn = s.OfflineSpeechDenoiserGtcrnModelConfig(model=path)
    else:
        model.dpdfnet = s.OfflineSpeechDenoiserDpdfNetModelConfig(model=path)
    net = s.OfflineSpeechDenoiser(s.OfflineSpeechDenoiserConfig(model=model))

    def clean(scene):
        a = ffmpeg(scene + ".wav", stereo.FOCUS, "a.wav")
        b = np.array(net(a, RATE).samples, np.float32)
        return a, np.pad(b, (0, max(0, len(a) - len(b))))[:len(a)]
    return clean


def separator(name):
    import sherpa_onnx as s
    model = s.OfflineSourceSeparationModelConfig(num_threads=CORES, provider="cpu", debug=False)
    if name == "spleeter":
        at = f"{models}/sherpa-onnx-spleeter-2stems"
        model.spleeter = s.OfflineSourceSeparationSpleeterModelConfig(vocals=at + "/vocals.onnx", accompaniment=at + "/accompaniment.onnx")
    else:
        model.uvr = s.OfflineSourceSeparationUvrModelConfig(model=f"{models}/{name}.onnx")
    net = s.OfflineSourceSeparation(s.OfflineSourceSeparationConfig(model=model))

    def clean(scene):
        a = ffmpeg(scene + ".wav", stereo.FOCUS, "a.wav")
        both = ffmpeg(scene + ".wav", "anull", "b.wav", 44100, 2)
        out = []
        for k in range(0, len(both), 44100 * 60):  # a minute at a time: the memory it takes grows with the length
            part = net.process(sample_rate=44100, samples=np.ascontiguousarray(both[k:k + 44100 * 60].T))
            voice = np.array(part.stems[0].data, np.float32).T[:44100 * 60]
            out.append(np.where(np.abs(voice) > 1.5, 0, voice))  # a handful of samples at the edges come out in the tens
        sf.write("v.wav", np.concatenate(out), 44100, subtype="FLOAT")
        b = ffmpeg("v.wav", stereo.MIX, "v16.wav")
        return a, np.pad(b, (0, max(0, len(a) - len(b))))[:len(a)]
    return clean


FILTERS = {
    "today": "", "level": ",dynaudnorm=f=250:g=11:p=0.8:m=16", "level-slow": ",dynaudnorm=f=500:g=31:p=0.8:m=10", "speech": ",speechnorm=e=12:c=2:p=0.8",
    "high": ",highpass=f=90", "squeeze": ",acompressor=threshold=0.03:ratio=4:attack=5:release=250:makeup=4",
}


def main():
    ears = {"turbo": ear.whisper(ear.turbo, 3), "parakeet": ear.parakeet}
    for way in ways:
        name, _, half = way.partition("+")
        clean = None if name in FILTERS else separator(name) if name in ("spleeter",) or name.startswith("UVR") else cleaner(name)
        for scene in ("table", "battle", "crowd", "uneven"):
            ref = json.load(open(scene + ".json", encoding="utf-8"))
            start = time.time()
            if clean is None:
                sound = ffmpeg(scene + ".wav", stereo.FOCUS + FILTERS[name], "a.wav")
            else:
                a, b = clean(scene)
                sound = (a + b) / 2 if half else b
            cost = (time.time() - start) / (len(sound) / RATE)
            windows = [[]]
            for r in ref:
                if windows[-1] and r[1] - windows[-1][0][0] > 28:
                    windows.append([])
                windows[-1].append(r)
            files = []
            for k, w in enumerate(windows):
                files.append(f"{scene}{k}.wav")
                sf.write(files[-1], np.clip(sound[int(max(0, w[0][0] - 0.3) * RATE):int((w[-1][1] + 0.3) * RATE)], -1, 1), RATE, subtype="PCM_16")
            said = [stereo.plain(" ".join(r[2] for r in w)) for w in windows]
            for engine, hear in ears.items():
                total = [0, 0, 0, 0]
                for s, h in zip(said, hear(files)):
                    total = [x + y for x, y in zip(total, stereo.wrong(s, stereo.plain(" ".join(w[0] for w in h))))]
                print(f"== {way:18s} {scene:7s} {engine:9s} {total[0]:4d} of {sum(map(len, said))} words wrong: {total[1]} changed, {total[2]} lost, {total[3]} added; the sound took {cost:.3f} s a second", flush=True)


if __name__ == "__main__":
    main()
