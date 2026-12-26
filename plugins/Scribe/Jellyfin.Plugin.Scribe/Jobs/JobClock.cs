using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Jobs;

/// <summary>How fast this server was in the last jobs, for the time left of the next one.</summary>
public sealed class Pace
{
    /// <summary>Gets or sets the seconds for a window (half a minute of film) at the first listen.</summary>
    public double Window { get; set; }

    /// <summary>Gets or sets how much longer a window takes when it is heard again, more carefully.</summary>
    public double Again { get; set; }

    /// <summary>Gets or sets how many windows were heard again (silences, doubtful lines) for each one of the first listen.</summary>
    public double Extra { get; set; }

    /// <summary>Gets or sets the seconds to read a second of the film's audio from the video file.</summary>
    public double Read { get; set; }

    /// <summary>Gets or sets the seconds the translator takes for a second of film, for each language.</summary>
    public double Translate { get; set; }
}

/// <summary>
/// The time left of a job. The share done used to be a fixed number for each step, and stood still while the silences
/// and the doubtful lines were heard again, which can take as long as the first listen: the time left went up. Here
/// every step says how much work it has, counted in windows of film, and how long a window takes is measured as it goes.
/// </summary>
public sealed class JobClock
{
    /// <summary>What asking only for the language of a window costs, against hearing it.</summary>
    public const double Ask = 0.6;

    /// <summary>What a silence costs in all, in windows: heard again, some without the deep sounds, and once more where something is found.</summary>
    public const double Gap = 1.4;

    /// <summary>What a silence costs when the second engine hears it first: that, and Whisper in one of five.</summary>
    public const double Scouted = 0.35;

    /// <summary>What it costs the second engine alone.</summary>
    public const double Scout = 0.07;

    /// <summary>What a doubtful line costs in all, in windows: heard again, often twice, which also tells its language.</summary>
    public const double Doubt = 1.6;

    /// <summary>The second engine, on the processor: from one and a half to four seconds for half a minute of film.</summary>
    public const double EarSeconds = 3;

    private const double UsualAgain = 1.25;
    private const double UsualExtra = 0.5;
    private const double UsualRead = 0.012;
    private const double UsualTranslate = 0.02;

    // Enough windows to know the speed without the last jobs to go by.
    private const double Enough = 3;

    private readonly object _lock = new();
    private readonly Func<DateTime> _now;
    private readonly List<Step> _steps = new();
    private readonly List<(DateTime At, double Units)> _first = new();
    private Pace? _before;
    private double _translate;
    private Step? _step;
    private DateTime _since;
    private DateTime _moved;
    private double? _left;
    private DateTime _leftAt;
    private double _fraction;
    private bool _foreseen;

    /// <summary>Initializes a new instance of the <see cref="JobClock"/> class.</summary>
    /// <param name="now">The time, for the tests.</param>
    public JobClock(Func<DateTime>? now = null) => _now = now ?? (() => DateTime.UtcNow);

    private enum Kind
    {
        /// <summary>Seconds, as expected.</summary>
        Plain,

        /// <summary>Windows heard the first time.</summary>
        First,

        /// <summary>Windows heard again.</summary>
        Again,
    }

    /// <summary>Gets or sets what asking for the language of a window costs in this job (see <see cref="Ask"/>).</summary>
    public double AskCost { get; set; } = Ask;

    /// <summary>Gets a value indicating whether the steps of the job are known.</summary>
    public bool Known
    {
        get
        {
            lock (_lock)
            {
                return _steps.Count > 0;
            }
        }
    }

    /// <summary>What the last jobs of this kind say of the server's speed.</summary>
    /// <param name="before">The speed, or null for the first job.</param>
    /// <param name="translator">The translator's speed, or null when it is new or there is none.</param>
    public void Remember(Pace? before, Pace? translator = null)
    {
        lock (_lock)
        {
            _before = before is { Window: > 0 } ? before : _before;
            _translate = translator is { Translate: > 0 } t ? t.Translate : _translate;
        }
    }

    /// <summary>Adds the steps of a listen: reading the audio, finding the voices, hearing them, hearing again.</summary>
    /// <param name="key">Which listen: the language it is for.</param>
    /// <param name="seconds">Length of the film.</param>
    /// <param name="read">Whether the audio is still to be read.</param>
    /// <param name="gaps">Whether the silences are heard again.</param>
    /// <param name="check">Whether doubtful lines are heard again.</param>
    /// <param name="ear">Whether the second engine hears the film too.</param>
    public void Listen(string key, double seconds, bool read, bool gaps, bool check, bool ear = false)
    {
        lock (_lock)
        {
            // Voices fill about two thirds of a film.
            var windows = Math.Max(1, seconds / 30 * 0.75);
            var extra = windows * (_before is { } p ? p.Extra : UsualExtra);
            if (read)
            {
                _steps.Add(new Step("read" + key, Kind.Plain, seconds * (_before is { Read: > 0 } r ? r.Read : UsualRead)));
            }

            if (check || gaps)
            {
                _steps.Add(new Step("voices" + key, Kind.Plain, 0) { Windows = Math.Max(1, seconds / 600) });
            }

            _steps.Add(new Step("listen" + key, Kind.First, windows));
            if (ear)
            {
                _steps.Add(new Step("ear" + key, Kind.Plain, windows * EarSeconds));
            }

            if (gaps)
            {
                _steps.Add(new Step("gaps" + key, Kind.Again, extra / (check ? 2 : 1)));
            }

            if (check)
            {
                _steps.Add(new Step("check" + key, Kind.Again, extra / (gaps ? 2 : 1)));
            }
        }
    }

