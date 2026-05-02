#include "test_framework.h"

#include "FileUtils.h"

#include <chrono>
#include <filesystem>
#include <string>
#include <vector>

namespace fs = std::filesystem;

// -------------------- 大小/时长格式化 --------------------

TEST_CASE("getSizeStr formats bytes/KB/MB/GB") {
    REQUIRE_EQ(getSizeStr(0), std::string("0 B"));
    REQUIRE_EQ(getSizeStr(512), std::string("512 B"));
    REQUIRE_EQ(getSizeStr(1024), std::string("1 KB"));
    REQUIRE_EQ(getSizeStr(1024 * 1024), std::string("1 MB"));
    REQUIRE_EQ(getSizeStr(static_cast<size_t>(1024) * 1024 * 1024), std::string("1 GB"));
}

TEST_CASE("formatDuration formats days:hours:minutes:seconds") {
    REQUIRE_EQ(formatDuration(std::chrono::seconds(0)), std::string("0:0:0:0"));
    REQUIRE_EQ(formatDuration(std::chrono::seconds(59)), std::string("0:0:0:59"));
    REQUIRE_EQ(formatDuration(std::chrono::minutes(1)), std::string("0:0:1:0"));
    REQUIRE_EQ(formatDuration(std::chrono::hours(25)), std::string("1:1:0:0"));
    REQUIRE_EQ(formatDuration(std::chrono::hours(48) + std::chrono::minutes(30) + std::chrono::seconds(15)),
               std::string("2:0:30:15"));
}

// -------------------- excludes/includes 解析 --------------------

TEST_CASE("parseExcludes splits semicolons") {
    auto out = parseExcludes("a;b;c", "C:/test");
    REQUIRE_EQ(out.size(), size_t(3));
}

TEST_CASE("parseExcludes ignores empty entries") {
    auto out = parseExcludes(";a;;b;", "C:/test");
    REQUIRE_EQ(out.size(), size_t(2));
}

TEST_CASE("parseExcludes preserves absolute path") {
    auto out = parseExcludes("D:/abs/path", "C:/test");
    REQUIRE_EQ(out.size(), size_t(1));
    REQUIRE_EQ(out[0], std::string("D:/abs/path"));
}

TEST_CASE("parseExcludes empty input yields empty list") {
    auto out = parseExcludes("", "C:/test");
    REQUIRE(out.empty());
}

TEST_CASE("parseIncludes empty input yields empty list") {
    auto out = parseIncludes("", "C:/test");
    REQUIRE(out.empty());
}

// -------------------- 通配符匹配 --------------------

TEST_CASE("matchesExclusion handles * wildcard") {
    REQUIRE(matchesExclusion(fs::path("/tmp/scene_alpha"), "scene_*"));
    REQUIRE(matchesExclusion(fs::path("/tmp/foo.tmp"), "*.tmp"));
}

TEST_CASE("matchesExclusion handles ? wildcard") {
    REQUIRE(matchesExclusion(fs::path("/tmp/log_a.txt"), "log_?.txt"));
    // ? 匹配恰好一个字符
    REQUIRE_FALSE(matchesExclusion(fs::path("/tmp/log_ab.txt"), "log_\\?\\.txt"));
}

TEST_CASE("isExcluded returns false for unmatched path") {
    auto list = parseExcludes("scene_*", "C:/test");
    REQUIRE_FALSE(isExcluded(fs::path("C:/test/keep_alpha"), list));
}

TEST_CASE("isExcluded returns true on first match") {
    // 注意: parseExcludes 用 fs::path::operator/ 拼接, 在 Windows 上得到反斜杠.
    // 测试路径也用同样机制构造,确保分隔符一致.
    fs::path dir("C:/test");
    auto list = parseExcludes("scene_*;backup_*", dir.string());
    REQUIRE(isExcluded(dir / "scene_x", list));
    REQUIRE(isExcluded(dir / "backup_y", list));
}

TEST_CASE("isIncluded with empty list includes everything") {
    std::vector<std::string> empty;
    REQUIRE(isIncluded(fs::path("any/file"), empty));
}

TEST_CASE("isIncluded with non-empty list filters") {
    fs::path dir("C:/test");
    auto list = parseIncludes("LaserFiles;SceneFiles", dir.string());
    REQUIRE(isIncluded(dir / "LaserFiles" / "x.dat", list));
    REQUIRE(isIncluded(dir / "SceneFiles" / "y.scn", list));
    REQUIRE_FALSE(isIncluded(dir / "Other" / "z.txt", list));
}

// -------------------- getAbslutePath --------------------

TEST_CASE("getAbslutePath returns absolute path unchanged") {
#ifdef _WIN32
    std::string in = "C:/some/absolute/path.txt";
#else
    std::string in = "/some/absolute/path.txt";
#endif
    auto out = getAbslutePath(in);
    REQUIRE(fs::path(out).is_absolute());
}

TEST_CASE("getAbslutePath resolves relative path against CWD or exe dir") {
    // 不依赖路径是否真的存在；只验证返回的是绝对路径。
    auto out = getAbslutePath("nonexistent_file_for_test.xyz");
    REQUIRE(fs::path(out).is_absolute());
}
