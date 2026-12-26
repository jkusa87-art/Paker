// Paker Web – interfejs
import { ROWS, ORDER } from './i18n.js';
export const VERSION = '0.1.10';

/* ---------- Tłumaczenia ---------- */
const T = {
  pl: {
    tagline: 'archiwizator ZIP, RAR, 7z – w przeglądarce', install: 'Zainstaluj',
    updateReady: 'Dostępna nowa wersja Pakera.', updateNow: 'Odśwież',
    dropTitle: 'Upuść tutaj archiwum albo pliki', dropHint: 'Archiwum otworzę, zwykłe pliki spakuję',
    openArchive: 'Otwórz archiwum', packFiles: 'Spakuj pliki',
    privacy: 'Wszystko dzieje się na Twoim urządzeniu – pliki nie są nigdzie wysyłane. Po pierwszym otwarciu działa też bez internetu.',
    back: 'Wróć', extractAll: 'Rozpakuj wszystko', extractSel: 'Rozpakuj zaznaczone', convertZip: 'Zapisz jako ZIP',
    test: 'Sprawdź archiwum', filter: 'Szukaj w archiwum…', colName: 'Nazwa', colSize: 'Rozmiar', colDate: 'Zmodyfikowano',
    packTitle: 'Nowe archiwum', addFiles: '+ Dodaj pliki', addFolder: '+ Dodaj folder', clear: 'Wyczyść',
    archName: 'Nazwa archiwum', format: 'Format', level: 'Kompresja', lvlFast: 'Szybka', lvlNormal: 'Normalna', lvlMax: 'Maksymalna',
    password: 'Hasło (opcjonalnie)', encNames: 'Szyfruj też nazwy plików', aesHint: 'Szyfrowanie AES-256',
    packGo: 'Spakuj i zapisz', fullApps: 'Pełne wersje Pakera:', free: 'Darmowy dla wszystkich – także firm, szkół i urzędów.',
    engine: 'Silnik: 7-Zip (Igor Pavlov, LGPL).', pwTitle: 'Archiwum jest zabezpieczone hasłem', cancel: 'Anuluj', ok: 'OK',
    pwWrong: 'Hasło jest nieprawidłowe. Spróbuj jeszcze raz.', pwEnter: 'Wpisz hasło, aby kontynuować.',
    opening: 'Otwieram archiwum…', extracting: 'Rozpakowuję…', packing: 'Pakuję…', converting: 'Zamieniam na ZIP…', testing: 'Sprawdzam archiwum…',
    loadingEngine: 'Uruchamiam silnik…',
    files: n => `${n} ${plural(n, 'plik', 'pliki', 'plików')}`, folders: n => `${n} ${plural(n, 'folder', 'foldery', 'folderów')}`,
    notArchive: 'To nie jest obsługiwane archiwum albo plik jest uszkodzony.', error: 'Wystąpił błąd.',
    damaged: 'Archiwum jest uszkodzone albo niekompletne.',
    testOk: 'Archiwum jest w porządku – wszystkie pliki są całe. ✔', testBad: 'W archiwum są błędy!',
    savedTo: (n, d) => `Rozpakowano ${n} – zapisano w folderze „${d}”.`, downloaded: n => `Pobrano: ${n}`,
    tooMany: 'Ta przeglądarka nie potrafi zapisać całego folderu naraz. Zaznacz mniej plików albo użyj „Zapisz jako ZIP”. Najlepiej działa Chrome lub Edge na komputerze.',
    manyDownloads: n => `Przeglądarka pobierze ${n} plików osobno (bez folderów). Kontynuować?`,
    packEmpty: 'Dodaj pliki albo foldery – możesz je też upuścić tutaj.', total: (n, s) => `${n} · razem ${s}`,
    hintZip: 'Otworzy go każdy komputer i telefon.', hint7z: 'Najmocniejsza kompresja – dobre do archiwizacji.',
    hintTar: 'Bez kompresji – popularny w Linuksie.', hintTgz: 'TAR + gzip – standard w Linuksie.',
    packed: (n, s) => `Gotowe: ${n} (${s})`, bigWarn: 'Uwaga: duże pliki (ponad 1,5 GB razem) mogą przekroczyć pamięć przeglądarki. Do bardzo dużych archiwów użyj Pakera na komputer.',
    remove: 'Usuń', download: 'Pobierz', dropToAdd: 'Upuść, aby dodać',
    leave: 'Trwa praca Pakera – na pewno zamknąć?', comment: 'Komentarz archiwum',
    favBtn: 'Dodaj skrót', favTitle: 'Zapisz Pakera, żeby mieć go zawsze pod ręką',
    favInstallTitle: 'Skrót na pulpicie / ekranie głównym', favInstallDesc: 'Paker otworzy się jak zwykły program – we własnym oknie, także bez internetu.',
    favInstallGo: 'Utwórz skrót', favBookmarkTitle: 'Dodaj do ulubionych (zakładek)',
    favBookmarkKeys: k => `Naciśnij ${k} – przeglądarka doda Pakera do ulubionych.`,
    favBookmarkMobile: 'Otwórz menu przeglądarki i stuknij ☆ (gwiazdkę) albo „Dodaj zakładkę”.',
    favBookmarkSafari: 'Stuknij „Udostępnij” (kwadrat ze strzałką) → „Dodaj zakładkę”.',
    favManualAndroid: 'Ikona na ekranie głównym (Android)', favManualIOS: 'Ikona na ekranie początkowym (iPhone, iPad)',
    favManualDesktop: 'Skrót na pulpicie', favManualMac: 'Ikona w Docku (Mac)',
    howAndroid: 'W Chrome stuknij menu ⋮ → „Dodaj do ekranu głównego” albo „Zainstaluj aplikację”. W Samsung Internet: menu ☰ → „Dodaj stronę do” → „Ekran startowy”.',
    howIOS: 'W Safari stuknij „Udostępnij” (kwadrat ze strzałką) → „Do ekranu początkowego” → „Dodaj”.',
    howMacSafari: 'W Safari wybierz menu Plik → „Dodaj do Docka”.',
    howDesktopChrome: 'W Chrome lub Edge kliknij ikonę instalacji (monitor ze strzałką) na końcu paska adresu albo menu ⋮ → „Przesyłaj, zapisuj i udostępniaj” → „Zainstaluj stronę jako aplikację”.',
    howFirefox: 'Firefox nie tworzy skrótów stron – przeciągnij kłódkę spod paska adresu na pulpit albo użyj Chrome lub Edge.',
    installed: 'Paker jest już zainstalowany na tym urządzeniu ✔',
    favLinkTitle: 'Link do Pakera', copy: 'Kopiuj', copied: 'Skopiowano link ✔', share: 'Udostępnij', close: 'Zamknij',
  },
  en: {
    tagline: 'ZIP, RAR, 7z archiver – in your browser', install: 'Install',
    updateReady: 'A new version of Paker is available.', updateNow: 'Reload',
    dropTitle: 'Drop an archive or files here', dropHint: 'Archives will be opened, other files packed',
    openArchive: 'Open archive', packFiles: 'Pack files',
    privacy: 'Everything happens on your device – files are never uploaded. After the first visit it also works offline.',
    back: 'Back', extractAll: 'Extract all', extractSel: 'Extract selected', convertZip: 'Save as ZIP',
    test: 'Test archive', filter: 'Search in archive…', colName: 'Name', colSize: 'Size', colDate: 'Modified',
    packTitle: 'New archive', addFiles: '+ Add files', addFolder: '+ Add folder', clear: 'Clear',
    archName: 'Archive name', format: 'Format', level: 'Compression', lvlFast: 'Fast', lvlNormal: 'Normal', lvlMax: 'Maximum',
    password: 'Password (optional)', encNames: 'Also encrypt file names', aesHint: 'AES-256 encryption',
    packGo: 'Pack and save', fullApps: 'Full Paker apps:', free: 'Free for everyone – including companies, schools and public offices.',
    engine: 'Engine: 7-Zip (Igor Pavlov, LGPL).', pwTitle: 'This archive is password-protected', cancel: 'Cancel', ok: 'OK',
    pwWrong: 'Wrong password. Please try again.', pwEnter: 'Enter the password to continue.',
    opening: 'Opening archive…', extracting: 'Extracting…', packing: 'Packing…', converting: 'Converting to ZIP…', testing: 'Testing archive…',
    loadingEngine: 'Starting engine…',
    files: n => `${n} file${n === 1 ? '' : 's'}`, folders: n => `${n} folder${n === 1 ? '' : 's'}`,
    notArchive: 'This is not a supported archive or the file is damaged.', error: 'An error occurred.',
    damaged: 'The archive is damaged or incomplete.',
    testOk: 'The archive is OK – all files are intact. ✔', testBad: 'The archive contains errors!',
    savedTo: (n, d) => `Extracted ${n} into folder “${d}”.`, downloaded: n => `Downloaded: ${n}`,
    tooMany: 'This browser cannot save a whole folder at once. Select fewer files or use “Save as ZIP”. Chrome or Edge on a computer works best.',
    manyDownloads: n => `The browser will download ${n} separate files (without folders). Continue?`,
    packEmpty: 'Add files or folders – you can also drop them here.', total: (n, s) => `${n} · ${s} total`,
    hintZip: 'Opens on any computer or phone.', hint7z: 'Strongest compression – great for archiving.',
    hintTar: 'No compression – common on Linux.', hintTgz: 'TAR + gzip – the Linux standard.',
    packed: (n, s) => `Done: ${n} (${s})`, bigWarn: 'Note: large files (over 1.5 GB in total) may exceed browser memory. For very large archives use the desktop Paker.',
    remove: 'Remove', download: 'Download', dropToAdd: 'Drop to add',
    leave: 'Paker is still working – close anyway?', comment: 'Archive comment',
    favBtn: 'Add shortcut', favTitle: 'Keep Paker always at hand',
    favInstallTitle: 'Desktop / home screen shortcut', favInstallDesc: 'Paker will open like a regular app – in its own window, even offline.',
    favInstallGo: 'Create shortcut', favBookmarkTitle: 'Add to favorites (bookmarks)',
    favBookmarkKeys: k => `Press ${k} – your browser will bookmark Paker.`,
    favBookmarkMobile: 'Open the browser menu and tap ☆ (star) or “Add bookmark”.',
    favBookmarkSafari: 'Tap “Share” (square with an arrow) → “Add Bookmark”.',
    favManualAndroid: 'Home screen icon (Android)', favManualIOS: 'Home Screen icon (iPhone, iPad)',
    favManualDesktop: 'Desktop shortcut', favManualMac: 'Dock icon (Mac)',
    howAndroid: 'In Chrome tap the ⋮ menu → “Add to Home screen” or “Install app”. In Samsung Internet: ☰ menu → “Add page to” → “Home screen”.',
    howIOS: 'In Safari tap “Share” (square with an arrow) → “Add to Home Screen” → “Add”.',
    howMacSafari: 'In Safari choose File → “Add to Dock”.',
    howDesktopChrome: 'In Chrome or Edge click the install icon (monitor with an arrow) at the end of the address bar, or ⋮ menu → “Cast, save and share” → “Install page as app”.',
    howFirefox: 'Firefox does not create site shortcuts – drag the padlock next to the address onto your desktop, or use Chrome or Edge.',
    installed: 'Paker is already installed on this device ✔',
    favLinkTitle: 'Link to Paker', copy: 'Copy', copied: 'Link copied ✔', share: 'Share', close: 'Close',
  },
};

