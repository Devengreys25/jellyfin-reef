using System;
using System.IO;
using System.Linq;
using System.Threading;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Text;

// Usage: ScribeProbe <folder with whisper-cli, turbo.bin, vad.bin, mixed.wav>
//        ScribeProbe film <folder with whisper-cli, turbo.bin, vad.bin> <audio.wav> <language> <names> <out.json> [speed] [translate] [words=<list>]
//        ScribeProbe silences <folder with whisper-cli, turbo.bin, vad.bin> <audio.wav> <language> <lines.json> [words=<list>]
//        ScribeProbe short <folder with whisper-cli, turbo.bin, vad.bin> <audio.wav> <language> <lines.json> <how much is read of each>
//        ScribeProbe text
//        ScribeProbe hear <sherpa-onnx-offline> <folder of the model> <folder with audio> <audio.wav>...
if (args.Length > 0 && args[0] == "text")
{
    return TextChecks.Run() ? 0 : 1;
}

if (args.Length > 2 && args[0] == "ears")
{
    return Ears.Run(args[1], args.Skip(2).Where(a => a != "log"), args.Contains("log")) ? 0 : 1;
}

if (args.Length > 3 && args[0] == "hear")
{
    return await Ears.HearAsync(args[1], args[2], args.Skip(3).ToList()) ? 0 : 1;
}

if (args.Length > 5 && args[0] == "again")
{
    var again = await Ears.AgainAsync(args);
    Console.WriteLine(again ? "AGAIN OK" : "AGAIN FAILED");
    return again ? 0 : 1;
}

if (args.Length > 0 && args[0] == "film")
{
    return await Film.RunAsync(args);
}

if (args.Length > 0 && args[0] == "silences")
{
    return await Film.SilencesAsync(args);
}

if (args.Length > 0 && args[0] == "short")
{
    return await Film.ShortAsync(args);
}

var dir = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
var engine = new WhisperCppEngine(Path.Combine(dir, "whisper-cli"), Path.Combine(dir, "turbo.bin"), Path.Combine(dir, "vad.bin"), 4, "balanced", "cpu");
var audio = Path.Combine(dir, "mixed.wav");
var work = Path.Combine(dir, "probe");
Directory.CreateDirectory(work);

Console.WriteLine("listening...");
var heard = await Film.ListenAsync(engine, audio, "en", "Kennedy, America", work);
var words = Segmenter.Clean(heard.Words);
Console.WriteLine("=== heard, " + words.Count + " words");
Console.WriteLine(string.Join(' ', words.Select(w => w.Text)));

foreach (var (a, b) in LanguageCheck.Suspicious(words, "en"))
{
    Console.WriteLine($"suspicious {a:0.0}-{b:0.0}");
}

var check = await LanguageCheck.RunAsync(engine, audio, words, "en", "en", true, work, CancellationToken.None, m => Console.WriteLine("  " + m));
Console.WriteLine($"=== recovered {check.Recovered}, other languages: " + string.Join(", ", check.Foreign.Select(f => $"{f.Start:0.0}-{f.End:0.0} '{f.Language}'")));
var rules = new SubtitleRules();
foreach (var lang in new[] { "en", "it" })
{
    var cues = Segmenter.Build(Hallucinations.Remove(check.Words), rules, "en");
    cues = ForeignLabels.Insert(cues, check.Foreign.Select(f => (f.Start, f.End, ForeignLabels.Text(lang, f.Language))), rules);
    Console.WriteLine("=== subtitles (labels in " + lang + ")");
    Console.Write(SubtitleWriter.Srt(cues));
}

// What must hold: the French scene is marked, the English at the end is English again, and over reversed speech
// nothing is written (marked as another language, or left alone).
var end = string.Join(' ', check.Words.Where(w => w.Start > 62).Select(w => w.Text)).ToLowerInvariant();
var invented = check.Foreign.Any(f => f.Language.Length == 0 && f.Start < 46 && f.End > 40);
var overReversed = string.Join(' ', check.Words.Where(w => w.Start > 34.5 && w.Start < 44.5).Select(w => w.Text));
Console.WriteLine($"reversed speech marked as another language: {invented}, written over it: '{overReversed}'");
invented |= overReversed.Length == 0;
var ok = check.Foreign.Any(f => f.Language == "fr" && f.Start < 20 && f.End > 25) && end.Contains("country") && invented;

