#!/usr/bin/env python3
"""Czytelniejsza ikona Pakera (wariant C) we wszystkich plikach repozytorium.

Co robi z pudełkiem:
  1. łata dziury po wycinaniu tła (lewy bok, dół przedniej ściany),
  2. przyciemnia zamek i pasek do ciemnego brązu (kontrast jasności),
  3. dodaje światło z góry: góra jaśniejsza, dół i lewa strona w cieniu.

Źródła (nie są nadpisywane): art/zrodla/paker-512.png i art/zrodla/lift_0X.png.
Przy pierwszym uruchomieniu skrypt kopiuje tam obecne pliki, więc można go
puszczać wiele razy bez kumulowania efektu.

Użycie (z katalogu repozytorium):  python3 art/narzedzia/ikona_czytelnosc.py
Wymaga: pillow, numpy, opencv-python-headless.
"""
import base64, io, os, re, shutil, struct, sys
import numpy as np, cv2
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
SRC = os.path.join(ROOT, 'art', 'zrodla')
P = lambda *a: os.path.join(ROOT, *a)

LIFT = [P('PakerAndroid', 'Resources', 'drawable-nodpi', f'lift_0{i}.png') for i in range(6)]


# ─────────────────────────── przetwarzanie obrazu ───────────────────────────

def to_f(im): return np.asarray(im.convert('RGBA')).astype(np.float32) / 255
def to_im(a): return Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA')


def fill_holes(rgb, al, max_frac=0.08):
    """Wypełnia przezroczyste miejsca wewnątrz sylwetki ciemnym pomarańczem z otoczenia."""
    h = al.shape[0]
    m = (al > 0.05).astype(np.uint8) * 255
    cnts, _ = cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    full = np.zeros_like(m)
    cv2.drawContours(full, cnts, -1, 255, -1)
    full = cv2.erode(full, np.ones((3, 3), np.uint8)).astype(np.float32) / 255
    hole = np.clip(full - al, 0, 1)
    if hole.sum() > max_frac * max(al.sum(), 1):   # otwarte pudełko: przerwy są zamierzone
        return rgb, al
    sig = 6 * h / 256
    c = cv2.GaussianBlur(rgb * al[..., None], (0, 0), sig) / np.maximum(cv2.GaussianBlur(al, (0, 0), sig), 1e-3)[..., None]
    c *= 0.55
    na = np.clip(al + hole, 0, 1)
    out = (rgb * al[..., None] + c * hole[..., None]) / np.maximum(na, 1e-3)[..., None]
    return np.clip(out, 0, 1), na


def dark_zip(rgb, al):
    """Zamek i pasek: ciemny brąz zamiast pomarańczu w pomarańczu."""
    v = rgb.max(-1)
    t = np.clip((0.86 - v) / 0.30, 0, 1)
    t = cv2.GaussianBlur(t, (0, 0), 0.8 * al.shape[0] / 256)
    brown = np.array([0.30, 0.13, 0.04], np.float32)
    hue = rgb / np.maximum(v, 1e-3)[..., None]
    out = rgb * (1 - 0.75 * t[..., None]) + brown * (0.75 * t[..., None]) * hue * 1.4
    return np.clip(out, 0, 1), al


def faces(rgb, al, box):
    """Światło z góry. box = (x0, y0, x1, y1) pudełka, wspólne dla klatek animacji."""
    h, w = al.shape
    x0, y0, x1, y1 = box
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    ny = np.clip((yy - y0) / max(y1 - y0, 1), 0, 1)
    nx = np.clip((xx - x0) / max(x1 - x0, 1), 0, 1)
    shade = 1.12 - 0.42 * ny ** 1.3 - 0.12 * np.clip(0.5 - nx, 0, 1)
    out = rgb * shade[..., None]
    l = (out @ np.array([0.299, 0.587, 0.114], np.float32))[..., None]
    out = l + (out - l) * 0.92
    return np.clip(out, 0, 1), al


def bbox(al, thr=0.03):
    ys, xs = np.nonzero(al > thr)
    return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1


