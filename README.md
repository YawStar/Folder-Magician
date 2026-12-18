# YawStar Folder Magician — C# Edition

AutoIt (`YawStar_Folder_Magician_v1.5.2.31.au3`, 4,196 lines) ကို C# / .NET 8 WinForms နဲ့
အစကနေ ပြန်ရေးထားတဲ့ version ပါ။ UI က screenshot ၄ ပုံထဲကအတိုင်း 495×437 dark theme,
control နေရာတွေ အတိအကျ ယူထားပါတယ်။

## Build လုပ်နည်း (Windows)

.NET 8 SDK ရှိရင်:

```bat
build.bat        :: Debug build + run
publish.bat      :: Release single-file exe ထုတ်မယ် (publish\ folder ထဲ)
```

သို့မဟုတ် Visual Studio 2022 မှာ `FolderMagician\FolderMagician.csproj` ကို ဖွင့်ပြီး F5 နှိပ်ပါ။
(Exe နာမည်က `YawStar Folder Magician.exe`, version 1.5.2.32)

## ပါဝင်တဲ့ feature တွေ (AutoIt version နဲ့ တူအောင်)

| AutoIt | C# |
|---|---|
| Folder Location + Browse + drag & drop | ✅ |
| Preview (136×136) | ✅ |
| Custom Icon (.ico browse / drag) | ✅ |
| Choose (CPL, DLL, EXE, ICL, OCX) — 42 ခု list + Windows icon picker (shell32 #62) | ✅ |
| Custom Image → icon ပြောင်း | ✅ (Magic Wand/ImageMagick မလိုတော့ဘူး, GDI+ နဲ့ multi-size .ico) |
| Color Folders 13 ခု (Azure … Yellow) + Custom Color (HSL editor) | ✅ |
| Design Folders 13 ခု + More (MoreDesign_Icons.icl / icon library) | ✅ |
| Personal Folders 15 ခု + Templates 8 ခု | ✅ (GDI+ compositing) |
| InfoTip / Folder Name / CLSID Name (preset list အပါအဝင်) | ✅ |
| Apply / Restore Default / Don't show message | ✅ |
| Menu: Rebuild shell icon cache, Explorer Context Menu Install/Uninstall, Folder Name, CLSID Name, GDI Magic Wand [Comming soon!] | ✅ |
| About (version, release date, links, သဘောတူညီချက်) | ✅ |
| Registry settings `HKCU\SOFTWARE\YawStar\YawStar Folder Magician` (value နာမည်တွေ အတူတူ) | ✅ |
| CLI: `--select-folder`, `--change-icon`, `--restore-default` | ✅ (+ `--install-context-menu`, `--uninstall-context-menu`) |
| Title animation (`_GUIEnhanceAnimateTitle($frm_Main, $App_Name)`) | ✅ GUIEnhance.au3 ကို အတိအကျ port လုပ်ထားတယ် (`GuiEnhance.cs`)။ Default SLIDE type: "Y" က caption ညာဘက်ကနေ space 100 လုံး လျော့သွားရင်း slide ဝင်လာပြီး title က စာလုံးတစ်လုံးချင်း Sleep(5) နဲ့ တည်ဆောက်သွားတယ်။ DROP / BLINK type တွေလည်း port လုပ်ထားတယ် |
| Single instance (`_Singleton` — နှစ်ခု ဖွင့်လို့မရ) | ✅ ဒုတိယအကြိမ် ဖွင့်ရင် ရှိပြီးသား window ကို ရှေ့ထုတ်ပေးပြီး `--select-folder` ပါလာရင် အဲဒီ folder ကို load လုပ်ပေးတယ်။ Silent CLI (`--change-icon` စသည်) ကတော့ GUI ဖွင့်ထားလည်း အလုပ်လုပ်တယ် |
| မူရင်း icon တွေ (Main / Custom / Color / Design / Personal) | ✅ `Resources\*.ico` အဖြစ် exe ထဲ embed လုပ်ထားတယ်။ Exe icon, window icon, mode button ၄ ခု, About logo အားလုံး မူရင်းအတိုင်း |
| Default Theme (USkinLibrary + `Default.dll`) | ✅ `Default.dll` က တကယ်တော့ `ConcaveD.msstyles` skin ပါ။ `USkinDLL.au3` ထဲ embed လုပ်ထားတဲ့ USkin engine (USkinDLL.dll) ကို ထုတ်ပြီး skin နဲ့အတူ exe ထဲ embed လုပ်ထားတယ်။ ပထမအကြိမ် run ရင် `%AppData%\YawStar\...\BINS\` ထဲ extract လုပ်ပြီး `_USkin_Init` ခေါ်တယ်။ Exe ဘေးမှာ `Default.dll`/`Default.msstyles` ထားရင် အဲဒါကို ဦးစားပေး သုံးတယ် (မူရင်းအတိုင်း) |
| Skin ပြောင်းတာ (`_USkin_LoadSkin`) | ✅ Menu → Load Skin (.msstyles)... / Restore Default Skin |
| DarkGUI (`_GUISetDarkTheme` + `_GUICtrlAllSetDarkTheme`) | ✅ GUIDarkMode.au3 / WinAPIThemeEx.au3 ကို C# port လုပ်ထားတယ် — SetPreferredAppMode(ForceDark), dark title bar, control တိုင်းကို AllowDarkModeForWindow + SetWindowTheme (Button=Explorer, Edit/ComboBox=CFD), UDF အရောင်တွေ (စာ 0xE0E0E0, control နောက်ခံ 0x3F3F3F), HookOpenNcThemeData.dll (dark scrollbar) embed လုပ်ပြီး BINS ထဲ ထုတ်သုံးတယ်။ Form တိုင်းမှာ (Main + About + dialog တွေ) အလိုအလျောက် apply လုပ်တယ် |
| မူရင်း B64 ပုံတွေ (`Base64_Data_0_xdm9.au3`) | ✅ Info hover/leave, About logo + About icon, Template preview ၈ ပုံ, PyidaungSu font (private load) — အကုန် မူရင်းအတိုင်း။ Exe မကြီးအောင် ပုံတွေကို display size အထိ resize လုပ်ပြီး font ကို gzip ချုံ့ထားတယ်။ Title စာသားကိုတော့ ပုံမသုံးဘဲ မူရင်း Accent font (embed လုပ်ထား) နဲ့ GDI+ ဖြင့် တိုက်ရိုက် ဆွဲပါတယ်။ Loading.gif နဲ့ PromptBuy/KBZ/Wave/social ပုံတွေတော့ size ကြောင့် မထည့်ထားဘူး။ မှတ်ချက်: B64 file ထဲက `__B64_Icon_Personal_Icon` က Design icon နဲ့ တူနေတဲ့ copy-paste bug ပါလို့ Personal icon ကို သီးသန့် တင်ပေးထားတဲ့ file ပဲ ဆက်သုံးထားတယ် |

## အဓိက ကွာခြားချက် / ပြင်ထားတာတွေ

1. **External program မလိုတော့ဘူး။** AutoIt version က `Magic Wand\Magic_Wand.exe`
   (ImageMagick) နဲ့ `ContextMenuRegistration.exe` တွေ လိုပါတယ်။ C# version မှာ
   template compositing, HSL, icon generation အားလုံးကို GDI+ နဲ့ program ထဲမှာပဲ
   လုပ်ပြီး USkin engine + Default skin ကို exe ထဲ embed လုပ်ထားပါတယ်။
   Folder icon pack 41 ခုကတော့ မူရင်းအတိုင်း exe ဘေးက `RES ICONS\` folder ကနေ
   ဖတ်သုံးပါတယ် (installer က အဲဒီ folder ကို ထည့်ပေးပါတယ်)။ `RES ICONS` မရှိရင်
   `%AppData%\YawStar\YawStar Folder Magician\RES ICONS\` အောက်မှာ drawn fallback
   pack တွေ generate လုပ်ပြီး ဆက်အလုပ်လုပ်ပါတယ်။
2. **Context menu bug ပြင်ထားတယ်။** AutoIt code က command မှာ
   `YawStar Folder Magician_v1.5.2.28.exe` လို့ hard-code လုပ်ထားလို့ exe နာမည်ပြောင်းရင်/
   update လုပ်ရင် menu ပျက်ပါတယ်။ C# မှာ လက်ရှိ exe path ကို သုံးပါတယ်။
   နောက်ပြီး HKCU အောက်မှာ ရေးလို့ **admin မလိုပါဘူး**။ Windows 11 မှာတော့
   classic menu ဖြစ်လို့ "Show more options" အောက်မှာ ပေါ်ပါမယ်။
3. **desktop.ini ကို Unicode (UTF-16) နဲ့ ရေးပါတယ်** — မြန်မာစာ InfoTip မပျက်အောင်ပါ။
   ရှိပြီးသား desktop.ini ထဲက တခြား section တွေကို မဖျက်ဘဲ ထိန်းထားပါတယ်။
4. **InfoTip ပဲ ပြင်ပြီး Apply လုပ်ရင် icon မပျောက်တော့ဘူး။** မူရင်းမှာ icon အသစ်
   မရွေးထားရင် မရှိတဲ့ `YSFolderIcon_xxxxx.ico` ကို ညွှန်းမိတဲ့ bug ရှိပါတယ်။
5. **မပါတာတွေ (တမင် ချန်ထားတာ):**
   - Certificate ကို Root store ထဲ install လုပ်တဲ့ `_InstallCert()` — security အရ မသင့်လို့။
   - Pro/Free registration, PromptBuy gate တွေ — Custom Color နဲ့ Templates ကို
     အကုန် ဖွင့်ပေးထားပါတယ်။ ပြန်ထည့်ချင်ရင် `Dialogs.cs` ထဲမှာ gate ထည့်လို့ ရပါတယ်။
   - `.webp / .svg / .heic / .tga` image တွေ — GDI+ က မဖွင့်နိုင်လို့။ လိုအပ်ရင်
     Magick.NET NuGet package ထည့်ပြီး `IconFactory.ImageToIco` မှာ သုံးနိုင်ပါတယ်။

## Code ဖွဲ့စည်းပုံ

```
Folder-Magician/                  Repo root
├── FolderMagician.sln
├── FolderMagician/               C# project (exe နာမည်: YawStar Folder Magician.exe)
│   ├── Program.cs                Entry point + CLI switches
│   ├── AppInfo.cs                Version / paths / URLs
│   ├── Forms/
│   │   ├── MainForm.cs           Main window (layout, modes, Apply/Restore, menu)
│   │   └── Dialogs.cs            Choose Resource / Icon Theme Editor / Templates /
│   │                             Folder Name & CLSID chooser / About
│   ├── Services/
│   │   ├── DesktopIniService.cs  desktop.ini read/write, apply, restore
│   │   ├── IconFactory.cs        Icon drawing, .ico writer, image→icon,
│   │   │                         HSL recolour, template compositing
│   │   ├── ContextMenuService.cs Explorer context menu (HKCU)
│   │   ├── SettingsStore.cs      Registry settings
│   │   ├── SingleInstance.cs     Mutex + named pipe
│   │   └── UpdateService.cs      Check for Update (ReleaseInfo.json + SHA-256)
│   ├── Native/
│   │   ├── NativeMethods.cs      SHChangeNotify, icon extraction, shell32 picker
│   │   ├── SkinManager.cs        USkin engine load/init/load-skin/exit
│   │   ├── DarkMode.cs           GUIDarkMode.au3 port
│   │   └── GuiEnhance.cs         _GUIEnhanceAnimateTitle port (SLIDE/DROP/BLINK)
│   ├── UI/
│   │   ├── Theme.cs              Dark owner-drawn controls, loading spinner
│   │   ├── MsgBox.cs             _MsgBox flat/metro box port
│   │   ├── AppAssets.cs          Embedded pictures + private fonts
│   │   └── AppIcons.cs           Embedded original .ico loader
│   └── Resources/                Icons, template layers, fonts, USkin engine,
│                                 Default skin (gzip/LZNT compressed)
├── RES ICONS/                    Folder icon packs (Color/Design/Personal)
├── installer.iss                 Inno Setup script
├── make-release.ps1              ReleaseInfo.json + SHA-256 ထုတ်ပေးတဲ့ script
├── build.bat / publish.bat
└── .github/workflows/build.yml   Push တိုင်း build စစ်ပေးတဲ့ CI
```

## Release ထုတ်နည်း

1. Version ကို `AppInfo.cs`, `FolderMagician.csproj`, `installer.iss` သုံးနေရာလုံး
   တူအောင် တိုးပါ။
2. `publish.bat` run ပြီး Inno Setup 6 နဲ့ `installer.iss` ကို compile လုပ်ပါ။
3. `.\make-release.ps1 -Version 1.5.2.32 -SetupPath .\Output\YawStarFolderMagician_Setup.exe`
   run ပါ — version သုံးနေရာ တူမတူ စစ်ပြီး SHA-256 ပါတဲ့ `ReleaseInfo.json`
   ထုတ်ပေးပါမယ်။
4. GitHub Release tag `v1.5.2.32` မှာ `YawStarFolderMagician_Setup.exe` နဲ့
   `ReleaseInfo.json` နှစ်ခုလုံး asset အဖြစ် တင်ပါ။ App ရဲ့ Check for Update က
   `releases/latest/download/ReleaseInfo.json` ကို ဖတ်ပြီး SHA-256 ကိုက်မှ
   silent install လုပ်ပါတယ်။

## မှတ်ချက်

- **x86 build ဖြစ်ပါတယ်။** USkinDLL.dll က 32-bit only (2008) မို့လို့ AutoIt build လိုပဲ
  32-bit exe ထုတ်ပါတယ်။
- **Exe size ~1.5 MB ပဲ ရှိပါတယ်။** `publish.bat` က framework-dependent single-file
  ထုတ်တာမို့ target PC မှာ .NET 8 Desktop Runtime (x86) တစ်ခါ install လုပ်ထားဖို့
  လိုပါတယ် (https://dotnet.microsoft.com/download/dotnet/8.0)။ Runtime မရှိတဲ့ PC
  အတွက်ဆိုရင် `publish-selfcontained.bat` သုံးပါ — ဒါပေမယ့် .NET runtime တစ်ခုလုံး
  ပါသွားလို့ exe က ~140 MB ဖြစ်သွားပါမယ်။ Skin file (3.4 MB) ကို gzip ချုံ့ပြီး
  embed လုပ်ထားလို့ exe သေးနေတာပါ။
- USkin init မအောင်မြင်ရင် (ဥပမာ x64 နဲ့ build မိရင်) program က owner-drawn dark
  theme နဲ့ ဆက်အလုပ်လုပ်ပါတယ်၊ crash မဖြစ်ပါဘူး။

- Folder icon ပြောင်းတာက `desktop.ini` + `YSFolderIcon_xxxxx.ico` (hidden+system) ကို
  folder ထဲ ထည့်ပြီး folder ကို ReadOnly attribute တပ်တဲ့ Windows စံနည်းလမ်းအတိုင်းပါ။
  Restore Default က အဲဒီ file နှစ်ခုကို ဖျက်ပြီး attribute ပြန်ဖြုတ်ပါတယ်။
- Apply လုပ်ပြီးရင် Explorer မှာ icon ချက်ချင်း မပြောင်းရင် Menu → "Rebuild shell icon cache"
  ကို နှိပ်ပါ၊ ဒါမှမဟုတ် folder ကို ပိတ်ပြီး ပြန်ဖွင့်ပါ။

## License

The source code is licensed under the [MIT License](LICENSE).
Icons, images, fonts and other third-party assets included in this project
belong to their respective owners and are not covered by the MIT License.
