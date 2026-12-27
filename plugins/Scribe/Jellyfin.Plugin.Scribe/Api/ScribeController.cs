using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.Scribe.Configuration;
using Jellyfin.Plugin.Scribe.Dossier;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Jobs;
using Jellyfin.Plugin.Scribe.Text;
using Jellyfin.Plugin.Scribe.Translation;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Model.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Scribe.Api;

/// <summary>Marks an endpoint anyone may call.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ScribeOpenAttribute : Attribute
{
}

/// <summary>Marks an endpoint the users allowed in the settings may call too (asking for subtitles from a title page).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ScribeRequestAttribute : Attribute
{
}

/// <summary>Only administrators may use Scribe's endpoints (and, where marked, the users allowed to ask).</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ScribeAdminAttribute : ActionFilterAttribute
{
    /// <inheritdoc />
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (context.ActionDescriptor.EndpointMetadata.OfType<ScribeOpenAttribute>().Any())
        {
            return;
        }

        var value = context.HttpContext.User.FindFirst("Jellyfin-UserId")?.Value;
        var user = Guid.TryParse(value, out var id) ? context.HttpContext.RequestServices.GetRequiredService<IUserManager>().GetUserById(id) : null;
        if (user is null)
        {
            context.Result = new StatusCodeResult(403);
            return;
        }

        if (user.HasPermission(PermissionKind.IsAdministrator))
        {
            return;
        }

        var allowed = Plugin.Instance?.Configuration.AllowedUsers ?? Array.Empty<string>();
        var mayAsk = context.ActionDescriptor.EndpointMetadata.OfType<ScribeRequestAttribute>().Any()
            && allowed.Any(a => Guid.TryParse(a, out var g) && g == user.Id);
        if (!mayAsk)
        {
            context.Result = new StatusCodeResult(403);
        }
    }
}

/// <summary>Scribe's endpoints, for its settings page.</summary>
[ApiController]
[Route("Scribe")]
[Authorize]
[ScribeAdmin]
public class ScribeController : ControllerBase
{
    private readonly ScribeWorker _worker;
    private readonly ScribeStore _store;
    private readonly EngineSetup _setup;
    private readonly Pipeline _pipeline;
    private readonly DossierBuilder _dossiers;
    private readonly ILibraryManager _library;
    private readonly IMediaEncoder _encoder;
    private readonly IHttpClientFactory _http;
    private readonly JobNews _news;

