using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using RDP = Robim.Data.Process;
using RDS = Robim.Data.Service;
using RDC = Robim.Data.Process.Cutting;

namespace Robim.Execution.Service;

/// <summary>
/// 型材切割服务接口
/// </summary>
public interface IProfileCutting
{
    /// <summary>
    /// 设置切割Nest数据
    /// </summary>
    /// <param name="nest"></param>
    /// <returns></returns>
    RDC.ExecutionReturn SetNest(RDC.Nest nest);

    /// <summary>
    /// 切割执行
    /// </summary>
    /// <param name="cutParam"></param>
    /// <returns></returns>
    RDC.ExecutionReturn Cut(RDC.CuttingExecutionInfo cutParam);

    /// <summary>
    /// 停止切割执行
    /// </summary>
    /// <param name="cutParam"></param>
    /// <returns></returns>
    RDC.ExecutionReturn Stop(RDC.CuttingExecutionInfo cutParam);

    /// <summary>
    /// 获取切割执行信息
    /// </summary>
    /// <returns></returns>
    RDC.CuttingExecutionInfo GetExecutionInfo();

}
