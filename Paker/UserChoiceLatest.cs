using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Security.Cryptography;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Paker;

/// <summary>
/// Ustawienie domyślnego programu w nowym schemacie Windows „UserChoiceLatest” (HashVersion=1) –
/// tak jak robi to Bandizip. Podpis liczy sama funkcja Windows z systemowego pliku
/// Windows.Internal.OpenWithHost.dll (wywoływana przez wskaźnik), więc wynik jest poprawny.
/// EKSPERYMENTALNE: gdy funkcji nie da się pewnie znaleźć, metoda nic nie robi i zwraca false
/// (Paker spada wtedy do metody z Ustawieniami – bez awarii).
/// </summary>
internal static class UserChoiceLatest
{
    private static readonly MD5 md5 = MD5.Create();

    private static readonly string[] Valid =
    {
        "Copyright (C) Microsoft. All rights reserved {3822B7CA-C2F4-4889-B8CC-4CE39A8FB81C}",
        "Copyright (C) Microsoft. All rights reserved {D185E0A1-E265-4724-AA21-3A17B038D72E}",
        "Copyright (C) Microsoft. All rights reserved {97B6BCF4-C367-4577-95BE-73BD3053A5E0}",
    };
    private static readonly int[][] Orders = { new[] { 4, 0, 3, 5, 2, 1 }, new[] { 4, 3, 0, 1, 5, 2 }, new[] { 1, 3, 4, 0, 5, 2 } };

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr LoadLibrary(string f);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool FileTimeToSystemTime(ref long ft, out SYSTEMTIME st);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SystemTimeToFileTime(ref SYSTEMTIME st, out long ft);
    [DllImport("advapi32.dll")] private static extern int RegQueryInfoKey(SafeRegistryHandle h, StringBuilder? c, IntPtr cc, IntPtr r, IntPtr sk, IntPtr msk, IntPtr mc, IntPtr v, IntPtr mvn, IntPtr mvl, IntPtr sd, out long ft);

    [StructLayout(LayoutKind.Sequential)] private struct SYSTEMTIME { public ushort y, mo, dow, d, h, mi, s, ms; }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    private delegate void HashThing1Func(string input, int length, IntPtr outp);

    /// <summary>Czy na tym koncie obowiązuje nowy schemat (stary UserChoice jest ignorowany).</summary>
    public static bool IsActive()
    {
        try
        {
            var sid = System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value;
            if (sid == null) return false;
            using var k = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\SystemProtectedUserData\{sid}\AnyoneRead\AppDefaults");
            return k?.GetValue("HashVersion") is int v && v == 1;
        }
        catch { return false; }
    }

