namespace Paker.Core;

/// <summary>Wspólne tabele i działania kodu QR według normy ISO/IEC 18004 (ten sam układ co wspolne/paker-qr.js na pakersoft.com).</summary>
internal static class QrNorma
{
    internal const string Znaki = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    // Bajty korekcji na blok i liczba bloków. Kolejno wersje 1-40, a w każdej poziomy L, M, Q, H.
    private static readonly byte[] KorekcjaTab =
    {
        7, 10, 13, 17, 10, 16, 22, 28, 15, 26, 18, 22, 20, 18, 26, 16, 26, 24, 18, 22, 18, 16, 24, 28, 20, 18, 18, 26, 24, 22, 22, 26, 30, 22, 20, 24, 18, 26, 24, 28,
        20, 30, 28, 24, 24, 22, 26, 28, 26, 22, 24, 22, 30, 24, 20, 24, 22, 24, 30, 24, 24, 28, 24, 30, 28, 28, 28, 28, 30, 26, 28, 28, 28, 26, 26, 26, 28, 26, 30, 28,
        28, 26, 28, 30, 28, 28, 30, 24, 30, 28, 30, 30, 30, 28, 30, 30, 26, 28, 30, 30, 28, 28, 28, 30, 30, 28, 30, 30, 30, 28, 30, 30, 30, 28, 30, 30, 30, 28, 30, 30,
        30, 28, 30, 30, 30, 28, 30, 30, 30, 28, 30, 30, 30, 28, 30, 30, 30, 28, 30, 30, 30, 28, 30, 30, 30, 28, 30, 30, 30, 28, 30, 30, 30, 28, 30, 30, 30, 28, 30, 30
    };
    private static readonly byte[] BlokiTab =
    {
        1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2, 2, 1, 2, 2, 4, 1, 2, 4, 4, 2, 4, 4, 4, 2, 4, 6, 5, 2, 4, 6, 6, 2, 5, 8, 8, 4, 5, 8, 8,
        4, 5, 8, 11, 4, 8, 10, 11, 4, 9, 12, 16, 4, 9, 16, 16, 6, 10, 12, 18, 6, 10, 17, 16, 6, 11, 16, 19, 6, 13, 18, 21, 7, 14, 21, 25, 8, 16, 20, 25,
        8, 17, 23, 25, 9, 17, 23, 34, 9, 18, 25, 30, 10, 20, 27, 32, 12, 21, 29, 35, 12, 23, 34, 37, 12, 25, 34, 40, 13, 26, 35, 42, 14, 28, 38, 45, 15, 29, 40, 48,
        16, 31, 43, 51, 17, 33, 45, 54, 18, 35, 48, 57, 19, 37, 51, 60, 19, 38, 53, 63, 20, 40, 56, 66, 21, 43, 59, 70, 22, 45, 62, 74, 24, 47, 65, 77, 25, 49, 68, 81
    };
    internal static int Korekcja(int wersja, int poziom) => KorekcjaTab[(wersja - 1) * 4 + poziom];
    internal static int Bloki(int wersja, int poziom) => BlokiTab[(wersja - 1) * 4 + poziom];

    // Ciało GF(256) z wielomianem 0x11D; potęgi zapisane dwa razy, żeby nie liczyć reszty z 255.
    internal static readonly int[] Exp = new int[510], Log = new int[256];
    static QrNorma()
    {
        for (int i = 0, x = 1; i < 255; i++)
        {
            Exp[i] = Exp[i + 255] = x;
            Log[x] = i;
            x <<= 1;
            if (x > 255) x ^= 0x11D;
        }
    }
    internal static int Razy(int a, int b) => a == 0 || b == 0 ? 0 : Exp[Log[a] + Log[b]];

    /// <summary>Współrzędne środków wzorów wyrównujących.</summary>
    internal static int[] Srodki(int wersja)
    {
        if (wersja == 1) return Array.Empty<int>();
        int ile = wersja / 7 + 2, ostatni = 4 * wersja + 10, dzielnik = 2 * ile - 2;
        int krok = wersja == 32 ? 26 : (ostatni - 6 + dzielnik - 1) / dzielnik * 2;
        var r = new int[ile];
        r[0] = 6;
        for (int k = 1; k < ile; k++) r[k] = ostatni - (ile - 1 - k) * krok;
        return r;
    }

    /// <summary>Czy w tym miejscu siatki nie ma wzoru wyrównującego, bo stoi tam narożnik.</summary>
    internal static bool PrzyNarozniku(int wiersz, int kolumna, int ile)
        => wiersz == 0 && (kolumna == 0 || kolumna == ile - 1) || wiersz == ile - 1 && kolumna == 0;

    /// <summary>Długość pola z liczbą znaków; tryb: 1 cyfry, 2 duże litery, 4 bajty, 8 kanji.</summary>
    internal static int Licznik(int tryb, int wersja)
    {
        int z = wersja < 10 ? 0 : wersja < 27 ? 1 : 2;
        return tryb switch { 1 => 10 + 2 * z, 2 => 9 + 2 * z, 4 => z == 0 ? 8 : 16, _ => 8 + 2 * z };
    }

    internal static int Bch(int dane, int ile, int wielomian)
    {
        int r = dane << ile;
        for (int n = 31; n >= ile; n--) if ((r >> n & 1) != 0) r ^= wielomian << (n - ile);
        return dane << ile | r;
    }
    internal static int Format(int bityPoziomu, int maska) => Bch(bityPoziomu << 3 | maska, 10, 0x537) ^ 0x5412;
    internal static int Wersja(int wersja) => Bch(wersja, 12, 0x1F25);

    internal static bool Maska(int m, int r, int c) => m switch
    {
        0 => (r + c) % 2 == 0,
        1 => r % 2 == 0,
        2 => c % 3 == 0,
        3 => (r + c) % 3 == 0,
        4 => (r / 2 + c / 3) % 2 == 0,
        5 => r * c % 6 == 0,
        6 => (r * c % 2 + r * c % 3) % 2 == 0,
        _ => ((r + c) % 2 + r * c % 3) % 2 == 0
    };
}
