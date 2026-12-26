using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Text;

/// <summary>Two engines on the same scenes ("DATA" lines of scribe-second-ear.py), alone and put together as Scribe does:
/// "ScribeProbe ears words.txt data..." counts the words each gets wrong ("words.phrases" beside the list: which words go together). Together they must get fewer wrong than either.</summary>
public static class Ears
{
    /// <summary>The second engine as Scribe runs it, on real files; the second time from what it remembers.</summary>
    /// <param name="program">sherpa-onnx-offline.</param>
    /// <param name="model">The folder of the model.</param>
    /// <param name="rest">The folder of the audio, then the files.</param>
    /// <returns>Whether it heard something in each, and the same from memory.</returns>
    public static async Task<bool> HearAsync(string program, string model, List<string> rest)
    {
        var folder = Path.GetFullPath(rest[0]);
        var files = rest.Skip(1).ToList();
        var kept = Path.Combine(Path.GetTempPath(), "ears-" + Guid.NewGuid().ToString("N") + ".json");
        var engine = new ParakeetEngine(program, model, 0);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var heard = await engine.HearAsync(folder, files, "it", new ClipMemory(kept), new Straight<double>(p => Console.WriteLine($"  {p:0%} after {watch.Elapsed.TotalSeconds:0.0} s")), CancellationToken.None);
        foreach (var (f, h) in files.Zip(heard))
        {
            Console.WriteLine($"{f}: {h.Words.Count} words, to {h.Words.LastOrDefault()?.End:0.0} s: {string.Join(' ', h.Words.Select(w => w.Text))}");
        }

        watch.Restart();
        var again = await engine.HearAsync(folder, files, "it", new ClipMemory(kept), null, CancellationToken.None);
        File.Delete(kept);
        var same = heard.Zip(again).All(x => x.First.Words.Select(w => w.Text).SequenceEqual(x.Second.Words.Select(w => w.Text)));
        same &= watch.Elapsed.TotalSeconds < 1;

        Console.WriteLine(same ? "HEAR OK" : "HEAR FAILED");
        return same && heard.TrueForAll(h => h.Words.Count > 0);
    }

    /// <summary>Runs it.</summary>
    /// <param name="list">The list of words of the language.</param>
    /// <param name="files">Files with DATA lines.</param>
    /// <param name="log">Show each difference.</param>
    /// <returns>Whether they are better together.</returns>
    public static bool Run(string list, IEnumerable<string> files, bool log)
    {
        var windows = new Dictionary<string, Dictionary<string, JsonElement>>();
        foreach (var line in files.SelectMany(File.ReadLines).Where(l => l.StartsWith("DATA ", StringComparison.Ordinal)))
        {
            var d = JsonDocument.Parse(line[5..]).RootElement;
            var key = d.GetProperty("scene").GetString() + " " + d.GetProperty("window").GetInt32();
            windows.TryAdd(key, []);
            foreach (var p in d.EnumerateObject())
            {
                windows[key][p.Name] = p.Value;
            }
        }

        var vocabulary = new Vocabulary(SpellFix.Load(list));
        var table = Path.ChangeExtension(list, ".phrases");
        var phrases = File.Exists(table) ? Phrases.Load(table) : null;
        var ok = true;
        foreach (var engine in new[] { "turbo", "large" })
        {
            var all = windows.Where(w => w.Value.ContainsKey(engine) && w.Value.ContainsKey("parakeet")).ToList();
            if (all.Count == 0)
            {
                continue;
            }

            int one = 0, two = 0, both = 0, said = 0;
            var off = new List<double>();
            foreach (var (key, w) in all)
            {
                List<Word> Of(string name)
                {
                    var words = w[name].EnumerateArray().Select(x => new Word(x[2].GetDouble(), x[2].GetDouble() + 0.3, x[0].GetString()!, x[1].GetDouble())).ToList();
                    return words.Select((x, i) => i + 1 < words.Count ? x with { End = Math.Min(x.End, Math.Max(x.Start + 0.05, words[i + 1].Start)) } : x).ToList();
                }

                var a = Of(engine);
                var b = Of("parakeet");
                var joined = TwoEars.Join(a, b, vocabulary, log ? s => Console.WriteLine("   " + key + " " + s) : null, phrases);
                var right = Plain(w["said"].GetString()!);
                said += right.Count;
                one += Wrong(right, Plain(Text(a)));
                two += Wrong(right, Plain(Text(b)));
                both += Wrong(right, Plain(Text(joined.Words)));
            }

            Console.WriteLine($"{engine}: {one} of {said} words wrong ({(double)one / said:P1}); parakeet {two} ({(double)two / said:P1}); together {both} ({(double)both / said:P1})");
            ok &= both < Math.Min(one, two);
        }

        Console.WriteLine(ok ? "EARS OK" : "EARS FAILED");
        return ok;
    }

    private static string Text(IEnumerable<Word> words) => string.Join(' ', words.Select(w => w.Text));

    private static List<string> Plain(string text)
    {
        var t = text.Normalize(NormalizationForm.FormC).ToLowerInvariant().Replace('’', '\'').Replace("'", "' ", StringComparison.Ordinal);
        return new string(t.Select(c => char.IsLetterOrDigit(c) || c is '\'' ? c : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    private static int Wrong(List<string> want, List<string> got)
    {
        var row = Enumerable.Range(0, got.Count + 1).ToArray();
        for (var i = 1; i <= want.Count; i++)
        {
            var next = new int[got.Count + 1];
            next[0] = i;
            for (var j = 1; j <= got.Count; j++)
            {
                next[j] = Math.Min(row[j - 1] + (want[i - 1] == got[j - 1] ? 0 : 1), Math.Min(row[j], next[j - 1]) + 1);
            }

            row = next;
        }

        return row[^1];
    }
}
