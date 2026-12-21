// PakerShell.dll – rozszerzenie menu Eksploratora (Windows 11) dla wersji Pakera ze sklepu Microsoft Store (MSIX).
// Rejestrowane przez AppxManifest.xml (desktop4:FileExplorerContextMenus + com:SurrogateServer).
// Pokazuje pozycję „Paker” z podmenu; po kliknięciu uruchamia Paker.exe z listą zaznaczonych plików.
// Copyright (C) 2026 PakerSoft (pakersoft.com). Licencja GNU GPL v3 – patrz LICENSE.txt i NOTICE.md.

#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <shlobj.h>
#include <shobjidl.h>
#include <shlwapi.h>
#include <new>
#include <string>
#include <vector>

#ifdef _MSC_VER
#pragma comment(lib, "user32.lib")
#pragma comment(lib, "gdi32.lib")
#pragma comment(lib, "advapi32.lib")
#pragma comment(lib, "ole32.lib")
#pragma comment(lib, "shell32.lib")
#pragma comment(lib, "shlwapi.lib")
#pragma comment(lib, "uuid.lib")
#endif

// {4C7E5B1A-6F2D-4E3B-9A8C-1D2E3F4A5B6C}
static const CLSID CLSID_PakerCommand = { 0x4c7e5b1a, 0x6f2d, 0x4e3b, { 0x9a, 0x8c, 0x1d, 0x2e, 0x3f, 0x4a, 0x5b, 0x6c } };

// Handler menu przeciągania prawym przyciskiem myszy (Directory\\shellex\\DragDropHandlers) – wersja z instalatora
// {172DD2B2-D04F-4BCA-9099-2E39B656C956}
static const CLSID CLSID_PakerDragMenu = { 0x172dd2b2, 0xd04f, 0x4bca, { 0x90, 0x99, 0x2e, 0x39, 0xb6, 0x56, 0xc9, 0x56 } };

static HMODULE g_module = nullptr;
static LONG g_refs = 0;

// ───────────── teksty (z PakerCore/Lang/*.json) ─────────────
enum Cmd { C_OPEN, C_XTO, C_XHERE, C_XFOLDER, C_TEST, C_ADD, C_ZIP, C_7Z, C_SEND, C_RECV, C_COUNT };
struct LangRow { const wchar_t* code; const wchar_t* t[C_COUNT]; };
// Płaskie pozycje menu Windows 11/10 (wersja ze Sklepu): osobny identyfikator COM dla każdej pozycji,
// {4C7E5B20-6F2D-4E3B-9A8C-1D2E3F4A5B01} … 09; kolejność = kolejność w AppxManifest.xml
static const int kTopCmd[] = { C_ADD, C_ZIP, C_7Z, C_OPEN, C_XHERE, C_XFOLDER, C_TEST, C_SEND, C_RECV };
static const int kTopCount = 9;
static CLSID TopClsid(int i) { return { 0x4c7e5b20, 0x6f2d, 0x4e3b, { 0x9a, 0x8c, 0x1d, 0x2e, 0x3f, 0x4a, 0x5b, (unsigned char)(1 + i) } }; }
static int TopIndexOf(REFCLSID clsid)
{
    for (int i = 0; i < kTopCount; i++) if (clsid == TopClsid(i)) return i;
    return -1;
}

