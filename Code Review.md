Zip ကို ဖြေပြီး project တစ်ခုလုံးကို ဖတ်ကြည့်ပြီး Review လုပ်မယ်။

အခု Source ကုဒ်ကို ဆက်ဖတ်နေတယ် — IconFactory, MainForm, Dialogs, DarkMode တို့ကျန်သေးတယ်။

YawStar Folder Magician ကို Source အားလုံးနီးပါး ဖတ်ပြီး Review လုပ်ပြီးပါပြီ။ ဖတ်တာသာဖြစ်ပါတယ်။ ဒီနေရာမှာ Windows နဲ့ .NET SDK မရှိလို့ Compile လည်း မလုပ်ရ၊ Run လည်း မလုပ်ရပါဘူး။ `Theme.cs` နဲ့ `MsgBox.cs` ကို ပေါ့ပေါ့ပဲ ကြည့်ထားပြီး embedded DLL (USkinDLL, HookOpenNcThemeData) ထဲကို မစစ်ရပါဘူး။

## ကောင်းတဲ့အချက်များ
- Per-user install ဖြစ်လို့ admin မလိုပါဘူး။
- Update ကို download လုပ်ပြီး SHA-256 စစ်တယ်၊ URL ကို ကိုယ့် repo ထဲပဲ ကန့်သတ်ထားတယ်။
- `make-release.ps1` နဲ့ `set-version.ps1` ကြောင့် version mismatch မဖြစ်အောင် စစ်ထားတယ်။
- Menu register လုပ်ပြီးနောက် တကယ်ရှိမရှိ verify လုပ်တယ်။
- Privacy ကောင်းတယ် (telemetry မရှိ)။

## 🔴 အရေးကြီးဆုံး ပြင်သင့်တာများ

1. **.NET 8 က support ကုန်သွားပြီ။** .NET 8 နဲ့ 9 နှစ်ခုလုံး 2026 နို့ဝင်ဘာ ၁၀ မှာ ကုန်ပါပြီ၊ .NET 10 (LTS) ကို ပြောင်းဖို့ ညွှန်ထားပါတယ်။ README က "Windows 7–11" လို့ ပြောပေမယ့် ကျွန်တော့်သိရှိချက်အရ .NET 8 က Windows 10 1607 နဲ့အထက်ကိုပဲ support လုပ်ပါတယ်။ ဒီအချက်ကို official page ဖွင့်မရလို့ ကိုယ်တိုင်ပြန်စစ်ပါ။ `app.manifest` ထဲက Win7/8 နဲ့ "Classic Menu (Win 7 to 10)" စာသားတွေလည်း ပြင်ရပါမယ်။
2. **Error message တွေ ပျောက်နေတယ်။** `MainForm.Warn()` က "Don't show message" ကို အမှန်ခြစ်ထားရင် Error ကိုပါ မပြတော့ပါဘူး။ Apply/Restore မအောင်မြင်တာကို user မသိနိုင်ပါဘူး။ Success message ကိုပဲ ဖျောက်ပြီး Error ကိုတော့ အမြဲပြသင့်ပါတယ်။
3. **Restore Default က ဖျက်လွန်းတယ်။** `desktop.ini` တစ်ခုလုံးကိုဖျက်ပြီး Folder ရဲ့ ReadOnly flag ကိုပါ ဖယ်ပါတယ်။ တခြား Tool ရေးထားတဲ့ ဆက်တင်တွေ၊ System folder ရဲ့ localized name တွေ ပျက်နိုင်ပါတယ်။ Apply ကလည်း `[.ShellClassInfo]` ထဲက ကိုယ့်ဟာမဟုတ်တဲ့ key အားလုံး (ဥပမာ `ConfirmFileOp`) ကို ပစ်ပါတယ်။ ပြင်ဖို့ အကြံပြုချက်တွေက-
   - ပြောင်းမလုပ်ခင် `desktop.ini` ကို backup လုပ်ပါ။
   - ကိုယ့် key တွေကိုပဲ ထိပါ။
   - ဘာမှမကျန်တော့မှ ဖိုင်ကိုဖျက်ပါ။
   - Drive root နဲ့ Windows / Program Files လို Folder တွေမှာ သတိပေးပါ။
