using Google.Protobuf;
using Newtonsoft.Json;
using Robim.Data;
using Robim.Data.Process.Cutting;
using RP.Common.Json;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using static Robim.Execution.Planner.NestPlanner;
using static Robim.Execution.Planner.NestPlanner.MacroPlanFactors;


namespace Robim.Execution.Planner
{


    public class FileComputationCache : IComputationCache, IDisposable
    {
        private readonly string _cacheDirectory;
        private readonly SemaphoreSlim _fileLock = new(1, 1);
        private readonly TimeSpan _lockTimeout = TimeSpan.FromSeconds(3);

        public FileComputationCache(string cacheDir = "PlanCache")
        {
            _cacheDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, cacheDir);
            Directory.CreateDirectory(_cacheDirectory);
            Console.WriteLine($"[文件缓存] 初始化目录: {_cacheDirectory}");
        }

        public async Task<CacheResult<TResult>> GetOrComputeAsync<TResult>(
            object tagObj,
            Func<Task<TResult>> computeFunc,
            bool forceRecompute = false)
        {
            if (tagObj is not MacroCacheTag cacheTag)
                throw new ArgumentException("tagObj必须是MacroCacheTag类型");

            string tag = cacheTag.Tag;
            var currentMacro = cacheTag.OriginalMacro;
            var currentWaypoints = cacheTag.Waypoints;
            var currentFactors = cacheTag.Factors;

            //获取文件路径
            var filePath = GetCacheFilePath(tag);

            // 1. 尝试从缓存读取
            if (!forceRecompute && File.Exists(filePath))
            {
                await _fileLock.WaitAsync(_lockTimeout);
                try
                {
                    // 读取文件字节
                    byte[] fileBytes = await File.ReadAllBytesAsync(filePath);

                    // 转换为JSON字符串
                    string json = Encoding.UTF8.GetString(fileBytes);

                    //反序列化
                    var cachedMacro = Utility.FromJson<Robim.Data.Process.Cutting.Macro>(json, true);
                    if (AreMacrosEquivalent(cachedMacro, currentMacro))
                    {
                        Console.WriteLine($"[缓存命中] {tag}");

                        var result = new MacroPlanResult
                        {
                            Process = cachedMacro.PlannedProcess,
                            PlanFactors = currentFactors // 使用请求时的factors
                        };
                        return CacheResult<TResult>.FromValue((TResult)(object)result, true);
                        //return CacheResult<TResult>.FromValue(
                        //    (TResult)(object)cachedMacro.PlannedProcess,
                        //    isCached: true);
                    }


                    //var process = Utility.FromJson<Robim.Data.Process.Process>(json, true);

                    //var macroInfo = ParseMacroInfoFromTag(tag);

                    //// 添加详细的调试信息
                    //Console.WriteLine($"[规划数据] 命中 - " +
                    //    $"macro: {macroInfo.SerialNumber}, " +
                    //    $"{macroInfo.Position}, " +
                    //    $"文件大小: {fileBytes.Length / 1024}KB, ");

                    ////Console.WriteLine($"[JSON缓存] 命中: {tag} | 大小: {fileBytes.Length / 1024}KB");
                    //return CacheResult<TResult>.FromValue((TResult)(object)process, true);
                }
                catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException)
                {
                    Console.WriteLine($"[规划数据] 文件损坏: {tag} | {ex.Message}");
                    File.Delete(filePath);
                }
                finally
                {
                    _fileLock.Release();
                }
            }

            // 2. 计算并存储
            Console.WriteLine($"[规划数据] 未命中: {tag}");

            var computedResult = await computeFunc();
            if (computedResult is MacroPlanResult macroPlanResult)
            {
                // 情况1：结果是MacroPlanResult
                currentMacro.PlannedProcess = macroPlanResult.Process;
            }


            // 6. 更新当前宏的PlannedProcess
            //currentMacro.PlannedProcess = computedProcess as Robim.Data.Process.Process            

