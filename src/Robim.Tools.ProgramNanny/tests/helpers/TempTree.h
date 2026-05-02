#pragma once
// 测试辅助：RAII 临时目录 + 受控 mtime。
// DeleteOldFiles 是基于 last_write_time 的，git 不保留 mtime，所以"过期文件"
// 必须 setup 时生成并把 mtime 倒推。

#include <chrono>
#include <filesystem>
#include <string>

class TempTree {
public:
    TempTree();
    ~TempTree();

    TempTree(const TempTree&) = delete;
    TempTree& operator=(const TempTree&) = delete;

    const std::filesystem::path& root() const { return root_; }

    // 创建文件，相对于 root()。若给 age，把 mtime 倒推 age。
    std::filesystem::path touch(const std::string& relPath,
                                std::chrono::seconds age = std::chrono::seconds(0),
                                const std::string& content = "x");

    // 确保目录存在（含中间路径）。
    std::filesystem::path mkdir(const std::string& relPath);

    // 写文本文件，覆盖已有内容。返回写入路径。
    std::filesystem::path writeFile(const std::string& relPath, const std::string& content);

    bool exists(const std::string& relPath) const;

private:
    std::filesystem::path root_;
};

// 测试程序自身所在目录（用来断言 DeletedFiles/ 状态——Pre-Delete 把文件搬到 <exe>/DeletedFiles）。
std::filesystem::path getTestExeDir();

// 把路径转为 JSON 字符串安全的形式（反斜杠 → 正斜杠），避免手写 JSON 时转义麻烦。
std::string toJsonPath(const std::filesystem::path& p);
