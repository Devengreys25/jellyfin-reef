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
Console.WriteLine(ok ? "PROBE OK" : "PROBE FAILED");
return ok ? 0 : 1;
