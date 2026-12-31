// Zidimi popup — built for non-technical users.
//
// Views, decided by one ping:
//   • #main    — app is reachable and the site is on: detected media + paste-a-link box.
//   • #setup   — app not reachable: "Chưa thấy Zidimi trên máy" (ExtStates).
//   • #siteOff — downloads are paused for this site (ExtStates).
// Technical details (full URLs, extension ID) only appear as tooltips/inside setup.
// Layout follows docs/ui_template/code/BrowserPopup.dc.html and ExtStates.dc.html.

const HOST_NAME = 'com.zidimi.downloadmanager';
const MAX_SCAN_LINKS = 50;

const pillEl = document.getElementById('pill');
const powerBtn = document.getElementById('power');
const settingsBtn = document.getElementById('settings');
const mainEl = document.getElementById('main');
const setupEl = document.getElementById('setup');
const siteOffEl = document.getElementById('siteOff');
const mediaBox = document.getElementById('media');
const mediaEmptyEl = document.getElementById('mediaempty');
const scanPageBtn = document.getElementById('scanPage');
const pasteAddressBtn = document.getElementById('pasteAddress');
const urlInput = document.getElementById('url');
const sendBtn = document.getElementById('send');
const resultEl = document.getElementById('result');
const extIdEl = document.getElementById('extid');
const copyBtn = document.getElementById('copyid');
const retryBtn = document.getElementById('retry');
const openAppBtn = document.getElementById('openApp');
const openResultEl = document.getElementById('openResult');
const siteOffTitleEl = document.getElementById('siteOffTitle');
const siteOnAgainBtn = document.getElementById('siteOnAgain');
const tabHereEl = document.getElementById('tabHere');
const tabRecentEl = document.getElementById('tabRecent');
const herePaneEl = document.getElementById('herePane');
const recentPaneEl = document.getElementById('recentPane');
const chipEls = Array.from(document.querySelectorAll('.chip'));
const siteOnEl = document.getElementById('siteOn');
const siteLabelEl = document.getElementById('siteLabel');
const getAllBtn = document.getElementById('getAll');
const clearMediaBtn = document.getElementById('clearMedia');
const QUALITIES = [
  { value: '', label: 'Chất lượng: mặc định' },
  { value: '2160p', label: '4K · 2160p' },
  { value: '1080p', label: 'MP4 · 1080p' },
  { value: '720p', label: 'MP4 · 720p' },
  { value: '480p', label: 'MP4 · 480p' },
  { value: 'audio', label: 'Âm thanh (MP3)' }
];

// ------------------------------------------------------------ i18n helpers

const msg = (key, fallback) => {
  const text = chrome.i18n.getMessage(key);
  return text || fallback || key;
};

for (const element of document.querySelectorAll('[data-i18n]')) {
  element.textContent = msg(element.getAttribute('data-i18n'));
}

for (const element of document.querySelectorAll('[data-i18n-placeholder]')) {
  element.placeholder = msg(element.getAttribute('data-i18n-placeholder'));
}

for (const element of document.querySelectorAll('[data-i18n-title]')) {
  element.title = msg(element.getAttribute('data-i18n-title'));
}

// ------------------------------------------------------------ helpers

const fmtSize = (bytes) => {
  if (!bytes || bytes < 1024) {
    return '';
  }
  const units = ['KB', 'MB', 'GB'];
  let size = bytes;
  let unit = -1;
  while (size >= 1024 && unit < units.length - 1) {
    size /= 1024;
    unit += 1;
  }
  return `${size.toFixed(unit ? 1 : 0)} ${units[unit]}`;
};

// Classify an item into one of our four friendly buckets.
function classify(item) {
  const type = String(item.type || '').toLowerCase();
  const url = String(item.url || '').toLowerCase();

  if (type.includes('hls') || url.includes('.m3u8')) {
    return 'stream';
  }
  if (type.startsWith('video/') || /\.(mp4|webm|mkv|mov|avi|m4v|ts)(\?|$)/.test(url)) {
    return 'video';
  }
  if (type.startsWith('audio/') || /\.(mp3|m4a|aac|wav|ogg|opus|flac)(\?|$)/.test(url)) {
    return 'audio';
  }
  return 'file';
}

