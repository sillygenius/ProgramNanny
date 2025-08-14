using Robim.Data.Process.Cutting;
using Robim.Execution.Service;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Robim.Execution.Service.ProfileFabrication;
namespace Robim.Execution.Client.ProfileFabrication;

/// <summary>
/// 执行客户端
/// </summary>
public class ExecutionClient : IProfileFabrication
{
    public event ProfileFabricationEventHandler WorkflowEvent;

    public ExecutionReturn Cut(string profileId = "", int partIndex = -1, int macroIndex = -1)
    {
        throw new NotImplementedException();
    }

    public ProfileActivityInfo GetCuttingActivityInfo()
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

    public ExecutionReturn SetCutNest(Nest nest)
    {
        throw new NotImplementedException();
    }

    public ExecutionReturn StopCut()
    {
        throw new NotImplementedException();
    }
}
