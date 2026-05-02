#include "test_framework.h"

#include "FileUtils.h"
#include "helpers/TempTree.h"

#include <nlohmann/json.hpp>
#include <filesystem>
#include <string>

namespace fs = std::filesystem;
using nlohmann::json;

// -------------------- readConfig 默认值与兼容性 --------------------

TEST_CASE("readConfig defaults delete_inplace to false (legacy config compat)") {
    TempTree tree;
    auto cfgPath = tree.writeFile("config.json", R"({
        "root_dir": "C:/some/root",
        "configs": [
            { "dir_name": "Logs", "keep_hours": 24 }
        ]
    })");

    RootConfig cfg;
    REQUIRE(readConfig(cfgPath.string(), cfg));
    REQUIRE_EQ(cfg.configs.size(), size_t(1));
    REQUIRE_FALSE(cfg.configs[0].delete_inplace);
    // 同时确认其它默认值
    REQUIRE(cfg.configs[0].enable);
    REQUIRE_EQ(cfg.configs[0].includes, std::string(""));
    REQUIRE_EQ(cfg.configs[0].excludes, std::string(""));
}

TEST_CASE("readConfig loads delete_inplace=true") {
    TempTree tree;
    auto cfgPath = tree.writeFile("config.json", R"({
        "root_dir": "C:/r",
        "configs": [
            { "dir_name": "Cache", "keep_hours": 0, "delete_inplace": true }
        ]
    })");

    RootConfig cfg;
    REQUIRE(readConfig(cfgPath.string(), cfg));
    REQUIRE(cfg.configs[0].delete_inplace);
}

TEST_CASE("readConfig loads delete_inplace=false explicitly") {
    TempTree tree;
    auto cfgPath = tree.writeFile("config.json", R"({
        "root_dir": "C:/r",
        "configs": [
            { "dir_name": "Cache", "keep_hours": 0, "delete_inplace": false }
        ]
    })");

    RootConfig cfg;
    REQUIRE(readConfig(cfgPath.string(), cfg));
    REQUIRE_FALSE(cfg.configs[0].delete_inplace);
}

TEST_CASE("readConfig fails on missing file") {
    RootConfig cfg;
    REQUIRE_FALSE(readConfig("definitely_does_not_exist.json", cfg));
}

TEST_CASE("readConfig fails on malformed JSON") {
    TempTree tree;
    auto cfgPath = tree.writeFile("bad.json", "{ this is not json");
    RootConfig cfg;
    REQUIRE_FALSE(readConfig(cfgPath.string(), cfg));
}

// -------------------- root_dir 拼接逻辑 --------------------

TEST_CASE("readConfig prepends root_dir to relative dir_name") {
    TempTree tree;
    auto cfgPath = tree.writeFile("config.json", R"({
        "root_dir": "C:/myroot",
        "configs": [
            { "dir_name": "Sub", "keep_hours": 1 }
        ]
    })");

    RootConfig cfg;
    REQUIRE(readConfig(cfgPath.string(), cfg));
    auto p = fs::path(cfg.configs[0].dir_name);
    REQUIRE(p.is_absolute());
    REQUIRE_EQ(p.filename().string(), std::string("Sub"));
}

TEST_CASE("readConfig leaves absolute dir_name unchanged when prepending") {
    TempTree tree;
    auto cfgPath = tree.writeFile("config.json", R"({
        "root_dir": "C:/myroot",
        "configs": [
            { "dir_name": "D:/abs/path", "keep_hours": 1 }
        ]
    })");

    RootConfig cfg;
    REQUIRE(readConfig(cfgPath.string(), cfg));
    auto p = fs::path(cfg.configs[0].dir_name);
    REQUIRE(p.is_absolute());
    // 绝对 rhs 替换 lhs，盘符应是 D
    REQUIRE_EQ(p.root_name().string(), std::string("D:"));
}

// -------------------- to_json / from_json 往返 --------------------

TEST_CASE("ConfigEntry JSON round-trip preserves all fields including delete_inplace") {
    ConfigEntry in;
    in.dir_name = "Cache";
    in.keep_hours = std::chrono::hours(72);
    in.includes = "*.tmp;*.bak";
    in.excludes = "keep_*";
    in.enable = true;
    in.delete_inplace = true;

    json j = in;
    ConfigEntry out = j.get<ConfigEntry>();

    REQUIRE_EQ(out.dir_name, in.dir_name);
    REQUIRE_EQ(out.keep_hours.count(), in.keep_hours.count());
    REQUIRE_EQ(out.includes, in.includes);
    REQUIRE_EQ(out.excludes, in.excludes);
    REQUIRE_EQ(out.enable, in.enable);
    REQUIRE_EQ(out.delete_inplace, in.delete_inplace);
}

TEST_CASE("ConfigEntry to_json includes delete_inplace key") {
    ConfigEntry in;
    in.dir_name = "X";
    in.keep_hours = std::chrono::hours(0);
    in.delete_inplace = true;

    json j = in;
    REQUIRE(j.contains("delete_inplace"));
    REQUIRE_EQ(j["delete_inplace"].get<bool>(), true);
}

// -------------------- 多 entry --------------------

TEST_CASE("readConfig loads multiple entries") {
    TempTree tree;
    auto cfgPath = tree.writeFile("config.json", R"({
        "root_dir": "C:/r",
        "configs": [
            { "dir_name": "A", "keep_hours": 1, "enable": true,  "delete_inplace": false },
            { "dir_name": "B", "keep_hours": 2, "enable": false, "delete_inplace": true  },
            { "dir_name": "C", "keep_hours": 3 }
        ]
    })");

    RootConfig cfg;
    REQUIRE(readConfig(cfgPath.string(), cfg));
    REQUIRE_EQ(cfg.configs.size(), size_t(3));

    REQUIRE(cfg.configs[0].enable);
    REQUIRE_FALSE(cfg.configs[0].delete_inplace);

    REQUIRE_FALSE(cfg.configs[1].enable);
    REQUIRE(cfg.configs[1].delete_inplace);

    // 第三项缺省 enable=true、delete_inplace=false
    REQUIRE(cfg.configs[2].enable);
    REQUIRE_FALSE(cfg.configs[2].delete_inplace);
}
