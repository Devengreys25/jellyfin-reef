using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.WhatsNext.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>Lays the email out as HTML that email clients can display.</summary>
public static class HtmlRenderer
{
    private const string Accent = "#7b5bd6";
    private const string Ink = "#1f1d2b";
    private const string Muted = "#6b6880";

    private static string E(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    /// <summary>One line of facts: year · type · genres · runtime · rating.</summary>
    public static string Facts(BaseItem it, Texts t)
    {
        var bits = new List<string>();
        if (it.ProductionYear is { } y)
        {
            bits.Add(y.ToString(CultureInfo.InvariantCulture));
        }

        if (it is Series)
        {
            bits.Add(t.Series);
        }

        if (it.Genres is { Length: > 0 })
        {
            bits.Add(string.Join(", ", it.Genres.Take(3)));
        }

        if (it is Movie && it.RunTimeTicks is { } ticks && ticks > 0)
        {
            var mins = (int)(ticks / TimeSpan.TicksPerMinute);
            bits.Add(mins >= 60 ? $"{mins / 60}h {mins % 60:00}m" : $"{mins} min");
        }

        if (it.CommunityRating is { } r)
        {
            bits.Add("★ " + r.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', t.DecimalSeparator));
        }

        return string.Join(" · ", bits);
    }

    private static string Cut(string? text, int n)
    {
        text = (text ?? string.Empty).Trim();
        if (text.Length <= n)
        {
            return text;
        }

        var cut = text[..n];
        var sp = cut.LastIndexOf(' ');
        return (sp > 0 ? cut[..sp] : cut) + "…";
    }

    private static string? JellyfinLink(PluginConfiguration cfg, BaseItem item)
    {
        if (string.IsNullOrWhiteSpace(cfg.PublicUrl))
        {
            return null;
        }

        return $"{cfg.PublicUrl.TrimEnd('/')}/web/#/details?id={item.Id:N}";
    }

    public static async Task<string> RenderAsync(NewsletterContent c, PluginConfiguration cfg, PosterSet posters, CancellationToken ct)
    {
        var t = c.Texts;
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"""
<!DOCTYPE html><html lang="{t.Lang}"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>{E(c.Subject)}</title></head>
<body style="margin:0;padding:0;background:#f3f1f7;">
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f3f1f7;">
<tr><td align="center" style="padding:24px 12px;">
<table role="presentation" width="640" cellpadding="0" cellspacing="0" style="max-width:640px;width:100%;font-family:-apple-system,Segoe UI,Roboto,Helvetica,Arial,sans-serif;color:{Ink};">
<tr><td style="background:linear-gradient(135deg,#aa5cc3,#00a4dc);background-color:#8a5cc9;border-radius:14px 14px 0 0;padding:28px 28px 24px;color:#fff;">
  <div style="font-size:12px;letter-spacing:2px;text-transform:uppercase;opacity:.85;">{E(t.Kicker)}</div>
  <div style="font-family:Georgia,'Times New Roman',serif;font-size:30px;line-height:1.15;margin-top:6px;">{E(c.Heading)}</div>
  <div style="font-size:14px;margin-top:8px;opacity:.9;">{E(c.Range)}</div>
</td></tr>
<tr><td style="background:#fff;padding:24px 28px 8px;border-radius:0 0 14px 14px;">
""");

        if (!string.IsNullOrEmpty(c.Note))
        {
            sb.Append(CultureInfo.InvariantCulture, $"<p style=\"font-size:14px;color:{Muted};margin:0 0 16px;\">{E(c.Note)}</p>");
        }

        // --- What you watched
        if (c.Watched.Count > 0)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<h2 style=\"font-family:Georgia,serif;font-size:21px;margin:4px 0 12px;\">{E(t.WhatYouWatched)}</h2>");
            sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\">");
            foreach (var w in c.Watched.Take(8))
            {
                ct.ThrowIfCancellationRequested();
                var src = await posters.SrcAsync(w.Item, 120).ConfigureAwait(false);
                var img = src is not null
                    ? $"<img src=\"{E(src)}\" width=\"44\" height=\"66\" alt=\"\" style=\"display:block;border-radius:4px;object-fit:cover;\">"
                    : "<div style=\"width:44px;height:66px;border-radius:4px;background:#e7e3f1;\"></div>";
                var what = w.Episodes > 1
                    ? string.Format(CultureInfo.InvariantCulture, t.Episodes, w.Episodes)
                    : w.Episodes == 1 ? t.OneEpisode : t.Movie;
                var year = w.Item.ProductionYear?.ToString(CultureInfo.InvariantCulture) ?? "—";
                sb.Append(CultureInfo.InvariantCulture, $"""
<tr><td width="56" style="padding:0 0 10px;vertical-align:middle;">{img}</td>
<td style="padding:0 0 10px;vertical-align:middle;font-size:15px;"><b>{E(w.Item.Name)}</b>
<span style="color:{Muted};"> ({year})</span><br>
<span style="font-size:13px;color:{Muted};">{E(what)}</span></td></tr>
""");
            }

