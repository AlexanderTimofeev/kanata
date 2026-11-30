# Diagnosing intermittent K/D double characters (Windows)

This is a **read-only investigation**. It does not fix a keyboard issue and does not change `kbdf`, a keyboard driver installation, `UpperFilters`, Windows services or keyboard mappings.

## Quick start on the Windows build computer

1. Get current sources: `git switch own_driver` and `git pull --ff-only origin own_driver` (when this kit is merged).
2. Compile the independent observer once:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\keyboard-diagnostics\build-observer.ps1
   ```
   Requires the built-in .NET Framework 4.x C# compiler `csc.exe` or compatible Visual Studio build tools, Windows x64. If it is missing, the script stops without installing anything.
3. Launch `tools\keyboard-diagnostics\out\keyboard-diagnostics.exe` manually. No administrator privileges required.
4. Type a normal test phrase containing K/D in its test area or another app. When a double character appears, **click the "Mark incident" button with the mouse**. Wait 10 seconds for the local TSV to be saved. If you close earlier, a partial log is saved.
5. The incident log is at `%LOCALAPPDATA%\Kanata\diagnostics\observer\observer-*.tsv`. It includes 30 seconds before and 10 seconds after the mark. Make a note of clock time, which keyboard you used and whether Kanata/Punto were running.
6. To collect context only (no keystrokes):
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\keyboard-diagnostics\collect-evidence.ps1
   ```
7. To also include recent diagnostic logs (review for privacy before sharing):
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\keyboard-diagnostics\collect-evidence.ps1 -IncludeLogs
   ```
   Optionally set `-KbdTestPath "C:\path\to\kbdtest.exe"` and `-AdditionalLogDirectory "D:\KanataLogs"`. The collector only executes `kbdtest stats`; it never starts keyboard capture. The collector reports the ZIP and its unpacked local copy; it does not upload data.

## What the observer measures (and cannot measure)

- `RAW`: a Windows Raw Input keyboard packet containing a K/D key make (`DOWN`) or break (`UP`), its physical scancode, flags, and a per-run anonymized `device-1`/`device-2` label.
- `TEXT`: a K/D character event within **the observer's own edit box** (not arbitrary applications); visual test-area text stays in memory and is not included in the log.
- `MARK`: the click that froze the preceding 30-second history and initiated 10 seconds of post-incident capture.
- `REPEAT_OR_DUP_DOWN`: down arrived before a matching up on the same device/key. This can be normal typematic repeat, *not proof of a fault*.
- `FAST_REPRESS`: up-to-down interval below 15 ms; merely a timing clue.
- `UNMATCHED_UP`: up with no down seen since observer start. This is possible if observer was started while a key was held or if events were missed.

Raw Input identifies device streams that reach the Windows Raw Input API. It does **not** prove which upstream component originally generated a packet and may not see every type of software injection. Device labels are assigned on each run and are not persistent physical identifiers. If the test box shows `kk` but the raw observer shows one K press, a downstream remapper or text transformation becomes more plausible, but that is still a hypothesis.

The observer registers keyboard Raw Input as a background sink only. There are **no global hooks, suppression flags, injections, or input-device control requests**. Closing it simply ends observation.

## Reproduction matrix (one variable at a time)

Use the same application, keyboard and typing pattern for comparable sessions. If the symptom is sporadic, record both *number of doubles* and *minutes/approximate words typed*, not just "no issue". Run long enough to make comparison meaningful.

| Trial | Kanata | Punto Switcher | What to do | Interpretation |
|---|---|---|---|---|
| A | Closed | Running | Observer + normal typing | Baseline; can show issue with Kanata closed |
| B | Closed | Fully exited | Same typing | If duplicates vanish repeatedly, Punto/interactions become more suspect |
| C | Running, diagnostics off | Fully exited | Same typing | Tests active KMDF capture/remap, with no logging overhead |
| D | Running, diagnostics full briefly | Fully exited | Same typing, mark incident | Correlate Kanata `DRIVER_READ` vs `OUTPUT_KMDF` vs observer |

Next compare the built-in keyboard with the external mechanical keyboard. For each incident note *wall-clock time, K or D, exactly two characters or a repeat burst, target application, keyboard used, Kanata/Punto on/off*. Do not infer causation from a single short symptom-free trial.

**Important:** Closing the Kanata process does not unload the kernel `kanata-kbdflt` filter. Under normal idle conditions, `CaptureEnabled=0` means filter pass-through, but the driver remains in the Windows keyboard stack.

## Existing Kanata diagnostics

These are already present in `own_driver` (feature `kmdf_driver`), default **off**:

| Mode | Use | Limitation |
|---|---|---|
| `--input-diag=off` | Normal work | No trace |
| `--input-diag=anomalies` | Longer observation for anomalies visible inside Kanata | Cannot trigger on duplicate text that appears only downstream |
| `--input-diag=full` | Short controlled test, correlate all visible events | Can create substantial sensitive logs and more overhead |

Build/check without installing a driver:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-kanata-diagnostics.ps1 -Mode Check
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-kanata-diagnostics.ps1 -Mode Release
```

