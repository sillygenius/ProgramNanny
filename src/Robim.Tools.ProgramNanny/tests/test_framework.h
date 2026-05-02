#pragma once
// Minimal self-contained test framework for ProgramNanny tests.
// API mimics Catch2 just enough that swapping in catch2/catch_amalgamated.hpp later
// only requires changing this file. Keep it small on purpose.

#include <functional>
#include <iostream>
#include <sstream>
#include <stdexcept>
#include <string>
#include <vector>

namespace rt {

struct TestCase {
    std::string name;
    std::function<void()> fn;
    const char* file;
    int line;
};

inline std::vector<TestCase>& registry() {
    static std::vector<TestCase> r;
    return r;
}

struct AssertionFailure : std::runtime_error {
    using std::runtime_error::runtime_error;
};

struct Registrar {
    Registrar(const char* name, std::function<void()> fn, const char* file, int line) {
        registry().push_back({name, std::move(fn), file, line});
    }
};

inline int runAll(const std::string& filter = "") {
    int passed = 0, failed = 0, skipped = 0;
    for (const auto& tc : registry()) {
        if (!filter.empty() && tc.name.find(filter) == std::string::npos) {
            ++skipped;
            continue;
        }
        try {
            tc.fn();
            std::cout << "[ OK ] " << tc.name << "\n";
            ++passed;
        } catch (const AssertionFailure& e) {
            std::cout << "[FAIL] " << tc.name << "\n        " << e.what() << "\n";
            ++failed;
        } catch (const std::exception& e) {
            std::cout << "[FAIL] " << tc.name << " (unhandled: " << e.what() << ")\n";
            ++failed;
        } catch (...) {
            std::cout << "[FAIL] " << tc.name << " (unknown exception)\n";
            ++failed;
        }
    }
    std::cout << "\n--- " << passed << " passed, " << failed << " failed";
    if (skipped) std::cout << ", " << skipped << " skipped";
    std::cout << " ---\n";
    return failed == 0 ? 0 : 1;
}

} // namespace rt

#define RT_CONCAT_INNER(a, b) a##b
#define RT_CONCAT(a, b) RT_CONCAT_INNER(a, b)
#define RT_UNIQUE(name) RT_CONCAT(name, __LINE__)

#define TEST_CASE(test_name)                                                                            \
    static void RT_UNIQUE(rt_test_fn_)();                                                               \
    static ::rt::Registrar RT_UNIQUE(rt_test_reg_)(test_name, &RT_UNIQUE(rt_test_fn_), __FILE__, __LINE__); \
    static void RT_UNIQUE(rt_test_fn_)()

#define REQUIRE(expr)                                                                  \
    do {                                                                               \
        if (!(expr)) {                                                                 \
            std::ostringstream _rt_oss;                                                \
            _rt_oss << __FILE__ << ":" << __LINE__ << "  REQUIRE(" #expr ") failed";   \
            throw ::rt::AssertionFailure(_rt_oss.str());                               \
        }                                                                              \
    } while (0)

#define REQUIRE_FALSE(expr) REQUIRE(!(expr))

#define REQUIRE_EQ(a, b)                                                               \
    do {                                                                               \
        const auto& _rt_a = (a);                                                       \
        const auto& _rt_b = (b);                                                       \
        if (!(_rt_a == _rt_b)) {                                                       \
            std::ostringstream _rt_oss;                                                \
            _rt_oss << __FILE__ << ":" << __LINE__                                     \
                    << "  REQUIRE_EQ(" #a ", " #b ") failed: " << _rt_a << " != " << _rt_b; \
            throw ::rt::AssertionFailure(_rt_oss.str());                               \
        }                                                                              \
    } while (0)
