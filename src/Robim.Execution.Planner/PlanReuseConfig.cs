using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Planner
{
    public static class PlanConfigFileHelper
    {
        // 共享文件路径
        public static string ConfigFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Robim", "PlanConfig", "useNestPlan.txt");

        //强制重算
        public static string ForceRecalcConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "Robim", "PlanConfig", "forceRecalc.txt");

        // 静态构造函数（无返回类型、无参数、名称和类名一致）
        static PlanConfigFileHelper()
        {
            var dir1 = Path.GetDirectoryName(ConfigFilePath);
            if (!Directory.Exists(dir1))
            {
                Directory.CreateDirectory(dir1); // 确保目录存在
            }

            var dir2 = Path.GetDirectoryName(ForceRecalcConfigPath);
            if (!Directory.Exists(dir2))
            {
                Directory.CreateDirectory(dir2); // 确保目录存在
            }
        }


        public static bool ReadUseNestPlan()
        {
            try
            {
                // 文件不存在时返回默认值 true（开启）
                if (!File.Exists(ConfigFilePath))
                {
                    return true;
                }

                // 加文件锁，避免多进程读写冲突
                using (var stream = new FileStream(ConfigFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                {
                    var content = reader.ReadToEnd().Trim().ToLower();
                    // 解析失败时返回默认值 true
                    return bool.TryParse(content, out var state) ? state : true;
                }
            }
            catch (Exception)
            {
                // 异常时返回默认值 true，避免程序崩溃
                return true;
            }
        }

        public static void WriteUseNestPlan(bool isEnabled)
        {
            try
            {
                // 加文件锁，避免多进程冲突
                using (var stream = new FileStream(ConfigFilePath, FileMode.Create, FileAccess.Write, FileShare.Read))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(isEnabled.ToString().ToLower()); // 写入 "true" 或 "false"
                }
            }
            catch (Exception ex)
            {
                // 可选：添加日志，方便调试
                Console.WriteLine($"写入规划状态失败：{ex.Message}");
            }
        }

        public static bool ReadForceRecalc()
        {
            try
            {
                // 默认值：false，不强制重算
                if (!File.Exists(ForceRecalcConfigPath))
                {
                    return false;
                }
                    
                using (var stream = new FileStream(ForceRecalcConfigPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                {
                    var content = reader.ReadToEnd().Trim().ToLower();
                    return bool.TryParse(content, out var state) ? state : false;
                }
            }
            catch (Exception)
            {
                return false; 
            }
        }

        public static void WriteForceRecalc(bool isForce)
        {
            try
            {
                using (var stream = new FileStream(ForceRecalcConfigPath, FileMode.Create, FileAccess.Write, FileShare.Read))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(isForce.ToString().ToLower());
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"写入强制重算状态失败：{ex.Message}");
            }
        }

    }
}