static const LangRow kLangs[] = {
    { L"pl", { L"Otwórz w Pakerze", L"Wypakuj pliki…", L"Wypakuj tutaj", L"Wypakuj do osobnego folderu", L"Testuj archiwum", L"Dodaj do archiwum…", L"Spakuj do ZIP", L"Spakuj do 7z", L"Wyślij przez Paker", L"Odbierz tu przez Paker" } },
    { L"en", { L"Open in Paker", L"Extract files…", L"Extract here", L"Extract to a separate folder", L"Test archive", L"Add to archive…", L"Pack to ZIP", L"Pack to 7z", L"Send via Paker", L"Receive here via Paker" } },
    { L"de", { L"In Paker öffnen", L"Dateien entpacken…", L"Hier entpacken", L"In separaten Ordner entpacken", L"Archiv testen", L"Zum Archiv hinzufügen…", L"Als ZIP packen", L"Als 7z packen", L"Mit Paker senden", L"Hier mit Paker empfangen" } },
    { L"fr", { L"Ouvrir dans Paker", L"Extraire les fichiers…", L"Extraire ici", L"Extraire dans un dossier séparé", L"Tester l'archive", L"Ajouter à l'archive…", L"Compresser en ZIP", L"Compresser en 7z", L"Envoyer avec Paker", L"Recevoir ici avec Paker" } },
    { L"es", { L"Abrir en Paker", L"Extraer archivos…", L"Extraer aquí", L"Extraer en una carpeta aparte", L"Probar archivo", L"Añadir al archivo…", L"Comprimir en ZIP", L"Comprimir en 7z", L"Enviar con Paker", L"Recibir aquí con Paker" } },
    { L"it", { L"Apri in Paker", L"Estrai file…", L"Estrai qui", L"Estrai in una cartella separata", L"Verifica archivio", L"Aggiungi all'archivio…", L"Comprimi in ZIP", L"Comprimi in 7z", L"Invia con Paker", L"Ricevi qui con Paker" } },
    { L"pt", { L"Abrir no Paker", L"Extrair arquivos…", L"Extrair aqui", L"Extrair em uma pasta separada", L"Testar arquivo", L"Adicionar ao arquivo…", L"Compactar em ZIP", L"Compactar em 7z", L"Enviar pelo Paker", L"Receber aqui pelo Paker" } },
    { L"nl", { L"Openen in Paker", L"Bestanden uitpakken…", L"Hier uitpakken", L"Uitpakken naar aparte map", L"Archief testen", L"Toevoegen aan archief…", L"Inpakken als ZIP", L"Inpakken als 7z", L"Versturen via Paker", L"Hier ontvangen via Paker" } },
    { L"cs", { L"Otevřít v Pakeru", L"Rozbalit soubory…", L"Rozbalit sem", L"Rozbalit do samostatné složky", L"Otestovat archiv", L"Přidat do archivu…", L"Zabalit do ZIP", L"Zabalit do 7z", L"Odeslat přes Paker", L"Přijmout sem přes Paker" } },
    { L"sk", { L"Otvoriť v Pakeri", L"Rozbaliť súbory…", L"Rozbaliť sem", L"Rozbaliť do samostatného priečinka", L"Otestovať archív", L"Pridať do archívu…", L"Zabaliť do ZIP", L"Zabaliť do 7z", L"Odoslať cez Paker", L"Prijať sem cez Paker" } },
    { L"uk", { L"Відкрити в Paker", L"Розпакувати файли…", L"Розпакувати тут", L"Розпакувати в окрему папку", L"Перевірити архів", L"Додати до архіву…", L"Запакувати в ZIP", L"Запакувати в 7z", L"Надіслати через Paker", L"Отримати сюди через Paker" } },
    { L"ru", { L"Открыть в Paker", L"Извлечь файлы…", L"Извлечь сюда", L"Извлечь в отдельную папку", L"Проверить архив", L"Добавить в архив…", L"Упаковать в ZIP", L"Упаковать в 7z", L"Отправить через Paker", L"Получить сюда через Paker" } },
    { L"tr", { L"Paker'da aç", L"Dosyaları çıkar…", L"Buraya çıkar", L"Ayrı klasöre çıkar", L"Arşivi test et", L"Arşive ekle…", L"ZIP olarak paketle", L"7z olarak paketle", L"Paker ile gönder", L"Paker ile buraya al" } },
    { L"zh", { L"用 Paker 打开", L"解压文件…", L"解压到此处", L"解压到单独文件夹", L"测试压缩包", L"添加到压缩包…", L"压缩为 ZIP", L"压缩为 7z", L"通过 Paker 发送", L"通过 Paker 接收到此处" } },
};

static const wchar_t* const kArgs[C_COUNT] = {
    L"", L"/extract-to", L"/extract-here", L"/extract-folder", L"/test", L"/add", L"/zip", L"/7z", L"/send", L"/receive"
};

