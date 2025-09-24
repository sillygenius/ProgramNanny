using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace Robim.Execution.Planner
{
    

    public class SqliteComputationCache : IComputationCache, IDisposable
    {
        
        //实现线程锁，确保多线程环境下数据库操作的安全性,SemaphoreSlim支持异步方法
        //第一个 1：初始可用许可数（同时允许 1 个线程进入）,第二个 1：最大许可数（最多允许 1 个线程同时访问）
        private readonly SemaphoreSlim _lock = new(1, 1);

        private readonly TimeSpan _lockTimeout = TimeSpan.FromSeconds(5);


        //数据库连接
        private readonly SqliteConnection _connection;
        public SqliteComputationCache(string dbPath = "computation_cache.db")
        {
            Console.WriteLine($"[SQLite缓存] 初始化数据库: {Path.GetFullPath(dbPath)}");
            _connection = new SqliteConnection($"Data Source={dbPath}");
            _connection.Open();
            InitializeDatabase();
            Console.WriteLine($"[SQLite缓存] 数据库连接成功 | 路径: {Path.GetFullPath(dbPath)}");
        }

        private void InitializeDatabase()
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText = @"
            CREATE TABLE IF NOT EXISTS ComputationCache (
                Key TEXT PRIMARY KEY,
                Value TEXT NOT NULL,
                LastUpdated DATETIME DEFAULT CURRENT_TIMESTAMP
            )";
            cmd.ExecuteNonQuery();
            Console.WriteLine($"[SQLite缓存] 数据表初始化完成");
        }

        public async Task<CacheResult<TResult>> GetOrComputeAsync<TResult>(
            object objTag,
            Func<Task<TResult>> computeFunc,
            bool forceRecompute = false)
        {
            string tag = objTag.ToString();
            if (!await _lock.WaitAsync(_lockTimeout))
            {
              
                Console.WriteLine($"[SQLite缓存] 获取锁超时: Key={tag} | 等待时间: {_lockTimeout}");
                throw new TimeoutException("获取数据库锁超时");
            }
            //加锁
            await _lock.WaitAsync();
            try
            {
                // 强制重新计算
                if (forceRecompute)
                {
                    Console.WriteLine($"[SQLite缓存] 强制重算: {tag}");
                    var recomputeResult = await Task.Run(() => computeFunc());
                    await DirectInsertAsync(tag, recomputeResult);
                    return CacheResult<TResult>.FromValue(recomputeResult);
                }

                // 尝试从缓存读取
                var cached = await DirectGetAsync<TResult>(tag);
                if (cached.HasValue)
                {
                    Console.WriteLine($"[SQLite缓存] 命中: Key={tag} | 时间: {DateTime.Now:HH:mm:ss.fff}");
                    return CacheResult<TResult>.FromValue(cached.Value, isCached: true);
                }
                Console.WriteLine($"[SQLite缓存] 未命中: Key={tag} | 时间: {DateTime.Now:HH:mm:ss.fff}");
                // 计算并缓存结果
                var result = await Task.Run(() => computeFunc());
                await DirectInsertAsync(tag, result);
                Console.WriteLine($"[SQLite缓存] 新增: Key={tag} | 类型: {typeof(TResult).Name}");
                return CacheResult<TResult>.FromValue(result);
            }
            catch(Exception ex)
            {
                Console.WriteLine($"[SQLite缓存] 处理异常: Key={tag} | 错误: {ex.Message}");
                throw; // 重新抛出异常
            }
            finally
            {
                if (_lock.CurrentCount == 0) // 确保锁被释放
                {
                    _lock.Release();
                    Console.WriteLine($"[SQLite缓存] 强制释放锁: Key={tag}");
                }
            }
        }

        // 核心修复点：替换原 GetFromCacheAsync 为 DirectGetAsync
        private async Task<CacheResult<TResult>> DirectGetAsync<TResult>(string tag)
        {
            CheckConnectionState();

            var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT Value FROM ComputationCache WHERE Key = @key";
            cmd.Parameters.AddWithValue("@key", tag);

            try
            {
                await using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    return CacheResult<TResult>.FromValue(
                        JsonSerializer.Deserialize<TResult>(reader.GetString(0)),
                        isCached: true
                    );
                }
                return CacheResult<TResult>.Empty();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SQLite缓存] 查询异常: Key={tag} | 错误: {ex.Message}");
                throw;
            }
        }


        // 新增连接状态检查
        private void CheckConnectionState()
        {
            if (_connection.State != System.Data.ConnectionState.Open)
            {
                Console.WriteLine($"[SQLite缓存] 连接状态异常: {_connection.State}");
                _connection.Close();
                _connection.Open();
            }
        }

        private async Task DirectInsertAsync<TResult>(string tag, TResult value)
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText = "INSERT OR REPLACE INTO ComputationCache (Key, Value) VALUES (@key, @value)";
            cmd.Parameters.AddWithValue("@key", tag);
            cmd.Parameters.AddWithValue("@value", JsonSerializer.Serialize(value));
            await cmd.ExecuteNonQueryAsync();
        }


        private async Task<CacheResult<TResult>> GetFromCacheAsync<TResult>(string tag)
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT Value FROM ComputationCache WHERE Key = @key";
            cmd.Parameters.AddWithValue("@key", tag);

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ?
                CacheResult<TResult>.FromValue(JsonSerializer.Deserialize<TResult>(reader.GetString(0)), isCached: true) :
                CacheResult<TResult>.Empty();
        }

        public async Task<bool> ExistsAsync(string tag)
        {
            await _lock.WaitAsync();
            try
            {
                var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT 1 FROM ComputationCache WHERE Key = @key";
                cmd.Parameters.AddWithValue("@key", tag);
                return (await cmd.ExecuteScalarAsync()) != null;
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task SetAsync<TResult>(string tag, TResult value)
        {
            await _lock.WaitAsync();
            try
            {
                var cmd = _connection.CreateCommand();
                cmd.CommandText = @"
                INSERT OR REPLACE INTO ComputationCache (Key, Value)
                VALUES (@key, @value)";

                cmd.Parameters.AddWithValue("@key", tag);
                cmd.Parameters.AddWithValue("@value", JsonSerializer.Serialize(value));

                await cmd.ExecuteNonQueryAsync();
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task<bool> ClearAsync(string tag)
        {
            await _lock.WaitAsync();
            try
            {
                var cmd = _connection.CreateCommand();
                cmd.CommandText = "DELETE FROM ComputationCache WHERE Key = @key";
                cmd.Parameters.AddWithValue("@key", tag);
                return await cmd.ExecuteNonQueryAsync() > 0;
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task ClearAllAsync()
        {
            await _lock.WaitAsync();
            try
            {
                var cmd = _connection.CreateCommand();
                cmd.CommandText = "DELETE FROM ComputationCache";
                await cmd.ExecuteNonQueryAsync();
            }
            finally
            {
                _lock.Release();
            }
        }

        public void Dispose()
        {
            _lock?.Dispose();
            _connection?.Close();
            _connection?.Dispose();
        }
    }
}