            //var computedResult = await computeFunc();
            await StoreValueAsync(filePath, currentMacro);
            return CacheResult<TResult>.FromValue(computedResult);
        }

        //20250923
        private bool AreMacrosEquivalent(Robim.Data.Process.Cutting.Macro cachedMacro, Robim.Data.Process.Cutting.Macro currentMacro)
        {
            // 精确比较工艺坐标
            var cachedPoses = ExtractAllWaypointPoses(cachedMacro);
            var currentPoses = ExtractAllWaypointPoses(currentMacro);
            var result = ArePosesSimilar(cachedPoses, currentPoses);

            return result;
        }

        public static bool ArePosesSimilar(List<WaypointPose> poses1, List<WaypointPose> poses2)
        {
            // 1. 数量检查
            if (poses1.Count != poses2.Count)
                return false;

            // 2. 逐个位姿比较
            for (int i = 0; i < poses1.Count; i++)
            {
                var p1 = poses1[i];
                var p2 = poses2[i];

                // 位置容差比较（单位：米）
                const double positionTolerance = 1e-2; 
                if (Math.Abs(p1.X - p2.X) > positionTolerance ||
                    Math.Abs(p1.Y - p2.Y) > positionTolerance ||
                    Math.Abs(p1.Z - p2.Z) > positionTolerance)
                {
                    return false;
                }

                // 旋转容差比较（单位：弧度）
                const double rotationTolerance = 0.001; 
                if (!AreQuaternionsSimilar(p1.QX, p1.QY, p1.QZ, p1.QW,
                                          p2.QX, p2.QY, p2.QZ, p2.QW,
                                          rotationTolerance))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool AreQuaternionsSimilar(double qx1, double qy1, double qz1, double qw1,
                                                 double qx2, double qy2, double qz2, double qw2,
                                                 double tolerance)
        {
            // 方法1：四元数点积法（更准确）
            double dot = qx1 * qx2 + qy1 * qy2 + qz1 * qz2 + qw1 * qw2;
            double angle = 2 * Math.Acos(Math.Min(Math.Abs(dot), 1.0));
            return angle <= tolerance;
        }

        private async Task StoreValueAsync<TResult>(string filePath, TResult value)
        {
            await _fileLock.WaitAsync(_lockTimeout);
            try
            {
                // 使用Utility.ToJson序列化
                if (value is Robim.Data.Process.Cutting.Macro macro)
                {
                    // 使用明确的类型调用Utility.ToJson
                    var json = Utility.ToJson<Robim.Data.Process.Cutting.Macro>(macro);
                    // 存储为UTF8字节
                    byte[] bytes = Encoding.UTF8.GetBytes(json);
                    await File.WriteAllBytesAsync(filePath, bytes);
                }


            }
            finally
            {
                _fileLock.Release();
            }
        }

        // 从tag中解析宏信息
        private (string SerialNumber, string Position) ParseMacroInfoFromTag(string tag)
        {
            var parts = tag.Split('_');
            if (parts.Length >= 3)
            {
                return (parts[1], parts[2]);
            }
            return ("Unknown", "Unknown");
        }

        public async Task<bool> ExistsAsync(string tag)
        {
            var filePath = GetCacheFilePath(tag);
            return await Task.FromResult(File.Exists(filePath));
        }

        public async Task SetAsync<TResult>(string tag, TResult value)
        {
            var filePath = GetCacheFilePath(tag);
            await StoreValueAsync(filePath, value);
        }

        public async Task<bool> ClearAsync(string tag)
        {
            var filePath = GetCacheFilePath(tag);
            try
            {
                if (!await _fileLock.WaitAsync(_lockTimeout))
                    return false;

                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                    return true;
                }
                return false;
            }
            finally
            {
                _fileLock.Release();
            }
        }

        public async Task ClearAllAsync()
        {
            try
            {
                if (!await _fileLock.WaitAsync(_lockTimeout))
                    throw new TimeoutException("清理缓存超时");

                foreach (var file in Directory.GetFiles(_cacheDirectory))
                {
                    File.Delete(file);
                }
                Console.WriteLine($"[文件缓存] 已清空目录");
            }
            finally
            {
                _fileLock.Release();
            }
        }

        private string GetCacheFilePath(string tag)
        {

            // 提取关键信息：SerialNumber 和 Position
            string[] cacheName = tag.Split('_');
            if (cacheName.Length >= 3)
            {
                string serialNumber = cacheName[1];
                string position = cacheName[2];

                // 计算短哈希（取前8位，避免文件名过长）
                using var sha256 = SHA256.Create();
                byte[] hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(tag));
                string shortHash = BitConverter.ToString(hashBytes).Replace("-", "").Substring(0, 8);

                // 组合成文件名：Macro_SerialNumber_Position_ShortHash.json
                return Path.Combine(_cacheDirectory, $"Macro_{serialNumber}_{position}_{shortHash}.json");
            }

            // 如果tag格式不符合预期，回退到纯哈希模式
            using var fallbackSha = SHA256.Create();
            var fallbackHash = BitConverter.ToString(fallbackSha.ComputeHash(Encoding.UTF8.GetBytes(tag)))
                .Replace("-", "")
                .Substring(0, 16);
            return Path.Combine(_cacheDirectory, $"{fallbackHash}.json");

        }

        public void Dispose()
        {
            _fileLock?.Dispose();
        }
    }

    /// <summary>
    /// 文件存储结构
    /// </summary>
    

    //#region 原始文件缓存代码
    //public class FileComputationCache : IComputationCache, IDisposable
    //{
    //    private readonly string _cacheDirectory;
    //    private readonly SemaphoreSlim _fileLock = new(1, 1);
    //    private readonly TimeSpan _lockTimeout = TimeSpan.FromSeconds(3);

    //    public FileComputationCache(string cacheDir = "PlanCache")
    //    {
    //        _cacheDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, cacheDir);
    //        Directory.CreateDirectory(_cacheDirectory);
    //        Console.WriteLine($"[文件缓存] 初始化目录: {_cacheDirectory}");
    //    }

    //    public async Task<CacheResult<TResult>> GetOrComputeAsync<TResult>(
    //        string tag,
    //        Func<Task<TResult>> computeFunc,
    //        bool forceRecompute = false)
    //    {
    //        var filePath = GetCacheFilePath(tag);

    //        // 1. 尝试从缓存读取
    //        if (!forceRecompute && File.Exists(filePath))
    //        {
    //            await _fileLock.WaitAsync(_lockTimeout);
    //            try
    //            {
    //                // 读取文件字节
    //                byte[] fileBytes = await File.ReadAllBytesAsync(filePath);

    //                // 转换为JSON字符串
    //                string json = Encoding.UTF8.GetString(fileBytes);
    //                var process = Utility.FromJson<Robim.Data.Process.Process>(json, true);

    //                var macroInfo = ParseMacroInfoFromTag(tag);

    //                // 添加详细的调试信息
    //                Console.WriteLine($"[规划数据] 命中 - " +
    //                    $"macro: {macroInfo.SerialNumber}, " +
    //                    $"{macroInfo.Position}, " +
    //                    $"文件大小: {fileBytes.Length / 1024}KB, ");

    //                //Console.WriteLine($"[JSON缓存] 命中: {tag} | 大小: {fileBytes.Length / 1024}KB");
    //                return CacheResult<TResult>.FromValue((TResult)(object)process, true);
    //            }
    //            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException)
    //            {
    //                Console.WriteLine($"[规划数据] 文件损坏: {tag} | {ex.Message}");
    //                File.Delete(filePath);
    //            }
    //            finally
    //            {
    //                _fileLock.Release();
    //            }
    //        }

    //        // 2. 计算并存储
    //        Console.WriteLine($"[规划数据] 未命中: {tag}");
    //        var computedResult = await computeFunc();
    //        await StoreValueAsync(filePath, computedResult);
    //        return CacheResult<TResult>.FromValue(computedResult);
    //    }

    //    private async Task StoreValueAsync<TResult>(string filePath, TResult value)
    //    {
    //        await _fileLock.WaitAsync(_lockTimeout);
    //        try
    //        {
    //            // 使用Utility.ToJson序列化（与现有代码流程一致）
    //            if (value is Robim.Data.Process.Process process)
    //            {
    //                // 使用明确的类型调用Utility.ToJson
    //                var json = Utility.ToJson<Robim.Data.Process.Process>(process);
    //                // 存储为UTF8字节（与_resourceProxyDomainService保存方式一致）
    //                byte[] bytes = Encoding.UTF8.GetBytes(json);
    //                await File.WriteAllBytesAsync(filePath, bytes);
    //            }


    //        }
    //        finally
    //        {
    //            _fileLock.Release();
    //        }
    //    }

    //    // 从tag中解析宏信息
    //    private (string SerialNumber, string Position) ParseMacroInfoFromTag(string tag)
    //    {
    //        var parts = tag.Split('_');
    //        if (parts.Length >= 3)
    //        {
    //            return (parts[1], parts[2]);
    //        }
    //        return ("Unknown", "Unknown");
    //    }

    //    public async Task<bool> ExistsAsync(string tag)
    //    {
    //        var filePath = GetCacheFilePath(tag);
    //        return await Task.FromResult(File.Exists(filePath));
    //    }

    //    public async Task SetAsync<TResult>(string tag, TResult value)
    //    {
    //        var filePath = GetCacheFilePath(tag);
    //        await StoreValueAsync(filePath, value);
    //    }

    //    public async Task<bool> ClearAsync(string tag)
    //    {
    //        var filePath = GetCacheFilePath(tag);
    //        try
    //        {
    //            if (!await _fileLock.WaitAsync(_lockTimeout))
    //                return false;

    //            if (File.Exists(filePath))
    //            {
    //                File.Delete(filePath);
    //                return true;
    //            }
    //            return false;
    //        }
    //        finally
    //        {
    //            _fileLock.Release();
    //        }
    //    }

    //    public async Task ClearAllAsync()
    //    {
    //        try
    //        {
    //            if (!await _fileLock.WaitAsync(_lockTimeout))
    //                throw new TimeoutException("清理缓存超时");

    //            foreach (var file in Directory.GetFiles(_cacheDirectory))
    //            {
    //                File.Delete(file);
    //            }
    //            Console.WriteLine($"[文件缓存] 已清空目录");
    //        }
    //        finally
    //        {
    //            _fileLock.Release();
    //        }
    //    }

    //    private string GetCacheFilePath(string tag)
    //    {

    //        // 提取关键信息：SerialNumber 和 Position
    //        string[] cacheName = tag.Split('_');
    //        if (cacheName.Length >= 3)
    //        {
    //            string serialNumber = cacheName[1];
    //            string position = cacheName[2];

    //            // 计算短哈希（取前8位，避免文件名过长）
    //            using var sha256 = SHA256.Create();
    //            byte[] hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(tag));
    //            string shortHash = BitConverter.ToString(hashBytes).Replace("-", "").Substring(0, 8);

    //            // 组合成文件名：Macro_SerialNumber_Position_ShortHash.json
    //            return Path.Combine(_cacheDirectory, $"Macro_{serialNumber}_{position}_{shortHash}.json");
    //        }

    //        // 如果tag格式不符合预期，回退到纯哈希模式
    //        using var fallbackSha = SHA256.Create();
    //        var fallbackHash = BitConverter.ToString(fallbackSha.ComputeHash(Encoding.UTF8.GetBytes(tag)))
    //            .Replace("-", "")
    //            .Substring(0, 16);
    //        return Path.Combine(_cacheDirectory, $"{fallbackHash}.json");

    //    }

    //    public void Dispose()
    //    {
    //        _fileLock?.Dispose();
    //    }
    //}
    //#endregion


}
