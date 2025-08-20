using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static Robim.Robot.RobotSystem;
using static Robim.Robot.RobotSystem.PlanParam;

namespace Robim.Execution.Service.Planner
{
    public interface INestAnalyzerService
    {
        /// <summary>
        /// 从Nest中提取name，workpiece，processdata等，组装Project
        /// </summary>
        Task<Project> GetProjectAsync(Nest nest);

        /// <summary>
        /// 从Nest中提取宏工艺数据
        /// </summary>
        Task<List<Macro>> GetMacroAsync(Nest nest);

        /// <summary>
        /// 从Nest中提取宏对应的加工数据
        /// </summary>
        Task<Robim.Data.Process.Process> GetMacroCraftProcessAsync(Nest nest);


        /// <summary>
        /// 提取optionNews，workpiecePose,startJointPositions,exParams
        /// 根据规划配置数据，调整workpiece，从表planConfig读取配置
        /// </summary>
        Task<ParamResult> GetParam(Nest nest);

        /// <summary>
        /// 调用RobotSystem.PlanParam下的GeneratePlanParam，构造规划参数
        /// </summary>
        Task<PlanParam> GeneratePlanParamOfProject(Robim.Data.Process.OptionNews options, ExParams? exParams);

        /// <summary>
        /// 过滤并替换参数，重新构造宏工艺数据
        /// </summary>
        Task<FilterReplaceResult> FilterReplaceParamOfMacro(List<Macro> Macros, Nest nest, Robim.Data.Process.Process MacroCraftProcess);

        /// <summary>
        /// 与数据库存储的宏的相似程度
        /// </summary>
        Task<double> SimilarityOfMacro(List<Macro> Macros, Nest nest, Robim.Data.Process.Process MacroCraftProcess);

        /// <summary>
        /// 根据推荐的宏构造project
        /// </summary>
        Task<ConstructResult> ConstructMacro(List<Macro> Macros, Nest nest, Robim.Data.Process.Process MacroCraftProcess);

    }

    /// <summary>
    /// 根据推荐的宏构造project
    /// </summary>
    public class ConstructResult
    {

    }

    /// <summary>
    /// 过滤并替换参数的结果
    /// </summary>
    public class FilterReplaceResult
    {
        /// <summary>
        /// 是否成功
        /// </summary>
        public bool IsSuccess {  get; set; }

        /// <summary>
        /// 替换后的宏工艺数据
        /// </summary>
        public List<Macro> Macros { get; set; }

        /// <summary>
        /// 替换后的宏工艺process
        /// </summary>
        public Robim.Data.Process.Process Process { get; set; }

    }

    /// <summary>
    /// 从nest和planConfig表中提取的optionNews，workpiecePose,startJointPositions,exParams
    /// 需要nest中的workpiece的原始位置
    /// </summary>
    public class ParamResult
    {
        /// <summary>
        /// 新配置项
        /// </summary>
        public OptionNews optionNews { get; set; }

        /// <summary>
        /// 工件位置
        /// </summary>
        public Pose workpiecePose { get; set; }

        /// <summary>
        /// 起始位置
        /// </summary>
        public JointPositions startJointState { get; set; }

        /// <summary>
        /// 外部轴的其他参数
        /// </summary>
        public ExParams exParams { get; set; }

    }
}