    /// <summary>Initializes a new instance of the <see cref="ScribeController"/> class.</summary>
    /// <param name="worker">Queue.</param>
    /// <param name="store">History.</param>
    /// <param name="setup">Engine files.</param>
    /// <param name="pipeline">Pipeline.</param>
    /// <param name="dossiers">Glossaries.</param>
    /// <param name="library">Library.</param>
    /// <param name="encoder">ffmpeg.</param>
    /// <param name="http">HTTP clients.</param>
    /// <param name="news">Notifications.</param>
    public ScribeController(ScribeWorker worker, ScribeStore store, EngineSetup setup, Pipeline pipeline, DossierBuilder dossiers, ILibraryManager library, IMediaEncoder encoder, IHttpClientFactory http, JobNews news)
    {
        _news = news;
        _worker = worker;
        _store = store;
        _setup = setup;
        _pipeline = pipeline;
        _dossiers = dossiers;
        _library = library;
        _encoder = encoder;
        _http = http;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    // A title the caller can see in Jellyfin: who isn't an administrator can't ask about the others.
    private BaseItem? Title(string? id)
    {
        var item = Guid.TryParse(id, out var guid) ? _library.GetItemById(guid) : null;
        if (item is null || User.IsInRole("Administrator"))
        {
            return item;
        }

        var user = Guid.TryParse(User.FindFirst("Jellyfin-UserId")?.Value, out var who) ? HttpContext.RequestServices.GetRequiredService<IUserManager>().GetUserById(who) : null;
        return user is null ? null : _library.GetItemById<BaseItem>(guid, user);
    }

    /// <summary>The current job, the queue, the history and the engine.</summary>
    /// <returns>Status.</returns>
    [HttpGet("Status")]
    public ActionResult<object> Status()
    {
        var c = Config;
        var (bin, model, binPath, modelPath) = _setup.State(c);
        var cur = _worker.Current;
        var p = _worker.Progress;
        var time = _worker.Time();
        return new
        {
            Current = cur is null ? null : new { ItemId = cur.ItemId.ToString("N"), cur.Name, cur.Languages, cur.By, Stage = p?.Stage, Detail = p?.Detail, time.Fraction, time.Left, time.Timing, Started = _worker.StartedAt },
            Queue = _worker.Queue().Where(q => cur is null || !ReferenceEquals(q, cur)).Select(q => new { ItemId = q.ItemId.ToString("N"), q.Name, q.Languages, q.By }).ToList(),
            History = _store.History().Take(60),
            Engine = new
            {
                c.Engine,
                Binary = bin,
                Model = model,
                BinaryPath = binPath,
                ModelPath = modelPath,
                Vad = System.IO.File.Exists(_setup.VadModel),
                EngineSetup.Platform,
                EarsWanted = EngineSetup.WantsParakeet(c),
                Parakeet = _setup.ParakeetReady,
                Version = EngineSetup.WhisperVersion,
                Downloading = _setup.Downloading,
                DownloadProgress = _setup.Progress,
                DownloadError = _setup.Error,
                Ready = c.Engine is "asr" or "openai" ? !string.IsNullOrWhiteSpace(c.EngineUrl) : bin && model,
                GpuBuild = EngineSetup.VulkanPlatform is not null,
                GpuInstalled = System.IO.File.Exists(_setup.VulkanBinary),
                GpuName = _setup.GpuName,
                GpuNote = _setup.GpuNote,
                _setup.ProcessorFaster,
                _setup.GpuSeconds,
                _setup.CpuSeconds,
                Cores = Environment.ProcessorCount,
            },
            Translator = TranslatorFactory.Create(_http, c) is not null,
            Installed.Running,
            Installed.Waiting,
        };
    }

    /// <summary>The European languages.</summary>
    /// <returns>Code, names, whether DeepL supports it.</returns>
    [HttpGet("Languages")]
    [ScribeRequest]
    public ActionResult<object> AllLanguages() => Text.Languages.All.Select(l => new { l.Code, l.NameEn, l.NameIt, l.Native, DeepL = !string.IsNullOrEmpty(l.DeepL) }).ToList();

    /// <summary>Which subtitle file.</summary>
    public sealed class FileBody
    {
        /// <summary>Gets or sets "media" or "metadata".</summary>
        public string Where { get; set; } = string.Empty;

        /// <summary>Gets or sets the file name.</summary>
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>A history entry.</summary>
    public sealed class HistoryBody
    {
        /// <summary>Gets or sets the entry's id.</summary>
        public string Id { get; set; } = string.Empty;
    }

    /// <summary>A queue request.</summary>
    public sealed class QueueBody
    {
        /// <summary>Gets or sets the item id (film, episode, season or series).</summary>
        public string ItemId { get; set; } = string.Empty;

        /// <summary>Gets or sets a value indicating whether the languages are made again even if present.</summary>
        public bool Force { get; set; }

        /// <summary>Gets or sets a value indicating whether the film is heard from the start even if it was heard before.</summary>
        public bool Fresh { get; set; }

        /// <summary>Gets or sets the languages wanted; empty for the default ones in the settings.</summary>
        public List<string>? Languages { get; set; }

        /// <summary>Gets or sets how: "web" (download only), "make" (make with Scribe) or empty (as the settings say).</summary>
        public string? Mode { get; set; }
    }

    /// <summary>Makes subtitles for a title now.</summary>
    /// <param name="body">What to make.</param>
    /// <returns>How many titles were queued.</returns>
    [HttpPost("Queue")]
    [ScribeRequest]
    public ActionResult<object> Queue([FromBody] QueueBody body)
    {
        if (Title(body.ItemId) is not { } item)
        {
            return NotFound();
        }

        var by = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? string.Empty;
        var mode = body.Mode is "web" or "make" ? body.Mode : string.Empty;
        return new { Added = _worker.Enqueue(item, body.Force, body.Languages, by, mode, body.Fresh) };
    }

    /// <summary>What a title has and what Scribe is doing for it, for the "Subtitles" button on its page.</summary>
    /// <param name="itemId">Film, episode, season or series.</param>
    /// <returns>The state.</returns>
    [HttpGet("Item/{itemId}")]
    [ScribeRequest]
    public ActionResult<object> ItemState([FromRoute] string itemId)
    {
        if (Title(itemId) is not { } item)
        {
            return NotFound();
        }

        var c = Config;
        var cur = _worker.Current;
        var p = _worker.Progress;
        var time = _worker.Time();
        var queue = _worker.Queue();
        var episodes = item is Series or Season;
        var ids = episodes
            ? _library.GetItemList(new InternalItemsQuery { AncestorIds = Reef.Shared.WholeSeries.Ids(_library, item), IncludeItemTypes = [BaseItemKind.Episode], Recursive = true, IsVirtualItem = false }).Select(e => e.Id).ToHashSet()
            : new HashSet<Guid> { item.Id };
        var last = _store.History().FirstOrDefault(h => Guid.TryParse(h.ItemId, out var g) && ids.Contains(g));
        return new
        {
            ItemId = item.Id.ToString("N"),
            Name = Pipeline.Title(item),
            Kind = item.GetBaseItemKind().ToString(),
            Button = c.ShowButton,
            Episodes = episodes ? ids.Count : 0,
            Have = episodes ? new List<string>() : (item.GetMediaStreams() ?? new List<MediaStream>()).Where(s => s.Type == MediaStreamType.Subtitle && !s.IsForced && !ScribeFiles.IsDraft(s.Path)).Select(s => Text.Languages.Find(s.Language)?.Code).OfType<string>().Distinct().ToList(),
            Heard = episodes ? null : _pipeline.HeardBefore(item, c)?.ToString("o", CultureInfo.InvariantCulture),
            Defaults = c.Targets ?? Array.Empty<string>(),
            Ready = c.Engine is "asr" or "openai" ? !string.IsNullOrWhiteSpace(c.EngineUrl) : _setup.State(c).Binary && _setup.State(c).Model,
            Translator = TranslatorFactory.Create(_http, c) is not null,
            Working = cur is not null && ids.Contains(cur.ItemId) ? new { cur.Name, Stage = p?.Stage, Detail = p?.Detail, time.Fraction, time.Left, time.Timing, Started = _worker.StartedAt } : null,
            Queued = queue.Count(q => ids.Contains(q.ItemId) && (cur is null || !ReferenceEquals(q, cur))),
            Ahead = queue.TakeWhile(q => !ids.Contains(q.ItemId) || ReferenceEquals(q, cur)).Count(),
            Last = last is { Hidden: false } ? last : null,
            CanStop = User.IsInRole("Administrator"),
            Look = c.StylePreset == "off" ? null : StylePresets.Resolve(c),
            LookName = c.StylePreset,
            Highlight = c.HighlightWord,
            c.HighlightColor,
            c.HighlightStyle,
            Files = episodes ? new List<object>() : ScribeFiles.Find(item).Select(f => (object)new { f.Name, f.Where, f.Language, f.Format, f.Kind, Lights = _pipeline.Lights(item, f), Modified = f.Modified.ToString("o", CultureInfo.InvariantCulture) }).ToList(),

            // Jellyfin still lists one of Scribe's tracks whose file is gone: its list needs reading again.
            Stale = !episodes && (item.GetMediaStreams() ?? new List<MediaStream>()).Any(s => s.Type == MediaStreamType.Subtitle && s.IsExternal && ScribeFiles.IsOurs(s.Path) && !System.IO.File.Exists(s.Path)),
        };
    }

    /// <summary>One of Scribe's subtitle files for a title, to keep or use elsewhere.</summary>
    /// <param name="itemId">Film or episode.</param>
    /// <param name="where">"media" or "metadata".</param>
    /// <param name="name">The file name.</param>
    /// <returns>The file, or not found.</returns>
    [HttpGet("Item/{itemId}/File")]
    [ScribeRequest]
    [Produces("text/plain", "application/json")]
    public ActionResult SubtitleFile([FromRoute] string itemId, [FromQuery] string where, [FromQuery] string name)
        => Title(itemId) is { } item && ScribeFiles.Find(item).Find(f => f.Name == name && f.Where == where) is { } file && System.IO.File.Exists(file.FullPath)
            ? PhysicalFile(file.FullPath, "text/plain; charset=utf-8", file.Name)
            : NotFound();

    /// <summary>The lines of one of Scribe's files, to put right by hand.</summary>
    /// <param name="itemId">Film or episode.</param>
    /// <param name="where">"media" or "metadata".</param>
    /// <param name="name">The file name.</param>
    /// <returns>The lines, or not found.</returns>
    [HttpGet("Item/{itemId}/Lines")]
    [ScribeRequest]
    public ActionResult<object> FileLines([FromRoute] string itemId, [FromQuery] string where, [FromQuery] string name)
    {
        if (Title(itemId) is not { } item || Made(item, where, name) is not { } file)
        {
            return NotFound();
        }

        return LinesOf(item, file, 0);
    }

    /// <summary>Corrections to one of Scribe's files.</summary>
    public sealed class LinesBody
    {
        /// <summary>Gets or sets "media" or "metadata".</summary>
        public string Where { get; set; } = string.Empty;

        /// <summary>Gets or sets the file name.</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Gets or sets the lines changed.</summary>
        public List<LineEdit> Lines { get; set; } = new();

        /// <summary>Gets or sets a word to put right everywhere, and in the next episodes; null for none.</summary>
        public WordFix? Fix { get; set; }

        /// <summary>Gets or sets words Scribe wasn't sure of, settled with this change (or by saying they are right); null for none.</summary>
        public string? Settled { get; set; }
    }

    /// <summary>Changes lines of one of Scribe's files.</summary>
    /// <param name="itemId">Film or episode.</param>
    /// <param name="body">What to change.</param>
    /// <returns>The lines as they are now; conflict when the file changed meanwhile.</returns>
    [HttpPost("Item/{itemId}/Lines")]
    [ScribeRequest]
    public ActionResult<object> CorrectLines([FromRoute] string itemId, [FromBody] LinesBody body)
    {
        if (Title(itemId) is not { } item || Made(item, body.Where, body.Name) is not { } file)
        {
            return NotFound();
        }

        try
        {
            if (_pipeline.Correct(item, file, body.Lines, body.Fix, Config, body.Settled) is not { } words)
            {
                return Conflict();
            }

            return LinesOf(item, file, words);
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            return Problem(e.Message);
        }
    }

    /// <summary>A few seconds of a title's sound.</summary>
    /// <param name="itemId">Film or episode.</param>
    /// <param name="lang">The language of the subtitles.</param>
    /// <param name="from">Start, in seconds.</param>
    /// <param name="to">End, in seconds.</param>
    /// <returns>An mp3.</returns>
    [HttpGet("Item/{itemId}/Sound")]
    [ScribeRequest]
    public async Task<ActionResult> Sound([FromRoute] string itemId, [FromQuery] string? lang, [FromQuery] double from, [FromQuery] double to)
    {
        if (Title(itemId) is not { } item || string.IsNullOrEmpty(item.Path) || !System.IO.File.Exists(item.Path) || !double.IsFinite(from) || !double.IsFinite(to) || to <= from)
        {
            return NotFound();
        }

        try
        {
            return File(await _pipeline.SoundAsync(item, lang ?? string.Empty, from, to, Config, HttpContext.RequestAborted).ConfigureAwait(false), "audio/mpeg");
        }
        catch (Exception e) when (e is InvalidOperationException or System.IO.IOException or System.ComponentModel.Win32Exception)
        {
            return Problem(e.Message);
        }
    }

    // Drafts and copies of others' subtitles are not for correcting: the first is replaced, the second is not Scribe's text.
    private static ScribeFile? Made(BaseItem item, string? where, string? name)
        => ScribeFiles.Find(item).Find(f => f.Name == name && f.Where == where && f.Kind == "made" && System.IO.File.Exists(f.FullPath));

    private object LinesOf(BaseItem item, ScribeFile file, int words)
        => new { file.Language, Words = words, Lines = _pipeline.Asked(item, file).Select(x => new { x.Start, x.End, Text = LineEdits.Said(x), Ask = Asks(x) }).ToList() };

    // What Scribe isn't sure of in a line: the words, where they are, and what they could be.
    private static List<object>? Asks(Cue x)
        => x.Asks?.Select(a => (Ask: a, Place: Doubts.Find(LineEdits.Said(x), a.From))).Where(a => a.Place is not null).Select(a => (object)new { a.Ask.From, a.Ask.To, a.Place!.Value.At, a.Place.Value.Length }).ToList() is { Count: > 0 } asks ? asks : null;

    /// <summary>Deletes one of Scribe's subtitle files for a title.</summary>
    /// <param name="itemId">Film or episode.</param>
    /// <param name="body">Which file.</param>
    /// <returns>No content, or not found.</returns>
    [HttpPost("Item/{itemId}/Files/Delete")]
    [ScribeRequest]
    public ActionResult DeleteFile([FromRoute] string itemId, [FromBody] FileBody body)
    {
        if (Title(itemId) is not { } item)
        {
            return NotFound();
        }

        try
        {
            return _pipeline.DeleteSubtitle(item, body.Where, body.Name) ? NoContent() : NotFound();
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            return Problem(e.Message);
        }
    }

    /// <summary>Has Jellyfin read a title's folders again.</summary>
    /// <param name="itemId">Film or episode.</param>
    /// <returns>No content.</returns>
    [HttpPost("Item/{itemId}/Refresh")]
    [ScribeRequest]
    public ActionResult RefreshItem([FromRoute] string itemId)
    {
        if (Title(itemId) is not { } item)
        {
            return NotFound();
        }

        _pipeline.RefreshItem(item);
        return NoContent();
    }

    /// <summary>Removes a title from the queue.</summary>
    /// <param name="body">Which.</param>
    /// <returns>No content.</returns>
    [HttpPost("Queue/Remove")]
    public ActionResult Remove([FromBody] QueueBody body)
    {
        if (Guid.TryParse(body.ItemId, out var id))
        {
            _worker.Remove(id);
        }

        return NoContent();
    }

    /// <summary>Closes the message of the last job on a title's page.</summary>
    /// <param name="itemId">Film, episode, season or series.</param>
    /// <returns>No content.</returns>
    [HttpPost("Item/{itemId}/Dismiss")]
    [ScribeRequest]
    public ActionResult Dismiss([FromRoute] string itemId)
    {
        if (Title(itemId) is not { } item)
        {
            return NotFound();
        }

        var ids = item is Series or Season
            ? _library.GetItemList(new InternalItemsQuery { AncestorIds = Reef.Shared.WholeSeries.Ids(_library, item), IncludeItemTypes = [BaseItemKind.Episode], Recursive = true, IsVirtualItem = false }).Select(e => e.Id).ToHashSet()
            : new HashSet<Guid> { item.Id };
        _store.HideLast(ids);
        return NoContent();
    }

    /// <summary>Takes one job out of the history.</summary>
    /// <param name="body">Which.</param>
    /// <returns>No content.</returns>
    [HttpPost("History/Remove")]
    public ActionResult RemoveHistory([FromBody] HistoryBody body)
    {
        _store.RemoveHistory(body.Id);
        return NoContent();
    }

    /// <summary>The notes of a job, as a text file: what was heard and why each doubtful line was kept or not.</summary>
    /// <param name="id">The entry's id.</param>
    /// <returns>The file.</returns>
    [HttpGet("History/{id}/Report")]
    [Produces("text/plain", "application/json")]
    public ActionResult Report([FromRoute] string id)
        => _store.Report(id) is { } found
            ? PhysicalFile(found.Path, "text/plain; charset=utf-8", "scribe-" + string.Concat(found.Entry.Name.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')) + ".txt")
            : NotFound();

    /// <summary>Empties the history.</summary>
    /// <returns>No content.</returns>
    [HttpPost("History/Clear")]
    public ActionResult ClearHistory()
    {
        _store.ClearHistory();
        return NoContent();
    }

    /// <summary>Empties the queue.</summary>
    /// <returns>No content.</returns>
    [HttpPost("Queue/Clear")]
    public ActionResult ClearQueue()
    {
        _worker.Clear();
        return NoContent();
    }

    /// <summary>The users, to choose who may ask from the title page.</summary>
    /// <returns>Id and name of each user who is not an administrator.</returns>
    [HttpGet("Users")]
    public ActionResult<object> Users() => HttpContext.RequestServices.GetRequiredService<IUserManager>().GetUsers()
        .Where(u => !u.HasPermission(PermissionKind.IsAdministrator))
        .Select(u => new { Id = u.Id.ToString("N"), Name = u.Username }).ToList();

    /// <summary>Stops the current job.</summary>
    /// <returns>No content.</returns>
    [HttpPost("Stop")]
    public ActionResult Stop()
    {
        _worker.StopCurrent();
        return NoContent();
    }

    /// <summary>Finds films, series and episodes by name.</summary>
    /// <param name="q">Text.</param>
    /// <returns>Up to 20 titles with their subtitle languages.</returns>
    [HttpGet("Search")]
    public ActionResult<object> Search([FromQuery] string q)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2)
        {
            return new List<object>();
        }

        return _library.GetItemList(new InternalItemsQuery
        {
            SearchTerm = q.Trim(),
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series, BaseItemKind.Episode],
            Recursive = true,
            IsVirtualItem = false,
            Limit = 20,
        }).Select(i => (object)new
        {
            ItemId = i.Id.ToString("N"),
            Name = Pipeline.Title(i),
            Type = i.GetBaseItemKind().ToString(),
            Subtitles = (i.GetMediaStreams() ?? new List<MediaStream>()).Where(s => s.Type == MediaStreamType.Subtitle).Select(s => Text.Languages.Find(s.Language)?.Code ?? s.Language ?? "?").Distinct().ToList(),
            Missing = i is Series ? new List<string>() : Pipeline.Missing(i, Config),
        }).ToList();
    }

    /// <summary>Looks at the server (processor, memory, graphics card) and suggests the settings.</summary>
    /// <returns>The hardware and the advice.</returns>
    [HttpGet("Advice")]
    public async Task<ActionResult<object>> Advice()
    {
        var c = Config;
        string? gpu = _setup.GpuName;
        var model = _setup.ModelFile(string.IsNullOrWhiteSpace(c.Model) ? "large-v3-turbo-q5_0" : c.Model);
        if (gpu is null && System.IO.File.Exists(_setup.VulkanBinary) && System.IO.File.Exists(model))
        {
            // The graphics card check needs the bundled engine: try it as if it were chosen, without saving anything.
            var probe = new PluginConfiguration { Engine = "bundled", Gpu = "auto", Model = c.Model };
            var device = await _setup.DeviceAsync(probe, model, HttpContext.RequestAborted).ConfigureAwait(false);
            gpu = device.StartsWith("gpu:", StringComparison.Ordinal) ? device[4..] : string.Empty;
        }

        var hw = Engines.Advisor.Detect(EngineSetup.Platform, gpu);
        return new
        {
            Hardware = hw,
            Advice = Engines.Advisor.Suggest(hw),
            EngineReady = System.IO.File.Exists(_setup.BundledBinary) && System.IO.File.Exists(model),
            GpuBuildReady = System.IO.File.Exists(_setup.VulkanBinary),
        };
    }

    /// <summary>Downloads whisper.cpp, the model and voice detection, as needed.</summary>
    /// <returns>Accepted.</returns>
    [HttpPost("Engine/Install")]
    public ActionResult Install()
    {
        _setup.StartDownload(Config);
        return Accepted();
    }

    /// <summary>Tries the speech engine on three seconds of sound.</summary>
    /// <returns>Whether it worked, and how long it took.</returns>
    [HttpPost("Engine/Test")]
    public async Task<ActionResult<object>> TestEngine()
    {
        var watch = Stopwatch.StartNew();
        try
        {
            var c = Config;
            _setup.ForgetGpu();
            var engine = await _pipeline.EngineAsync(c, HttpContext.RequestAborted).ConfigureAwait(false);
            var probed = watch.ElapsedMilliseconds;
            var wav = Path.Combine(_setup.Temp, "test.wav");
            var file = Path.Combine(_setup.Temp, "test." + engine.AudioFormat);
            Text.WavAudio.WriteTest(wav, 3, 440);
            if (engine.AudioFormat != "wav")
            {
                var psi = new ProcessStartInfo(_encoder.EncoderPath) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
                foreach (var a in new[] { "-nostdin", "-hide_banner", "-loglevel", "error", "-i", wav, "-c:a", "libmp3lame", "-b:a", "48k", "-y", file })
                {
                    psi.ArgumentList.Add(a);
                }

                using (var p = Process.Start(psi)!)
                {
                    await p.WaitForExitAsync(HttpContext.RequestAborted).ConfigureAwait(false);
                }

                System.IO.File.Delete(wav);
            }

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted);
            cts.CancelAfter(TimeSpan.FromMinutes(5));
            var listen = Stopwatch.StartNew();
            await engine.TranscribeAsync(file, "en", string.Empty, false, null, cts.Token).ConfigureAwait(false);
            var listened = listen.ElapsedMilliseconds;

            // The second engine too, when it is chosen: better to know here than after an hour of film.
            long? ear = null;
            string? earNote = EngineSetup.WantsParakeet(c) && !_setup.ParakeetReady ? "not_ready" : null;
            if (_setup.Second(c) is { } second)
            {
                try
                {
                    listen.Restart();
                    await second.HearAsync(_setup.Temp, [Path.GetFileName(file)], "en", null, null, cts.Token).ConfigureAwait(false);
                    ear = listen.ElapsedMilliseconds;
                }
                catch (InvalidOperationException e)
                {
                    earNote = e.Message;
                }
            }

            System.IO.File.Delete(file);
            return new { Ok = true, Ms = watch.ElapsedMilliseconds, ListenMs = listened, CheckMs = probed, engine.Device, GpuNote = _setup.GpuNote, EarMs = ear, EarNote = earNote };
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or IOException or System.ComponentModel.Win32Exception or OperationCanceledException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            return new { Ok = false, Ms = watch.ElapsedMilliseconds, e.Message };
        }
    }

