// YawStar Folder Magician - Windows 11 modern context menu
// Native x64 IExplorerCommand COM server (loaded by Explorer).
// Structure: four top-level verbs (YS Color/Design/Personal Folders,
//            each with one submenu level) + YS Folder Magician
//            (Restore Default + Open).
// Menu items launch the main exe with its CLI switches.
#include <windows.h>
#include <shobjidl.h>
#include <shlwapi.h>
#include <string>
#include <vector>
#pragma comment(lib, "ole32.lib")
#pragma comment(lib, "shell32.lib")
#pragma comment(lib, "shlwapi.lib")

// Windows 11 modern menu supports only ONE submenu level, so each
// group is its own top-level verb: Color / Design / Personal, plus
// the main verb (Restore Default + Open). Four CLSIDs, one DLL.
static const CLSID kClsids[5] = {
{0x8E4A2C10,0x9B3F,0x4E5A,{0xA1,0xC2,0x59,0x57,0x57,0x53,0x54,0x42}}, // main
{0x8E4A2C10,0x9B3F,0x4E5A,{0xA1,0xC2,0x59,0x57,0x57,0x53,0x54,0x43}}, // Color
{0x8E4A2C10,0x9B3F,0x4E5A,{0xA1,0xC2,0x59,0x57,0x57,0x53,0x54,0x44}}, // Design
{0x8E4A2C10,0x9B3F,0x4E5A,{0xA1,0xC2,0x59,0x57,0x57,0x53,0x54,0x45}}, // Personal
{0x8E4A2C10,0x9B3F,0x4E5A,{0xA1,0xC2,0x59,0x57,0x57,0x53,0x54,0x46}}, // separator
};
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
static std::vector<std::wstring> AllPaths(IShellItemArray* items) {
    std::vector<std::wstring> out;
    if (!items) return out;
    DWORD count = 0; items->GetCount(&count);
    for (DWORD i = 0; i < count; i++) {
        IShellItem* item = nullptr;
        if (SUCCEEDED(items->GetItemAt(i, &item)) && item) {
            LPWSTR p = nullptr;
            if (SUCCEEDED(item->GetDisplayName(SIGDN_FILESYSPATH, &p)) && p) { out.push_back(p); CoTaskMemFree(p); }
            item->Release();
        }
    }
    return out;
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

struct Group { const wchar_t* title; const wchar_t* folder; const wchar_t* const* names; int count; };
static const wchar_t* kColor[] = {L"Azure",L"Black",L"Blue",L"Brown",L"Gray",L"Green",L"Lemon",L"Orange",L"Pink",L"Red",L"Violet",L"White",L"Yellow"};
static const wchar_t* kDesign[] = {L"Sunset",L"Ember",L"Camo",L"Ocean",L"Mint",L"Silver",L"Charcoal",L"Lime",L"Midnight",L"Pearl",L"Grape",L"Gold",L"Carbon"};
static const wchar_t* kPersonal[] = {L"Fonts",L"Recycle",L"Downloads",L"Folder",L"Documents",L"Database",L"Music",L"Pictures",L"People",L"WiFi",L"Globe",L"Settings",L"Tools",L"History",L"Close"};
static const Group kGroups[] = {
    {L"Color",    L"Color Folders",    kColor,    13},
    {L"Design",   L"Design Folders",   kDesign,   13},
    {L"Personal", L"Personal Folders", kPersonal, 15},
};

// node kinds
enum { NODE_ROOT, NODE_GROUP, NODE_LEAF, NODE_RESTORE, NODE_OPEN, NODE_SEPARATOR };

class Command : public IExplorerCommand {
    long ref_ = 1; int kind_; int group_; int index_;
public:
    Command(int kind, int group = -1, int index = -1)
        : kind_(kind), group_(group), index_(index) { InterlockedIncrement(&g_ref); }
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
        const wchar_t* t = kind_ == NODE_SEPARATOR ? L"" : L"YS Folder Magician";
        if (kind_ == NODE_GROUP) { static const wchar_t* gt[3] = {L"Color Folders", L"Design Folders", L"Personal Folders"}; t = gt[group_]; }
        else if (kind_ == NODE_LEAF) t = kGroups[group_].names[index_];
        else if (kind_ == NODE_RESTORE) t = L"Restore Default";
        else if (kind_ == NODE_OPEN) t = L"Open with YS Folder Magician";
        return SHStrDupW(t, name);
    }
    IFACEMETHODIMP GetIcon(IShellItemArray*, LPWSTR* icon) override {
        std::wstring p;
        if (kind_ == NODE_LEAF) {
            wchar_t num[8]; swprintf_s(num, L"%02d", index_);
            p = ExeDir() + L"\\RES ICONS\\" + kGroups[group_].folder +
                L"\\Folder_" + num + L".ico";
        } else if (kind_ == NODE_GROUP) {
            // original mode icons, prettier than Folder_00 of each pack
            static const wchar_t* mi[3] = {L"Color_Icon.ico", L"Design_Icon.ico", L"Personal_Icon.ico"};
            p = ExeDir() + L"\\MenuIcons\\" + mi[group_];
        } else if (kind_ == NODE_RESTORE) {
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
        *guid = kClsids[verb_]; guid->Data4[7] ^= (BYTE)(kind_ * 16 + index_ + group_); return S_OK;
    }
    IFACEMETHODIMP GetState(IShellItemArray*, BOOL, EXPCMDSTATE* state) override {
        *state = ECS_ENABLED; return S_OK;
    }
    IFACEMETHODIMP Invoke(IShellItemArray* items, IBindCtx*) override {
        for (auto& folder : AllPaths(items)) {
        if (kind_ == NODE_LEAF) {
            wchar_t num[8]; swprintf_s(num, L"%02d", index_);
            std::wstring icon = ExeDir() + L"\\RES ICONS\\" +
                kGroups[group_].folder + L"\\Folder_" + num + L".ico";
            Run(L"--change-icon \"" + folder + L"\" \"" + icon + L"\"");
        } else if (kind_ == NODE_RESTORE) {
            Run(L"--restore-default \"" + folder + L"\"");
        } else if (kind_ == NODE_OPEN) {
            Run(L"--select-folder \"" + folder + L"\"");
            break; // open only first
        }
        }
        return S_OK;
    }
    IFACEMETHODIMP GetFlags(EXPCMDFLAGS* flags) override {
        *flags = kind_ == NODE_SEPARATOR ? ECF_ISSEPARATOR
            : (kind_ == NODE_ROOT || kind_ == NODE_GROUP)
            ? ECF_HASSUBCOMMANDS : ECF_DEFAULT;
        return S_OK;
    }
    IFACEMETHODIMP EnumSubCommands(IEnumExplorerCommand** ppEnum) override;
};

class EnumCommands : public IEnumExplorerCommand {
    long ref_ = 1; ULONG pos_ = 0; int parentKind_; int group_;
    ULONG Total() const {
        if (parentKind_ == NODE_ROOT) return 2; // restore + open
        return (ULONG)kGroups[group_].count;
    }
    Command* Make(ULONG i) const {
        if (parentKind_ == NODE_ROOT) {
            if (i == 0) return new Command(NODE_RESTORE);
            return new Command(NODE_OPEN);
        }
        return new Command(NODE_LEAF, group_, (int)i);
    }
public:
    EnumCommands(int parentKind, int group)
        : parentKind_(parentKind), group_(group) { InterlockedIncrement(&g_ref); }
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
        ULONG n = 0;
        while (n < celt && pos_ < Total()) cmds[n++] = Make(pos_++);
        if (fetched) *fetched = n;
        return n == celt ? S_OK : S_FALSE;
    }
    IFACEMETHODIMP Skip(ULONG celt) override { pos_ += celt; return S_OK; }
    IFACEMETHODIMP Reset() override { pos_ = 0; return S_OK; }
    IFACEMETHODIMP Clone(IEnumExplorerCommand** ppEnum) override {
        auto* e = new EnumCommands(parentKind_, group_);
        e->pos_ = pos_; *ppEnum = e; return S_OK;
    }
};
IFACEMETHODIMP Command::EnumSubCommands(IEnumExplorerCommand** ppEnum) {
    *ppEnum = new EnumCommands(kind_, group_); return S_OK;
}

