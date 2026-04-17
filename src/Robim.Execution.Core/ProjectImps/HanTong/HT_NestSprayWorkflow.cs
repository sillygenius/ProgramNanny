using NPOI.Util;
using Robim.Data;
using Robim.Data.Common;
using Robim.Data.Geometry;
using Robim.Data.Math.Old;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using RP.Log;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using static Robim.Device.PLC.ProfilePLC;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.HanTong;

/// <summary>
/// 喷码Nest加工流程
/// </summary>
public class NestSprayWorkflow : Robim.Execution.ProfileCutting.ZhongYuan_b.NestSprayWorkflow
{
    #region Properties
     #endregion  Properties


    #region Constructor
    /// <summary>
    /// NestWorkflow 构造函数
    /// </summary>
    public NestSprayWorkflow(NestWorkflow nw)
        : base(nw)
    {

    }

    public override bool Init()
    {

        return base.Init();
    }

    public override void Initialize()
    {
        base.Initialize();
    }
    #endregion  Constructor

    #region EventHandler


    #endregion EventHandler




    #region ExecuteMethod


    #endregion ExecuteMethod

}
