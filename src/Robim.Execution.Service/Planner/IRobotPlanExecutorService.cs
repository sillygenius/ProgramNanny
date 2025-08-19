using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Service.Planner
{
    public interface IRobotPlanExecutorService
    {
        /// <summary>
        /// 执行规划流程
        /// </summary>
        Task<PlanExecutionResult> ExecutePlanAsync(PlanExecutionRequest request);

        
    }

    /// <summary>
    /// 规划执行结果
    /// </summary>
    public class PlanExecutionResult
    {

        /// <summary>
        /// 规划结果
        /// </summary>
        public Robim.Data.Process.Project? Project { get; set; }

        /// <summary>
        /// 规划是否成功
        /// </summary>
        public bool IsSuccess { get; set; }

        /// <summary>
        /// 是否复用了规划
        /// </summary>
        public bool WasReused { get; set; }

        /// <summary>
        /// 复用规划了的地方
        /// </summary>
        public Dictionary<string, object>? Parameters { get; set; }

    }


    /// <summary>
    /// 规划执行请求
    /// </summary>
    public class PlanExecutionRequest
    {
        /// <summary>
        /// 请求规划的project
        /// </summary>
        public Robim.Data.Process.Project Project { get; set; }

        /// <summary>
        /// 强制重新规划标志
        /// </summary>
        public bool ForceReplanning { get; set; }

        /// <summary>
        /// 规划策略
        /// </summary>
        public ProcessReuseStrategy RecommendedStrategy;

        /// <summary>
        /// 其他参数
        /// </summary>
        public Dictionary<string, object>? Parameters { get; set; }
    }
}