class Factory : public IClassFactory {
    long ref_ = 1; int verb_;
public:
    explicit Factory(int verb) : verb_(verb) {}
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
        Command* c = verb_ == 0 ? new Command(NODE_ROOT) : verb_ == 4 ? new Command(NODE_SEPARATOR) : new Command(NODE_GROUP, verb_ - 1);
        HRESULT hr = c->QueryInterface(riid, ppv); c->Release(); return hr;
    }
    IFACEMETHODIMP LockServer(BOOL lock) override {
        if (lock) InterlockedIncrement(&g_ref); else InterlockedDecrement(&g_ref);
        return S_OK;
    }
};

STDAPI DllGetClassObject(REFCLSID rclsid, REFIID riid, void** ppv) {
    int verb = -1;
    for (int i = 0; i < 5; i++) if (rclsid == kClsids[i]) verb = i;
    if (verb < 0) return CLASS_E_CLASSNOTAVAILABLE;
    Factory* f = new Factory(verb);
    HRESULT hr = f->QueryInterface(riid, ppv); f->Release(); return hr;
}
STDAPI DllCanUnloadNow() { return g_ref == 0 ? S_OK : S_FALSE; }
STDAPI DllRegisterServer() { return S_OK; }   // packaged: manifest registers
STDAPI DllUnregisterServer() { return S_OK; }