    /// <summary>Adds a step that isn't a listen.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="seconds">How long it usually takes.</param>
    public void Other(string name, double seconds)
    {
        lock (_lock)
        {
            _steps.Add(new Step(name, Kind.Plain, seconds));
        }
    }

    /// <summary>Adds a translation.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="seconds">Length of the film.</param>
    public void Translation(string name, double seconds)
    {
        lock (_lock)
        {
            _steps.Add(new Step(name, Kind.Plain, seconds * (_translate > 0 ? _translate : UsualTranslate)) { Film = seconds });
        }
    }

    /// <summary>Takes out the steps after one, to plan them again: the language spoken wasn't the one expected.</summary>
    /// <param name="name">The last step to keep; all go when it isn't there.</param>
    public void After(string name)
    {
        lock (_lock)
        {
            var i = _steps.FindIndex(s => s.Name == name);
            _steps.RemoveRange(i + 1, _steps.Count - i - 1);
        }
    }

    /// <summary>Says where a step is; the ones before it are over.</summary>
    /// <param name="name">The step.</param>
    /// <param name="done">What is done of it.</param>
    /// <param name="total">All of it, now that it is known (windows for a listen); 0 to leave it as expected.</param>
    /// <param name="resumed">What of it was already done when the job started.</param>
    public void At(string name, double done, double total = 0, double resumed = 0)
    {
        lock (_lock)
        {
            var step = _steps.Find(s => s.Name == name);
            if (step is null || step.Over)
            {
                return;
            }

            var now = _now();
            if (!ReferenceEquals(step, _step))
            {
                Close(now);
                foreach (var s in _steps.TakeWhile(s => !ReferenceEquals(s, step)))
                {
                    s.Over = true;
                }

                _step = step;
                _since = now;
                _moved = now;
            }

            if (total > 0)
            {
                // With clips heard in an earlier job, how many are left shows in a moment: until then, as foreseen.
                step.Units = step.Kind == Kind.Plain || (step.Spared && done <= 0) ? step.Units : total;
                step.Total = total;
            }

            step.Resumed = Math.Max(step.Resumed, resumed);
            var share = step.Total > 0 ? Math.Clamp(done / step.Total, 0, 1) : Math.Clamp(done, 0, 1);
            if (share <= step.Share)
            {
                return;
            }

            // Many clips in no time were heard in an earlier job: they say nothing of the speed.
            var gained = step.Units * (share - step.Share);
            if (step.Kind == Kind.Again && gained >= 1 && (now - _moved).TotalSeconds < gained * (Window() ?? 20) * 0.03)
            {
                step.Resumed += gained;
            }

            step.Share = share;
            _moved = now;
            step.Seconds = (now - _since).TotalSeconds;
            if (step.Kind == Kind.First)
            {
                _first.Add((now, step.Units * share));
            }
        }
    }

    /// <summary>How many of the silences are heard at the sides too, more or less: nothing is understood in most of them.</summary>
    /// <param name="silences">Silences heard again.</param>
    /// <param name="most">The most heard at the sides.</param>
    /// <returns>How many.</returns>
    public static double Beside(double silences, int most) => Math.Min(most, silences * 0.4);

