#include "test_framework.h"
#include <spdlog/spdlog.h>
#include <string>

int main(int argc, char** argv) {
    // 抑制 spdlog 输出，避免被测函数的日志污染测试输出。
    // 排查测试时可注释这一行重新打开。
    spdlog::set_level(spdlog::level::off);

    std::string filter;
    if (argc > 1) filter = argv[1];
    return rt::runAll(filter);
}
