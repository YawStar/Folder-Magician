<div id="top"></div>

<div align="center">
<img src=".github/images/app_icon.png" width="80" height="80" alt="YawStar Folder Magician">

# YawStar Folder Magician

A modern, open-source Windows folder icon changer. Give any folder a custom icon, color, design, or template — plus a custom display name, InfoTip, and CLSID — directly from Explorer's right-click menu or the app itself.

Originally written in AutoIt, now rewritten from scratch in **C# / .NET 10 WinForms** with the original dark UI, icons, and behavior faithfully preserved.

![Platform](https://img.shields.io/badge/platform-Windows%2010--11-0078D6?logo=windows&logoColor=white)
[![Release](https://img.shields.io/github/v/release/YawStar/Folder-Magician?color=f0f0f0&labelColor=555555)](https://github.com/YawStar/Folder-Magician/releases)
![Language](https://img.shields.io/badge/language-C%23-239120?logo=csharp&logoColor=white)
![License](https://img.shields.io/badge/license-MIT-blue)
![Status](https://img.shields.io/badge/status-active-success)

</div>

## Screenshots

| Main UI | Custom | Color Folders |
| :---: | :---: | :---: |
| <img src=".github/images/screenshots/Main_UI.png" width="300" alt="Main_UI"/> | <img src=".github/images/screenshots/Custom.png" width="300" alt="Custom"/> | <img src=".github/images/screenshots/Color.png" width="300" alt="Color Folders"/> |

| Custom Color | Design Folder | More Icons |
| :---: | :---: | :---: |
| <img src=".github/images/screenshots/Custom_Color.png" width="300" alt="Custom Color"/> | <img src=".github/images/screenshots/Design.png" width="300" alt="Design Folder"/> | <img src=".github/images/screenshots/More_Icons.png" width="300" alt="More Icons"/> |

| Personal Folders | Template | Menu |
| :---: | :---: | :---: |
| <img src=".github/images/screenshots/More_Icons.png" width="300" alt="Personal Folders"/> | <img src=".github/images/screenshots/Template.png" width="300" alt="Templates"/> | <img src=".github/images/screenshots/Menu.png" width="300" alt="Menu"/> |

| Windows 11 Context Menu | Color Folders Menu |
| :---: | :---: |
| <img src=".github/images/screenshots/Menu1.png" width="300" alt="Windows 11 Context Menu"/> | <img src=".github/images/screenshots/Menu2.png" width="300" alt="Color Folders Menu"/> |

---

## Key Features

### Four Icon Modes
* **Custom:** Pick any `.ico` file, browse icon resources inside CPL / DLL / EXE / ICL / OCX files (42 built-in locations + the Windows icon picker), or turn any image into a multi-size folder icon.
* **Color Folders:** 13 ready-made colors (Azure … Yellow) plus a Custom Color HSL editor with brightness, saturation, and hue sliders.
* **Design Folders:** 13 designs (Sunset, Ember, Camo, Ocean, … Carbon) plus more from icon libraries (`.icl`).
* **Personal Folders:** 15 personal icons (Fonts, Downloads, Music, Pictures, Settings, …) plus **8 image templates** — Image Folder, Disc Art, DVD Box, BluRay Box, Dual Tab, Folder Horizontal/Vertical, and Windows 11 — composited in-process, no ImageMagick needed.

### Folder Name, InfoTip & CLSID
* **Custom Folder Name:** Type any name and Explorer shows it as the folder's display name (`LocalizedResourceName`), without renaming the folder on disk.
* **InfoTip:** Set the tooltip shown when hovering the folder.
* **CLSID Name:** Apply shell CLSIDs (This PC, Recycle Bin, Control Panel, Network, …) from a preset list.
* Changes apply **immediately** in Explorer — icon, name, and CLSID alike.

### Explorer Context Menu
* **Windows 11 Modern Menu:** Native `IExplorerCommand` shell extension with Color / Design / Personal submenus, each item with its own icon, grouped under **YawStar Folder Magician**.
* **Classic Menu (Windows 10):** Registry-based menu with the same groups — no admin rights needed.
* Register/unregister either menu from inside the app; registering one automatically unregisters the other so entries never duplicate.

### Classic Look, Modern Engine
* Original dark theme (`#202020`), animated title, original mode icons, and the USkin **Default** skin (ConcaveD `.msstyles`) embedded in the exe.
* Single-instance app with drag & drop folder/icon support and a live preview.
* Small exe (~1.5 MB, framework-dependent) — no external tools required.

### Updates & Distribution
* **Check for Update** built in: downloads the new Setup, verifies its SHA-256, and silently installs with relaunch (no GitHub API dependency).
* Inno Setup installer for GitHub / WinGet, MSIX package for the Microsoft Store.

---

## System Requirements

* **Operating System:** Windows 10 (version 1809 or later) or Windows 11
* **Runtime:** [.NET 10 Desktop Runtime (x86)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) — download and install it once if the app does not start
* **Modern Context Menu (Windows 11):** Developer Mode enabled for the sparse-package registration (Settings > Privacy & security > For developers)

## Tech Stack & Versioning

* **Language & UI:** C# / .NET 10 WinForms (x86, for the 32-bit USkin engine)
* **Shell Extension:** Native C++ `IExplorerCommand` DLL (x64) for the Windows 11 modern context menu
* **Imaging:** GDI+ in-process icon generation, HSL recoloring, and template compositing
* **Installer:** Inno Setup (per-user, no admin) + MSIX for Microsoft Store
* **Versioning:** `AppInfo.cs` is the single source of truth; `set-version.ps1` syncs it everywhere, `make-release.ps1` generates `ReleaseInfo.json` with the Setup SHA-256.

## Build

```bat
build.bat        :: Debug build + run
publish.bat      :: Release single-file exe (publish\ folder)
```

Requires the .NET 10 SDK to build, and the .NET 10 Desktop Runtime (x86) to run the framework-dependent build.

---

## Project Structure (Key Paths)

```text
├── .github/
│   ├── images/                # App icon + README screenshots
│   └── workflows/             # CI build + shell DLL build
├── FolderMagician/            # C# WinForms app
│   ├── Forms/                 # Main window + dialogs
│   ├── Services/              # desktop.ini, icons, context menu, updates
│   ├── Native/                # WinAPI, USkin, dark mode, title animation
│   └── UI/                    # Theme, MsgBox, embedded assets
├── ShellExtension/            # Windows 11 modern menu (C++ DLL + manifest)
├── MSIX/                      # Microsoft Store packaging
├── RES ICONS/                 # Folder icon packs (Color/Design/Personal)
├── installer.iss              # Inno Setup script
└── PATCH_HISTORY.md           # Development patch history
```

---

## 🤝 Contributing

* **Source Code & Issues:** Feel free to open an issue or pull request on GitHub for bug reports and feature suggestions.

---

## 💖 Support the Developer

If you find this app useful, consider supporting its development:

- ⭐ Star this repository
- 🐛 Report bugs or suggest features via [Issues](../../issues)
- ❤️ [Donate](https://yawstardancebox.github.io/donate/)

---

## 🙏 Credits

- The original AutoIt version and its UDF authors (GUIEnhance, GUIDarkMode, USkinLibrary, MsgBox)
- [Stack Overflow](https://stackoverflow.com/), [W3Schools](https://www.w3schools.com/), [Seven Forums](https://www.sevenforums.com/), [Microsoft Support](https://support.microsoft.com/)

---

## 📄 License

The source code is licensed under the [MIT License](LICENSE).
Icons, images, fonts and other third-party assets included in this project
belong to their respective owners and are not covered by the MIT License.

---

<div align="center">

**[⬆ Back to Top](#)**

Made with 💚 by YawHackka

</div>