    /// <summary>Sends a test notification to the channels on the page, saved or not.</summary>
    /// <param name="channels">The channels.</param>
    /// <returns>Whether it went, and what went wrong.</returns>
    [HttpPost("Notify/Test")]
    public async Task<ActionResult<object>> TestNotify([FromBody] NotifyTestRequest channels)
    {
        var failed = await _news.TestAsync(new PluginConfiguration
        {
            Language = channels.Language ?? "auto",
            TelegramBotToken = channels.TelegramBotToken ?? string.Empty,
            TelegramChatId = channels.TelegramChatId ?? string.Empty,
            DiscordWebhook = channels.DiscordWebhook ?? string.Empty,
            NtfyServer = channels.NtfyServer ?? string.Empty,
            NtfyTopic = channels.NtfyTopic ?? string.Empty,
            NtfyToken = channels.NtfyToken ?? string.Empty,
        }).ConfigureAwait(false);
        return new { Ok = failed is { Count: 0 }, Message = failed is null ? "not_set" : string.Join(" \u00b7 ", failed) };
    }

    /// <summary>The channels to try a notification on.</summary>
    public sealed class NotifyTestRequest
    {
        /// <summary>Gets or sets the language of the page.</summary>
        public string? Language { get; set; }

        /// <summary>Gets or sets the Telegram bot token.</summary>
        public string? TelegramBotToken { get; set; }

