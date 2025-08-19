using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Service.Planner
{
    public interface IProjectAnalyzerService
    {
        /// <summary>
        /// 分析Project的可复用性
        /// </summary>
        Task<ProjectAnalysisResult> AnalyzeForProjectAsync(ProjectRequest request);

        /// <summary>
        /// 调用原PlanLocalDomainService下的GeneratePlanParam方法，构造规划参数
        /// 原来需要nest, project, optionNews, workpiecePose, startJointState, exParams
        /// </summary>
        Task<ProjectAnalysisResult> GenerateParamProjectAsync(ParamProjectRequest request);
    }

    /// <summary>
    /// 生成规划参数的请求参数
    /// </summary>
    public class ParamProjectRequest
    {
        /// <summary>
        /// 准备查找的Project
        /// </summary>
        public Robim.Data.Process.Project PrepareProject { get; set; }
    }







    /// <summary>
    /// 分析Project的请求参数
    /// </summary>
    public class ProjectRequest
    {
        /// <summary>
        /// 准备查找的Project
        /// </summary>
        public Robim.Data.Process.Project PrepareProject { get; set; }

        
    }


    /// <summary>
    /// Project复用的分析结果
    /// </summary>
    public class ProjectAnalysisResult
    {
        /// <summary>
        /// 推荐的process
        /// </summary>
        public Robim.Data.Process.Process Process { get; set; }

        /// <summary>
        /// 规划复用策略
        /// </summary>
        public ProcessReuseStrategy RecommendedStrategy { get; set; }

        /// <summary>
        /// 推荐的process中参考了其他macro的地方，记录下来
        /// </summary>
        public Dictionary<string, object>? Parameters { get; set; }


    }





    /// <summary>
    /// 规划复用策略
    /// </summary>
    public enum ProcessReuseStrategy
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
