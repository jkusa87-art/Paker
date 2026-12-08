// Paker Web – silnik archiwów (7-Zip 24.09 skompilowany do WebAssembly).
// Działa w osobnym wątku (Web Worker), żeby interfejs się nie zawieszał.
// Pliki nigdy nie opuszczają urządzenia – wszystko dzieje się w pamięci przeglądarki.
import SevenZip from './lib/7zz.es6.js';

let sz = null;          // instancja 7-Zip
let FS = null;
let out = [];           // zebrane linie wyjścia 7-Zip
let current = null;     // { path, name } – aktualnie otwarte archiwum w wirtualnym FS

const NOPASS = '__paker_bez_hasla__'; // zapobiega pytaniu o hasło na stdin

async function engine() {
  if (sz) return sz;
  sz = await SevenZip({
    print: s => out.push(s),
    printErr: s => out.push(s),
    stdin: () => null,
    locateFile: f => new URL('./lib/' + f, import.meta.url).href,
  });
  FS = sz.FS;
  for (const d of ['/arc', '/in', '/out', '/tmp2', '/pack']) try { FS.mkdir(d); } catch {}
  return sz;
}

function run(args) {
  out = [];
  try { sz.callMain([...args, '-bso1', '-bse1', '-bsp0', '-sccUTF-8', '-scsUTF-8']); }
  catch (e) { if (!(e && typeof e.status === 'number')) throw e; }
  return out.join('\n');
}

function classify(text) {
  if (/Cannot open encrypted archive|Wrong password|Can not open encrypted/i.test(text)) return 'password';
  if (/Can ?not open the file as archive|Is not archive|Unexpected end of archive/i.test(text)) return 'notarchive';
  if (/ERROR:|Data Error|CRC Failed|Headers Error/i.test(text)) return 'error';
  return null;
}

function fail(kind, text) {
  const err = new Error(kind);
  err.kind = kind;
  err.detail = (text || '').split('\n').filter(l => /ERROR|Error|error/.test(l)).slice(0, 5).join('\n');
  throw err;
}

function rmrf(path) {
  let st;
  try { st = FS.stat(path); } catch { return; }
  if (FS.isDir(st.mode)) {
    for (const n of FS.readdir(path)) if (n !== '.' && n !== '..') rmrf(path + '/' + n);
    try { FS.rmdir(path); } catch {}
  } else FS.unlink(path);
}

function clearDir(dir) {
  try { FS.unmount(dir); } catch {}
  rmrf(dir);
  FS.mkdir(dir);
}

function walk(dir, prefix = '', acc = []) {
  for (const n of FS.readdir(dir)) {
    if (n === '.' || n === '..') continue;
    const p = dir + '/' + n;
    const st = FS.stat(p);
    const rel = prefix ? prefix + '/' + n : n;
    if (FS.isDir(st.mode)) { acc.push({ path: rel, dir: true }); walk(p, rel, acc); }
    else acc.push({ path: rel, dir: false, fsPath: p, mtime: st.mtime instanceof Date ? st.mtime.getTime() : +st.mtime });
  }
  return acc;
}

// Parsowanie wyniku "7zz l -slt"
function parseList(text) {
  const lines = text.split('\n');
  const sep = lines.findIndex(l => /^-{8,}\s*$/.test(l));
  const head = {}, entries = [];
  const parseBlock = (arr, target) => { for (const l of arr) { const m = l.match(/^(.+?) = (.*)$/); if (m) target[m[1]] = m[2]; } };
  parseBlock(sep >= 0 ? lines.slice(0, sep) : [], head);
  let cur = null;
  for (const l of lines.slice(sep + 1)) {
    const m = l.match(/^(.+?) = (.*)$/);
    if (!m) { if (cur && cur.Path !== undefined) { entries.push(cur); } cur = null; continue; }
    (cur ||= {})[m[1]] = m[2];
  }
  if (cur && cur.Path !== undefined) entries.push(cur);
  return {
    type: head.Type || '',
    comment: head.Comment || '',
    entries: entries.map(e => ({
      path: e.Path.replace(/\\/g, '/'),
      dir: e.Folder === '+' || /^D/.test(e.Attributes || ''),
      size: +e.Size || 0,
      packed: +e['Packed Size'] || 0,
      modified: e.Modified || '',
      encrypted: e.Encrypted === '+',
    })),
  };
}

function pw(p) { return '-p' + (p || NOPASS); }

async function open({ file, password }) {
  await engine();
  clearDir('/arc'); clearDir('/tmp2');
  FS.mount(sz.WORKERFS, { files: [file] }, '/arc');
  let path = '/arc/' + file.name;
  let text = run(['l', '-slt', pw(password), path]);
  let k = classify(text); if (k) fail(k, text);
  let info = parseList(text);

  // .tar.gz / .tgz / .tar.xz itp. – rozpakuj warstwę kompresji i pokaż wnętrze TAR
  if (/^(gzip|bzip2|xz|zstd|lzma|z)$/i.test(info.type) && info.entries.length === 1 && /\.tar$/i.test(info.entries[0].path)) {
    text = run(['e', path, '-o/tmp2', '-y']);
    k = classify(text); if (k) fail(k, text);
    path = '/tmp2/' + FS.readdir('/tmp2').find(n => n !== '.' && n !== '..');
    text = run(['l', '-slt', pw(password), path]);
    k = classify(text); if (k) fail(k, text);
    const inner = parseList(text);
    inner.type = info.type + '+tar';
    info = inner;
  }
  current = { path, name: file.name };
  return info;
}

