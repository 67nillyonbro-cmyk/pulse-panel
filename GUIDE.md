# Pulse Panel 2.0 for 64-bit Windows

Close the previous version before running Setup. Setup requests admin access and upgrades earlier MSI versions. This build is unsigned.

## Automatic local AI
Open AI Assistant and ask a question. Ctrl+Enter submits. Recognized Windows commands use the built-in interpreter immediately. Other requests start local AI automatically. First use can download Ollama through Windows Package Manager (winget, accepting its package and source agreements) and Qwen 2.5 1.5B (about 986 MB, in addition to the runtime). Windows policies and installer prompts may still require interaction. If winget is missing, install Ollama from https://ollama.com/download/windows and retry. Ollama and model data are separate user installations that remain after uninstalling Pulse Panel.

Pulse Panel checks 127.0.0.1:11434 for an existing Ollama server and checks the model catalog before requesting a download. Only use a trusted local server. Auto mode refuses model tags marked remote. After setup, local answers need no key or internet. The Stop button cancels the current request, but an installer already started may finish. Choose Instant commands before asking to avoid any setup. Gemini is optional, has its own cloud mode, and requires a key. Switching modes resets conversation history. Model-proposed changes require confirmation and are limited to the supported Windows settings. Model answers can be inaccurate.

To test model handling after building, compile src/TestLocal.cs from src with .NET Framework 4.x csc.exe /r:System.Net.Http.dll TestLocal.cs, then run TestLocal.exe. It substitutes a simulated Ollama service in its own process.

## Programs
Press Ctrl+F to search the snapshot by name, path or exact PID. Esc clears the search. Sort inside each category. CPU is an average since the previous snapshot, so switch tabs and return for the first reading. Right-click to copy a path or reveal an executable. Scans and Wipe still use their full target sets regardless of filtering.

## Monitoring
Record session keeps sampling even on other tabs while the app remains open. The title bar indicates recording. View report shows a snapshot with low, sample average, peak and sample count. Export CSV before closing or starting a new session. Reports are local and stored in memory until saved. No raw time series is retained beyond the short live chart history. Unavailable sensors are excluded. Temperature readings require a compatible sensor provider such as Libre Hardware Monitor with WMI enabled.

## Storage
Choose a folder to rank up to 100 files by logical size. Scans skip reparse points and inaccessible items. Hard links may be counted more than once. This is not an estimate of recoverable disk space. Double-click reveals a file in Windows Explorer. No automatic removal.

## Build
Run Build.ps1 from Windows PowerShell 5.1 on 64-bit Windows with the .NET Framework 4.x compiler, Windows Runtime metadata, Windows Installer, makecab and expand. The build generates outputs/PulsePanel-Setup-2.0.exe and verifies the embedded MSI, cabinet and extracted application using --self-test. Run in a fresh copy. No installer execution required for tests. Includes the existing optional Gemini integration and its license notice. Membership requires a separately configured service.

