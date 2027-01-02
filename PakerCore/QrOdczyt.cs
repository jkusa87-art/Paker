using System.Diagnostics;
using System.Numerics;
using System.Text;

namespace Paker.Core;

/// <summary>Odczyt kodów QR z obrazu: własny kod według normy ISO/IEC 18004, odpowiednik wspolne/paker-qr-odczyt.js.
/// Czyta też kody obrócone, w perspektywie, pogięte, odwrócone (jasne na ciemnym) i w lustrze.</summary>
public static class QrOdczyt
{
    /// <summary>Treść pierwszego znalezionego kodu albo null. <paramref name="limitMs"/> chroni przed zbyt długim szukaniem.</summary>
    public static string? Czytaj(byte[] szary, int szer, int wys, int limitMs = 3000)
    {
        if (szer <= 0 || wys <= 0 || szary.Length < (long)szer * wys) return null;
        var zegar = Stopwatch.StartNew();
        var wynik = Szukaj(szary, szer, wys, zegar, limitMs);
        if (wynik != null) return wynik;
        if (Math.Max(szer, wys) <= 500) return Szukaj(Powieksz(szary, szer, wys), szer * 2, wys * 2, zegar, limitMs); // drobny kod
        if (Math.Min(szer, wys) >= 300) return Szukaj(Zmniejsz(szary, szer, wys), szer / 2, wys / 2, zegar, limitMs); // szum
        return null;
    }

    private static string? Szukaj(byte[] szary, int w, int h, Stopwatch zegar, int limitMs)
    {
        // Próg miejscowy, wspólny i z bliskiej okolicy (odblask, cień); potem to samo dla kodu jasnego na ciemnym.
        for (int proba = 0; proba < 6; proba++)
        {
            bool odwroc = proba > 2;
            var ob = new Obraz((proba % 3) switch
            {
                0 => ProgMiejscowy(szary, w, h, 14, odwroc),
                1 => ProgWspolny(szary, w, h, odwroc),
                _ => ProgMiejscowy(szary, w, h, 45, odwroc)
            }, szary, w, h, odwroc);
            var narozniki = Narozniki(ob, zegar, limitMs);
            if (narozniki.Count < 3) continue;
            foreach (var trojka in Trojki(narozniki))
            {
                if (zegar.ElapsedMilliseconds > limitMs) return null;
                var wynik = ZTrojki(ob, trojka, zegar, limitMs);
                if (wynik != null) return wynik;
            }
        }
        return null;
    }

    // ───────── z pól kodu na tekst ─────────

    private static int Wartosc(int[] w, int ile, int e) // wartość wielomianu w punkcie α^e; w[k] stoi przy x^k
    {
        int s = 0;
        for (int k = ile - 1; k >= 0; k--) s = QrNorma.Razy(s, QrNorma.Exp[e]) ^ w[k];
        return s;
    }

    private static bool Popraw(byte[] blok, int ne, int limit) // Reed-Solomon: poprawia bajty w miejscu, false = za dużo błędów
    {
        int n = blok.Length;
        var syn = new int[ne];
        bool zle = false;
        for (int j = 0; j < ne; j++)
        {
            int s = 0;
            foreach (byte b in blok) s = QrNorma.Razy(s, QrNorma.Exp[j]) ^ b;
            syn[j] = s;
            zle |= s != 0;
        }
        if (!zle) return true;

        // Berlekamp-Massey: wielomian wskazujący miejsca błędów
        int[] lok = new int[ne + 2], stary = new int[ne + 2];
        lok[0] = stary[0] = 1;
        int L = 0, m = 1, poprzednia = 1;
        for (int k = 0; k < ne; k++)
        {
            int d = syn[k];
            for (int j = 1; j <= L; j++) d ^= QrNorma.Razy(lok[j], syn[k - j]);
            if (d == 0) { m++; continue; }
            var kopia = (int[])lok.Clone();
            int wsp = QrNorma.Exp[QrNorma.Log[d] + 255 - QrNorma.Log[poprzednia]];
            for (int j = 0; j + m < lok.Length; j++) lok[j + m] ^= QrNorma.Razy(wsp, stary[j]);
            if (2 * L <= k) { L = k + 1 - L; stary = kopia; poprzednia = d; m = 1; }
            else m++;
        }
        int stopien = lok.Length - 1;
        while (stopien > 0 && lok[stopien] == 0) stopien--;
        if (stopien != L || L > limit) return false;

        // Forney: wielkości błędów
        int[] omega = new int[ne], pochodna = new int[stopien];
        for (int k = 0; k < ne; k++) for (int j = 0; j <= k && j <= stopien; j++) omega[k] ^= QrNorma.Razy(lok[j], syn[k - j]);
        for (int k = 1; k <= stopien; k += 2) pochodna[k - 1] = lok[k];
        int ile = 0;
        for (int k = 0; k < n; k++)
        {
            int e = (255 - k) % 255;
            if (Wartosc(lok, stopien + 1, e) != 0) continue;
            int d = Wartosc(pochodna, stopien, e);
            if (d == 0) return false;
            int s = Wartosc(omega, ne, e);
            if (s != 0) blok[n - 1 - k] ^= (byte)QrNorma.Exp[(QrNorma.Log[s] + 255 - QrNorma.Log[d] + k) % 255];
            ile++;
        }
        return ile == L;
    }

