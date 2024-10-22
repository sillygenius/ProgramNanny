using Robim.Data.Process;
using Robim.Execution.Workflow;
using RDP = Robim.Data.Process;
using Robim.Logging;
using Robim.Data.Math;
using System.Xml.Linq;
using Robim.Data.Process.Cutting;

namespace Robim.Execution.ProfileCutting.ZhongYuan_b
{
    public class MacroWorkflow : Robim.Execution.ProfileCutting.MacroWorkflow
    {
          public MacroWorkflow(MacroContext macroContext, PartWorkflow partWorkflow) : base(macroContext, partWorkflow)
        {
        }

  
    }
}