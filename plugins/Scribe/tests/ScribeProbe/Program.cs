using System;
using System.IO;
using System.Linq;
using System.Threading;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Text;

// Usage: ScribeProbe <folder with whisper-cli, turbo.bin, vad.bin, mixed.wav>
var dir = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
var engine = new WhisperCppEngine(Path.Combine(dir, "whisper-cli"), Path.Combine(dir, "turbo.bin"), Path.Combine(dir, "vad.bin"), 4, "balanced", "cpu");
var audio = Path.Combine(dir, "mixed.wav");
var work = Path.Combine(dir, "probe");
Directory.CreateDirectory(work);
File.Copy(audio, Path.Combine(work, "piece.wav"), true);

Console.WriteLine("listening...");
var heard = await engine.TranscribeAsync(Path.Combine(work, "piece.wav"), "en", "Kennedy, America", false, null, CancellationToken.None);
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

// What must hold: the French scene is marked, and the English at the end is English again.
var end = string.Join(' ', check.Words.Where(w => w.Start > 62).Select(w => w.Text)).ToLowerInvariant();
var invented = check.Foreign.Any(f => f.Language.Length == 0 && f.Start < 46 && f.End > 40);
Console.WriteLine("reversed speech marked as another language: " + invented);
var ok = check.Foreign.Any(f => f.Language == "fr" && f.Start < 20 && f.End > 25) && end.Contains("country") && invented;

// A line, a minute of music, the line again: no word may stay on screen over the music.
File.Copy(Path.Combine(dir, "gap.wav"), Path.Combine(work, "gap.wav"), true);
var gapHeard = await engine.TranscribeAsync(Path.Combine(work, "gap.wav"), "en", string.Empty, false, null, CancellationToken.None);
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
var nonsenseOk = TextLanguage.LooksForeign("Zahal kaibe, rukala ikara dhikara maaika", "it") && !TextLanguage.LooksForeign("Tua strada porta alla guerra.", "it") && !TextLanguage.LooksForeign("Paul e Chani vanno avanti insieme", "it");
Console.WriteLine($"loops removed: {loopOk}, invented words found: {nonsenseOk}");

// Names: misheard ones fixed, the words around them left alone.
var terms = new[] { "Muad'Dib", "Feyd-Rautha", "Fremen", "Bene Gesserit", "Harkonnen" };
var said = "Muadib guida i Fremen , Fade Rotha Harkonnen è una benegesserit ? fate qui . Un uomo".Split(' ').Select((w, i) => new Word(i, i + 0.5, w)).ToList();
var named = string.Join(' ', GlossaryFixer.Fix(said, terms, out _).Select(w => w.Text));
Console.WriteLine("names: " + named);
var namesOk = named == "Muad'Dib guida i Fremen , Feyd-Rautha Harkonnen è una Bene Gesserit ? fate qui . Un uomo";

ok = ok && gapOk && loopOk && nonsenseOk && namesOk;
Console.WriteLine(ok ? "PROBE OK" : "PROBE FAILED");
return ok ? 0 : 1;
