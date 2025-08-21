using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Service.Planner
{
    /// <summary>
    /// 表示缓存结果的值类型
    /// </summary>
    /// <typeparam name="T">结果类型</typeparam>
    public readonly struct CacheResult<T> : IEquatable<CacheResult<T>>
    {
        private readonly T _value;

        /// <summary>
        /// 获取缓存的值
        /// </summary>
        public T Value => HasValue ? _value : throw new InvalidOperationException("Result does not have a value");

        /// <summary>
        /// 获取一个值，指示结果是否包含值
        /// </summary>
        public bool HasValue { get; }

        /// <summary>
        /// 获取一个值，指示结果是否来自缓存
        /// </summary>
        public bool IsCached { get; }

        /// <summary>
        /// 初始化一个新的缓存结果实例
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private CacheResult(T value, bool hasValue, bool isCached)
        {
            _value = value;
            HasValue = hasValue;
            IsCached = isCached;
        }

        /// <summary>
        /// 创建包含值的缓存结果
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CacheResult<T> FromValue(T value, bool isCached = false)
        {
            return new CacheResult<T>(value, true, isCached);
        }

        /// <summary>
        /// 创建空缓存结果
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CacheResult<T> Empty(bool isCached = false)
        {
            return new CacheResult<T>(default!, false, isCached);
        }

        /// <summary>
        /// 获取结果值或默认值
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T GetValueOrDefault(T defaultValue = default!)
        {
            return HasValue ? _value : defaultValue;
        }

        /// <summary>
        /// 尝试获取结果值
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetValue(out T value)
        {
            value = _value;
            return HasValue;
        }

        // 实现相等性比较
        public override bool Equals(object obj) => obj is CacheResult<T> other && Equals(other);

        public bool Equals(CacheResult<T> other)
        {
            if (HasValue != other.HasValue) return false;
            if (IsCached != other.IsCached) return false;
            if (!HasValue) return true;
            return EqualityComparer<T>.Default.Equals(_value, other._value);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 23 + HasValue.GetHashCode();
                hash = hash * 23 + IsCached.GetHashCode();
                if (HasValue)
                {
                    hash = hash * 23 + (_value?.GetHashCode() ?? 0);
                }
                return hash;
            }
        }

        public override string ToString()
        {
            if (!HasValue) return $"Empty, IsCached: {IsCached}";
            return $"{_value}, IsCached: {IsCached}";
        }

        public static bool operator ==(CacheResult<T> left, CacheResult<T> right) => left.Equals(right);
        public static bool operator !=(CacheResult<T> left, CacheResult<T> right) => !left.Equals(right);

        // 隐式转换操作符，方便使用
        public static implicit operator CacheResult<T>(T value) => FromValue(value);
    }

    /// <summary>
    /// 计算缓存接口
    /// </summary>
    public interface IComputationCache
    {
        /// <summary>
        /// 获取计算结果。
        /// 如果 tags 相同且缓存存在，就直接返回缓存结果。
        /// 否则执行计算函数，并将结果写入缓存。
        /// </summary>
        /// <typeparam name="TResult">结果类型</typeparam>
        /// <param name="tag">用于区分输入的标识（可以是字符串、任意类型的哈希值）</param>
        /// <param name="computeFunc">实际的计算函数</param>
        /// <param name="forceRecompute">是否强制重新计算</param>
        /// <returns>缓存结果包装器</returns>
        Task<CacheResult<TResult>> GetOrComputeAsync<TResult>(string tag, Func<Task<TResult>> computeFunc, bool forceRecompute = false);

        /// <summary>
        /// 判断某个tag的缓存是否存在。
        /// </summary>
        Task<bool> ExistsAsync(string tag);

        /// <summary>
        /// 直接写入缓存（预热或外部计算的结果）。
        /// </summary>
        Task SetAsync<TResult>(string tag, TResult value);

        /// <summary>
        /// 清除缓存。
        /// </summary>
        /// <param name="tag"></param>
        /// <returns>返回是否清除成功</returns>
        Task<bool> ClearAsync(string tag);

        /// <summary>
        /// 清理所有缓存
        /// </summary>
        /// <returns></returns>
        Task ClearAllAsync();
    }
}
