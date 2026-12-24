using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.WhatsNext.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>Things the email and the chat messages share: section order and placeholders.</summary>
public static partial class EmailLayout
{
    /// <summary>The sections, in the default order.</summary>
    public static readonly string[] DefaultOrder = ["watched", "stats", "continue", "series", "picks", "themed", "anniversaries"];

    /// <summary>The order chosen in the settings; sections it leaves out follow in the default order.</summary>
    public static IReadOnlyList<string> Order(PluginConfiguration cfg)
    {
        var chosen = (cfg.SectionOrder ?? []).Select(x => x.Trim().ToLowerInvariant()).Where(DefaultOrder.Contains);
        return chosen.Concat(DefaultOrder).Distinct().ToList();
    }

    /// <summary>Replaces {name}, {range} and {count} in a text written in the settings.</summary>
    public static string Fill(string template, NewsletterContent c) =>
        template.Trim()
            .Replace("{name}", c.UserName, StringComparison.OrdinalIgnoreCase)
            .Replace("{nome}", c.UserName, StringComparison.OrdinalIgnoreCase)
            .Replace("{range}", c.Range, StringComparison.OrdinalIgnoreCase)
            .Replace("{periodo}", c.Range, StringComparison.OrdinalIgnoreCase)
            .Replace("{count}", c.Picks.Count.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
            .Replace("{numero}", c.Picks.Count.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);

    /// <summary>The accent colour from the settings, or the default one if it isn't a valid #rrggbb.</summary>
    public static string Accent(PluginConfiguration cfg)
    {
        var colour = cfg.AccentColor ?? string.Empty;
        return HexColor().IsMatch(colour) ? colour.ToLowerInvariant() : "#7b5bd6";
    }

    /// <summary>A #rrggbb colour from the settings, or the fallback if it isn't valid.</summary>
    public static string Colour(string? value, string fallback) =>
        HexColor().IsMatch(value ?? string.Empty) ? value!.ToLowerInvariant() : fallback;

    /// <summary>Mixes two #rrggbb colours: amount 0 = a, 1 = b.</summary>
    public static string Mix(string a, string b, double amount)
    {
        static (int R, int G, int B) Rgb(string h) => (
            Convert.ToInt32(h.Substring(1, 2), 16),
            Convert.ToInt32(h.Substring(3, 2), 16),
            Convert.ToInt32(h.Substring(5, 2), 16));
        var (r1, g1, b1) = Rgb(a);
        var (r2, g2, b2) = Rgb(b);
        int M(int x, int y) => (int)Math.Round(x + ((y - x) * amount));
        return $"#{M(r1, r2):x2}{M(g1, g2):x2}{M(b1, b2):x2}";
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();
}

/// <summary>Lays the email out as HTML that mail apps can show, on phones too.</summary>
public static class HtmlRenderer
{
    private static string E(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    /// <summary>The colours of one theme.</summary>
    private sealed record Palette(string Page, string Card, string Ink, string Muted, string Border, string Tile, string Pill, string Accent, string Head2);

    private static Palette Colours(string accent, bool dark) => dark
        ? new Palette("#121117", "#1d1b26", "#f1eff7", "#a7a3ba", "#2e2b3a", "#262236", EmailLayout.Mix(accent, "#1d1b26", 0.72), EmailLayout.Mix(accent, "#ffffff", 0.35), EmailLayout.Mix(accent, "#00a4dc", 0.55))
        : new Palette("#f3f1f7", "#ffffff", "#1f1d2b", "#6b6880", "#ebe8f2", EmailLayout.Mix(accent, "#ffffff", 0.92), EmailLayout.Mix(accent, "#ffffff", 0.88), accent, EmailLayout.Mix(accent, "#00a4dc", 0.55));

    /// <summary>One line of facts: year · type · genres · length · rating, as the settings ask.</summary>
    public static string Facts(BaseItem it, Texts t, PluginConfiguration? cfg = null)
    {
        var bits = new List<string>();
        if (cfg?.ShowFacts != false)
        {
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
        }

        if (cfg?.ShowRating != false && it.CommunityRating is { } r)
        {
            bits.Add("★ " + r.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', t.DecimalSeparator));
        }

        return string.Join(" · ", bits);
    }

    private static string Cut(string? text, int n)
    {
        text = (text ?? string.Empty).Trim();
        if (n <= 0 || text.Length <= n)
        {
            return text;
        }

        var cut = text[..n];
        var sp = cut.LastIndexOf(' ');
        return (sp > 0 ? cut[..sp] : cut) + "…";
    }

    private static string? JellyfinLink(PluginConfiguration cfg, BaseItem item) =>
        string.IsNullOrWhiteSpace(cfg.PublicUrl) ? null : $"{cfg.PublicUrl.TrimEnd('/')}/web/#/details?id={item.Id:N}";

    /// <summary>
    /// Styles in the head: smaller layout on phones, and the dark colours when the device is in dark mode
    /// (for the automatic theme). Inline styles carry the light colours for mail apps that drop these.
    /// </summary>
    private static string Css(Palette dark, bool auto)
    {
        var css = new StringBuilder("<style>\n");
        css.Append("@media (max-width:600px){")
            .Append(".wn-outer{padding:12px 6px !important}")
            .Append(".wn-head{padding:22px 18px 18px !important}")
            .Append(".wn-headpic{padding:72px 18px 20px !important}")
            .Append(".wn-body{padding:18px 14px 4px !important}")
            .Append(".wn-h1{font-size:24px !important}")
            .Append(".wn-pcell{width:92px !important;padding:12px 0 12px 12px !important}")
            .Append(".wn-poster{width:80px !important}")
            .Append(".wn-tcell{padding:12px !important}")
            .Append(".wn-title{font-size:17px !important}")
            .Append("}\n");
        if (auto)
        {
            css.Append("@media (prefers-color-scheme: dark){")
                .Append(CultureInfo.InvariantCulture, $".wn-page{{background:{dark.Page} !important}}")
                .Append(CultureInfo.InvariantCulture, $".wn-card{{background:{dark.Card} !important;color:{dark.Ink} !important}}")
                .Append(CultureInfo.InvariantCulture, $".wn-box{{border-color:{dark.Border} !important}}")
                .Append(CultureInfo.InvariantCulture, $".wn-ink{{color:{dark.Ink} !important}}")
                .Append(CultureInfo.InvariantCulture, $".wn-muted{{color:{dark.Muted} !important}}")
                .Append(CultureInfo.InvariantCulture, $".wn-tile{{background:{dark.Tile} !important}}")
                .Append(CultureInfo.InvariantCulture, $".wn-pill{{background:{dark.Pill} !important;color:{dark.Accent} !important}}")
                .Append(CultureInfo.InvariantCulture, $".wn-accent{{color:{dark.Accent} !important}}")
                .Append("}\n");
        }

        return css.Append("</style>").ToString();
    }

    /// <summary>The top of the email: small line, title and dates, on the background the settings ask for.</summary>
    private static async Task<string> HeaderAsync(NewsletterContent c, PluginConfiguration cfg, PosterSet posters, string accent, Palette p)
    {
        var t = c.Texts;
        var c1 = EmailLayout.Colour(cfg.HeaderColor1, accent);
        var c2 = EmailLayout.Colour(cfg.HeaderColor2, p.Head2);
        string? picture = null;
        if (cfg.HeaderBackground == HeaderBackground.Backdrop)
        {
            var first = c.Picks.Concat(c.Themed).Select(x => x.Item).FirstOrDefault(i => i.GetImageInfo(ImageType.Backdrop, 0) is not null);
            picture = first is null ? null : await posters.BackdropSrcAsync(first, 640).ConfigureAwait(false);
        }
        else if (cfg.HeaderBackground == HeaderBackground.Image
            && Uri.TryCreate(cfg.HeaderImageUrl?.Trim(), UriKind.Absolute, out var url)
            && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp))
        {
            picture = url.AbsoluteUri.Replace("'", "%27", StringComparison.Ordinal);
        }

        // Plain colour first: mail apps that ignore gradients or pictures (Outlook on Windows) show that
        string fill;
        string colour;
        switch (cfg.HeaderBackground)
        {
            case HeaderBackground.Solid:
                colour = c1;
                fill = c1;
                break;
            case HeaderBackground.Gradient:
                colour = c1;
                fill = $"linear-gradient(135deg,{c1},{c2})";
                break;
            default:
                colour = accent;
                fill = $"linear-gradient(135deg,{accent},{p.Head2})";
                break;
        }

        var shade = cfg.HeaderShade ? "linear-gradient(rgba(0,0,0,.35),rgba(0,0,0,.62))," : string.Empty;
        var background = picture is null
            ? $"background:{fill};background-color:{colour};"
            : $"background-color:{EmailLayout.Mix(accent, "#000000", 0.55)};background-image:{shade}url('{E(picture)}');background-size:cover;background-position:center;";
        var ink = cfg.HeaderText switch
        {
            HeaderTextColour.Black => "#111111",
            HeaderTextColour.Custom => EmailLayout.Colour(cfg.HeaderTextColor, "#ffffff"),
            _ => "#ffffff",
        };
        var align = cfg.HeaderCentered ? "center" : "left";
        var pad = picture is null ? "28px 28px 24px" : "56px 28px 26px";
        var kicker = string.IsNullOrWhiteSpace(cfg.CustomKicker) ? t.Kicker : EmailLayout.Fill(cfg.CustomKicker, c);

        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"<tr><td class=\"wn-head{(picture is null ? string.Empty : " wn-headpic")}\" style=\"{background}border-radius:14px 14px 0 0;padding:{pad};color:{ink};text-align:{align};\">");
        var top = "0";
        if (cfg.ShowKicker && !string.IsNullOrWhiteSpace(kicker))
        {
            sb.Append(CultureInfo.InvariantCulture, $"<div style=\"font-size:12px;letter-spacing:2px;text-transform:uppercase;opacity:.85;color:{ink};\">{E(kicker)}</div>");
            top = "6px";
        }

        sb.Append(CultureInfo.InvariantCulture, $"<div class=\"wn-h1\" style=\"font-family:Georgia,'Times New Roman',serif;font-size:30px;line-height:1.15;margin-top:{top};color:{ink};\">{E(c.Heading)}</div>");
        if (cfg.ShowRange)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<div style=\"font-size:14px;margin-top:8px;opacity:.9;color:{ink};\">{E(c.Range)}</div>");
        }

        return sb.Append("</td></tr>").ToString();
    }

