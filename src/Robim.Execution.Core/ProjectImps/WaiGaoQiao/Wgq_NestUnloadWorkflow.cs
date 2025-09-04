using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Device.Core.Robot.ArmScript.Act.Fanuc;
using Robim.Execution.Workflow;
using RP.Log;
using static Robim.Device.PLC.ProfilePLC;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.WaiGaoQiao;

/// <summary>
/// Nest加工流程
/// </summary>
public class NestUnloadWorkflow : Robim.Execution.ProfileCutting.ZhongYuan_b.NestUnloadWorkflow
{
    #region Properties
    #endregion  Properties


    #region Constructor
    /// <summary>
    /// NestUnloadWorkflow 构造函数
    /// </summary>
    public NestUnloadWorkflow(NestWorkflow nestWorklow)
        : base(nestWorklow)
    {
    }

    #endregion  Constructor

    #region EventHandler

    #endregion EventHandler

}
