using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Workflow
{
    /// <summary>
    /// Activity执行上下文，主要用于执行环境和参数的传递
    /// </summary>
    public class ActivityContext : ICloneable
    {
        /// <summary>
        /// 参数字典
        /// </summary>
        public Dictionary<string, object> Paramters { get; } = new Dictionary<string, object>();

        /// <summary>
        /// 构造函数
        /// </summary>
        public ActivityContext()
        {

        }

        /// <summary>
        /// 拷贝构造函数
        /// </summary>
        /// <param name="activityContext"></param>
        public ActivityContext(ActivityContext activityContext)
        {
            foreach(var p in activityContext.Paramters)
            {
                Paramters.Add(p.Key, p.Value);
            }
        }

        /// <summary>
        /// 获取参数
        /// </summary>
        /// <typeparam name="T">参数类型</typeparam>
        /// <param name="paramName">参数名称</param>
        /// <param name="defaultValue">默认值（未设置的时候的取值）</param>
        /// <returns></returns>
        public T? GetParam<T>(string paramName, T? defaultValue = default)
        {
            if (Paramters.ContainsKey(paramName))
            {
                var v = Paramters[paramName];
                return (T)v;
            }

            return defaultValue;
        }

        /// <summary>
        /// 设置参数
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="paramName"></param>
        /// <param name="data"></param>
        public void SetParam<T>(string paramName, T data)
        {
            Paramters[paramName] = data;
        }

        /// <summary>
        /// 移除参数
        /// </summary>
        /// <param name="paramName"></param>
        /// <returns></returns>
        public bool RemoveParam(string paramName)
        {
            return Paramters.Remove(paramName);
        }

        /// <summary>
        /// 判断参数是否存
        /// </summary>
        /// <param name="paramName"></param>
        /// <returns></returns>
        public bool HasParam(string paramName)
        {
            return Paramters.ContainsKey(paramName);
        }

        /// <summary>
        /// ICloneable接口实现
        /// </summary>
        /// <returns></returns>
        object ICloneable.Clone()
        {
            return this.Clone();
        }

        /// <summary>
        /// 复制函数
        /// </summary>
        /// <returns></returns>
        public virtual ActivityContext Clone()
        {
            return new ActivityContext(this);
        }
    }


    /// <summary>
    /// 支持Data数据的上下文
    /// </summary>
    /// <typeparam name="TData"></typeparam>
    public class ActivityContext<TData> : ActivityContext
    {
        /// <summary>
        /// Data属性，用于存储主要数据
        /// </summary>
        public TData Data { get; set; }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="data"></param>
        public ActivityContext(TData data)
        {
            Data = data;
        }

        /// <summary>
        /// 拷贝构造函数
        /// </summary>
        /// <param name="activityContext"></param>
        public ActivityContext(ActivityContext<TData> activityContext)
            :base(activityContext)
        {
            Data = activityContext.Data;
        }

        /// <summary>
        /// 重载复制功能
        /// </summary>
        /// <returns></returns>
        public override ActivityContext Clone()
        {
            return new ActivityContext<TData>(this);
        }
    }

}
