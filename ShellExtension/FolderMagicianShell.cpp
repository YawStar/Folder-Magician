// YawStar Folder Magician - Windows 11 modern context menu
// Native x64 IExplorerCommand COM server (loaded by Explorer).
// Menu items launch the main exe with its CLI switches.
#include <windows.h>
#include <shobjidl.h>
#include <shlwapi.h>
#include <string>
#include <vector>
#pragma comment(lib, "ole32.lib")
#pragma comment(lib, "shell32.lib")
#pragma comment(lib, "shlwapi.lib")

static const CLSID CLSID_FolderMagician =
{0x8E4A2C10,0x9B3F,0x4E5A,{0xA1,0xC2,0x59,0x57,0x57,0x53,0x54,0x42}};
static long g_ref = 0;

static std::wstring ExeDir() {
    wchar_t path[MAX_PATH]; HMODULE hm = nullptr;
    GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS |
        GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
        (LPCWSTR)&ExeDir, &hm);
    GetModuleFileNameW(hm, path, MAX_PATH);
    PathRemoveFileSpecW(path); return path;
}
static void Run(const std::wstring& args) {
    std::wstring exe = ExeDir() + L"\\YawStar Folder Magician.exe";
    ShellExecuteW(nullptr, L"open", exe.c_str(), args.c_str(),
                  ExeDir().c_str(), SW_SHOWNORMAL);
}
static std::wstring FirstPath(IShellItemArray* items) {
    if (!items) return L"";
    IShellItem* item = nullptr; std::wstring out;
    if (SUCCEEDED(items->GetItemAt(0, &item)) && item) {
        LPWSTR p = nullptr;
        if (SUCCEEDED(item->GetDisplayName(SIGDN_FILESYSPATH, &p)) && p) {
            out = p; CoTaskMemFree(p);
        }
        item->Release();
    }
    return out;
}

struct Item { const wchar_t* title; int kind; const wchar_t* color; };
static const Item kItems[] = {
    {L"Azure",0,L"Azure"},{L"Black",0,L"Black"},{L"Blue",0,L"Blue"},
    {L"Brown",0,L"Brown"},{L"Gray",0,L"Gray"},{L"Green",0,L"Green"},
    {L"Lemon",0,L"Lemon"},{L"Orange",0,L"Orange"},{L"Pink",0,L"Pink"},
    {L"Red",0,L"Red"},{L"Violet",0,L"Violet"},{L"White",0,L"White"},
    {L"Yellow",0,L"Yellow"},
    {L"Restore Default",1,nullptr},
    {L"Open with YS Folder Magician",2,nullptr},
};

class Command : public IExplorerCommand {
    long ref_ = 1; int index_; // -1 = root
public:
    explicit Command(int i) : index_(i) { InterlockedIncrement(&g_ref); }
    ~Command() { InterlockedDecrement(&g_ref); }
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (riid == IID_IUnknown || riid == IID_IExplorerCommand) {
            *ppv = this; AddRef(); return S_OK;
        }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    IFACEMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&ref_); }
    IFACEMETHODIMP_(ULONG) Release() override {
        long r = InterlockedDecrement(&ref_);
        if (r == 0) delete this; return r;
    }
    IFACEMETHODIMP GetTitle(IShellItemArray*, LPWSTR* name) override {
        const wchar_t* t = index_ < 0 ? L"YS Folder Magician" : kItems[index_].title;
        return SHStrDupW(t, name);
    }
    IFACEMETHODIMP GetIcon(IShellItemArray*, LPWSTR* icon) override {
        std::wstring p;
        if (index_ >= 0 && kItems[index_].kind == 0) {
            wchar_t num[8]; swprintf_s(num, L"%02d", index_);
            p = ExeDir() + L"\\RES ICONS\\Color Folders\\Folder_" + num + L".ico";
        } else if (index_ >= 0 && kItems[index_].kind == 1) {
            p = L"shell32.dll,295";
        } else {
            p = ExeDir() + L"\\YawStar Folder Magician.exe,0";
        }
        return SHStrDupW(p.c_str(), icon);
    }
    IFACEMETHODIMP GetToolTip(IShellItemArray*, LPWSTR* tip) override {
        *tip = nullptr; return E_NOTIMPL;
    }
    IFACEMETHODIMP GetCanonicalName(GUID* guid) override {
        *guid = CLSID_FolderMagician; return S_OK;
    }
    IFACEMETHODIMP GetState(IShellItemArray*, BOOL, EXPCMDSTATE* state) override {
        *state = ECS_ENABLED; return S_OK;
    }
    IFACEMETHODIMP Invoke(IShellItemArray* items, IBindCtx*) override {
        if (index_ < 0) return S_OK;
        std::wstring folder = FirstPath(items);
        if (folder.empty()) return S_OK;
        const Item& it = kItems[index_];
        if (it.kind == 0) {
            // RES ICONS colour pack beside the exe
            wchar_t num[8]; swprintf_s(num, L"%02d", index_);
            std::wstring icon = ExeDir() + L"\\RES ICONS\\Color Folders\\Folder_" + num + L".ico";
            Run(L"--change-icon \"" + folder + L"\" \"" + icon + L"\"");
        } else if (it.kind == 1) {
            Run(L"--restore-default \"" + folder + L"\"");
        } else {
            Run(L"--select-folder \"" + folder + L"\"");
        }
        return S_OK;
    }
    IFACEMETHODIMP GetFlags(EXPCMDFLAGS* flags) override {
        *flags = index_ < 0 ? ECF_HASSUBCOMMANDS : ECF_DEFAULT;
        return S_OK;
    }
    IFACEMETHODIMP EnumSubCommands(IEnumExplorerCommand** ppEnum) override;
};

