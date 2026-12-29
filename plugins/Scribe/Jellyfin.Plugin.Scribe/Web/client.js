// Scribe in Jellyfin's web client (browser, desktop apps, Jellyfin Media Player):
// 1. gives subtitles the look chosen in Scribe's settings;
// 1c. lights up the word being said, in the subtitles Scribe made, when asked to in the settings;
// 2. adds a "Subtitles" button to film, episode, season and series pages, to ask Scribe for subtitles in the
//    languages you pick, and to follow the work. Scribe never works by itself: only when someone asks.
(function () {
  'use strict';
  if (window.__scribeLook) return;
  window.__scribeLook = true;

  var script = document.currentScript;
  var root = (function () {
    try { return new URL(script.src, location.href).pathname.replace(/\/Scribe\/client\.js.*$/, ''); } catch (e) { return ''; }
  })();

  // ---- 1. the look
  function loadLook() {
    var old = document.getElementById('scribeLook');
    var link = document.createElement('link');
    link.id = 'scribeLook';
    link.rel = 'stylesheet';
    link.href = root + '/Scribe/Style.css?t=' + Date.now();
    link.onload = function () { if (old && old !== link) old.remove(); };
    document.head.appendChild(link);
  }
  loadLook();
  document.addEventListener('playing', function (e) {
    if (e.target && e.target.tagName === 'VIDEO') loadLook();
  }, true);

  // ---- 1b. subtitles out of the way of the player's bar
  // While the bar at the bottom of the player is shown (mouse moved, paused), subtitles go up above it, then back
  // down when it hides. Jellyfin marks the hidden bar with "videoOsdBottom-hidden". Works with any look, even none.
  var raise = document.createElement('style');
  raise.textContent = '.videoSubtitles{transition:bottom .2s ease}' +
    'html.scribe-osd-up .videoSubtitles{bottom:calc(var(--scribe-osd,0px) + 1.5vh) !important}' +
    'video::-webkit-media-text-track-container{transition:transform .2s ease}' +
    'html.scribe-osd-up video::-webkit-media-text-track-container{transform:translateY(calc(-1 * var(--scribe-osd,0px)))}';
  document.head.appendChild(raise);
  setInterval(function () {
    var bar = document.querySelector('.videoOsdBottom');
    var shown = !!bar && !bar.classList.contains('videoOsdBottom-hidden') && !bar.classList.contains('hide') && bar.offsetHeight > 0 && !!document.querySelector('video');
    var html = document.documentElement;
    if (shown) {
      var top = bar.getBoundingClientRect().top;
      html.style.setProperty('--scribe-osd', Math.max(0, Math.round(window.innerHeight - top)) + 'px');
    }
    html.classList.toggle('scribe-osd-up', shown);
  }, 250);

  // ---- 1c. the word being said lights up
  // Jellyfin asks for a subtitle track at /Videos/{title}/{version}/Subtitles/{number}/...: from there Scribe knows which
  // one is on, and asks the server when each of its words is said (nothing when the option is off, or when the track isn't
  // one Scribe made from the sound). Then, at every frame, the word of the moment gets its colour.
  var notLetters = (function () {
    try { return new RegExp('[^\\p{L}\\p{N}]', 'gu'); } catch (e) { return /[\s.,;:!?\u2026"'\u00ab\u00bb\u201c\u201d\u2018\u2019()\-\u2013\u2014\u200e]/g; }
  })();
  function letters(s) { return String(s).replace(/<[^>]*>/g, '').toLowerCase().replace(notLetters, ''); }
  var tracks = [], drift = 0, sure = false, asked = -1, before = -1, now0 = false, shown = null, painting = false, lastCue = null;
  var wordCss = document.createElement('style');
  document.head.appendChild(wordCss);
  function follow(url) {
    var m = /\/Videos\/([0-9a-f-]{32,36})\/([0-9a-f-]{32,36})\/Subtitles\/(\d+)\//i.exec(url);
    if (!m || !client()) return;
    var film = m[1].replace(/-/g, '').toLowerCase(), key = film + '/' + m[3];
    api('Words/' + m[2] + '/' + m[3]).then(function (r) {
      // Only what belongs to the film being watched: two tracks at a time at most, the second one included.
      tracks = tracks.filter(function (x) { return x.film === film && x.key !== key; }).slice(0, 2);
      if (!r || !r.Cues || !r.Cues.length) return;
      var by = Object.create(null);
      r.Cues.forEach(function (c) { var k = letters(c.T); if (k) (by[k] = by[k] || []).push(c); });
      var edges = [];
      r.Cues.forEach(function (c) { edges.push(c.S, c.E); });
      tracks.unshift({ film: film, key: key, by: by, edges: edges.sort(function (a, b) { return a - b; }) });
      drift = 0; sure = false; asked = -1; shown = null;
      var hex = function (h, other) { return /^#[0-9a-f]{6}$/i.test(h) ? h : other; };
      var color = hex(r.Color, '#FFD23F'), ink = hex(r.Ink, '#111111');
      // Coloured itself, or on a coloured box: a little wider than the word, without moving the others.
      wordCss.textContent = r.Box
        ? '.videoSubtitlesInner .scribeW{border-radius:.12em}.videoSubtitlesInner .scribeW.now{color:' + ink + ' !important;background:' + color + ' !important;padding:0 .1em;margin:0 -.1em;text-shadow:none !important}' +
          'video::cue(.scribenow){color:' + ink + ' !important;background:' + color + ' !important;text-shadow:none !important}'
        : '.videoSubtitlesInner .scribeW{transition:color .06s linear}.videoSubtitlesInner .scribeW.now{color:' + color + ' !important}video::cue(.scribenow){color:' + color + ' !important}';
      if (!painting) { painting = true; requestAnimationFrame(frame); }
    }, function () { /* without it, subtitles as ever */ });
  }
  try {
    new PerformanceObserver(function (l) { l.getEntries().forEach(function (e) { follow(e.name); }); }).observe({ type: 'resource', buffered: true });
  } catch (e) { /* an old browser: no word lights up */ }

  // The subtitle on screen, among those with the same words: the nearest in time. The player's clock may start from
  // another point (a converted video) and subtitles can be moved by hand: how far they are is learned as they go by.
  function said(k, x) {
    var best = null, far = 0;
    if (k) tracks.forEach(function (tr) {
      (tr.by[k] || []).forEach(function (c) {
        var d = x < c.S ? c.S - x : x > c.E ? x - c.E : 0;
        if (!best || d < far) { best = c; far = d; }
      });
    });
    return best;
  }
  // The player writes about four times a second: a subtitle that has just come up started a moment ago at most, and one
  // still there ended a moment ago at most. Anything else means its clock isn't the film's.
  function settle(c, t, fresh) {
    // The last time the player was told to look and it wasn't there.
    var x = t + drift, was = drift, last = now0 ? before : asked;
    // A moment ago it wasn't there, and now it is: this is when it starts.
    if (fresh && last >= 0 && t > last && t - last < 0.15 && Math.abs(x - c.S) < 1) {
      drift = c.S - (last + t) / 2;
      if (Math.abs(drift) < 0.06) drift = 0;
      sure = true;
      return;
    }
    if (x < c.S - 0.05) drift = c.S - t;
    else if (fresh && x > c.S + 0.4) drift = c.S + 0.12 - t;
    else if (x > c.E + 0.4) drift = c.E - t;
    if (drift !== was) sure = false;
  }
  function wordAt(c, x, n) {
    if (c.W.length !== n * 2) return -1;
    for (var i = n - 1; i >= 0; i--) if (x >= c.W[2 * i] && x < c.W[2 * i + 1]) return i;
    return -1;
  }
  // The player writes the line again a few times a second: the words are found again right after, before it is drawn.
  function paintLine(el, t) {
    var k = el.classList.contains('hide') ? '' : letters(el.textContent), c = said(k, t + drift);
    var fresh = !!shown && shown.k !== k && t >= shown.t && t - shown.t < 0.3;
    shown = { k: k, t: t };
    if (!c) return;
    settle(c, t, fresh);
    var words = el.querySelectorAll('.scribeW');
    if (!words.length) {
      var walk = document.createTreeWalker(el, NodeFilter.SHOW_TEXT), nodes = [];
      while (walk.nextNode()) nodes.push(walk.currentNode);
      nodes.forEach(function (n) {
        var into = document.createDocumentFragment();
        n.nodeValue.split(/(\s+)/).forEach(function (part) {
          if (!part) return;
          if (/^\s+$/.test(part)) { into.appendChild(document.createTextNode(part)); return; }
          var w = document.createElement('span');
          w.className = 'scribeW';
          w.textContent = part;
          into.appendChild(w);
        });
        n.parentNode.replaceChild(into, n);
      });
      words = el.querySelectorAll('.scribeW');
    }
    var now = wordAt(c, t + drift, words.length);
    for (var i = 0; i < words.length; i++) if (words[i].classList.contains('now') !== (i === now)) words[i].classList.toggle('now', i === now);
  }
  // Chrome draws subtitles itself: there the word is marked in the text of the subtitle on screen.
  var MARK = /<\/?c(?:\.scribenow)?>/g;
  function clean(cue) { var was = cue.text.replace(MARK, ''); if (was !== cue.text) cue.text = was; }
  function paintCue(cue, t) {
    var text = cue.text.replace(MARK, '');
    if (text.indexOf('<') >= 0) return;
    var c = said(letters(text), cue.startTime + 0.01);
    if (!c) return;
    var parts = text.split(/(\s+)/), at = [];
    parts.forEach(function (p, i) { if (p && !/^\s+$/.test(p)) at.push(i); });
    var now = wordAt(c, t + c.S - cue.startTime, at.length);
    if (now >= 0) parts[at[now]] = '<c.scribenow>' + parts[at[now]] + '</c>';
    var next = parts.join('');
    if (next !== cue.text) cue.text = next;
    lastCue = cue;
  }
  // The player looks at its clock about four times a second, so a subtitle comes up to a quarter of a second late, and its first
  // word with it. When one starts or ends, it is told to look at once. Until a subtitle has been seen coming up, how far the two
  // clocks are is a guess (a video that stutters as it starts is enough to be wrong): then it is told every few hundredths of a
  // second around that moment, and the first one that comes up tells. After that, only a tenth of a second before and after.
  var clock0 = -1;
  function nudge(v) {
    var t = v.currentTime, x = t + drift, from = clock0, around = sure ? 0.1 : 0.45;
    clock0 = x;
    now0 = false;
    if (from < 0 || x <= from || x - from > 0.5) { if (x !== from) asked = -1; return; }
    if (asked >= 0 && t - asked < 0.035) return;
    if (tracks.some(function (tr) {
      var low = 0, high = tr.edges.length;
      while (low < high) { var mid = (low + high) >> 1; if (tr.edges[mid] <= from - around) low = mid + 1; else high = mid; }
      return low < tr.edges.length && tr.edges[low] <= x + around;
    })) { before = asked; asked = t; now0 = true; v.dispatchEvent(new Event('timeupdate')); }
  }
  function frame() {
    var v = document.querySelector('video.htmlvideoplayer') || document.querySelector('video');
    if (!v || !tracks.length) { painting = false; if (!v) tracks = []; return; }
    try {
      var el = document.querySelector('.videoSubtitlesInner');
      if (el) { nudge(v); paintLine(el, v.currentTime); } else {
        var on = [];
        [].slice.call(v.textTracks || []).forEach(function (tr) { if (tr.mode === 'showing') on = on.concat([].slice.call(tr.activeCues || [])); });
        if (lastCue && on.indexOf(lastCue) < 0) { clean(lastCue); lastCue = null; }
        on.forEach(function (cue) { paintCue(cue, v.currentTime); });
      }
    } catch (e) { painting = false; tracks = []; return; }
    requestAnimationFrame(frame);
  }
  // The colour chosen, or one that can be told from the text's (the server does the same).
  function rgb(h) { h = String(h || '').replace('#', ''); return [0, 2, 4].map(function (i) { return parseInt(h.slice(i, i + 2), 16) || 0; }); }
  function alike(a, b) { a = rgb(a); b = rgb(b); return Math.abs(a[0] - b[0]) + Math.abs(a[1] - b[1]) + Math.abs(a[2] - b[2]) < 120; }
  function apart(wanted, from) { return !from || !alike(wanted, from) ? wanted : !alike('#FFFFFF', from) ? '#FFFFFF' : '#FFD23F'; }
  function inkOn(h) { h = rgb(h); return (299 * h[0] + 587 * h[1] + 114 * h[2]) / 1000 < 140 ? '#FFFFFF' : '#111111'; }

  // ---- 2. the button
  var it = /^it/i.test(document.documentElement.lang || navigator.language || '');
  var T = it ? {
    button: 'Sottotitoli', title: 'Sottotitoli con Scribe', has: 'Ci sono gi\u00e0: {l}', hasNone: 'Non ci sono ancora sottotitoli.', episodes: '{n} episodi: Scribe li fa uno dopo l\u2019altro.',
    fresh: 'Riascolta tutto da capo', freshHelp: 'Scribe ha gi\u00e0 ascoltato questo titolo ({d}): se lo rifai, riparte da l\u00ec e ci mette molto meno. Spunta questa casella se vuoi che lo riascolti dall\u2019inizio.', draftKind: 'bozza', draftHelp: 'Intanto puoi gi\u00e0 guardare il film con la bozza: ha solo le battute sicure, e Scribe la sostituisce quando finisce.',
    pick: 'Lingue', failed: 'Non riuscito: Jellyfin non risponde o ha dato un errore. Riprova tra poco.', more: 'Aggiungi una lingua\u2026', web: 'Cerca su internet', lookIs: 'Stile dei sottotitoli: {n}', lookEdit: 'Modifica lo stile', lookPreset: 'Stile', lookSize: 'Grandezza', lookHeight: 'Altezza', lookColor: 'Colore', lookBold: 'Grassetto', lookBox: 'Riquadro scuro', lookWord: 'Evidenzia la parola che si sta dicendo', lookWordText: 'colora la scritta', lookWordBox: 'colora lo sfondo', lookWordHelp: 'Funziona solo con i sottotitoli che Scribe crea ascoltando il film, non con quelli scaricati o tradotti. Sulle TV serve anche il formato .ass.', lights: 'le parole si accendono', lightsNot: 'le parole non si accendono', lightsWhich: 'Parola evidenziata: attiva. Nel lettore scegli il sottotitolo di Scribe in {l}: con gli altri le parole non si accendono.', lightsTv: 'Cos\u00ec funziona nel browser; sulle TV serve il file .ass.', lightsNone: 'Parola evidenziata: attiva, ma per questo titolo non c\u2019\u00e8 ancora un sottotitolo adatto. Serve uno che Scribe crea ascoltando il film, nella lingua parlata: premi \u00abCrea con Scribe\u00bb, oppure \u00abRifai anche quelle presenti\u00bb se quella lingua c\u2019\u00e8 gi\u00e0.', lookSave: 'Salva lo stile', lookSaved: 'Salvato: vale per tutti, dalla prossima riproduzione.', lookFail: 'Non salvato.', sample1: 'Cos\u00ec appariranno', sample2: 'i sottotitoli sullo schermo', looks: { netflix: 'Netflix', cinema: 'Cinema', large: 'Grande', contrast: 'Contrasto', custom: 'personalizzato' }, go: 'Crea con Scribe', redo: 'Rifai anche quelle presenti', notFound: 'Non trovati su internet: {l}. Puoi crearli con \u00abCrea con Scribe\u00bb.', lastSame: 'Queste lingue c\u2019erano gi\u00e0: niente di nuovo. Per crearle di nuovo premi \u00abRifai anche quelle presenti\u00bb.', close: 'Chiudi', dismiss: 'Togli il messaggio', files: 'File di Scribe:', fromNet: '(scaricati da internet: {l})', styledMsg: '(copia con lo stile per le TV: {l})', syncedMsg: '(rimessi a tempo: {l})', styledKind: 'copia con lo stile', inMedia: 'cartella del film', inMeta: 'cartella di Jellyfin', get: 'Scarica questo file', getFail: 'Non riesco a scaricarlo: il file non c\u2019\u00e8 pi\u00f9 o non si pu\u00f2 leggere.', del: 'Elimina questo file', delAsk: 'Eliminare {n}? Il file viene cancellato dal disco.', delFail: 'Non riesco a eliminarlo: controlla i permessi della cartella.', twoFiles: 'Ci sono due file uguali per la stessa lingua: di solito basta tenere il pi\u00f9 recente.', stale: 'Jellyfin mostra ancora un sottotitolo di Scribe il cui file non c\u2019\u00e8 pi\u00f9.', reread: 'Aggiorna la lista', rereadDone: 'Fatto, ricarica la pagina tra poco', none: 'Scegli almeno una lingua.',
    edCheck: 'Da controllare ({n})', edCheckHelp: 'Qui Scribe ha sentito due cose diverse, o ha sentito male. Ascolta e scegli: il resto della battuta resta com\u2019\u00e8.', edDrop: 'Togli \u00ab{w}\u00bb', edOk: 'Va bene cos\u00ec', edFix: 'Scrivi tu', edLeft: 'Fatto. Ne restano {n}.', edLeftNone: 'Fatto. Non c\u2019\u00e8 altro da controllare.', ed: 'Correggi le battute', edHelp: 'Tocca una battuta per ascoltarla e correggerla. Quello che correggi resta anche se rifai i sottotitoli.', edFind: 'Cerca una parola, o un minuto come 24:46', edPlay: 'Ascolta', edWide: 'Ascolta anche prima e dopo', edSave: 'Salva', edUndo: 'Annulla', edGone: 'Lascia vuoto per togliere la battuta.', edAll: 'Scrivi \u00ab{b}\u00bb al posto di \u00ab{a}\u00bb dappertutto{n}, e anche le prossime volte', edMore: ' (altre {n} volte in questo file)', edMoreOne: ' (un\u2019altra volta in questo file)', edDone: 'Salvato.', edDoneAll: 'Salvato. Corrette anche altre {n}.', edDoneAllOne: 'Salvato. Corretta anche un\u2019altra.', edFail: 'Non salvato: {m}', edPerm: 'Jellyfin non riesce a scrivere il file.', edChanged: 'I sottotitoli sono cambiati nel frattempo: li ho riletti, riprova.', edNoSound: 'L\u2019audio di questo punto non si riesce a leggere.', edNone: 'Nessuna battuta trovata.', edLoad: 'Leggo i sottotitoli\u2026',
    notReady: 'Scribe non \u00e8 ancora pronto: un amministratore deve installare il motore nelle impostazioni di Scribe.', noTr: 'Senza traduttore Scribe crea solo la lingua parlata nel film (e l\u2019inglese).',
    left: 'mancano circa {t}', leftNone: 'calcolo quanto manca\u2026', leftLast: 'manca meno di un minuto', queued: 'In coda: {n} titoli prima di questo.', queuedNow: 'In coda, parte subito.', queuedEp: '{n} episodi in coda.', working: 'Al lavoro: {s} \u00b7 {p}%', stop: 'Ferma',
    lastOk: 'Ultimo lavoro: fatto ({l}).', lastKo: 'Ultimo lavoro non riuscito: {m}', noRoom: 'spazio insufficiente sul disco: servono {n} MB, liberi {f} MB', sent: 'Richiesta inviata.',
    st: { syncing: 'controllo i tempi', styling: 'applico lo stile', downloading: 'cerco sottotitoli su internet', finding_voices: 'cerco dove si parla ({d})', filling_gaps: 'riascolto i silenzi ({d})', starting: 'preparo', dossier: 'cerco trama e nomi', reading_subtitles: 'leggo i sottotitoli esistenti', reading_audio: 'leggo l\u2019audio ({d})', checking_languages: 'riascolto le battute dubbie ({d})', listening: 'ascolto ({d})', second_ear: 'ascolto con il secondo motore ({d})', getting_engine: 'scarico il motore', english: 'inglese ({d})', writing: 'scrivo', translating: 'traduco', done: 'fatto' }
  } : {
    button: 'Subtitles', title: 'Subtitles with Scribe', has: 'Already there: {l}', hasNone: 'No subtitles yet.', episodes: '{n} episodes: Scribe does them one after another.',
    fresh: 'Listen again from the start', freshHelp: 'Scribe has already listened to this title ({d}): if you redo it, it goes on from there and takes much less. Tick this box if you want it to listen from the start.', draftKind: 'draft', draftHelp: 'Meanwhile you can already watch the film with the draft: it has only the lines Scribe is sure of, and is replaced when Scribe is done.',
    pick: 'Languages', failed: 'It didn\u2019t work: Jellyfin doesn\u2019t answer or gave an error. Try again shortly.', more: 'Add a language\u2026', web: 'Look online', lookIs: 'Subtitle look: {n}', lookEdit: 'Change the look', lookPreset: 'Look', lookSize: 'Size', lookHeight: 'Height', lookColor: 'Colour', lookBold: 'Bold', lookBox: 'Dark box', lookWord: 'Light up the word being said', lookWordText: 'colour the text', lookWordBox: 'colour the background', lookWordHelp: 'Only with the subtitles Scribe makes by listening to the film, not with downloaded or translated ones. On TVs it needs the .ass format too.', lights: 'words light up', lightsNot: 'words don\u2019t light up', lightsWhich: 'Word being said: on. In the player choose Scribe\u2019s subtitle in {l}: with the others words don\u2019t light up.', lightsTv: 'This works in the browser; TVs need the .ass file.', lightsNone: 'Word being said: on, but this title has no subtitle for it yet. It takes one Scribe makes by listening to the film, in the language spoken: press "Make with Scribe", or "Redo those present too" if that language is already there.', lookSave: 'Save the look', lookSaved: 'Saved: for everyone, from the next playback.', lookFail: 'Not saved.', sample1: 'This is how subtitles', sample2: 'will look on screen', looks: { netflix: 'Netflix', cinema: 'Cinema', large: 'Large', contrast: 'Contrast', custom: 'custom' }, go: 'Make with Scribe', redo: 'Redo those present too', notFound: 'Not found online: {l}. You can make them with "Make with Scribe".', lastSame: 'These languages were already there: nothing new. To make them again press "Redo those present too".', close: 'Close', dismiss: 'Remove the message', files: 'Scribe\u2019s files:', fromNet: '(downloaded: {l})', styledMsg: '(copy in the look for TVs: {l})', syncedMsg: '(put back in time: {l})', styledKind: 'copy in the look', inMedia: 'film folder', inMeta: 'Jellyfin folder', get: 'Download this file', getFail: 'Could not download it: the file is gone or can\u2019t be read.', del: 'Delete this file', delAsk: 'Delete {n}? The file is removed from disk.', delFail: 'Could not delete it: check the folder permissions.', twoFiles: 'There are two alike files for the same language: keeping the newest is usually enough.', stale: 'Jellyfin still lists a Scribe subtitle whose file is gone.', reread: 'Refresh the list', rereadDone: 'Done, reload the page shortly', none: 'Choose at least one language.',
    edCheck: 'To check ({n})', edCheckHelp: 'Here Scribe heard two different things, or heard badly. Listen and choose: the rest of the line stays as it is.', edDrop: 'Take out \u201c{w}\u201d', edOk: 'It\u2019s right', edFix: 'Type it', edLeft: 'Done. {n} left.', edLeftNone: 'Done. Nothing else to check.', ed: 'Correct the lines', edHelp: 'Tap a line to hear it and correct it. What you correct stays even if you make the subtitles again.', edFind: 'Look for a word, or a time like 24:46', edPlay: 'Listen', edWide: 'Listen before and after too', edSave: 'Save', edUndo: 'Cancel', edGone: 'Leave it empty to take the line out.', edAll: 'Write "{b}" instead of "{a}" everywhere{n}, and next time too', edMore: ' ({n} more times in this file)', edMoreOne: ' (once more in this file)', edDone: 'Saved.', edDoneAll: 'Saved. {n} more corrected.', edDoneAllOne: 'Saved. One more corrected.', edFail: 'Not saved: {m}', edPerm: 'Jellyfin can\u2019t write the file.', edChanged: 'The subtitles have changed meanwhile: they were read again, try once more.', edNoSound: 'The sound at this point can\u2019t be read.', edNone: 'No line found.', edLoad: 'Reading the subtitles\u2026',
    notReady: 'Scribe isn\u2019t ready yet: an administrator has to install the engine in Scribe\u2019s settings.', noTr: 'Without a translator Scribe makes only the language spoken in the film (and English).',
    left: 'about {t} left', leftNone: 'working out the time left\u2026', leftLast: 'less than a minute left', queued: 'Queued: {n} titles before this one.', queuedNow: 'Queued, starting now.', queuedEp: '{n} episodes queued.', working: 'Working: {s} \u00b7 {p}%', stop: 'Stop',
    lastOk: 'Last job: done ({l}).', lastKo: 'Last job failed: {m}', noRoom: 'not enough room on the disk: {n} MB needed, {f} MB free', sent: 'Request sent.',
    st: { syncing: 'checking the timing', styling: 'applying the look', downloading: 'looking for subtitles online', finding_voices: 'finding where people speak ({d})', filling_gaps: 'listening again to silences ({d})', starting: 'getting ready', dossier: 'looking up plot and names', reading_subtitles: 'reading existing subtitles', reading_audio: 'reading the audio ({d})', checking_languages: 'listening again to doubtful lines ({d})', listening: 'listening ({d})', second_ear: 'listening with the second engine ({d})', getting_engine: 'downloading the engine', english: 'English ({d})', writing: 'writing', translating: 'translating', done: 'done' }
  };
  function dur(sec) {
    var m = Math.round(sec / 60);
    return m < 60 ? m + ' min' : Math.floor(m / 60) + ' h ' + (m % 60 ? (m % 60) + ' min' : '');
  }
  // The time left as the server tells it: the longer it is, the rounder.
  function timeLeft(w) {
    if (w.Left === null || w.Left === undefined) return w.Timing ? T.leftNone : '';
    if (w.Left < 60) return T.leftLast;
    var step = w.Left > 5400 ? 600 : w.Left > 1500 ? 300 : 60;
    return f(T.left, { t: dur(Math.round(w.Left / step) * step).trim() });
  }
  function f(s, v) { Object.keys(v || {}).forEach(function (k) { s = s.split('{' + k + '}').join(v[k]); }); return s; }
  // Why a job failed, as the server says it: in English, so the Italian is here. With true, what follows (a path, a code) stays.
  var WHY = [
    ['No speech found in the audio', 'nell\u2019audio non \u00e8 stato trovato parlato'], ['No audio in the file', 'il file non ha audio'],
    ['The model is not downloaded yet', 'il modello non \u00e8 ancora scaricato: premi \u00abInstalla / aggiorna\u00bb nella scheda Motore di Scribe'],
    ['whisper.cpp is not installed yet', 'il motore non \u00e8 ancora installato: premi \u00abInstalla / aggiorna\u00bb nella scheda Motore di Scribe'],
    ['whisper-cli not found', 'whisper-cli non si trova: controlla il percorso nelle impostazioni di Scribe'],
    ['No ready-made whisper.cpp for this system', 'non c\u2019\u00e8 un motore pronto per questo sistema: installa whisper.cpp tu, o usa un server'],
    ['Jellyfin can\'t write in', 'Jellyfin non ha il permesso di scrivere accanto al film n\u00e9 nella cartella dei metadati'],
    ['The video file can\'t be read', 'il file video non si riesce a leggere', true], ['ffmpeg could not read the audio', 'ffmpeg non \u00e8 riuscito a leggere l\u2019audio', true],
    ['whisper.cpp failed', 'whisper.cpp si \u00e8 fermato con un errore', true], ['Parakeet failed', 'Parakeet si \u00e8 fermato con un errore', true], ['Parakeet couldn\'t start', 'Parakeet non \u00e8 partito', true],
    ['Speech server', 'server di ascolto', true], ['Language model', 'modello linguistico', true], ['DeepL doesn\'t translate into', 'DeepL non traduce in', true],
    ['Missing address', 'manca l\u2019indirizzo del server nelle impostazioni di Scribe']
  ];
  function why(m) {
    var w = it ? WHY.filter(function (x) { return m.indexOf(x[0]) === 0; })[0] : null;
    return w ? w[1] + (w[2] ? m.slice(w[0].length) : '') : m;
  }
  function esc(v) { return String(v == null ? '' : v).replace(/[&<>"']/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]; }); }
  function client() { return window.ApiClient; }
  function api(path, method, body) {
    var c = client();
    if (!c) return Promise.reject(new Error('no client'));
    var o = { url: c.getUrl('Scribe/' + path), type: method || 'GET' };
    if (body) { o.data = JSON.stringify(body); o.contentType = 'application/json'; }
    // Read here and not by Jellyfin's client: asked for JSON, it takes a "done" with nothing in it for a failure.
    return c.ajax(o).then(function (r) {
      return r && typeof r.text === 'function' ? r.text().then(function (x) { return x ? JSON.parse(x) : null; }) : r;
    });
  }

  // A subtitle file, handed to the browser as a download.
  function download(id, where, name) {
    var c = client();
    if (!c) return Promise.reject(new Error('no client'));
    return c.ajax({ url: c.getUrl('Scribe/Item/' + id + '/File?where=' + encodeURIComponent(where) + '&name=' + encodeURIComponent(name)), type: 'GET', dataType: 'text' }).then(function (text) {
      var link = document.createElement('a');
      link.href = URL.createObjectURL(new Blob([text], { type: 'text/plain;charset=utf-8' }));
      link.download = name;
      document.body.appendChild(link);
      link.click();
      link.remove();
      setTimeout(function () { URL.revokeObjectURL(link.href); }, 10000);
    });
  }

  var languages = null;
  function langName(code) {
    var l = (languages || []).filter(function (x) { return x.Code === code; })[0];
    return l ? (it ? l.NameIt : l.NameEn) : code;
  }

  var css = document.createElement('style');
  css.textContent =
    '.scribeDlg{position:fixed;inset:0;z-index:99999;display:flex;align-items:center;justify-content:center;background:rgba(0,0,0,.6)}' +
    '.scribeDlg .box{background:#202020;color:#eee;border-radius:12px;padding:20px 22px;width:min(520px,92vw);max-height:86vh;overflow:auto;box-shadow:0 20px 60px #000a;font-size:15px}' +
    '.scribeDlg h3{margin:0 0 6px;font-size:20px}.scribeDlg .small{opacity:.75;font-size:13px;margin:4px 0}' +
    '.scribeDlg .langs{display:flex;flex-wrap:wrap;gap:6px 14px;margin:8px 0}.scribeDlg .langs label{white-space:nowrap;cursor:pointer}' +
    '.scribeDlg select{background:#2c2c2c;color:#eee;border:1px solid #444;border-radius:6px;padding:6px 8px;max-width:100%}' +
    '.scribeDlg .row{display:flex;flex-wrap:wrap;gap:8px;align-items:center;margin-top:12px}' +
    '.scribeDlg button{border:0;border-radius:6px;padding:8px 14px;cursor:pointer;background:#333;color:#eee;font:inherit}.scribeDlg button.main{background:#00a4dc;color:#fff}' +
    '.scribeDlg .bar{height:6px;background:#333;border-radius:3px;overflow:hidden;margin:6px 0}.scribeDlg .bar i{display:block;height:100%;background:#00a4dc}' +
    '.scribeDlg .ko{color:#ff9a9d}.scribeDlg .ok{color:#8fe0ad}' +
    '.scribeDlg .pv{position:relative;width:384px;max-width:100%;margin-top:4px;border-radius:6px;overflow:hidden;background:linear-gradient(160deg,#3b4a5e 0%,#1e2836 45%,#47392c 100%)}' +
    '.scribeDlg .lookedit{margin-top:6px}.scribeDlg .lookedit summary{cursor:pointer;opacity:.8;font-size:13px}' +
    '.scribeDlg .lrow{display:flex;flex-wrap:wrap;gap:6px 16px;align-items:center;margin-top:8px;font-size:13px}.scribeDlg .lrow label{display:flex;align-items:center;gap:6px}' +
    '.scribeDlg input[type=range]{width:110px}.scribeDlg input[type=color]{width:34px;height:24px;padding:0;border:1px solid #444;background:none}' +
    '.scribeDlg .files{margin-top:12px}.scribeDlg .file{display:flex;align-items:center;gap:8px;padding:4px 0;border-top:1px solid #333}' +
    '.scribeDlg .file span{flex:1;font-size:.9em}.scribeDlg button.bin{padding:4px 8px;min-width:0;background:transparent;color:#ff9a9d}' +
    '.scribeDlg button.bin.get{color:#eee}.scribeDlg button.bin .material-icons{font-size:20px;vertical-align:middle}' +
    '.scribeDlg .box.wide{width:min(680px,94vw);display:flex;flex-direction:column}.scribeDlg .box.wide .list{flex:1;min-height:120px;overflow:auto;margin-top:10px;border-top:1px solid #333}' +
    '.scribeDlg input[type=text],.scribeDlg textarea{width:100%;box-sizing:border-box;background:#2c2c2c;color:#eee;border:1px solid #444;border-radius:6px;padding:8px 10px;font:inherit}.scribeDlg textarea{resize:vertical;min-height:4.2em}' +
    '.scribeDlg button.ln{display:flex;gap:12px;width:100%;text-align:left;background:transparent;border-radius:0;border-bottom:1px solid #2c2c2c;padding:7px 4px}.scribeDlg button.ln:hover,.scribeDlg button.ln.at{background:#2c2c2c}.scribeDlg .ln .when{flex:none;width:58px;opacity:.65;font-size:13px}' +
    '.scribeDlg [hidden]{display:none !important}' +
    '.scribeDlg .chkbar{display:flex;gap:12px;align-items:center;margin-top:10px}.scribeDlg .chkbar[hidden]{display:none}.scribeDlg .chkbar button{flex:none}.scribeDlg .chkbar button[aria-pressed="true"]{background:#00a4dc;color:#fff}' +
    '.scribeDlg .askrow{display:flex;gap:12px;padding:10px 4px 12px;border-bottom:1px solid #2c2c2c}.scribeDlg .askrow>div{flex:1;min-width:0}.scribeDlg .askrow .when{flex:none;width:58px;opacity:.65;font-size:13px}.scribeDlg .askrow mark{background:#5b4a12;color:#ffe9a8;border-radius:3px;padding:0 3px}' +
    '.scribeDlg .askrow .row{margin-top:8px;flex-wrap:wrap;gap:8px;align-items:center}.scribeDlg .askrow .pick{border:1px solid #6b6b6b;background:transparent;max-width:100%;overflow-wrap:anywhere}.scribeDlg .askrow .pick:hover,.scribeDlg .askrow .pick:focus-visible{background:#00a4dc;border-color:#00a4dc;color:#fff}.scribeDlg .askrow .link{background:transparent;text-decoration:underline;opacity:.8;padding-left:4px;padding-right:4px}.scribeDlg .askrow audio{height:36px;max-width:100%}' +
    '.scribeDlg .open{padding:10px 4px 12px;background:#262626;border-bottom:1px solid #2c2c2c}.scribeDlg .open audio{height:36px;max-width:100%}.scribeDlg .open label{display:block;margin-top:8px;font-size:13px;cursor:pointer}' +
    '.scribeDlg .msg{position:relative;padding-right:34px;overflow-wrap:anywhere}' +
    '.scribeDlg button.x{position:absolute;top:-4px;right:0;width:28px;height:28px;padding:0;border-radius:50%;background:#333;color:#eee;font-size:18px;line-height:28px;opacity:1}';
  document.head.appendChild(css);

  var dlgTimer = null;
  function inWords(line) { return line.split(' ').map(function (w) { return '<i style="font-style:normal;border-radius:.12em">' + esc(w) + '</i>'; }).join(' '); }
  // The sample line, one word at a time, as it will be with a film.
  setInterval(function () {
    [].slice.call(document.querySelectorAll('.scribeDlg [data-word]')).forEach(function (box) {
      var words = box.querySelectorAll('i'), now = Math.floor(Date.now() / 380) % (words.length + 2);
      var color = box.getAttribute('data-word'), behind = box.hasAttribute('data-box');
      for (var i = 0; i < words.length; i++) {
        var st = words[i].style, on = i === now;
        st.color = !on ? '' : behind ? inkOn(color) : color;
        st.background = on && behind ? color : '';
        st.padding = on && behind ? '0 .1em' : '';
        st.margin = on && behind ? '0 -.1em' : '';
        st.textShadow = on && behind ? 'none' : '';
      }
    });
  }, 90);
  // A frame of film with a sample line in the chosen look, at the size it has on screen (a share of the picture's height).
  function preview(look, name, word, behind) {
    if (!look) return '';
    var h = 216;
    var px = Math.max(11, look.SizePercent / 100 * h);
    var o = Math.max(0.6, look.OutlinePercent / 100 * h);
    var oc = look.OutlineColor || '#000';
    var shadow = look.Box ? 'none' : [o + 'px 0 0 ' + oc, -o + 'px 0 0 ' + oc, '0 ' + o + 'px 0 ' + oc, '0 ' + -o + 'px 0 ' + oc, o + 'px ' + o + 'px 0 ' + oc, -o + 'px ' + -o + 'px 0 ' + oc, '0 ' + Math.max(1, look.ShadowPercent / 100 * h * 1.5) + 'px 3px rgba(0,0,0,.6)'].join(',');
    var hex = (look.BoxColor || '#000000').replace('#', '');
    var box = look.Box ? 'rgba(' + parseInt(hex.slice(0, 2), 16) + ',' + parseInt(hex.slice(2, 4), 16) + ',' + parseInt(hex.slice(4, 6), 16) + ',' + (look.BoxOpacity / 100) + ')' : 'transparent';
    var style = 'font-family:\'' + String(look.Font || 'Arial').replace(/["'<>]/g, '') + '\',Helvetica,Arial,sans-serif;font-size:' + px.toFixed(1) + 'px;font-weight:' + (look.Bold ? 700 : 500) + ';color:' + look.Color + ';text-shadow:' + shadow + ';background:' + box + ';padding:' + (look.Box ? '.1em .45em' : '0') + ';border-radius:.15em;line-height:1.25';
    return '<div class="small" style="margin-top:10px">' + esc(f(T.lookIs, { n: T.looks[name] || name })) + '</div>' +
      '<div class="pv" style="height:' + h + 'px"><span style="position:absolute;left:0;right:0;bottom:' + look.BottomPercent + '%;text-align:center;font-size:' + px.toFixed(1) + 'px;line-height:1.3"><span style="' + style + '"' + (word ? ' data-word="' + esc(apart(word, behind ? (look.Box ? look.BoxColor : '') : look.Color)) + '"' + (behind ? ' data-box' : '') : '') + '>' + inWords(T.sample1) + '<br>' + inWords(T.sample2) + '</span></span></div>';
  }

  // A small editor of the look under the preview, for administrators: a ready-made look, or your own size, colour,
  // outline or box and height on the picture. The preview follows every change; Save keeps it for everyone.
  var PRESETS = {
    netflix: { Font: 'Helvetica Neue', SizePercent: 4.6, Bold: false, Color: '#FFFFFF', OutlineColor: '#000000', OutlinePercent: 0.16, ShadowPercent: 0.12, Box: false, BoxColor: '#000000', BoxOpacity: 60, BottomPercent: 7 },
    cinema: { Font: 'Arial', SizePercent: 5.2, Bold: true, Color: '#F5F5F5', OutlineColor: '#000000', OutlinePercent: 0.24, ShadowPercent: 0.1, Box: false, BoxColor: '#000000', BoxOpacity: 60, BottomPercent: 5.5 },
    large: { Font: 'Arial', SizePercent: 6.4, Bold: true, Color: '#FFFFFF', OutlineColor: '#000000', OutlinePercent: 0.1, ShadowPercent: 0, Box: true, BoxColor: '#000000', BoxOpacity: 65, BottomPercent: 6 },
    contrast: { Font: 'Arial', SizePercent: 5.6, Bold: true, Color: '#FFE600', OutlineColor: '#000000', OutlinePercent: 0.1, ShadowPercent: 0, Box: true, BoxColor: '#000000', BoxOpacity: 90, BottomPercent: 6 }
  };
  function lookEditor(look, name, on, color, how) {
    var l = look || PRESETS.netflix;
    var opt = function (v) { return '<option value="' + v + '"' + (v === (name || 'netflix') ? ' selected' : '') + '>' + esc(T.looks[v] || v) + '</option>'; };
    return '<details class="lookedit"><summary>' + esc(T.lookEdit) + '</summary>' +
      '<div class="lrow"><label>' + esc(T.lookPreset) + ' <select data-l="preset">' + ['netflix', 'cinema', 'large', 'contrast', 'custom'].map(opt).join('') + '</select></label></div>' +
      '<div class="lrow"><label>' + esc(T.lookSize) + ' <input type="range" data-l="SizePercent" min="3" max="8" step="0.1" value="' + l.SizePercent + '"></label>' +
      '<label>' + esc(T.lookHeight) + ' <input type="range" data-l="BottomPercent" min="3" max="20" step="0.5" value="' + l.BottomPercent + '"></label></div>' +
      '<div class="lrow"><label>' + esc(T.lookColor) + ' <input type="color" data-l="Color" value="' + esc(l.Color) + '"></label>' +
      '<label><input type="checkbox" data-l="Bold"' + (l.Bold ? ' checked' : '') + '> ' + esc(T.lookBold) + '</label>' +
      '<label><input type="checkbox" data-l="Box"' + (l.Box ? ' checked' : '') + '> ' + esc(T.lookBox) + '</label></div>' +
      '<div class="lrow"><label><input type="checkbox" data-l="word"' + (on ? ' checked' : '') + '> ' + esc(T.lookWord) + '</label><input type="color" data-l="wordColor" aria-label="' + esc(T.lookWord) + '" value="' + esc(color || '#FFD23F') + '">' +
      '<select data-l="wordStyle" aria-label="' + esc(T.lookWord) + '"><option value="text">' + esc(T.lookWordText) + '</option><option value="box"' + (how === 'box' ? ' selected' : '') + '>' + esc(T.lookWordBox) + '</option></select></div>' +
      '<div class="small">' + esc(T.lookWordHelp) + '</div>' +
      '<div class="lrow"><button type="button" class="main" data-a="savelook">' + esc(T.lookSave) + '</button><span class="small lookmsg"></span></div></details>';
  }

  function openDialog(id) {
    var dlg = document.createElement('div');
    dlg.className = 'scribeDlg';
    dlg.innerHTML = '<div class="box" role="dialog" aria-modal="true"><h3>' + esc(T.title) + '</h3><div class="body small">\u2026</div></div>';
    document.body.appendChild(dlg);
    function close() { clearInterval(dlgTimer); dlg.remove(); }
    dlg.addEventListener('click', function (e) { if (e.target === dlg) close(); });
    var langsReady = languages ? Promise.resolve(languages) : api('Languages').then(function (l) { languages = l || []; return languages; });
    Promise.all([langsReady, api('Item/' + id)]).then(function (r) {
      var s = r[1];
      var defaults = s.Defaults || [];
      var chips = function (codes) { return codes.map(function (c) { return '<label><input type="checkbox" data-pl="' + esc(c) + '" checked> ' + esc(langName(c)) + '</label>'; }).join(''); };
      var others = languages.filter(function (l) { return defaults.indexOf(l.Code) < 0; });
      var box = dlg.querySelector('.box');
      box.innerHTML = '<h3>' + esc(T.title) + '</h3><div class="small"><b>' + esc(s.Name) + '</b></div>' +
        '<div class="small">' + esc(s.Episodes ? f(T.episodes, { n: s.Episodes }) : (s.Have && s.Have.length ? f(T.has, { l: s.Have.map(langName).join(', ') }) : T.hasNone)) + '</div>' +
        (s.Ready ? '' : '<div class="small ko">' + esc(T.notReady) + '</div>') +
        (s.Translator ? '' : '<div class="small">' + esc(T.noTr) + '</div>') +
        '<div class="lookbox">' + preview(s.Look, s.LookName, s.Highlight ? s.HighlightColor : '', s.HighlightStyle === 'box') + '</div>' + (s.CanStop ? lookEditor(s.Look, s.LookName, s.Highlight, s.HighlightColor, s.HighlightStyle) : '') +
        '<div class="state"></div>' +
        '<div class="small" style="margin-top:10px">' + esc(T.pick) + '</div><div class="langs">' + chips(defaults) + '</div>' +
        '<select class="more"><option value="">' + esc(T.more) + '</option>' + others.map(function (l) { return '<option value="' + esc(l.Code) + '">' + esc(langName(l.Code)) + '</option>'; }).join('') + '</select>' +
        (s.Heard ? '<div class="small" style="margin-top:10px"><label style="cursor:pointer"><input type="checkbox" class="fresh"> ' + esc(T.fresh) + '</label><br>' + esc(f(T.freshHelp, { d: new Date(s.Heard).toLocaleDateString() })) + '</div>' : '') +
        '<div class="row"><button type="button" class="main" data-a="web">' + esc(T.web) + '</button><button type="button" class="main" data-a="make"' + (s.Ready ? '' : ' disabled') + '>' + esc(T.go) + '</button><button type="button" data-a="redo"' + (s.Ready ? '' : ' disabled') + '>' + esc(T.redo) + '</button><span style="flex:1"></span><button type="button" data-a="close">' + esc(T.close) + '</button></div>';
      var edit = { name: s.LookName || 'netflix', look: Object.assign({}, s.Look || PRESETS.netflix), word: !!s.Highlight, color: s.HighlightColor || '#FFD23F', how: s.HighlightStyle === 'box' ? 'box' : 'text' };
      box.addEventListener('input', function (e) {
        var k = e.target.getAttribute && e.target.getAttribute('data-l');
        if (!k) return;
        if (k === 'word') edit.word = e.target.checked;
        else if (k === 'wordColor' || k === 'wordStyle') { edit[k === 'wordColor' ? 'color' : 'how'] = e.target.value; edit.word = box.querySelector('[data-l="word"]').checked = true; }
        else if (k === 'preset') {
          edit.name = e.target.value;
          if (PRESETS[edit.name]) edit.look = Object.assign({}, PRESETS[edit.name]);
          ['SizePercent', 'BottomPercent', 'Color', 'Bold', 'Box'].forEach(function (f) {
            var el = box.querySelector('[data-l="' + f + '"]');
            if (!el) return;
            if (el.type === 'checkbox') el.checked = !!edit.look[f]; else el.value = edit.look[f];
          });
        } else {
          edit.look[k] = e.target.type === 'checkbox' ? e.target.checked : (e.target.type === 'range' ? parseFloat(e.target.value) : e.target.value);
          edit.name = 'custom';
          var sel = box.querySelector('[data-l="preset"]');
          if (sel) sel.value = 'custom';
        }
        box.querySelector('.lookbox').innerHTML = preview(edit.look, edit.name, edit.word ? edit.color : '', edit.how === 'box');
      });
      box.querySelector('.more').addEventListener('change', function () {
        if (!this.value) return;
        box.querySelector('.langs').insertAdjacentHTML('beforeend', chips([this.value]));
        this.querySelector('option[value="' + this.value + '"]').remove();
        this.value = '';
      });
      function showState(st) {
        var el = box.querySelector('.state');
        var html = '';
        if (st.Working) {
          var p = Math.round((st.Working.Fraction || 0) * 100);
          var stage = f(T.st[st.Working.Stage] || st.Working.Stage || '', { d: st.Working.Detail || '' }).replace(' ()', '');
          var left = timeLeft(st.Working);
          html += '<div class="small">' + esc(f(T.working, { s: stage, p: p }) + (left ? ' \u00b7 ' + left : '')) + '</div><div class="bar"><i style="width:' + p + '%"></i></div>' +
            (st.CanStop ? '<button type="button" data-a="stop">' + esc(T.stop) + '</button>' : '');
        }
        if (st.Queued > 0) html += '<div class="small">' + esc(st.Episodes ? f(T.queuedEp, { n: st.Queued }) : (st.Ahead > 0 ? f(T.queued, { n: st.Ahead }) : T.queuedNow)) + '</div>';
        if (!st.Working && !st.Queued && st.Last) {
          var x = '<button type="button" class="x" data-a="dismiss" title="' + esc(T.dismiss) + '" aria-label="' + esc(T.dismiss) + '">\u00d7</button>';
          if (st.Last.Ok && st.Last.Message === 'nothing_missing') html += '<div class="small msg">' + x + esc(T.lastSame) + '</div>';
          else if (st.Last.Message === 'not_found_online' && (st.Last.NotFound || []).length && !(st.Last.Languages || []).length) html += '<div class="small msg">' + x + esc(f(T.notFound, { l: st.Last.NotFound.map(langName).join(', ') })) + '</div>';
          else html += st.Last.Ok ? '<div class="small ok msg">' + x + esc(f(T.lastOk, { l: (st.Last.Languages || []).map(langName).join(', ') }) + ((st.Last.Downloaded || []).length ? ' ' + f(T.fromNet, { l: st.Last.Downloaded.map(function (d) { return langName(d.split(':')[0]); }).join(', ') }) : '') + ((st.Last.Styled || []).length ? ' ' + f(T.styledMsg, { l: st.Last.Styled.map(langName).join(', ') }) : '') + ((st.Last.Synced || []).length ? ' ' + f(T.syncedMsg, { l: st.Last.Synced.map(function (d) { return langName(d.split(':')[0]) + d.slice(d.indexOf(':') + 1).replace(' (fps)', ''); }).join(', ') }) : '') + ((st.Last.NotFound || []).length ? ' ' + f(T.notFound, { l: st.Last.NotFound.map(langName).join(', ') }) : '')) + '</div>'
            : '<div class="small ko msg">' + x + esc(f(T.lastKo, { m: (st.Last.Message || '').indexOf('no_space:') === 0 ? f(T.noRoom, { n: st.Last.Message.split(':')[1], f: st.Last.Message.split(':')[2] }) : why(st.Last.Message || '') })) + '</div>';
        }
        // The draft is for watching meanwhile, not one of the files to take: while it is waiting for the finished ones it is
        // only told about. Left behind by a job that was stopped, it is listed to be deleted.
        var busy = st.Working || st.Queued > 0;
        var files = (st.Files || []).filter(function (x) { return x.Kind !== 'draft' || !busy; });
        if (busy && files.length < (st.Files || []).length) html += '<div class="small">' + esc(T.draftHelp) + '</div>';
        if (files.length) {
          html += '<div class="files"><div class="small">' + esc(T.files) + '</div>' + files.map(function (fl) {
            var when = new Date(fl.Modified);
            var info = [langName(fl.Language) + (fl.Kind === 'styled' ? ' (' + T.styledKind + ')' : fl.Kind === 'draft' ? ' (' + T.draftKind + ')' : ''), fl.Format.toUpperCase(), fl.Where === 'media' ? T.inMedia : T.inMeta, when.toLocaleDateString() + ' ' + when.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })].concat(st.Highlight && fl.Kind !== 'draft' ? [fl.Lights ? T.lights : T.lightsNot] : []).join(' \u00b7 ');
            return '<div class="file" title="' + esc(fl.Name) + '"><span>' + esc(info) + '</span>' +
              (fl.Kind === 'made' ? '<button type="button" class="bin get" data-a="lines" data-where="' + esc(fl.Where) + '" data-name="' + esc(fl.Name) + '" title="' + esc(T.ed) + '" aria-label="' + esc(T.ed) + '"><span class="material-icons edit" aria-hidden="true"></span></button>' : '') +
              (fl.Kind === 'draft' ? '' : '<button type="button" class="bin get" data-a="download" data-where="' + esc(fl.Where) + '" data-name="' + esc(fl.Name) + '" title="' + esc(T.get) + '" aria-label="' + esc(T.get) + '"><span class="material-icons file_download" aria-hidden="true"></span></button>') +
              '<button type="button" class="bin" data-a="delete" data-where="' + esc(fl.Where) + '" data-name="' + esc(fl.Name) + '" title="' + esc(T.del) + '" aria-label="' + esc(T.del) + '"><span class="material-icons delete" aria-hidden="true"></span></button></div>';
          }).join('') + (files.some(function (a, i) { return files.some(function (b, j) { return j > i && a.Language === b.Language && a.Kind === b.Kind; }); }) ? '<div class="small">' + esc(T.twoFiles) + '</div>' : '') + '</div>';
        }
        // The word being said is on: where it can be seen on this title, or what is missing.
        if (st.Highlight && !st.Episodes && !busy) {
          var lit = files.filter(function (x) { return x.Lights; }).map(function (x) { return langName(x.Language); }).filter(function (x, i, all) { return all.indexOf(x) === i; });
          html += '<div class="small lights">' + esc(lit.length ? f(T.lightsWhich, { l: lit.join(', ') }) + (files.some(function (x) { return x.Lights && x.Format === 'ass'; }) ? '' : ' ' + T.lightsTv) : T.lightsNone) + '</div>';
        }
        if (st.Stale) html += '<div class="small">' + esc(T.stale) + ' <button type="button" data-a="reread">' + esc(T.reread) + '</button></div>';
        el.innerHTML = html;
        s = st;
      }
      showState(s);
      clearInterval(dlgTimer);
      dlgTimer = setInterval(function () {
        if (!document.body.contains(dlg)) { clearInterval(dlgTimer); return; }
        api('Item/' + id).then(showState, function () { /* ignore */ });
      }, 3000);
      box.addEventListener('click', function (e) {
        var b = e.target.closest('[data-a]');
        if (!b) return;
        var a = b.getAttribute('data-a');
        if (a === 'close') { close(); return; }
        if (a === 'dismiss') { b.closest('.msg').remove(); api('Item/' + id + '/Dismiss', 'POST').then(null, function () { /* ignore */ }); return; }
        if (a === 'lines') { openLines(id, b.getAttribute('data-where'), b.getAttribute('data-name')); return; }
        if (a === 'download') {
          b.disabled = true;
          download(id, b.getAttribute('data-where'), b.getAttribute('data-name')).then(function () { b.disabled = false; }, function () { b.disabled = false; alert(T.getFail); });
          return;
        }
        if (a === 'delete') {
          if (!confirm(f(T.delAsk, { n: b.getAttribute('data-name') }))) return;
          b.disabled = true;
          api('Item/' + id + '/Files/Delete', 'POST', { Where: b.getAttribute('data-where'), Name: b.getAttribute('data-name') })
            .then(null, function (err) {
              // Not there any more: that is what was asked.
              if (err && err.status === 404) return;
              b.disabled = false;
              alert(T.delFail);
              throw err;
            })
            .then(function () { return api('Item/' + id); })
            .then(function (st) { if (st) showState(st); }, function () { /* told above, or the next refresh shows it */ });
          return;
        }
        if (a === 'savelook') {
          b.disabled = true;
          var msg = box.querySelector('.lookmsg');
          api('Look', 'POST', { Preset: edit.name, Style: edit.look, Highlight: edit.word, HighlightColor: edit.color, HighlightStyle: edit.how }).then(function () {
            b.disabled = false; msg.textContent = T.lookSaved; loadLook();
          }, function () { b.disabled = false; msg.textContent = T.lookFail; });
          return;
        }
        if (a === 'reread') { b.disabled = true; api('Item/' + id + '/Refresh', 'POST').then(function () { b.textContent = T.rereadDone; }, function () { b.disabled = false; alert(T.failed); }); return; }
        if (a === 'stop') { api('Stop', 'POST').then(function () { return api('Item/' + id); }).then(showState, function () { alert(T.failed); }); return; }
        var langs = [].slice.call(box.querySelectorAll('[data-pl]')).filter(function (x) { return x.checked; }).map(function (x) { return x.getAttribute('data-pl'); });
        if (!langs.length) { alert(T.none); return; }
        b.disabled = true;
        // "Look online": downloads what exists. "Make with Scribe": makes what is missing. Both give others'
        // subtitles a copy in the look. "Redo": makes them again with Scribe, even those already there.
        api('Queue', 'POST', { ItemId: id, Force: a === 'redo', Fresh: a !== 'web' && !!(box.querySelector('.fresh') || {}).checked, Mode: a === 'web' ? 'web' : 'make', Languages: langs }).then(function () {
          b.disabled = false;
          return api('Item/' + id);
        }).then(showState, function () { b.disabled = false; alert(T.failed); });
      });
    }, function () {
      dlg.querySelector('.body').innerHTML = '<p>' + esc(T.failed) + '</p><div class="row"><button type="button">' + esc(T.close) + '</button></div>';
      dlg.querySelector('.body button').addEventListener('click', close);
    });
  }

  function clock(t) {
    t = Math.max(0, Math.floor(t));
    var two = function (n) { return (n < 10 ? '0' : '') + n; };
    return (t >= 3600 ? Math.floor(t / 3600) + ':' + two(Math.floor(t / 60) % 60) : Math.floor(t / 60)) + ':' + two(t % 60);
  }
  function letter(ch) { return !!ch && (ch.toLowerCase() !== ch.toUpperCase() || /[0-9]/.test(ch)); }
  // How many times a word is in a text, whole and with the same capitals.
  function times(text, word) {
    var n = 0, i = -1;
    text = text.replace(/\s+/g, ' ');
    while ((i = text.indexOf(word, i + 1)) >= 0) if (!letter(text[i - 1]) && !letter(text[i + word.length])) n++;
    return n;
  }
  // The word or name changed in a line, when that is all that changed: "Kavadon arriva" to "Kaladan arriva".
  function changed(was, now) {
    var a = was.split(/\s+/).filter(Boolean), b = now.split(/\s+/).filter(Boolean), start = 0;
    while (a.length && b.length && a[0] === b[0]) { a.shift(); b.shift(); start++; }
    while (a.length && b.length && a[a.length - 1] === b[b.length - 1]) { a.pop(); b.pop(); }
    if (!a.length || !b.length || a.length > 3 || b.length > 3) return null;
    var bare = function (w) { w = w.join(' '); while (w && !letter(w[0])) w = w.slice(1); while (w && !letter(w[w.length - 1])) w = w.slice(0, -1); return w; };
    var from = bare(a), to = bare(b);
    // Only names: a capital that isn't just the start of a sentence.
    var big = to.split(' ').map(function (w) { return w[0] !== w[0].toLowerCase(); });
    var capital = start > 0 ? big.indexOf(true) >= 0 : big.indexOf(false) < 0;
    return from.length > 1 && to && from !== to && capital ? { From: from, To: to } : null;
  }

  // The lines of one of Scribe's files: hear one, correct it, save it.
  function openLines(id, where, name) {
    var dlg = document.createElement('div');
    dlg.className = 'scribeDlg';
    dlg.innerHTML = '<div class="box wide" role="dialog" aria-modal="true"><h3>' + esc(T.ed) + '</h3><div class="small">' + esc(T.edHelp) + '</div>' +
      '<div style="margin-top:8px"><input type="text" class="find" placeholder="' + esc(T.edFind) + '" aria-label="' + esc(T.edFind) + '"></div>' +
      '<div class="chkbar" hidden><button type="button" data-b="check" aria-pressed="false"></button><span class="small">' + esc(T.edCheckHelp) + '</span></div>' +
      '<div class="list"><div class="small" style="padding:10px 4px">' + esc(T.edLoad) + '</div></div>' +
      '<div class="row"><span class="small told" role="status"></span><span style="flex:1"></span><button type="button" data-b="close">' + esc(T.close) + '</button></div></div>';
    document.body.appendChild(dlg);
    var list = dlg.querySelector('.list'), find = dlg.querySelector('.find'), told = dlg.querySelector('.told'), bar = dlg.querySelector('.chkbar');
    var lines = [], language = '', open = -1, sound = null, checking = false, about = null;
    var where2 = '?where=' + encodeURIComponent(where) + '&name=' + encodeURIComponent(name);
    function hush() { if (sound) { URL.revokeObjectURL(sound); sound = null; } }
    function close() { hush(); dlg.remove(); }
    function say(text, bad) { told.textContent = text; told.className = 'small told ' + (bad ? 'ko' : 'ok'); }
    function row(l, i) {
      if (i !== open) return '<button type="button" class="ln" data-i="' + i + '"><span class="when">' + clock(l.Start) + '</span><span>' + esc(l.Text).replace(/\n/g, '<br>') + '</span></button>';
      return '<div class="open" data-i="' + i + '"><div class="small">' + clock(l.Start) + ' \u2013 ' + clock(l.End) + '</div><textarea rows="2" maxlength="250" lang="' + esc(language) + '">' + esc(l.Text) + '</textarea>' +
        '<div class="small">' + esc(T.edGone) + '</div><label class="all" hidden><input type="checkbox"> <span></span></label>' +
        '<div class="row"><button type="button" data-b="play">' + esc(T.edPlay) + '</button><button type="button" data-b="wide">' + esc(T.edWide) + '</button><span class="player"></span><span style="flex:1"></span>' +
        '<button type="button" data-b="undo">' + esc(T.edUndo) + '</button><button type="button" class="main" data-b="save">' + esc(T.edSave) + '</button></div></div>';
    }
    // What Scribe isn't sure of: the line, the words in doubt, and a button for each thing they could be.
    function left() { return lines.reduce(function (n, l) { return n + (l.Ask || []).length; }, 0); }
    function askRow(l, i) {
      var a = l.Ask[0], short = function (t) { return esc(t.replace(/\n/g, ' ')); };
      var picks = a.To === null || a.To === undefined ? '<button type="button" data-b="keep">' + esc(T.edOk) + '</button>'
        : '<button type="button" class="pick" data-b="keep">' + short(a.From) + '</button><button type="button" class="pick" data-b="take">' + (a.To ? short(a.To) : esc(f(T.edDrop, { w: a.From.replace(/\n/g, ' ') }))) + '</button>';
      return '<div class="askrow" data-i="' + i + '"><span class="when">' + clock(l.Start) + '</span><div><div>' + esc(l.Text.slice(0, a.At)).replace(/\n/g, '<br>') + '<mark>' + esc(l.Text.substr(a.At, a.Length)).replace(/\n/g, '<br>') + '</mark>' + esc(l.Text.slice(a.At + a.Length)).replace(/\n/g, '<br>') + '</div>' +
        '<div class="row"><button type="button" data-b="hear">' + esc(T.edPlay) + '</button>' + picks + '<button type="button" class="link" data-b="fix">' + esc(T.edFix) + '</button><span class="player"></span></div></div></div>';
    }
    // The line with the other words in the place of those in doubt.
    function other(l, a) {
      var before = l.Text.slice(0, a.At), after = l.Text.slice(a.At + a.Length);
      if (!a.To) {
        after = after.replace(/^[,;:]?[ \n]*/, '');
        if (/^[.!?\u2026]/.test(after)) before = before.replace(/[,;: \n]+$/, '');
        else if (/^\W*$/.test(before) || /[.!?\u2026][\s"\u00bb\u201d-]*$/.test(before)) after = after.replace(/[^\W\d_]|[\u00c0-\u024f]/, function (c) { return c.toUpperCase(); });
      }
      var text = (before + a.To + after).trim(), rows = text.split('\n');
      return rows.length > 1 && !/^[-\u2013]/.test(rows[0]) && rows.some(function (r) { return r.length > 42; }) ? rows.join(' ') : text;
    }
    function settle(i, now, box) {
      var l = lines[i], a = l.Ask[0], top = list.scrollTop, place = [].indexOf.call(list.querySelectorAll('.askrow'), box);
      [].forEach.call(box.querySelectorAll('button'), function (b) { b.disabled = true; });
      api('Item/' + id + '/Lines', 'POST', { Where: where, Name: name, Lines: [{ Start: l.Start, Was: l.Text, Now: now }], Fix: null, Settled: a.From }).then(function (r) {
        lines = r.Lines || [];
        hush();
        var n = left();
        if (!n) checking = false;
        draw();
        list.scrollTop = top;
        var next = list.querySelectorAll('.askrow')[place];
        if (next) next.querySelector('[data-b="hear"]').focus({ preventScroll: true });
        say(n ? f(T.edLeft, { n: n }) : T.edLeftNone);
      }, failed(function () { [].forEach.call(box.querySelectorAll('button'), function (b) { b.disabled = false; }); }));
    }
    function failed(again) {
      return function (e) {
        again();
        if (e && e.status === 409) { load().then(function () { open = -1; draw(); say(T.edChanged, true); }); return; }
        say(f(T.edFail, { m: e && e.status === 500 ? T.edPerm : (e && (e.status || e.message)) || '' }), true);
      };
    }
    function moment(q) {
      var m = /^(?:(\d{1,2}):)?(\d{1,3}):(\d{2})$/.exec(q);
      return m ? (+(m[1] || 0)) * 3600 + (+m[2]) * 60 + (+m[3]) : null;
    }
    function draw(at) {
      var q = find.value.trim(), t = moment(q), low = q.toLowerCase();
      var shown = lines.map(function (l, i) { return { l: l, i: i }; }).filter(function (x) { return (!checking || x.i === open || (x.l.Ask || []).length) && (!q || t !== null || x.i === open || x.l.Text.replace(/\n/g, ' ').toLowerCase().indexOf(low) >= 0); });
      var n = left(), chk = bar.querySelector('button');
      bar.hidden = !n && !checking;
      bar.lastChild.hidden = !checking;
      chk.textContent = f(T.edCheck, { n: n });
      chk.setAttribute('aria-pressed', String(checking));
      list.innerHTML = shown.length ? shown.map(function (x) { return checking && x.i !== open ? askRow(x.l, x.i) : row(x.l, x.i); }).join('') : '<div class="small" style="padding:10px 4px">' + esc(T.edNone) + '</div>';
      if (t !== null && at === undefined) {
        var first = lines.filter(function (l) { return l.End >= t; })[0];
        at = first ? lines.indexOf(first) : lines.length - 1;
      }
      var el = at === undefined ? null : list.querySelector('[data-i="' + at + '"]');
      if (el) {
        list.scrollTop = el.offsetTop - list.offsetTop - list.clientHeight / 3;
        if (at !== open) el.classList.add('at');
      }
    }
    function load() {
      return api('Item/' + id + '/Lines' + where2).then(function (r) { lines = r.Lines || []; language = r.Language || ''; });
    }
    function word() {
      var box = list.querySelector('.open');
      return box ? changed(lines[open].Text, box.querySelector('textarea').value) : null;
    }
    // A name changed: it can be put right everywhere at once.
    function offer() {
      var box = list.querySelector('.open'), all = box.querySelector('.all'), w = word();
      all.hidden = !w;
      if (!w) { all.querySelector('input').checked = false; return; }
      var n = lines.reduce(function (sum, l, i) { return sum + (i === open ? 0 : times(l.Text, w.From)); }, 0);
      all.querySelector('span').textContent = f(T.edAll, { a: w.From, b: w.To, n: n === 0 ? '' : n === 1 ? T.edMoreOne : f(T.edMore, { n: n }) });
    }
    function play(l, more, player) {
      var c = client();
      if (!c || !player) return;
      [].forEach.call(list.querySelectorAll('.player'), function (p) { p.innerHTML = ''; });
      player.innerHTML = '<audio controls></audio>';
      var audio = player.firstChild;
      c.ajax({ url: c.getUrl('Scribe/Item/' + id + '/Sound?lang=' + encodeURIComponent(language) + '&from=' + Math.max(0, l.Start - more).toFixed(2) + '&to=' + (l.End + more).toFixed(2)), type: 'GET' }).then(function (r) { return r.blob(); }).then(function (b) {
        if (!document.body.contains(audio)) return;
        hush();
        sound = URL.createObjectURL(b);
        audio.src = sound;
        var p = audio.play();
        if (p && p.catch) p.catch(function () { /* the browser wants its own button pressed: it is there */ });
      }).then(null, function () { player.innerHTML = ''; say(T.edNoSound, true); });
    }
    function save(b) {
      var box = list.querySelector('.open'), l = lines[open], now = box.querySelector('textarea').value;
      var w = box.querySelector('.all input').checked ? word() : null;
      if (now.trim() === l.Text.trim()) { open = -1; draw(); return; }
      b.disabled = true;
      var doubt = about;
      var at = open;
      var ask = { Where: where, Name: name, Lines: [{ Start: l.Start, Was: l.Text, Now: now }], Fix: w };
      if (doubt) ask.Settled = doubt;
      api('Item/' + id + '/Lines', 'POST', ask).then(function (r) {
        var top = list.scrollTop;
        lines = r.Lines || [];
        open = -1;
        hush();
        if (!left()) checking = false;
        draw();
        list.scrollTop = top;
        var el = list.querySelector('[data-i="' + Math.min(at, lines.length - 1) + '"]');
        if (el) el.focus();
        say(r.Words > 1 ? f(T.edDoneAll, { n: r.Words }) : r.Words === 1 ? T.edDoneAllOne : T.edDone);
      }, failed(function () { b.disabled = false; }));
    }
    dlg.addEventListener('click', function (e) {
      if (e.target === dlg) { if (open < 0) close(); return; }
      var b = e.target.closest('[data-b]'), a = b && b.getAttribute('data-b');
      if (a === 'close') { close(); return; }
      if (a === 'undo') { hush(); open = -1; var top = list.scrollTop; draw(); list.scrollTop = top; return; }
      if (a === 'play' || a === 'wide') { play(lines[open], a === 'wide' ? 4 : 0.4, list.querySelector('.open .player')); return; }
      if (a === 'check') { checking = !checking; open = -1; hush(); say(''); draw(); list.scrollTop = 0; return; }
      var asked = b && b.closest('.askrow'), which = asked && +asked.getAttribute('data-i');
      if (a === 'hear') { play(lines[which], 0.8, asked.querySelector('.player')); return; }
      if (a === 'keep') { settle(which, lines[which].Text, asked); return; }
      if (a === 'take') { settle(which, other(lines[which], lines[which].Ask[0]), asked); return; }
      if (a === 'save') { save(b); return; }
      var ln = a === 'fix' ? asked : e.target.closest('.ln');
      if (!ln) return;
      var scroll = list.scrollTop;
      hush();
      open = +ln.getAttribute('data-i');
      about = a === 'fix' ? lines[open].Ask[0].From : null;
      say('');
      draw(open);
      list.scrollTop = scroll;
      var box = list.querySelector('.open');
      if (box.offsetTop - list.offsetTop < list.scrollTop || box.offsetTop - list.offsetTop + box.offsetHeight > list.scrollTop + list.clientHeight) list.scrollTop = box.offsetTop - list.offsetTop - 20;
      box.querySelector('textarea').focus({ preventScroll: true });
    });
    dlg.addEventListener('input', function (e) {
      if (e.target === find) { open = -1; hush(); draw(); list.scrollTop = moment(find.value.trim()) === null ? 0 : list.scrollTop; } else if (e.target.tagName === 'TEXTAREA') offer();
    });
    // Jellyfin has its own keys: what is typed here is only for here.
    dlg.addEventListener('keydown', function (e) {
      e.stopPropagation();
      if (e.key === 'Escape') { if (open >= 0) { hush(); open = -1; draw(); } else close(); }
      if (e.key === 'Enter' && (e.ctrlKey || e.metaKey) && open >= 0) { var b = list.querySelector('[data-b="save"]'); if (b && !b.disabled) save(b); }
    });
    load().then(function () { draw(); find.focus(); }, function () { list.innerHTML = ''; say(T.getFail, true); });
  }

  // Which item the visible details page shows (#/details?id=…).
  function currentItemId() {
    var h = location.hash || '';
    if (h.indexOf('details') < 0) return null;
    var m = /[?&]id=([0-9a-fA-F-]{32,36})/.exec(h);
    return m ? m[1].replace(/-/g, '') : null;
  }

  var known = {};
  function place() {
    var id = currentItemId();
    if (!id) return;
    var pageEl = document.querySelector('.page:not(.hide) .mainDetailButtons') || document.querySelector('#itemDetailPage:not(.hide) .mainDetailButtons') || document.querySelector('.mainDetailButtons');
    if (!pageEl || pageEl.querySelector('.scribeBtn[data-id="' + id + '"]')) return;
    var stale = pageEl.querySelector('.scribeBtn');
    if (stale) stale.remove();
    var check = known[id] || (known[id] = api('Item/' + id).then(function (s) {
      return s && s.Button && /^(Movie|Episode|Season|Series)$/.test(s.Kind || '');
    }, function () { return false; }));
    check.then(function (ok) {
      if (!ok || currentItemId() !== id || pageEl.querySelector('.scribeBtn[data-id="' + id + '"]')) return;
      var b = document.createElement('button');
      b.type = 'button';
      b.className = 'button-flat detailButton emby-button scribeBtn';
      b.setAttribute('data-id', id);
      b.title = T.button;
      b.innerHTML = '<div class="detailButton-content"><span class="material-icons detailButton-icon subtitles" aria-hidden="true"></span></div>';
      b.addEventListener('click', function (e) { e.preventDefault(); e.stopPropagation(); openDialog(id); });
      pageEl.appendChild(b);
    });
  }

  var pending = null;
  function soon() { clearTimeout(pending); pending = setTimeout(place, 300); }
  window.addEventListener('hashchange', soon);
  document.addEventListener('viewshow', soon);
  new MutationObserver(soon).observe(document.body, { childList: true, subtree: true });
  soon();
})();