// A line, a minute of music, the line again: no word may stay on screen over the music.
File.Copy(Path.Combine(dir, "gap.wav"), Path.Combine(work, "gap.wav"), true);
var gapHeard = await Film.ListenAsync(engine, Path.Combine(work, "gap.wav"), "en", string.Empty, work);
foreach (var w in gapHeard.Words.Where(w => w.End - w.Start > WordTiming.LongestWord))
{
    Console.WriteLine($"  Whisper stretched '{w.Text}' over {w.Start:0.0}-{w.End:0.0}");
}

var gapCues = Segmenter.Build(Hallucinations.Remove(Segmenter.Clean(gapHeard.Words)), rules, "en");
Console.WriteLine("=== line, music, line");
Console.Write(SubtitleWriter.Srt(gapCues));
var overlaps = gapCues.Zip(gapCues.Skip(1)).Count(p => p.Second.Start < p.First.End - 0.001);
var gapOk = gapCues.All(c => c.End - c.Start <= rules.MaxDuration + 0.01) && overlaps == 0
    && gapCues.Any(c => c.Start < 11 && c.Text.Contains("country", StringComparison.OrdinalIgnoreCase))
    && gapCues.Any(c => c.Start > 70 && c.Text.Contains("country", StringComparison.OrdinalIgnoreCase));
Console.WriteLine("no subtitle over the music: " + gapOk);

// Loops and invented words, on text alone.
var loop = WordTiming.RemoveLoops("he asks why so late baba baba baba baba baba baba baba baba baba I see".Split(' ').Select((w, i) => new Word(i, i + 0.5, w)).ToList());
var loopOk = string.Join(' ', loop.Select(w => w.Text)) == "he asks why so late I see";
var tinyIt = new Vocabulary(new System.Collections.Generic.Dictionary<string, int> { ["presto"] = 900, ["corri"] = 300, ["scappa"] = 200, ["andiamo"] = 5000, ["subito"] = 4000 });
var nonsenseOk = TextLanguage.LooksForeign("Presto, corri, scappa, andiamo, subito!", "it") && !TextLanguage.LooksForeign("Presto, corri, scappa, andiamo, subito!", "it", tinyIt) && TextLanguage.LooksForeign("Zahal kaibe, rukala ikara dhikara maaika", "it", tinyIt) && TextLanguage.LooksForeign("Zahal kaibe, rukala ikara dhikara maaika", "it") && !TextLanguage.LooksForeign("Tua strada porta alla guerra.", "it") && !TextLanguage.LooksForeign("Paul e Chani vanno avanti insieme", "it");
Console.WriteLine($"loops removed: {loopOk}, invented words found: {nonsenseOk}");

// A shout right after invented speech ("Fuoco!") stays out of the stretch marked, as its own line or stuck on the end.
var tinyFire = new System.Collections.Generic.Dictionary<string, int> { ["fuoco"] = 40000, ["su"] = 300000, ["va"] = 90000, ["bene"] = 200000, ["andiamo"] = 50000 };
System.Collections.Generic.List<Word> Said(double t, string text, double p)
{
    var r = new System.Collections.Generic.List<Word>();
    foreach (var x in text.Split(' ')) { r.Add(new Word(t, t + 0.4, x, p)); t += 0.4; }
    return r;
}
bool FireKept(string invented)
{
    var w = Said(10, invented, 0.4);
    w.AddRange(Said(w[^1].End + (invented.EndsWith('.') ? 0.5 : 0), "Fuoco!", 0.9));
    w.AddRange(Said(20, "Va bene, andiamo.", 0.9));
    var fire = w.First(x => x.Text == "Fuoco!");
    var marked = LanguageCheck.Suspicious(w, "it", new Vocabulary(tinyFire));
    return marked.Count == 1 && marked.All(m => fire.Start >= m.End - 0.005);
}
var fireOk = FireKept("Fashur, fashur rikazim zelhan nahnatina zim su gondo.") && FireKept("Fashur fashur rikazim zelhan nahnatina zim su gondo");
Console.WriteLine($"shout after invented speech kept: {fireOk}");