    /// <summary>Ustawia Pakera domyślnym dla rozszerzenia w schemacie UserChoiceLatest. True = udało się.</summary>
    public static bool Set(string ext, string progId)
    {
        try
        {
            string dll = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "Windows.Internal.OpenWithHost.dll");
            if (!File.Exists(dll)) return false;
            byte[] d = File.ReadAllBytes(dll);
            int off = FindFunc(d);
            if (off < 0) return false; // nie znaleziono pewnie – nie ryzykujemy wywołania
            IntPtr baseAddr = LoadLibrary(dll);
            if (baseAddr == IntPtr.Zero) return false;
            var fn = Marshal.GetDelegateForFunctionPointer<HashThing1Func>(new IntPtr(baseAddr.ToInt64() + off));

            var sid = System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value;
            string machineId;
            using (var mk = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\SQMClient")) machineId = mk?.GetValue("MachineId") as string;
            if (sid == null || string.IsNullOrEmpty(machineId)) return false;

            // usuń stary UserChoice, jeśli był
            try { using var fe = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext, true); fe?.DeleteSubKeyTree("UserChoice", false); } catch { }

            string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\UserChoiceLatest";
            using var ucl = Registry.CurrentUser.CreateSubKey(keyPath);
            using var pk = ucl.CreateSubKey("ProgId");
            pk.SetValue("ProgId", progId, RegistryValueKind.String);
            pk.Flush();

            long ftRaw = KeyTime(pk);
            FileTimeToSystemTime(ref ftRaw, out var st);
            SystemTimeToFileTime(ref st, out long ft);
            string hex = ((((ft >> 32) & 0xFFFFFFFFL).ToString("X8")) + ((ft & 0xFFFFFFFFL).ToString("X8"))).ToLowerInvariant();

            string hash = Compute(fn, sid, machineId, ext, progId, hex);
            if (hash == null) return false;
            ucl.SetValue("Hash", hash, RegistryValueKind.String);
            ucl.Flush();
            return true;
        }
        catch { return false; }
    }

    private static long KeyTime(RegistryKey key)
    {
        if (RegQueryInfoKey(key.Handle, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out long ft) == 0) return ft;
        return DateTime.UtcNow.ToFileTimeUtc();
    }

    private static string Compute(HashThing1Func fn, string sid, string midFull, string ext, string progId, string hex)
    {
        var mid = midFull.TrimStart('{').TrimEnd('}');
        uint mh = (uint)(mid[mid.Length - 1] % 3);
        string[] p = { ext, sid, progId, hex, Valid[mh], mid };
        var order = Orders[mh];
        string hs = "";
        for (int i = 0; i < 6; i++) hs += p[order[i]];
        hs = hs.ToLowerInvariant();
        IntPtr outp = Marshal.AllocHGlobal(24);
        try
        {
            Marshal.WriteInt64(outp, 0, 0); Marshal.WriteInt64(outp, 8, -1); Marshal.WriteInt64(outp, 16, -1);
            fn(hs, hs.Length, outp);
            IntPtr pbytes = Marshal.ReadIntPtr(outp, 0);
            if (pbytes == IntPtr.Zero) return null;
            long len = Marshal.ReadInt64(outp, 8);
            byte[] hb = new byte[hs.Length + 8];
            Marshal.Copy(pbytes, hb, 0, hs.Length + 8);
            long bl = len == -1 ? GetByteLen(hb) : len;
            int hashByteLen = (int)(bl * 2) + 2;
            byte[] slice = new byte[hashByteLen];
            Array.Copy(hb, slice, Math.Min(hashByteLen, hb.Length));
            return GetHash(slice, hashByteLen);
        }
        finally { Marshal.FreeHGlobal(outp); }
    }

    private static long GetByteLen(byte[] b) { if (b[0] == 0) return 0; long i = -1; do { i++; } while (b[i * 2] != 0 || b[i * 2 + 1] != 0); return i; }

    private static int FindFunc(byte[] d)
    {
        byte[] pro = { 0x48, 0x89, 0x5c, 0x24, 0x08, 0x55, 0x56, 0x57, 0x41, 0x54, 0x41, 0x55, 0x41, 0x56, 0x41, 0x57, 0x48, 0x8d };
        byte[] sub = { 0xac, 0x24, 0x90, 0xd8, 0xff, 0xff };
        int found = -1, count = 0;
        for (int i = 0; i + pro.Length < d.Length; i++)
        {
            bool ok = true; for (int j = 0; j < pro.Length; j++) if (d[i + j] != pro[j]) { ok = false; break; }
            if (!ok) continue;
            bool hasSub = false;
            for (int k = i; k < Math.Min(d.Length - sub.Length, i + 600); k++) { bool s = true; for (int j = 0; j < sub.Length; j++) if (d[k + j] != sub[j]) { s = false; break; } if (s) { hasSub = true; break; } }
            if (hasSub) { found = i; count++; }
        }
        return count == 1 ? found : -1; // tylko gdy dokładnie jedno trafienie
    }

        public static string GetHash(byte[] bytesBaseInfo, int lengthBase)
        {
            // Helper methods
            int ShiftRight(long value, int count)
            {
                int iValue = (int)value;
                if ((iValue & 0x80000000) != 0)
                {
                    return (int)unchecked((iValue >> count) ^ 0xFFFF0000);
                }
                else
                {
                    return iValue >> count;
                }
            }

            int GetLong(byte[] bytes, int index = 0)
            {
                return BitConverter.ToInt32(bytes, index);
            }

            // Compute MD5 hash of bytesBaseInfo
            byte[] bytesMD5 = md5.ComputeHash(bytesBaseInfo);

            bool condition = ((lengthBase & 4) <= 1);
            int length = (condition ? 1 : 0) + (lengthBase >> 2) - 1;
            string hash = "";

            if (length > 1)
            {
                // Initialize variables
                int PDATA = 0;
                int CACHE = 0;
                int COUNTER = 0;
                int INDEX = 0;
                int H1 = 0;
                int H2 = 0;
                int OUTHASH1 = 0;
                int OUTHASH2 = 0;
                int M0 = 0;
                int M1 = 0;
                int M2 = 0;
                int M3 = 0;
                int M4 = 0;
                int M5 = 0;
                int M6 = 0;
                int M7 = 0;
                int M8 = 0;
                int M9 = 0;
                int M10 = 0;
                int M11 = 0;
                // First pass
                H1 = unchecked((GetLong(bytesMD5) | 1) + 0x69FB0000);
                H2 = unchecked((GetLong(bytesMD5, 4) | 1) + 0x13DB0000);
                INDEX = ShiftRight((length - 2), 1);
                COUNTER = INDEX + 1;

                while (COUNTER > 0) unchecked
                    {
                        M0 = GetLong(bytesBaseInfo, PDATA) + OUTHASH1;
                        M1 = GetLong(bytesBaseInfo, PDATA + 4);
                        PDATA += 8;
                        M3 = (H1 * M0) - (0x10FA9605 * ShiftRight(M0, 16));
                        M4 = (0x79F8A395 * M3) + (0x689B6B9F * ShiftRight(M3, 16));
                        M5 = ((int)0xEA970001 * M4) - (0x3C101569 * ShiftRight(M4, 16));
                        M6 = (M5) + (M1);
                        M10 = (H2 * M6) - (0x3CE8EC25 * ShiftRight(M6, 16));
                        M11 = (0x59C3AF2D * M10) - (0x2232E0F1 * ShiftRight(M10, 16));
                        OUTHASH1 = (0x1EC90001 * M11) + (0x35BD1EC9 * ShiftRight(M11, 16));
                        M8 = CACHE + M5;
                        OUTHASH2 = OUTHASH1 + M8;
                        CACHE = OUTHASH2;
                        COUNTER--;
                    }

                byte[] outHash = new byte[16];
                byte[] buffer = BitConverter.GetBytes((int)OUTHASH1);
                Array.Copy(buffer, 0, outHash, 0, buffer.Length);
                buffer = BitConverter.GetBytes((int)OUTHASH2);
                Array.Copy(buffer, 0, outHash, 4, buffer.Length);

                // Second pass
                CACHE = 0;
                OUTHASH1 = 0;
                PDATA = 0;
                H1 = unchecked(GetLong(bytesMD5) | 1);
                H2 = unchecked(GetLong(bytesMD5, 4) | 1);
                INDEX = ShiftRight((length - 2), 1);
                COUNTER = INDEX + 1;


                while (COUNTER > 0) unchecked
                    {
                        M0 = ((GetLong(bytesBaseInfo, PDATA) + OUTHASH1));
                        PDATA += 8;
                        M1 = M0 * H1;
                        M2 = ((int)0xB1110000 * M1) - (0x30674EEF * ShiftRight(M1, 16));
                        M3 = (0x5B9F0000 * M2) - (0x78F7A461 * ShiftRight(M2, 16));
                        M4 = (0x12CEB96D * ShiftRight(M3, 16)) - (0x46930000 * M3);
                        M5 = (0x1D830000 * M4) + (0x257E1D83 * ShiftRight(M4, 16));
                        M6 = H2 * (M5 + GetLong(bytesBaseInfo, PDATA - 4));
                        M7 = (0x16F50000 * M6) - (0x5D8BE90B * ShiftRight(M6, 16));
                        M8 = ((int)0x96FF0000 * M7) - (0x2C7C6901 * ShiftRight(M7, 16));
                        M9 = (0x2B890000 * M8) + (0x7C932B89 * ShiftRight(M8, 16));
                        OUTHASH1 = ((int)0x9F690000 * M9) - (0x405B6097 * ShiftRight(M9, 16));
                        OUTHASH2 = OUTHASH1 + CACHE + M5;
                        CACHE = OUTHASH2;
                        COUNTER--;
                    }

                buffer = BitConverter.GetBytes(OUTHASH1);
                Array.Copy(buffer, 0, outHash, 8, buffer.Length);
                buffer = BitConverter.GetBytes(OUTHASH2);
                Array.Copy(buffer, 0, outHash, 12, buffer.Length);

                // Final processing
                byte[] outHashBase = new byte[8];
                int hashValue1 = unchecked(GetLong(outHash, 8) ^ GetLong(outHash, 0));
                int hashValue2 = unchecked(GetLong(outHash, 12) ^ GetLong(outHash, 4));

                buffer = BitConverter.GetBytes(hashValue1);
                Array.Copy(buffer, 0, outHashBase, 0, buffer.Length);
                buffer = BitConverter.GetBytes(hashValue2);
                Array.Copy(buffer, 0, outHashBase, 4, buffer.Length);

                hash = Convert.ToBase64String(outHashBase);
            }

            return hash;
        }
}
