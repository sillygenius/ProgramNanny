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
    public class NestWorkflow : Robim.Execution.ProfileCutting.NestWorkflow
    {
        #region Properties

        #endregion  Properties


        #region Constructor
        /// <summary>
        /// NestWorkflow 构造函数
        /// </summary>
        public NestWorkflow(WorkflowConfig? config = null)
            : base(config)
        {

        }
        #endregion  Constructor

        #region EventHandler


        #endregion EventHandler

    }
}