// Names: misheard ones fixed, the words around them left alone.
var terms = new[] { "Muad'Dib", "Feyd-Rautha", "Fremen", "Bene Gesserit", "Harkonnen" };
var said = "Muadib guida i Fremen , Fade Rotha Harkonnen è una benegesserit ? fate qui . Un uomo".Split(' ').Select((w, i) => new Word(i, i + 0.5, w)).ToList();
var named = string.Join(' ', GlossaryFixer.Fix(said, terms, out _).Select(w => w.Text));
Console.WriteLine("names: " + named);
var namesOk = named == "Muad'Dib guida i Fremen , Feyd-Rautha Harkonnen è una Bene Gesserit? fate qui . Un uomo";

// Silences heard again: the second line taken out (as if the voice filter had skipped it) is found again, and
// nothing is invented over the minute of music.
var gapWords = Segmenter.Clean(gapHeard.Words);
var lastWord = gapWords.Last(w => w.Start > 70);
var missing = gapWords.Where(w => w.Start < 40 || w == lastWord).ToList();
var refill = await GapFill.RunAsync(engine, Path.Combine(work, "gap.wav"), missing, "en", false, work, CancellationToken.None, m => Console.WriteLine("  gap " + m));
var overMusic = refill.Words.Where(w => w.Start > 13 && w.Start < 69).Select(w => w.Text).ToList();
var refound = string.Join(' ', refill.Words.Where(w => w.Start > 69 && w != lastWord).Select(w => w.Text)).ToLowerInvariant();
var fillOk = overMusic.Count == 0 && refound.Contains("country", StringComparison.Ordinal);
Console.WriteLine($"=== silences heard again: {refill.Found} lines; found again: '{refound}'; over the music: '{string.Join(' ', overMusic)}' -> {fillOk}");

// Dialogue only: the line heard from a 5.1 mix with loud music around it, and from a stereo mix.
static void Ffmpeg(params string[] a)
{
    var psi = new System.Diagnostics.ProcessStartInfo("ffmpeg") { RedirectStandardError = true, UseShellExecute = false };
    foreach (var x in new[] { "-y", "-loglevel", "error" }.Concat(a))
    {
        psi.ArgumentList.Add(x);
    }

    using var p = System.Diagnostics.Process.Start(psi)!;
    var err = p.StandardError.ReadToEnd();
    p.WaitForExit();
    if (p.ExitCode != 0)
    {
        throw new InvalidOperationException("ffmpeg: " + err);
    }
}

var focusOk = true;
foreach (var (file, channels) in new[] { ("surround.wav", 6), ("stereo.wav", 2) })
{
    var src = Path.Combine(dir, file);
    var mix = Path.Combine(work, "mix-" + file);
    var focused = Path.Combine(work, "focus-" + file);
    Ffmpeg("-i", src, "-ac", "1", "-ar", "16000", "-c:a", "pcm_s16le", mix);
    try
    {
        Ffmpeg("-i", src, "-af", AudioFocus.Filter(channels)!, "-ac", "1", "-ar", "16000", "-c:a", "pcm_s16le", focused);
    }
    catch (InvalidOperationException e) when (e.Message.Contains("No such filter", StringComparison.Ordinal))
    {
        // Older ffmpeg (Jellyfin's own has it): Scribe falls back to the whole mix there.
        Console.WriteLine($"=== {file}: this ffmpeg has no such filter, Scribe would listen to the whole mix");
        continue;
    }

    var silent = AudioFocus.AlmostSilent(WavAudio.Energy(focused, WavAudio.Read(focused)));
    var heardMix = await Film.ListenAsync(engine, mix, "en", string.Empty, work);
    var heardFocus = await Film.ListenAsync(engine, focused, "en", string.Empty, work);
    string Say(Transcript t) => string.Join(' ', t.Words.Select(w => w.Text)) + $"  (p={(t.Words.Count > 0 ? t.Words.Average(w => w.P) : 0):0.00})";
    Console.WriteLine($"=== {file}\n  whole mix:     {Say(heardMix)}\n  dialogue only: {Say(heardFocus)}");
    var got = string.Join(' ', heardFocus.Words.Select(w => w.Text)).ToLowerInvariant();
    var okHere = !silent && got.Contains("ask not what your country", StringComparison.Ordinal) && got.Contains("for your country", StringComparison.Ordinal);
    Console.WriteLine($"  dialogue heard clearly: {okHere}");
    focusOk &= okHere;
}

