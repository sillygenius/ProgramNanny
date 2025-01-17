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


        #endregion EventHandler

    }
}
