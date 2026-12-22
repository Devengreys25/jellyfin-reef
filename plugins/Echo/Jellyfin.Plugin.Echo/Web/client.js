// Echo: gives subtitles the look chosen in Echo's settings, in Jellyfin's web player
// (browser, desktop apps, Jellyfin Media Player). Nothing else is touched.
(function () {
  'use strict';
  if (window.__echoLook) return;
  window.__echoLook = true;

  var script = document.currentScript;
  var root = (function () {
    try { return new URL(script.src, location.href).pathname.replace(/\/Echo\/client\.js.*$/, ''); } catch (e) { return ''; }
  })();

  function load() {
    var old = document.getElementById('echoLook');
    var link = document.createElement('link');
    link.id = 'echoLook';
    link.rel = 'stylesheet';
    link.href = root + '/Echo/Style.css?t=' + Date.now();
    link.onload = function () { if (old && old !== link) old.remove(); };
    document.head.appendChild(link);
  }

  load();
  // Settings may change while the page is open: read the look again whenever a video starts.
  document.addEventListener('playing', function (e) {
    if (e.target && e.target.tagName === 'VIDEO') load();
  }, true);
})();
