#include "test_framework.h"

#include "FileUtils.h"
#include "helpers/TempTree.h"

#include <chrono>
#include <filesystem>
#include <string>

namespace fs = std::filesystem;

// 辅助：构造 config.json 写入 tree，目标 dir_name 用绝对路径。
static fs::path makeConfig(TempTree& tree,
                           const fs::path& dirAbs,
                           int keepHours,
                           bool deleteInplace = false,
                           const std::string& includes = "",
                           const std::string& excludes = "")
{
    std::string content;
    content += "{\n";
    content += "  \"root_dir\": \"" + toJsonPath(tree.root()) + "\",\n";
    content += "  \"configs\": [\n";
    content += "    {\n";
    content += "      \"dir_name\": \"" + toJsonPath(dirAbs) + "\",\n";
    content += "      \"keep_hours\": " + std::to_string(keepHours) + ",\n";
    content += "      \"enable\": true,\n";
    content += "      \"delete_inplace\": " + std::string(deleteInplace ? "true" : "false") + ",\n";
    content += "      \"includes\": \"" + includes + "\",\n";
    content += "      \"excludes\": \"" + excludes + "\"\n";
    content += "    }\n";
    content += "  ]\n";
    content += "}\n";
    return tree.writeFile("config.json", content);
}

// 每个测试开头/结尾都要清场，因为 DeletedFiles/ 是 <exe>/DeletedFiles 全局共享。
struct DeletedFilesScope {
    DeletedFilesScope()  { CleanUpPreDeletedFiles(); }
    ~DeletedFilesScope() { CleanUpPreDeletedFiles(); }
};

// -------------------- 基本：保留时长过滤 --------------------

TEST_CASE("DeleteOldFiles removes files older than keep_hours, keeps newer") {
    DeletedFilesScope guard;
    TempTree tree;
    auto target = tree.mkdir("data");
    tree.touch("data/old.txt", std::chrono::hours(48));
    tree.touch("data/new.txt", std::chrono::seconds(1));

    auto cfg = makeConfig(tree, target, /*keepHours=*/24);
    REQUIRE(DeleteOldFilesByConfigFile(cfg.string()));

    REQUIRE_FALSE(fs::exists(target / "old.txt"));
    REQUIRE(fs::exists(target / "new.txt"));
}

// -------------------- 预删除（默认）vs 原地删除 --------------------

TEST_CASE("Pre-delete mode stages file under <exe>/DeletedFiles") {
    DeletedFilesScope guard;
    TempTree tree;
    auto target = tree.mkdir("data");
    tree.touch("data/old.txt", std::chrono::hours(48));

    auto cfg = makeConfig(tree, target, 24, /*delete_inplace=*/false);
    REQUIRE(DeleteOldFilesByConfigFile(cfg.string()));

    // 源不存在，<exe>/DeletedFiles/data/old.txt 存在。
    REQUIRE_FALSE(fs::exists(target / "old.txt"));
    auto staged = getTestExeDir() / "DeletedFiles" / "data" / "old.txt";
    REQUIRE(fs::exists(staged));
}

TEST_CASE("In-place mode bypasses DeletedFiles staging") {
    DeletedFilesScope guard;
    TempTree tree;
    auto target = tree.mkdir("data");
    tree.touch("data/old.txt", std::chrono::hours(48));

    auto cfg = makeConfig(tree, target, 24, /*delete_inplace=*/true);
    REQUIRE(DeleteOldFilesByConfigFile(cfg.string()));

    // 源不存在，且 <exe>/DeletedFiles 完全没被创建（因为 guard 一开始 cleanup 过了）。
    REQUIRE_FALSE(fs::exists(target / "old.txt"));
    REQUIRE_FALSE(fs::exists(getTestExeDir() / "DeletedFiles"));
}

// -------------------- CleanUpPreDeletedFiles --------------------

