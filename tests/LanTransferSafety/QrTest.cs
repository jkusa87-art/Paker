using Paker.Core;

/// <summary>Własne tworzenie i odczyt QR: wszystkie wersje i poziomy, obrót, perspektywa, szum, uszkodzenia, lustro.</summary>
internal static class QrTest
{
    private static void Check(bool ok, string co) { if (!ok) throw new Exception("QR: " + co); }

    public static void Run(string zaproszenie)
    {
        var los = new Random(18004);
        // Każda wersja 1-40 na każdym poziomie, z cyframi, dużymi literami i bajtami.
        var wersje = new HashSet<int>();
        foreach (string wzor in new[] { "0123456789", "PAKER 2027/", "zażółć gęślą jaźń " })
            for (int poziom = 0; poziom < 4; poziom++)
                for (int dl = 1; dl < 3600; dl += 1 + dl / 9)
                {
                    string tekst = string.Concat(Enumerable.Repeat(wzor, dl / wzor.Length + 1))[..dl];
                    bool[,] kod;
                    try { kod = QrZapis.Utworz(tekst, poziom); } catch (ArgumentException) { break; }
                    int n = kod.GetLength(0);
                    wersje.Add((n - 17) / 4);
                    Check(QrOdczyt.Czytaj(Obraz(kod, 4, out int bok), bok, bok, 20000) == tekst, $"wersja {(n - 17) / 4}, poziom {poziom}, {wzor}");
                }
        Check(wersje.Count == 40, "sprawdzono tylko " + wersje.Count + " wersji");
        foreach (string t in new[] { "", "7", "A", "a", "日本語 😀", "123ABCabc456" })
            Check(QrOdczyt.Czytaj(Obraz(QrZapis.Utworz(t), 5, out int b), b, b, 20000) == t, "treść " + t);

        // Starszy japoński kod (Shift_JIS bez podanej strony kodowej).
        const string jp = "1111111010001001001111111100000101011101100100000110111010011110100010111011011101001011010001011101101110100110010000101110110000010000001110010000011111111010101010101111111000000000111010110000000001000011101000101100000110000110000001010001000100100101111100000010111100101110101100110110100001000000001110100110010111111110011001100101100110001110000110100010000001101111010110110011011010010011100001101001111011111100100000000101011011000100111111111011000001101011001100000100001000110001010010111010000001101111110011011101001010011001010111101110100011001100001010110000010101101000011110011111111001100010011001001";
        var japonski = new bool[25, 25];
        for (int k = 0; k < jp.Length; k++) japonski[k / 25, k % 25] = jp[k] == '1';
        Check(QrOdczyt.Czytaj(Obraz(japonski, 5, out int bj), bj, bj, 20000) == "QR モバイル ﾃﾞｻﾞｲﾝ", "japoński");

        // Kod z ekranu: najmniejsza wersja, margines co najmniej 4 pól.
        foreach (int bok in new[] { 128, 300, 372, 1024 })
        {
            var piksele = LanQrImage.Render(zaproszenie, bok);
            Check(piksele.Length == bok * bok && piksele.All(p => p is -1 or unchecked((int)0xff000000)), "obraz " + bok);
            Check(LanQrImage.DecodeText(piksele, bok, bok) == zaproszenie, "odczyt " + bok);
            Check(LanQrImage.DecodeText(piksele.Select(p => p ^ 0xffffff).ToArray(), bok, bok) == zaproszenie, "jasny na ciemnym " + bok);
            Check(LanQrImage.DecodeText(piksele.Select(p => p == -1 ? 0 : p).ToArray(), bok, bok) == zaproszenie, "przezroczyste tło " + bok);
        }

        // Klatki z kamery: obrót, pochylenie, nierówne światło, szum.
        const int w = 960, h = 720;
        var pola = QrZapis.Utworz(zaproszenie, 0, podnies: true);
        for (int proba = 0; proba < 60; proba++)
        {
            double kat = proba * 6 * Math.PI / 180, pole = 5 + proba % 5, px = (los.NextDouble() - 0.5) * 0.0012, py = (los.NextDouble() - 0.5) * 0.0012;
            bool lustro = proba % 7 == 3;
            Check(QrOdczyt.Czytaj(Klatka(pola, w, h, kat, pole, px, py, lustro, los), w, h, 20000) == zaproszenie, "klatka " + proba);
        }

        // Mora ze zdjęcia ekranu: tysiące fałszywych narożników nie mogą zatrzymać programu.
        var mora = Klatka(pola, w, h, 0.3, 7, 0, 0, false, los);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) mora[y * w + x] = (byte)Math.Clamp(mora[y * w + x] + 45 * Math.Sin(x * 2.1 + y * 0.07) * Math.Sin(y * 2.3), 0, 255);
        var zegar = System.Diagnostics.Stopwatch.StartNew();
        Check(QrOdczyt.Czytaj(mora, w, h) == zaproszenie, "mora");
        Check(zegar.ElapsedMilliseconds < 4000, "mora: " + zegar.ElapsedMilliseconds + " ms");