function collectOut() {
  const files = walk('/out').filter(f => !f.dir);
  const result = [], transfer = [];
  for (const f of files) {
    const data = FS.readFile(f.fsPath);
    FS.unlink(f.fsPath);
    result.push({ path: f.path, data, mtime: f.mtime });
    transfer.push(data.buffer);
  }
  const dirs = walk('/out').filter(f => f.dir).map(f => f.path);
  clearDir('/out');
  return { files: result, dirs, transfer };
}

async function extract({ paths, password }) {
  if (!current) fail('error', 'Brak otwartego archiwum');
  clearDir('/out');
  const args = ['x', current.path, '-o/out', '-y', pw(password)];
  if (paths && paths.length) args.push(...paths);
  const text = run(args);
  const k = classify(text);
  if (k) { clearDir('/out'); fail(k, text); }
  return collectOut();
}

function mountInput(files) {
  clearDir('/in');
  FS.mount(sz.WORKERFS, { blobs: files.map(f => ({ name: f.path, data: f.file })) }, '/in');
  for (const f of files) {
    try { FS.lookupPath('/in/' + f.path).node.mtime = f.file.lastModified || Date.now(); } catch {}
  }
  return [...new Set(files.map(f => f.path.split('/')[0]))];
}

const EXT = { zip: 'zip', '7z': '7z', tar: 'tar', tgz: 'tar.gz' };

async function pack({ files, format, level, password, encryptNames }) {
  await engine();
  const tops = mountInput(files);
  clearDir('/pack');
  FS.chdir('/in');
  const outPath = '/pack/archiwum.' + EXT[format];
  let text;
  const lvl = '-mx=' + (level ?? 5);
  if (format === 'zip') {
    const a = ['a', '-tzip', outPath, ...tops, lvl, '-mcu=on'];
    if (password) a.push('-p' + password, '-mem=AES256');
    text = run(a);
  } else if (format === '7z') {
    const a = ['a', '-t7z', outPath, ...tops, lvl];
    if (password) { a.push('-p' + password); if (encryptNames) a.push('-mhe=on'); }
    text = run(a);
  } else if (format === 'tar') {
    text = run(['a', '-ttar', outPath, ...tops]);
  } else if (format === 'tgz') {
    text = run(['a', '-ttar', '/pack/archiwum.tar', ...tops]);
    if (!classify(text)) {
      text = run(['a', '-tgzip', outPath, '/pack/archiwum.tar', lvl]);
      try { FS.unlink('/pack/archiwum.tar'); } catch {}
    }
  } else fail('error', 'Nieznany format');
  FS.chdir('/');
  clearDir('/in');
  const k = classify(text);
  if (k) { clearDir('/pack'); fail(k, text); }
  const data = FS.readFile(outPath);
  clearDir('/pack');
  return { data, transfer: [data.buffer] };
}

// Konwersja otwartego archiwum (np. RAR/7z) do ZIP – przydatne na telefonie
async function convert({ password, level }) {
  if (!current) fail('error', 'Brak otwartego archiwum');
  clearDir('/out'); clearDir('/pack');
  let text = run(['x', current.path, '-o/out', '-y', pw(password)]);
  let k = classify(text); if (k) { clearDir('/out'); fail(k, text); }
  FS.chdir('/out');
  const tops = FS.readdir('/out').filter(n => n !== '.' && n !== '..');
  text = run(['a', '-tzip', '/pack/konwersja.zip', ...tops, '-mx=' + (level ?? 5), '-mcu=on']);
  FS.chdir('/');
  clearDir('/out');
  k = classify(text); if (k) { clearDir('/pack'); fail(k, text); }
  const data = FS.readFile('/pack/konwersja.zip');
  clearDir('/pack');
  return { data, transfer: [data.buffer] };
}

// Test integralności archiwum
async function test({ password }) {
  if (!current) fail('error', 'Brak otwartego archiwum');
  const text = run(['t', current.path, pw(password)]);
  const k = classify(text); if (k) fail(k, text);
  return { ok: /Everything is Ok/i.test(text) };
}

const ops = { open, extract, pack, convert, test, init: async () => { await engine(); return { ok: true }; } };

self.onmessage = async ({ data: { id, op, args } }) => {
  try {
    const res = await ops[op](args || {});
    const transfer = res.transfer || [];
    delete res.transfer;
    self.postMessage({ id, ok: true, res }, transfer);
  } catch (e) {
    // Po poważnym błędzie (np. brak pamięci) uruchom silnik od nowa
    if (!e.kind) { sz = null; FS = null; current = null; }
    self.postMessage({ id, ok: false, kind: e.kind || 'error', detail: e.detail || String(e && e.message || e) });
  }
};