static const wchar_t* const kArchiveExt[] = {
    L".zip", L".rar", L".7z", L".tar", L".tgz", L".tbz2", L".txz", L".gz", L".bz2", L".xz",
    L".zst", L".lz", L".zipx", L".arj", L".001", L".cbz", L".cbr"
};

static const LangRow& CurrentLang()
{
    wchar_t code[16] = L"";
    // język wybrany w Pakerze (Narzędzia → Język)
    DWORD size = sizeof(code);
    if (RegGetValueW(HKEY_CURRENT_USER, L"Software\\Paker\\Settings", L"Language", RRF_RT_REG_SZ, nullptr, code, &size) != ERROR_SUCCESS)
        code[0] = 0;
    if (code[0] == 0 || lstrcmpiW(code, L"auto") == 0)
    {
        wchar_t loc[LOCALE_NAME_MAX_LENGTH] = L"";
        if (GetUserDefaultLocaleName(loc, LOCALE_NAME_MAX_LENGTH) > 0)
        {
            // GetUserDefaultUILanguage daje język interfejsu – ważniejszy niż region
            LANGID ui = GetUserDefaultUILanguage();
            if (LCIDToLocaleName(MAKELCID(ui, SORT_DEFAULT), loc, LOCALE_NAME_MAX_LENGTH, 0) > 0) {}
        }
        lstrcpynW(code, loc, 3);
    }
    for (const auto& r : kLangs)
        if (_wcsnicmp(code, r.code, 2) == 0) return r;
    return kLangs[1]; // angielski
}

static bool IsArchive(const std::wstring& path)
{
    const wchar_t* ext = PathFindExtensionW(path.c_str());
    if (!ext || !*ext) return false;
    for (auto e : kArchiveExt) if (lstrcmpiW(ext, e) == 0) return true;
    return false;
}

static std::vector<std::wstring> GetPaths(IShellItemArray* items)
{
    std::vector<std::wstring> out;
    DWORD n = 0;
    if (!items || FAILED(items->GetCount(&n))) return out;
    for (DWORD i = 0; i < n; i++)
    {
        IShellItem* it = nullptr;
        if (FAILED(items->GetItemAt(i, &it))) continue;
        PWSTR p = nullptr;
        if (SUCCEEDED(it->GetDisplayName(SIGDN_FILESYSPATH, &p)) && p) { out.emplace_back(p); CoTaskMemFree(p); }
        it->Release();
    }
    return out;
}

static std::wstring ModuleDir()
{
    wchar_t buf[MAX_PATH * 2] = L"";
    GetModuleFileNameW(g_module, buf, ARRAYSIZE(buf));
    PathRemoveFileSpecW(buf);
    return buf;
}

static HRESULT Launch(int cmd, const std::vector<std::wstring>& paths, const std::wstring& dest = L"")
{
    // Lista plików w pliku tymczasowym (UTF-8) – bez limitu długości wiersza poleceń.
    wchar_t tmpDir[MAX_PATH] = L"", tmp[MAX_PATH] = L"";
    GetTempPathW(MAX_PATH, tmpDir);
    if (!GetTempFileNameW(tmpDir, L"pkr", 0, tmp)) return HRESULT_FROM_WIN32(GetLastError());
    std::string utf8;
    for (const auto& p : paths)
    {
        int len = WideCharToMultiByte(CP_UTF8, 0, p.c_str(), (int)p.size(), nullptr, 0, nullptr, nullptr);
        std::string s(len, '\0');
        WideCharToMultiByte(CP_UTF8, 0, p.c_str(), (int)p.size(), &s[0], len, nullptr, nullptr);
        utf8 += s; utf8 += "\r\n";
    }
    HANDLE h = CreateFileW(tmp, GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_TEMPORARY, nullptr);
    if (h == INVALID_HANDLE_VALUE) return HRESULT_FROM_WIN32(GetLastError());
    DWORD written = 0;
    WriteFile(h, utf8.data(), (DWORD)utf8.size(), &written, nullptr);
    CloseHandle(h);

    std::wstring exe = ModuleDir() + L"\\Paker.exe";
    std::wstring cl = L"\"" + exe + L"\" ";
    if (kArgs[cmd][0]) { cl += kArgs[cmd]; cl += L" "; }
    cl += L"\"--list="; cl += tmp; cl += L"\"";
    if (!dest.empty()) { cl += L" \"--dest="; cl += dest; cl += L"\""; }

    STARTUPINFOW si = { sizeof(si) };
    PROCESS_INFORMATION pi = {};
    std::vector<wchar_t> mutableCl(cl.begin(), cl.end());
    mutableCl.push_back(0);
    if (!CreateProcessW(exe.c_str(), mutableCl.data(), nullptr, nullptr, FALSE, 0, nullptr, nullptr, &si, &pi))
    {
        DeleteFileW(tmp);
        return HRESULT_FROM_WIN32(GetLastError());
    }
    AllowSetForegroundWindow(pi.dwProcessId);
    CloseHandle(pi.hThread);
    CloseHandle(pi.hProcess);
    return S_OK;
}

