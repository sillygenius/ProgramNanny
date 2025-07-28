using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Intrinsics.Arm;
using System.Text;
using System.Threading.Tasks;

using RDP = Robim.Data.Process;
using RDS = Robim.Data.Service;
using RDC = Robim.Data.Process.Cutting;


namespace Robim.Execution.Service;

/// <summary>
/// 产线工作站服务接口
/// </summary>
public interface IWorkstation
{
    /// <summary>
    /// 获取服务执行状态
    /// </summary>
    /// <returns></returns>
    RDC.ExecutionServerStatus GetServerStatus();




}
