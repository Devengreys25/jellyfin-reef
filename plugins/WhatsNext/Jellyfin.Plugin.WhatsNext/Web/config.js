const pluginId = 'b4ae6f9e-d438-4dd3-8150-4de92132b06d';

const textFields = ['SmtpHost', 'SmtpUser', 'SmtpPassword', 'FromAddress', 'FromName', 'PublicUrl'];
const numberFields = ['SmtpPort', 'DaysBack', 'Recommendations', 'AvoidRepeatWeeks'];

const days = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const frequencies = ['Weekly', 'TwiceMonthly', 'Monthly'];

// Library types that can hold movies or series (music, books and the like are not shown)
const videoLibraryTypes = ['movies', 'tvshows', 'mixed', '', undefined, null];

// ---------------------------------------------------------------------------
// Translations. The page follows the language of the Jellyfin dashboard.
// To add a language: copy the "en" block, translate it, and add a case in pickLanguage().
// ---------------------------------------------------------------------------
const strings = {
    en: {
        intro: 'Emails each user the titles in your library they haven\'t seen yet, picked from what they watched: similar titles, same director, same actors.',
        whenTitle: 'When to send it',
        frequency: 'How often',
        weekly: 'Every week (about 4 times a month)',
        twiceMonthly: 'Twice a month (1st and 3rd chosen day of the month)',
        monthly: 'Once a month (1st chosen day of the month)',
        day: 'Day',
        time: 'Time',
        nextSend: 'Next email: {0}',
        lastSent: 'Last email: {0}.',
        neverSent: 'No email sent on schedule yet.',
        overdue: 'A scheduled email has not gone out yet: it will be sent when Jellyfin next starts, or retried within the hour if sending failed.',
        catchUpHelp: 'If the server is off at that time, the email goes out when Jellyfin starts again.',
        recipientsTitle: 'Recipients',
        recipientsHelp: 'Tick the users who should get the email and write their address. "Preview" and "Send test" save the settings first; a test send does not count towards the titles already recommended.',
        librariesTitle: 'Libraries to pick titles from',
        librariesHelp: 'Tick the libraries the recommendations come from. With none ticked, all of them are used. What was watched counts in every library either way.',
        noLibraries: 'No movie or TV libraries found.',
        libMovies: 'Movies',
        libShows: 'TV shows',
        libMixed: 'Movies and shows',
        libOther: 'Video',
        contentTitle: 'Content',
        emailLanguage: 'Email language',
        recommendations: 'How many titles to recommend',
        avoidRepeat: 'Weeks before a title can be recommended again',
        skipSagas: 'Don\'t recommend sequels or other films of a saga already started',
        seasonal: 'Themed picks for holidays and film days',
        seasonalHelp: 'When an occasion comes before the next email, up to 3 titles for it are added: Christmas, Halloween, Valentine\'s Day, Star Wars Day (4 May), Back to the Future Day (21 October) and other film days. Titles are found by their TMDB keywords and sagas.',
        skipSagasHelp: 'If a user has seen a film of a saga (e.g. one "Harry Potter"), the other films of that saga are left out: they already know them. Sagas come from the TMDB metadata.',
        autoHistory: 'Cover everything watched since the previous email',
        autoHistoryHelp: 'Recommended: a weekly email covers the last week, a monthly one the last month.',
        daysBack: 'Days of history to consider',
        publicUrl: 'Public address of Jellyfin (optional)',
        publicUrlHelp: 'E.g. https://jellyfin.example.com — adds an "Open in Jellyfin" button to each title.',
        smtpTitle: 'Email (SMTP)',
        smtpHost: 'SMTP server',
        smtpHostHelp: 'For Gmail: smtp.gmail.com',
        smtpPort: 'Port',
        smtpPortHelp: '587 with STARTTLS (recommended). Port 465 is not supported.',
        smtpTls: 'Use STARTTLS',
        smtpUser: 'SMTP user',
        smtpPassword: 'SMTP password',
        smtpPasswordHelp: 'With Gmail you need an "app password" (Google Account → Security), not your normal password.',
        fromAddress: 'Sender address',
        fromAddressHelp: 'If empty, the SMTP user is used.',
        fromName: 'Sender name',
        save: 'Save',
        preview: 'Preview',
        sendTest: 'Send test',
        emailPlaceholder: 'email@example.com',
        preparingPreview: 'Preparing the preview…',
        previewFailed: 'Preview failed',
        checkLog: 'Check the server log for details.',
        missingEmailTitle: 'Email missing',
        missingEmail: 'Write an address for this user.',
        sentTitle: 'Sent',
        sent: 'Test email sent to {0}.',
        sendFailed: 'Sending failed',
        checkSmtp: 'Check the SMTP settings and the server log.',
        dayNames: ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'],
        monthNames: ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'],
        formatDate: (dayName, day, monthName, time) => `${dayName} ${day} ${monthName} at ${time}`
    },
    it: {
        intro: 'Manda a ciascun utente i titoli della libreria che non ha ancora visto, scelti in base a cosa ha guardato: titoli simili, dello stesso regista o con gli stessi attori.',
        whenTitle: 'Quando inviarla',
        frequency: 'Quante volte',
        weekly: 'Ogni settimana (circa 4 volte al mese)',
        twiceMonthly: 'Due volte al mese (il 1° e il 3° giorno scelto del mese)',
        monthly: 'Una volta al mese (il 1° giorno scelto del mese)',
        day: 'Giorno',
        time: 'Ora',
        nextSend: 'Prossimo invio: {0}',
        lastSent: 'Ultimo invio: {0}.',
        neverSent: 'Nessun invio programmato ancora.',
        overdue: 'Un invio programmato non è ancora partito: partirà al prossimo avvio di Jellyfin, oppure entro un\'ora se l\'invio non è riuscito.',
        catchUpHelp: 'Se a quell\'ora il server è spento, l\'email parte quando Jellyfin viene riavviato.',
        recipientsTitle: 'Destinatari',
        recipientsHelp: 'Spunta gli utenti che devono ricevere l\'email e scrivi il loro indirizzo. "Anteprima" e "Invia prova" salvano prima le impostazioni; l\'invio di prova non conta per i titoli già consigliati.',
        librariesTitle: 'Librerie da cui scegliere i titoli',
        librariesHelp: 'Spunta le librerie da cui pescare i consigli. Se non ne spunti nessuna li prende da tutte. Quello che è stato guardato conta comunque in tutte le librerie.',
        noLibraries: 'Non ho trovato librerie di film o serie.',
        libMovies: 'Film',
        libShows: 'Serie TV',
        libMixed: 'Film e serie',
        libOther: 'Video',
        contentTitle: 'Contenuto',
        emailLanguage: 'Lingua dell\'email',
        recommendations: 'Quanti titoli consigliare',
        avoidRepeat: 'Settimane prima di riproporre un titolo',
        skipSagas: 'Non consigliare seguiti o altri film di una saga già iniziata',
        seasonal: 'Consigli a tema per feste e giornate dei film',
        seasonalHelp: 'Quando prima della prossima email cade un\'occasione, si aggiungono fino a 3 titoli a tema: Natale, Halloween, San Valentino, Star Wars Day (4 maggio), Ritorno al futuro (21 ottobre) e altre giornate dei film. I titoli si riconoscono dalle parole chiave e dalle saghe di TMDB.',
        skipSagasHelp: 'Se un utente ha visto un film di una saga (es. un "Harry Potter"), gli altri film della stessa saga vengono esclusi: li conosce già. Le saghe vengono dai metadati di TMDB.',
        autoHistory: 'Racconta tutto quello visto dall\'invio precedente',
        autoHistoryHelp: 'Consigliato: con l\'invio settimanale considera l\'ultima settimana, con quello mensile l\'ultimo mese.',
        daysBack: 'Giorni di cronologia da considerare',
        publicUrl: 'Indirizzo pubblico di Jellyfin (facoltativo)',
        publicUrlHelp: 'Es. https://jellyfin.miodominio.it — aggiunge a ogni titolo il pulsante "Apri in Jellyfin".',
        smtpTitle: 'Email (SMTP)',
        smtpHost: 'Server SMTP',
        smtpHostHelp: 'Per Gmail: smtp.gmail.com',
        smtpPort: 'Porta',
        smtpPortHelp: '587 con STARTTLS (consigliata). La porta 465 non è supportata.',
        smtpTls: 'Usa STARTTLS',
        smtpUser: 'Utente SMTP',
        smtpPassword: 'Password SMTP',
        smtpPasswordHelp: 'Con Gmail serve una "password per le app" (Account Google → Sicurezza), non la password normale.',
        fromAddress: 'Indirizzo mittente',
        fromAddressHelp: 'Se vuoto usa l\'utente SMTP.',
        fromName: 'Nome mittente',
        save: 'Salva',
        preview: 'Anteprima',
        sendTest: 'Invia prova',
        emailPlaceholder: 'email@esempio.it',
        preparingPreview: 'Preparo l\'anteprima…',
        previewFailed: 'Anteprima non riuscita',
        checkLog: 'Controlla il log del server per i dettagli.',
        missingEmailTitle: 'Manca l\'email',
        missingEmail: 'Scrivi un indirizzo per questo utente.',
        sentTitle: 'Inviata',
        sent: 'Email di prova inviata a {0}.',
        sendFailed: 'Invio non riuscito',
        checkSmtp: 'Controlla le impostazioni SMTP e il log del server.',
        dayNames: ['domenica', 'lunedì', 'martedì', 'mercoledì', 'giovedì', 'venerdì', 'sabato'],
        monthNames: ['gennaio', 'febbraio', 'marzo', 'aprile', 'maggio', 'giugno', 'luglio', 'agosto', 'settembre', 'ottobre', 'novembre', 'dicembre'],
        formatDate: (dayName, day, monthName, time) => `${dayName} ${day} ${monthName} alle ${time}`
    }
};

