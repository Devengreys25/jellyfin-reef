// Health Check: adds "Health Check" to Jellyfin's side menu for administrators and the profiles they enabled.
(function () {
  'use strict';
  if (window.__healthCheckMenu) return;
  window.__healthCheckMenu = true;

  var script = document.currentScript;
  var root = (function () {
    try { return new URL(script.src, location.href).pathname.replace(/\/HealthCheck\/client\.js.*$/, ''); } catch (e) { return ''; }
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
    fetch(root + '/HealthCheck/Me', { headers: { 'Authorization': 'MediaBrowser Token="' + tok + '"' } })
      .then(function (r) { return r.ok ? r.json() : { Allowed: false }; })
      .then(function (me) { state.user = uid; state.allowed = !!(me && me.Allowed); if (state.allowed) addLink(); else removeLink(); })
      .catch(function () { /* try again later */ })
      .then(function () { state.checking = false; });
  }

  function removeLink() {
    var l = document.getElementById('hcMenuLink');
    if (l) l.remove();
  }

  function addLink() {
    if (document.getElementById('hcMenuLink')) return;
    var host = document.querySelector('.mainDrawer .customMenuOptions') || document.querySelector('.mainDrawer .libraryMenuOptions');
    if (!host) return;
    var a = document.createElement('a');
    a.id = 'hcMenuLink';
    a.href = '#';
    a.className = 'navMenuOption lnkMediaFolder emby-button';
    a.innerHTML = '<span class="material-icons navMenuOptionIcon health_and_safety" aria-hidden="true"></span><span class="sectionName navMenuOptionText">Health Check</span>';
    a.addEventListener('click', function (e) { e.preventDefault(); open(); });
    host.appendChild(a);
  }

  function close() {
    var o = document.getElementById('hcOverlay');
    if (o) o.remove();
    document.documentElement.style.overflow = '';
  }

  function open() {
    close();
    try { var d = document.querySelector('.mainDrawer'); if (d && window.Emby && window.Emby.Page) { /* drawer closes on navigation */ } } catch (e) { /* ignore */ }
    var o = document.createElement('div');
    o.id = 'hcOverlay';
    o.style.cssText = 'position:fixed;inset:0;z-index:99999;background:#101010;display:flex;flex-direction:column;padding-top:env(safe-area-inset-top);';
    var bar = document.createElement('div');
    bar.style.cssText = 'display:flex;align-items:center;justify-content:space-between;padding:8px 12px;background:#1c1c1c;color:#fff;font:600 16px system-ui,sans-serif;';
    bar.innerHTML = '<span>Health Check</span>';
    var x = document.createElement('button');
    x.type = 'button';
    x.textContent = '\u2715';
    x.setAttribute('aria-label', italian() ? 'Chiudi' : 'Close');
    x.style.cssText = 'background:none;border:0;color:#fff;font-size:22px;padding:4px 10px;cursor:pointer;';
    x.addEventListener('click', close);
    bar.appendChild(x);
    var f = document.createElement('iframe');
    f.src = root + '/HealthCheck/Page';
    f.title = 'Health Check';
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
