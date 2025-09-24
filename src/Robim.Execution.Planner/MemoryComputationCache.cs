using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Planner
{
    public class MemoryComputationCache : IComputationCache
    {
        //用内存缓存来测试加速效果，创建线程安全字典ConcurrentDictionary
        private readonly ConcurrentDictionary<string, object> _cache = new();

        public  Task<CacheResult<TResult>> GetOrComputeAsync<TResult>(
            object objTag,
            Func<Task<TResult>> computeFunc,
            bool forceRecompute = false)
        {          
            string tag = objTag.ToString();
            //如果不强制重算，并且能查到缓存结果
            if (!forceRecompute && _cache.TryGetValue(tag, out var cached))
            {
                Console.WriteLine($"[缓存命中] Key: {tag}| 时间: {DateTime.Now:HH:mm:ss.fff}");
                return Task.FromResult(CacheResult<TResult>.FromValue((TResult)cached, isCached: true));
            }

            //如果缓存键不一样，就执行规划并且将结果缓存
            Console.WriteLine($"[缓存未命中] Key: {tag} | 时间: {DateTime.Now:HH:mm:ss.fff}");
            return ComputeAndCacheAsync(tag, computeFunc);

        }      


        private async Task<CacheResult<TResult>> ComputeAndCacheAsync<TResult>(
            string tag,
            Func<Task<TResult>> computeFunc)
        {
            var result = await computeFunc();
            _cache[tag] = result;
            Console.WriteLine($"[新增缓存] Key: {tag} | 类型: {typeof(TResult).Name} | 当前缓存数: {_cache.Count}");
            return CacheResult<TResult>.FromValue(result);
        }

        public Task<bool> ExistsAsync(string tag) =>
            Task.FromResult(_cache.ContainsKey(tag));

        public Task SetAsync<TResult>(string tag, TResult value)
        {
            _cache[tag] = value;
            return Task.CompletedTask;
        }

        public Task<bool> ClearAsync(string tag) =>
            Task.FromResult(_cache.TryRemove(tag, out _));

        public Task ClearAllAsync()
        {
            _cache.Clear();
            return Task.CompletedTask;
        }
    }
}