// Spelling: a letter wrong in an unsure word is fixed; names, sure words, capitals and endings are left alone.
var counts = new System.Collections.Generic.Dictionary<string, int> { ["veleno"] = 5942, ["lusingata"] = 707, ["reverendo"] = 900, ["reverenda"] = 800, ["acqua"] = 9000 };
var spelt = "il vileno e lusingata reverende Vileno dell'acqua".Split(' ').Select((w, i) => new Word(i, i + 0.5, w, i == 0 ? 0.95 : 0.5)).ToList();
spelt.Insert(0, new Word(-1, -0.5, "vileno", 0.95));
var spellOut = string.Join(' ', SpellFix.Fix(spelt, counts, new[] { "Chani" }, out var spellN).Select(w => w.Text));
Console.WriteLine($"spelling: {spellOut} ({spellN} fixed)");
var spellOk = spellOut == "vileno il veleno e lusingata reverende Vileno dell'acqua" && spellN == 1;

// Stray pieces join their sentence; a capitalised word that is no word of the language may be a misheard name;
// two words heard as one are split only between common words; a short line with no real word is foreign.
System.Collections.Generic.List<Word> Line(double t, string text)
{
    var r = new System.Collections.Generic.List<Word>();
    foreach (var x in text.Split(' ')) { r.Add(new Word(t, t + 0.3, x, 0.9)); t += 0.35; }
    return r;
}
var stray = Line(10, "Ci vuole un profeta"); stray.AddRange(Line(19, "per vedere")); stray.AddRange(Line(30, "Vieni qui.")); stray.AddRange(Line(36, "Sì."));
var strayCues = Segmenter.Build(stray, rules, "it");
var tinyWords = new System.Collections.Generic.Dictionary<string, int> { ["gianni"] = 900, ["perché"] = 90000, ["non"] = 500000, ["vieni"] = 20000, ["qui"] = 90000 };
var names = string.Join(' ', GlossaryFixer.Fix(new[] { new Word(0, 1, "Cianni,", 0.9), new Word(1, 2, "Gianni.", 0.9) }, new[] { "Chani" }, out _, new Vocabulary(tinyWords)).Select(w => w.Text));
var split = SpellFix.Split("perchénon", tinyWords);
var wordsOk = strayCues.Count == 3 && strayCues[0].Text.Contains("per vedere", StringComparison.Ordinal)
    && names == "Chani, Gianni." && split is ("perché", "non")
    && TextLanguage.LooksForeign("Fashoor rikazim", "it", new Vocabulary(tinyWords)) && !TextLanguage.LooksForeign("Vieni qui", "it", new Vocabulary(tinyWords)) && !TextLanguage.LooksForeign("Paul Muadib Usul", "it", new Vocabulary(tinyWords));
Console.WriteLine($"stray pieces, names, glued words, short foreign lines: {wordsOk} ({strayCues.Count} cues, names '{names}', split {split})");

