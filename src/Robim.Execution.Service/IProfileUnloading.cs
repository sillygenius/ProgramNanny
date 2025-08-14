using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using RDP = Robim.Data.Process;
using RDS = Robim.Data.Service;
using RDC = Robim.Data.Process.Cutting;

namespace Robim.Execution.Service.ProfileFabrication;


/// <summary>
/// 下料服务接口
/// </summary>
/// </summary>
public interface IProfileUnloading
{
    /// <summary>
    /// 获取下料执行信息
    /// </summary>
    /// <returns></returns>
    RDC.ProfileActivityInfo GetUnloadingActivityInfo();

}
