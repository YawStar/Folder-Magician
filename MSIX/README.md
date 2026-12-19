# Microsoft Store MSIX ထုတ်နည်း

Inno Setup က မလိုတော့တာ မဟုတ်ပါ — ဖြန့်တဲ့ လမ်းကြောင်း နှစ်ခု ဖြစ်သွားတာပါ။

| Channel | Installer | Context menu | Update |
|---|---|---|---|
| GitHub Releases + WinGet | Inno Setup `.exe` | Classic (Show more options) | App ထဲက Check for Update |
| Microsoft Store | MSIX (ဒီ folder) | **Modern menu** (NanaZip လို) | Store က အလိုအလျောက် |

## အဆင့်ဆင့်

1. **Partner Center** မှာ developer account ဖွင့်ပြီး app နာမည်
   `YawStar Folder Magician` ကို reserve လုပ်ပါ။
2. App management > **App identity** မှာ ပြထားတဲ့
   `Package/Identity/Name` နဲ့ `Package/Identity/Publisher`
   တန်ဖိုးအတိအကျကို ကူးထားပါ။
3. `publish-selfcontained.bat` run ပါ (exe + RES ICONS ထွက်လာမယ်)။
   `publish.bat` ရဲ့ exe က .NET 8 Desktop Runtime (x86) မရှိတဲ့ PC မှာ
   မပွင့်လို့ Store အတွက် သုံးလို့မရပါ — Store package က runtime ကို
   ကိုယ်တိုင် သယ်သွားရပါတယ်။ GitHub/Inno ဘက်ကတော့ 1.5MB exe
   အတိုင်း ဆက်သုံးပါတယ်။
4. `ShellExtension\build-shell.bat` ကို **x64 Native Tools Command
   Prompt for VS** ကနေ run ပါ (`FolderMagicianShell.dll` ထွက်လာမယ်)။
5. MSIX ထုတ်ပါ:

   ```powershell
   .\MSIX\build-msix.ps1 -IdentityName "<Partner Center က Name>" `
       -Publisher "CN=<Partner Center က Publisher>" -Version 1.5.2.32
   ```

6. ထွက်လာတဲ့ `MSIX\YawStarFolderMagician_1.5.2.32_x64.msix` ကို
   Partner Center ရဲ့ Packages အဆင့်မှာ upload တင်ပါ။
   Sign လုပ်စရာ မလိုပါ — Store က sign လုပ်ပေးပါတယ်။

## မှတ်ချက်များ

- Package architecture က **x64** ပါ (shell DLL က 64-bit Explorer
  နဲ့ ကိုက်ရလို့)။ Main exe ကတော့ USkin ကြောင့် **x86** အတိုင်းပဲ
  ဖြစ်ပြီး WOW64 နဲ့ run ပါတယ်။
- MSIX install နေရာက `Program Files\WindowsApps` (ရေးလို့မရ) မို့
  USkinDLL.dll ကို exe ဘေးအစား `%AppData%\YawStar\...\BINS` ထဲ
  တိုက်ရိုက် extract လုပ်အောင် ပြင်ထားပြီးသားပါ။
- Store version မှာ Check for Update နှိပ်ရင် Inno Setup ကို
  download မလုပ်တော့ဘဲ Store က update လုပ်ပေးကြောင်း ပြပါတယ်
  (မဟုတ်ရင် app နှစ်ခု ဖြစ်သွားမှာမို့ပါ)။
- Version တိုးတိုင်း AppInfo.cs / .csproj / installer.iss နဲ့အတူ
  ဒီ script ရဲ့ `-Version` ကိုပါ တူအောင် တိုးပါ။ Store က package
  version ရဲ့ စတုတ္ထအပိုင်းကို သူ့အတွက် သိမ်းထားလို့ 0 ဖြစ်ရပါတယ် —
  script က app version 1.5.2.32 ကို package 1.5.2.32 လို့ အလိုအလျောက်
  ပြောင်းပေးပါတယ် (1.5.2.33 ဆိုရင် 1.5.33.0)။
- Partner Center submission မှာ **Privacy policy URL** လိုပါတယ် —
  data မစုတဲ့ Win32 app တွေအတွက်ပါ လိုတာပါ။ Repo root က
  `PRIVACY.md` ကို GitHub repo မှာ တင်ပြီး အဲဒီ URL (သို့
  yawstardancebox.github.io အောက် page) ကို ထည့်ပါ။