        /// <summary>Gets or sets the Telegram chat.</summary>
        public string? TelegramChatId { get; set; }

        /// <summary>Gets or sets the Discord webhook.</summary>
        public string? DiscordWebhook { get; set; }

        /// <summary>Gets or sets the ntfy server.</summary>
        public string? NtfyServer { get; set; }

        /// <summary>Gets or sets the ntfy topic.</summary>
        public string? NtfyTopic { get; set; }

        /// <summary>Gets or sets the ntfy token.</summary>
        public string? NtfyToken { get; set; }
    }

    /// <summary>Tries the translator on one line.</summary>
    /// <returns>The translation, or the error.</returns>
    [HttpPost("Translator/Test")]
    public async Task<ActionResult<object>> TestTranslator()
    {
        var c = Config;
        var t = TranslatorFactory.Create(_http, c);
        if (t is null)
        {
            return new { Ok = false, Message = "not_set" };
        }

        var to = (c.Targets ?? Array.Empty<string>()).FirstOrDefault(x => x != "it") ?? "en";
        try
        {
            var r = await t.TranslateAsync(new[] { "Ciao Daenerys, sei pronta a partire per Grande Inverno?" }, "it", to, new TranslationContext("Test", string.Empty, new[] { "Daenerys", "Grande Inverno" }), HttpContext.RequestAborted).ConfigureAwait(false);
            return new { Ok = true, To = to, Text = r.FirstOrDefault() ?? string.Empty };
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return new { Ok = false, e.Message };
        }
    }

