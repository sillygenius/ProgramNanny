using Google.Protobuf.WellKnownTypes;
using RDP = Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Data.Service;
using Robim.Execution.Workflow;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Robim.Device;
using Robim.Data;
using Robim.Data.Math;
using Org.BouncyCastle.Ocsp;
using Robim.Device.Robot.ArmScript.Act.Fanuc;
using Org.BouncyCastle.Asn1.Ocsp;
using System.Diagnostics;
using Robim.Execution.ProfileCutting;

namespace Robim.Execution.ProfileCutting.ZhongYuan
{
    public class MacroWorkflow : Robim.Execution.ProfileCutting.MacroWorkflow
    {
        public MacroWorkflow(MacroContext macroContext, PartWorkflow partWorkflow) : base(macroContext, partWorkflow)
        {
        }

        /// <summary>
        /// 推料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override Task<ActivityResult> PushToCuttingPosition(MacroContext activityContext)
        {
            return base.PushToCuttingPosition(activityContext);
        }

        /// <summary>
        /// 靠近
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override Task<ActivityResult> ApproachArm(MacroContext activityContext)
        {
            return base.ApproachArm(activityContext);
        }

        /// <summary>
        /// 切割
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override Task<ActivityResult> Cut(MacroContext activityContext)
        {
            return base.Cut(activityContext);
        }

    }
}