// Timing: subtitles 2.5 s early against the voice are found and moved back; a word placed over silence goes back.
var syncRnd = new Random(7);
var truthCues = new System.Collections.Generic.List<Cue>();
for (double t = 30; t < 3000; t += 4 + (syncRnd.NextDouble() * 6)) { truthCues.Add(new Cue { Start = t, End = t + 1.5 + (syncRnd.NextDouble() * 2), Lines = new() { "x" } }); }
var syncEnergy = new float[31000];
for (var i = 0; i < syncEnergy.Length; i++) { syncEnergy[i] = (float)(0.003 + (syncRnd.NextDouble() * 0.01)); }
foreach (var cue in truthCues) { for (var i = (int)(cue.Start * 10); i < (int)(cue.End * 10) && i < syncEnergy.Length; i++) { syncEnergy[i] = (float)(0.05 + (syncRnd.NextDouble() * 0.1)); } }
var early = truthCues.Select(cue => new Cue { Start = cue.Start - 2.5, End = cue.End - 2.5, Lines = cue.Lines }).ToList();
var sync = SyncFix.Find(early, syncEnergy);
var inStep = SyncFix.Find(truthCues, syncEnergy);
var syncOk = sync.Sure && Math.Abs(sync.Shift - 2.5) < 0.15 && !inStep.Sure;
Console.WriteLine($"timing: shift found {sync.Shift:0.00} s (sure {sync.Sure}), in-step subtitles left alone: {!inStep.Sure} -> {syncOk}");

// Windows: voices put in whole stretches, words given back to the stretch they were said in, echoes out.
var voiceRnd = new Random(5);
var voices = new System.Collections.Generic.List<Stretch>();
for (double t = 10; t < 3000;)
{
    var d = voiceRnd.NextDouble() < 0.03 ? 40 : 0.4 + (voiceRnd.NextDouble() * 5);
    voices.Add(new Stretch(t, t + d));
    t += d + (voiceRnd.NextDouble() < 0.8 ? 0.15 + (voiceRnd.NextDouble() * 0.8) : voiceRnd.NextDouble() * 20);
}

var stretches = VoiceWindows.Stretches(voices, 3010);
var packed = VoiceWindows.Windows(stretches);
var whole = stretches.Zip(stretches.Skip(1)).All(p => p.Second.Start >= p.First.End - 1e-9)
    && voices.Where(v => v.Length <= VoiceWindows.Longest).All(v => stretches.Any(s => s.Start <= v.Start + 1e-6 && s.End >= v.End - 1e-6))
    && packed.All(w => w.Sum(s => s.Length) + ((w.Count - 1) * VoiceWindows.Between) <= 30) && packed.Sum(w => w.Count) == stretches.Count;
string Back(params (double At, string Text)[] said) => string.Join(' ', VoiceWindows.Back(said.Select(x => new Word(x.At, x.At + 0.4, x.Text)).ToList(), [new Stretch(100, 105), new Stretch(300, 306)]).Select(w => (w.Start < 200 ? "a:" : "b:") + w.Text));
var backOk = Back((3, "my"), (3.5, "robot"), (5.9, "hand?"), (6.4, "Listen"), (7, "Celia.")) == "a:my a:robot a:hand? b:Listen b:Celia."
    && Back((3.5, "abort."), (4.7, "The"), (5.2, "world's"), (6.4, "changed.")) == "a:abort. b:The b:world's b:changed."
    && Back((3, "Ecco."), (3.5, "quando"), (6.4, "tornerai"), (7, "casa.")) == "a:Ecco. a:quando b:tornerai b:casa.";