    /// <summary>The glossary of a film or series (from any of its episodes).</summary>
    /// <param name="itemId">Film, series or episode.</param>
    /// <returns>The glossary.</returns>
    [HttpGet("Glossary/{itemId}")]
    public ActionResult<object> Glossary([FromRoute] string itemId)
    {
        if (!Guid.TryParse(itemId, out var id) || _library.GetItemById(id) is not { } item)
        {
            return NotFound();
        }

        var owner = DossierBuilder.Owner(item);
        return _dossiers.Load(owner.Id.ToString("N")) ?? new Glossary { Key = owner.Id.ToString("N"), Title = owner.Name ?? string.Empty };
    }

    /// <summary>Body of a glossary change.</summary>
    public sealed class GlossaryBody
    {
        /// <summary>Gets or sets the terms you add.</summary>
        public List<string> Added { get; set; } = new();

        /// <summary>Gets or sets the found terms you remove.</summary>
        public List<string> Removed { get; set; } = new();

        /// <summary>Gets or sets the words put right by hand to keep; null to leave them as they are.</summary>
        public List<WordFix>? Fixes { get; set; }
    }

    /// <summary>Saves your changes to a glossary.</summary>
    /// <param name="itemId">Film, series or episode.</param>
    /// <param name="body">Changes.</param>
    /// <returns>The glossary.</returns>
    [HttpPost("Glossary/{itemId}")]
    public ActionResult<object> SaveGlossary([FromRoute] string itemId, [FromBody] GlossaryBody body)
    {
        if (!Guid.TryParse(itemId, out var id) || _library.GetItemById(id) is not { } item)
        {
            return NotFound();
        }

        var owner = DossierBuilder.Owner(item);
        var g = _dossiers.Load(owner.Id.ToString("N")) ?? new Glossary { Key = owner.Id.ToString("N"), Title = owner.Name ?? string.Empty };
        g.Added = body.Added.Select(x => x.Trim()).Where(x => x.Length > 1).Distinct(StringComparer.OrdinalIgnoreCase).Take(300).ToList();
        g.Removed = body.Removed.Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (body.Fixes is not null)
        {
            g.Fixes = body.Fixes.Where(LineEdits.Sound).ToList();
        }

        _dossiers.Save(g);
        return g;
    }

