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
    item.Id = new Guid(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(item.Name ?? string.Empty)));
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
    string L(string en, string itText) => it ? itText : en;
    string[] G(params string[] pairs) => pairs.Select(x => L(x.Split('|')[0], x.Split('|')[1])).ToArray();

    var prestige = Film(L("The Prestige", "The Prestige"), 2006, G("Drama|Dramma", "Mystery|Mistero", "Thriller|Thriller"), 130, 8.5f,
        L("Two rival magicians in Victorian London push their obsession to dangerous lengths to create the ultimate illusion.",
          "Nella Londra vittoriana due illusionisti rivali spingono la loro ossessione fino al limite per creare il trucco perfetto."),
        L("Are you watching closely?", "Stai guardando attentamente?"));
    var arrival = Film("Arrival", 2016, G("Science fiction|Fantascienza", "Drama|Dramma"), 116, 7.9f,
        L("When twelve mysterious spacecraft land around the world, a linguist leads the team trying to understand why they came.",
          "Quando dodici misteriose navi atterrano sulla Terra, una linguista guida la squadra che cerca di capire perché sono qui."),
        L("Why are they here?", "Perché sono qui?"));
    var moonrise = Film("Moonrise Kingdom", 2012, G("Comedy|Commedia", "Romance|Sentimentale"), 94, 7.8f,
        L("Two twelve-year-olds fall in love and run away together, and a small New England island town turns upside down to find them.",
          "Due dodicenni si innamorano e scappano insieme, e un'isoletta del New England si mette sottosopra per ritrovarli."));
    var dark = Show("Dark", 2017, G("Mystery|Mistero", "Science fiction|Fantascienza", "Drama|Dramma"), 8.7f,
        L("The disappearance of two children in a small German town exposes the secrets of four families across three generations.",
          "La scomparsa di due ragazzi in una piccola città tedesca porta alla luce i segreti di quattro famiglie lungo tre generazioni."));
    var klaus = Film("Klaus", 2019, G("Animation|Animazione", "Adventure|Avventura", "Comedy|Commedia"), 97, 8.2f,
        L("A spoiled postman sent to a frozen island town befriends a reclusive toymaker.",
          "Un postino viziato, spedito in un'isola gelida, stringe amicizia con un falegname solitario che costruisce giocattoli."));
    var homeAlone = Film(L("Home Alone", "Mamma, ho perso l'aereo"), 1990, G("Comedy|Commedia", "Family|Famiglia"), 103, 7.7f,
        L("Eight-year-old Kevin is left behind when his family flies off for Christmas, and has to defend the house from two burglars.",
          "Kevin, otto anni, viene dimenticato a casa dalla famiglia partita per Natale e deve difendere la casa da due ladri maldestri."));
    var lotr = Film(L("The Lord of the Rings: The Fellowship of the Ring", "Il Signore degli Anelli - La compagnia dell'anello"), 2001,
        G("Adventure|Avventura", "Fantasy|Fantasy"), 179, 8.9f,
        L("A young hobbit inherits a ring of terrible power and sets out with eight companions to destroy it.",
          "Il giovane hobbit Frodo eredita un anello dal potere immenso e parte con otto compagni per distruggerlo."));

    var interstellar = L("Interstellar", "Interstellar");
    var budapest = L("The Grand Budapest Hotel", "Grand Budapest Hotel");
    var c = new NewsletterContent
    {
        Texts = t,
        UserName = "Alex",
        Heading = it ? "La tua settimana sullo schermo" : "Your week on screen",
        Range = t.DateRange(new DateTime(2026, 12, 11), new DateTime(2026, 12, 18)),
        UnsubscribeUrl = "https://jellyfin.example.com/WhatsNext/Unsubscribe?user=x&token=y",
        FeedbackUrl = (item, what) => $"https://jellyfin.example.com/WhatsNext/Feedback?user=x&item={item:N}&what={what}&token=y",
    };
    c.Subject = (it ? "La tua settimana su Jellyfin" : "Your week on Jellyfin") + " · " + c.Range;
    c.Watched =
    [
        new WatchedTitle { Item = Film(interstellar, 2014, G("Science fiction|Fantascienza"), 169, 8.7f, string.Empty), Last = DateTime.UtcNow },
        new WatchedTitle { Item = Show("Stranger Things", 2016, G("Science fiction|Fantascienza", "Horror|Horror"), 8.6f, string.Empty), Last = DateTime.UtcNow, Episodes = 4 },
        new WatchedTitle { Item = Film(budapest, 2014, G("Comedy|Commedia"), 99, 8.1f, string.Empty), Last = DateTime.UtcNow },
    ];
    c.Stats = new WatchStats
    {
        Title = string.Format(t.StatsMonth, t.Months[10]),
        Movies = 6,
        Episodes = 23,
        Series = 3,
        Hours = 31.4,
        TopGenres = G("Science fiction|Fantascienza", "Comedy|Commedia", "Drama|Dramma"),
        TopSeries = [("Stranger Things", 9), ("Breaking Bad", 8)],
    };
    c.Continue =
    [
        new ContinueTitle { Item = Show("Breaking Bad", 2008, G("Drama|Dramma", "Crime|Crime"), 9.5f, string.Empty), Detail = string.Format(t.NextEpisode, "S3·E7 – " + L("One Minute", "Un minuto")), LastPlayed = DateTime.UtcNow },
        new ContinueTitle { Item = Film(L("Gladiator", "Il gladiatore"), 2000, G("Action|Azione", "Drama|Dramma"), 155, 8.5f, string.Empty), Detail = string.Format(t.StoppedAtOf, "1h 05m", "2h 35m"), LastPlayed = DateTime.UtcNow },
    ];
    c.Radar =
    [
        new ContinueTitle { Item = Show("Stranger Things", 2016, G("Science fiction|Fantascienza", "Horror|Horror"), 8.7f, string.Empty), Detail = string.Format(t.RadarNewMany, "S05E05–E07", t.RadarReadyMany) + " · Netflix", LastPlayed = DateTime.UtcNow },
        new ContinueTitle { Item = Show("Breaking Bad", 2008, G("Drama|Dramma", "Crime|Crime"), 9.5f, string.Empty), Detail = string.Format(t.RadarSeason, 6, "14 " + t.Months[0]) + " · AMC", LastPlayed = DateTime.UtcNow },
    ];
    c.Picks =
    [
        P(prestige, string.Format(t.ReasonDirector, interstellar, "Christopher Nolan")),
        P(arrival, string.Format(t.ReasonSimilar, interstellar)),
        P(dark, string.Format(t.ReasonSimilar, "Stranger Things")),
        P(moonrise, string.Format(t.ReasonDirector, budapest, "Wes Anderson")),
    ];
    c.ThemeTitle = t.Occasions["christmas"].Title;
    c.ThemeIntro = t.Occasions["christmas"].Intro;
    c.Themed = [P(klaus, t.Occasions["christmas"].Pill), P(homeAlone, t.Rewatch)];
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

