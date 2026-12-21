<p align="center"><img src="src/brand.png" width="108" alt="Pulse Panel logo"></p>

# Pulse Panel

**A lightweight Windows desktop app for managing programs, tracking performance and changing PC settings.** Built in C# with Windows Forms for 64-bit Windows.

## Get started

Download `PulsePanel-Setup-2.0.exe` from **Releases** when available, or [build it locally](#build-from-source). Close any previous version before updating. Setup requests administrator access for the machine-wide installation. The current installer is unsigned.

Try these three workflows first.

- **Find a memory hog.** Open Programs, choose Highest RAM and right-click an app to inspect its resource use. The list stays still until you leave the tab and return.
- **Compare performance.** In Monitoring, start a session before launching a game. Stop it afterward and export the low, average and peak readings as a CSV.
- **Ask a question.** Open AI Assistant, type “What does RAM do?” and press Ctrl+Enter. Auto mode uses a local model without an API key.

## What's included

| Tool | What you can do |
| --- | --- |
| Programs | Search by name, path or PID. Group apps, run Microsoft Defender scans and close a saved list of apps with Wipe. |
| Hardware | Adjust lighting on compatible devices and boost cooling on supported NVIDIA GPUs. |
| Monitoring | Chart CPU, GPU, RAM, disk usage and available temperature sensors. |
| Files and Storage | Browse two folders side by side or find the 100 largest files in a folder tree. |
| Automation | Record and replay macros, run an auto clicker and remap keys. |
| Profiles | Back up and restore preferences locally or through OneDrive. |
| Assistant | Use instant Windows commands, local Qwen through Ollama or optional Gemini. |

Save your work before closing apps. Forced closure can lose unsaved data. A process flagged for review may be legitimate. Temperature readings depend on available sensors and Libre Hardware Monitor with WMI enabled.

## AI and privacy

Auto mode handles recognized commands directly. The first question that needs a language model can install Ollama through Windows Package Manager and download Qwen 2.5 1.5B (about 986 MB plus the runtime). Choose **Instant commands** to avoid downloads. Model-proposed setting changes require confirmation.

Gemini mode sends requests and recent chat context to Google using your own API key. Membership features use a separately configured website. This repository contains the desktop client only. The website, billing backend, model weights and user credentials are excluded.

## Build from source

On 64-bit Windows, open Windows PowerShell 5.1 in the repository root. The scripts use the .NET Framework 4.x compiler, Windows Runtime metadata, Windows Installer, makecab and expand.

```powershell
.\Build.ps1
```

The build creates `outputs\PulsePanel-Setup-2.0.exe`, verifies the embedded installer payload and runs an application smoke test. See the [user and testing guide](GUIDE.md) for offline AI tests and troubleshooting.

## Source map

- [Panel.cs](src/Panel.cs) contains the window, navigation and startup checks.
- [Programs.cs](src/Programs.cs), [Insights.cs](src/Insights.cs) and [Storage.cs](src/Storage.cs) cover process management, reports and storage scans.
- [WindowsAssistant.cs](src/WindowsAssistant.cs) routes requests to [local commands](src/LocalAssistant.cs), [Ollama](src/Offline.cs) or [Gemini](src/Gemini.cs).
- [Package.ps1](src/Package.ps1) builds the installer. [Verify.ps1](src/Verify.ps1) tests its contents.

## License

[Apache License 2.0](LICENSE). The [Gemini integration notice](src/GeminiNotice.txt) credits the Google example adapted for this project. External software and model downloads have their own terms.