        // Uszkodzenia, które norma każe naprawić (poziom H: plama na środku).
        var mocny = QrZapis.Utworz(zaproszenie, 3);
        int m = mocny.GetLength(0), plama = m / 5;
        for (int r = 0; r < plama; r++) for (int c = 0; c < plama; c++) mocny[m / 2 - plama / 2 + r, m / 2 - plama / 2 + c] = true;
        Check(QrOdczyt.Czytaj(Obraz(mocny, 6, out int bm), bm, bm, 20000) == zaproszenie, "zaplamiony kod");

        // Bez kodu nic nie może zostać odczytane.
        for (int proba = 0; proba < 10; proba++)
        {
            var szum = new byte[w * h];
            int ziarno = 1 + proba * 2;
            var kratki = new byte[(w / ziarno + 1) * (h / ziarno + 1)];
            los.NextBytes(kratki);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) szum[y * w + x] = kratki[y / ziarno * (w / ziarno + 1) + x / ziarno];
            Check(QrOdczyt.Czytaj(szum, w, h) == null, "odczyt z szumu");
        }
        Console.WriteLine("QR: OK");
    }

    private static byte[] Obraz(bool[,] kod, int pole, out int bok)
    {
        int n = kod.GetLength(0);
        bok = (n + 8) * pole;
        var o = new byte[bok * bok];
        Array.Fill(o, (byte)255);
        for (int y = 0; y < n * pole; y++) for (int x = 0; x < n * pole; x++) if (kod[y / pole, x / pole]) o[(y + 4 * pole) * bok + x + 4 * pole] = 0;
        return o;
    }

    private static byte[] Klatka(bool[,] kod, int w, int h, double kat, double pole, double px, double py, bool lustro, Random los)
    {
        int n = kod.GetLength(0);
        double cos = Math.Cos(kat), sin = Math.Sin(kat);
        var o = new byte[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            double suma = 0;
            for (int k = 0; k < 4; k++)
            {
                double dx = x + (k % 2 + 0.5) / 2 - w / 2.0, dy = y + (k / 2 + 0.5) / 2 - h / 2.0, d = 1 + px * dx + py * dy;
                dx /= d * pole; dy /= d * pole;
                double u = dx * cos + dy * sin + n / 2.0, v = -dx * sin + dy * cos + n / 2.0;
                if (lustro) u = n - u;
                int c = (int)Math.Floor(u), r = (int)Math.Floor(v);
                suma += r >= 0 && c >= 0 && r < n && c < n && kod[r, c] ? 30 : r >= -4 && c >= -4 && r < n + 4 && c < n + 4 ? 225 : 120;
            }
            o[y * w + x] = (byte)Math.Clamp(suma / 4 * (0.6 + 0.4 * x / w) + los.Next(-12, 13), 0, 255);
        }
        return o;
    }
}
