using System.Text;

namespace Paker.Core;

/// <summary>Tworzenie kodów QR: własny kod według normy ISO/IEC 18004, odpowiednik wspolne/paker-qr.js.</summary>
public static class QrZapis
{
    private sealed record Odcinek(int Tryb, int Ile, List<bool> Bity);
    private const int Brak = int.MaxValue / 4;

    /// <summary>Pola kodu (true = ciemne), [wiersz, kolumna]. Poziom korekcji: 0 L, 1 M, 2 Q, 3 H.
    /// Z <paramref name="podnies"/> poziom rośnie, dopóki kod nie robi się przez to większy.</summary>
    public static bool[,] Utworz(string tekst, int poziom = 1, bool podnies = false)
    {
        if (poziom is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(poziom));
        List<Odcinek> odcinki = new();
        for (int v = 1; v <= 40; v++)
        {
            if (v is 1 or 10 or 27) odcinki = Podziel(tekst, v); // długość liczników zmienia się przy wersjach 10 i 27
            int dlugosc = Dlugosc(odcinki, v);
            if (dlugosc > Miejsce(v, poziom) * 8) continue;
            while (podnies && poziom < 3 && dlugosc <= Miejsce(v, poziom + 1) * 8) poziom++;
            return Rysuj(Slowa(odcinki, v, poziom), v, poziom);
        }
        throw new ArgumentException("QR: za długa treść", nameof(tekst));
    }

    private static int Pojemnosc(int v) // bajty danych i korekcji razem
    {
        int n = 4 * v + 17, a = QrNorma.Srodki(v).Length, m = n * n - 3 * 64 - 31 - 2 * (n - 16);
        if (a > 0) m -= (a * a - 3) * 25 - (a - 2) * 10;
        if (v >= 7) m -= 36;
        return m >> 3;
    }
    private static int Miejsce(int v, int p) => Pojemnosc(v) - QrNorma.Korekcja(v, p) * QrNorma.Bloki(v, p);

    private static void Dodaj(List<bool> bity, int wartosc, int ile)
    {
        while (--ile >= 0) bity.Add((wartosc >> ile & 1) != 0);
    }

    private static Odcinek Kawalek(string s, int tryb)
    {
        var bity = new List<bool>();
        if (tryb == 4)
        {
            var bajty = Encoding.UTF8.GetBytes(s);
            foreach (byte b in bajty) Dodaj(bity, b, 8);
            return new Odcinek(4, bajty.Length, bity);
        }
        int skok = tryb == 1 ? 3 : 2, podstawa = tryb == 1 ? 10 : 45;
        for (int k = 0; k < s.Length; k += skok)
        {
            int ile = Math.Min(skok, s.Length - k), w = 0;
            for (int j = 0; j < ile; j++) w = w * podstawa + QrNorma.Znaki.IndexOf(s[k + j]);
            Dodaj(bity, w, tryb == 1 ? ile * 3 + 1 : ile * 5 + 1);
        }
        return new Odcinek(tryb, s.Length, bity);
    }

    // Podział treści na odcinki tak, by całość była jak najkrótsza.
    // Koszty w szóstych częściach bitu: cyfra 20, duża litera 33, bajt 48.
    private static List<Odcinek> Podziel(string s, int v)
    {
        int[] tryby = { 1, 2, 4 };
        var wynik = new List<Odcinek>();
        var znaki = new List<string>();
        for (int k = 0; k < s.Length; k++)
        {
            int ile = char.IsHighSurrogate(s[k]) && k + 1 < s.Length && char.IsLowSurrogate(s[k + 1]) ? 2 : 1;
            znaki.Add(s.Substring(k, ile));
            k += ile - 1;
        }
        if (znaki.Count == 0) { wynik.Add(Kawalek("", 4)); return wynik; }

        var skad = new int[znaki.Count, 3];
        var koszt = new int[3];
        for (int k = 0; k < znaki.Count; k++)
        {
            string z = znaki[k];
            int nr = z.Length == 1 ? QrNorma.Znaki.IndexOf(z[0]) : -1;
            int[] waga = { nr is >= 0 and < 10 ? 20 : Brak, nr >= 0 ? 33 : Brak, 48 * Encoding.UTF8.GetByteCount(z) };
            var nowy = new[] { Brak, Brak, Brak };
            for (int a = 0; a < 3; a++)
            {
                skad[k, a] = a;
                if (waga[a] == Brak) continue;
                int start = (4 + QrNorma.Licznik(tryby[a], v)) * 6;
                for (int b = 0; b < 3; b++)
                {
                    int c;
                    if (k == 0) { if (a != b) continue; c = start; }
                    else if (koszt[b] >= Brak) continue;
                    else c = a == b ? koszt[b] : (koszt[b] + 5) / 6 * 6 + start;
                    c += waga[a];
                    if (c < nowy[a] || c == nowy[a] && a == b) { nowy[a] = c; skad[k, a] = b; }
                }
            }
            koszt = nowy;
        }
        int tryb = 2;
        for (int b = 1; b >= 0; b--) if ((koszt[b] + 5) / 6 < (koszt[tryb] + 5) / 6) tryb = b;
        for (int k = znaki.Count - 1, koniec = znaki.Count; k >= 0; k--)
        {
            int teraz = tryb;
            tryb = skad[k, tryb];
            if (k > 0 && tryb == teraz) continue;
            wynik.Insert(0, Kawalek(string.Concat(znaki.GetRange(k, koniec - k)), tryby[teraz]));
            koniec = k;
        }
        return wynik;
    }

