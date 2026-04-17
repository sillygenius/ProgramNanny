using NPOI.SS.Formula.Functions;
using Org.BouncyCastle.Ocsp;
using Robim.Data.Device;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.ProfileCutting.ZhongYuan_b;
using Robim.Execution.Workflow;
using RP.Log;
using Serilog;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using static Robim.Device.PLC.ProfilePLC;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.HanTong;

/// <summary>
/// Nest加工流程
/// </summary>
public class NestWorkflow : Robim.Execution.ProfileCutting.WaiGaoQiao.NestWorkflow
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

    public override bool Init(ProductionLineInfo productionLineInfo = null)
    {
        return base.Init(productionLineInfo);
    }

    #endregion  Constructor


}