    /// <summary>
    /// How much there will be to hear again, from what is heard so far: a film with a battle or an invented language has
    /// far more than one where everybody just talks, and this says it long before the first listen is over.
    /// </summary>
    /// <param name="key">Which listen.</param>
    /// <param name="heard">The share of the film heard so far.</param>
    /// <param name="gaps">Silences to hear again in it.</param>
    /// <param name="doubts">Doubtful lines in it.</param>
    /// <param name="mostGaps">Most silences heard again in a film.</param>
    /// <param name="mostDoubts">Most doubtful lines checked in a film.</param>
    /// <param name="ready">Clips already heard again in an earlier job: they take no time.</param>
    /// <param name="mostBeside">Most silences heard at the sides of the sound too; 0 when there are no sides.</param>
    /// <param name="scouted">Whether the second engine hears every silence first, and Whisper only where there is something.</param>
    public void Forecast(string key, double heard, int gaps, int doubts, int mostGaps, int mostDoubts, int ready = 0, int mostBeside = 0, bool scouted = false)
    {
        lock (_lock)
        {
            var sure = heard / (heard + 0.01);
            _foreseen = true;

            // Some of the silences are looked for at the sides of the sound too.
            var silences = scouted ? gaps / Math.Max(heard, 0.01) * Scouted / Gap : Math.Min(mostGaps, gaps / Math.Max(heard, 0.01));
            var beside = Beside(silences, mostBeside);

            // A silence is a clip, now and then two; a doubtful line about two.
            var clips = ((silences + beside) * 1.1) + (Math.Min(mostDoubts, doubts / Math.Max(heard, 0.01)) * 1.9);
            var spared = clips > 0 ? Math.Min(0.97, ready / clips) : 0;
            foreach (var (name, count, cost) in new[] { ("gaps", silences + beside, Gap), ("check", Math.Min(mostDoubts, doubts / Math.Max(heard, 0.01)), AskCost > Ask ? Doubt + AskCost : Doubt) })
            {
                if (heard > 0 && _steps.Find(s => s.Name == name + key) is { Over: false, Share: 0 } step)
                {
                    step.Usual ??= step.Units;
                    step.Spared = spared > 0;
                    step.Units = ((step.Usual.Value * (1 - sure)) + (count * cost * sure)) * (1 - spared);
                }
            }
        }
    }

    /// <summary>The share done and the seconds left.</summary>
    /// <returns>The share (0 to 1), and the seconds left or null while they can't be told.</returns>
    public (double Fraction, double? Left) Now()
    {
        lock (_lock)
        {
            if (_steps.Count == 0)
            {
                return (0, null);
            }

            var now = _now();
            var window = Window();

            // Before knowing how much there is to hear again, any number would be a guess that changes in a few minutes.
            // Nor is the time of a translator never used before.
            var known = _steps.Exists(s => s.Kind == Kind.First)
                ? window is not null && (_foreseen || !_steps.Exists(s => s.Kind == Kind.Again))
                : _translate > 0 || _steps.Exists(s => s.Film > 0 && s.Share > 0);
            var per = window ?? 20;
            var again = per * AgainFactor();

            // One translation tells how long the next takes.
            var translated = _steps.Where(s => s.Film > 0 && s.Share > 0.2 && s.Seconds > 0).ToList();
            double? translator = translated.Count > 0 ? translated.Sum(s => s.Seconds / s.Share) / translated.Sum(s => s.Film) : null;
            double left = 0, done = 0;
            foreach (var s in _steps)
            {
                var one = s.Kind == Kind.First ? per : s.Kind == Kind.Again ? again : 1;
                var all = s.Kind == Kind.Plain ? (s.Windows > 0 ? s.Windows * AskCost * per : s.Film > 0 && translator is { } speed ? s.Film * speed : s.Units) : s.Units * one;
                if (s.Over)
                {
                    done += s.Seconds > 0 && s.Resumed <= 0 ? s.Seconds : all;
                    continue;
                }

                // A step that has shown its own speed is soon believed.
                if (s.Kind == Kind.Plain && s.Share > 0.02 && s.Seconds > 5)
                {
                    var sure = Math.Min(1, s.Share * 4);
                    all = (all * (1 - sure)) + (s.Seconds / s.Share * sure);
                }

                // Between one window and the next the clock runs all the same.
                var rest = all * (1 - s.Share);
                var idle = ReferenceEquals(s, _step) ? Math.Min((now - _moved).TotalSeconds, Math.Max(rest * 0.5, s.Kind == Kind.Plain ? 0 : one)) : 0;
                rest = Math.Max(rest - idle, 0);
                left += rest;
                done += Math.Max(0, all - rest);
            }

            _fraction = Math.Max(_fraction, Math.Min(0.99, done / Math.Max(1, done + left)));
            if (!known)
            {
                return (_fraction, null);
            }

            // What is shown goes down with the clock and moves gently towards a new estimate.
            if (_left is { } shown)
            {
                var passed = Math.Max(0, (now - _leftAt).TotalSeconds);
                var expected = Math.Max(0, shown - passed);
                left = expected + ((left - expected) * (1 - Math.Exp(-passed / Math.Clamp((done + left) * 0.03, 10, 90))));
            }

            _left = left;
            _leftAt = now;
            return (_fraction, Math.Max(5, left));
        }
    }