// ───────────── polecenia ─────────────
class SubCommand : public IExplorerCommand
{
    LONG m_ref = 1;
    int m_cmd;
public:
    explicit SubCommand(int cmd) : m_cmd(cmd) { InterlockedIncrement(&g_refs); }
    virtual ~SubCommand() { InterlockedDecrement(&g_refs); }

    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IExplorerCommand) { *ppv = static_cast<IExplorerCommand*>(this); AddRef(); return S_OK; }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    IFACEMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&m_ref); }
    IFACEMETHODIMP_(ULONG) Release() override { LONG r = InterlockedDecrement(&m_ref); if (!r) delete this; return r; }

    IFACEMETHODIMP GetTitle(IShellItemArray*, LPWSTR* name) override { return SHStrDupW(CurrentLang().t[m_cmd], name); }
    IFACEMETHODIMP GetIcon(IShellItemArray*, LPWSTR* icon) override
    {
        std::wstring s = ModuleDir() + L"\\Paker.exe,0";
        return SHStrDupW(s.c_str(), icon);
    }
    IFACEMETHODIMP GetToolTip(IShellItemArray*, LPWSTR* tip) override { *tip = nullptr; return E_NOTIMPL; }
    IFACEMETHODIMP GetCanonicalName(GUID* g) override { *g = GUID_NULL; return S_OK; }
    IFACEMETHODIMP GetState(IShellItemArray* items, BOOL, EXPCMDSTATE* state) override
    {
        *state = ECS_ENABLED;
        auto paths = GetPaths(items);
        if (m_cmd == C_SEND) { if (paths.empty()) *state = ECS_HIDDEN; return S_OK; } // pliki, foldery i archiwa
        if (m_cmd == C_RECV) // jeden folder albo tło otwartego folderu (wtedy Eksplorator może nie podać zaznaczenia)
        {
            if (!paths.empty() && (paths.size() != 1 || !PathIsDirectoryW(paths[0].c_str()))) *state = ECS_HIDDEN;
            return S_OK;
        }
        bool archiveCmd = m_cmd <= C_TEST;
        bool anyArchive = false, allArchives = !paths.empty();
        for (auto& p : paths) { bool a = IsArchive(p); anyArchive |= a; allArchives &= a; }
        if (archiveCmd && !anyArchive) *state = ECS_HIDDEN;
        if (m_cmd == C_OPEN && paths.size() != 1) *state = ECS_HIDDEN;
        if (!archiveCmd && allArchives) *state = ECS_HIDDEN; // spakowanego pliku nie pakujemy drugi raz
        return S_OK;
    }
    IFACEMETHODIMP Invoke(IShellItemArray* items, IBindCtx*) override
    {
        auto paths = GetPaths(items);
        if (paths.empty() && m_cmd != C_RECV) return S_OK; // bez folderu – odbiór do ostatnio używanego / Pobranych
        return Launch(m_cmd, paths);
    }
    IFACEMETHODIMP GetFlags(EXPCMDFLAGS* flags) override { *flags = ECF_DEFAULT; return S_OK; }
    IFACEMETHODIMP EnumSubCommands(IEnumExplorerCommand** e) override { *e = nullptr; return E_NOTIMPL; }
};

