// Renders sample emails with made-up titles into the folder given as first argument, in several styles,
// so the layout can be looked at (for example at phone width) without a Jellyfin server.
using Jellyfin.Plugin.WhatsNext.Configuration;
using Jellyfin.Plugin.WhatsNext.Newsletter;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;

var output = args.Length > 0 ? args[0] : "email-samples";
Directory.CreateDirectory(output);

static T WithPoster<T>(T item)
    where T : BaseItem
{
    item.Id = Guid.NewGuid();
    item.ImageInfos =
    [
        new ItemImageInfo { Type = ImageType.Primary, Path = "poster.jpg" },
        new ItemImageInfo { Type = ImageType.Backdrop, Path = "backdrop.jpg" },
    ];
    return item;
}

static Movie Film(string name, int year, string[] genres, int minutes, float rating, string overview, string? tagline = null) =>
    WithPoster(new Movie
    {
        Name = name,
        ProductionYear = year,
        Genres = genres,
        RunTimeTicks = TimeSpan.FromMinutes(minutes).Ticks,
        CommunityRating = rating,
        Overview = overview,
        Tagline = tagline,
    });

static Series Show(string name, int year, string[] genres, float rating, string overview) =>
    WithPoster(new Series { Name = name, ProductionYear = year, Genres = genres, CommunityRating = rating, Overview = overview });

static Pick P(BaseItem item, string reason)
{
    var p = new Pick { Item = item };
    p.Reasons.Add(reason);
    return p;
}

NewsletterContent Sample(Texts t)
{
    var it = t.Lang == "it";
    var madoka1 = Film(
        "Puella Magi Madoka Magica Parte 1: L'inizio della storia", 2012, ["Thriller", "Animazione", "Fantasy"], 131, 7.6f,
        "Due studentesse, Madoka Kaname e Sayaka Miki, sono avvicinate da uno strano essere che promette di esaudire un desiderio in cambio di un contratto: diventare ragazze magiche e combattere le streghe.",
        "Il film ripercorre la storia della serie televisiva narrata nei primi otto episodi.");
    var arrival = Film("Arrival", 2016, ["Fantascienza", "Dramma"], 116, 7.6f,
        "Quando dodici misteriose navi atterrano sulla Terra, la linguista Louise Banks guida una squadra di esperti per capire se gli alieni arrivano in pace.",
        "Perché sono qui?");
    var dark = Show("Dark", 2017, ["Mistero", "Fantascienza", "Dramma"], 8.4f,
        "La scomparsa di due ragazzi in una piccola città tedesca porta alla luce i segreti di quattro famiglie e un mistero che attraversa tre generazioni.");
    var holiday = Film("Mamma, ho perso l'aereo", 1990, ["Commedia", "Famiglia"], 103, 7.4f,
        "Kevin, otto anni, viene dimenticato a casa dalla famiglia partita per le vacanze di Natale e deve difendere la casa da due ladri maldestri.");
    var klaus = Film("Klaus - I segreti del Natale", 2019, ["Animazione", "Avventura", "Commedia"], 97, 8.2f,
        "Un postino viziato viene spedito in un'isola gelida dove stringe amicizia con un falegname solitario che costruisce giocattoli.");
    var lotr = Film("Il Signore degli Anelli - La compagnia dell'anello", 2001, ["Avventura", "Fantasy"], 179, 8.4f,
        "Il giovane hobbit Frodo eredita un anello dal potere immenso e parte con otto compagni per distruggerlo.");

    var c = new NewsletterContent
    {
        Texts = t,
        UserName = "Mario",
        Heading = it ? "La tua settimana sullo schermo" : "Your week on screen",
        Range = t.DateRange(new DateTime(2026, 12, 11), new DateTime(2026, 12, 18)),
        UnsubscribeUrl = "https://jellyfin.example.com/WhatsNext/Unsubscribe?user=x&token=y",
    };
    c.Subject = "🎬 " + (it ? "La tua settimana su Jellyfin" : "Your week on Jellyfin") + " · " + c.Range;
    c.Watched =
    [
        new WatchedTitle { Item = Film("Puella Magi Madoka Magica: Parte 3 - La storia della ribellione", 2013, ["Animazione"], 116, 7.9f, string.Empty), Last = DateTime.UtcNow },
        new WatchedTitle { Item = Show("Severance", 2022, ["Dramma", "Mistero"], 8.4f, string.Empty), Last = DateTime.UtcNow, Episodes = 4 },
        new WatchedTitle { Item = Film("Dune - Parte due", 2024, ["Fantascienza"], 166, 8.1f, string.Empty), Last = DateTime.UtcNow },
    ];
    c.Stats = new WatchStats
    {
        Title = string.Format(t.StatsMonth, t.Months[10]),
        Movies = 6,
        Episodes = 23,
        Series = 3,
        Hours = 31.4,
        TopGenres = it ? ["Fantascienza", "Dramma", "Animazione"] : ["Science fiction", "Drama", "Animation"],
        TopSeries = [("Severance", 9), ("The Bear", 8)],
    };
    c.Continue =
    [
        new ContinueTitle { Item = Show("The Bear", 2022, ["Commedia"], 8.6f, string.Empty), Detail = string.Format(t.NextEpisode, "S2·E5 – Pesce"), LastPlayed = DateTime.UtcNow },
        new ContinueTitle { Item = Film("Oppenheimer", 2023, ["Dramma"], 180, 8.1f, string.Empty), Detail = string.Format(t.StoppedAtOf, "1h 12m", "3h 00m"), LastPlayed = DateTime.UtcNow },
    ];
    c.Picks =
    [
        P(madoka1, string.Format(t.ReasonDirector, "Puella Magi Madoka Magica: Parte 3 - La storia della ribellione", "宮本幸裕")),
        P(arrival, string.Format(t.ReasonDirector, "Dune - Parte due", "Denis Villeneuve")),
        P(dark, string.Format(t.ReasonSimilar, "Severance")),
    ];
    c.ThemeTitle = t.Occasions["christmas"].Title;
    c.ThemeIntro = t.Occasions["christmas"].Intro;
    c.Themed = [P(klaus, t.Occasions["christmas"].Pill), P(holiday, t.Rewatch)];
    c.Anniversaries = [P(lotr, string.Format(t.AnniversaryPill, 25, "19 " + t.Months[11] + " 2001"))];
    return c;
}