    private static int Dlugosc(List<Odcinek> odcinki, int v)
    {
        int n = 0;
        foreach (var o in odcinki)
        {
            int l = QrNorma.Licznik(o.Tryb, v);
            if (o.Ile >= 1 << l) return int.MaxValue;
            n += 4 + l + o.Bity.Count;
        }
        return n;
    }

    private static byte[] Slowa(List<Odcinek> odcinki, int v, int p) // uzupełnienie, podział na bloki, korekcja i przeplot
    {
        int miejsce = Miejsce(v, p);
        var bity = new List<bool>(miejsce * 8);
        foreach (var o in odcinki)
        {
            Dodaj(bity, o.Tryb, 4);
            Dodaj(bity, o.Ile, QrNorma.Licznik(o.Tryb, v));
            bity.AddRange(o.Bity);
        }
        Dodaj(bity, 0, Math.Min(4, miejsce * 8 - bity.Count));
        var dane = new byte[miejsce];
        for (int k = 0; k < bity.Count; k++) if (bity[k]) dane[k >> 3] |= (byte)(128 >> (k & 7));
        for (int k = (bity.Count + 7) / 8, nr = 0; k < miejsce; k++, nr++) dane[k] = (byte)(nr % 2 == 0 ? 0xEC : 0x11);

        int bloki = QrNorma.Bloki(v, p), ne = QrNorma.Korekcja(v, p), krotki = miejsce / bloki, dluzsze = miejsce % bloki;
        var gen = new int[ne + 1]; // wielomian tworzący, od najwyższej potęgi
        gen[0] = 1;
        for (int k = 0; k < ne; k++) for (int j = k + 1; j > 0; j--) gen[j] ^= QrNorma.Razy(gen[j - 1], QrNorma.Exp[k]);

        var wynik = new byte[Pojemnosc(v)];
        for (int b = 0, poz = 0; b < bloki; b++)
        {
            int ile = krotki + (b >= bloki - dluzsze ? 1 : 0);
            var reszta = new int[ne];
            for (int k = 0; k < ile; k++)
            {
                int bajt = dane[poz++], f = bajt ^ reszta[0];
                Array.Copy(reszta, 1, reszta, 0, ne - 1);
                reszta[ne - 1] = 0;
                for (int j = 0; j < ne; j++) reszta[j] ^= QrNorma.Razy(gen[j + 1], f);
                wynik[k < krotki ? k * bloki + b : krotki * bloki + b - (bloki - dluzsze)] = (byte)bajt;
            }
            for (int k = 0; k < ne; k++) wynik[miejsce + k * bloki + b] = (byte)reszta[k];
        }
        return wynik;
    }