function pickLanguage() {
    const lang = (document.documentElement.lang || navigator.language || 'en').toLowerCase();
    if (lang.startsWith('it')) { return 'it'; }
    return 'en';
}

const lang = pickLanguage();
const S = strings[lang];

function fmt(s, ...args) {
    return s.replace(/\{(\d+)\}/g, (_, i) => args[i]);
}

function escapeHtml(s) {
    return String(s || '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}

// Translates the static texts of the page. Labels of inputs and selects are created by
// Jellyfin from the "label" attribute, so the generated <label> is updated too.
function translatePage(view) {
    view.querySelectorAll('[data-i18n]').forEach(el => {
        const text = S[el.dataset.i18n];
        if (text) { el.textContent = text; }
    });
    view.querySelectorAll('[data-i18n-label]').forEach(el => {
        const text = S[el.dataset.i18nLabel];
        if (!text) { return; }
        el.setAttribute('label', text);
        const label = view.querySelector(`label[for="${el.id}"]`);
        if (label) { label.textContent = text; }
    });
}

function pad(n) {
    return String(n).padStart(2, '0');
}

// Enums arrive as text ("Friday"); accept numbers too, just in case.
function enumName(value, names, fallback) {
    if (typeof value === 'number') { return names[value] || fallback; }
    return names.includes(value) ? value : fallback;
}

// Same rule as the server (Schedule.IsSendDay).
function isSendDay(d, frequency, dayIndex) {
    if (d.getDay() !== dayIndex) { return false; }
    const n = d.getDate();
    if (frequency === 'Monthly') { return n <= 7; }
    if (frequency === 'TwiceMonthly') { return n <= 7 || (n >= 15 && n <= 21); }
    return true;
}

// Uses the browser's clock: it matches the real send when the browser and server share a time zone.
function updateNextSend(view) {
    const frequency = view.querySelector('#Frequency').value;
    const dayIndex = days.indexOf(view.querySelector('#SendDay').value);
    const hour = parseInt(view.querySelector('#SendHour').value, 10) || 0;
    const now = new Date();
    const d = new Date(now.getFullYear(), now.getMonth(), now.getDate(), hour);
    for (let i = 0; i < 62; i++) {
        if (d > now && isSendDay(d, frequency, dayIndex)) {
            const when = S.formatDate(S.dayNames[d.getDay()], d.getDate(), S.monthNames[d.getMonth()], pad(hour) + ':00');
            view.querySelector('#wpNextSend').textContent = fmt(S.nextSend, when);
            return;
        }
        d.setDate(d.getDate() + 1);
    }
}

// Shows when the last scheduled email went out, and whether a missed one is about to go out.
function loadStatus(view) {
    const box = view.querySelector('#wpStatus');
    ApiClient.ajax({ type: 'GET', url: ApiClient.getUrl('WhatsNext/Status'), dataType: 'json' }).then(st => {
        const last = st.LastSentUtc || st.lastSentUtc;
        const overdue = st.Overdue ?? st.overdue;
        let text;
        if (last) {
            const d = new Date(last);
            text = fmt(S.lastSent, S.formatDate(S.dayNames[d.getDay()], d.getDate(), S.monthNames[d.getMonth()], pad(d.getHours()) + ':' + pad(d.getMinutes())));
        } else {
            text = S.neverSent;
        }
        box.textContent = text + ' ' + (overdue ? S.overdue : S.catchUpHelp);
    }).catch(() => {
        box.textContent = S.catchUpHelp;
    });
}

function updateHistoryBox(view) {
    view.querySelector('#wpDaysBackBox').style.display = view.querySelector('#AutoHistory').checked ? 'none' : '';
}

function normId(id) {
    return String(id || '').replace(/-/g, '').toLowerCase();
}

function renderRecipients(view, users, recipients) {
    const byId = {};
    (recipients || []).forEach(r => { byId[normId(r.UserId)] = r; });
    view.querySelector('#wpRecipients').innerHTML = users.map(u => {
        const r = byId[normId(u.Id)] || {};
        return `
<div class="wpRecipient" data-userid="${escapeHtml(u.Id)}" style="display:flex;flex-wrap:wrap;align-items:center;gap:.8em;padding:.6em 0;border-bottom:1px solid rgba(128,128,128,.25);">
  <label style="min-width:11em;"><input is="emby-checkbox" type="checkbox" class="wpEnabled" ${r.Enabled ? 'checked' : ''} /><span>${escapeHtml(u.Name)}</span></label>
  <input is="emby-input" type="email" class="wpEmail" placeholder="${escapeHtml(S.emailPlaceholder)}" value="${escapeHtml(r.Email)}" style="flex:1;min-width:14em;" />
  <button is="emby-button" type="button" class="raised wpPreview"><span>${escapeHtml(S.preview)}</span></button>
  <button is="emby-button" type="button" class="raised wpSend"><span>${escapeHtml(S.sendTest)}</span></button>
</div>`;
    }).join('');
}

function renderLibraries(view, folders, selected) {
    const chosen = new Set((selected || []).map(normId));
    const libs = (folders || []).filter(f => f.ItemId && videoLibraryTypes.includes(f.CollectionType));
    const box = view.querySelector('#wpLibraries');
    if (libs.length === 0) {
        box.innerHTML = `<div class="fieldDescription">${escapeHtml(S.noLibraries)}</div>`;
        return;
    }
    const typeNames = { movies: S.libMovies, tvshows: S.libShows, mixed: S.libMixed };
    box.innerHTML = libs.map(f => `
<div class="checkboxContainer" style="margin-bottom:.4em;">
  <label><input is="emby-checkbox" type="checkbox" class="wpLibrary" data-id="${escapeHtml(f.ItemId)}" ${chosen.has(normId(f.ItemId)) ? 'checked' : ''} />
  <span>${escapeHtml(f.Name)} <span style="opacity:.6;">· ${escapeHtml(typeNames[f.CollectionType] || S.libOther)}</span></span></label>
</div>`).join('');
}

function readForm(view, config) {
    textFields.forEach(f => { config[f] = view.querySelector('#' + f).value.trim(); });
    numberFields.forEach(f => { config[f] = parseInt(view.querySelector('#' + f).value, 10) || 0; });
    config.SmtpUseTls = view.querySelector('#SmtpUseTls').checked;
    config.AutoHistory = view.querySelector('#AutoHistory').checked;
    config.SkipKnownSagas = view.querySelector('#SkipKnownSagas').checked;
    config.SeasonalPicks = view.querySelector('#SeasonalPicks').checked;
    config.EmailLanguage = view.querySelector('#EmailLanguage').value;
    config.Frequency = view.querySelector('#Frequency').value;
    config.SendDay = view.querySelector('#SendDay').value;
    config.SendHour = parseInt(view.querySelector('#SendHour').value, 10) || 0;
    config.LibraryIds = Array.from(view.querySelectorAll('.wpLibrary'))
        .filter(cb => cb.checked)
        .map(cb => cb.dataset.id);
    config.Recipients = Array.from(view.querySelectorAll('.wpRecipient')).map(row => ({
        UserId: row.dataset.userid,
        Email: row.querySelector('.wpEmail').value.trim(),
        Enabled: row.querySelector('.wpEnabled').checked
    }));
    return config;
}

function load(view) {
    Dashboard.showLoadingMsg();
    Promise.all([
        ApiClient.getPluginConfiguration(pluginId),
        ApiClient.getUsers(),
        ApiClient.getVirtualFolders().catch(() => [])
    ]).then(([config, users, folders]) => {
        textFields.forEach(f => { view.querySelector('#' + f).value = config[f] || ''; });
        numberFields.forEach(f => { view.querySelector('#' + f).value = config[f]; });
        view.querySelector('#SmtpUseTls').checked = !!config.SmtpUseTls;
        view.querySelector('#AutoHistory').checked = config.AutoHistory !== false;
        view.querySelector('#SkipKnownSagas').checked = config.SkipKnownSagas !== false;
        view.querySelector('#SeasonalPicks').checked = config.SeasonalPicks !== false;
        view.querySelector('#EmailLanguage').value = config.EmailLanguage === 'it' ? 'it' : 'en';
        view.querySelector('#Frequency').value = enumName(config.Frequency, frequencies, 'Weekly');
        view.querySelector('#SendDay').value = enumName(config.SendDay, days, 'Friday');
        view.querySelector('#SendHour').value = String(config.SendHour ?? 9);
        updateNextSend(view);
        updateHistoryBox(view);
        renderRecipients(view, users, config.Recipients);
        renderLibraries(view, folders, config.LibraryIds);
        loadStatus(view);
        Dashboard.hideLoadingMsg();
    }).catch(() => {
        Dashboard.hideLoadingMsg();
    });
}

function save(view, quiet) {
    Dashboard.showLoadingMsg();
    return ApiClient.getPluginConfiguration(pluginId).then(config => {
        return ApiClient.updatePluginConfiguration(pluginId, readForm(view, config)).then(result => {
            if (quiet) {
                Dashboard.hideLoadingMsg();
            } else {
                Dashboard.processPluginConfigurationUpdateResult(result);
            }
        });
    });
}

function preview(view, userId) {
    const win = window.open('', '_blank');
    if (win) {
        win.document.write(`<p style="font-family:sans-serif;padding:2em;">${escapeHtml(S.preparingPreview)}</p>`);
    }
    save(view, true).then(() => {
        Dashboard.showLoadingMsg();
        return ApiClient.ajax({ type: 'GET', url: ApiClient.getUrl('WhatsNext/Preview/' + userId), dataType: 'text' });
    }).then(html => {
        Dashboard.hideLoadingMsg();
        if (win) {
            win.document.open();
            win.document.write(html);
            win.document.close();
        }
    }).catch(() => {
        Dashboard.hideLoadingMsg();
        if (win) { win.close(); }
        Dashboard.alert({ title: S.previewFailed, message: S.checkLog });
    });
}

function sendTest(view, row) {
    const email = row.querySelector('.wpEmail').value.trim();
    if (!email) {
        Dashboard.alert({ title: S.missingEmailTitle, message: S.missingEmail });
        return;
    }
    save(view, true).then(() => {
        Dashboard.showLoadingMsg();
        return ApiClient.ajax({
            type: 'POST',
            url: ApiClient.getUrl('WhatsNext/Send/' + row.dataset.userid, { email: email })
        });
    }).then(() => {
        Dashboard.hideLoadingMsg();
        Dashboard.alert({ title: S.sentTitle, message: fmt(S.sent, email) });
    }).catch(err => {
        Dashboard.hideLoadingMsg();
        const show = msg => Dashboard.alert({ title: S.sendFailed, message: msg || S.checkSmtp });
        if (err && typeof err.text === 'function') {
            err.text().then(show, () => show());
        } else {
            show();
        }
    });
}

export default function (view) {
    // Day and hour options, in the page's language (Monday first)
    const daySelect = view.querySelector('#SendDay');
    daySelect.innerHTML = [1, 2, 3, 4, 5, 6, 0]
        .map(i => `<option value="${days[i]}">${escapeHtml(S.dayNames[i].charAt(0).toUpperCase() + S.dayNames[i].slice(1))}</option>`)
        .join('');
    view.querySelector('#SendHour').innerHTML = Array.from({ length: 24 }, (_, h) => `<option value="${h}">${pad(h)}:00</option>`).join('');
    translatePage(view);

    ['#Frequency', '#SendDay', '#SendHour'].forEach(id => view.querySelector(id).addEventListener('change', () => updateNextSend(view)));
    view.querySelector('#AutoHistory').addEventListener('change', () => updateHistoryBox(view));

    view.addEventListener('viewshow', () => load(view));

    view.querySelector('#watchPicksForm').addEventListener('submit', e => {
        e.preventDefault();
        save(view, false);
        return false;
    });

    view.querySelector('#wpRecipients').addEventListener('click', e => {
        const btn = e.target.closest('button');
        if (!btn) { return; }
        const row = btn.closest('.wpRecipient');
        if (btn.classList.contains('wpPreview')) {
            preview(view, row.dataset.userid);
        } else if (btn.classList.contains('wpSend')) {
            sendTest(view, row);
        }
    });
}