class SubEnum : public IEnumExplorerCommand
{
    LONG m_ref = 1;
    ULONG m_pos = 0;
public:
    SubEnum() { InterlockedIncrement(&g_refs); }
    virtual ~SubEnum() { InterlockedDecrement(&g_refs); }
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IEnumExplorerCommand) { *ppv = static_cast<IEnumExplorerCommand*>(this); AddRef(); return S_OK; }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    IFACEMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&m_ref); }
    IFACEMETHODIMP_(ULONG) Release() override { LONG r = InterlockedDecrement(&m_ref); if (!r) delete this; return r; }
    IFACEMETHODIMP Next(ULONG celt, IExplorerCommand** out, ULONG* fetched) override
    {
        ULONG n = 0;
        while (n < celt && m_pos < C_COUNT)
        {
            out[n] = new (std::nothrow) SubCommand((int)m_pos++);
            if (!out[n]) break;
            n++;
        }
        if (fetched) *fetched = n;
        return n == celt ? S_OK : S_FALSE;
    }
    IFACEMETHODIMP Skip(ULONG celt) override { m_pos += celt; return m_pos <= C_COUNT ? S_OK : S_FALSE; }
    IFACEMETHODIMP Reset() override { m_pos = 0; return S_OK; }
    IFACEMETHODIMP Clone(IEnumExplorerCommand** e) override { *e = nullptr; return E_NOTIMPL; }
};

class RootCommand : public IExplorerCommand
{
    LONG m_ref = 1;
public:
    RootCommand() { InterlockedIncrement(&g_refs); }
    virtual ~RootCommand() { InterlockedDecrement(&g_refs); }
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IExplorerCommand) { *ppv = static_cast<IExplorerCommand*>(this); AddRef(); return S_OK; }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    IFACEMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&m_ref); }
    IFACEMETHODIMP_(ULONG) Release() override { LONG r = InterlockedDecrement(&m_ref); if (!r) delete this; return r; }
    IFACEMETHODIMP GetTitle(IShellItemArray*, LPWSTR* name) override { return SHStrDupW(L"Paker", name); }
    IFACEMETHODIMP GetIcon(IShellItemArray*, LPWSTR* icon) override
    {
        std::wstring s = ModuleDir() + L"\\Paker.exe,0";
        return SHStrDupW(s.c_str(), icon);
    }
    IFACEMETHODIMP GetToolTip(IShellItemArray*, LPWSTR* tip) override { *tip = nullptr; return E_NOTIMPL; }
    IFACEMETHODIMP GetCanonicalName(GUID* g) override { *g = CLSID_PakerCommand; return S_OK; }
    IFACEMETHODIMP GetState(IShellItemArray*, BOOL, EXPCMDSTATE* state) override { *state = ECS_ENABLED; return S_OK; }
    IFACEMETHODIMP Invoke(IShellItemArray*, IBindCtx*) override { return E_NOTIMPL; }
    IFACEMETHODIMP GetFlags(EXPCMDFLAGS* flags) override { *flags = ECF_HASSUBCOMMANDS; return S_OK; }
    IFACEMETHODIMP EnumSubCommands(IEnumExplorerCommand** e) override
    {
        *e = new (std::nothrow) SubEnum();
        return *e ? S_OK : E_OUTOFMEMORY;
    }
};

// ───────────── menu po przeciągnięciu prawym przyciskiem myszy (klasyczny handler) ─────────────
// Windows dokłada do menu „Kopiuj tutaj / Przenieś tutaj” tylko pozycje z handlerów DragDropHandlers
// (zwykłe wpisy „shell” tu nie działają). Archiwum powstaje w folderze, nad którym puszczono pliki.
class DragMenu : public IShellExtInit, public IContextMenu
{
    LONG m_ref = 1;
    std::wstring m_dest;
    std::vector<std::wstring> m_files;
    HBITMAP m_icon = nullptr;
    static const int kCmds = 3;

