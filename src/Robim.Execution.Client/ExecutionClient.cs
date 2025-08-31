using Robim.Data.Process.Cutting;
using Robim.Execution.Service;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Robim.Execution.Service.ProfileFabrication;
using Google.Protobuf.WellKnownTypes;

namespace Robim.Execution.Client.ProfileFabrication;

/// <summary>
/// 执行客户端
/// </summary>
public class ExecutionClient : IProfileFabrication
{
    IProfileFabrication _grpcProxy;
    public event ProfileFabricationEventHandler WorkflowEvent;

    public ExecutionClient(string url)
    {
        _grpcProxy = Robim.Service.Core.UniversalClient.CreateClientProxy<IProfileFabrication>(url);
    }


    public ExecutionReturn Cut(string profileId = "", int partIndex = -1, int macroIndex = -1)
    {
        return _grpcProxy.Cut(profileId, partIndex, macroIndex);
    }

    public ProfileActivityInfo GetCuttingActivityInfo()
    {
        throw new NotImplementedException();
    }

    public WorkflowLocalConfig? GetLocalConfig(string? station = null)
    {
        throw new NotImplementedException();
    }

    public ProfileActivityInfo GetMarkingActivityInfo()
    {
        throw new NotImplementedException();
    }

    public ProfileActivityInfo GetUnloadingActivityInfo()
    {
        throw new NotImplementedException();
    }

    public bool NotifyNestChangedAsync(string nestId)
    {
        throw new NotImplementedException();
    }

    public ExecutionReturn SetCutNest(Nest nest)
    {
        throw new NotImplementedException();
    }

    public bool SetLocalConfig(WorkflowLocalConfig localConfig, FieldMask? fieldMask = null, string? station = null)
    {
        throw new NotImplementedException();
    }

    public void SetParam(WorkflowLocalConfig localConfig, FieldMask fieldMask)
    {
        fieldMask.Paths.Add("cutting");
        throw new NotImplementedException();
    }

    public ExecutionReturn StopCut()
    {
        throw new NotImplementedException();
    }
}
