# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project scope

`Robim.Tools.ProgramNanny` is a Windows-only C++ utility that periodically prunes old files from configured directories. It is a standalone Visual Studio project living under `robim_execution/src/`; the other siblings (`Robim.Execution.*`) are unrelated to it and have their own solutions at the repo root. Treat this directory as a self-contained project — its `.sln` is here, not at the repo root.

## Build

- Toolchain: Visual Studio 2022, MSBuild, `PlatformToolset` v143 (Release|x64 uses v143; Debug|x64 uses v145 in the vcxproj — be aware before changing toolset settings).
- Primary target is **x64**; the Win32 configurations exist but are not wired up with include/lib paths and won't link.
- External dependencies:
  - **wxWidgets** via the `WXWIN` environment variable (`$(WXWIN)\include`, `$(WXWIN)\include\msvc`, `$(WXWIN)\lib\vc_x64_lib`). Must be installed and `WXWIN` must be set for the build to succeed.
  - **nlohmann/json** and **spdlog** are vendored under `lib/include/`, `lib/nlohmann/`, `lib/spdlog/`.
- Build/clean from this directory:
  ```
  msbuild Robim.Tools.ProgramNanny.sln /p:Configuration=Release /p:Platform=x64
  msbuild Robim.Tools.ProgramNanny.sln /t:Clean   /p:Configuration=Release /p:Platform=x64
  ```
- Output goes to `bin/x64/{Debug,Release}/`, intermediate to `obj/x64/...`. The runtime expects `config.json` and `logs/` next to the exe — `config.json` is copied as a project `<None>` item.
- There are no automated tests in this project.

## Runtime / CLI surface

`Robim.Tools.ProgramNanny.cpp` is the CLI dispatcher. With no arguments it falls through to `MyApp::StartAppWindow` (the wxWidgets GUI). Verbs:

- `--pre-delete` — moves expired files into `DeletedFiles/` next to the exe (safe, reversible).
- `--clean-up-pre-deleted` — recursively deletes `DeletedFiles/` (irreversible).
- `--create-task {--pre-delete|--clean-up-pre-deleted|--all}` — registers Windows scheduled tasks via `schtasks.exe`.
- `--remove-task {...}` — unregisters them.
- `--gui` / `--help`.

The two-phase delete (pre-delete → clean-up) is the central safety design: never short-circuit it. Files are moved, not deleted, until clean-up runs. `delete_inplace` per-entry opts out of the staging directory.

## Architecture

- **`Robim.Tools.ProgramNanny.cpp`** — `main`, argument parsing, branches to GUI or CLI verbs.
- **`MyApp.{h,cpp}`** — wxWidgets app and `MyFrame` GUI. The GUI invokes the same `DeleteOldFilesByConfigFile` / `CleanUpPreDeletedFiles` / `WinTaskManager` functions as the CLI; do not duplicate logic between the two paths.
- **`FileUtils.{h,cpp}`** — config schema (`ConfigEntry`, `RootConfig`), JSON read/write (nlohmann), include/exclude wildcard matching (translated to regex), folder size walking, and the actual delete/move logic. `getAbslutePath()` resolves a relative path against CWD first, then the exe directory — this is the lookup rule used for `config.json`.
- **`WinTaskManager.{h,cpp}`** — thin wrapper over `schtasks.exe` for create/remove/query. Schedule strings are the schtasks `/sc` codes (`MINUTE`, `HOURLY`, `DAILY`, `WEEKLY`, `MONTHLY`, ...).
- **`ConfigEditor.{h,cpp}`** — additional config-editing helpers used by the GUI.
- **`ProgramNanny.h`** — shared constants (version string, scheduled-task names). When the version or task names change, update here only — both CLI and GUI read these.
- **`rp_log.{h,cpp}`** — spdlog wrapper. `RP_LOG_Init("logs/ProgramNanny.log")` is called from `main`; logs go to `logs/` next to the exe.

## Config (`config.json`) semantics

- `root_dir` is prepended to each entry's `dir_name` when it is not absolute (see `from_json` for `RootConfig`). Storing relative paths in the file and an absolute `root_dir` is the intended pattern; the GUI converts back to relative on save when the entry sits under `root_dir`.
- `keep_hours: 0` means "match immediately" (used together with `includes` to prune specific subdirs aggressively).
- `includes` / `excludes` are `;`-separated wildcard patterns (`*`, `?`).
- `enable: false` skips the entry; `delete_inplace: true` deletes without staging into `DeletedFiles/`.

## Conventions

- Source files are UTF-8; the project sets `/utf-8` and `SetConsoleOutputCP(CP_UTF8)`. User-facing strings (CLI and GUI) are in Simplified Chinese — keep new strings consistent with the existing language.
- Commit messages in this repo follow Conventional Commits in Chinese (`feat(tools): ...`, `fix(cut): ...`, etc.).
