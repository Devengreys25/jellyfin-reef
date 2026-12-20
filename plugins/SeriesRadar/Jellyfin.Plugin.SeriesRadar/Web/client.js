// Series Radar: adds "Series Radar" to Jellyfin's side menu for administrators and the profiles they enabled.
(function () {
  'use strict';
  if (window.__seriesRadarMenu) return;
  window.__seriesRadarMenu = true;

  var script = document.currentScript;
  var root = (function () {
    try { return new URL(script.src, location.href).pathname.replace(/\/SeriesRadar\/client\.js.*$/, ''); } catch (e) { return ''; }
  })();
  var state = { user: null, allowed: false, checking: false };

  function api() { return window.ApiClient || null; }
  function token() {
    var c = api();
    try { if (c && typeof c.accessToken === 'function' && c.accessToken()) return c.accessToken(); } catch (e) { /* ignore */ }
    return null;
  }
  function userId() {
    var c = api();
    try { return c && typeof c.getCurrentUserId === 'function' ? c.getCurrentUserId() : null; } catch (e) { return null; }
  }
  function italian() { return /^it/i.test(document.documentElement.lang || navigator.language || ''); }

  function check() {
    var uid = userId(), tok = token();
    if (!uid || !tok) { state.user = null; state.allowed = false; removeLink(); return; }
    if (uid === state.user || state.checking) { if (state.allowed) addLink(); return; }
    state.checking = true;
    fetch(root + '/SeriesRadar/Me', { headers: { 'Authorization': 'MediaBrowser Token="' + tok + '"' } })
      .then(function (r) { return r.ok ? r.json() : { Allowed: false }; })
      .then(function (me) { state.user = uid; state.allowed = !!(me && me.Allowed); state.button = !!(me && me.Allowed && me.FollowButton); if (state.allowed) addLink(); else removeLink(); followButton(); })
      .catch(function () { /* try again later */ })
      .then(function () { state.checking = false; });
  }

  function removeLink() {
    var l = document.getElementById('srMenuLink');
    if (l) l.remove();
  }

  function addLink() {
    if (document.getElementById('srMenuLink')) return;
    var host = document.querySelector('.mainDrawer .customMenuOptions') || document.querySelector('.mainDrawer .libraryMenuOptions');
    if (!host) return;
    var a = document.createElement('a');
    a.id = 'srMenuLink';
    a.href = '#';
    a.className = 'navMenuOption lnkMediaFolder emby-button';
    a.innerHTML = '<span class="material-icons navMenuOptionIcon live_tv" aria-hidden="true"></span><span class="sectionName navMenuOptionText">Series Radar</span>';
    a.addEventListener('click', function (e) { e.preventDefault(); open(); });
    host.appendChild(a);
  }

  function close() {
    var o = document.getElementById('srOverlay');
    if (o) o.remove();
    document.documentElement.style.overflow = '';
  }

  function open() {
    close();
    try { var d = document.querySelector('.mainDrawer'); if (d && window.Emby && window.Emby.Page) { /* drawer closes on navigation */ } } catch (e) { /* ignore */ }
    var o = document.createElement('div');
    o.id = 'srOverlay';
    o.style.cssText = 'position:fixed;inset:0;z-index:99999;background:#101010;display:flex;flex-direction:column;padding-top:env(safe-area-inset-top);';
    var bar = document.createElement('div');
    bar.style.cssText = 'display:flex;align-items:center;justify-content:space-between;padding:8px 12px;background:#1c1c1c;color:#fff;font:600 16px system-ui,sans-serif;';
    bar.innerHTML = '<span>Series Radar</span>';
    var x = document.createElement('button');
    x.type = 'button';
    x.textContent = '\u2715';
    x.setAttribute('aria-label', italian() ? 'Chiudi' : 'Close');
    x.style.cssText = 'background:none;border:0;color:#fff;font-size:22px;padding:4px 10px;cursor:pointer;';
    x.addEventListener('click', close);
    bar.appendChild(x);
    var f = document.createElement('iframe');
    f.src = root + '/SeriesRadar/Page';
    f.title = 'Series Radar';
    f.style.cssText = 'flex:1;border:0;width:100%;background:#101010;';
    o.appendChild(bar);
    o.appendChild(f);
    document.body.appendChild(o);
    document.documentElement.style.overflow = 'hidden';
  }

  // ---- "Follow" button on a series page (optional, from the settings)
  var shown = null;
  function seriesIdFromUrl() {
    var m = /[?&]id=([0-9a-f]{32}|[0-9a-f-]{36})/i.exec(location.hash || location.search || '');
    return m ? m[1].replace(/-/g, '').toLowerCase() : null;
  }
  function headers() { return { 'Authorization': 'MediaBrowser Token="' + token() + '"', 'Content-Type': 'application/json' }; }
  function label(s) {
    var it = italian();
    return s.Followed && s.Follow !== 0 ? (it ? '\ud83d\udce1 Segui gi\u00e0 \u00b7 Smetti' : '\ud83d\udce1 Following \u00b7 Stop') : (it ? '\ud83d\udce1 Segui su Series Radar' : '\ud83d\udce1 Follow on Series Radar');
  }
  function paint(btn, s) {
    btn.textContent = label(s);
    btn.title = s.Next && s.Next.Airs ? (italian() ? 'Prossimo episodio: ' : 'Next episode: ') + new Date(s.Next.Airs).toLocaleDateString() : '';
  }
  function followButton() {
    var old = document.getElementById('srFollowBtn');
    var id = state.button && token() ? seriesIdFromUrl() : null;
    if (!id || !/details/i.test(location.hash || location.pathname)) { if (old) old.remove(); shown = null; return; }
    if (old && shown === id && document.body.contains(old)) return;
    if (old) old.remove();
    shown = id;
    fetch(root + '/SeriesRadar/Series/' + id, { headers: headers() }).then(function (r) { return r.ok ? r.json() : null; }).then(function (s) {
      if (!s || shown !== id || seriesIdFromUrl() !== id) return;
      var host = [].slice.call(document.querySelectorAll('.mainDetailButtons, .detailButtons')).filter(function (x) { return x.offsetParent; })[0]
        || [].slice.call(document.querySelectorAll('.detailPagePrimaryContent, .detailPageContent')).filter(function (x) { return x.offsetParent; })[0];
      if (!host || document.getElementById('srFollowBtn')) return;
      var b = document.createElement('button');
      b.id = 'srFollowBtn';
      b.type = 'button';
      b.style.cssText = 'margin:6px 8px;padding:8px 14px;border-radius:999px;border:1px solid rgba(255,255,255,.25);background:rgba(110,169,255,.18);color:inherit;font:inherit;cursor:pointer;';
      paint(b, s);
      b.addEventListener('click', function () {
        var on = !(s.Followed && s.Follow !== 0);
        b.disabled = true;
        fetch(root + '/SeriesRadar/Series/' + id + '/Follow', { method: 'POST', headers: headers(), body: JSON.stringify({ Follow: on ? 1 : 0, FromSeason: s.FromSeason, SeasonsOnly: s.SeasonsOnly }) })
          .then(function (r) { return r.ok ? r.json() : null; })
          .then(function (n) { if (n) { s = n; paint(b, s); } })
          .catch(function () { /* ignore */ })
          .then(function () { b.disabled = false; });
      });
      host.appendChild(b);
    }).catch(function () { /* not a series, or no access */ });
  }
  window.addEventListener('hashchange', function () { setTimeout(followButton, 600); });
  setInterval(followButton, 2500);

  window.addEventListener('hashchange', close);
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') close(); });
  setInterval(check, 2000);
  check();
})();