var echo = "Il latino è usato nelle funzioni religiose.".Split(' ');
var twice = echo.Select((w, i) => new Word(i * 0.5, (i + 1) * 0.5, w)).Concat(echo.Select(w => new Word(3.6, 3.62, w))).ToList();
var saidTwice = echo.Select((w, i) => new Word(i * 0.5, (i + 1) * 0.5, w)).Concat(echo.Select((w, i) => new Word(5 + (i * 0.5), 5.5 + (i * 0.5), w))).ToList();
var echoOk = Segmenter.Clean(twice).Count == echo.Length && Segmenter.Clean(saidTwice).Count == echo.Length * 2;
string Kept(double step, double p, params string[] lines) => string.Join(' ', Hallucinations.Remove(lines.SelectMany((l, i) => l.Split(' ').Select((w, k) => new Word((i * step) + (k * 0.3), (i * step) + (k * 0.3) + 0.3, w, p))).ToList()).Select(w => w.Text));
echoOk &= Kept(1, 0.95, "No!", "No!", "No!") == "No! No! No!" && Kept(1, 0.6, "No!", "No!", "No!") == "No! No!"
    && Kept(3, 0.95, "Non lo so più.", "Non lo so più.", "Non lo so più.") == "Non lo so più. Non lo so più." && Kept(40, 0.95, "Non lo so.", "Non lo so.", "Non lo so.") == "Non lo so. Non lo so. Non lo so.";
System.Collections.Generic.List<Word> Heard(double t, double wait, string text, double p = 0.95) => text.Split(' ').Select((w, i) => new Word(t + (i * 0.3) + (i >= 5 ? wait : 0), t + (i * 0.3) + 0.3 + (i >= 5 ? wait : 0), w, p)).ToList();
string InGap(double wait, string text) => string.Join(' ', GapFill.Keep(Heard(10, wait, text)).Select(w => w.Text));
echoOk &= InGap(14, "a tutti i nostri spettatori e i nostri spettatori") == string.Empty && InGap(0, "Grazie ai nostri spettatori.") == string.Empty && InGap(0, "Attento, dietro di te!") == "Attento, dietro di te!"
    && Hallucinations.Remove(Heard(10, 0, "Andiamo.").Concat(Heard(40, 0, "Grazie a tutti.", 0.8)).Concat(Heard(80, 0, "Eccolo.")).ToList()).Count == 2
    && Hallucinations.Remove(Heard(10, 0, "Andiamo.").Concat(Heard(12, 0, "Grazie a tutti.", 0.8)).ToList()).Count == 4;
echoOk &= GapFill.Agreement(Heard(0, 0, "Captain, we have to abort!"), Heard(0, 0, "Captain we have to abort.")) > 0.99 && GapFill.Agreement(Heard(0, 0, "I don't know."), Heard(0, 0, "Come on, let's go!")) < 0.1;
var labelled = new FilmVoices([], [new("en", 0.95), new("en", 0.9), new("en", 0.8), new("it", 0.6)]);
var languageOk = labelled.Language("it") == "en" && new FilmVoices([], [new("en", 0.95), new("it", 0.9), new("it", 0.8)]).Language("it") == "it" && labelled.Language(null) == "en";
var windowsOk = whole && backOk && echoOk && languageOk;
Console.WriteLine($"windows: whole stretches {whole} ({stretches.Count} in {packed.Count} windows), words in their place {backOk}, echoes out {echoOk}, language {languageOk} -> {windowsOk}");

// Downloads: the expected file is kept, a changed one is refused and leaves nothing behind.
var download = Path.Combine(work, "download.bin");
var bytes = System.Text.Encoding.UTF8.GetBytes("the engine");
var sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
await EngineFiles.SaveAsync(new MemoryStream(bytes), download, sha, null, CancellationToken.None);
var kept = File.Exists(download);
File.Delete(download);
var refused = false;
try
{
    await EngineFiles.SaveAsync(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("another engine")), download, sha, null, CancellationToken.None);
}
catch (InvalidDataException)
{
    refused = !File.Exists(download) && !File.Exists(download + ".part");
}

var downloadsOk = kept && refused;
Console.WriteLine($"downloads: the right file kept {kept}, a changed one refused {refused} -> {downloadsOk}");

ok = TextChecks.Run() && ok && downloadsOk && windowsOk && gapOk && fillOk && wordsOk && syncOk && loopOk && nonsenseOk && fireOk && namesOk && focusOk && spellOk;
Console.WriteLine(ok ? "PROBE OK" : "PROBE FAILED");
return ok ? 0 : 1;