class EnumCommands : public IEnumExplorerCommand {
    long ref_ = 1; ULONG pos_ = 0;
public:
    EnumCommands() { InterlockedIncrement(&g_ref); }
    ~EnumCommands() { InterlockedDecrement(&g_ref); }
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (riid == IID_IUnknown || riid == IID_IEnumExplorerCommand) {
            *ppv = this; AddRef(); return S_OK;
        }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    IFACEMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&ref_); }
    IFACEMETHODIMP_(ULONG) Release() override {
        long r = InterlockedDecrement(&ref_);
        if (r == 0) delete this; return r;
    }
    IFACEMETHODIMP Next(ULONG celt, IExplorerCommand** cmds, ULONG* fetched) override {
        ULONG total = (ULONG)(sizeof(kItems) / sizeof(kItems[0]));
        ULONG n = 0;
        while (n < celt && pos_ < total) cmds[n++] = new Command((int)pos_++);
        if (fetched) *fetched = n;
        return n == celt ? S_OK : S_FALSE;
    }
    IFACEMETHODIMP Skip(ULONG celt) override { pos_ += celt; return S_OK; }
    IFACEMETHODIMP Reset() override { pos_ = 0; return S_OK; }
    IFACEMETHODIMP Clone(IEnumExplorerCommand** ppEnum) override {
        auto* e = new EnumCommands(); e->pos_ = pos_; *ppEnum = e; return S_OK;
    }
};
IFACEMETHODIMP Command::EnumSubCommands(IEnumExplorerCommand** ppEnum) {
    *ppEnum = new EnumCommands(); return S_OK;
}

class Factory : public IClassFactory {
    long ref_ = 1;
public:
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (riid == IID_IUnknown || riid == IID_IClassFactory) {
            *ppv = this; AddRef(); return S_OK;
        }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    IFACEMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&ref_); }
    IFACEMETHODIMP_(ULONG) Release() override {
        long r = InterlockedDecrement(&ref_);
        if (r == 0) delete this; return r;
    }
    IFACEMETHODIMP CreateInstance(IUnknown* outer, REFIID riid, void** ppv) override {
        if (outer) return CLASS_E_NOAGGREGATION;
        Command* c = new Command(-1);
        HRESULT hr = c->QueryInterface(riid, ppv); c->Release(); return hr;
    }
    IFACEMETHODIMP LockServer(BOOL lock) override {
        if (lock) InterlockedIncrement(&g_ref); else InterlockedDecrement(&g_ref);
        return S_OK;
    }
};

STDAPI DllGetClassObject(REFCLSID rclsid, REFIID riid, void** ppv) {
    if (rclsid != CLSID_FolderMagician) return CLASS_E_CLASSNOTAVAILABLE;
    Factory* f = new Factory();
    HRESULT hr = f->QueryInterface(riid, ppv); f->Release(); return hr;
}
STDAPI DllCanUnloadNow() { return g_ref == 0 ? S_OK : S_FALSE; }
STDAPI DllRegisterServer() { return S_OK; }   // packaged: manifest registers
STDAPI DllUnregisterServer() { return S_OK; }
