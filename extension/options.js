// Zidimi extension settings: connection check + interception + menus + min size.

const HOST_NAME = 'com.zidimi.downloadmanager';

const DEFAULTS = { intercept: true, minSizeKB: 0, showMenus: true, vbtn: true, vpos: 'right', siteOff: [] };

const interceptEl = document.getElementById('intercept');
const minSizeEl = document.getElementById('minSize');
const menusEl = document.getElementById('menus');
const vbtnEl = document.getElementById('vbtn');
const vposEl = document.getElementById('vpos');
const skipInputEl = document.getElementById('skipInput');
const skipAddBtn = document.getElementById('skipAdd');
const skipListEl = document.getElementById('skipList');
const savedEl = document.getElementById('saved');
const dotEl = document.getElementById('dot');
const connTextEl = document.getElementById('conntext');
const checkBtn = document.getElementById('check');

for (const element of document.querySelectorAll('[data-i18n]')) {
  const text = chrome.i18n.getMessage(element.getAttribute('data-i18n'));

  if (text) {
    element.textContent = text;
  }
}

let savedTimer = null;

function showSaved() {
  savedEl.textContent = chrome.i18n.getMessage('saved') || 'Settings saved.';

  if (savedTimer) {
    clearTimeout(savedTimer);
  }

  savedTimer = setTimeout(() => {
    savedEl.textContent = '';
  }, 1600);
}

// ------------------------------------------------------------ settings

async function load() {
  const options = await chrome.storage.local.get(DEFAULTS);
  interceptEl.checked = !!options.intercept;
  minSizeEl.value = Number(options.minSizeKB) || 0;
  menusEl.checked = !!options.showMenus;
  vbtnEl.checked = !!options.vbtn;
  vposEl.value = options.vpos === 'left' ? 'left' : 'right';
  siteOffList = Array.isArray(options.siteOff) ? options.siteOff : [];
  renderSkipList();
}

async function save() {
  await chrome.storage.local.set({
    intercept: interceptEl.checked,
    minSizeKB: Math.max(0, Number(minSizeEl.value) || 0),
    showMenus: menusEl.checked,
    vbtn: vbtnEl.checked,
    vpos: vposEl.value === 'left' ? 'left' : 'right'
  });
  showSaved();
}

interceptEl.addEventListener('change', save);
minSizeEl.addEventListener('change', save);
menusEl.addEventListener('change', save);
vbtnEl.addEventListener('change', save);
vposEl.addEventListener('change', save);

// ------------------------------------------------------------ skipped sites

let siteOffList = [];

function renderSkipList() {
  skipListEl.replaceChildren();

  if (siteOffList.length === 0) {
    const empty = document.createElement('div');
    empty.className = 'mu';
    empty.style.padding = '10px 0';
    empty.textContent = chrome.i18n.getMessage('recentEmpty') || 'Nothing here yet.';
    skipListEl.appendChild(empty);
    return;
  }

  for (const host of siteOffList) {
    const row = document.createElement('div');
    row.className = 'row tr';
    row.style.minHeight = '40px';

    const name = document.createElement('span');
    name.className = 'sp';
    name.textContent = host;

    const removeBtn = document.createElement('button');
    removeBtn.className = 'btn g s';
    removeBtn.textContent = chrome.i18n.getMessage('remove') || 'Remove';
    removeBtn.addEventListener('click', async () => {
      siteOffList = siteOffList.filter((entry) => entry !== host);
      await chrome.storage.local.set({ siteOff: siteOffList });
      renderSkipList();
      showSaved();
    });

    row.append(name, removeBtn);
    skipListEl.appendChild(row);
  }
}

async function addSite() {
  let host = skipInputEl.value.trim().toLowerCase();
  if (!host) {
    return;
  }

  host = host.replace(/^https?:\/\//, '').replace(/^www\./, '').split('/')[0];
  if (!host || siteOffList.includes(host)) {
    skipInputEl.value = '';
    return;
  }

  siteOffList = siteOffList.concat(host);
  await chrome.storage.local.set({ siteOff: siteOffList });
  skipInputEl.value = '';
  renderSkipList();
  showSaved();
}

skipAddBtn.addEventListener('click', addSite);
skipInputEl.addEventListener('keydown', (event) => {
  if (event.key === 'Enter') {
    addSite();
  }
});

// ------------------------------------------------------------ connection

function setConnection(ok) {
  dotEl.className = `dot ${ok ? 'ok' : 'fail'}`;
  connTextEl.className = `stext ${ok ? 'ok' : 'fail'}`;
  connTextEl.textContent = chrome.i18n.getMessage(ok ? 'connectionOk' : 'connectionFail');
}

async function checkConnection() {
  checkBtn.disabled = true;
  dotEl.className = 'dot';
  connTextEl.className = 'stext';
  connTextEl.textContent = chrome.i18n.getMessage('checking') || 'Checking…';

  chrome.runtime.sendNativeMessage(HOST_NAME, { type: 'ping' }, (response) => {
    checkBtn.disabled = false;
    setConnection(!chrome.runtime.lastError && !!response && response.ok);
  });
}

checkBtn.addEventListener('click', checkConnection);

// ------------------------------------------------------------ tabs

const tabButtons = document.querySelectorAll('.nv[data-tab]');
const tabPanes = document.querySelectorAll('[data-pane]');

for (const button of tabButtons) {
  button.addEventListener('click', () => {
    const id = button.getAttribute('data-tab');

    for (const other of tabButtons) {
      other.setAttribute('aria-pressed', other === button ? 'true' : 'false');
    }

    for (const pane of tabPanes) {
      pane.hidden = pane.getAttribute('data-pane') !== id;
    }
  });
}

// ------------------------------------------------------------ start

load();
checkConnection();
