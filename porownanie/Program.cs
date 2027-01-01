using System.Net; using System.Text.Json; using System.Diagnostics; using System.Security.Cryptography; using Paker.Core;
var T = new SortedDictionary<string, int[]>(); var czas = new Dictionary<string, double[]>(); int gorzej = 0;
foreach (var l in File.ReadLines(args[0])) {
  using var j = JsonDocument.Parse(l); var r = j.RootElement; string rodz = r.GetProperty("r").GetString()!; string? s = r.GetProperty("s").GetString(); int w = r.GetProperty("w").GetInt32(), h = r.GetProperty("h").GetInt32();
  var b = File.ReadAllBytes(r.GetProperty("f").GetString()!); var z = Stopwatch.StartNew(); var stary = LanQrStary.DecodeLuma(b, w, h); double ts = z.Elapsed.TotalMilliseconds; z.Restart(); var nowy = LanQrImage.DecodeLuma(b, w, h); double tn = z.Elapsed.TotalMilliseconds;
  if (!T.TryGetValue(rodz, out var t)) { T[rodz] = t = new int[5]; czas[rodz] = new double[3]; } var c = czas[rodz]; c[0] += ts; c[1] += tn; c[2] = Math.Max(c[2], tn);
  t[0]++; if (s != null && stary == s) t[1]++; if (s != null && nowy == s) t[2]++; if (s != null && stary == s && nowy != s) { t[3]++; gorzej++; Console.WriteLine("TYLKO STARY: " + rodz + " " + r.GetProperty("f")); } if (nowy != null && nowy != s) { t[4]++; gorzej++; } }
Console.WriteLine($"{"rodzaj",-13}{"ile",5}{"stary",7}{"nowy",7}{"tylko stary",13}{"zle",5}{"ms stary",10}{"ms nowy",9}{"max",7}");
foreach (var (k, t) in T) Console.WriteLine($"{k,-13}{t[0],5}{t[1],7}{t[2],7}{t[3],13}{t[4],5}{czas[k][0] / t[0],10:F0}{czas[k][1] / t[0],9:F0}{czas[k][2],7:F0}");
// zapis: stary program czyta nowy kod, nowy program czyta stary kod, pola nie sa mniejsze
int kod = 0, mniejsze = 0, zamiana = 0; foreach (int size in new[] { 128, 200, 300, 372, 400, 512, 777, 1024 }) for (int k = 0; k < 120; k++) {
  var ips = Enumerable.Range(0, 1 + k % 4).Select(i => IPAddress.Parse($"{(i % 2 == 0 ? "192.168" : "172.16")}.{RandomNumberGenerator.GetInt32(256)}.{RandomNumberGenerator.GetInt32(1, 255)}"));
  var p = LanQr.Create(ips, RandomNumberGenerator.GetInt32(1024, 65536), Convert.ToHexString(RandomNumberGenerator.GetBytes(16)), DateTime.UtcNow.AddMinutes(9))!; var st = LanQrStary.Render(p, size); var no = LanQrImage.Render(p, size); kod++;
  int Pole(int[] a) { int y = 0; while (Array.IndexOf(a, unchecked((int)0xff000000), y * size, size) < 0) y++; int x0 = Array.IndexOf(a, unchecked((int)0xff000000), y * size, size), x = x0; while (a[x] != -1) x++; return x - x0; }
  if (Pole(no) < Pole(st)) mniejsze++; bool a1 = LanQrStary.DecodeText(no, size, size) == p, a2 = LanQrImage.DecodeText(st, size, size) == p, a0 = LanQrStary.DecodeText(st, size, size) == p; if (!a2 || a0 && !a1) { zamiana++; Console.WriteLine($"ZAMIANA size={size} stary->stary {a0} nowy->stary {a1} stary->nowy {a2}"); } }
Console.WriteLine($"kody {kod}, mniejsze pola {mniejsze}, nieodczytane miedzy wersjami {zamiana}"); if (gorzej + mniejsze + zamiana > 0) Environment.Exit(1);