    /// <summary>What this job says of the server's speed, for the next one. To ask at the end.</summary>
    /// <param name="seconds">Length of the film.</param>
    /// <returns>The speed, or null when too little was heard to tell.</returns>
    public Pace? Learned(double seconds)
    {
        lock (_lock)
        {
            Close(_now());
            var first = _steps.Where(s => s.Kind == Kind.First && s.Seconds > 0 && s.Units > s.Resumed).ToList();
            var windows = first.Sum(s => s.Units - s.Resumed);
            if (windows < 10)
            {
                return null;
            }

            var per = first.Sum(s => s.Seconds) / windows;
            var more = _steps.Where(s => s.Kind == Kind.Again && s.Seconds > 0).ToList();
            var units = more.Sum(s => Math.Max(0, s.Units - s.Resumed));
            var read = _steps.Find(s => s.Name.StartsWith("read", StringComparison.Ordinal) && s.Seconds > 0);
            var now = new Pace
            {
                Window = per,
                Again = units >= 5 ? more.Sum(s => s.Seconds) / units / per : _before?.Again ?? UsualAgain,
                Extra = more.Sum(s => s.Units) / first.Sum(s => s.Units),
                Read = read is not null && seconds > 0 ? read.Seconds / seconds : _before?.Read ?? UsualRead,
            };

            // Films differ: the last one counts half, the ones before the rest.
            return _before is not { } b ? now : new Pace { Window = (now.Window + b.Window) / 2, Again = (now.Again + b.Again) / 2, Extra = (now.Extra + b.Extra) / 2, Read = (now.Read + b.Read) / 2 };
        }
    }

    /// <summary>What this job says of the translator's speed. To ask at the end.</summary>
    /// <returns>The speed, or null when nothing was translated.</returns>
    public Pace? LearnedTranslator()
    {
        lock (_lock)
        {
            Close(_now());
            var done = _steps.Where(s => s.Film > 0 && s.Share >= 1 && s.Seconds > 0).ToList();
            var now = done.Count == 0 ? 0 : done.Sum(s => s.Seconds) / done.Sum(s => s.Film);
            return now <= 0 ? null : new Pace { Translate = _translate > 0 ? (now + _translate) / 2 : now };
        }
    }

    /// <summary>How long each step took, in words, for the notes of the job.</summary>
    /// <returns>One line for each step.</returns>
    public List<string> Notes()
    {
        lock (_lock)
        {
            Close(_now());
            return _steps.Where(s => s.Seconds >= 0.5).Select(s => string.Create(CultureInfo.InvariantCulture, $"{s.Name}: {TimeSpan.FromSeconds(Math.Round(s.Seconds)):h\\:mm\\:ss}") + (s.Kind == Kind.Plain ? string.Empty : string.Create(CultureInfo.InvariantCulture, $", {s.Units:0.#} windows"))).ToList();
        }
    }

    private void Close(DateTime now)
    {
        if (_step is { Over: false } step)
        {
            step.Seconds = (now - _since).TotalSeconds;
            step.Over = true;
        }
    }

    // Seconds for a window of the first listen: measured, with the last windows counting as much as all the others (the
    // engine gets fewer threads while someone watches), and the last jobs counting as a few windows more.
    private double? Window()
    {
        double seconds = 0, units = 0;
        foreach (var s in _steps.Where(s => s.Kind == Kind.First && s.Share > 0))
        {
            var heard = (s.Units * s.Share) - s.Resumed;
            if (heard > 0)
            {
                seconds += s.Seconds;
                units += heard;
            }
        }

        if (_first.Count > 12 && _first[^1].Units - _first[^13].Units is > 6 and var last)
        {
            var recent = (_first[^1].At - _first[^13].At).TotalSeconds / last;
            seconds = (seconds + (recent * units)) / 2;
        }

        return _before is { } b ? (seconds + (b.Window * 5)) / (units + 5) : units >= Enough ? seconds / units : null;
    }

    private double AgainFactor()
    {
        var usual = _before is { Again: > 0 } b ? b.Again : UsualAgain;
        var more = _steps.Where(s => s.Kind == Kind.Again && s.Share > 0 && s.Seconds > 0).ToList();
        var units = more.Sum(s => Math.Max(0, (s.Units * s.Share) - s.Resumed));
        return units > 0 && Window() is { } per && per > 0 ? ((usual * 4) + (more.Sum(s => s.Seconds) / per)) / (4 + units) : usual;
    }

    private sealed class Step(string name, Kind kind, double units)
    {
        public string Name { get; } = name;

        public Kind Kind { get; } = kind;

        // Seconds for a plain step, windows for a listen.
        public double Units { get; set; } = units;

        // Finding the voices: how many times a language is asked for.
        public double Windows { get; init; }

        // A translation: the length of the film.
        public double Film { get; init; }

        // What was expected before hearing anything.
        public double? Usual { get; set; }

        public double Total { get; set; }

        public double Share { get; set; }

        public double Resumed { get; set; }

        // Some of its clips were heard in an earlier job.
        public bool Spared { get; set; }

        public double Seconds { get; set; }

        public bool Over { get; set; }
    }
}
