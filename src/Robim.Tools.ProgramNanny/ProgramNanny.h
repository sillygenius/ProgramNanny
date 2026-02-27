#pragma once

#include <string>

// Central constants for both CLI and GUI.
// Update here to change behavior across the whole app.

// Version
inline constexpr const wchar_t* PROGRAM_NANNY_VERSION = L"2026-02-27";
inline const std::wstring PROGRAM_NANNY_VERSION_WSTR{ PROGRAM_NANNY_VERSION };

// Scheduled task names
inline constexpr const wchar_t* PROGRAM_NANNY_TASK_PRE_DELETE = L"Robim.Tools.ProgramNanny_PreDelete";
inline constexpr const wchar_t* PROGRAM_NANNY_TASK_CLEAN_UP = L"Robim.Tools.ProgramNanny_CleanUp";

inline const std::wstring PROGRAM_NANNY_TASK_PRE_DELETE_WSTR{ PROGRAM_NANNY_TASK_PRE_DELETE };
inline const std::wstring PROGRAM_NANNY_TASK_CLEAN_UP_WSTR{ PROGRAM_NANNY_TASK_CLEAN_UP };
