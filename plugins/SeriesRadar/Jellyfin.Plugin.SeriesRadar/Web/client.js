// Series Radar: adds a calendar button to Jellyfin's top bar and "Series Radar" to its side menu,
// for administrators and the profiles they enabled. Both open the radar over the page, without the settings.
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
      .then(function (me) { state.user = uid; state.allowed = !!(me && me.Allowed); if (state.allowed) addLink(); else removeLink(); })
      .catch(function () { /* try again later */ })
      .then(function () { state.checking = false; });
  }

  function removeLink() {
    ['srMenuLink', 'srMenuLink2', 'srTopBtn'].forEach(function (id) { var l = document.getElementById(id); if (l) l.remove(); });
  }

  function title() { return italian() ? 'Series Radar: prossime uscite' : 'Series Radar: coming soon'; }

  // Top bar: next to the search button, in both the classic and the new Jellyfin layout.
  function addTopButton() {
    if (document.getElementById('srTopBtn')) return;
    var search = [].slice.call(document.querySelectorAll('.headerSearchButton, a[href$="#/search"], a[href*="#/search?"], a[href$="/search"]'))
      .filter(function (x) { return x.offsetParent; })[0];
    if (!search) return;
    var b = document.createElement('button');
    b.id = 'srTopBtn';
    b.type = 'button';
    b.title = title();
    b.setAttribute('aria-label', title());
    b.className = search.classList.contains('headerSearchButton') ? 'headerButton headerButtonRight paper-icon-button-light' : '';
    b.style.cssText = 'background:none;border:0;color:inherit;cursor:pointer;width:48px;height:48px;display:inline-flex;align-items:center;justify-content:center;border-radius:50%;padding:0;margin:0 2px;';
    b.innerHTML = '<span class="material-icons event" aria-hidden="true" style="font-size:24px">event</span>';
    b.addEventListener('mouseenter', function () { b.style.background = 'rgba(255,255,255,.08)'; });
    b.addEventListener('mouseleave', function () { b.style.background = 'none'; });
    b.addEventListener('click', function (e) { e.preventDefault(); e.stopPropagation(); open(); });
    search.parentNode.insertBefore(b, search);
  }

  function addLink() {
    addTopButton();
    // classic layout
    if (!document.getElementById('srMenuLink')) {
      var host = document.querySelector('.mainDrawer .customMenuOptions') || document.querySelector('.mainDrawer .libraryMenuOptions');
      if (host) {
        var a = document.createElement('a');
        a.id = 'srMenuLink';
        a.href = '#';
        a.className = 'navMenuOption lnkMediaFolder emby-button';
        a.innerHTML = '<span class="material-icons navMenuOptionIcon event" aria-hidden="true"></span><span class="sectionName navMenuOptionText">Series Radar</span>';
        a.addEventListener('click', function (e) { e.preventDefault(); open(); });
        host.appendChild(a);
      }
    }
    // new layout: copy the look of the "Favorites" entry of the drawer
    if (!document.getElementById('srMenuLink2')) {
      var fav = document.querySelector('.MuiDrawer-root a[href$="#/home?tab=1"], .MuiDrawer-root a[href$="/home?tab=1"]');
      var li = fav && fav.closest('li');
      if (li && li.parentNode) {
        var copy = li.cloneNode(true);
        copy.id = 'srMenuLink2';
        var link = copy.querySelector('a');
        link.setAttribute('href', '#');
        link.classList.remove('Mui-selected');
        var icon = copy.querySelector('svg');
        if (icon) { var m = document.createElement('span'); m.className = 'material-icons'; m.textContent = 'event'; m.setAttribute('aria-hidden', 'true'); icon.parentNode.replaceChild(m, icon); }
        var text = copy.querySelector('.MuiListItemText-primary, .MuiTypography-root');
        if (text) text.textContent = 'Series Radar';
        link.addEventListener('click', function (e) { e.preventDefault(); open(); });
        li.parentNode.appendChild(copy);
      }
    }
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

  window.addEventListener('hashchange', close);
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') close(); });
  setInterval(check, 2000);
  check();
})();