/* pozostałe 12 języków: tablica wierszy z i18n.js; teksty z {n}, {d}, {s}, {k} zamieniane są na funkcje, a liczby mnogie wybiera Intl.PluralRules */
const PLURAL_KEYS = ['files', 'folders'], FN_KEYS = { savedTo: ['n', 'd'], downloaded: ['n'], manyDownloads: ['n'], total: ['n', 's'], packed: ['n', 's'], favBookmarkKeys: ['k'] };
ORDER.forEach((code, i) => {
  const o = {};
  for (const k in ROWS) {
    const v = ROWS[k][i];
    if (PLURAL_KEYS.includes(k)) {
      const forms = v.split('|'), pr = new Intl.PluralRules(code);
      o[k] = n => { const c = pr.select(n); const idx = forms.length === 1 ? 0 : forms.length === 2 ? (c === 'one' ? 0 : 1) : ({ one: 0, few: 1, many: 2, other: 3 }[c] ?? forms.length - 1); return (forms[idx] || forms[forms.length - 1]).replace('{n}', n); };
    } else if (FN_KEYS[k]) {
      const names = FN_KEYS[k];
      o[k] = (...a) => names.reduce((s, nm, j) => s.split('{' + nm + '}').join(a[j]), v);
    } else o[k] = v;
  }
  T[code] = o;
});
const LANGS = ['pl', 'en', ...ORDER];
function plural(n, one, few, many) {
  if (n === 1) return one;
  const d = n % 10, h = n % 100;
  return d >= 2 && d <= 4 && (h < 12 || h > 14) ? few : many;
}
const store = {
  get(k) { try { return localStorage.getItem(k); } catch { return null; } },
  set(k, v) { try { localStorage.setItem(k, v); } catch {} },
};
const sysLang = () => { const c = (navigator.language || 'en').slice(0, 2).toLowerCase(); return LANGS.includes(c) ? c : 'en'; };
let lang = store.get('paker.lang');
if (!LANGS.includes(lang)) lang = sysLang();
const t = (k, ...a) => { const v = T[lang][k] ?? T.en[k] ?? T.pl[k] ?? k; return typeof v === 'function' ? v(...a) : v; };

