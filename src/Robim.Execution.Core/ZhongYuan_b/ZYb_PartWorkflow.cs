using Google.Protobuf.WellKnownTypes;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using System.IO;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Robim.Logging;

namespace Robim.Execution.ProfileCutting.ZhongYuan_b
{
    /// <summary>
    /// Nest加工流程
    /// </summary>
    public class PartWorkflow : Robim.Execution.ProfileCutting.PartWorkflow
    {
        #region Properties

        #endregion  Properties


        #region Constructor

        /// <summary>
        /// PartWorkflow 构造函数
        /// </summary>
        //internal PartWorkflow()
        //    : this(new PartContext(null), null)
        //{

        //}
        public PartWorkflow(PartContext partContext, Robim.Execution.ProfileCutting.NestWorkflow nestWorkflow)
            : base(partContext, nestWorkflow)
        {
        }
        #endregion  Constructor

        #region EventHandler
        protected override async Task<bool> OnBeforeExecute(PartContext activityContext)
        {
            this.LogInfo($"开始加工零件: {Part.Id}。");
            return await base.OnBeforeExecute(activityContext);
        }

        protected override async Task<bool> OnAfterExecute(PartContext activityContext)
        {
            this.LogInfo($"加工完了一个零件: {Part.Id}。");
            //this.LogInfo($"加工完了一个零件: {Part.Id}，执行下料。");
            //var ret = await MacroWorkflow.RunAsync(Actions.UnloadPart);

            if (NestWorkflow.IsLastPart)
            {
                this.LogInfo($"这是型材最后一个零件啦。");
            }
            return await base.OnAfterExecute(activityContext);
        }

        #endregion EventHandler

    }
}