    /// <summary>
    /// The line mail apps show under the subject in the inbox (otherwise they take the first text of the email,
    /// which repeats the subject): the first titles recommended. Hidden in the email itself; the spaces after it
    /// keep the apps from adding the text that follows.
    /// </summary>
    internal static string PreviewLine(NewsletterContent c)
    {
        var names = c.Picks.Concat(c.Themed).Select(p => p.Item.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Take(3).ToList();
        return names.Count == 0 ? c.Heading : string.Format(CultureInfo.InvariantCulture, c.Texts.PreviewPicks, string.Join(", ", names));
    }

    private static string Preheader(NewsletterContent c) =>
        "<div style=\"display:none;font-size:1px;line-height:1px;max-height:0;max-width:0;opacity:0;overflow:hidden;mso-hide:all;\">"
        + E(PreviewLine(c)) + string.Concat(Enumerable.Repeat("&#847;&zwnj;&nbsp;", 60)) + "</div>";

    public static async Task<string> RenderAsync(NewsletterContent c, PluginConfiguration cfg, PosterSet posters, CancellationToken ct)
    {
        var t = c.Texts;
        var accent = EmailLayout.Accent(cfg);
        var dark = cfg.Theme == EmailTheme.Dark;
        var p = Colours(accent, dark);
        var darkPalette = Colours(accent, true);
        var list = cfg.Style == EmailStyle.List;
        var scheme = cfg.Theme switch { EmailTheme.Dark => "dark", EmailTheme.Light => "light", _ => "light dark" };

        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"""
<!DOCTYPE html><html lang="{t.Lang}"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="color-scheme" content="{scheme}"><meta name="supported-color-schemes" content="{scheme}">
<title>{E(c.Subject)}</title>
{Css(darkPalette, cfg.Theme == EmailTheme.Auto)}
</head>
<body class="wn-page" style="margin:0;padding:0;background:{p.Page};">
{Preheader(c)}
<table role="presentation" class="wn-page" width="100%" cellpadding="0" cellspacing="0" style="background:{p.Page};">
<tr><td align="center" class="wn-outer" style="padding:24px 12px;">
<table role="presentation" width="640" cellpadding="0" cellspacing="0" style="max-width:640px;width:100%;font-family:-apple-system,Segoe UI,Roboto,Helvetica,Arial,sans-serif;color:{p.Ink};">
{await HeaderAsync(c, cfg, posters, accent, p).ConfigureAwait(false)}
<tr><td class="wn-card wn-body" style="background:{p.Card};padding:24px 28px 8px;border-radius:0 0 14px 14px;">
""");

        string H2(string title, string? intro, string top = "26px")
        {
            var h = $"<h2 class=\"wn-ink\" style=\"font-family:Georgia,serif;font-size:21px;margin:{top} 0 {(intro is null ? "12px" : "4px")};color:{p.Ink};\">{E(title)}</h2>";
            return intro is null ? h : h + $"<p class=\"wn-muted\" style=\"font-size:14px;color:{p.Muted};margin:0 0 16px;\">{E(intro)}</p>";
        }

        if (!string.IsNullOrWhiteSpace(cfg.Greeting))
        {
            sb.Append(CultureInfo.InvariantCulture, $"<p class=\"wn-ink\" style=\"font-size:16px;margin:0 0 14px;color:{p.Ink};\">{E(EmailLayout.Fill(cfg.Greeting, c))}</p>");
        }

        if (!string.IsNullOrEmpty(c.Note))
        {
            sb.Append(CultureInfo.InvariantCulture, $"<p class=\"wn-muted\" style=\"font-size:14px;color:{p.Muted};margin:0 0 16px;\">{E(c.Note)}</p>");
        }

        // "Not interested" and "Already seen", for the titles suggested.
        string Said(BaseItem item)
        {
            if (c.FeedbackUrl?.Invoke(item.Id, Feedback.No) is not { } no || c.FeedbackUrl(item.Id, Feedback.Seen) is not { } seen)
            {
                return string.Empty;
            }

            var style = $"class=\"wn-muted\" style=\"color:{p.Muted};\"";
            return $"<div class=\"wn-muted\" style=\"font-size:12px;color:{p.Muted};margin-top:10px;\"><a href=\"{E(no)}\" {style}>{E(t.FeedNo)}</a> &nbsp;·&nbsp; <a href=\"{E(seen)}\" {style}>{E(t.FeedSeen)}</a></div>";
        }

        // A small row: poster, name, and a line under it (watched titles, titles to finish, list style).
        async Task SmallRowAsync(BaseItem item, string? line, string? pill, string? link, string? after = null)
        {
            ct.ThrowIfCancellationRequested();
            var src = await posters.SrcAsync(item, 120).ConfigureAwait(false);
            var img = !posters.Enabled
                ? string.Empty
                : src is not null
                    ? $"<td width=\"58\" style=\"padding:0 0 12px;vertical-align:top;\"><img src=\"{E(src)}\" width=\"46\" alt=\"\" style=\"display:block;width:46px;border-radius:4px;\"></td>"
                    : $"<td width=\"58\" style=\"padding:0 0 12px;vertical-align:top;\"><div class=\"wn-tile\" style=\"width:46px;height:69px;border-radius:4px;background:{p.Tile};\"></div></td>";
            var name = link is null
                ? $"<b>{E(item.Name)}</b>"
                : $"<a href=\"{E(link)}\" class=\"wn-ink\" style=\"color:{p.Ink};text-decoration:none;\"><b>{E(item.Name)}</b></a>";
            sb.Append(CultureInfo.InvariantCulture, $"<tr>{img}<td class=\"wn-ink\" style=\"padding:0 0 12px;vertical-align:top;font-size:15px;line-height:1.35;color:{p.Ink};\">{name}");
            if (!string.IsNullOrEmpty(line))
            {
                sb.Append(CultureInfo.InvariantCulture, $"<br><span class=\"wn-muted\" style=\"font-size:13px;color:{p.Muted};\">{E(line)}</span>");
            }

            if (!string.IsNullOrEmpty(pill))
            {
                sb.Append(CultureInfo.InvariantCulture, $"<br><span class=\"wn-accent\" style=\"font-size:13px;color:{p.Accent};\">{E(pill)}</span>");
            }

            sb.Append(after).Append("</td></tr>");
        }

        // A recommended title: a card, or a small row in the list style.
        async Task TitleAsync(Pick pick)
        {
            var it = pick.Item;
            var reason = cfg.ShowReason ? pick.Reasons.FirstOrDefault() : null;
            var link = cfg.ShowButton ? JellyfinLink(cfg, it) : null;
            var facts = Facts(it, t, cfg);
            if (list)
            {
                await SmallRowAsync(it, facts, reason, link, Said(it)).ConfigureAwait(false);
                return;
            }

            ct.ThrowIfCancellationRequested();
            var src = await posters.SrcAsync(it, 300).ConfigureAwait(false);
            var img = !posters.Enabled
                ? string.Empty
                : src is not null
                    ? $"<td width=\"136\" class=\"wn-pcell\" style=\"width:136px;padding:14px 0 14px 14px;vertical-align:top;\"><img src=\"{E(src)}\" width=\"120\" alt=\"\" class=\"wn-poster\" style=\"display:block;width:120px;max-width:100%;border-radius:8px;\"></td>"
                    : $"<td width=\"136\" class=\"wn-pcell\" style=\"width:136px;padding:14px 0 14px 14px;vertical-align:top;\"><div class=\"wn-tile wn-poster\" style=\"width:120px;height:180px;border-radius:8px;background:{p.Tile};\"></div></td>";
            sb.Append(CultureInfo.InvariantCulture, $"""
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" class="wn-box" style="margin:0 0 18px;border:1px solid {p.Border};border-radius:12px;border-collapse:separate;">
<tr>{img}<td class="wn-tcell" style="padding:14px 16px 14px 14px;vertical-align:top;">
<div class="wn-title wn-ink" style="font-family:Georgia,serif;font-size:19px;line-height:1.25;color:{p.Ink};"><b>{E(it.Name)}</b></div>
""");
            if (facts.Length > 0)
            {
                sb.Append(CultureInfo.InvariantCulture, $"<div class=\"wn-muted\" style=\"font-size:13px;color:{p.Muted};margin-top:3px;\">{E(facts)}</div>");
            }

            if (!string.IsNullOrEmpty(reason))
            {
                sb.Append(CultureInfo.InvariantCulture, $"<div style=\"margin-top:8px;\"><span class=\"wn-pill\" style=\"display:inline-block;padding:3px 9px;border-radius:12px;background:{p.Pill};color:{p.Accent};font-size:12px;line-height:1.4;\">{E(reason)}</span></div>");
            }

            if (cfg.ShowTagline && !string.IsNullOrWhiteSpace(it.Tagline))
            {
                sb.Append(CultureInfo.InvariantCulture, $"<div class=\"wn-muted\" style=\"font-style:italic;font-size:14px;color:{p.Muted};margin-top:10px;\">“{E(it.Tagline)}”</div>");
            }

            if (cfg.ShowOverview && !string.IsNullOrWhiteSpace(it.Overview))
            {
                sb.Append(CultureInfo.InvariantCulture, $"<div class=\"wn-ink\" style=\"font-size:14px;line-height:1.5;margin-top:8px;color:{p.Ink};\">{E(Cut(it.Overview, cfg.OverviewLength))}</div>");
            }

            if (link is not null)
            {
                sb.Append(CultureInfo.InvariantCulture, $"<div style=\"margin-top:12px;\"><a href=\"{E(link)}\" style=\"display:inline-block;background:{accent};color:#fff;text-decoration:none;font-size:13px;padding:7px 14px;border-radius:8px;\">{E(t.OpenInJellyfin)}</a></div>");
            }

            sb.Append(Said(it)).Append("</td></tr></table>");
        }

        async Task TitlesAsync(IEnumerable<Pick> picks)
        {
            if (list)
            {
                sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\">");
            }

            foreach (var pick in picks)
            {
                await TitleAsync(pick).ConfigureAwait(false);
            }

            if (list)
            {
                sb.Append("</table>");
            }
        }

