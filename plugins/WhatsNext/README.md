# What's Next for Jellyfin

![What's Next](../../docs/whatsnext/img/social.png)

*[Leggi in italiano](README.it.md)* · **[Documentation with screenshots](https://devengreys25.github.io/jellyfin-reef/whatsnext/)**

What's Next emails each user of your Jellyfin server a short list of **titles already in your library that they
haven't watched yet**, picked from what they watched recently.

- **Smart personal picks**: each user's taste is built from everything they watched (recent views, rewatches and favourites count more; titles marked "don't like" count against) and matched with every unwatched title by genre, keywords, director, writers, actors, studio and decade. It also uses what viewers with similar taste on your server watched, and keeps the list varied. The *Classic* way (similar titles, same director or actors of the latest views) is still available.
  Each pick says why it was chosen ("Similar to *Arrival*", "Same director as *Dune*: Denis Villeneuve"…).
- **Only unwatched titles**: a series counts as watched as soon as one episode is, so half-watched shows are not suggested again.
- **Your libraries, your choice**: pick which libraries the recommendations come from (for example only *Movies* and *TV shows*).
- **Your schedule**: every week, twice a month or once a month, on the day and at the time you choose.
  If the server is off at that time, the email goes out when Jellyfin starts again.
- **Themed picks**: before Christmas, Halloween, Valentine's Day or a film day (Star Wars Day on 4 May, Back to the
  Future Day on 21 October…), a section with up to 3 titles for the occasion.
- **To finish**: films started and series with a next episode, left for a few days.
- **In numbers**: a monthly summary of what was watched (films, episodes, hours, genres), and a year in review in January.
- **"Not interested" and "Already seen"** under each title of the email: one tap, no sign-in, and it doesn't come back.
- **Anniversaries**: films in your library that turn 10, 20, 25, 30… years before the next email.
- **Your own occasions**: switch off the built-in ones you don't want and add yours (a name, the days, and a collection,
  genre or keyword to take the titles from).
- **No repeats**: a title that was recommended doesn't come back for a number of weeks you set.
- **Playlist**: the picks also land in a playlist of each user, ready in the Jellyfin apps.
- **Telegram, Discord and ntfy** as well as email (or instead of it), each switched on and set up in the settings.
- **Unsubscribe link** in every email, and the one-click "Unsubscribe" button of Gmail and other mail apps.
- **Your look**: cards or compact list, light/dark/automatic theme, your colour, the details you want, your own texts
  and the order of the sections. Made for phones, with posters loaded from your server (no attachments).
- **English and Italian**, for both the settings page and the emails.
- **Private**: it only reads your Jellyfin library. No external services, no API keys, no accounts.

It needs **Jellyfin 12.x** and an email account to send from (any provider with SMTP, such as Gmail).

## Install

1. In Jellyfin go to **Dashboard → Plugins → Repositories** and add:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
   ```
2. Open the **Catalog**, find **What's Next**, install it and restart Jellyfin.

Updates then show up in Jellyfin like those of any other plugin.

<details>
<summary>Manual install</summary>

Download the zip of the latest [release](https://github.com/Devengreys25/jellyfin-reef/releases),
unzip it into a folder called `What's Next_<version>` inside Jellyfin's `plugins` folder
(`/var/lib/jellyfin/plugins` on Debian/Ubuntu, `config/plugins` in Docker) and restart Jellyfin.

</details>

<details>
<summary>Build from source</summary>

