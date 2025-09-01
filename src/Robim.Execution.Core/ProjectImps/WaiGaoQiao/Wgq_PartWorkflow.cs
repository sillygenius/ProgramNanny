using Robim.Data.Process.Cutting;
using RP.Log;

namespace Robim.Execution.ProfileCutting.WaiGaoQiao;

/// <summary>
/// Nest加工流程
/// </summary>
public class PartWorkflow : Robim.Execution.ProfileCutting.ZhongYuan_b.PartWorkflow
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