    private static bool[,] Rysuj(byte[] slowa, int v, int p)
    {
        int n = 4 * v + 17;
        var pole = new bool[n, n];
        var stale = new bool[n, n];
        void Stale(int r, int c, bool ciemne)
        {
            if (r < 0 || c < 0 || r >= n || c >= n) return;
            pole[r, c] = ciemne;
            stale[r, c] = true;
        }
        for (int k = 0; k < n; k++) { Stale(6, k, k % 2 == 0); Stale(k, 6, k % 2 == 0); }
        foreach (var (wr, wc) in new[] { (3, 3), (3, n - 4), (n - 4, 3) })
            for (int r = -4; r <= 4; r++) for (int c = -4; c <= 4; c++) Stale(wr + r, wc + c, Math.Max(Math.Abs(r), Math.Abs(c)) is not (2 or 4));
        var srodki = QrNorma.Srodki(v);
        for (int k = 0; k < srodki.Length; k++) for (int j = 0; j < srodki.Length; j++)
        {
            if (QrNorma.PrzyNarozniku(k, j, srodki.Length)) continue;
            for (int r = -2; r <= 2; r++) for (int c = -2; c <= 2; c++) Stale(srodki[k] + r, srodki[j] + c, Math.Max(Math.Abs(r), Math.Abs(c)) != 1);
        }
        void Format(int maska)
        {
            int f = QrNorma.Format(p switch { 0 => 1, 1 => 0, 2 => 3, _ => 2 }, maska);
            for (int t = 0; t < 15; t++)
            {
                bool b = (f >> t & 1) != 0;
                if (t < 8) { Stale(t < 6 ? t : t + 1, 8, b); Stale(8, n - 1 - t, b); }
                else { Stale(8, t == 8 ? 7 : 14 - t, b); Stale(n - 15 + t, 8, b); }
            }
            Stale(n - 8, 8, true);
        }
        Format(0);
        if (v >= 7)
        {
            int w = QrNorma.Wersja(v);
            for (int k = 0; k < 18; k++) { bool b = (w >> k & 1) != 0; Stale(k / 3, n - 11 + k % 3, b); Stale(n - 11 + k % 3, k / 3, b); }
        }
        // Dane wężykiem od prawego dolnego rogu, po dwie kolumny.
        int bit = 0;
        bool gora = true;
        for (int c = n - 1; c > 0; c -= 2, gora = !gora)
        {
            if (c == 6) c = 5;
            for (int k = 0; k < n; k++) for (int j = 0; j < 2; j++)
            {
                int r = gora ? n - 1 - k : k;
                if (stale[r, c - j]) continue;
                if (bit < slowa.Length * 8) pole[r, c - j] = (slowa[bit >> 3] >> (7 - (bit & 7)) & 1) != 0;
                bit++;
            }
        }
        void Zamaskuj(int m)
        {
            for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) if (!stale[r, c] && QrNorma.Maska(m, r, c)) pole[r, c] ^= true;
        }
        int naj = 0, najKara = int.MaxValue;
        for (int m = 0; m < 8; m++)
        {
            Zamaskuj(m);
            Format(m);
            int kara = Kara(pole, n);
            if (kara < najKara) { najKara = kara; naj = m; }
            Zamaskuj(m);
        }
        Zamaskuj(naj);
        Format(naj);
        return pole;
    }

    private static int Kara(bool[,] pole, int n) // cztery reguły normy: serie, kwadraty 2x2, układ podobny do narożnika, proporcja ciemnych
    {
        int s = 0, ciemne = 0;
        for (int kierunek = 0; kierunek < 2; kierunek++)
            for (int r = 0; r < n; r++)
            {
                int seria = 0, wzor = 0;
                bool poprzednie = false;
                for (int c = 0; c < n; c++)
                {
                    bool e = kierunek == 0 ? pole[r, c] : pole[c, r];
                    if (c > 0 && e == poprzednie) { seria++; if (seria == 5) s += 3; else if (seria > 5) s++; }
                    else { poprzednie = e; seria = 1; }
                    wzor = (wzor << 1 | (e ? 1 : 0)) & 0x7FF;
                    if (c >= 10 && (wzor == 0x5D0 || wzor == 0x05D)) s += 40;
                }
            }
        for (int r = 0; r < n; r++) for (int c = 0; c < n; c++)
        {
            bool e = pole[r, c];
            if (e) ciemne++;
            if (r > 0 && c > 0 && e == pole[r - 1, c] && e == pole[r, c - 1] && e == pole[r - 1, c - 1]) s += 3;
        }
        return s + Math.Abs(ciemne * 20 - n * n * 10) / (n * n) * 10;
    }
}