    private const byte Dane = 0, Jasne = 1, Ciemne = 2, Opis = 3;
    private sealed class Wzor
    {
        public readonly int V, N;
        public readonly int[] Srodki;
        public readonly byte[] Pola;          // co w danym polu jest na stałe
        public readonly (int C, int R, int Znak)[] Punkty; // same pola stałe, do sprawdzania dopasowania
        public Wzor(int v)
        {
            V = v; N = 4 * v + 17; Srodki = QrNorma.Srodki(v);
            var p = Pola = new byte[N * N];
            int n = N;
            void St(int r, int c, byte z) { if (r >= 0 && c >= 0 && r < n && c < n) p[r * n + c] = z; }
            for (int k = 0; k < n; k++) { byte z = k % 2 == 0 ? Ciemne : Jasne; St(6, k, z); St(k, 6, z); }
            for (int k = 0; k < 9; k++) { St(8, k, Opis); St(k, 8, Opis); if (k < 8) { St(8, n - 1 - k, Opis); St(n - 1 - k, 8, Opis); } }
            for (int k = 0; k < Srodki.Length; k++) for (int j = 0; j < Srodki.Length; j++)
            {
                if (QrNorma.PrzyNarozniku(k, j, Srodki.Length)) continue;
                for (int r = -2; r <= 2; r++) for (int c = -2; c <= 2; c++) St(Srodki[k] + r, Srodki[j] + c, Math.Max(Math.Abs(r), Math.Abs(c)) == 1 ? Jasne : Ciemne);
            }
            for (int r = -4; r <= 4; r++) for (int c = -4; c <= 4; c++)
            {
                byte z = Math.Max(Math.Abs(r), Math.Abs(c)) is 2 or 4 ? Jasne : Ciemne;
                St(3 + r, 3 + c, z); St(3 + r, n - 4 + c, z); St(n - 4 + r, 3 + c, z);
            }
            St(6, 8, Ciemne); St(8, 6, Ciemne); St(n - 8, 8, Ciemne);
            if (v >= 7) for (int r = 0; r < 6; r++) for (int c = n - 11; c < n - 8; c++) { St(r, c, Opis); St(c, r, Opis); }
            var lista = new List<(int, int, int)>();
            for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) if (p[r * n + c] is Jasne or Ciemne) lista.Add((c, r, p[r * n + c] == Ciemne ? 1 : -1));
            Punkty = lista.ToArray();
        }
    }
    private static readonly Wzor?[] Wzory = new Wzor?[41];
    private static Wzor WzorWersji(int v) => Wzory[v] ??= new Wzor(v);

    private static int Rozne(int a, int b) => BitOperations.PopCount((uint)(a ^ b));

    private static string? ZPol(bool[] pola, Wzor wz)
    {
        int n = wz.N, v = wz.V, f1 = 0, f2 = 0, naj = 9, format = -1;
        int P(int r, int c) => pola[r * n + c] ? 1 : 0;
        for (int t = 14; t >= 0; t--)
        {
            f1 = f1 << 1 | (t < 8 ? P(t < 6 ? t : t + 1, 8) : P(8, t == 8 ? 7 : 14 - t));
            f2 = f2 << 1 | (t < 8 ? P(8, n - 1 - t) : P(n - 15 + t, 8));
        }
        for (int k = 0; k < 32; k++)
        {
            int f = QrNorma.Format(k >> 3, k & 7), r = Math.Min(Rozne(f, f1), Rozne(f, f2));
            if (r < naj) { naj = r; format = k; }
        }
        if (naj > 3) return null;
        int poziom = (format >> 3) switch { 0 => 1, 1 => 0, 2 => 3, _ => 2 }, maska = format & 7;

        var slowa = new List<byte>();
        int bajt = 0, ile = 0;
        bool gora = true;
        for (int c = n - 1; c > 0; c -= 2, gora = !gora)
        {
            if (c == 6) c = 5;
            for (int k = 0; k < n; k++) for (int j = 0; j < 2; j++)
            {
                int r = gora ? n - 1 - k : k, kol = c - j;
                if (wz.Pola[r * n + kol] != Dane) continue;
                bajt = bajt << 1 | (pola[r * n + kol] != QrNorma.Maska(maska, r, kol) ? 1 : 0);
                if (++ile == 8) { slowa.Add((byte)bajt); bajt = ile = 0; }
            }
        }
        int ne = QrNorma.Korekcja(v, poziom), nb = QrNorma.Bloki(v, poziom), dane = slowa.Count - ne * nb, krotki = dane / nb, dluzsze = dane % nb;
        // Norma: w małych kodach część korekcji służy tylko do wykrywania pomyłek.
        int zapas = v == 1 ? Math.Max(1, 3 - poziom) : poziom == 0 ? v == 2 ? 2 : v == 3 ? 1 : 0 : 0;
        var wynik = new List<byte>(dane);
        for (int b = 0; b < nb; b++)
        {
            int dl = krotki + (b >= nb - dluzsze ? 1 : 0);
            var blok = new byte[dl + ne];
            for (int k = 0; k < dl; k++) blok[k] = slowa[k < krotki ? k * nb + b : krotki * nb + b - (nb - dluzsze)];
            for (int k = 0; k < ne; k++) blok[dl + k] = slowa[dane + k * nb + b];
            if (!Popraw(blok, ne, (ne - zapas) / 2)) return null;
            for (int k = 0; k < dl; k++) wynik.Add(blok[k]);
        }
        return Tresc(wynik.ToArray(), v);
    }

    private static string? Tresc(byte[] d, int v)
    {
        int poz = 0, koniec = d.Length * 8, eci = 0;
        bool fnc = false;
        var wy = new StringBuilder();
        int Bity(int n)
        {
            if (poz + n > koniec) { poz = koniec + 1; return 0; }
            int r = 0;
            for (; n > 0; n--, poz++) r = r << 1 | (d[poz >> 3] >> (7 - (poz & 7)) & 1);
            return r;
        }
        while (poz + 4 <= koniec)
        {
            int tryb = Bity(4);
            if (tryb == 0) break;
            switch (tryb)
            {
                case 1:
                    for (int ile = Bity(QrNorma.Licznik(1, v)); ile > 0 && poz <= koniec; ile -= 3)
                    {
                        int w = Math.Min(ile, 3), b = Bity(w * 3 + 1);
                        if (b >= (w == 3 ? 1000 : w == 2 ? 100 : 10)) return null;
                        wy.Append(b.ToString("D" + w, System.Globalization.CultureInfo.InvariantCulture));
                    }
                    break;
                case 2:
                    {
                        var s = new StringBuilder();
                        int ile = Bity(QrNorma.Licznik(2, v));
                        for (; ile > 1 && poz <= koniec; ile -= 2)
                        {
                            int b = Bity(11);
                            if (b >= 2025) return null;
                            s.Append(QrNorma.Znaki[b / 45]).Append(QrNorma.Znaki[b % 45]);
                        }
                        if (ile == 1)
                        {
                            int b = Bity(6);
                            if (b >= 45) return null;
                            s.Append(QrNorma.Znaki[b]);
                        }
                        // W kodach GS1 pojedynczy % oznacza separator pól, a %% zwykły procent.
                        wy.Append(fnc ? s.ToString().Replace("%%", "\0").Replace('%', '\x1d').Replace('\0', '%') : s.ToString());
                        break;
                    }
                case 4:
                    {
                        int ile = Bity(QrNorma.Licznik(4, v));
                        if (poz + ile * 8 > koniec) return null;
                        var b = new byte[ile];
                        for (int k = 0; k < ile; k++) b[k] = (byte)Bity(8);
                        wy.Append(NaTekst(b, eci));
                        break;
                    }
                case 8: // kanji: 13 bitów na znak Shift JIS
                    {
                        int ile = Bity(QrNorma.Licznik(8, v));
                        if (poz + ile * 13 > koniec) return null;
                        var b = new byte[ile * 2];
                        for (int k = 0; k < ile; k++)
                        {
                            int w = Bity(13);
                            w = w / 0xC0 << 8 | w % 0xC0;
                            w += w < 0x1F00 ? 0x8140 : 0xC140;
                            b[2 * k] = (byte)(w >> 8); b[2 * k + 1] = (byte)w;
                        }
                        wy.Append(NaTekst(b, 20));
                        break;
                    }
                case 13: // znaki chińskie: 13 bitów na znak GB 2312
                    {
                        if (Bity(4) != 1) return null;
                        int ile = Bity(QrNorma.Licznik(8, v));
                        if (poz + ile * 13 > koniec) return null;
                        var b = new byte[ile * 2];
                        for (int k = 0; k < ile; k++)
                        {
                            int w = Bity(13);
                            w = w / 0x60 << 8 | w % 0x60;
                            w += w < 0xA00 ? 0xA1A1 : 0xA6A1;
                            b[2 * k] = (byte)(w >> 8); b[2 * k + 1] = (byte)w;
                        }
                        wy.Append(NaTekst(b, 29));
                        break;
                    }
                case 7: // strona kodowa następnych bajtów
                    eci = Bity(8);
                    if (eci >= 192) eci = (eci & 31) << 16 | Bity(16);
                    else if (eci >= 128) eci = (eci & 63) << 8 | Bity(8);
                    break;
                case 3: Bity(16); break; // część większej całości: czytamy samą treść
                case 5: fnc = true; break;
                case 9: fnc = true; Bity(8); break;
                default: return null;
            }
            if (poz > koniec) return null;
        }
        return wy.ToString();
    }

    private static string StronaKodowa(int eci) => eci switch
    {
        1 or 3 => "iso-8859-1", >= 4 and <= 10 or 15 or 17 => "iso-8859-" + (eci - 2), 11 => "windows-1254", 13 => "windows-874",
        20 => "shift_jis", 21 => "windows-1250", 22 => "windows-1251", 23 => "windows-1252", 24 => "windows-1256",
        25 => "utf-16BE", 28 => "big5", 29 or 32 => "gb18030", 30 => "euc-kr", _ => ""
    };
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static bool Japonski(byte[] b) // starsze japońskie kody nie podają strony kodowej: poprawny Shift_JIS, w którym choć trzy znaki z rzędu są japońskie
    {
        int pol = 0, para = 0, naj = 0;
        for (int k = 0; k < b.Length; k++)
        {
            int c = b[k];
            if (c < 128) { pol = para = 0; continue; }
            if (c is > 160 and < 224) { pol++; para = 0; }
            else
            {
                int e = ++k < b.Length ? b[k] : 0;
                if (c is 128 or 160 or > 252 || e is < 64 or 127 or > 252) return false;
                para++; pol = 0;
            }
            naj = Math.Max(naj, Math.Max(pol, para));
        }
        return naj > 2;
    }
    private static string NaTekst(byte[] b, int eci) // bez podanej strony kodowej: UTF-8, potem Shift_JIS, a gdy to nie one, Latin-1
    {
        string strona = StronaKodowa(eci);
        if (strona != "")
            try { return (CodePagesEncodingProvider.Instance.GetEncoding(strona) ?? Encoding.GetEncoding(strona)).GetString(b); }
            catch (Exception e) when (e is ArgumentException or NotSupportedException) { }
        try { return Utf8.GetString(b); }
        catch (DecoderFallbackException) { return Japonski(b) ? NaTekst(b, 20) : Encoding.Latin1.GetString(b); }
    }

    // ───────── z obrazu na pola kodu ─────────

    private readonly record struct Punkt(double X, double Y);

    // Mapa: dodatnie = ciemne, ujemne = jasne (od -127 do 127), względem progu.
    private sealed class Obraz
    {
        public readonly sbyte[] M;
        public readonly int W, H;
        public readonly byte[] Szary;
        public readonly bool Odwrocony;
        public Obraz(sbyte[] mapa, byte[] szary, int w, int h, bool odwrocony) { M = mapa; Szary = szary; W = w; H = h; Odwrocony = odwrocony; }
        public int Jasnosc(Punkt p) => Szary[Math.Clamp((int)p.Y, 0, H - 1) * W + Math.Clamp((int)p.X, 0, W - 1)];
        public int Pole(Punkt p) { int x = (int)p.X, y = (int)p.Y; return x < 0 || y < 0 || x >= W || y >= H ? 0 : M[y * W + x]; }
        public bool Ciemne(double x, double y) => x >= 0 && y >= 0 && x < W && y < H && M[(int)y * W + (int)x] > 0;
        public bool CzyCiemne(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && M[y * W + x] > 0;
        public bool Wewnatrz(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
    }

    private static sbyte[] ProgWspolny(byte[] szary, int w, int h, bool odwroc) // jeden próg, najlepiej rozdzielający dwie grupy jasności
    {
        int n = w * h, zn = odwroc ? -1 : 1;
        var hist = new int[256];
        for (int k = 0; k < n; k++) hist[szary[k]]++;
        double suma = 0, sb = 0, wb = 0, naj = -1, T = 128;
        for (int k = 0; k < 256; k++) suma += (double)k * hist[k];
        for (int k = 0; k < 255; k++)
        {
            wb += hist[k];
            if (wb == 0) continue;
            if (wb == n) break;
            sb += (double)k * hist[k];
            double a = sb / wb, b = (suma - sb) / (n - wb), q = wb * (n - wb) * (a - b) * (a - b);
            if (q > naj) { naj = q; T = (a + b) / 2; }
        }
        var zamiana = new sbyte[256];
        for (int k = 0; k < 256; k++)
        {
            double q = (T - k) * zn;
            zamiana[k] = (sbyte)(q is > 0 and < 1 ? 1 : Math.Clamp(q, -127, 127));
        }
        var mapa = new sbyte[n];
        for (int k = 0; k < n; k++) mapa[k] = zamiana[szary[k]];
        return mapa;
    }

    private static sbyte[] ProgMiejscowy(byte[] szary, int w, int h, int dzielnik, bool odwroc) // średnia z okolicy, liczona z sum narastających
    {
        int W = w + 1, r = Math.Max(8, (int)Math.Round(Math.Max(w, h) / (double)dzielnik));
        var S = new uint[W * (h + 1)]; // do 4 mln punktów po 255 mieści się w 32 bitach
        for (int y = 0; y < h; y++)
        {
            uint t = 0;
            for (int x = 0; x < w; x++) { t += szary[y * w + x]; S[(y + 1) * W + x + 1] = S[y * W + x + 1] + t; }
        }
        var mapa = new sbyte[w * h];
        for (int y = 0; y < h; y++)
        {
            int y0 = Math.Max(0, y - r) * W, y1 = Math.Min(h, y + r + 1) * W, wys = (y1 - y0) / W;
            for (int x = 0; x < w; x++)
            {
                int x0 = Math.Max(0, x - r), x1 = Math.Min(w, x + r + 1);
                float srednia = (float)(S[y1 + x1] - S[y0 + x1] - S[y1 + x0] + S[y0 + x0]) / ((x1 - x0) * wys);
                float q = srednia - szary[y * w + x];
                if (odwroc) q = -q;
                q -= 4;
                mapa[y * w + x] = (sbyte)(q > 127 ? 127 : q < -127 ? -127 : q);
            }
        }
        return mapa;
    }

    private struct Naroznik { public double X, Y, M; public int Ile; }
    private readonly record struct Trojka(Naroznik A, Naroznik B, Naroznik C, double Ocena);

    private static double Stosunek(int a, int b, int c, int d, int e) // 1:1:3:1:1 z tolerancją; wynik: wielkość pola albo 0
    {
        int s = a + b + c + d + e;
        if (s < 7) return 0;
        double m = s / 7.0, o = m * 0.7 + 0.5;
        return Math.Abs(a - m) < o && Math.Abs(b - m) < o && Math.Abs(c - 3 * m) < 2 * o && Math.Abs(d - m) < o && Math.Abs(e - m) < o ? m : 0;
    }

    private static bool Przekroj(Obraz ob, int x, int y, int dx, int dy, double lim, out double przesuniecie, out double pole)
    {
        przesuniecie = pole = 0;
        if (!ob.CzyCiemne(x, y)) return false;
        Span<int> g = stackalloc int[5];
        g.Clear();
        int x1 = x, y1 = y, lewo = 0, prawo = 0;
        while (ob.CzyCiemne(x1, y1) && lewo < lim * 4) { lewo++; x1 -= dx; y1 -= dy; }
        for (int k = 1; k >= 0; k--) while (ob.Wewnatrz(x1, y1) && ob.CzyCiemne(x1, y1) == (k == 0) && g[k] <= lim * 2) { g[k]++; x1 -= dx; y1 -= dy; }
        x1 = x + dx; y1 = y + dy;
        while (ob.CzyCiemne(x1, y1) && prawo < lim * 4) { prawo++; x1 += dx; y1 += dy; }
        for (int k = 3; k <= 4; k++) while (ob.Wewnatrz(x1, y1) && ob.CzyCiemne(x1, y1) == (k == 4) && g[k] <= lim * 2) { g[k]++; x1 += dx; y1 += dy; }
        pole = Stosunek(g[0], g[1], lewo + prawo, g[3], g[4]);
        przesuniecie = (prawo - lewo + 1) / 2.0;
        return pole > 0;
    }

    private static List<Naroznik> Narozniki(Obraz ob, Stopwatch zegar, int limitMs)
    {
        int w = ob.W, h = ob.H, krok = h > 1400 ? 2 : 1;
        List<Naroznik> zn = new();
        // Numery narożników leżą w kratkach 16x16, żeby przy tysiącach fałszywych (mora) nie przeglądać za każdym razem wszystkich.
        int szer = (w >> 4) + 1;
        List<int>?[] kratki = new List<int>?[szer * ((h >> 4) + 1)];
        var puste = new List<int>();
        List<int> Blisko(double x, double y) => kratki[Math.Clamp((int)y, 0, h - 1) / 16 * szer + Math.Clamp((int)x, 0, w - 1) / 16] ?? puste;
        void Dodaj(Naroznik z)
        {
            double d = 2 * z.M;
            int numer = zn.Count;
            int x1 = (int)Math.Min(w - 1, z.X + d) / 16, y1 = (int)Math.Min(h - 1, z.Y + d) / 16;
            for (int b = (int)Math.Max(0, z.Y - d) / 16; b <= y1; b++)
                for (int a = (int)Math.Max(0, z.X - d) / 16; a <= x1; a++) (kratki[b * szer + a] ??= new List<int>()).Add(numer);
            zn.Add(z);
        }
        void Trafiony(int k) { var z = zn[k]; z.Ile++; zn[k] = z; }
        void Sprawdz(double sx, int sy, double mp)
        {
            foreach (int k in Blisko(sx, sy))
            {
                var z = zn[k];
                if (Math.Abs(z.X - sx) < z.M * 0.8 && Math.Abs(z.Y - sy) < z.M * 1.6 && Math.Abs(z.M - mp) < z.M * 0.5) { Trafiony(k); return; }
            }
            int x = (int)sx;
            if (!Przekroj(ob, x, sy, 0, 1, mp * 2.2, out double o, out double m1) || m1 > mp * 2.2 || m1 < mp / 2.2) return;
            double cy = sy + o;
            if (!Przekroj(ob, x, (int)cy, 1, 0, m1 * 2.2, out o, out double m2)) return;
            double cx = x + o;
            if (!Przekroj(ob, (int)cx, (int)cy, 0, 1, m2 * 2.2, out o, out m1)) return;
            cy = (int)cy + o;
            double m = (m1 + m2) / 2;
            if (!Przekroj(ob, (int)cx, (int)cy, 1, 1, m * 2.2, out _, out _) && !Przekroj(ob, (int)cx, (int)cy, 1, -1, m * 2.2, out _, out _)) return;
            foreach (int k in Blisko(cx, cy)) if (Math.Abs(zn[k].X - cx) < zn[k].M * 2 && Math.Abs(zn[k].Y - cy) < zn[k].M * 2) { Trafiony(k); return; }
            Dodaj(new Naroznik { X = cx + 0.5, Y = cy + 0.5, M = m, Ile = 1 });
        }
        for (int y = krok >> 1; y < h; y += krok)
        {
            if ((y & 31) < krok && zegar.ElapsedMilliseconds > limitMs) break;
            int a = 0, b = 0, c = 0, d = 0, t = 0, koniecC = 0, koniecD = 0, koniecE = 0; // długości kolejnych odcinków i miejsca, gdzie się kończą
            bool kolor = false;
            int wiersz = y * w;
            for (int x = 0; x <= w; x++)
            {
                bool ciemne = x < w && ob.M[wiersz + x] > 0;
                if (ciemne == kolor && x < w) { t++; continue; }
                koniecC = koniecD; koniecD = koniecE; koniecE = x;
                if (kolor && a > 0)
                {
                    double m = Stosunek(a, b, c, d, t);
                    if (m > 0) Sprawdz(koniecC - c / 2.0, y, m);
                }
                a = b; b = c; c = d; d = t;
                kolor = ciemne; t = 1;
            }
        }
        // Im pełniejszy narożnik, tym więcej linii go trafia. Drobny wzór (piksele ekranu, mora) daje mnóstwo małych
        // fałszywych narożników, więc zostawiamy też miejsce dla największych.
        var lista = zn.OrderByDescending(z => z.Ile / z.M).Take(16).ToList();
        if (zn.Count > 16) lista.AddRange(zn.OrderByDescending(z => z.Ile / z.M).Skip(16).OrderByDescending(z => z.Ile).Take(6));
        return lista;
    }

    private static double Odleglosc(Naroznik p, Naroznik q) => Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y));

    private static List<Trojka> Trojki(List<Naroznik> zn)
    {
        var wy = new List<Trojka>();
        void Proba(Naroznik A, Naroznik B, Naroznik C) // A = narożnik przy kącie prostym
        {
            double p = Odleglosc(A, B), q = Odleglosc(A, C), ms = (A.M + B.M + C.M) / 3, pq = p * q;
            double kat = Math.Abs(((B.X - A.X) * (C.X - A.X) + (B.Y - A.Y) * (C.Y - A.Y)) / (pq == 0 ? 1 : pq));
            double mx = Math.Max(A.M, Math.Max(B.M, C.M)), mn = Math.Min(A.M, Math.Min(B.M, C.M)), dluzszy = Math.Max(p, q), krotszy = Math.Min(p, q);
            if (krotszy < ms * 9 || dluzszy > ms * 260 || dluzszy > 2.1 * krotszy || kat > 0.55 || mx > 2.1 * mn) return;
            bool prawo = (B.X - A.X) * (C.Y - A.Y) - (B.Y - A.Y) * (C.X - A.X) > 0;
            double pelnosc = Math.Min(Math.Min(A.Ile / A.M, B.Ile / B.M), Math.Min(C.Ile / C.M, 3));
            wy.Add(new Trojka(A, prawo ? B : C, prawo ? C : B, kat + Math.Abs(p - q) / dluzszy + (mx - mn) / mx - pelnosc * 0.1));
        }
        for (int a = 0; a < zn.Count; a++) for (int b = a + 1; b < zn.Count; b++) for (int c = b + 1; c < zn.Count; c++)
        {
            Proba(zn[a], zn[b], zn[c]);
            Proba(zn[b], zn[a], zn[c]);
            Proba(zn[c], zn[a], zn[b]);
        }
        return wy.OrderBy(t => t.Ocena).Take(14).ToList();
    }

    // Przekształcenie pól kodu na punkty obrazu, wyznaczone z czterech par punktów.
    private readonly record struct Rzut(double A, double B, double C, double D, double E, double F, double G, double I)
    {
        public Punkt Na(double u, double v)
        {
            double d = G * u + I * v + 1;
            return new Punkt((A * u + B * v + C) / d, (D * u + E * v + F) / d);
        }
    }
    private static Rzut? RzutZ(double[] q, int n, double r4) // q = x, y kolejno: lewy górny, prawy górny, lewy dolny narożnik i czwarte oparcie (r4, r4)
    {
        Span<double> M = stackalloc double[72];
        M.Clear();
        for (int k = 0; k < 4; k++)
        {
            double u = k == 3 ? r4 : k == 1 ? n - 3.5 : 3.5, v = k == 3 ? r4 : k == 2 ? n - 3.5 : 3.5;
            for (int j = 0; j < 2; j++)
            {
                int w = (2 * k + j) * 9;
                M[w + 3 * j] = u; M[w + 3 * j + 1] = v; M[w + 3 * j + 2] = 1;
                M[w + 6] = -u * q[2 * k + j]; M[w + 7] = -v * q[2 * k + j]; M[w + 8] = q[2 * k + j];
            }
        }
        for (int k = 0; k < 8; k++)
        {
            int p = k;
            for (int j = k + 1; j < 8; j++) if (Math.Abs(M[j * 9 + k]) > Math.Abs(M[p * 9 + k])) p = j;
            if (Math.Abs(M[p * 9 + k]) < 1e-9) return null;
            if (p != k) for (int i = 0; i < 9; i++) (M[k * 9 + i], M[p * 9 + i]) = (M[p * 9 + i], M[k * 9 + i]);
            for (int j = 0; j < 8; j++)
            {
                if (j == k || M[j * 9 + k] == 0) continue;
                double f = M[j * 9 + k] / M[k * 9 + k];
                for (int i = k; i < 9; i++) M[j * 9 + i] -= f * M[k * 9 + i];
            }
        }
        return new Rzut(M[8] / M[0], M[17] / M[10], M[26] / M[20], M[35] / M[30], M[44] / M[40], M[53] / M[50], M[62] / M[60], M[71] / M[70]);
    }

    private static int Przytnij(int w) => w > 24 ? 24 : w < -24 ? -24 : w;

    private static double Zgodnosc(Obraz ob, Rzut H, Wzor wz) // jak dobrze stałe wzory pasują do obrazu: 1 = idealnie
    {
        ReadOnlySpan<double> du = stackalloc double[] { 0.2, 0.8, 0.2, 0.8, 0.5 }, dv = stackalloc double[] { 0.2, 0.2, 0.8, 0.8, 0.5 };
        var M = ob.M;
        int W = ob.W, wys = ob.H;
        long s = 0;
        foreach (var (c, r, znak) in wz.Punkty)
            for (int k = 0; k < 5; k++)
            {
                double u = c + du[k], v = r + dv[k], d = H.G * u + H.I * v + 1;
                if (d <= 0) return -1;
                double x = (H.A * u + H.B * v + H.C) / d, y = (H.D * u + H.E * v + H.F) / d;
                if (x < 0 || y < 0 || x >= W || y >= wys) continue;
                s += znak * Przytnij(M[(int)y * W + (int)x]);
            }
        return s / 24.0 / (wz.Punkty.Length * 5);
    }

    private static double Wielkosc(Obraz ob, Naroznik a, Naroznik b) // wielkość pola w narożniku a, mierzona w stronę b i z powrotem
    {
        double d = Odleglosc(a, b), dx = (b.X - a.X) / d, dy = (b.Y - a.Y) / d, suma = 0;
        for (int k = -1; k <= 1; k += 2)
        {
            int zmiany = 0;
            bool kolor = true;
            double t = 0;
            for (; t < a.M * 9; t += 0.25)
            {
                bool c = ob.Ciemne(a.X + k * dx * t, a.Y + k * dy * t);
                if (c == kolor) continue;
                kolor = c;
                if (++zmiany == 3) break;
            }
            if (zmiany < 3) return 0;
            suma += t;
        }
        return suma / 7;
    }

    private static bool NaroznikiPasuja(Obraz ob, Rzut H, int n) // tania kontrola przed dokładnym dopasowaniem: trzy pełne narożniki 7x7
    {
        double suma = 0;
        for (int g = 0; g < 3; g++)
        {
            int u = g == 1 ? n - 7 : 0, v = g == 2 ? n - 7 : 0, s = 0;
            for (int r = 0; r < 7; r++) for (int c = 0; c < 7; c++)
            {
                int w = Math.Sign(ob.Pole(H.Na(u + c + 0.5, v + r + 0.5)));
                s += Math.Max(Math.Abs(r - 3), Math.Abs(c - 3)) == 2 ? -w : w;
            }
            if (s / 49.0 < 0.1) return false;
            suma += s / 49.0;
        }
        return suma > 1.05;
    }

    private static List<(double S, double U, double V)> Wyrownanie(Obraz ob, Rzut H, double u, double v, double zasieg) // wzór 5x5 w pobliżu (u, v)
    {
        var wy = new List<(double S, double U, double V)>();
        for (double dv = -zasieg; dv <= zasieg; dv += 0.5) for (double du = -zasieg; du <= zasieg; du += 0.5)
        {
            var p = H.Na(u + du, v + dv);
            if (!ob.Ciemne(p.X, p.Y)) continue;
            int s = 0;
            for (int r = -2; r <= 2; r++) for (int c = -2; c <= 2; c++)
            {
                int w = Przytnij(ob.Pole(H.Na(u + du + c, v + dv + r)));
                s += r == 0 && c == 0 ? 3 * w : Math.Max(Math.Abs(r), Math.Abs(c)) == 1 ? -w : w;
            }
            double ocena = s / 24.0 / 27 - (Math.Abs(du) + Math.Abs(dv)) * 0.006;
            if (ocena < 0.45) continue;
            int blisko = wy.FindIndex(z => Math.Abs(z.U - du) < 1.6 && Math.Abs(z.V - dv) < 1.6);
            if (blisko < 0) wy.Add((ocena, du, dv));
            else if (ocena > wy[blisko].S) wy[blisko] = (ocena, du, dv);
        }
        return wy.OrderByDescending(z => z.S).Take(3).ToList();
    }

    private static (Rzut H, double Ocena)? Dostroj(Obraz ob, double[] q, Wzor wz, double r4, double m) // przesuwa 4 punkty oparcia, aż stałe wzory pasują najlepiej
    {
        var H = RzutZ(q, wz.N, r4);
        double naj = H is { } start ? Zgodnosc(ob, start, wz) : -1;
        for (double krok = m; krok > m * 0.06; krok /= 2)
            for (int obieg = 0; obieg < 6; obieg++)
            {
                bool lepiej = false;
                for (int k = krok > m * 0.6 ? 6 : 0; k < 8; k++) for (int zn = -1; zn <= 1; zn += 2)
                {
                    double t = q[k];
                    q[k] += zn * krok;
                    var G = RzutZ(q, wz.N, r4);
                    double z = G is { } nowy ? Zgodnosc(ob, nowy, wz) : -1;
                    if (z > naj + 1e-6) { naj = z; H = G; lepiej = true; }
                    else q[k] = t;
                }
                if (!lepiej) break;
            }
        return H is { } wynik ? (wynik, naj) : null;
    }

    private static (double U, double V) Miejsce(double u, double v, List<(double U, double V, double Du, double Dv)>? poprawki)
    {
        if (poprawki == null) return (u, v);
        double s = 0, su = 0, sv = 0;
        foreach (var p in poprawki)
        {
            double d = (p.U - u) * (p.U - u) + (p.V - v) * (p.V - v) + 1;
            d = 1 / (d * d);
            s += d; su += d * p.Du; sv += d * p.Dv;
        }
        return (u + su / s, v + sv / s);
    }

    private static string? ZPolLubLustra(bool[] pola, Wzor wz)
    {
        var tekst = ZPol(pola, wz);
        if (tekst != null) return tekst;
        int n = wz.N;
        var lustro = new bool[n * n];
        for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) lustro[c * n + r] = pola[r * n + c];
        return ZPol(lustro, wz);
    }

    // Nieostre zdjęcie: sąsiednie pola zlewają się, więc od jasności pola odejmujemy część jasności sąsiadów
    // i dopiero wtedy porównujemy ją ze średnią z okolicy.
    private static string? CzytajRozmyte(Obraz ob, Rzut H, Wzor wz, List<(double U, double V, double Du, double Dv)>? poprawki)
    {
        int n = wz.N, b = n + 2;
        var g = new double[b * b]; // pola kodu z ramką na jedno pole marginesu
        for (int r = 0; r < b; r++) for (int c = 0; c < b; c++)
        {
            var (u, v) = Miejsce(c - 0.5, r - 0.5, poprawki);
            g[r * b + c] = (2 * ob.Jasnosc(H.Na(u, v)) + ob.Jasnosc(H.Na(u + 0.2, v)) + ob.Jasnosc(H.Na(u - 0.2, v)) + ob.Jasnosc(H.Na(u, v + 0.2)) + ob.Jasnosc(H.Na(u, v - 0.2))) / 6.0;
        }
        var ostre = new double[n * n];
        var suma = new double[(n + 1) * (n + 1)];
        var pola = new bool[n * n];
        foreach (double sila in new[] { 1.0, 2.5, 5.0 })
        {
            for (int r = 0; r < n; r++) for (int c = 0; c < n; c++)
            {
                int i = (r + 1) * b + c + 1;
                double x = ostre[r * n + c] = g[i] + sila * (g[i] - (g[i - 1] + g[i + 1] + g[i - b] + g[i + b]) / 4);
                suma[(r + 1) * (n + 1) + c + 1] = suma[(r + 1) * (n + 1) + c] + suma[r * (n + 1) + c + 1] - suma[r * (n + 1) + c] + x;
            }
            const int okolica = 4;
            for (int r = 0; r < n; r++) for (int c = 0; c < n; c++)
            {
                int r0 = Math.Max(0, r - okolica), r1 = Math.Min(n, r + okolica + 1), c0 = Math.Max(0, c - okolica), c1 = Math.Min(n, c + okolica + 1);
                double srednia = (suma[r1 * (n + 1) + c1] - suma[r0 * (n + 1) + c1] - suma[r1 * (n + 1) + c0] + suma[r0 * (n + 1) + c0]) / ((r1 - r0) * (c1 - c0));
                pola[r * n + c] = ostre[r * n + c] < srednia != ob.Odwrocony;
            }
            var tekst = ZPolLubLustra(pola, wz);
            if (tekst != null) return tekst;
        }
        return null;
    }

    // Pobiera pola i próbuje je odczytać, także w lustrze. Gdy się nie uda, podaje numer wersji zapisany w kodzie (albo 0).
    private static string? CzytajPola(Obraz ob, Rzut H, Wzor wz, List<(double U, double V, double Du, double Dv)>? poprawki, out int wersja)
    {
        int n = wz.N;
        wersja = 0;
        var pola = new bool[n * n];
        for (int r = 0; r < n; r++) for (int c = 0; c < n; c++)
        {
            var (u, v) = Miejsce(c + 0.5, r + 0.5, poprawki);
            int w = 2 * ob.Pole(H.Na(u, v)) + ob.Pole(H.Na(u + 0.22, v)) + ob.Pole(H.Na(u - 0.22, v)) + ob.Pole(H.Na(u, v + 0.22)) + ob.Pole(H.Na(u, v - 0.22));
            pola[r * n + c] = w > 0;
        }
        var tekst = ZPolLubLustra(pola, wz);
        if (tekst != null || wz.V < 7) return tekst;
        int w1 = 0, w2 = 0;
        for (int k = 0; k < 18; k++)
        {
            if (pola[k / 3 * n + n - 11 + k % 3]) w1 |= 1 << k;
            if (pola[(n - 11 + k % 3) * n + k / 3]) w2 |= 1 << k;
        }
        for (int v = 7; v <= 40 && wersja == 0; v++)
            if (v != wz.V && Math.Min(Rozne(QrNorma.Wersja(v), w1), Rozne(QrNorma.Wersja(v), w2)) <= 3) wersja = v;
        return null;
    }

    private static string? ZTrojki(Obraz ob, Trojka t, Stopwatch zegar, int limitMs)
    {
        Naroznik A = t.A, B = t.B, C = t.C;
        double m1 = Wielkosc(ob, A, B), m2 = Wielkosc(ob, B, A), m3 = Wielkosc(ob, A, C), m4 = Wielkosc(ob, C, A);
        if (m1 == 0) m1 = m2;
        if (m2 == 0) m2 = m1;
        if (m3 == 0) m3 = m4;
        if (m4 == 0) m4 = m3;
        if (m1 == 0 || m3 == 0) return null;
        double p = Odleglosc(A, B) / Math.Sqrt(m1 * m2), q = Odleglosc(A, C) / Math.Sqrt(m3 * m4), szac = ((p + q) / 2 + 7 - 17) / 4, m = (A.M + B.M + C.M) / 3;
        // Czwarty róg: jak w równoległoboku albo z perspektywy. Bliższa strona kodu ma większe pola, a z ich stosunku
        // wychodzą wagi narożników względem A: pierwiastek z ilorazu wielkości pól na obu końcach boku.
        var bazy = new List<double[]>();
        foreach (var (wb, wc) in new[] { (1.0, 1.0), (Math.Sqrt(m1 / m2), Math.Sqrt(m3 / m4)) })
        {
            double wd = wb + wc - 1;
            if (wd > 0.3) bazy.Add(new[] { A.X, A.Y, B.X, B.Y, C.X, C.Y, (wb * B.X + wc * C.X - A.X) / wd, (wb * B.Y + wc * C.Y - A.Y) / wd });
        }
        int okolo = (int)Math.Floor(szac + 0.5), luz = Math.Max(1, (int)Math.Ceiling(szac * 0.12 + Math.Abs(p - q) / 8));
        var wersje = new List<(int V, double[] Baza, double Ocena)>();
        for (int v = Math.Max(1, okolo - luz); v <= Math.Min(40, okolo + luz); v++)
        {
            var wz = WzorWersji(v);
            foreach (var b in bazy) if (RzutZ(b, wz.N, wz.N - 3.5) is { } H) wersje.Add((v, b, Zgodnosc(ob, H, wz) - Math.Abs(v - szac) * 0.05));
        }
        var najlepsze = wersje.OrderByDescending(x => x.Ocena).GroupBy(x => x.V).Select(g => g.First()).Take(4).ToList(); // dla każdej wersji lepszy z dwóch rogów
        if (najlepsze.Count == 0) return null;
        if (!najlepsze.Take(2).Any(x => NaroznikiPasuja(ob, RzutZ(x.Baza, WzorWersji(x.V).N, WzorWersji(x.V).N - 3.5)!.Value, WzorWersji(x.V).N))) return null;
        var lista = najlepsze.Select(x => x.V).ToList();

        var byly = new HashSet<int>();
        for (int k = 0; k < lista.Count; k++)
        {
            if (zegar.ElapsedMilliseconds > limitMs) return null;
            if (!byly.Add(lista[k])) continue;
            var wz = WzorWersji(lista[k]);
            double oparcie = wz.N - 3.5;
            var baza = najlepsze.FirstOrDefault(x => x.V == wz.V).Baza ?? najlepsze[0].Baza;
            if (RzutZ(baza, wz.N, oparcie) is not { } H) continue;
            var kandydaci = new List<double[]>();
            if (wz.V > 1) // prawy dolny wzór wyrównujący daje perspektywę
            {
                double a = wz.N - 6.5;
                foreach (var w in Wyrownanie(ob, H, a, a, Math.Min(14, 3 + wz.N * 0.12)))
                {
                    var z = H.Na(a + w.U, a + w.V);
                    kandydaci.Add(new[] { A.X, A.Y, B.X, B.Y, C.X, C.Y, z.X, z.Y });
                }
                if (kandydaci.Count > 0) oparcie = a;
            }
            if (kandydaci.Count == 0) kandydaci.Add((double[])baza.Clone());
            foreach (var kandydat in kandydaci)
            {
                if (Dostroj(ob, kandydat, wz, oparcie, m) is not { } d || d.Ocena < 0.42) continue;
                var tekst = CzytajPola(ob, d.H, wz, null, out int inna);
                if (tekst != null) return tekst;
                if (inna > 0 && !byly.Contains(inna)) lista.Insert(k + 1, inna);
                tekst = CzytajRozmyte(ob, d.H, wz, null);
                if (tekst != null) return tekst;
                if (wz.V == 1) continue;
                // Pogięty papier: miejscowe poprawki z każdego wzoru wyrównującego.
                var poprawki = new List<(double, double, double, double)> { (3.5, 3.5, 0, 0), (wz.N - 3.5, 3.5, 0, 0), (3.5, wz.N - 3.5, 0, 0) };
                for (int r = 0; r < wz.Srodki.Length; r++) for (int c = 0; c < wz.Srodki.Length; c++)
                {
                    if (QrNorma.PrzyNarozniku(r, c, wz.Srodki.Length)) continue;
                    double u = wz.Srodki[c] + 0.5, v = wz.Srodki[r] + 0.5;
                    var z = Wyrownanie(ob, d.H, u, v, 2);
                    if (z.Count > 0 && z[0].S > 0.6) poprawki.Add((u, v, z[0].U, z[0].V));
                }
                if (poprawki.Count == 3) continue;
                tekst = CzytajPola(ob, d.H, wz, poprawki, out _) ?? CzytajRozmyte(ob, d.H, wz, poprawki);
                if (tekst != null) return tekst;
            }
        }
        return null;
    }

    private static byte[] Zmniejsz(byte[] g, int w, int h)
    {
        int W = w / 2, H = h / 2;
        var o = new byte[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            int a = 2 * y * w + 2 * x;
            o[y * W + x] = (byte)((g[a] + g[a + 1] + g[a + w] + g[a + w + 1]) >> 2);
        }
        return o;
    }

    private static byte[] Powieksz(byte[] g, int w, int h)
    {
        int W = w * 2, H = h * 2;
        var o = new byte[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            double fx = Math.Max(0, (x - 0.5) / 2), fy = Math.Max(0, (y - 0.5) / 2);
            int x0 = (int)fx, y0 = (int)fy, x1 = Math.Min(w - 1, x0 + 1), y1 = Math.Min(h - 1, y0 + 1);
            fx -= x0; fy -= y0;
            double a = g[y0 * w + x0] * (1 - fx) + g[y0 * w + x1] * fx, b = g[y1 * w + x0] * (1 - fx) + g[y1 * w + x1] * fx;
            o[y * W + x] = (byte)(a * (1 - fy) + b * fy);
        }
        return o;
    }
}