    /// <summary>Searches the names and plot again.</summary>
    /// <param name="itemId">Film, series or episode.</param>
    /// <returns>The glossary.</returns>
    [HttpPost("Glossary/{itemId}/Refresh")]
    public async Task<ActionResult<object>> RefreshGlossary([FromRoute] string itemId)
    {
        if (!Guid.TryParse(itemId, out var id) || _library.GetItemById(id) is not { } item)
        {
            return NotFound();
        }

        var target = item is MediaBrowser.Controller.Entities.TV.Series s
            ? _library.GetItemList(new InternalItemsQuery { AncestorIds = [s.Id], IncludeItemTypes = [BaseItemKind.Episode], Recursive = true, Limit = 1 }).FirstOrDefault() ?? item
            : item;
        var before = _dossiers.Load(DossierBuilder.Owner(target).Id.ToString("N"))?.Language;
        var lang = !string.IsNullOrEmpty(before) ? before : (Config.AudioPreference ?? Array.Empty<string>()).FirstOrDefault() ?? (Config.Targets ?? Array.Empty<string>()).FirstOrDefault() ?? "en";
        var d = await _dossiers.BuildAsync(target, lang, Config, true, HttpContext.RequestAborted).ConfigureAwait(false);
        return d.Glossary;
    }

    /// <summary>Body of a look preview.</summary>
    public sealed class StyleBody
    {
        /// <summary>Gets or sets the preset.</summary>
        public string Preset { get; set; } = "netflix";

