using System.Runtime.InteropServices;
using System.Text;

namespace Paker;

/// <summary>Informacje o środowisku uruchomienia – np. czy Paker działa jako pakiet MSIX ze sklepu Microsoft Store.</summary>
internal static class AppEnv
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, StringBuilder? packageFullName);

    private const int APPMODEL_ERROR_NO_PACKAGE = 15700;

    /// <summary>
    /// True, gdy Paker jest zainstalowany ze sklepu (MSIX). Wtedy menu Eksploratora i skojarzenia plików
    /// zapewnia manifest pakietu, a aktualizacje – sklep, więc własny instalator/aktualizator jest wyłączony.
    /// </summary>
    public static bool IsPackaged { get; } = Detect();

    private static bool Detect()
    {
        try
        {
            int len = 0;
            return GetCurrentPackageFullName(ref len, null) != APPMODEL_ERROR_NO_PACKAGE;
        }
        catch { return false; }
    }
}
