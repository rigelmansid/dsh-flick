# DSH Flick — Windows companion source

This folder contains the Windows 10 / 11 x64 system tray implementation that is
bundled in the DSH plugin at `plugin/resources/win-x64/DSHFlick.exe`.

User guide (Chinese, with an English summary): [../README.WINDOWS.md](../README.WINDOWS.md).

```text
DSHFlick/           C# WinForms app targeting .NET Framework 4.8 (x64)
tests/              hermetic core tests (net8.0, roll-forward to newer runtimes)
```

Build from the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-windows.ps1
# or cross-platform:
./scripts/build-windows.sh
```

Run the hermetic tests:

```bash
dotnet run --project windows/tests/DSHFlick.Tests.csproj -c Release
```

With a real DSH desktop app running locally, an optional discovery smoke test
prints the port and bridge version (never credentials or cookies):

```bash
dotnet run --project windows/tests/DSHFlick.Tests.csproj -c Release -- --live
```
