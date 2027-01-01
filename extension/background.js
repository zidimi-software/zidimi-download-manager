// Zidimi Download Manager — MV3 background service worker / Firefox event page.
// Talks to the desktop app through the native messaging host
// "com.zidimi.downloadmanager". Inspired by classic download-manager add-ons:
//
//  1. right-click menu items: a link, one media file, the page itself, all
//     links, or just the selected links
//  2. media sniffer: watches network responses for video/audio/HLS streams,
//     keeps a per-tab list, badges the toolbar icon and feeds the popup
//  3. optional download interception: takes over downloads the user starts in
//     the browser and hands them to the app; files the app cannot accept are
//     given back to the browser exactly once

const HOST_NAME = 'com.zidimi.downloadmanager';

const DEFAULTS = { intercept: true, minSizeKB: 0 };
const MAX_LINKS = 50; // one "Download all links" click adds at most this many
const MAX_MEDIA = 15; // media items kept per tab
const MIN_MEDIA_BYTES = 300 * 1024; // skip ad ticks, tiny sound effects

const MEDIA_TYPE = /^(video|audio)\//i;
const HLS_TYPE = /mpegurl/i;

// ---------------------------------------------------------------- options

async function getOpts() {
  return Object.assign({}, DEFAULTS, await chrome.storage.local.get(DEFAULTS));
}

// ---------------------------------------------------------- skipped sites

/** Bare host name of a URL in lower case, without "www.". */
function hostOf(url) {
  try {
    return new URL(url).hostname.replace(/^www\./, '').toLowerCase();
  } catch (exception) {
    return '';
  }
}

/** True when the user turned downloads off for this site (popup or context menu). */
async function isSiteSkipped(url) {
  const host = hostOf(url);
  if (!host) {
    return false;
  }

  const { siteOff } = await chrome.storage.local.get({ siteOff: [] });
  return Array.isArray(siteOff) && siteOff.includes(host);
}

// ---------------------------------------------------------------- helpers

function headerMap(list) {
  const out = {};
  for (const header of list || []) {
    out[header.name.toLowerCase()] = header.value || '';
  }
  return out;
}

// --------------------------------------------------------------- badge

function setBadge(text, color, tabId) {
  try {
    chrome.action.setBadgeBackgroundColor({ color });
    chrome.action.setBadgeText(tabId ? { tabId, text } : { text });
  } catch (exception) {
    // Badge APIs can be unavailable during shutdown; ignore.
  }
}

/** Shows a badge for a moment, then restores the media count of the tab. */
function flashBadge(text, color, tabId) {
  setBadge(text, color, tabId);
  setTimeout(() => {
    if (tabId) {
      pushToTab(tabId);
    } else {
      setBadge('', color);
    }
  }, 4000);
}

// ---------------------------------------------------- talking to the app

function sendToZidimi(message, tabId) {
  return new Promise((resolve) => {
    try {
      chrome.runtime.sendNativeMessage(HOST_NAME, message, (response) => {
        const error = chrome.runtime.lastError;

        if (error) {
          console.warn('[Zidimi] native host error:', error.message);
          flashBadge('!', '#DC2626', tabId);
          resolve({ ok: false, error: error.message });
          return;
        }

        if (response && response.ok) {
          flashBadge('✓', '#16A34A', tabId);
        } else {
          console.warn('[Zidimi] host replied:', response);
          flashBadge('!', '#DC2626', tabId);
        }

        resolve(response || { ok: false, error: 'No response from Zidimi.' });
      });
    } catch (exception) {
      console.warn('[Zidimi] send failed:', exception);
      flashBadge('!', '#DC2626', tabId);
      resolve({ ok: false, error: String(exception) });
    }
  });
}

/**
 * Adds several links through one long-lived native host connection. The host
 * process stays alive between messages, so the browser only spawns one
 * process for the whole batch instead of one per link.
 */