        /// <summary>Gets or sets the custom look.</summary>
        public SubtitleStyle Style { get; set; } = new();

        /// <summary>Gets or sets whether the word being said lights up; null leaves it as it is.</summary>
        public bool? Highlight { get; set; }

        /// <summary>Gets or sets its colour (#RRGGBB); null leaves it as it is.</summary>
        public string? HighlightColor { get; set; }

        /// <summary>Gets or sets what takes the colour, "text" or "box"; null leaves it as it is.</summary>
        public string? HighlightStyle { get; set; }
    }

    /// <summary>The look of a preset, for the settings page.</summary>
    /// <param name="preset">Preset name.</param>
    /// <returns>The style, or the saved custom one.</returns>
    [HttpGet("Style/{preset}")]
    public ActionResult<object> Preset([FromRoute] string preset) => StylePresets.Get(preset) ?? Config.Style ?? new SubtitleStyle();

    /// <summary>Saves the look chosen in a title's Subtitles window (administrators only).</summary>
    /// <param name="body">The preset and, for "custom", the look.</param>
    /// <returns>No content.</returns>
    [HttpPost("Look")]
    public ActionResult SaveLook([FromBody] StyleBody body)
    {
        var plugin = Plugin.Instance;
        if (plugin is null || body.Preset is not ("netflix" or "cinema" or "large" or "contrast" or "custom" or "off"))
        {
            return BadRequest();
        }

        plugin.Configuration.StylePreset = body.Preset;
        if (body.Preset == "custom" && body.Style is not null)
        {
            var st = body.Style;
            st.SizePercent = Math.Clamp(st.SizePercent, 2.5, 10);
            st.BottomPercent = Math.Clamp(st.BottomPercent, 2, 30);
            st.OutlinePercent = Math.Clamp(st.OutlinePercent, 0, 1);
            st.ShadowPercent = Math.Clamp(st.ShadowPercent, 0, 1);
            st.BoxOpacity = Math.Clamp(st.BoxOpacity, 0, 100);
            plugin.Configuration.Style = st;
        }

        plugin.Configuration.HighlightWord = body.Highlight ?? plugin.Configuration.HighlightWord;
        if (body.HighlightColor is { Length: 7 } color && color[0] == '#' && color[1..].All(char.IsAsciiHexDigit))
        {
            plugin.Configuration.HighlightColor = color;
        }

        if (body.HighlightStyle is "text" or "box")
        {
            plugin.Configuration.HighlightStyle = body.HighlightStyle;
        }

        plugin.SaveConfiguration();
        return NoContent();
    }