def variant_c(im, box=None, fill=True):
    a = to_f(im)
    rgb, al = a[..., :3], a[..., 3]
    if fill:
        rgb, al = fill_holes(rgb, al)
    rgb, al = dark_zip(rgb, al)
    rgb, al = faces(rgb, al, box or bbox(al))
    return to_im(np.dstack([rgb, al]))


# ────────────────────── nakładanie wzorca na gotowe pliki ──────────────────────

def tight(im):
    return im.crop(im.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox())


def fit_into(master, size, box):
    """Wzorzec przycięty do sylwetki, wpasowany w prostokąt box na płótnie size."""
    x0, y0, x1, y1 = box
    t = tight(master).resize((x1 - x0, y1 - y0), Image.LANCZOS)
    c = Image.new('RGBA', size)
    c.paste(t, (x0, y0))
    return c


def replace_over(old, new_layer):
    """Nowa ikona na miejscu starej: stare piksele zostają tylko tam, gdzie nowa jest przezroczysta."""
    o, n = to_f(old), to_f(new_layer)
    a = n[..., 3:4]
    rgb = o[..., :3] * o[..., 3:4] * (1 - a) + n[..., :3] * a
    al = o[..., 3:4] * (1 - a) + a
    return to_im(np.dstack([rgb / np.maximum(al, 1e-3), al]))


