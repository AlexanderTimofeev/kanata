# Keyboard Duplication Diagnostics Kit Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Provide safe, buildable diagnostic tools and self-contained runbook for reproducing intermittent K/D duplicates with or without Kanata.

**Architecture:** Read-only independent Raw Input observer; PowerShell build and evidence scripts; detailed operator guide. Preserve all Kanata and KMDF input paths.

**Tech Stack:** C# Windows Forms (.NET Framework 4.x), Windows user32 Raw Input, Windows PowerShell 5.1, Git.

**Spec:** `docs/superpowers/specs/2026-11-30-keyboard-duplication-diagnostics-design.md`

## Global Constraints
- Driver `kbdf` and Kanata key-processing code unchanged.
- No `RIDEV_NOLEGACY`, keyboard hook, injection, automatic app launches, service/reset/registry changes.
- Observer records only K/D physical key events and K/D characters typed into its own test area, not full text.
- Incident captures 30 seconds before and 10 seconds after a manual button click.
- No project-wide compilation until user builds on another computer; use static checks and disclose limitation.

## Review Focus
1. Observer closed unexpectedly: keyboard continues working, because there are no input hooks.
2. Raw Input registration failure: visible error, no claims of collection.
3. Repeated key-down with no key-up: flagged as repeat/suspect, not proven double tap.
4. Captures spanning 30+ seconds: frozen pre-history survives post-capture delay.
5. Privacy: no broad key, text, window title, device path, network or auto-upload recorded.

### Task 1: Diagnostic specification and static contract tests
- [ ] Create spec and plan.
- [ ] Add independent tests that assert safe source properties and script entry points.
- [ ] Run tests before implementation and verify failure due missing kit.

### Task 2: Standalone observer
- [ ] Implement `tools/keyboard-diagnostics/KeyboardObserver.cs` (WinForms; `WndProc` receives `WM_INPUT`; `GetRawInputData` tracks VK/scancode K,D).
- [ ] Implement incident snapshot/marker logic, bounded history, no content capture.
- [ ] Implement `tools/keyboard-diagnostics/build-observer.ps1`, no app execution.
- [ ] Run static contract tests; document Windows compile not run.

### Task 3: Operator scripts and runbook
- [ ] Implement `scripts/build-kanata-diagnostics.ps1` with `check` / `release`.
- [ ] Implement `tools/keyboard-diagnostics/collect-evidence.ps1`, read-only state snapshot + opt-in log copies and ZIP.
- [ ] Add `docs/keyboard-duplication-diagnostics.md` including 4-mode matrix, interpretation, safe stop, privacy, and recovery warning.
- [ ] Parse PowerShell scripts with Windows parser without executing build steps.

### Task 4: Review, commit, and handoff
- [ ] Run static contract checks, `git diff --check`, Git status, verify no driver/main input files changed.
- [ ] Review C# P/Invoke signatures and limitations against official Microsoft Win32 documentation.
- [ ] Commit to `feature/keyboard-duplication-diagnostics-20261130`.
- [ ] Do not merge/push to `own_driver` if validation reveals issues; report exact limitation.