async Task Render(string file, Texts t, Action<PluginConfiguration> setup)
{
    var cfg = new PluginConfiguration { PublicUrl = "https://jellyfin.example.com" };
    setup(cfg);
    var content = Sample(t);
    if (!string.IsNullOrWhiteSpace(cfg.CustomSubject))
    {
        content.Subject = EmailLayout.Fill(cfg.CustomSubject, content);
    }

    var posters = new PosterSet(null!, cfg.Images == ImageMode.None ? PosterMode.None : PosterMode.Linked, cfg.PublicUrl);
    var html = await HtmlRenderer.RenderAsync(content, cfg, posters, CancellationToken.None);
    await File.WriteAllTextAsync(Path.Combine(output, file + ".html"), html);
    await File.WriteAllTextAsync(Path.Combine(output, file + ".txt"), HtmlRenderer.RenderText(content, cfg));
    Console.WriteLine("wrote " + file);
}

await Render("cards-auto-it", Texts.Italian, _ => { });
await Render("cards-dark-it", Texts.Italian, c => c.Theme = EmailTheme.Dark);
await Render("list-light-en", Texts.English, c =>
{
    c.Style = EmailStyle.List;
    c.Theme = EmailTheme.Light;
    c.AccentColor = "#d6457b";
});
await Render("custom-it", Texts.Italian, c =>
{
    c.Greeting = "Ciao {nome}! Ecco cosa ti aspetta questa settimana.";
    c.CustomFooter = "Buona visione dalla famiglia Rossi";
    c.SectionOrder = ["picks", "continue", "themed", "anniversaries", "stats", "watched"];
    c.ShowOverview = false;
    c.ShowTagline = false;
    c.AccentColor = "#1f8a70";
});
await Render("header-backdrop-it", Texts.Italian, c =>
{
    c.HeaderBackground = HeaderBackground.Backdrop;
    c.HeaderCentered = true;
    c.CustomKicker = "Cinema di casa Rossi";
});
await Render("header-solid-en", Texts.English, c =>
{
    c.HeaderBackground = HeaderBackground.Gradient;
    c.HeaderColor1 = "#ffd36b";
    c.HeaderColor2 = "#ff9a76";
    c.HeaderText = HeaderTextColour.Black;
    c.ShowKicker = false;
    c.ShowRange = false;
});