const TYPE_KEY = {
  video: 'typeVideo',
  audio: 'typeAudio',
  stream: 'typeStream',
  file: 'typeFile'
};

const EXT_FALLBACK = {
  video: 'MP4',
  audio: 'M4A',
  stream: 'HLS',
  file: 'FILE'
};

// A short human name: prefer the file name inside the URL, else the site.
function friendlyName(item) {
  try {
    let path = new URL(item.url).pathname;
    path = decodeURIComponent(path);
    const last = path.split('/').filter(Boolean).pop();

    if (last && /\.[a-z0-9]{1,5}$/i.test(last) && last.length <= 60) {
      return last;
    }
    if (last && last.length <= 40) {
      return last;
    }

    return new URL(item.url).hostname.replace(/^www\./, '');
  } catch {
    return item.url || '';
  }
}

function fileExtension(item) {
  const match = /\.([a-z0-9]{1,5})(?:\?|#|$)/i.exec(item.url || '');
  return match ? match[1].toUpperCase() : EXT_FALLBACK[classify(item)];
}

function hostOf(url) {
  try {
    return new URL(url).hostname.replace(/^www\./, '').toLowerCase();
  } catch {
    return '';
  }
}

function setPill(kind, text) {
  pillEl.className = `pill ${kind}`;
  pillEl.textContent = text;
}

function showResult(ok, text) {
  resultEl.hidden = false;
  resultEl.className = `result ${ok ? 'ok' : 'fail'}`;
  resultEl.textContent = text;
}

function validUrl(value) {
  try {
    const parsed = new URL(value);
    return parsed.protocol === 'http:' || parsed.protocol === 'https:';
  } catch {
    return false;
  }
}

function callHost(message) {
  return new Promise((resolve) => {
    chrome.runtime.sendNativeMessage(HOST_NAME, message, (response) => {
      if (chrome.runtime.lastError) {
        resolve({ ok: false, error: chrome.runtime.lastError.message });
        return;
      }
      resolve(response || { ok: false, error: 'No response.' });
    });
  });
}

// ------------------------------------------------------------ site state

let currentTab = null;
let currentHost = '';
let currentMedia = [];
let currentFilter = 'all';
let siteOffList = [];
let interceptOn = true;

async function loadSettings() {
  const stored = await chrome.storage.local.get({ intercept: true, siteOff: [] });
  interceptOn = !!stored.intercept;
  siteOffList = Array.isArray(stored.siteOff) ? stored.siteOff : [];

  powerBtn.setAttribute('aria-pressed', interceptOn ? 'true' : 'false');
}

async function saveSiteOff() {
  await chrome.storage.local.set({ siteOff: siteOffList });
}

async function setSiteEnabled(host, enabled) {
  if (!host) {
    return;
  }

  const list = siteOffList.filter((entry) => entry !== host);
  if (!enabled) {
    list.push(host);
  }
  siteOffList = list;
  await saveSiteOff();
}

function showView(name) {
  mainEl.hidden = name !== 'main';
  setupEl.hidden = name !== 'setup';
  siteOffEl.hidden = name !== 'siteOff';
}

// ------------------------------------------------------------ media rows

async function sendItem(item, tab, button, quality) {
  button.disabled = true;
  const response = await callHost({
    type: 'add',
    url: item.url,
    referrer: tab ? tab.url : null,
    pageUrl: tab ? tab.url : null,
    quality: quality || null
  });
  button.disabled = false;

  if (response.ok) {
    button.textContent = '✓';
    button.title = msg('mediaSent');
    button.classList.add('done');
    return true;
  }

  button.textContent = msg('send');
  button.title = msg('mediaFail');
  button.classList.add('fail');
  setTimeout(() => {
    button.title = msg('send');
    button.classList.remove('fail');
  }, 2500);
  return false;
}

function makeMediaRow(item, tab) {
  const kind = classify(item);
  const sizeText = fmtSize(item.size);

  const row = document.createElement('div');
  row.className = 'row-item';
  row.title = item.url; // full address only as a tooltip

  const badge = document.createElement('span');
  badge.className = 'ft';
  badge.textContent = fileExtension(item);

  const info = document.createElement('div');
  info.className = 'row-info';

  const name = document.createElement('div');
  name.className = 'row-name';
  name.textContent = friendlyName(item);

  const meta = document.createElement('div');
  meta.className = 'mu';
  meta.textContent = sizeText
    ? `${msg(TYPE_KEY[kind])} · ${sizeText}`
    : msg(TYPE_KEY[kind]);

  info.append(name, meta);

  const button = document.createElement('button');
  button.className = 'btn s row-get';
  button.textContent = msg('send');
  button.addEventListener('click', () => sendItem(item, tab, button, qualitySel ? qualitySel.value : null));

  let qualitySel = null;
  if (kind === 'video' || kind === 'stream') {
    qualitySel = document.createElement('select');
    qualitySel.className = 'in';
    qualitySel.style.width = '116px';
    for (const q of QUALITIES) {
      const option = document.createElement('option');
      option.value = q.value;
      option.textContent = q.label;
      qualitySel.appendChild(option);
    }
    info.appendChild(qualitySel);
  }

  row.append(badge, info, button);
  return row;
}

function renderMedia() {
  if (currentMedia.length === 0) {
    mediaEmptyEl.hidden = false;
    mediaBox.replaceChildren(mediaEmptyEl);
    return;
  }

  const items = currentMedia.filter((item) => {
    if (currentFilter === 'all') {
      return true;
    }
    const kind = classify(item);
    return currentFilter === 'audio' ? kind === 'audio' : kind === currentFilter;
  });

  if (items.length === 0) {
    mediaEmptyEl.hidden = false;
    mediaBox.replaceChildren(mediaEmptyEl);
    return;
  }

  mediaBox.replaceChildren(
    ...items.map((item) => makeMediaRow(item, currentTab))
  );
}

function loadMedia() {
  if (!currentTab) {
    return;
  }

  chrome.runtime.sendMessage({ type: 'zidimi-get-media', tabId: currentTab.id }, (items) => {
    if (chrome.runtime.lastError) {
      return;
    }

    currentMedia = Array.isArray(items) ? items : [];
    renderMedia();
  });
}

// ------------------------------------------------------------ connection

async function checkConnection() {
  setPill('warn', '…');
  await loadSettings();

  const response = await callHost({ type: 'ping' });

  if (!response.ok) {
    setPill('warn', msg('connectionFail'));
    showView('setup');
    return;
  }

  if (currentHost && siteOffList.includes(currentHost)) {
    setPill('warn', msg('siteOffStatus'));
    siteOnEl.checked = false;
    siteOffTitleEl.textContent = msg('siteOffTitle').replace('{site}', currentHost);
    showView('siteOff');
    return;
  }

  setPill('ok', msg('pillReady'));
  showView('main');
  loadMedia();
}

// ------------------------------------------------------------ wiring

chrome.tabs.query({ active: true, currentWindow: true }).then(([tab]) => {
  currentTab = tab || null;
  currentHost = tab && tab.url ? hostOf(tab.url) : '';

  if (currentHost) {
    siteLabelEl.textContent = msg('siteLabelFormat').replace('{site}', currentHost);
  }
});

tabHereEl.addEventListener('click', () => {
  tabHereEl.setAttribute('aria-pressed', 'true');
  tabRecentEl.setAttribute('aria-pressed', 'false');
  herePaneEl.hidden = false;
  recentPaneEl.hidden = true;
  getAllBtn.hidden = false;
});

tabRecentEl.addEventListener('click', () => {
  tabRecentEl.setAttribute('aria-pressed', 'true');
  tabHereEl.setAttribute('aria-pressed', 'false');
  herePaneEl.hidden = true;
  recentPaneEl.hidden = false;
  getAllBtn.hidden = true;
});

for (const chip of chipEls) {
  chip.addEventListener('click', () => {
    currentFilter = chip.getAttribute('data-kind') || 'all';

    for (const other of chipEls) {
      other.setAttribute('aria-pressed', other === chip ? 'true' : 'false');
    }

    renderMedia();
  });
}

powerBtn.addEventListener('click', async () => {
  interceptOn = !interceptOn;
  powerBtn.setAttribute('aria-pressed', interceptOn ? 'true' : 'false');
  await chrome.storage.local.set({ intercept: interceptOn });
});

siteOnEl.addEventListener('change', async () => {
  await setSiteEnabled(currentHost, siteOnEl.checked);

  if (!siteOnEl.checked) {
    setPill('warn', msg('siteOffStatus'));
    siteOffTitleEl.textContent = msg('siteOffTitle').replace('{site}', currentHost);
    showView('siteOff');
  }
});

siteOnAgainBtn.addEventListener('click', async () => {
  await setSiteEnabled(currentHost, true);
  siteOnEl.checked = true;
  setPill('ok', msg('pillReady'));
  showView('main');
  loadMedia();
});

getAllBtn.addEventListener('click', async () => {
  if (!currentTab || currentMedia.length === 0) {
    return;
  }

  getAllBtn.disabled = true;
  let ok = 0;

  for (const item of currentMedia) {
    const response = await callHost({
      type: 'add',
      url: item.url,
      referrer: currentTab.url,
      pageUrl: currentTab.url
    });
    if (response.ok) {
      ok += 1;
    }
  }

  getAllBtn.disabled = false;
  showResult(ok > 0, ok > 0 ? msg('mediaSent') : msg('mediaFail'));
});

scanPageBtn.addEventListener('click', async () => {
  if (!currentTab) {
    return;
  }

  showResult(true, msg('scanning'));
  const reply = await chrome.tabs
    .sendMessage(currentTab.id, { type: 'zidimi-collect-links', selection: false })
    .catch(() => null);

  const links = reply && Array.isArray(reply.links) ? reply.links.slice(0, MAX_SCAN_LINKS) : [];
  if (links.length === 0) {
    showResult(false, msg('scanNone'));
    return;
  }

  let ok = 0;
  for (const link of links) {
    const response = await callHost({
      type: 'add',
      url: link.url,
      referrer: reply.page || currentTab.url,
      pageUrl: reply.page || currentTab.url
    });
    if (response.ok) {
      ok += 1;
    }
  }

  if (ok > 0) {
    showResult(true, msg('scanSent').replace('{n}', String(ok)));
  } else {
    showResult(false, msg('mediaFail'));
  }
});

pasteAddressBtn.addEventListener('click', () => {
  urlInput.focus();
});

clearMediaBtn.addEventListener('click', () => {
  if (!currentTab) {
    return;
  }
  chrome.runtime.sendMessage({ type: 'zidimi-clear-media', tabId: currentTab.id }, () => {
    currentMedia = [];
    renderMedia();
  });
});

openAppBtn.addEventListener('click', async () => {
  openResultEl.hidden = true;
  const response = await callHost({ type: 'open' });
  if (!response.ok) {
    openResultEl.hidden = false;
    openResultEl.textContent = msg('openAppFail');
  }
});

settingsBtn.addEventListener('click', () => {
  chrome.runtime.openOptionsPage();
  window.close();
});

retryBtn.addEventListener('click', checkConnection);

extIdEl.textContent = chrome.runtime.id;
extIdEl.title = chrome.runtime.id;

copyBtn.addEventListener('click', async () => {
  try {
    await navigator.clipboard.writeText(chrome.runtime.id);
    copyBtn.textContent = msg('copied');
    setTimeout(() => {
      copyBtn.textContent = msg('copy');
    }, 1500);
  } catch {
    // Clipboard may be blocked; the ID is visible and selectable anyway.
  }
});

sendBtn.addEventListener('click', async () => {
  const url = urlInput.value.trim();

  if (!validUrl(url)) {
    showResult(false, msg('invalidUrl'));
    return;
  }

  sendBtn.disabled = true;
  showResult(true, msg('sending'));

  const response = await callHost({ type: 'add', url, referrer: null, pageUrl: null });
  sendBtn.disabled = false;

  if (response.ok) {
    showResult(true, msg('sentOk'));
    urlInput.value = '';
  } else {
    showResult(false, `${msg('sentFail')} ${response.error || ''}`);
  }
});

urlInput.addEventListener('keydown', (event) => {
  if (event.key === 'Enter') {
    sendBtn.click();
  }
});

checkConnection();
