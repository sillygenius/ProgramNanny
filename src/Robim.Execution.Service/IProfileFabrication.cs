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
/// Represents the method that handles a NestWorkflow event.
/// </summary>
/// <param name="sender"></param>
/// <param name="e"></param>
public delegate void ProfileFabricationEventHandler(object? sender, RDC.ProfileEvent e);

/// <summary>
/// 型材切割(加工）服务接口
/// </summary>
public interface IProfileFabrication : IProfileCutting, IProfileMarking, IProfileUnloading
{
    /// 工作流状态改变事件
    /// </summary>
    public event ProfileFabricationEventHandler WorkflowEvent;
}