function applyLang() {
  document.documentElement.lang = lang;
  document.querySelectorAll('[data-i18n]').forEach(el => { el.textContent = t(el.dataset.i18n); });
  document.querySelectorAll('[data-i18n-ph]').forEach(el => { el.placeholder = t(el.dataset.i18nPh); });
  document.querySelectorAll('.lang button[data-lang]').forEach(b => b.setAttribute('aria-pressed', String(b.dataset.lang === lang)));
  updateFmtHint();
  if (!$('#archive').hidden && arc) renderEntries();
  if (!$('#pack').hidden) renderPack();
}

/* ---------- Pomocnicze ---------- */
const $ = s => document.querySelector(s);
const esc = s => s.replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
function fmtSize(b) {
  if (b < 1024) return b + ' B';
  const u = ['KB', 'MB', 'GB', 'TB']; let i = -1;
  do { b /= 1024; i++; } while (b >= 1024 && i < u.length - 1);
  return b.toLocaleString(lang, { maximumFractionDigits: b < 10 ? 1 : 0 }) + ' ' + u[i];
}
const ARCHIVE_RE = /\.(zip|zipx|7z|rar|tar|gz|tgz|bz2|tbz2?|xz|txz|zst|tzst|lz|lzma|z|taz|iso|cab|arj|lzh|lha|wim|cpio|rpm|deb|jar|apk|xpi|epub|dmg|vhd|vhdx|img|001|chm|msi|squashfs)$/i;
const isArchive = name => ARCHIVE_RE.test(name);
const baseName = name => name.replace(/\.(tar\.(gz|bz2|xz|zst)|[^.]+)$/i, '') || name;
const fileIco = (name, dir) => dir ? '📁' : isArchive(name) ? '🗜️' : /\.(jpe?g|png|gif|webp|bmp|heic|svg)$/i.test(name) ? '🖼️'
  : /\.(mp3|wav|flac|ogg|m4a)$/i.test(name) ? '🎵' : /\.(mp4|mkv|avi|mov|webm)$/i.test(name) ? '🎞️'
  : /\.(pdf)$/i.test(name) ? '📕' : /\.(docx?|odt|rtf|txt|md)$/i.test(name) ? '📄' : /\.(xlsx?|ods|csv)$/i.test(name) ? '📊' : '📄';