            sb.Append("</table>");
        }

        // --- In numbers
        if (c.Stats is { } st)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<h2 style=\"font-family:Georgia,serif;font-size:21px;margin:26px 0 12px;\">{E(st.Title)}</h2>");
            sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\"><tr>");
            foreach (var (value, label) in new[]
            {
                (st.Movies.ToString(CultureInfo.InvariantCulture), t.StatMovies),
                (st.Episodes.ToString(CultureInfo.InvariantCulture), t.StatEpisodes),
                (Math.Round(st.Hours).ToString(CultureInfo.InvariantCulture), t.StatHours),
            })
            {
                sb.Append(CultureInfo.InvariantCulture, $"""
<td width="33%" style="padding:0 4px;"><div style="background:#f6f3fd;border-radius:10px;padding:12px 6px;text-align:center;">
<div style="font-family:Georgia,serif;font-size:28px;color:{Accent};line-height:1;">{value}</div>
<div style="font-size:12px;color:{Muted};margin-top:4px;text-transform:uppercase;letter-spacing:1px;">{E(label)}</div></div></td>
""");
            }

            sb.Append("</tr></table>");
            if (st.TopGenres.Count > 0)
            {
                sb.Append(CultureInfo.InvariantCulture, $"<p style=\"font-size:14px;margin:12px 0 0;\"><b>{E(t.StatGenres)}:</b> {E(string.Join(", ", st.TopGenres))}</p>");
            }

            if (st.TopSeries.Count > 0)
            {
                var top = string.Join(", ", st.TopSeries.Select(x => $"{x.Name} ({string.Format(CultureInfo.InvariantCulture, t.Episodes, x.Episodes)})"));
                sb.Append(CultureInfo.InvariantCulture, $"<p style=\"font-size:14px;margin:6px 0 0;\"><b>{E(t.StatSeries)}:</b> {E(top)}</p>");
            }
        }

        // --- To finish
        if (c.Continue.Count > 0)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<h2 style=\"font-family:Georgia,serif;font-size:21px;margin:26px 0 4px;\">{E(t.ContinueTitle)}</h2>");
            sb.Append(CultureInfo.InvariantCulture, $"<p style=\"font-size:14px;color:{Muted};margin:0 0 12px;\">{E(t.ContinueIntro)}</p>");
            sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\">");
            foreach (var item in c.Continue)
            {
                ct.ThrowIfCancellationRequested();
                var src = await posters.SrcAsync(item.Item, 120).ConfigureAwait(false);
                var img = src is not null
                    ? $"<img src=\"{E(src)}\" width=\"44\" height=\"66\" alt=\"\" style=\"display:block;border-radius:4px;object-fit:cover;\">"
                    : "<div style=\"width:44px;height:66px;border-radius:4px;background:#e7e3f1;\"></div>";
                var link = JellyfinLink(cfg, item.Item) is { } url
                    ? $" <a href=\"{E(url)}\" style=\"font-size:13px;color:{Accent};text-decoration:none;\">{E(t.OpenInJellyfin)} →</a>"
                    : string.Empty;
                sb.Append(CultureInfo.InvariantCulture, $"""
<tr><td width="56" style="padding:0 0 10px;vertical-align:middle;">{img}</td>
<td style="padding:0 0 10px;vertical-align:middle;font-size:15px;"><b>{E(item.Item.Name)}</b><br>
<span style="font-size:13px;color:{Muted};">{E(item.Detail)}</span>{link}</td></tr>
""");
            }

            sb.Append("</table>");
        }

        // --- Picks
        sb.Append(CultureInfo.InvariantCulture, $"<h2 style=\"font-family:Georgia,serif;font-size:21px;margin:26px 0 4px;\">{E(t.PicksTitle)}</h2>");
        sb.Append(CultureInfo.InvariantCulture, $"<p style=\"font-size:14px;color:{Muted};margin:0 0 16px;\">{E(t.PicksIntro)}</p>");
        if (c.Picks.Count == 0)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<p style=\"font-size:15px;\">{E(t.NoPicks)}</p>");
        }

        async Task CardAsync(Pick p)
        {
            ct.ThrowIfCancellationRequested();
            var it = p.Item;
            var src = await posters.SrcAsync(it, 300).ConfigureAwait(false);
            var img = src is not null
                ? $"<img src=\"{E(src)}\" width=\"120\" alt=\"\" style=\"display:block;width:120px;border-radius:8px;\">"
                : "<div style=\"width:120px;height:180px;border-radius:8px;background:#e7e3f1;\"></div>";
            sb.Append(CultureInfo.InvariantCulture, $"""
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 22px;border:1px solid #ebe8f2;border-radius:12px;">
<tr><td width="136" style="padding:14px 0 14px 14px;vertical-align:top;">{img}</td>
<td style="padding:14px 16px 14px 14px;vertical-align:top;">
<div style="font-family:Georgia,serif;font-size:19px;line-height:1.25;"><b>{E(it.Name)}</b></div>
<div style="font-size:13px;color:{Muted};margin-top:3px;">{E(Facts(it, t))}</div>
<div style="display:inline-block;margin-top:8px;padding:3px 9px;border-radius:999px;background:#f1ecfd;color:{Accent};font-size:12px;">{E(p.Reasons.FirstOrDefault())}</div>
""");
            if (!string.IsNullOrWhiteSpace(it.Tagline))
            {
                sb.Append(CultureInfo.InvariantCulture, $"<div style=\"font-style:italic;font-size:14px;color:{Muted};margin-top:10px;\">“{E(it.Tagline)}”</div>");
            }

            if (!string.IsNullOrWhiteSpace(it.Overview))
            {
                sb.Append(CultureInfo.InvariantCulture, $"<div style=\"font-size:14px;line-height:1.5;margin-top:8px;\">{E(Cut(it.Overview, 260))}</div>");
            }

            if (JellyfinLink(cfg, it) is { } link)
            {
                sb.Append(CultureInfo.InvariantCulture, $"<div style=\"margin-top:12px;\"><a href=\"{E(link)}\" style=\"display:inline-block;background:{Accent};color:#fff;text-decoration:none;font-size:13px;padding:7px 14px;border-radius:8px;\">{E(t.OpenInJellyfin)}</a></div>");
            }

            sb.Append("</td></tr></table>");
        }

        foreach (var p in c.Picks)
        {
            await CardAsync(p).ConfigureAwait(false);
        }

        // --- Themed section (holiday or film day before the next email)
        if (c.ThemeTitle is { } themeTitle && c.Themed.Count > 0)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<h2 style=\"font-family:Georgia,serif;font-size:21px;margin:30px 0 4px;\">{E(themeTitle)}</h2>");
            sb.Append(CultureInfo.InvariantCulture, $"<p style=\"font-size:14px;color:{Muted};margin:0 0 16px;\">{E(c.ThemeIntro)}</p>");
            foreach (var p in c.Themed)
            {
                await CardAsync(p).ConfigureAwait(false);
            }
        }

        // --- Anniversaries
        if (c.Anniversaries.Count > 0)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<h2 style=\"font-family:Georgia,serif;font-size:21px;margin:30px 0 4px;\">{E(t.AnniversariesTitle)}</h2>");
            sb.Append(CultureInfo.InvariantCulture, $"<p style=\"font-size:14px;color:{Muted};margin:0 0 16px;\">{E(t.AnniversariesIntro)}</p>");
            foreach (var p in c.Anniversaries)
            {
                await CardAsync(p).ConfigureAwait(false);
            }
        }

        var unsubscribe = c.UnsubscribeUrl is { } unsubUrl
            ? $"{E(t.UnsubLine)} <a href=\"{E(unsubUrl)}\" style=\"color:{Muted};\">{E(t.UnsubLink)}</a>"
            : E(t.UnsubNoLink);
        sb.Append(CultureInfo.InvariantCulture, $"""
</td></tr>
<tr><td style="padding:16px 28px;font-size:12px;color:{Muted};text-align:center;">
{E(t.Footer)} · What's Next<br>
{unsubscribe}
</td></tr></table></td></tr></table></body></html>
""");
        return sb.ToString();
    }

    /// <summary>The plain-text version of the email, for clients that don't show HTML.</summary>
    public static string RenderText(NewsletterContent c)
    {
        var t = c.Texts;
        var sb = new StringBuilder();
        sb.AppendLine(c.Subject).AppendLine();
        if (!string.IsNullOrEmpty(c.Note))
        {
            sb.AppendLine(c.Note).AppendLine();
        }

        if (c.Watched.Count > 0)
        {
            sb.AppendLine(t.WhatYouWatched.ToUpperInvariant());
            foreach (var w in c.Watched.Take(8))
            {
                sb.AppendLine("- " + w.Item.Name);
            }

            sb.AppendLine();
        }

        if (c.Stats is { } st)
        {
            sb.AppendLine(st.Title.ToUpperInvariant())
                .AppendLine(string.Create(CultureInfo.InvariantCulture, $"{st.Movies} {t.StatMovies} · {st.Episodes} {t.StatEpisodes} · {Math.Round(st.Hours)} {t.StatHours}"));
            if (st.TopGenres.Count > 0)
            {
                sb.AppendLine($"{t.StatGenres}: {string.Join(", ", st.TopGenres)}");
            }

            sb.AppendLine();
        }

        if (c.Continue.Count > 0)
        {
            sb.AppendLine(t.ContinueTitle.ToUpperInvariant());
            foreach (var item in c.Continue)
            {
                sb.AppendLine($"- {item.Item.Name}: {item.Detail}");
            }

            sb.AppendLine();
        }

        sb.AppendLine(t.PicksTitle.ToUpperInvariant());
        foreach (var p in c.Picks)
        {
            sb.AppendLine().AppendLine($"* {p.Item.Name} ({Facts(p.Item, t)})").AppendLine("  " + p.Reasons.FirstOrDefault());
        }

        void Section(string? title, string? intro, IEnumerable<Pick> picks)
        {
            if (string.IsNullOrEmpty(title) || !picks.Any())
            {
                return;
            }

            sb.AppendLine().AppendLine(title.ToUpperInvariant()).AppendLine(intro);
            foreach (var p in picks)
            {
                sb.AppendLine().AppendLine($"* {p.Item.Name} ({Facts(p.Item, t)})").AppendLine("  " + p.Reasons.FirstOrDefault());
            }
        }

        Section(c.ThemeTitle, c.ThemeIntro, c.Themed);
        Section(t.AnniversariesTitle, t.AnniversariesIntro, c.Anniversaries);

        sb.AppendLine().AppendLine("--").AppendLine(c.UnsubscribeUrl is { } u ? $"{t.UnsubLine} {t.UnsubLink}: {u}" : t.UnsubNoLink);

        return sb.ToString();
    }
}