With the [.NET 10 SDK](https://dotnet.microsoft.com/download) (or Docker) on the Jellyfin server:

```bash
git clone https://github.com/Devengreys25/jellyfin-reef.git
cd jellyfin-reef/plugins/WhatsNext
bash install.sh                   # or: bash install.sh /path/to/jellyfin/config/plugins
```

The script builds the plugin, removes older versions, installs it and restarts Jellyfin (systemd).

</details>

## Set up

**Dashboard → Plugins → What's Next**:

1. **When to send it**: how often, which day and at what time. The date of the next email is shown below.
2. **Recipients**: tick the users who get the email and write their address. Each user gets picks based on their own viewing.
3. **Libraries to pick titles from**: tick the libraries recommendations come from. With none ticked, all are used.
4. **Content**: the email language, how many titles, and after how many weeks a title can come back.
5. **Email (SMTP)**: your email account. With Gmail: `smtp.gmail.com`, port `587`, STARTTLS on, your full address as
   user and an [app password](https://myaccount.google.com/apppasswords) (it needs 2-Step Verification).
6. **Other channels** (optional): switch on Telegram, Discord or ntfy, then write each recipient's destination under
   their name in Recipients:
   - *Telegram*: create a bot with [@BotFather](https://t.me/BotFather) and paste its token; each recipient writes
     `/start` to the bot, and their chat id (a number, e.g. from @userinfobot) goes under their name.
   - *Discord*: a webhook URL per recipient (channel settings → Integrations → Webhooks).
   - *ntfy*: the server (`https://ntfy.sh` or your own), an access token if the topic is protected, and a topic per recipient.
7. **Save**, then **Preview** to see the email in a new tab and **Send test** to get it right away.

The plugin sends the emails at the chosen time by itself. If the server is off then, they go out when Jellyfin starts
again (after a long time off, just one email; if the next one is less than 12 hours away, it waits for that). If sending
fails, it tries again every hour, only for who got nothing, or only on the channel that didn't work. The settings page shows when the last email went out. The task *Send What's Next
emails* (Dashboard → Scheduled Tasks) has no trigger of its own: run it by hand to send the emails at once.

## How the picks are made

For the titles each user watched in the period (up to 8), What's Next looks at:

| Source | Weight |
|---|---|
| Jellyfin's own "similar items" | high, decreasing with rank |
| Other titles by the same director | high |
| Other titles with the same actors (top 4) | medium |

Titles the user has watched or started, and titles recommended in the last weeks, are left out. So are other films
of a saga the user has already started (one "Harry Potter" seen, the rest are known): this uses the TMDB collection in
the metadata (or the title, when that is missing) and can be turned off in the settings. An email also holds at most
one film per saga: for a saga not started yet, the first film is suggested ("Paddington", not also "Paddington 2").
A film left halfway is never recommended: it shows up in "Pick up where you left off". If there are not
enough picks, the best-rated unwatched titles fill the list. If the user watched nothing in the period, the month
before is used.

The "in numbers" summary counts each title on the day it was last watched: a film watched in March and again in June
counts in June. Jellyfin doesn't keep a full viewing history, so the numbers are a good approximation, not a log.

## Troubleshooting

- **The plugin doesn't show up or says "NotSupported"**: check that the plugin folder holds
  `Jellyfin.Plugin.WhatsNext.dll` and `meta.json`, and that Jellyfin is 12.x. The Jellyfin log says why.
- **Sending fails**: the "Send test" message shows the SMTP server's error. With Gmail it is almost always the app password.
- **Port**: 587 with STARTTLS or 465, whichever your provider gives.
- **No posters**: they come from the images Jellyfin saved; a title without a primary image gets a grey box.
- **Few picks**: check the ticked libraries. With only a movie library ticked, series are never suggested.

## Translations

The texts live in two places: `Jellyfin.Plugin.WhatsNext/Newsletter/Texts.cs` (emails) and
`Jellyfin.Plugin.WhatsNext/Web/config.js` (settings page). To add a language, copy the English block in both,
translate it and open a pull request.

## Upgrading from "Newsletter settimanale"

What's Next is the new name of that plugin (same plugin id). Settings, recipients and the history of recommended
titles are carried over, and the emails stay in Italian. Remove the old `Newsletter settimanale_*` folder from the
plugins folder (`install.sh` does it for you).

## License

[MIT](LICENSE). What's Next is not affiliated with the Jellyfin project.

Part of [Reef](../../README.md), written mostly with AI: [how it's made](../../README.md#how-its-made).