let busyCount = 0;
function busy(msg) {
  busyCount++; $('#busyMsg').textContent = msg; $('#busy').hidden = false;
  return () => { if (--busyCount <= 0) { busyCount = 0; $('#busy').hidden = true; } };
}
let toastTimer;
function toast(msg, err = false, ms = 4500) {
  const el = $('#toast'); el.textContent = msg; el.className = 'toast' + (err ? ' err' : ''); el.hidden = false;
  clearTimeout(toastTimer); toastTimer = setTimeout(() => el.hidden = true, ms);
}
addEventListener('beforeunload', e => { if (busyCount > 0) { e.preventDefault(); e.returnValue = t('leave'); } });

/* ---------- Silnik w wątku roboczym ---------- */
let worker, seq = 0; const pending = new Map();
function getWorker() {
  if (worker) return worker;
  worker = new Worker(new URL('./worker.js', import.meta.url), { type: 'module' });
  worker.onmessage = ({ data }) => {
    const p = pending.get(data.id); if (!p) return; pending.delete(data.id);
    data.ok ? p.resolve(data.res) : p.reject(Object.assign(new Error(data.kind), { kind: data.kind, detail: data.detail }));
  };
  worker.onerror = e => {
    for (const p of pending.values()) p.reject(Object.assign(new Error('error'), { kind: 'error', detail: e.message }));
    pending.clear(); worker = null;
  };
  return worker;
}
function call(op, args) {
  return new Promise((resolve, reject) => { const id = ++seq; pending.set(id, { resolve, reject }); getWorker().postMessage({ id, op, args }); });
}
function showError(e) {
  console.error(e);
  const map = { notarchive: 'notArchive', error: 'damaged' };
  toast(t(map[e.kind] || 'error') + (e.detail && e.kind !== 'notarchive' ? '\n' + e.detail : ''), true, 7000);
}

/* ---------- Okno hasła ---------- */
function askPassword(wrong) {
  return new Promise(res => {
    const d = $('#pwDialog');
    $('#pwMsg').textContent = wrong ? t('pwWrong') : t('pwEnter');
    $('#pwInput').value = '';
    d.onclose = () => res(d.returnValue === 'ok' && $('#pwInput').value ? $('#pwInput').value : null);
    d.showModal(); $('#pwInput').focus();
  });
}
// Uruchamia operację, w razie potrzeby pytając o hasło
async function withPassword(fn, needsUpFront = false) {
  let wrong = false;
  if (needsUpFront && !arc.password) {
    const p = await askPassword(false); if (p == null) return null; arc.password = p;
  }
  for (;;) {
    try { return await fn(arc ? arc.password : undefined); }
    catch (e) {
      if (e.kind !== 'password') throw e;
      const p = await askPassword(wrong || !!arc.password); if (p == null) return null;
      arc.password = p; wrong = true;
    }
  }
}

/* ---------- Widoki ---------- */
function show(view, push = true) {
  for (const v of ['home', 'archive', 'pack']) $('#' + v).hidden = v !== view;
  if (push && view !== 'home') history.pushState({ view }, '');
  scrollTo(0, 0);
}
addEventListener('popstate', () => { if (!(window.PakerKlawiatura && window.PakerKlawiatura.busy)) show('home', false); });
document.querySelectorAll('[data-back]').forEach(b => b.onclick = () => history.state?.view ? history.back() : show('home', false));

/* ---------- Otwieranie archiwum ---------- */
let arc = null; // { file, info, password, rows, selected:Set }

async function openArchive(file) {
  arc = { file, password: null, selected: new Set() };
  const done = busy(t('opening'));
  try {
    let wrong = false;
    for (;;) {
      try { arc.info = await call('open', { file, password: arc.password }); break; }
      catch (e) {
        if (e.kind !== 'password') throw e;
        done(); const p = await askPassword(wrong); if (p == null) { arc = null; return; }
        busy(t('opening')); arc.password = p; wrong = true;
      }
    }
    buildRows();
    $('#arcName').textContent = file.name;
    $('#filterInput').value = '';
    $('#convertBtn').hidden = /^zip$/i.test(arc.info.type);
    $('#arcComment').hidden = !arc.info.comment;
    $('#arcComment').textContent = arc.info.comment ? '📝 ' + arc.info.comment : '';
    renderEntries();
    show('archive');
  } catch (e) { showError(e); arc = null; }
  finally { done(); }
}

