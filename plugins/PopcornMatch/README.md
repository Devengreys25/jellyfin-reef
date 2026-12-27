# Popcorn Match for Jellyfin

![Popcorn Match](../../docs/popcorn-match/img/social.png)

*[Leggi in italiano](README.it.md)* · **[Documentation with screenshots](https://devengreys25.github.io/jellyfin-reef/popcorn-match/)**

Popcorn Match ends the "what shall we watch?" debate. A button in the Jellyfin header opens a swipe screen:
everyone goes through the same deck of titles from your library, ♥ if they're in, ✕ if not, and when everyone
likes a title it's a **match**. Start it on the TV and get the popcorn.

![Screens](assets/screens-en.png)

- **Together or alone**: a session for the whole sofa with matches, or a solo round that ends with your own shortlist.
- **Join with a QR**: a big QR and a 4-character code on screen. The others scan it with the phone camera, tap
  **Scan the QR** in the app, or type the code.
- **Filters**: movies or TV shows, genres, maximum length, only titles none of you has watched.
- **Details on tap**: plot, tagline, director, cast, runtime, audio and subtitle languages, quality (1080p, 4K, HDR).
- **Scores**: audience rating and, when your metadata has it, the **Rotten Tomatoes** score.
- **Undo**: go back up to 3 swipes. Matches already found are kept.
- **Super like**: one per deck (refilled with each new deck), with a cheeky **provocation**: 40 lines, 4 at random
  each time, or "Surprise me". The others see the card highlighted, get a "Hold it." if they try to pass, and if they
  pass anyway you get a **heartbreak message** and can send back a heartbroken face.
- **Sessions in progress**: the start screen lists the open sessions on your server: **Join** with one tap, no QR or
  code. Your own old sessions can be closed from there too.
- **Match celebration**: popcorn and confetti; several matches arriving together show in one window.
- **Everyone's done!**: when the last person votes the last card, everyone is told.
- **Head-to-head**: a tournament between the matches, two posters at a time, everyone votes together (up to 16).
- **Team wheel of fortune**: everyone gives it a push; the server decides and it spins the same on every phone (up to 40).
- **Big screen**: a scoreboard for the TV with the QR, who's swiping, live matches, the duel or the wheel.
- **Save to a collection**: all the matches into a new or existing Jellyfin collection.
- **SyncPlay**: watch a match together, in sync, from Jellyfin's own SyncPlay (browsers; not the iOS app).
- **Guests without an account** (off by default): host-approved, swipe only. See below.
- **Others' likes**: each avatar shows how many ♥ that person gave so far (can be turned off).
- **Watch later**: the bookmark saves a title to your own playlist, visible in every Jellyfin app.
- **Play on TV**: from a match, start the title on any of your devices with Jellyfin open.
- **Past evenings**: the matches stay on the start screen for who was there; titles everyone refused stay out of the deck for a while.
- **No match?** See the **possible matches** (yours and the others', with "♥ Me too") or **draw more titles** and keep going.
- **⋯ menu**: restart the deck, show the QR again, or end the session for everyone.
- **English and Italian**, for both the swipe screen and the settings page.
- **Private**: everything stays on your server. No external services, no API keys, no accounts.

It needs **Jellyfin 12.x** and the [**File Transformation**](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) plugin by IAmParadox27, which adds the button to Jellyfin's interface
without changing any file. It works in the browser and in the Jellyfin apps for iOS and Android (the apps that show
Jellyfin's web interface).

## Install

1. In Jellyfin go to **Dashboard → Plugins → Repositories** and add both:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
   https://www.iamparadox.dev/jellyfin/plugins/manifest.json
   ```
2. Open the **Catalog**, install **File Transformation** and **Popcorn Match**, and restart Jellyfin.
3. Reload Jellyfin with Ctrl+Shift+R (on the phone, close and reopen the app). The two-cards button appears at the top right.

Updates then show up in Jellyfin like those of any other plugin.

<details>
<summary>Manual install</summary>

Download the zip of the latest [release](https://github.com/Devengreys25/jellyfin-reef/releases),
unzip it into a folder called `Popcorn Match_<version>` inside Jellyfin's `plugins` folder
(`/var/lib/jellyfin/plugins` on Debian/Ubuntu, `config/plugins` in Docker) and restart Jellyfin.

</details>

<details>
<summary>Build from source</summary>

With the [.NET 10 SDK](https://dotnet.microsoft.com/download) (or Docker) on the Jellyfin server:

```bash
git clone https://github.com/Devengreys25/jellyfin-reef.git
cd jellyfin-reef/plugins/PopcornMatch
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

### Deciding together

![Deciding together](assets/screens2-en.png)

Too many matches? Start a **Head-to-head** (random bracket, everyone votes each duel, ties by draw) or the
**Wheel of fortune** (each person holds and lets go to push it; with more than 16 matches the head-to-head button
hands over to the wheel). The winner can go straight to a device, to SyncPlay, or into a collection.

### On the big screen

![Big screen](assets/board-en.png)

Open Popcorn Match on the TV and tap the TV icon next to a session in **Sessions in progress**. The TV only watches:
it doesn't join the session.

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
| Titles everyone refused: not again for | 30 days | 0 = they can come back at once; with fewer than 10 titles left they come back at the end of the deck |
| Keep the matches of past evenings | On | "Past evenings" on the start screen, only for who was there |
| Close idle sessions after | 240 min | A closed session keeps only its matches |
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
- **SyncPlay doesn't start on the iPhone**: the Jellyfin iOS app doesn't follow SyncPlay groups. Use Safari (Share → Add to Home Screen).
- **Black screen in the iOS app or Safari after installing or updating**: update to 1.0.6 or later. To rule Popcorn Match out, untick **Show Popcorn Match in Jellyfin's interface** in its settings (from a browser) and reload the app. In a single browser, `?popcornmatch=off` at the end of the address turns it off.
- **Several people, one Jellyfin profile**: that's fine. Each phone counts as its own person; set **Your name in the session** so you can tell each other apart.
- **No devices to play on**: open the Jellyfin app on the TV, signed in with your user.

Parental controls are respected for everyone in the session. The deck is dealt from the library of whoever creates the session, with their permissions. When someone comes in who can't see some of those titles in Jellyfin (parental control, a library that isn't theirs), those titles go out of play for everyone and others you can all watch take their place; they come back when that person leaves. Guests without an account see what the people in the session can all see.

## Translations

The texts live in `Jellyfin.Plugin.PopcornMatch/Web/client.js` (swipe screen) and
`Jellyfin.Plugin.PopcornMatch/Configuration/configPage.html` (settings page). To add a language, copy the English
block in both, translate it and open a pull request.

## License

[MIT](LICENSE). Popcorn Match is not affiliated with the Jellyfin project or Rotten Tomatoes.

Third parties: **qrcode-generator** 2.0.4 by Kazuhiko Arase (MIT, in `Web/client.js`; "QR Code" is a registered
trademark of DENSO WAVE INCORPORATED) and **jsQR** 1.4.0 by Cosmo Wolfe (Apache-2.0, `Web/jsqr.js`, license in
[`licenses/jsQR-LICENSE.txt`](licenses/jsQR-LICENSE.txt)).

Part of [Reef](../../README.md), written mostly with AI: [how it's made](../../README.md#how-its-made).