foreach (var (lang, t) in new[] { ("en", Texts.English), ("it", Texts.Italian) })
{
    var en = lang == "en";
    await Render("cards-auto-" + lang, t, _ => { });

    // For the guide's pictures: the picks first, as tall as a phone.
    string[] picksFirst = ["picks", "themed", "anniversaries", "radar", "continue", "stats", "watched"];
    await Render("cards-light-" + lang, t, c =>
    {
        c.Theme = EmailTheme.Light;
        c.SectionOrder = picksFirst;
    });
    await Render("cards-dark-" + lang, t, c =>
    {
        c.Theme = EmailTheme.Dark;
        c.SectionOrder = picksFirst;
    });
    await Render("list-light-" + lang, t, c =>
    {
        c.Style = EmailStyle.List;
        c.Theme = EmailTheme.Light;
        c.AccentColor = "#d6457b";
        c.SectionOrder = picksFirst;
    });
    await Render("custom-" + lang, t, c =>
    {
        c.Greeting = en ? "Hi {name}! Here is what's waiting for you this week." : "Ciao {nome}! Ecco cosa ti aspetta questa settimana.";
        c.CustomFooter = en ? "Enjoy the show!" : "Buona visione!";
        c.SectionOrder = ["picks", "continue", "themed", "anniversaries", "stats", "watched"];
        c.ShowOverview = false;
        c.ShowTagline = false;
        c.AccentColor = "#1f8a70";
    });
    await Render("header-backdrop-" + lang, t, c =>
    {
        c.HeaderBackground = HeaderBackground.Backdrop;
        c.HeaderCentered = true;
        c.CustomKicker = en ? "Movie night at home" : "Serata cinema a casa";
    });
    await Render("header-solid-" + lang, t, c =>
    {
        c.HeaderBackground = HeaderBackground.Gradient;
        c.HeaderColor1 = "#ffd36b";
        c.HeaderColor2 = "#ff9a76";
        c.HeaderText = HeaderTextColour.Black;
        c.ShowKicker = false;
        c.ShowRange = false;
    });
}