function buildRows() {
  const map = new Map();
  for (const e of arc.info.entries) {
    const p = e.path.replace(/\/+$/, '');
    if (!p) continue;
    map.set(p, { ...e, path: p });
    // brakujące foldery nadrzędne (częste w ZIP)
    const parts = p.split('/');
    for (let i = 1; i < parts.length; i++) {
      const d = parts.slice(0, i).join('/');
      if (!map.has(d)) map.set(d, { path: d, dir: true, size: 0, modified: '' });
    }
  }
  // rozmiary folderów
  for (const r of map.values()) if (!r.dir) {
    const parts = r.path.split('/');
    for (let i = 1; i < parts.length; i++) { const d = map.get(parts.slice(0, i).join('/')); if (d) d.total = (d.total || 0) + r.size; }
  }
  const coll = new Intl.Collator(lang, { numeric: true, sensitivity: 'base' });
  arc.rows = [...map.values()].sort((a, b) => {
    const A = a.path.split('/'), B = b.path.split('/');
    for (let i = 0; i < Math.min(A.length, B.length); i++) {
      if (A[i] === B[i]) continue;
      const aDir = i < A.length - 1 || a.dir, bDir = i < B.length - 1 || b.dir;
      if (aDir !== bDir) return aDir ? -1 : 1;
      return coll.compare(A[i], B[i]);
    }
    return A.length - B.length;
  });
}

function renderEntries() {
  const q = $('#filterInput').value.trim().toLowerCase();
  const files = arc.rows.filter(r => !r.dir), dirs = arc.rows.length - files.length;
  const total = files.reduce((s, r) => s + r.size, 0);
  const packed = arc.file.size;
  $('#arcInfo').textContent = `${(arc.info.type || '').toUpperCase()} · ${t('files', files.length)}${dirs ? ', ' + t('folders', dirs) : ''} · ${fmtSize(total)} → ${fmtSize(packed)}`
    + (arc.info.entries.some(e => e.encrypted) ? ' · 🔒' : '');
  const rows = q ? arc.rows.filter(r => r.path.toLowerCase().includes(q)) : arc.rows;
  const MAX = 3000;
  const html = rows.slice(0, MAX).map(r => {
    const depth = q ? 0 : r.path.split('/').length - 1;
    const name = q ? r.path : r.path.split('/').pop();
    const date = (r.modified || '').replace(/(\d\d:\d\d):\d\d.*$/, '$1');
    return `<tr data-p="${esc(r.path)}">
      <td class="c-chk"><input type="checkbox" ${arc.selected.has(r.path) ? 'checked' : ''} aria-label="${esc(name)}"></td>
      <td><div class="name" style="padding-left:${depth * 18}px"><span class="ico">${fileIco(name, r.dir)}</span><span>${esc(name)}</span>${r.encrypted ? '<span class="lock">🔒</span>' : ''}</div></td>
      <td class="c-num">${r.dir ? (r.total ? fmtSize(r.total) : '') : fmtSize(r.size)}</td>
      <td class="c-date muted">${esc(date)}</td>
      <td class="c-act">${r.dir ? '' : `<button class="ghost icon-btn" data-dl title="${t('download')}" aria-label="${t('download')}">⬇</button>`}</td></tr>`;
  }).join('');
  $('#entries').innerHTML = html || `<tr><td colspan="5" class="empty">—</td></tr>`;
  updateSel();
}
$('#filterInput').addEventListener('input', () => renderEntries());
$('#entries').addEventListener('change', e => {
  const tr = e.target.closest('tr'); if (!tr) return;
  const p = tr.dataset.p; e.target.checked ? arc.selected.add(p) : arc.selected.delete(p); updateSel();
});
$('#entries').addEventListener('click', e => {
  const tr = e.target.closest('tr'); if (!tr) return;
  if (e.target.closest('[data-dl]')) return extractSelected([tr.dataset.p]);
});
$('#entries').addEventListener('dblclick', e => {
  const tr = e.target.closest('tr'); if (!tr || e.target.closest('input,button')) return;
  const r = arc.rows.find(r => r.path === tr.dataset.p); if (r && !r.dir) extractSelected([r.path]);
});
$('#checkAll').addEventListener('change', e => {
  document.querySelectorAll('#entries tr[data-p]').forEach(tr => {
    tr.querySelector('input').checked = e.target.checked;
    e.target.checked ? arc.selected.add(tr.dataset.p) : arc.selected.delete(tr.dataset.p);
  });
  updateSel();
});
function updateSel() { $('#extractSelBtn').disabled = !arc || arc.selected.size === 0; }

/* ---------- Zapisywanie ---------- */
function downloadBlob(blob, name) {
  const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = name;
  document.body.appendChild(a); a.click(); a.remove();
  setTimeout(() => URL.revokeObjectURL(a.href), 60_000);
}
async function saveFile(data, name, mime = 'application/octet-stream') {
  const blob = new Blob([data], { type: mime });
  if (window.showSaveFilePicker) {
    try {
      const ext = name.match(/\.[^.]+$/)?.[0];
      const h = await showSaveFilePicker({ suggestedName: name, ...(ext ? { types: [{ description: name, accept: { [mime]: [ext] } }] } : {}) });
      const w = await h.createWritable(); await w.write(blob); await w.close();
      return h.name;
    } catch (e) { if (e.name === 'AbortError') return null; }
  }
  downloadBlob(blob, name); return name;
}
async function writeTree(root, res) {
  for (const d of res.dirs) await getDir(root, d);
  for (const f of res.files) {
    const parts = f.path.split('/'), fname = parts.pop();
    const dir = parts.length ? await getDir(root, parts.join('/')) : root;
    const h = await dir.getFileHandle(fname, { create: true });
    const w = await h.createWritable(); await w.write(f.data); await w.close();
  }
}
async function getDir(root, path) {
  let d = root; for (const p of path.split('/').filter(Boolean)) d = await d.getDirectoryHandle(p, { create: true }); return d;
}

