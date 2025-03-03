using Robim.Data.Process.Cutting;

namespace Robim.Execution.ProfileCutting.ZhongYuan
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

        #region Method
        public CancellationToken GetCancellationToken()
        {
            return base.CancellationToken;
        }
        #endregion
    }
}
