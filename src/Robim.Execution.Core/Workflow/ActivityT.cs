
using Microsoft.Extensions.Logging;
using Serilog.Core;
using System;

namespace Robim.Execution.Workflow
{
    /// <summary>
    /// Activity支持模板
    /// </summary>
    /// <typeparam name="TContext"></typeparam>
    public class Activity<TContext> : Activity where TContext : ActivityContext
    {
        /// <summary>
        /// 构造函数
        /// </summary>
        public Activity() : base()
        {
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="func"></param>
        public Activity(Func<ActivityContext, Task<ActivityResult>> func)
            :base(func)
        {
        }

        /// <summary>
        /// 重置基类OnBeforeExecute
        /// 执行前调用，返回失败则阻止继续执行
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override async Task<bool> OnBeforeExecute(ActivityContext activityContext)
        {
            return await OnBeforeExecute((TContext)activityContext);
        }

        /// <summary>
        /// 重置基类OnAfterExecute
        /// 执行后调用，返回失败会导致Activy执行结果返回错误
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override async Task<bool> OnAfterExecute(ActivityContext activityContext)
        {
            return await OnAfterExecute((TContext)activityContext);
        }

        /// <summary>
        /// 带有TContext类型参数的OnBeforeExecute
        ///  执行前调用，返回失败则阻止继续执行
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<bool> OnBeforeExecute(TContext activityContext)
        {
            return await base.OnBeforeExecute(activityContext);
        }

        /// <summary>
        /// 带有TContext类型参数的OnAfterExecute
        /// 执行后调用，返回失败会导致Activy执行结果返回错误
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<bool> OnAfterExecute(TContext activityContext)
        {
            return await base.OnAfterExecute(activityContext);
        }


        /// <summary>
        /// 保存当前工作流的检查点
        /// </summary>
        public virtual void SaveCheckpoint()
        {
        }

        /// <summary>
        /// 恢复工作流到最近的检查点
        /// </summary>
        public virtual void RestoreFromCheckpoint()
        {
        }

    }
}