function sendBatch(links, referrer) {
  return new Promise((resolve) => {
    const queue = Array.isArray(links) ? links.slice(0, MAX_LINKS) : [];
    let port = null;
    let index = 0;
    let ok = 0;
    let failed = 0;
    let settled = false;

    const settle = (result) => {
      if (settled) {
        return;
      }
      settled = true;
      if (port) {
        try { port.disconnect(); } catch (_) { /* already gone */ }
        port = null;
      }
      resolve(result);
    };

    if (!queue.length) {
      settle({ ok: 0, failed: 0 });
      return;
    }

    try {
      port = chrome.runtime.connectNative(HOST_NAME);
    } catch (exception) {
      console.warn('[Zidimi] batch connect failed:', exception);
      settle({ ok: 0, failed: queue.length });
      return;
    }

    // The host process died mid-batch: report what arrived so far.
    port.onDisconnect.addListener(() => {
      settle({ ok, failed: failed + Math.max(0, queue.length - index) });
    });

    const postNext = () => {
      const link = queue[index];
      index += 1;
      try {
        port.postMessage({ type: 'add', url: link.url, referrer, pageUrl: null, quality: link.quality || null });
      } catch (exception) {
        console.warn('[Zidimi] batch post failed:', exception);
        failed += 1;
        settle({ ok, failed });
      }
    };

    port.onMessage.addListener((response) => {
      if (response && response.ok) {
        ok += 1;
      } else {
        failed += 1;
        console.warn('[Zidimi] batch link rejected:', response);
      }

      if (index < queue.length) {
        postNext();
      } else {
        settle({ ok, failed });
      }
    });

    postNext();
  });
}

// ------------------------------------------------------------ context menu

function makeMenus() {
  chrome.contextMenus.removeAll(() => {
    // One "Zidimi" submenu per docs/ui_template/code/ExtContextMenu.dc.html.
    chrome.contextMenus.create({ id: 'zidimi-root', title: chrome.i18n.getMessage('menuRoot'), contexts: ['all'] });
    chrome.contextMenus.create({ id: 'zidimi-link', parentId: 'zidimi-root', title: chrome.i18n.getMessage('menuLink'), contexts: ['link'] });
    chrome.contextMenus.create({ id: 'zidimi-selected', parentId: 'zidimi-root', title: chrome.i18n.getMessage('menuSelected'), contexts: ['selection'] });
    chrome.contextMenus.create({ id: 'zidimi-all', parentId: 'zidimi-root', title: chrome.i18n.getMessage('menuAllLinks'), contexts: ['page', 'frame'] });
    chrome.contextMenus.create({ id: 'zidimi-media', parentId: 'zidimi-root', title: chrome.i18n.getMessage('menuMedia'), contexts: ['video', 'audio', 'image'] });
    chrome.contextMenus.create({ id: 'zidimi-page', parentId: 'zidimi-root', title: chrome.i18n.getMessage('menuPage'), contexts: ['page'] });
    chrome.contextMenus.create({ id: 'zidimi-night', parentId: 'zidimi-root', title: chrome.i18n.getMessage('menuNight'), contexts: ['all'] });
    chrome.contextMenus.create({ id: 'zidimi-sep', parentId: 'zidimi-root', type: 'separator', contexts: ['all'] });
    chrome.contextMenus.create({ id: 'zidimi-off', parentId: 'zidimi-root', title: chrome.i18n.getMessage('menuDisableSite'), contexts: ['all'] });
  });
}

// Honors the options-page toggle: "Show 'Download with Zidimi' in right-click menus".
async function updateMenus() {
  const { showMenus } = await chrome.storage.local.get({ showMenus: true });

  if (showMenus) {
    makeMenus();
  } else {
    chrome.contextMenus.removeAll(() => {});
  }
}

chrome.runtime.onInstalled.addListener(updateMenus);
chrome.runtime.onStartup.addListener(updateMenus);

chrome.storage.onChanged.addListener((changes, area) => {
  if (area === 'local' && changes.showMenus) {
    updateMenus();
  }
});

