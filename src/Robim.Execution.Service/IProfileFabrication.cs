using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using RDP = Robim.Data.Process;
using RDS = Robim.Data.Service;
using RDC = Robim.Data.Process.Cutting;
using GPW = Google.Protobuf.WellKnownTypes;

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
    /// <summary>
    /// 工作流状态改变事件
    /// </summary>
    event ProfileFabricationEventHandler WorkflowEvent;

    /// <summary>
    /// 设置工作流参数
    /// WorkflowLocalConfig为本地可修改的参数
    /// WorkflowConfig中包含Local可修改的参数和不可修改的参数
    /// </summary>
    /// <param name="localConfig">工作流local参数</param>
    /// <param name="fieldMask">参数字段掩码，只更新特定字段, null为更新所有字段</param>
    /// <param name="station">工作站名称, 为空表示统一配置</param>
    /// <returns>返回成功与否</returns>
    bool SetLocalConfig(RDC.WorkflowLocalConfig localConfig, GPW.FieldMask? fieldMask = null, string? station = null);

    /// <summary>
    /// 获取WorkflowLocalConfig
    /// </summary>
    /// <param name="station">工作站名称, 为空表示统一配置</param>
    /// <returns>成功返回WorkflowLocalConfig内容，失败返回null</returns>
    RDC.WorkflowLocalConfig? GetLocalConfig(string? station = null);

    /// <summary>
    /// 通知执行服务，nest的内容发生了变化
    /// </summary>
    /// <param name="nestId"></param>
    /// <returns>是否命中正在执行的nest</returns>
    bool NotifyNestChangedAsync(string nestId);
   

}