/* ---------- Rozpakowywanie ---------- */
const needsPw = paths => arc.info.entries.some(e => e.encrypted && (!paths || paths.some(p => e.path === p || e.path.startsWith(p + '/'))));

async function extractSelected(paths) {
  const single = paths && paths.length === 1 && arc.rows.find(r => r.path === paths[0] && !r.dir);
  // Folder docelowy wybieramy PRZED rozpakowaniem (wymóg przeglądarki – gest użytkownika)
  let root = null;
  if (!single && window.showDirectoryPicker) {
    try { root = await showDirectoryPicker({ id: 'paker-extract', mode: 'readwrite', startIn: 'downloads' }); }
    catch (e) { if (e.name === 'AbortError') return; }
  }
  let res;
  const done = busy(t('extracting'));
  try { res = await withPassword(pw => call('extract', { paths, password: pw }), needsPw(paths)); }
  catch (e) { done(); return showError(e); }
  done();
  if (!res) return;

  if (single || res.files.length === 1 && !root) {
    const f = res.files[0]; const name = f.path.split('/').pop();
    if (await saveFile(f.data, name)) toast(t('downloaded', name));
    return;
  }
  if (root) {
    // "Inteligentne rozpakowanie" jak w Bandizip: jeśli w archiwum jest jeden folder główny, nie tworzymy drugiego
    const tops = new Set([...res.files.map(f => f.path.split('/')[0]), ...res.dirs.map(d => d.split('/')[0])]);
    const oneFolder = tops.size === 1 && res.dirs.includes([...tops][0]);
    let target = root, label = root.name;
    if (!oneFolder) { const n = baseName(arc.file.name); target = await root.getDirectoryHandle(n, { create: true }); label = root.name + '/' + n; }
    else label = root.name + '/' + [...tops][0];
    const d2 = busy(t('extracting'));
    try { await writeTree(target, res); toast(t('savedTo', t('files', res.files.length), label)); }
    catch (e) { showError(e); }
    finally { d2(); }
    return;
  }
  // Przeglądarki bez zapisu folderów (Firefox, Safari, telefony)
  if (res.files.length > 25) return toast(t('tooMany'), true, 9000);
  if (!confirm(t('manyDownloads', res.files.length))) return;
  for (const f of res.files) { downloadBlob(new Blob([f.data]), f.path.split('/').pop()); await new Promise(r => setTimeout(r, 350)); }
}
$('#extractAllBtn').onclick = () => extractSelected(null);
$('#extractSelBtn').onclick = () => extractSelected([...arc.selected]);
$('#convertBtn').onclick = async () => {
  const done = busy(t('converting'));
  try {
    const res = await withPassword(pw => call('convert', { password: pw }), needsPw(null));
    done(); if (res) { const n = baseName(arc.file.name) + '.zip'; if (await saveFile(res.data, n, 'application/zip')) toast(t('downloaded', n)); }
  } catch (e) { done(); showError(e); }
};
$('#testBtn').onclick = async () => {
  const done = busy(t('testing'));
  try { const r = await withPassword(pw => call('test', { password: pw }), needsPw(null)); done(); if (r) toast(r.ok ? t('testOk') : t('testBad'), !r.ok); }
  catch (e) { done(); toast(t('testBad') + (e.detail ? '\n' + e.detail : ''), true, 8000); }
};

/* ---------- Pakowanie ---------- */
let packFiles = []; // { path, file }
function addPackFiles(list) {
  const seen = new Set(packFiles.map(f => f.path));
  for (const f of list) if (!seen.has(f.path)) { packFiles.push(f); seen.add(f.path); }
  if (!$('#packName').value && packFiles.length) {
    const tops = [...new Set(packFiles.map(f => f.path.split('/')[0]))];
    $('#packName').value = tops.length === 1 ? baseName(tops[0]) : (lang === 'pl' ? 'Archiwum' : 'Archive');
  }
  renderPack();
}
function renderPack() {
  const total = packFiles.reduce((s, f) => s + f.file.size, 0);
  $('#packInfo').textContent = packFiles.length ? t('total', t('files', packFiles.length), fmtSize(total)) : '';
  // grupujemy po elemencie głównym (plik albo folder)
  const groups = new Map();
  for (const f of packFiles) {
    const top = f.path.split('/')[0]; const g = groups.get(top) || { n: 0, size: 0, dir: f.path.includes('/') };
    g.n++; g.size += f.file.size; groups.set(top, g);
  }
  $('#packList').innerHTML = [...groups].map(([top, g]) => `<tr data-top="${esc(top)}">
    <td><div class="name"><span class="ico">${fileIco(top, g.dir)}</span><span>${esc(top)}</span>${g.dir ? ` <small class="muted">(${t('files', g.n)})</small>` : ''}</div></td>
    <td class="c-num">${fmtSize(g.size)}</td>
    <td class="c-act"><button class="ghost icon-btn" data-rm title="${t('remove')}" aria-label="${t('remove')}">✕</button></td></tr>`).join('')
    || `<tr><td class="empty">${t('packEmpty')}</td></tr>`;
  $('#packBtn').disabled = !packFiles.length;
  if (total > 1.5 * 1024 ** 3) toast(t('bigWarn'), true, 8000);
}
$('#packList').addEventListener('click', e => {
  if (!e.target.closest('[data-rm]')) return;
  const top = e.target.closest('tr').dataset.top;
  packFiles = packFiles.filter(f => f.path.split('/')[0] !== top); renderPack();
});
$('#clearBtn').onclick = () => { packFiles = []; $('#packName').value = ''; renderPack(); };
$('#addFiles').onchange = e => { addPackFiles([...e.target.files].map(f => ({ path: f.name, file: f }))); e.target.value = ''; };
$('#addFolder').onchange = e => { addPackFiles([...e.target.files].map(f => ({ path: f.webkitRelativePath || f.name, file: f }))); e.target.value = ''; };
if (!('webkitdirectory' in document.createElement('input'))) $('#addFolderLbl').hidden = true;

