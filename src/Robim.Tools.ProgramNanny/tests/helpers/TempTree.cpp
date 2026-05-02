#include "TempTree.h"
#include <cstdio>
#include <fstream>
#include <random>
#include <system_error>

#include <windows.h>

namespace fs = std::filesystem;

static std::string randomToken() {
    static std::random_device rd;
    static std::mt19937 gen(rd());
    std::uniform_int_distribution<int> dist(0, 0xFFFFFF);
    char buf[16];
    std::snprintf(buf, sizeof(buf), "%06x", dist(gen));
    return buf;
}

TempTree::TempTree() {
    root_ = fs::temp_directory_path() / ("rt_progNanny_" + randomToken());
    fs::create_directories(root_);
}

TempTree::~TempTree() {
    std::error_code ec;
    fs::remove_all(root_, ec);
}

fs::path TempTree::touch(const std::string& relPath, std::chrono::seconds age,
                         const std::string& content) {
    auto p = root_ / relPath;
    fs::create_directories(p.parent_path());
    {
        std::ofstream f(p, std::ios::binary);
        f << content;
    }
    if (age.count() > 0) {
        auto sysTime = std::chrono::system_clock::now() - age;
        auto fileTime = std::chrono::clock_cast<fs::file_time_type::clock>(sysTime);
        std::error_code ec;
        fs::last_write_time(p, fileTime, ec);
    }
    return p;
}

fs::path TempTree::mkdir(const std::string& relPath) {
    auto p = root_ / relPath;
    fs::create_directories(p);
    return p;
}

fs::path TempTree::writeFile(const std::string& relPath, const std::string& content) {
    auto p = root_ / relPath;
    fs::create_directories(p.parent_path());
    std::ofstream f(p, std::ios::binary);
    f << content;
    return p;
}

bool TempTree::exists(const std::string& relPath) const {
    return fs::exists(root_ / relPath);
}

fs::path getTestExeDir() {
    wchar_t path[MAX_PATH];
    DWORD result = GetModuleFileNameW(NULL, path, MAX_PATH);
    if (result == 0) {
        return fs::current_path();
    }
    return fs::path(path).parent_path();
}

std::string toJsonPath(const fs::path& p) {
    std::string s = p.string();
    for (char& c : s) {
        if (c == '\\') c = '/';
    }
    return s;
}