        var first = true;
        string Top()
        {
            var top = first ? "4px" : "26px";
            first = false;
            return top;
        }

        foreach (var section in EmailLayout.Order(cfg))
        {
            switch (section)
            {
                case "watched" when cfg.ShowWatched && c.Watched.Count > 0:
                    sb.Append(H2(t.WhatYouWatched, null, Top()));
                    sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\">");
                    foreach (var w in c.Watched.Take(Math.Max(1, cfg.WatchedCount)))
                    {
                        var what = w.Episodes > 1
                            ? string.Format(CultureInfo.InvariantCulture, t.Episodes, w.Episodes)
                            : w.Episodes == 1 ? t.OneEpisode : t.Movie;
                        var year = w.Item.ProductionYear?.ToString(CultureInfo.InvariantCulture);
                        await SmallRowAsync(w.Item, year is null ? what : $"{year} · {what}", null, null).ConfigureAwait(false);
                    }

                    sb.Append("</table>");
                    break;

                case "stats" when c.Stats is { } st:
                    sb.Append(H2(st.Title, null, Top()));
                    sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\"><tr>");
                    foreach (var (value, label) in new[]
                    {
                        (st.Movies.ToString(CultureInfo.InvariantCulture), t.StatMovies),
                        (st.Episodes.ToString(CultureInfo.InvariantCulture), t.StatEpisodes),
                        (Math.Round(st.Hours).ToString(CultureInfo.InvariantCulture), t.StatHours),
                    })
                    {
                        sb.Append(CultureInfo.InvariantCulture, $"""
<td width="33%" style="padding:0 4px;"><div class="wn-tile" style="background:{p.Tile};border-radius:10px;padding:12px 6px;text-align:center;">
<div class="wn-accent" style="font-family:Georgia,serif;font-size:28px;color:{p.Accent};line-height:1;">{value}</div>
<div class="wn-muted" style="font-size:12px;color:{p.Muted};margin-top:4px;text-transform:uppercase;letter-spacing:1px;">{E(label)}</div></div></td>
""");
                    }