function updateFmtHint() {
  const fmt = document.querySelector('input[name=fmt]:checked').value;
  $('#fmtHint').textContent = t({ zip: 'hintZip', '7z': 'hint7z', tar: 'hintTar', tgz: 'hintTgz' }[fmt]);
  $('#pwField').classList.toggle('disabled', fmt === 'tar' || fmt === 'tgz');
  $('#levelField').classList.toggle('disabled', fmt === 'tar');
  $('#encNamesLbl').hidden = fmt !== '7z';
}
document.querySelectorAll('input[name=fmt]').forEach(r => r.onchange = updateFmtHint);

$('#packForm').onsubmit = async e => {
  e.preventDefault();
  if (!packFiles.length) return;
  const format = document.querySelector('input[name=fmt]:checked').value;
  const level = +document.querySelector('input[name=lvl]:checked').value;
  const password = (format === 'zip' || format === '7z') ? $('#packPw').value : '';
  const ext = { zip: '.zip', '7z': '.7z', tar: '.tar', tgz: '.tar.gz' }[format];
  const name = ($('#packName').value.trim() || 'Archiwum').replace(/[\\/:*?"<>|]/g, '_') + ext;
  const done = busy(t('packing'));
  try {
    const res = await call('pack', { files: packFiles, format, level, password, encryptNames: $('#encNames').checked });
    done();
    const saved = await saveFile(res.data, name, format === 'zip' ? 'application/zip' : 'application/octet-stream');
    if (saved) toast(t('packed', saved, fmtSize(res.data.byteLength)));
  } catch (err) { done(); showError(err); }
};

function startPack(list) {
  packFiles = []; $('#packName').value = ''; $('#packPw').value = '';
  addPackFiles(list); updateFmtHint(); show('pack');
}

/* ---------- Upuszczanie plików i folderów ---------- */
async function readDropped(dt) {
  const items = [...(dt.items || [])].filter(i => i.kind === 'file');
  const entries = items.map(i => i.webkitGetAsEntry?.()).filter(Boolean);
  if (!entries.length) return [...dt.files].map(f => ({ path: f.name, file: f }));
  const out = [];
  async function walk(entry, prefix) {
    if (entry.isFile) {
      const file = await new Promise((res, rej) => entry.file(res, rej));
      out.push({ path: prefix + file.name, file });
    } else if (entry.isDirectory) {
      const reader = entry.createReader();
      for (;;) {
        const batch = await new Promise((res, rej) => reader.readEntries(res, rej));
        if (!batch.length) break;
        for (const e of batch) await walk(e, prefix + entry.name + '/');
      }
    }
  }
  for (const e of entries) await walk(e, '');
  return out;
}
// Podświetlenie strefy upuszczania (samą obsługę robi handler dokumentu)
function setupDrop(target) {
  let depth = 0;
  target.addEventListener('dragenter', () => { depth++; target.classList.add('over'); });
  target.addEventListener('dragleave', () => { if (--depth <= 0) { depth = 0; target.classList.remove('over'); } });
  target.addEventListener('drop', () => { depth = 0; target.classList.remove('over'); });
}
function handleIncoming(list) {
  if (!list.length) return;
  if (list.length === 1 && !list[0].path.includes('/') && isArchive(list[0].file.name)) openArchive(list[0].file);
  else startPack(list);
}
// Upuszczanie gdziekolwiek na stronie
document.addEventListener('dragover', e => e.preventDefault());
document.addEventListener('drop', async e => {
  e.preventDefault();
  const list = await readDropped(e.dataTransfer);
  if (!$('#pack').hidden) addPackFiles(list); else handleIncoming(list);
});
setupDrop($('#drop'));

$('#openInput').onchange = e => { const f = e.target.files[0]; e.target.value = ''; if (f) openArchive(f); };
$('#packInput').onchange = e => { const l = [...e.target.files].map(f => ({ path: f.name, file: f })); e.target.value = ''; if (l.length) startPack(l); };

/* ---------- PWA: otwieranie plików z systemu ("Otwórz za pomocą → Paker") ---------- */
if ('launchQueue' in window) {
  launchQueue.setConsumer(async params => {
    if (!params.files?.length) return;
    const files = await Promise.all(params.files.map(h => h.getFile()));
    handleIncoming(files.map(f => ({ path: f.name, file: f })));
  });
}

/* ---------- PWA: instalacja i aktualizacje ---------- */
let installEvt = null;
const ua = navigator.userAgent;
const isIOS = /iPad|iPhone|iPod/.test(ua) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
const isAndroid = /Android/i.test(ua);
const isMac = !isIOS && /Macintosh/.test(ua);
const isFirefox = /Firefox|FxiOS/.test(ua);
const isSafari = /^((?!chrome|android|crios|fxios|edg).)*safari/i.test(ua);
const isStandalone = () => matchMedia('(display-mode: standalone)').matches || navigator.standalone === true;

function renderFav() {
  $('#favInstall').hidden = !installEvt;
  const key = `<kbd>${isMac ? '⌘' : 'Ctrl'}</kbd> + <kbd>D</kbd>`;
  $('#favBookmarkHow').innerHTML = isIOS ? t('favBookmarkSafari') : isAndroid ? t('favBookmarkMobile') : t('favBookmarkKeys', key);
  let title, how;
  if (isStandalone()) { title = t('favManualDesktop'); how = t('installed'); }
  else if (isIOS) { title = t('favManualIOS'); how = t('howIOS'); }
  else if (isAndroid) { title = t('favManualAndroid'); how = t('howAndroid'); }
  else if (isMac && isSafari) { title = t('favManualMac'); how = t('howMacSafari'); }
  else if (isFirefox) { title = t('favManualDesktop'); how = t('howFirefox'); }
  else { title = t('favManualDesktop'); how = t('howDesktopChrome'); }
  // gdy działa przycisk „Utwórz skrót”, ręczna instrukcja jest zbędna
  $('#favManual').hidden = !!installEvt && !isStandalone();
  $('#favManualTitle').textContent = title;
  $('#favManualHow').textContent = how;
  $('#favUrl').value = location.origin + location.pathname.replace(/index\.html$/, '');
  $('#favShare').hidden = !navigator.share;
}
addEventListener('beforeinstallprompt', e => { e.preventDefault(); installEvt = e; if ($('#favDialog').open) renderFav(); });
$('#favBtn').onclick = () => { renderFav(); $('#favDialog').showModal(); };
$('#favInstallBtn').onclick = async () => {
  if (!installEvt) return;
  installEvt.prompt();
  const { outcome } = await installEvt.userChoice;
  installEvt = null;
  if (outcome === 'accepted') $('#favDialog').close();
  renderFav();
};
$('#favCopy').onclick = async () => {
  const inp = $('#favUrl');
  try { await navigator.clipboard.writeText(inp.value); } catch { inp.select(); document.execCommand('copy'); }
  toast(t('copied'));
};
$('#favShare').onclick = () => navigator.share({ title: document.title, url: $('#favUrl').value }).catch(() => {});
addEventListener('appinstalled', () => { installEvt = null; toast(t('installed')); });

if ('serviceWorker' in navigator && location.protocol !== 'file:') {
  navigator.serviceWorker.register('sw.js').then(reg => {
    const offer = w => { $('#updateBar').hidden = false; $('#updateBtn').onclick = () => w.postMessage('skipWaiting'); };
    if (reg.waiting && navigator.serviceWorker.controller) offer(reg.waiting);
    reg.addEventListener('updatefound', () => {
      const w = reg.installing;
      w?.addEventListener('statechange', () => { if (w.state === 'installed' && navigator.serviceWorker.controller) offer(w); });
    });
    setInterval(() => reg.update().catch(() => {}), 60 * 60 * 1000);
  }).catch(() => {});
  let reloaded = false;
  navigator.serviceWorker.addEventListener('controllerchange', () => { if (!reloaded) { reloaded = true; location.reload(); } });
}

/* ---------- Start ---------- */
document.querySelectorAll('.lang button[data-lang]').forEach(b => { b.onclick = () => { lang = b.dataset.lang; store.set('paker.lang', lang); applyLang(); }; });
$('#ver').textContent = 'Paker Web ' + VERSION;
applyLang();
renderPack();
// rozgrzej silnik w tle, żeby pierwsze otwarcie było szybkie
setTimeout(() => call('init').catch(() => {}), 800);
window.__paker = { call, openArchive, startPack }; // do testów

// Animacja logo po najechaniu (jak na stronie jkusa87-art.github.io i w programie)
{
  const logo = document.querySelector('img.logo[data-anim]');
  if (logo) {
    const still = logo.getAttribute('src'), anim = logo.dataset.anim;
    new Image().src = anim;
    const host = logo.closest('.top') || logo;
    const on = () => { logo.src = anim + '?t=' + Date.now(); };
    const off = () => { logo.src = still; };
    host.addEventListener('mouseenter', on); host.addEventListener('mouseleave', off);
    logo.addEventListener('touchstart', on, { passive: true });
  }
}