    // Ikona Pakera (z Paker.exe) jako bitmapa z kanałem alfa – do pozycji klasycznego menu.
    HBITMAP MakeIcon()
    {
        int sz = GetSystemMetrics(SM_CXSMICON);
        std::wstring exe = ModuleDir() + L"\\Paker.exe";
        HICON ico = nullptr;
        if (ExtractIconExW(exe.c_str(), 0, nullptr, &ico, 1) < 1 || !ico) return nullptr;
        BITMAPINFO bi = {};
        bi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
        bi.bmiHeader.biWidth = sz; bi.bmiHeader.biHeight = -sz;
        bi.bmiHeader.biPlanes = 1; bi.bmiHeader.biBitCount = 32; bi.bmiHeader.biCompression = BI_RGB;
        void* bits = nullptr;
        HDC dc = CreateCompatibleDC(nullptr);
        HBITMAP bmp = CreateDIBSection(dc, &bi, DIB_RGB_COLORS, &bits, nullptr, 0);
        if (bmp)
        {
            HGDIOBJ old = SelectObject(dc, bmp);
            DrawIconEx(dc, 0, 0, ico, sz, sz, 0, nullptr, DI_NORMAL);
            SelectObject(dc, old);
        }
        DeleteDC(dc);
        DestroyIcon(ico);
        return bmp;
    }
    static int CmdAt(UINT i) { return i == 0 ? C_ZIP : (i == 1 ? C_7Z : C_ADD); }
public:
    DragMenu() { InterlockedIncrement(&g_refs); }
    virtual ~DragMenu() { if (m_icon) DeleteObject(m_icon); InterlockedDecrement(&g_refs); }

    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IShellExtInit) { *ppv = static_cast<IShellExtInit*>(this); AddRef(); return S_OK; }
        if (riid == IID_IContextMenu) { *ppv = static_cast<IContextMenu*>(this); AddRef(); return S_OK; }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    IFACEMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&m_ref); }
    IFACEMETHODIMP_(ULONG) Release() override { LONG r = InterlockedDecrement(&m_ref); if (!r) delete this; return r; }

    // pidlFolder = folder docelowy (miejsce upuszczenia), pdtobj = przeciągane pliki
    IFACEMETHODIMP Initialize(PCIDLIST_ABSOLUTE pidlFolder, IDataObject* pdtobj, HKEY) override
    {
        m_dest.clear(); m_files.clear();
        if (!pidlFolder || !pdtobj) return E_INVALIDARG;
        wchar_t folder[MAX_PATH] = L"";
        if (!SHGetPathFromIDListW(pidlFolder, folder) || !folder[0]) return E_INVALIDARG;
        m_dest = folder;

        FORMATETC fmt = { CF_HDROP, nullptr, DVASPECT_CONTENT, -1, TYMED_HGLOBAL };
        STGMEDIUM stg = {};
        if (FAILED(pdtobj->GetData(&fmt, &stg))) return E_INVALIDARG;
        HDROP drop = static_cast<HDROP>(GlobalLock(stg.hGlobal));
        if (drop)
        {
            UINT n = DragQueryFileW(drop, 0xFFFFFFFF, nullptr, 0);
            for (UINT i = 0; i < n; i++)
            {
                UINT len = DragQueryFileW(drop, i, nullptr, 0);
                std::wstring p(len + 1, L'\0');
                DragQueryFileW(drop, i, &p[0], len + 1);
                p.resize(len);
                if (!p.empty()) m_files.push_back(p);
            }
            GlobalUnlock(stg.hGlobal);
        }
        ReleaseStgMedium(&stg);
        return m_files.empty() ? E_INVALIDARG : S_OK;
    }

    IFACEMETHODIMP QueryContextMenu(HMENU menu, UINT index, UINT idFirst, UINT idLast, UINT flags) override
    {
        if ((flags & CMF_DEFAULTONLY) || m_files.empty() || idFirst + kCmds - 1 > idLast)
            return MAKE_HRESULT(SEVERITY_SUCCESS, FACILITY_NULL, 0);
        const LangRow& lang = CurrentLang();
        for (UINT i = 0; i < (UINT)kCmds; i++)
        {
            std::wstring text = L"Paker \x2013 "; // „Paker – …”
            text += lang.t[CmdAt(i)];
            InsertMenuW(menu, index + i, MF_BYPOSITION | MF_STRING, idFirst + i, text.c_str());
            if (!m_icon) m_icon = MakeIcon();
            if (m_icon)
            {
                MENUITEMINFOW mi = { sizeof(mi) };
                mi.fMask = MIIM_BITMAP;
                mi.hbmpItem = m_icon;
                SetMenuItemInfoW(menu, index + i, TRUE, &mi);
            }
        }
        return MAKE_HRESULT(SEVERITY_SUCCESS, FACILITY_NULL, kCmds);
    }

    IFACEMETHODIMP InvokeCommand(CMINVOKECOMMANDINFO* info) override
    {
        if (!info || !IS_INTRESOURCE(info->lpVerb)) return E_INVALIDARG;
        UINT i = LOWORD(info->lpVerb);
        if (i >= (UINT)kCmds || m_files.empty()) return E_INVALIDARG;
        return Launch(CmdAt(i), m_files, m_dest);
    }

    IFACEMETHODIMP GetCommandString(UINT_PTR, UINT, UINT*, CHAR*, UINT) override { return E_NOTIMPL; }
};