These use `cargo`, Rust MSVC x64 target, `--locked` and feature `gui_kmdf_cmd`. The output is `target\x86_64-pc-windows-msvc\release\kanata.exe`.

Run **only one** Kanata instance, using your real config path and a short controlled diagnostic session:

```powershell
.\target\x86_64-pc-windows-msvc\release\kanata.exe --cfg "C:\path\to\kanata.kbd" --input-diag=full --input-diag-dir="$env:LOCALAPPDATA\Kanata\diagnostics"
```

Do not replace a working installed executable until the build and smoke test succeed. The last diagnostic modification was previously associated with input trouble and has not been validated on the owner's production keyboard. Keep the known-good binary and a recovery path. In full mode the default retention is up to five 10 MiB log parts; copy incident files promptly.

To check installed driver *state* without modifying it, use the existing `kbdf` test utility from the separate repository:

```powershell
.\kbdtest.exe list
.\kbdtest.exe stats
```

`stats` reports its default interface only; if multiple keyboard interfaces exist, this is not a complete per-device survey. After Kanata exits, `CaptureEnabled`, `HasPendingRead` and `ReaderOwnerPresent` normally should be zero. Do not execute `kbdtest monitor` (it captures and drops input), `echo`, `reset-capture`, driver installation, registry edits or service restarts just to collect evidence.

## Reading an incident

Example sequences on one device:

- `DOWN K, UP K, DOWN K, UP K`: two complete key transitions reached Raw Input. Check event timing, devices, and upstream filters; a double tap may still be real.
- `DOWN K, DOWN K, UP K`: repeated down. May be ordinary auto-repeat while holding a key, not necessarily duplicate input.
- One `DOWN K, UP K` in observer while text test area shows `kk`: investigate further downstream (Punto, hooks, text processing) but remember Raw Input cannot prove every source.
- `DRIVER_READ` once but `OUTPUT_KMDF` twice while Kanata is running: focus on Kanata mapping/output. If both are single, investigate downstream; IOCTL success does not prove a single character appeared in the target application.

Mark with a mouse click so the marker itself adds no keyboard events. The observer log captures only K/D and no full text. However, **privacy:** physical key timing plus other diagnostic logs may reveal parts of typing. The ZIP is local; inspect and redact before sharing it with another person or service.

## Stopping safely

- Close the independent observer normally. No drivers or keyboard hooks stay installed.
- Exit the diagnostic Kanata instance and relaunch the known-good version if you notice changed input behavior.
- Do **not** alter `UpperFilters` or remove `kbdclass`. Recovery/driver removal is a separate high-risk operation documented in the `kbdf` repository and should be done only with an established recovery path.
- If a collection or build script reports an error, keep its output and do not try to repair the driver as part of this diagnostic session.

## Future follow-up / handoff checklist

Save these together with the local ZIP:

- Trial identifier A/B/C/D and observed duration/approximate words.
- K/D duplicate count and the timestamp of at least one incident.
- Built-in or external keyboard and target application.
- Whether Kanata process was running, whether Punto was *fully exited*, and which Kanata diagnostic mode was used.
- Observer TSV plus Kanata input diagnostic logs when applicable.
- `kbdtest stats` output when available, including whether it covered only one interface.
- Build output and executable SHA256 if the experimental Kanata binary was compiled.

No conclusion or driver patch should be proposed until the evidence identifies a reproducible boundary where the event count changes.
