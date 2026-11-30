# Keyboard duplication diagnostics kit — design

Date: 2026-11-30. Owner branch: `own_driver`.

## Intent
Find where intermittent exactly-two-character K/D duplicates originate on both built-in and external keyboards, including when Kanata is not running. Avoid kernel-driver changes and risky input hooks. Enable a second Windows computer to build and run diagnostics with minimal consultation.

## Goals
- Independent, non-intercepting Windows observer based on Raw Input (`RIDEV_INPUTSINK`, no `RIDEV_NOLEGACY`), receiving K/D make/break per device even with Kanata closed.
- Small editable test area in the observer to visually reproduce the issue; only K/D character *events*, never arbitrary text, go to diagnostics.
- "Mark incident" button freezes up to 30 seconds of pre-incident data and collects 10 seconds after it; a bounded buffer limits memory use. Log UTC, process monotonic timestamp, anonymized per-run device labels, and repeated-down/fast-repress hints.
- Operator scripts to build Kanata / observer and collect a local evidence bundle, with no installation, registry writes, capture resets, driver change, auto-upload or automatic key injection.
- Runbook with staged experiment matrix, instructions, safe-stop and privacy guidance. Retain existing Kanata `off|anomalies|full` modes, default off.

## Non-goals
- Fix duplicate characters before evidence exists.
- Uninstall/reinstall/reset `kanata-kbdflt.sys`.
- Globally capture typed text, clipboard, windows titles, key paths, or all scancodes.
- Claim Raw Input sees every OS-level synthetic event or can definitively blame a component.
- Replace current Kanata input diagnostics or change `src/oskbd/windows/kbdflt.rs`.

## Approaches
A. Docs/scripts only: smallest change but no visibility when Kanata exits.
B. Docs/scripts plus independent Raw Input observer: chosen by user delegation; catches physical-stream symptom outside Kanata without touching driver or core Kanata.
C. More instrumentation inside Kanata: risk to timing and no visibility after Kanata exits. Deferred.

## Architecture
- `tools/keyboard-diagnostics/KeyboardObserver.cs`: Windows Forms program, x64, .NET Framework 4.x; one `RegisterRawInputDevices` registration for keyboard input with `RIDEV_INPUTSINK`. No global hooks. Runtime only buffers K/D events in memory. Manual mouse-click incident capture writes one local TSV file per incident under `%LOCALAPPDATA%\Kanata\diagnostics\observer`. No background disk writes on every key.
- `tools/keyboard-diagnostics/build-observer.ps1`: invokes Windows' C# compiler, never launches program.
- `tools/keyboard-diagnostics/collect-evidence.ps1`: read-only environment checks plus optional copy of user-selected diagnostic log files into local ZIP. Never runs monitor/echo/reset commands.
- `scripts/build-kanata-diagnostics.ps1`: explicit `check` or `release` commands with feature `gui_kmdf_cmd`; does not install or run executable.
- `docs/keyboard-duplication-diagnostics.md`: one-command instructions, experiment order, outcomes and limitations.

## Safety
- Instrumentation runs out of process; no modifications to `kbdf`, `UpperFilters`, Kanata input loop, or automatic injection.
- No `RIDEV_NOLEGACY`, no `WH_KEYBOARD_LL`, no device open/write, no admin requirement for observer.
- Fixed-size buffer, UI timer writes after incident only, explicit local save location and no network.
- Device labels only (`device-1` etc.) are not hardware identifiers; may change across runs.
- Log files can still reveal typing rhythm and the presence of K/D. User must review before sharing.
- Windows x64 only and build/runtime unverified until owner runs on Windows builder.