class Factory : public IClassFactory
{
    LONG m_ref = 1;
    int m_mode; // -2 = menu przeciągania, -1 = podmenu „Paker” (stare), >= 0 = pozycja kTopCmd[m_mode]
public:
    explicit Factory(int mode) : m_mode(mode) {}
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IClassFactory) { *ppv = static_cast<IClassFactory*>(this); AddRef(); return S_OK; }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    IFACEMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&m_ref); }
    IFACEMETHODIMP_(ULONG) Release() override { LONG r = InterlockedDecrement(&m_ref); if (!r) delete this; return r; }
    IFACEMETHODIMP CreateInstance(IUnknown* outer, REFIID riid, void** ppv) override
    {
        *ppv = nullptr;
        if (outer) return CLASS_E_NOAGGREGATION;
        IUnknown* c = nullptr;
        if (m_mode == -2) c = static_cast<IShellExtInit*>(new (std::nothrow) DragMenu());
        else if (m_mode == -1) c = static_cast<IExplorerCommand*>(new (std::nothrow) RootCommand());
        else c = static_cast<IExplorerCommand*>(new (std::nothrow) SubCommand(kTopCmd[m_mode]));
        if (!c) return E_OUTOFMEMORY;
        HRESULT hr = c->QueryInterface(riid, ppv);
        c->Release();
        return hr;
    }
    IFACEMETHODIMP LockServer(BOOL lock) override { if (lock) InterlockedIncrement(&g_refs); else InterlockedDecrement(&g_refs); return S_OK; }
};

extern "C" BOOL WINAPI DllMain(HINSTANCE h, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH) { g_module = h; DisableThreadLibraryCalls(h); }
    return TRUE;
}

extern "C" HRESULT __stdcall DllGetClassObject(REFCLSID clsid, REFIID riid, void** ppv)
{
    if (!ppv) return E_POINTER;
    *ppv = nullptr;
    int mode = clsid == CLSID_PakerDragMenu ? -2 : (clsid == CLSID_PakerCommand ? -1 : TopIndexOf(clsid));
    if (mode == -1 && clsid != CLSID_PakerCommand) return CLASS_E_CLASSNOTAVAILABLE;
    auto* f = new (std::nothrow) Factory(mode);
    if (!f) return E_OUTOFMEMORY;
    HRESULT hr = f->QueryInterface(riid, ppv);
    f->Release();
    return hr;
}

extern "C" HRESULT __stdcall DllCanUnloadNow() { return g_refs == 0 ? S_OK : S_FALSE; }
