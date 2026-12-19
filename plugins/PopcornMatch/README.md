# Popcorn Match for Jellyfin

![Popcorn Match](assets/banner-en.png)

*[Leggi in italiano](README.it.md)* · **[Documentation with screenshots](https://devengreys25.github.io/popcorn-match/)**

Popcorn Match ends the "what shall we watch?" debate. A button in the Jellyfin header opens a swipe screen:
everyone goes through the same deck of titles from your library, ♥ if they're in, ✕ if not, and when everyone
likes a title it's a **match**. Start it on the TV and get the popcorn.

![Screens](assets/screens-en.png)

- **Together or alone**: a session for the whole sofa with matches, or a solo round that ends with your own shortlist.
- **Join with a QR**: a big QR and a 4-character code on screen. The others scan it with the phone camera, tap
  **Scan the QR** in the app, or type the code.
- **Filters**: movies or TV shows, genres, maximum length, only titles you haven't watched.
- **Details on tap**: plot, tagline, director, cast, runtime, audio and subtitle languages, quality (1080p, 4K, HDR).
- **Scores**: audience rating and, when your metadata has it, the **Rotten Tomatoes** score.
- **Undo**: go back up to 3 swipes. Matches already found are kept.
- **Super like**: one per session, with a cheeky **provocation** ("Say no and you're on popcorn duty tonight").
  The others see the card highlighted, get a "Hold it." if they try to pass, and if they pass anyway you get a
  **heartbreak message**.
- **Others' likes**: each avatar shows how many ♥ that person gave so far (can be turned off).
- **Watch later**: the bookmark saves a title to your own playlist, visible in every Jellyfin app.
- **Play on TV**: from a match, start the title on any of your devices with Jellyfin open.
- **No match?** See the **near matches** (who liked what) or **draw more titles** and keep the session going.
- **⋯ menu**: restart the deck, show the QR again, or end the session for everyone.
- **English and Italian**, for both the swipe screen and the settings page.
- **Private**: everything stays on your server. No external services, no API keys, no accounts.

It needs **Jellyfin 12.x** and the [**File Transformation**](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) plugin by IAmParadox27, which adds the button to Jellyfin's interface
without changing any file. It works in the browser and in the Jellyfin apps for iOS and Android (the apps that show
Jellyfin's web interface).

## Install

1. In Jellyfin go to **Dashboard → Plugins → Repositories** and add both:
   ```
   https://raw.githubusercontent.com/Devengreys25/popcorn-match/main/manifest.json
   https://www.iamparadox.dev/jellyfin/plugins/manifest.json
   ```
2. Open the **Catalog**, install **File Transformation** and **Popcorn Match**, and restart Jellyfin.
3. Reload Jellyfin with Ctrl+Shift+R (on the phone, close and reopen the app). The two-cards button appears at the top right.

Updates then show up in Jellyfin like those of any other plugin.

<details>
<summary>Manual install</summary>

Download the zip of the latest [release](https://github.com/Devengreys25/popcorn-match/releases),
unzip it into a folder called `Popcorn Match_<version>` inside Jellyfin's `plugins` folder
(`/var/lib/jellyfin/plugins` on Debian/Ubuntu, `config/plugins` in Docker) and restart Jellyfin.

</details>

<details>
<summary>Build from source</summary>

With the [.NET 10 SDK](https://dotnet.microsoft.com/download) (or Docker) on the Jellyfin server:

```bash
git clone https://github.com/Devengreys25/popcorn-match.git
cd popcorn-match
bash install.sh                   # or: bash install.sh /path/to/jellyfin/config/plugins
```

The script builds the plugin, removes older versions, installs it and restarts Jellyfin (systemd).

</details>

<details>
<summary>Without File Transformation</summary>

Install the **JavaScript Injector** plugin and add this script to it:

```js
const s = document.createElement('script');
s.src = '../PopcornMatch/client.js';
s.defer = true;
document.head.appendChild(s);
```

</details>

## How a session works

1. Tap the two-cards button, choose **Together**, pick the filters and press **Start and show the QR**.
2. The others open Popcorn Match and tap **Join** under **Sessions in progress** (or scan the QR, or type the code). Each phone counts as its own person, even with the same Jellyfin profile.
3. Everyone swipes the same deck on their own phone. Tap a card for the details.
4. When everyone likes the same title: **It's a match**. Play it on a device or watch it right there.
5. At the end of the deck: the matches, or the near matches and **Draw more titles**.

**Solo**: same filters, then ♥ whatever tempts you and tap **Done** to see your list. **Pick one for me** chooses one of
the best rated.

### Guests without an account

Off by default; an administrator turns it on in the settings. The host then taps **Invite guests** in the lobby and shows a second QR. A guest opens it with the phone's own camera, types a name and waits: **the host has to let each guest in**.

What keeps it safe:

- A guest can only swipe in that one session (like, pass, super like, undo, possible matches). No library, no playback, no watch later list, no other page of Jellyfin, no Jellyfin account or token at all.
- The guest QR holds a random 256-bit invite, valid for one hour, that the host can renew or close at any time. It sits after `#` in the link, so it never reaches the server's logs and is removed from the address bar as soon as the page reads it.
- Each guest gets their own random 256-bit secret; the server keeps only hashes of invites and secrets.
- Every failed or refused join looks the same from outside. Joining is limited to 6 tries per address every 10 minutes, waiting guests to 5, guests to 1–10 per session (4 by default).
- Guests never see the session code or anyone's Jellyfin user id. The host can remove a guest at any moment; turning the setting off shuts all guests out at once.
- The guest page sends strict security headers (a Content Security Policy that allows only its own files, no framing, no caching, no referrer).
- Posters come from Jellyfin's own image address, which Jellyfin already serves without sign-in.


## Settings

**Dashboard → Plugins → Popcorn Match** (in English and Italian). Everything works with the defaults.

| Setting | Default | What it does |
|---|---|---|
| Interface language | Automatic | Each user's Jellyfin language (Italian or English), or fixed |
| Sessions in progress | On | Users of this server see open group sessions and join with one tap |
| Guests without an account | Off | Hosts may invite guests who can only swipe; see above |
| Most guests per session | 4 | From 1 to 10 |
| Solo mode | On | Offers "Solo" next to "Together" |
| Super likes | On, 1 per session | Super likes per person per session (0–10) |
| Swipes that can be undone | 3 | From 0 to 10 in a row |
| Show others' likes | On | The ♥ count next to each avatar |
| Rotten Tomatoes score | On | Shown when the title has it in its metadata |
| "Pick one for me" | Among the top 3 | Among the three best rated, always the best, or at random |
| Titles per deck | 40 | From 5 to 200 |
| Suggested maximum length | 150 min | Preselected when creating a session; 0 = any |
| Update interval | 3 s | How often phones check for news (1–10 s) |
| Close idle sessions after | 240 min | Sessions live in memory only |
| Watch later playlist name | Da vedere / Watch later | One playlist per user |
| Provocations and heartbreak lines | Built-in | Your own, one per line, per language |

## Troubleshooting

- **No button**: check that File Transformation is installed and that `journalctl -u jellyfin | grep "Popcorn Match"`
  says "script added to the web interface". Reload with Ctrl+Shift+R. Themes that hide the header get a round purple
  button at the bottom right of Home.
- **The camera takes a photo instead of a live viewfinder**: browsers only allow the live camera over HTTPS. Over
  `http://` you take a photo of the QR and it is read from it.
- **The QR doesn't work outside home**: it holds the address you opened Jellyfin with; `192.168.x.x` only works on your Wi-Fi.
- **No Rotten Tomatoes score**: Jellyfin stores it as the critic rating, usually from the OMDb metadata provider.
- **Jellyfin doesn't open in the iOS app after installing**: update to 1.0.2 or later. To rule Popcorn Match out, untick **Show Popcorn Match in Jellyfin's interface** in its settings (from a browser) and reload the app. In a single browser, `?popcornmatch=off` at the end of the address turns it off.
- **Several people, one Jellyfin profile**: that's fine. Each phone counts as its own person; set **Your name in the session** so you can tell each other apart.
- **No devices to play on**: open the Jellyfin app on the TV, signed in with your user.

Parental controls are respected: the deck comes from the session creator's library, with their restrictions.

## Translations

The texts live in `Jellyfin.Plugin.PopcornMatch/Web/client.js` (swipe screen) and
`Jellyfin.Plugin.PopcornMatch/Configuration/configPage.html` (settings page). To add a language, copy the English
block in both, translate it and open a pull request.

## License

[MIT](LICENSE). Popcorn Match is not affiliated with the Jellyfin project or Rotten Tomatoes.

Third parties: **qrcode-generator** 2.0.4 by Kazuhiko Arase (MIT, in `Web/client.js`; "QR Code" is a registered
trademark of DENSO WAVE INCORPORATED) and **jsQR** 1.4.0 by Cosmo Wolfe (Apache-2.0, `Web/jsqr.js`, license in
[`licenses/jsQR-LICENSE.txt`](licenses/jsQR-LICENSE.txt)).
