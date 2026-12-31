// Zidimi page script:
//  1. link collector — dormant by design: it only wakes up when the background
//     asks it to, a few milliseconds after the user picks "Download all links"
//     or "Download selected links" in the context menu.
//  2. on-video download button — layout from docs/ui_template/code/ExtVideoButton.dc.html.
(() => {
  if (window.top !== window) return;

  // Hold Alt while clicking a link to let the browser download it itself.
  const setAlt = (down) => {
    try {
      chrome.storage.session.set({ altAt: down ? Date.now() : 0 });
    } catch (exception) {
      // session storage can be unavailable on old browsers.
    }
  };
  window.addEventListener('keydown', (event) => { if (event.key === 'Alt') setAlt(true); }, true);
  window.addEventListener('keyup', (event) => { if (event.key === 'Alt') setAlt(false); }, true);
  window.addEventListener('blur', () => setAlt(false));

  chrome.runtime.onMessage.addListener((message, _sender, sendResponse) => {
    if (message.type !== 'zidimi-collect-links') {
      return false;
    }

    const selection = message.selection ? getSelection() : null;
    const inSelection = (element) =>
      !selection || (selection.rangeCount > 0 && selection.containsNode(element, true));

    const links = [];
    const seen = new Set();

    const add = (url, text) => {
      if (!url || !/^https?:/i.test(url)) return;
      url = url.split('#')[0];
      if (!url || seen.has(url)) return;
      seen.add(url);
      links.push({ url, text: (text || '').replace(/\s+/g, ' ').trim().slice(0, 200) });
    };

    for (const anchor of document.querySelectorAll('a[href]')) {
      if (inSelection(anchor)) {
        add(anchor.href, anchor.innerText || anchor.title);
      }
    }

    for (const element of document.querySelectorAll('img[src], video[src], audio[src], source[src]')) {
      if (inSelection(element)) {
        add(element.src, element.alt || element.title || '');
      }
    }

    sendResponse({ page: location.href, links });
    return true;
  });

  // ------------------------------------------------------ video button

  const msg = (key, fallback) => chrome.i18n.getMessage(key) || fallback || key;
  const HIDDEN = new WeakSet();
  const overlays = new Map();
  let settings = { vbtn: true, vpos: 'right' };

  const STYLE = `
    .zdm-wrap { position: fixed; z-index: 2147483646; display: flex; flex-direction: column; align-items: flex-end; gap: 4px; font: 13px/1.45 'Be Vietnam Pro','Segoe UI',sans-serif; }
    .zdm-wrap.zdm-left { align-items: flex-start; }
    .zdm-bar { display: flex; gap: 0; background: #FFFFFF; border: 1px solid #C9CED8; border-radius: 6px; overflow: hidden; }
    .zdm-btn { height: 30px; display: inline-flex; align-items: center; justify-content: center; gap: 6px; padding: 0 10px; border: 0; background: transparent; color: #3A4150; font: inherit; font-size: 12px; cursor: pointer; white-space: nowrap; }
    .zdm-btn:hover { background: #EEF0F4; }
    .zdm-btn.zdm-x { padding: 0 8px; }
    .zdm-btn[disabled] { opacity: .4; cursor: default; }
    .zdm-menu { display: flex; flex-direction: column; width: 240px; padding: 4px; background: #FFFFFF; border: 1px solid #C9CED8; border-radius: 8px; box-shadow: 0 8px 24px rgba(23,27,34,.14); }
    .zdm-menu[hidden] { display: none; }
    .zdm-mi { min-height: 30px; display: flex; align-items: center; gap: 8px; padding: 0 10px; border: 0; border-radius: 4px; background: transparent; color: #171B22; font: inherit; text-align: left; cursor: pointer; }
    .zdm-mi:hover { background: #EEF0F4; }
    .zdm-sp { flex: 1; }
    .zdm-mu { color: #5B6372; font-size: 12px; }
  `;

  function injectStyle() {
    if (document.getElementById('zdm-style')) return;
    const style = document.createElement('style');
    style.id = 'zdm-style';
    style.textContent = STYLE;
    (document.head || document.documentElement).appendChild(style);
  }

  const ICON = '<svg width="16" height="16" viewBox="0 0 16 16" aria-hidden="true"><rect width="16" height="16" rx="4" fill="#1F5BD0"></rect><path d="M8 3v6.5M5.2 7L8 9.8 10.8 7M4.5 12.5h7" stroke="#FFFFFF" stroke-width="1.6" fill="none" stroke-linecap="round" stroke-linejoin="round"></path></svg>';

  function formatOf(url) {
    const clean = String(url).split(/[?#]/)[0];
    const match = /\.([a-z0-9]{2,5})$/i.exec(clean);
    const ext = match ? match[1].toUpperCase() : (url.includes('.m3u8') ? 'HLS' : 'VIDEO');
    return ext === 'M3U8' ? 'HLS' : ext;
  }

  function labelOf(url, video, index) {
    const format = formatOf(url);
    if (format === 'HLS') return 'HLS';
    const height = video.videoHeight || 0;
    const heightText = height >= 1900 ? '1080p' : height >= 1200 ? '720p' : height >= 700 ? '480p' : '';
    if (heightText) return `${format} · ${heightText}`;
    return index === 0 ? format : `${format} · ${index + 1}`;
  }

  function sourcesOf(video) {
    const urls = [];
    const push = (url) => {
      if (url && /^https?:/i.test(url) && !urls.includes(url)) urls.push(url);
    };
    if (video.currentSrc) push(video.currentSrc);
    for (const source of video.querySelectorAll('source[src]')) push(source.src);
    return urls;
  }

  function sendVideo(url, trigger) {
    trigger.disabled = true;
    chrome.runtime.sendMessage(
      { type: 'zidimi-add', url, referrer: location.href, pageUrl: location.href },
      (response) => {
        trigger.disabled = false;
        const ok = !chrome.runtime.lastError && response && response.ok;
        const text = trigger.textContent;
        trigger.textContent = ok ? '✓' : '✗';
        setTimeout(() => { trigger.textContent = text; }, 1400);
      }
    );
  }

  function buildOverlay(video) {
    if (!document.getElementById('zdm-style')) injectStyle();

    const wrap = document.createElement('div');
    wrap.className = `zdm-wrap${settings.vpos === 'left' ? ' zdm-left' : ''}`;

    const bar = document.createElement('div');
    bar.className = 'zdm-bar';

    const mainBtn = document.createElement('button');
    mainBtn.className = 'zdm-btn';
    mainBtn.type = 'button';
    mainBtn.innerHTML = `${ICON}<span>${msg('videoButton', 'Download this video')} ▾</span>`;

    const closeBtn = document.createElement('button');
    closeBtn.className = 'zdm-btn zdm-x';
    closeBtn.type = 'button';
    closeBtn.title = msg('hideButton', 'Hide button');
    closeBtn.setAttribute('aria-label', msg('hideButton', 'Hide button'));
    closeBtn.textContent = '✕';

    const menu = document.createElement('div');
    menu.className = 'zdm-menu';
    menu.hidden = true;

    const fillMenu = () => {
      menu.replaceChildren();
      const urls = sourcesOf(video);

      urls.forEach((url, index) => {
        const item = document.createElement('button');
        item.className = 'zdm-mi';
        item.type = 'button';
        item.title = url;
        const label = document.createElement('span');
        label.textContent = labelOf(url, video, index);
        const space = document.createElement('span');
        space.className = 'zdm-sp';
        const size = document.createElement('span');
        size.className = 'zdm-mu';
        size.textContent = '';
        item.append(label, space, size);
        item.addEventListener('click', () => {
          menu.hidden = true;
          sendVideo(url, mainBtn);
        });
        menu.appendChild(item);
      });

      for (const track of video.querySelectorAll('track[src]')) {
        if (!/^https?:/i.test(track.src)) continue;
        const item = document.createElement('button');
        item.className = 'zdm-mi';
        item.type = 'button';
        item.title = track.src;
        const label = document.createElement('span');
        label.textContent = `Phụ đề ${track.srclang || ''}`.trim();
        const space = document.createElement('span');
        space.className = 'zdm-sp';
        item.append(label, space);
        item.addEventListener('click', () => {
          menu.hidden = true;
          sendVideo(track.src, mainBtn);
        });
        menu.appendChild(item);
      }

      if (!menu.children.length) {
        const empty = document.createElement('div');
        empty.className = 'zdm-mu';
        empty.style.padding = '6px 10px';
        empty.textContent = msg('videoMenuEmpty', 'No video source found.');
        menu.appendChild(empty);
      }
    };

    mainBtn.addEventListener('click', () => {
      if (menu.hidden) fillMenu();
      menu.hidden = !menu.hidden;
    });

    closeBtn.addEventListener('click', () => {
      HIDDEN.add(video);
      removeOverlay(video);
    });

    bar.append(mainBtn, closeBtn);
    wrap.append(bar, menu);
    wrap.addEventListener('mousedown', (event) => event.stopPropagation());
    (document.body || document.documentElement).appendChild(wrap);

    overlays.set(video, { wrap, menu });
  }

  function removeOverlay(video) {
    const entry = overlays.get(video);
    if (entry) {
      entry.wrap.remove();
      overlays.delete(video);
    }
  }

  function placeOverlay(video, entry) {
    const rect = video.getBoundingClientRect();
    const visible = rect.width >= 220 && rect.height >= 120 &&
      rect.bottom > 0 && rect.right > 0 &&
      rect.top < window.innerHeight && rect.left < window.innerWidth;

    entry.wrap.style.display = visible ? 'flex' : 'none';
    if (!visible) return;

    const top = rect.top + 10;
    if (settings.vpos === 'left') {
      entry.wrap.style.left = `${rect.left + 10}px`;
      entry.wrap.style.right = 'auto';
    } else {
      entry.wrap.style.left = 'auto';
      entry.wrap.style.right = `${window.innerWidth - rect.right + 10}px`;
    }
    entry.wrap.style.top = `${top}px`;
  }

  function refresh() {
    for (const [video, entry] of overlays) {
      if (!video.isConnected) {
        removeOverlay(video);
        continue;
      }
      if (!settings.vbtn || HIDDEN.has(video)) {
        entry.wrap.style.display = 'none';
        continue;
      }
      placeOverlay(video, entry);
    }

    if (!settings.vbtn) return;

    for (const video of document.querySelectorAll('video')) {
      if (HIDDEN.has(video) || overlays.has(video)) continue;
      if (video.getBoundingClientRect().width < 220) continue;
      buildOverlay(video);
      placeOverlay(video, overlays.get(video));
    }
  }

  function applySettings() {
    chrome.storage.local.get({ vbtn: true, vpos: 'right' }).then((stored) => {
      settings = { vbtn: !!stored.vbtn, vpos: stored.vpos === 'left' ? 'left' : 'right' };
      for (const entry of overlays.values()) {
        entry.wrap.classList.toggle('zdm-left', settings.vpos === 'left');
      }
      refresh();
    });
  }

  chrome.storage.onChanged.addListener((changes, area) => {
    if (area === 'local' && (changes.vbtn || changes.vpos)) applySettings();
  });

  document.addEventListener('play', () => setTimeout(refresh, 300), true);
  window.addEventListener('resize', refresh, { passive: true });
  window.addEventListener('scroll', refresh, { passive: true, capture: true });
  setInterval(refresh, 1000);
  applySettings();
})();