4. **INI encoding bug ရှိတယ်။** `ReadIniLines` က `Encoding.Default` ကိုသုံးပါတယ်။ .NET Core မှာ ဒါက UTF-8 ဖြစ်ပြီး ANSI မဟုတ်ပါဘူး။ ANSI `desktop.ini` ထဲက non-ASCII စာတွေ ပျက်ပြီး Apply လုပ်တဲ့အခါ UTF-16 နဲ့ ပြန်ရေးလို့ အပြီးပျက်သွားနိုင်ပါတယ်။ `CodePagesEncodingProvider` နဲ့ ANSI code page ကို သုံးပါ။
5. **Context menu က Error ကို တိတ်တိတ်နေတယ်။** `Program.RunSilent` က Exception အားလုံးကို မျိုပြီး exit code 1 ပဲ ပြန်ပါတယ်။ `--change-icon` မှာ icon ဖိုင်မရှိရင် `Apply` က Error မပေးဘဲ လက်ရှိ icon နဲ့ ဆက်ရေးသွားပါတယ်။ Menu နှိပ်ပြီး ဘာမှမဖြစ်တာကို user က ဘာကြောင့်မှန်း မသိနိုင်ပါဘူး။ Log file ရေးတာနဲ့ Toast တစ်ခု ပြတာ လိုပါတယ်။
6. **Security: DLL ကို စစ်မထားဘဲ load လုပ်တယ်။** `DarkMode.LoadHookDll` က `%AppData%\...\BINS\HookOpenNcThemeData.dll` ကို ရှိပြီးသားဆိုရင် ပြန်မစစ်ဘဲ `LoadLibrary` လုပ်ပါတယ်။ Current user အဆင့် Malware တစ်ခုက အဲဒီဖိုင်ကို လဲလိုက်ရင် App စတိုင်း Code run ပါမယ်။ SHA-256 စစ်ပါ၊ ဒါမှမဟုတ် အမြဲ ပြန်ထုတ်ပါ။ `USkinDLL.dll` ကိုလည်း exe ဘေးမှာ ရေးပြီး load လုပ်ပါတယ်။ ဒီ ၂ ခုက ပြင်ပ Binary ဖြစ်လို့ AV false-positive၊ USkin ရဲ့ license နဲ့ Store certification အန္တရာယ်တွေ ရှိပါတယ်။
7. **Update ရဲ့ လုံခြုံရေး အားနည်းတယ်။**
   - SHA-256 က Installer နဲ့ တူညီတဲ့ GitHub release ကနေပဲ လာတာမို့ ဖိုင်ပျက်တာကိုပဲ ကာပါတယ်။ Release ကို သူများလက်ထဲရောက်ရင် မကာနိုင်ပါဘူး။
   - Installer ကို Code-sign မလုပ်ထားလို့ SmartScreen သတိပေးမှာပါ။ SignPath (OSS အတွက် အခမဲ့ရတတ်တယ်) ဒါမှမဟုတ် Azure Trusted Signing နဲ့ sign လုပ်ပြီး Run မလုပ်ခင် signature စစ်ပါ။
   - `setupUrl.StartsWith(prefix)` ကို `..` segment နဲ့ ကျော်နိုင်ပါတယ်။ `Uri` ကို normalize လုပ်ပြီးမှ စစ်ပါ။
8. **Windows 11 modern menu က ပုံမှန် user တွေအတွက် မရနိုင်ဘူး။** Code ထဲမှာတင် "Developer Mode ON ရမယ်" လို့ ရေးထားပါတယ်၊ sparse package ကို sign မလုပ်ထားလို့ပါ။ GitHub build မှာ ဒီ feature ကို လူအများ သုံးနိုင်မှာ မဟုတ်ပါဘူး။ ပြီးတော့ `Register` က Classic menu ကို အရင်ဖျက်ပြီးမှ Register လုပ်တာမို့ PowerShell မအောင်မြင်ရင် Menu လုံးဝမကျန်တော့ပါဘူး။ Rollback လိုပါတယ်။ `RunPowerShell` မှာ timeout မရှိလို့ ထိုင်စောင့်နေနိုင်ပါတယ်။ App က x86 ဖြစ်လို့ `powershell.exe` က 32-bit PowerShell ကို ခေါ်ပါတယ်၊ ဒီမှာ Appx cmdlet အလုပ်လုပ်မလုပ် စမ်းကြည့်ပါ။ `PackageManager` WinRT API ကို တိုက်ရိုက်သုံးတာ ပိုကောင်းပါတယ်။
9. **Installer က .NET runtime ကို မစစ်ဘူး။** `publish.bat` က framework-dependent x86 exe ထုတ်ပါတယ်။ `installer.iss` မှာ runtime စစ်တာ/ထည့်ပေးတာ မရှိလို့ runtime မရှိတဲ့ PC မှာ App မပွင့်ပါဘူး။ Self-contained (ReadyToRun) သုံးပါ၊ ဒါမှမဟုတ် installer မှာ prerequisite စစ်ပါ။