                    sb.Append("</tr></table>");
                    if (st.TopGenres.Count > 0)
                    {
                        sb.Append(CultureInfo.InvariantCulture, $"<p class=\"wn-ink\" style=\"font-size:14px;margin:12px 0 0;color:{p.Ink};\"><b>{E(t.StatGenres)}:</b> {E(string.Join(", ", st.TopGenres))}</p>");
                    }

                    if (st.TopSeries.Count > 0)
                    {
                        var top = string.Join(", ", st.TopSeries.Select(x => $"{x.Name} ({(x.Episodes == 1 ? t.OneEpisode : string.Format(CultureInfo.InvariantCulture, t.Episodes, x.Episodes))})"));
                        sb.Append(CultureInfo.InvariantCulture, $"<p class=\"wn-ink\" style=\"font-size:14px;margin:6px 0 0;color:{p.Ink};\"><b>{E(t.StatSeries)}:</b> {E(top)}</p>");
                    }

                    break;

                case "continue" when c.Continue.Count > 0:
                    sb.Append(H2(t.ContinueTitle, t.ContinueIntro, Top()));
                    sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\">");
                    foreach (var item in c.Continue)
                    {
                        await SmallRowAsync(item.Item, item.Detail, null, cfg.ShowButton ? JellyfinLink(cfg, item.Item) : null).ConfigureAwait(false);
                    }

                    sb.Append("</table>");
                    break;

                case "series" when c.Radar.Count > 0:
                    sb.Append(H2(t.RadarTitle, t.RadarIntro, Top()));
                    sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\">");
                    foreach (var item in c.Radar)
                    {
                        await SmallRowAsync(item.Item, item.Detail, null, cfg.ShowButton ? JellyfinLink(cfg, item.Item) : null).ConfigureAwait(false);
                    }

                    sb.Append("</table>");
                    break;

                case "picks":
                    sb.Append(H2(t.PicksTitle, t.PicksIntro, Top()));
                    if (c.Picks.Count == 0)
                    {
                        sb.Append(CultureInfo.InvariantCulture, $"<p class=\"wn-ink\" style=\"font-size:15px;color:{p.Ink};\">{E(t.NoPicks)}</p>");
                    }

                    await TitlesAsync(c.Picks).ConfigureAwait(false);
                    break;

                case "themed" when c.ThemeTitle is { } themeTitle && c.Themed.Count > 0:
                    sb.Append(H2(themeTitle, c.ThemeIntro, Top()));
                    await TitlesAsync(c.Themed).ConfigureAwait(false);
                    break;

                case "anniversaries" when c.Anniversaries.Count > 0:
                    sb.Append(H2(t.AnniversariesTitle, t.AnniversariesIntro, Top()));
                    await TitlesAsync(c.Anniversaries).ConfigureAwait(false);
                    break;
            }
        }

        var unsubscribe = c.UnsubscribeUrl is { } unsubUrl
            ? $"{E(t.UnsubLine)} <a href=\"{E(unsubUrl)}\" class=\"wn-muted\" style=\"color:{p.Muted};\">{E(t.UnsubLink)}</a>"
            : E(t.UnsubNoLink);
        var custom = string.IsNullOrWhiteSpace(cfg.CustomFooter) ? string.Empty : E(EmailLayout.Fill(cfg.CustomFooter, c)) + "<br>";
        sb.Append(CultureInfo.InvariantCulture, $"""
<div style="height:8px;line-height:8px;">&nbsp;</div>
</td></tr>
<tr><td class="wn-muted" style="padding:16px 28px;font-size:12px;color:{p.Muted};text-align:center;line-height:1.6;">
{custom}{E(t.Footer)} · What's Next<br>
{unsubscribe}
</td></tr></table></td></tr></table></body></html>
""");
        return sb.ToString();
    }

    /// <summary>The plain-text version of the email, for mail apps that don't show HTML.</summary>
    public static string RenderText(NewsletterContent c, PluginConfiguration cfg)
    {
        var t = c.Texts;
        var sb = new StringBuilder();
        // Not the subject: mail apps would show it twice in the inbox
        sb.AppendLine(PreviewLine(c)).AppendLine();
        if (!string.IsNullOrWhiteSpace(cfg.Greeting))
        {
            sb.AppendLine(EmailLayout.Fill(cfg.Greeting, c)).AppendLine();
        }

        if (!string.IsNullOrEmpty(c.Note))
        {
            sb.AppendLine(c.Note).AppendLine();
        }

        void Titles(string title, string? intro, IReadOnlyCollection<Pick> picks)
        {
            if (picks.Count == 0)
            {
                return;
            }

            sb.AppendLine(title.ToUpperInvariant());
            if (!string.IsNullOrEmpty(intro))
            {
                sb.AppendLine(intro);
            }

            foreach (var p in picks)
            {
                var facts = Facts(p.Item, t, cfg);
                sb.AppendLine().AppendLine(facts.Length > 0 ? $"* {p.Item.Name} ({facts})" : $"* {p.Item.Name}");
                if (cfg.ShowReason && p.Reasons.FirstOrDefault() is { } reason)
                {
                    sb.AppendLine("  " + reason);
                }
            }

            sb.AppendLine();
        }

        foreach (var section in EmailLayout.Order(cfg))
        {
            switch (section)
            {
                case "watched" when cfg.ShowWatched && c.Watched.Count > 0:
                    sb.AppendLine(t.WhatYouWatched.ToUpperInvariant());
                    foreach (var w in c.Watched.Take(Math.Max(1, cfg.WatchedCount)))
                    {
                        sb.AppendLine("- " + w.Item.Name);
                    }

                    sb.AppendLine();
                    break;
                case "stats" when c.Stats is { } st:
                    sb.AppendLine(st.Title.ToUpperInvariant())
                        .AppendLine(string.Create(CultureInfo.InvariantCulture, $"{st.Movies} {t.StatMovies} · {st.Episodes} {t.StatEpisodes} · {Math.Round(st.Hours)} {t.StatHours}"));
                    if (st.TopGenres.Count > 0)
                    {
                        sb.AppendLine($"{t.StatGenres}: {string.Join(", ", st.TopGenres)}");
                    }

                    sb.AppendLine();
                    break;
                case "continue" when c.Continue.Count > 0:
                    sb.AppendLine(t.ContinueTitle.ToUpperInvariant());
                    foreach (var item in c.Continue)
                    {
                        sb.AppendLine($"- {item.Item.Name}: {item.Detail}");
                    }

                    sb.AppendLine();
                    break;
                case "series" when c.Radar.Count > 0:
                    sb.AppendLine(t.RadarTitle.ToUpperInvariant());
                    foreach (var item in c.Radar)
                    {
                        sb.AppendLine($"- {item.Item.Name}: {item.Detail}");
                    }

                    sb.AppendLine();
                    break;
                case "picks":
                    Titles(t.PicksTitle, t.PicksIntro, c.Picks);
                    break;
                case "themed" when c.ThemeTitle is { } themeTitle:
                    Titles(themeTitle, c.ThemeIntro, c.Themed);
                    break;
                case "anniversaries":
                    Titles(t.AnniversariesTitle, t.AnniversariesIntro, c.Anniversaries);
                    break;
            }
        }

        if (!string.IsNullOrWhiteSpace(cfg.CustomFooter))
        {
            sb.AppendLine(EmailLayout.Fill(cfg.CustomFooter, c));
        }

        sb.AppendLine("--").AppendLine(c.UnsubscribeUrl is { } u ? $"{t.UnsubLine} {t.UnsubLink}: {u}" : t.UnsubNoLink);
        return sb.ToString();
    }
}
