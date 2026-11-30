# K/D keyboard observer (Windows x64)

This is a **separate, read-only** user-mode tool. It observes Raw Input for only the K/D keys, including while Kanata is closed. It does not install a driver, intercept input or log arbitrary text.

On the Windows build computer, from the Kanata repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\keyboard-diagnostics\build-observer.ps1
.\tools\keyboard-diagnostics\out\keyboard-diagnostics.exe
```

The build script requires Windows .NET Framework 4.x `csc.exe`. No additional packages are downloaded. The exe is not launched by the build script.

Type in the app's test box (or another application), click **Mark incident** with the mouse immediately after a duplicate, and wait 10 seconds. A local TSV with the preceding 30 seconds and next 10 seconds is saved to `%LOCALAPPDATA%\Kanata\diagnostics\observer`. The UI shows the path. Close the observer to stop it.

For a context-only ZIP (no logs):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\keyboard-diagnostics\collect-evidence.ps1
```

Add `-IncludeLogs` explicitly when you want log files bundled. Review for privacy; no data are uploaded automatically.

**Full runbook:** [docs/keyboard-duplication-diagnostics.md](../../docs/keyboard-duplication-diagnostics.md).

Static safety test (does **not** compile or run the observer):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\keyboard-diagnostics\tests\Test-StaticContract.ps1
```

The observer's Raw Input stream is useful evidence but cannot prove the source of every injected or text-transformed event. Build and live test on a noncritical Windows machine before relying on it for diagnosis.
