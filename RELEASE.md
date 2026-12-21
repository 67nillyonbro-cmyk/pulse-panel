# Publishing Pulse Panel 2.0

1. Use this directory as the repository root. Keep the src folder intact and include the two hidden Git files. If updating an existing repository, review the diff before committing.
2. Verify the license and attribution. Check that the staged files contain no credentials, personal profiles or build outputs.
3. Run Build.ps1 in Windows PowerShell from a fresh checkout. Test the installer and upgrade path on a separate Windows test machine before publishing.
4. Tag the tested commit v2.0.0 and create a GitHub release. Attach the matching installer from outputs and include its SHA-256 hash. Keep the installer out of source control.

```powershell
Get-FileHash .\outputs\PulsePanel-Setup-2.0.exe -Algorithm SHA256
```

## Suggested release notes

Pulse Panel 2.0 adds automatic setup for local AI with Ollama and Qwen. Existing users can reuse their local model. You can stop an AI request, review model-proposed settings changes and keep using instant commands without downloading a model.

Requires 64-bit Windows. The installer is unsigned. Local AI needs internet for initial setup if the runtime or model is missing. Hardware controls depend on device and driver support.
