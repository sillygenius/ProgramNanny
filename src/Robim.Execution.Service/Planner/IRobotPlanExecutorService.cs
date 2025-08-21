using Robim.Data.Process;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RDP = Robim.Data.Process;

namespace Robim.Execution.Service.Planner
{
    public interface IRobotPlanExecutorService
    {
        /// <summary>
        /// 执行规划流程
        /// </summary>
        Task<PlanExecutionResult> ExecutePlanAsync(PlanExecutionRequest request);

        /// <summary>
        /// 调用RobotPlanner下的SetTool,设置工具头
        /// 需要project.Workpiece
        /// </summary>
        Task<bool> SetAttachedWorkPieceOfProject(Project project);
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
        /// 规划是强制成功
        /// </summary>
        public bool IsForceSuccess { get; set; }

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
        public ProjectReuseStrategy RecommendedStrategy;
      

        /// <summary>
        /// 关节状态
        /// </summary>
        public RDP.JointState? startJoint { get; set; }

        /// <summary>
        /// 末端工具头数据
        /// </summary>
        public RDP.Tool? toolData { get; set; }

        /// <summary>
        /// 规划参数
        /// </summary>
        public Robim.Robot.RobotSystem.PlanParam? planParam { get; set; }

        /// <summary>
        /// 是否整个宏规划
        /// </summary>
        public bool wholeMacro { get; set; }
        
    }

    /// <summary>
    /// 规划复用策略
    /// </summary>
    public enum ProjectReuseStrategy
    {
        /// <summary>
        /// 完全复用，宏都能匹配上现有的
        /// </summary>
        [Description("完全复用")]
        FullReuse = 0,

        /// <summary>
        /// 推荐复用，部分宏能匹配上
        /// </summary>
        [Description("推荐复用")]
        PartialReuse = 1,

        /// <summary>
        /// 新规划，所有宏都匹配不上
        /// </summary>
        [Description("新规划")]
        NewPlanning = 2,
    }
}
