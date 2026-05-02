#include "rp_log.h"
#include "WinTaskManager.h"
#include <iostream>
#include <windows.h>
#include <string>
#include <shlwapi.h> // 需要链接 Shlwapi.lib
#pragma comment(lib, "Shlwapi.lib")



// 获取当前进程的可执行文件路径（宽字符版本）
std::wstring getExecutablePath() {
    wchar_t path[MAX_PATH];
    DWORD result = GetModuleFileNameW(NULL, path, MAX_PATH);
    if (result == 0) {
        std::wcerr << L"无法获取可执行文件路径，错误码: " << GetLastError() << std::endl;
        exit(1);
    }
    return std::wstring(path);
}

// 获取可执行文件所在的目录
std::wstring getExecutableDirectory(const std::wstring& exePath) {
    std::wstring directory = exePath;
    PathRemoveFileSpecW(directory.data()); // 移除文件名，只保留目录路径
    return directory;
}


void WinTaskManager::createScheduledTask(const std::wstring& taskName, const std::wstring& exePath, const std::wstring& params, const std::wstring& sc, const std::wstring& st) {
	const std::wstring& exePath_ = exePath.empty() ? getExecutablePath() : exePath;
	const std::wstring& exeDir = getExecutableDirectory(exePath_);
    std::wstring command = L"schtasks /create /tn \"" + taskName + L"\" /tr \"";
    command += exePath_ + L" " + params;
    // /f: overwrite existing task without prompting
    command += L"\" /sc " + sc + L" /st " + st + L" /sd 2025-05-01 /f";

    int result = _wsystem(command.c_str());
    if (result == 0) {
        std::wcout << L"计划任务已成功创建！" << std::endl;
    }
    else {
        std::wcerr << L"创建计划任务失败，错误码：" << result << std::endl;
    }
}


//void WinTaskManager::createScheduledTask(const std::wstring& exePath, const std::wstring& exeDir) {
//    std::wstring command = L"schtasks /create /tn \"MyDailyTask\" /tr \"";
//    command += exePath;
//    command += L"\" /sc daily /st 01:00 /sd 2025-05-01 /rl HIGHEST /ru SYSTEM /f";
//
//    int result = _wsystem(command.c_str());
//    if (result == 0) {
//        std::wcout << L"计划任务已成功创建！" << std::endl;
//    }
//    else {
//        std::wcerr << L"创建计划任务失败，错误码：" << result << std::endl;
//    }
//}



void WinTaskManager::removeScheduledTask(const std::wstring& taskName) {
    std::wstring command = L"schtasks /delete /tn \"" + taskName + L"\" /f";
    int result = _wsystem(command.c_str());
    if (result == 0) {
        std::wcout << L"计划任务已成功删除！" << std::endl;
    }
    else {
        std::wcerr << L"删除计划任务失败，错误码：" << result << std::endl;
    }
}

#include <memory>
#include <array>

// 用于执行并获取命令行输出的宽字符辅助函数
std::wstring execWCommand(const std::wstring& cmd) {
    std::wstring result;
    // 使用 _popen 执行命令并读取默认的多字节输出
    // 将宽字符命令转换为多字节字符串（系统默认 ANSI）
    int size_needed = WideCharToMultiByte(CP_ACP, 0, cmd.c_str(), -1, NULL, 0, NULL, NULL);
    std::string ansiCmd(size_needed, 0);
    WideCharToMultiByte(CP_ACP, 0, cmd.c_str(), -1, &ansiCmd[0], size_needed, NULL, NULL);

    std::array<char, 256> buffer;
    std::unique_ptr<FILE, decltype(&_pclose)> pipe(_popen(ansiCmd.c_str(), "rt"), _pclose);
    if (!pipe) {
        return L"";
    }

    std::string ansiResult;
    while (fgets(buffer.data(), buffer.size(), pipe.get()) != nullptr) {
        ansiResult += buffer.data();
    }

    // 将输出转换为宽字符
    if (!ansiResult.empty()) {
        int wsize = MultiByteToWideChar(CP_OEMCP, 0, ansiResult.c_str(), -1, NULL, 0);
        result.resize(wsize - 1);
        MultiByteToWideChar(CP_OEMCP, 0, ansiResult.c_str(), -1, &result[0], wsize);
    }

    return result;
}

bool WinTaskManager::getScheduledTaskInfo(const std::wstring& taskName, std::wstring& sc, std::wstring& st) {
    std::wstring command = L"schtasks /query /tn \"" + taskName + L"\" /xml";
    std::wstring xmlOutput = execWCommand(command);
    if (xmlOutput.empty() || xmlOutput.find(L"ERROR:") != std::wstring::npos) {
        return false;
    }

    // 解析执行时间 StartBoundary (例如: <StartBoundary>2025-05-01T01:00:00</StartBoundary>)
    size_t startBoundaryPos = xmlOutput.find(L"<StartBoundary>");
    if (startBoundaryPos != std::wstring::npos) {
        startBoundaryPos += 15;
        size_t startBoundaryEnd = xmlOutput.find(L"</StartBoundary>", startBoundaryPos);
        if (startBoundaryEnd != std::wstring::npos) {
            std::wstring startBoundary = xmlOutput.substr(startBoundaryPos, startBoundaryEnd - startBoundaryPos);
            size_t timePos = startBoundary.find(L'T');
            if (timePos != std::wstring::npos && startBoundary.length() >= timePos + 6) {
                // 提取 HH:MM
                st = startBoundary.substr(timePos + 1, 5);
            }
        }
    }

    // 粗略解析频率 (ScheduleByDay, ScheduleByWeek, etc.)
    if (xmlOutput.find(L"<ScheduleByDay>") != std::wstring::npos) {
        sc = L"DAILY";
    } else if (xmlOutput.find(L"<ScheduleByWeek>") != std::wstring::npos) {
        sc = L"WEEKLY";
    } else if (xmlOutput.find(L"<ScheduleByMonth>") != std::wstring::npos || xmlOutput.find(L"<ScheduleByMonthDayOfWeek>") != std::wstring::npos) {
        sc = L"MONTHLY";
    } else if (xmlOutput.find(L"<TimeTrigger>") != std::wstring::npos) { 
        if (xmlOutput.find(L"<Repetition>") != std::wstring::npos) {
            if (xmlOutput.find(L"<Interval>PT1M") != std::wstring::npos) sc = L"MINUTE";
            else sc = L"HOURLY"; // 默认匹配，可扩展
        } else {
            sc = L"ONCE";
        }
    }

    return true;
}

//
//int wmain(int argc, wchar_t* argv[]) {
//    if (argc < 2) {
//        std::wcerr << L"用法: " << argv[0] << L" --create-task 或 " << argv[0] << L" --remove-task" << std::endl;
//        return 1;
//    }
//
//    std::wstring arg = argv[1];
//    std::wstring exePath = getExecutablePath();
//
//    if (arg == L"--create-task") {
//        createScheduledTask(exePath);
//    }
//    else if (arg == L"--remove-task") {
//        removeScheduledTask();
//    }
//    else {
//        std::wcerr << L"无效的参数: " << arg << std::endl;
//        std::wcerr << L"用法: " << argv[0] << L" --create-task 或 " << argv[0] << L" --remove-task" << std::endl;
//        return 1;
//    }
//
//    return 0;
//}