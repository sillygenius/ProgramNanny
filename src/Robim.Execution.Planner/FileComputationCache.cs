using Google.Protobuf;
using Newtonsoft.Json;
using Robim.Data;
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
            string tag,
            Func<Task<TResult>> computeFunc,
            bool forceRecompute = false) 
        {
            var filePath = GetCacheFilePath(tag);

            // 1. 尝试从缓存读取
            if (!forceRecompute && File.Exists(filePath))
            {
                await _fileLock.WaitAsync(_lockTimeout);
                try
                {
                    // 读取文件字节（与_resourceProxyDomainService.LoadContentByResourceIdAsync一致）
                    byte[] fileBytes = await File.ReadAllBytesAsync(filePath);

                    // 转换为JSON字符串（与现有代码流程一致）
                    string json = Encoding.UTF8.GetString(fileBytes);
                    var process = Utility.FromJson<Robim.Data.Process.Process>(json, true);
                    Console.WriteLine($"[JSON缓存] 命中: {tag} | 大小: {fileBytes.Length / 1024}KB");
                    return CacheResult<TResult>.FromValue((TResult)(object)process, true);
                }
                catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException)
                {
                    Console.WriteLine($"[JSON缓存] 文件损坏: {tag} | {ex.Message}");
                    File.Delete(filePath);
                }
                finally
                {
                    _fileLock.Release();
                }
            }

            // 2. 计算并存储
            Console.WriteLine($"[JSON缓存] 未命中: {tag}");
            var computedResult = await computeFunc();
            await StoreValueAsync(filePath, computedResult);
            return CacheResult<TResult>.FromValue(computedResult);
        }

        private async Task StoreValueAsync<TResult>(string filePath, TResult value)
        {
            await _fileLock.WaitAsync(_lockTimeout);
            try
            {
                // 使用Utility.ToJson序列化（与现有代码流程一致）
                if (value is Robim.Data.Process.Process process)
                {
                    // 使用明确的类型调用Utility.ToJson
                    var json = Utility.ToJson<Robim.Data.Process.Process>(process);
                    // 存储为UTF8字节（与_resourceProxyDomainService保存方式一致）
                    byte[] bytes = Encoding.UTF8.GetBytes(json);
                    await File.WriteAllBytesAsync(filePath, bytes);
                }

                
            }
            finally
            {
                _fileLock.Release();
            }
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
            using var sha256 = SHA256.Create();
            var hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(tag));
            var hashString = BitConverter.ToString(hashBytes).Replace("-", "").Substring(0, 16);
            return Path.Combine(_cacheDirectory, $"{hashString}.json");
        }

        public void Dispose()
        {
            _fileLock?.Dispose();
        }
    }
}
