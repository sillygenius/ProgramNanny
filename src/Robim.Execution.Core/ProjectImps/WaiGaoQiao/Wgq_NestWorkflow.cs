using Org.BouncyCastle.Ocsp;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using RP.Log;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using static Robim.Device.PLC.ProfilePLC;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.WaiGaoQiao;

/// <summary>
/// Nest加工流程
/// </summary>
public class NestWorkflow : Robim.Execution.ProfileCutting.ZhongYuan_b.NestWorkflow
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
