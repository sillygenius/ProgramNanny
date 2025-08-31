using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device.Core.Robot.ArmScript.Act.Fanuc;
using Robim.Device.Robot.ArmScript.Act.Fanuc;
using Robim.Execution.Workflow;
using RP.Log;
using RDP = Robim.Data.Process;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Robim.Execution.ProfileCutting.WaiGaoQiao;

public class MacroWorkflow : Robim.Execution.ProfileCutting.ZhongYuan_b.MacroWorkflow
{
    public MacroWorkflow(MacroContext macroContext, PartWorkflow partWorkflow) : base(macroContext, partWorkflow)
    {
    }

}