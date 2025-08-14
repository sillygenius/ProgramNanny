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
/// 喷码服务接口
/// </summary>
public interface IProfileMarking
{

    /// <summary>
    /// 获取喷码执行信息
    /// </summary>
    /// <returns></returns>
    RDC.ProfileActivityInfo GetMarkingActivityInfo();
}