def locate(img_rgb, old_master, wmin, wmax):
    """Szuka starego pudełka w obrazie z tłem (BMP instalatora itd.). Zwraca (x0, y0, x1, y1)."""
    t0 = tight(old_master)
    ar = t0.height / t0.width
    I = np.asarray(img_rgb.convert('RGB')).astype(np.float32)
    wmax = min(wmax, I.shape[1], int(I.shape[0] / ar))

    def score(w):
        h = max(1, round(w * ar))
        t = to_f(t0.resize((w, h), Image.LANCZOS))
        tpl = (t[..., :3] * 255).astype(np.float32)
        msk = (t[..., 3:4] > 0.9).astype(np.float32).repeat(3, -1)
        r = cv2.matchTemplate(I, tpl, cv2.TM_SQDIFF, mask=msk)
        r[~np.isfinite(r)] = np.inf
        mn, _, loc, _ = cv2.minMaxLoc(r)
        return mn / max(msk.sum(), 1), (loc[0], loc[1], loc[0] + w, loc[1] + h)

    step = max(1, (wmax - wmin) // 24)
    best = min((score(w) for w in range(wmin, wmax + 1, step)), key=lambda x: x[0])
    w0 = best[1][2] - best[1][0]
    for w in range(max(wmin, w0 - step), min(wmax, w0 + step) + 1):
        best = min(best, score(w), key=lambda x: x[0])
    return best[1]


def opaque_replace(path, old_master, new_master, wmin, wmax, save):
    im = Image.open(path)
    box = locate(im, old_master, wmin, wmax)
    layer = fit_into(new_master, im.size, box)
    out = replace_over(im.convert('RGBA'), layer)
    save(out, im)
    return box


# ─────────────────────────────── zapisywanie ────────────────────────────────

def write_ico(path, master_tight_fn, ref_path):
    """ICO z wpisami PNG w tych samych rozmiarach i kadrach co obecny plik."""
    ref = Image.open(ref_path)
    entries = []
    for s in sorted(ref.info['sizes']):
        ref.size = s
        r = ref.convert('RGBA')
        bb = r.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox()
        im = master_tight_fn(s, bb)
        buf = io.BytesIO(); im.save(buf, 'PNG'); entries.append((s, buf.getvalue()))
    hdr = struct.pack('<HHH', 0, 1, len(entries))
    off = 6 + 16 * len(entries); dirs = b''; data = b''
    for (w, h), png in entries:
        dirs += struct.pack('<BBBBHHII', w % 256, h % 256, 0, 0, 1, 32, len(png), off + len(data))
        data += png
    open(path, 'wb').write(hdr + dirs + data)


def save_png_like(out, ref, path):
    if ref.mode == 'RGB':
        out.convert('RGB').save(path)
    else:
        out.save(path)


# ──────────────────────────────────── main ───────────────────────────────────

def main():
    os.makedirs(SRC, exist_ok=True)
    src_master = os.path.join(SRC, 'paker-512.png')
    if not os.path.exists(src_master):
        shutil.copy(P('art', 'paker-512.png'), src_master)
        for i, f in enumerate(LIFT):
            shutil.copy(f, os.path.join(SRC, f'lift_0{i}.png'))
        shutil.copy(P('installer', 'welcome.bmp'), os.path.join(SRC, 'welcome.bmp'))
        for i in range(1, 7):
            shutil.copy(P('installer', f'welcome-{i}.bmp'), os.path.join(SRC, f'welcome-{i}.bmp'))
        shutil.copy(P('installer', 'header.bmp'), os.path.join(SRC, 'header.bmp'))
        print('Skopiowano źródła do art/zrodla/')

    old = Image.open(src_master).convert('RGBA')
    new = variant_c(old)
    old_t, new_t = tight(old), tight(new)

    def fitted(size, bb):          # nowe pudełko w kadrze bb na płótnie size
        return fit_into(new, size, bb)

    changed = []

    # 1) Pliki identyczne ze wzorcem 512
    for f in ['art/paker-512.png', 'PakerAndroid/Resources/drawable-nodpi/mascot.png', 'PakerLinux/Assets/paker.png',
              'PakerWeb/icons/icon-512.png', 'packaging/linux/icons/paker-512.png']:
        new.save(P(f)); changed.append(f)

    # 2) Przezroczyste PNG w innych rozmiarach i kadrach (oraz kafelki z tłem)
    pngs = ['Paker/paker-logo.png', 'PakerLinux/Assets/logo.png', 'PakerIOS/Resources/mascot.png',
            'PakerWeb/icons/apple-touch-icon.png', 'PakerWeb/icons/favicon-32.png', 'PakerWeb/icons/icon-192.png',
            'PakerWeb/icons/maskable-512.png', 'art/paker-badge.png']
    pngs += [f'packaging/linux/icons/paker-{s}.png' for s in (16, 24, 32, 48, 64, 128, 256)]
    pngs += [f'msix/Assets/{n}.png' for n in ('Square150x150Logo', 'Square310x310Logo', 'Square44x44Logo',
                                              'Square71x71Logo', 'StoreLogo', 'Wide310x150Logo')]
    for d in ('mdpi', 'hdpi', 'xhdpi', 'xxhdpi', 'xxxhdpi'):
        pngs += [f'PakerAndroid/Resources/mipmap-{d}/{n}.png' for n in ('appicon', 'appicon_foreground', 'appicon_round')]
    for f in pngs:
        im = Image.open(P(f)); rgba = im.convert('RGBA')
        w = rgba.width
        box = locate(rgba.convert('RGB') if im.mode == 'RGB' else _on_gray(rgba), old, max(8, w // 6), w)
        out = replace_over(rgba, fit_into(new, rgba.size, box))
        save_png_like(out, im, P(f)); changed.append(f)

    # 3) Ikona iOS: czysta, bez czerwonej obwódki, na ciemnym tle
    ios = P('PakerIOS', 'Assets.xcassets', 'AppIcon.appiconset', 'icon-1024.png')
    bg = Image.new('RGBA', (1024, 1024), (26, 26, 30, 255))
    t = _scale(new_t, 860)
    bg.alpha_composite(t, ((1024 - t.width) // 2, (1024 - t.height) // 2))
    bg.convert('RGB').save(ios); changed.append(ios)

    # 4) ICO: program, instalator, typy plików (wszystkie to pełna ikona)
    icos = ['Paker/paker.ico', 'installer/paker.ico', 'art/paker.ico']
    icos += [f'{d}/file-{e}.ico' for d in ('Paker/icons', 'art') for e in ('7z', 'arc', 'gz', 'rar', 'tar', 'zip')]
    ref = P('Paker', 'paker.ico')
    tmp_ref = os.path.join(SRC, '_ref.ico')
    if not os.path.exists(tmp_ref):
        shutil.copy(ref, tmp_ref)
    for f in icos:
        write_ico(P(f), lambda s, bb: fit_into(new, s, bb), tmp_ref); changed.append(f)

    # 5) ICNS (macOS)
    t = Image.new('RGBA', (1024, 1024)); tt = _scale(new_t, 1024)
    t.paste(tt, ((1024 - tt.width) // 2, (1024 - tt.height) // 2))
    t.save(P('packaging', 'macos', 'paker.icns')); changed.append('packaging/macos/paker.icns')

    # 6) SVG z osadzonym PNG
    for f in ['art/paker.svg', 'art/paker-badge.svg', 'PakerWeb/icons/paker.svg', 'PakerWeb/icons/paker-badge.svg',
              'packaging/linux/icons/paker.svg']:
        s = open(P(f), encoding='utf-8').read()
        m = re.search(r'data:image/png;base64,([A-Za-z0-9+/=]+)', s)
        if not m:
            continue
        im = Image.open(io.BytesIO(base64.b64decode(m.group(1)))).convert('RGBA')
        box = locate(_on_gray(im), old, im.width // 6, im.width)
        out = replace_over(im, fit_into(new, im.size, box))
        buf = io.BytesIO(); out.save(buf, 'PNG')
        s = s[:m.start(1)] + base64.b64encode(buf.getvalue()).decode() + s[m.end(1):]
        open(P(f), 'w', encoding='utf-8').write(s); changed.append(f)

    # 7) Animacja po najechaniu: wspólny kadr cienia dla wszystkich klatek
    frames = [Image.open(os.path.join(SRC, f'lift_0{i}.png')).convert('RGBA') for i in range(6)]
    box = bbox(to_f(frames[0])[..., 3])
    outs = [variant_c(fr, box=box, fill=(i == 0)) for i, fr in enumerate(frames)]
    for f, o in zip(LIFT, outs):
        o.save(f); changed.append(os.path.relpath(f, ROOT))
    strip = Image.open(P('Paker', 'lift-strip.png'))
    fw = strip.height
    sstrip = Image.new('RGBA', strip.size)
    for i, o in enumerate(outs):
        sstrip.paste(o.resize((fw, fw), Image.LANCZOS), (i * fw, 0))
    sstrip.save(P('Paker', 'lift-strip.png')); changed.append('Paker/lift-strip.png')

    # 8) Instalator: ekran powitalny (6 klatek + statyczny) i nagłówek
    bmp_save = lambda path: (lambda out, ref: out.convert('RGB').save(path))
    for i in range(1, 7):
        fr = outs[i - 1]
        _bmp_frame(os.path.join(SRC, f'welcome-{i}.bmp'), frames[i - 1], fr, P('installer', f'welcome-{i}.bmp'))
        changed.append(f'installer/welcome-{i}.bmp')
    _bmp_frame(os.path.join(SRC, 'welcome.bmp'), frames[0], outs[0], P('installer', 'welcome.bmp'))
    _bmp_frame(os.path.join(SRC, 'header.bmp'), old, new, P('installer', 'header.bmp'))
    changed += ['installer/welcome.bmp', 'installer/header.bmp']

    print(f'Zmieniono {len(changed)} plików.')


def _scale(im, side):
    k = side / max(im.size)
    return im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)


def _on_gray(rgba):
    bg = Image.new('RGBA', rgba.size, (128, 128, 128, 255)); bg.alpha_composite(rgba); return bg.convert('RGB')


def _bmp_frame(src_bmp, old_fr, new_fr, dst):
    im = Image.open(src_bmp).convert('RGBA')
    box = locate(im, old_fr, 40, min(im.width, im.height))
    out = replace_over(im, fit_into(new_fr, im.size, box))
    out.convert('RGB').save(dst)


if __name__ == '__main__':
    sys.exit(main())