chrome.contextMenus.onClicked.addListener(async (info, tab) => {
  const referrer = tab && tab.url ? tab.url : null;
  const tabId = tab ? tab.id : null;

  if (info.menuItemId === 'zidimi-off') {
    const host = hostOf(info.pageUrl || referrer || '');
    if (host) {
      const stored = await chrome.storage.local.get({ siteOff: [] });
      const list = Array.isArray(stored.siteOff) ? stored.siteOff : [];
      if (!list.includes(host)) {
        list.push(host);
        await chrome.storage.local.set({ siteOff: list });
      }
      flashBadge('—', '#8A5300', tabId);
    }
    return;
  }

  if (await isSiteSkipped(info.pageUrl || referrer || '')) {
    return;
  }

  if (info.menuItemId === 'zidimi-all' || info.menuItemId === 'zidimi-selected') {
    if (!tab) return;
    const reply = await chrome.tabs
      .sendMessage(tab.id, { type: 'zidimi-collect-links', selection: info.menuItemId === 'zidimi-selected' })
      .catch(() => null);

    if (reply && reply.links && reply.links.length) {
      const result = await sendBatch(reply.links, reply.page || referrer);
      if (result.ok > 0) {
        flashBadge(String(result.ok), '#16A34A', tabId);
      } else {
        flashBadge('!', '#DC2626', tabId);
      }
    } else {
      flashBadge('!', '#DC2626', tabId);
    }
    return;
  }

  const url = info.linkUrl || info.srcUrl || info.pageUrl;

  if (!url) {
    return;
  }

  const queue = info.menuItemId === 'zidimi-night' ? 'night' : null;
  const message = { type: 'add', url, referrer, pageUrl: info.pageUrl || null };
  if (queue) {
    message.queue = queue;
  }

  await sendToZidimi(message, tabId);
});

// ---------------------------------------------------------- media sniffer

// media_<tabId>: [{ url, type, size }] detected on that tab
const mediaKeyOf = (tabId) => `media_${tabId}`;

async function addMedia(tabId, item) {
  const key = mediaKeyOf(tabId);
  const current = (await chrome.storage.session.get(key))[key] || [];

  if (current.some((entry) => entry.url === item.url)) {
    return;
  }

  current.push(item);
  while (current.length > MAX_MEDIA) {
    current.shift();
  }

  await chrome.storage.session.set({ [key]: current });
  pushToTab(tabId);
}

async function itemsForTab(tabId) {
  const reply = await chrome.storage.session.get(mediaKeyOf(tabId));
  return reply[mediaKeyOf(tabId)] || [];
}

async function clearTab(tabId) {
  await chrome.storage.session.remove(mediaKeyOf(tabId));
  pushToTab(tabId);
}

async function pushToTab(tabId) {
  const items = await itemsForTab(tabId);
  setBadge(items.length ? String(items.length) : '', '#2563EB', tabId);
}

chrome.webRequest.onHeadersReceived.addListener(
  (details) => {
    if (details.tabId < 0 || details.statusCode < 200 || details.statusCode >= 300) {
      return;
    }

    const url = details.url;
    if (!/^https?:/i.test(url)) {
      return;
    }

    // YouTube speaks its own dialect: googlevideo addresses are tied to the
    // player session and barely ever download correctly outside of it.
    if (/googlevideo\.com/i.test(url)) {
      return;
    }

    const headers = headerMap(details.responseHeaders);
    const type = (headers['content-type'] || '').toLowerCase();
    const isHls = HLS_TYPE.test(type) || /\.m3u8(\?|$)/i.test(url);
    const isMedia = MEDIA_TYPE.test(type) && !type.includes('mp2t'); // skip HLS chunks

    if (!isHls && !isMedia) {
      return;
    }

    // Byte-range pieces of a bigger stream cannot be saved as a file.
    if (/[?&](range|bytestart)=/i.test(url)) {
      return;
    }

    let size = 0;
    const rangeTotal = /\/(\d+)\s*$/.exec(headers['content-range'] || '');
    if (rangeTotal) {
      size = Number(rangeTotal[1]);
    } else if (headers['content-length']) {
      size = Number(headers['content-length']);
    }

    if (!isHls && size > 0 && size < MIN_MEDIA_BYTES) {
      return;
    }

    addMedia(details.tabId, {
      url,
      type: isHls ? 'HLS stream' : type.split(';')[0],
      size
    });
  },
  { urls: ['<all_urls>'] },
  ['responseHeaders']
);

chrome.tabs.onUpdated.addListener(async (tabId, info) => {
  if (info.url) {
    // New page: the previously detected media no longer belongs here.
    await clearTab(tabId);
  }
});

chrome.tabs.onRemoved.addListener((tabId) => {
  chrome.storage.session.remove(mediaKeyOf(tabId));
});

// --------------------------------------------------- download interception

// Remembered in session storage, not in memory: the service worker dies
// whenever it likes, and a lost marker made the same file come back forever.
const BYPASS_KEY = 'zidimi-leavedToBrowser';
const RECENT_KEY = 'zidimi-recentlySent';