    /// <summary>The CSS of a look, for the preview on the settings page.</summary>
    /// <param name="body">The look.</param>
    /// <returns>CSS.</returns>
    [HttpPost("StylePreview")]
    public ActionResult StylePreview([FromBody] StyleBody body)
    {
        var c = new PluginConfiguration { StylePreset = body.Preset == "off" ? "netflix" : body.Preset, Style = body.Style, StyleWeb = true };
        return Content(StylePresets.Css(c), "text/css; charset=utf-8");
    }

    /// <summary>The CSS that gives subtitles their look in the web player.</summary>
    /// <returns>CSS.</returns>
    [HttpGet("Style.css")]
    [AllowAnonymous]
    [ScribeOpen]
    public ActionResult StyleCss()
    {
        Response.Headers["Cache-Control"] = "no-cache";
        return Content(StylePresets.Css(Config), "text/css; charset=utf-8");
    }

    /// <summary>
    /// When each word of a subtitle track is said, for the word that lights up in the web player. Whoever can watch a title
    /// may ask: it says no more than the subtitles do.
    /// </summary>
    /// <param name="itemId">Film or episode.</param>
    /// <param name="index">The track's number.</param>
    /// <returns>The colour and the subtitles; no content when nothing lights up on this track.</returns>
    [HttpGet("Words/{itemId}/{index}")]
    [ScribeOpen]
    public ActionResult<object> Words([FromRoute] string itemId, [FromRoute] int index)
    {
        Response.Headers["Cache-Control"] = "no-cache";
        if (StylePresets.Highlight(Config) is not { } light)
        {
            return NoContent();
        }

        if (Title(itemId) is not { } item)
        {
            return NotFound();
        }

        var cues = _pipeline.Spoken(item, index);
        if (cues.Count == 0)
        {
            return NoContent();
        }

        return new
        {
            light.Color,
            light.Box,
            light.Ink,
            Cues = cues.Select(x => new { S = x.Start, E = x.End, T = string.Join('\n', x.Lines), W = (Moments.Lit(x) ?? []).SelectMany(m => new[] { Math.Round(m.Start, 2), Math.Round(m.End, 2) }) }),
        };
    }

    /// <summary>The script that loads the look in the web player.</summary>
    /// <returns>JavaScript.</returns>
    [HttpGet("client.js")]
    [AllowAnonymous]
    [ScribeOpen]
    public ActionResult ClientScript()
    {
        using var stream = typeof(Plugin).Assembly.GetManifestResourceStream(typeof(Plugin).Namespace + ".Web.client.js");
        if (stream is null)
        {
            return NotFound();
        }

        using var reader = new StreamReader(stream);
        Response.Headers["Cache-Control"] = "no-cache";
        return Content(reader.ReadToEnd(), "application/javascript; charset=utf-8");
    }
}
