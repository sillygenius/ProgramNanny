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

        /// <summary>
        /// Nest数据准备
        /// </summary>
        /// <param name="newNest"></param>
        public override async Task<Nest?> PrepareNestAsync(Nest? newNest, bool onlyWait = false)
        {
            return await Task.FromResult(newNest);
        }
        #endregion
    }
}