## 🟠 အလယ်အလတ် ပြင်သင့်တာများ
- **DPI:** `SystemAware` နဲ့ pixel အတိအကျ layout သုံးထားပါတယ်၊ `AutoScaleMode` မရှိပါဘူး။ `OnDragDrop` ထဲက hit-test ထောင့်စပ်တွေလည်း hardcode ဖြစ်ပါတယ်။ 125% / 150% မှာ စာတွေ ကျော်/ဖြတ်နေနိုင်လို့ စမ်းကြည့်ပါ။
- **Exception handling:** `Application.ThreadException` / `UnhandledException` handler မရှိပါဘူး။ `catch { }` အလွတ် ၄၆ ခုလောက်ရှိတာမို့ Bug ကို ရှာမရအောင်ဖြစ်ပါတယ်။ ဥပမာ `PickIconDlg` ရဲ့ `new StringBuilder(startFile, 260)` က Path ၂၆၀ ကျော်ရင် Crash ဖြစ်ပါတယ်။ `app.log` တစ်ခုထည့်ပါ။
- **SingleInstance:** Mutex က `Local\` (session တစ်ခုချင်း) ဖြစ်ပေမယ့် Pipe name က စက်တစ်လုံးလုံးအတွက် တစ်ခုတည်းပါ။ Fast user switching မှာ ဒုတိယ user က Pipe မဖန်တီးနိုင်ဘဲ loop ပတ်နေပါမယ်။ Pipe name ထဲ session/SID ထည့်ပါ။
- **Apply က atomic မဟုတ်ဘူး။** Icon copy ပြီးမှ ini ရေးတာ ကြားထဲပျက်ရင် Rollback မရှိပါဘူး။ ပြီးတော့ `Time={DateTime.Now:d/M/yyyy...}` က Culture ပေါ်မူတည်နေလို့ `InvariantCulture` သုံးပါ။
- **Performance:** `Recolor` က `GetPixel/SetPixel` ကို Pixel တစ်ခုချင်းသုံးလို့ Slider ဆွဲရင် နှေးနိုင်ပါတယ်။ `LockBits` ဒါမှမဟုတ် `ColorMatrix` သုံးပါ။ Template Preview ကိုလည်း UI thread ပေါ်မှာ render လုပ်ပါတယ်။
- **TempIcon race:** `~Temp_Icon.ico` ဖိုင်တစ်ခုတည်းကို Image နှစ်ခုမြန်မြန်ချထားရင် ထိပါတယ်။ Drag-drop မှာလည်း ပထမဖိုင်ကိုပဲ ယူပါတယ်။
- **User မမြင်သင့်တာတွေ:** "Load Skin", "Open Skin Log" နဲ့ "GDI Magic Wand [ Comming soon! ]" ဆိုတဲ့ Placeholder တွေ Menu ထဲမှာ ရှိနေပါတယ်။ စာလုံးပေါင်း "Comming"၊ "not allow in here"၊ "exist.!" တွေလည်း ပြင်ပါ။
- **Dark mode:** `ForceDark` အမြဲဖြစ်ပြီး Light/Auto မရှိပါဘူး။ Undocumented uxtheme ordinal (104/133/135/136) ကို သုံးထားလို့ Windows Update မှာ ပျက်နိုင်ပါတယ်။ Try/catch ရှိလို့ Crash တော့ မဖြစ်ပါဘူး။
- **C++ DLL:** `/MD` နဲ့ build လို့ VC++ Runtime လိုပါတယ်၊ `/MT` သုံးပါ။ `FirstPath` က ပထမ item ကိုပဲ ယူတာမို့ Multi-select ကို မထောက်ပံ့ပါဘူး။ `GetCanonicalName` ကလည်း Command အားလုံးအတွက် GUID တူတူပဲ ပြန်ပါတယ်။

## ➕ ထည့်သင့်တဲ့ Feature များ
- **Undo / History:** နောက်ဆုံး Apply ကို ပြန်ဖျက်နိုင်တာ၊ Recent folders။
- **Batch:** Folder အများကြီး drag-drop လုပ်တာ၊ "Subfolder အားလုံးကို Apply" ခလုတ်၊ Context menu မှာ Multi-select။
- **Context menu အပိုများ:** "Choose icon…"၊ "နောက်ဆုံးသုံးခဲ့တဲ့ icon ပြန်သုံးမယ်"၊ "ဒီ Folder icon ကို တခြား Folder ကိုကူးမယ်"။
- **Image input:** PNG/JPG/BMP/GIF/TIFF ပဲ ရပါတယ်။ WebP / SVG / HEIC ထည့်ပါ။ ဒါ့အပြင် Fit/Fill/Padding option နဲ့ Rounded corner၊ Text/Emoji overlay လည်း ထည့်နိုင်ပါတယ်။
- **Custom Color:** HSL Slider အပြင် Hex / Color picker နဲ့ Badge (⭐ 🔒) overlay။
- **Repair / Cleanup tool:** `YSFolderIcon_*` ကျန်နေတဲ့ Folder တွေကို ရှာပြီး ရှင်းတာ၊ ဖိုင်ပျက်နေတဲ့ ini ကို ပြင်တာ။
- **Update:** `ReleaseInfo.notes` ကို Dialog မှာ ပြတာ (အခု ဖတ်ပြီး မပြပါဘူး)၊ Startup မှာ Opt-in auto check။
- **Portable mode:** Registry အစား ini ဖိုင်၊ WinGet manifest။
- **Localization:** မြန်မာ UI။ User အများစုက မြန်မာလူမျိုးဖြစ်ပြီး About စာတွေက မြန်မာလို ရှိပြီးသားပါ။ `.resx` ခွဲလိုက်ရင် ရပါတယ်။
- **Accessibility:** Tab order၊ Keyboard shortcut၊ Control name။

## ⚙️ Project / Process
- **Test မရှိဘူး။** `.sln` ထဲမှာ App project တစ်ခုပဲ ရှိပါတယ်။ `PATCH_HISTORY` မှာ Patch 93/94 (duplicate class)၊ 71→72→73 (CLSID မှား) လို Regression တွေ ထပ်ခါထပ်ခါ ဖြစ်တာ တွေ့ရပါတယ်။ `DesktopIniService` ကို Temp folder နဲ့ xUnit test ရေးတာ အလွယ်ဆုံး စမယ့်နေရာပါ (ini read/write၊ Encoding၊ Restore)။
- **CI ကို တိုးပါ:** `build.yml` က Build ပဲလုပ်ပါတယ်။ Test၊ `TreatWarningsAsErrors`၊ Release artifact upload ထည့်ပါ။ Patch zip နဲ့ ပို့တာအစား Git branch + PR ကို သုံးပါ။
- **ဖိုင်ကြီးတွေ ခွဲပါ:** `MainForm.cs` (1,057 line) နဲ့ `Dialogs.cs` (772 line၊ Class ၆ ခု)။ `BuildMenu()` က Method တစ်ခုထဲမှာ ရှည်လွန်းပါတယ်။

## နောက်တစ်ဆင့်
အရင်ဆုံး ၂၊ ၄၊ ၅၊ ၃ ကို ပြင်ဖို့ အကြံပြုပါတယ်။ ဒီ ၄ ခုက User data ပျက်မယ့် (သို့) Error မမြင်ရတဲ့ Bug တွေဖြစ်ပြီး ပြင်ရတာလည်း ပေါ့ပါတယ်။ ပြီးမှ .NET 10 ပြောင်းတာနဲ့ DLL integrity ကို လုပ်ပါ။ ဒီ Project ထဲမှာ ပြင်ပေးစေချင်တာ ရှိရင် ပြောပါ။ ဒါမှမဟုတ် ဒီ Review ကို Checklist Doc အဖြစ် ထုတ်ပေးနိုင်ပါတယ်။

Sources: [.NET 8 and 9 end of support (.NET Blog)](https://devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/)