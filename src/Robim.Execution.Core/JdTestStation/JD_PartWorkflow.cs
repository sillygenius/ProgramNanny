using Robim.Data.Process.Cutting;
using Robim.Execution.Workflow;
using RP.Log;

namespace Robim.Execution.ProfileCutting.JdTestStation
{
    /// <summary>
    /// Nest加工流程
    /// </summary>
    public class PartWorkflow : Robim.Execution.ProfileCutting.PartWorkflow
    {
        #region Properties

        #endregion  Properties

        #region Constructor

        public PartWorkflow(PartContext partContext, Robim.Execution.ProfileCutting.NestWorkflow nestWorkflow)
            : base(partContext, nestWorkflow)
        {
        }
        #endregion  Constructor

        #region EventHandler

        #endregion EventHandler

    }
}