TEST_CASE("CleanUpPreDeletedFiles removes the staging directory") {
    DeletedFilesScope guard;
    TempTree tree;
    auto target = tree.mkdir("data");
    tree.touch("data/old.txt", std::chrono::hours(48));

    auto cfg = makeConfig(tree, target, 24);
    REQUIRE(DeleteOldFilesByConfigFile(cfg.string()));
    REQUIRE(fs::exists(getTestExeDir() / "DeletedFiles"));   // 应当先存在

    REQUIRE(CleanUpPreDeletedFiles());
    REQUIRE_FALSE(fs::exists(getTestExeDir() / "DeletedFiles"));
}

TEST_CASE("CleanUpPreDeletedFiles is idempotent on missing dir") {
    DeletedFilesScope guard;
    REQUIRE_FALSE(fs::exists(getTestExeDir() / "DeletedFiles"));
    REQUIRE(CleanUpPreDeletedFiles());     // 不存在也算成功
}

// -------------------- excludes / includes / keep_hours=0 --------------------

TEST_CASE("excludes pattern keeps matched files alive") {
    DeletedFilesScope guard;
    TempTree tree;
    auto target = tree.mkdir("data");
    tree.touch("data/expire.txt", std::chrono::hours(48));
    tree.touch("data/skip_me.txt", std::chrono::hours(48));

    auto cfg = makeConfig(tree, target, 24, false, /*includes=*/"", /*excludes=*/"skip_*");
    REQUIRE(DeleteOldFilesByConfigFile(cfg.string()));

    REQUIRE_FALSE(fs::exists(target / "expire.txt"));
    REQUIRE(fs::exists(target / "skip_me.txt"));
}

TEST_CASE("includes pattern restricts deletion scope") {
    DeletedFilesScope guard;
    TempTree tree;
    auto target = tree.mkdir("data");
    tree.touch("data/sub1/x.txt", std::chrono::hours(48));
    tree.touch("data/sub2/y.txt", std::chrono::hours(48));

    auto cfg = makeConfig(tree, target, 24, false, /*includes=*/"sub1");
    REQUIRE(DeleteOldFilesByConfigFile(cfg.string()));

    REQUIRE_FALSE(fs::exists(target / "sub1" / "x.txt"));
    REQUIRE(fs::exists(target / "sub2" / "y.txt"));
}

TEST_CASE("keep_hours=0 with includes deletes immediately matching subset") {
    DeletedFilesScope guard;
    TempTree tree;
    auto target = tree.mkdir("data");
    tree.touch("data/cache/a.txt", std::chrono::seconds(1));    // 全新
    tree.touch("data/keep/b.txt", std::chrono::seconds(1));     // 全新

    auto cfg = makeConfig(tree, target, 0, /*delete_inplace=*/true, /*includes=*/"cache");
    REQUIRE(DeleteOldFilesByConfigFile(cfg.string()));

    REQUIRE_FALSE(fs::exists(target / "cache" / "a.txt"));
    REQUIRE(fs::exists(target / "keep" / "b.txt"));
}

// -------------------- enable=false --------------------

TEST_CASE("disabled entry is skipped entirely") {
    DeletedFilesScope guard;
    TempTree tree;
    auto target = tree.mkdir("data");
    tree.touch("data/old.txt", std::chrono::hours(48));

    std::string cfgContent;
    cfgContent += "{\n";
    cfgContent += "  \"root_dir\": \"" + toJsonPath(tree.root()) + "\",\n";
    cfgContent += "  \"configs\": [\n";
    cfgContent += "    { \"dir_name\": \"" + toJsonPath(target) + "\", \"keep_hours\": 24, \"enable\": false }\n";
    cfgContent += "  ]\n";
    cfgContent += "}\n";
    auto cfg = tree.writeFile("config.json", cfgContent);

    REQUIRE(DeleteOldFilesByConfigFile(cfg.string()));
    REQUIRE(fs::exists(target / "old.txt"));   // enable=false 整条跳过
}

// -------------------- 不存在的目录 --------------------

TEST_CASE("missing target directory does not crash") {
    DeletedFilesScope guard;
    TempTree tree;
    fs::path nonexistent = tree.root() / "no_such_dir";
    auto cfg = makeConfig(tree, nonexistent, 24);
    // 函数返回 true（整体流程未失败），目录缺失只警告
    REQUIRE(DeleteOldFilesByConfigFile(cfg.string()));
}