async function takeBypass(url) {
  const list = (await chrome.storage.session.get(BYPASS_KEY))[BYPASS_KEY] || [];
  const now = Date.now();
  const fresh = list.filter((entry) => now - entry.at < 120000);
  const hit = fresh.some((entry) => entry.url === url);
  await chrome.storage.session.set({ [BYPASS_KEY]: fresh.filter((entry) => entry.url !== url) });
  return hit;
}

async function addBypass(url) {
  const list = (await chrome.storage.session.get(BYPASS_KEY))[BYPASS_KEY] || [];
  list.push({ url, at: Date.now() });
  await chrome.storage.session.set({ [BYPASS_KEY]: list.slice(-50) });
}

/** The same address handed to the app a moment ago (pages can fire twice). */
async function sentRecently(url) {
  const list = (await chrome.storage.session.get(RECENT_KEY))[RECENT_KEY] || [];
  const now = Date.now();
  const fresh = list.filter((entry) => now - entry.at < 15000);
  const hit = fresh.some((entry) => entry.url === url);
  if (!hit) {
    fresh.push({ url, at: now });
  }
  await chrome.storage.session.set({ [RECENT_KEY]: fresh.slice(-50) });
  return hit;
}

/** Only downloads the user starts now, not ones the browser restores on start-up. */
function isNewDownload(item) {
  if (item.state && item.state !== 'in_progress') {
    return false;
  }

  // Ours (given back to the browser) and other extensions' downloads stay.
  if (item.byExtensionId) {
    return false;
  }

  const started = Date.parse(item.startTime || '');
  return Number.isNaN(started) || Date.now() - started <= 30000;
}

/** True while the user holds Alt (content.js writes altAt), so the browser keeps the download. */
async function altHeld() {
  try {
    const { altAt } = await chrome.storage.session.get({ altAt: 0 });
    return !!altAt && Date.now() - altAt < 3000;
  } catch (_) {
    return false;
  }
}

/** Decides whether the app takes over a browser download. */
async function shouldTakeOver(item) {
  const opts = await getOpts();
  if (!opts.intercept) return null;
  if (await altHeld()) return null;

  const url = item.finalUrl || item.url;
  if (!url || !/^https?:/i.test(url)) return null; // blob:, data:, file: stay in the browser
  if (await isSiteSkipped(item.referrer || url)) return null;
  if (!isNewDownload(item)) return null;
  if (await takeBypass(url)) return null;
  if (opts.minSizeKB > 0 && item.totalBytes > 0 && item.totalBytes < opts.minSizeKB * 1024) return null;
  if (await sentRecently(url)) return null;
  return url;
}

async function takeOver(item, url) {
  try {
    await chrome.downloads.cancel(item.id);
    await chrome.downloads.erase({ id: item.id });
  } catch (_) {
    // Already finished or gone; continue and see what the app says.
  }

  const response = await sendToZidimi({
    type: 'add',
    url,
    referrer: item.referrer || null,
    pageUrl: item.referrer || null
  });

  if (!response.ok) {
    // The app could not take it: give the download back to the browser, once.
    await addBypass(url);
    chrome.downloads.download({ url });
  }
}

// Primary interception point: runs before the browser picks a file name.
chrome.downloads.onDeterminingFilename.addListener((item, suggest) => {
  suggest();
  shouldTakeOver(item).then((url) => {
    if (url) takeOver(item, url);
  });
});

// Fallback for downloads that never reach onDeterminingFilename.
chrome.downloads.onCreated.addListener(async (item) => {
  const url = await shouldTakeOver(item);
  if (url) takeOver(item, url);
});

// ----------------------------------------------------- messages from popup

chrome.runtime.onMessage.addListener((message, _sender, sendResponse) => {
  if (message.type === 'zidimi-get-media') {
    itemsForTab(message.tabId).then(sendResponse);
    return true;
  }

  if (message.type === 'zidimi-clear-media') {
    clearTab(message.tabId).then(() => sendResponse({ ok: true }));
    return true;
  }

  if (message.type === 'zidimi-add') {
    // Sent by the on-video download button and the page button on the page.
    sendToZidimi(
      { type: 'add', url: message.url, referrer: message.referrer || null, pageUrl: message.pageUrl || null },
      _sender.tab ? _sender.tab.id : null
    ).then(sendResponse);
    return true;
  }

  return false;
});