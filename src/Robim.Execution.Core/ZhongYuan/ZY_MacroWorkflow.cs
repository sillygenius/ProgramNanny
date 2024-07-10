using Robim.Data.Process;
using Robim.Execution.Workflow;
using RDP = Robim.Data.Process;
using Robim.Logging;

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
        protected override async Task<ActivityResult> PushToCuttingPosition(MacroContext activityContext)
        {
            this.LogInfo($"Start PushToCuttingPosition----------------------------------MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            Robim.Data.Process.Process pushScriptProcess = new Data.Process.Process();
            pushScriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            pushScriptProcess.ProcessSequence.Name = "RP_PUSH";
            Robim.Data.Process.Process macroProcess = activityContext.Data.PlannedProcess;
            //
            RDP.Process pushPlanProcess = new Robim.Data.Process.Process()
            {
                ArmExecutePlan = new ProcArmExecutePlan()
            };
            var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[0];
            Google.Protobuf.Collections.RepeatedField<RDP.ArmExecutionData> armExecutionData = oneCutGroupProcess.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;
            RDP.ArmExecutionData firstArmExecutionData = armExecutionData[0];
            if (firstArmExecutionData.Type != RDP.ArmExecutionData.Types.Type.Ptp)
            {
                throw new Exception($"未匹配到推料对应的规划数据，MacroId:{macroProcess.ProcessSequence.FabName}");
            }
            RDP.TargetPoint fistPushPoint = firstArmExecutionData.TargetPoint.First();
            //取最后一个带你的外部轴值
            RDP.TargetPoint lastPushPoint = firstArmExecutionData.TargetPoint.Last();
            double extVal = lastPushPoint.ExternalAxis[1];
            string extValStr = Math.Round(extVal, 3).ToString("F3");
            this.LogDebug($"推料外部轴位置：{extVal:F3}");
            //先动外部轴
            pushPlanProcess.ArmExecutePlan.ArmExecutionData.Add(new ArmExecutionData()
            {
                Type = ArmExecutionData.Types.Type.Ptp,
                TargetPoint = {
                    new TargetPoint()
                    {
                        ExternalAxis = { fistPushPoint.ExternalAxis[0], extVal },
                        Positions = { fistPushPoint.Positions }
                    }
                }
            });
            //再动本体
            foreach (TargetPoint targetPoint in firstArmExecutionData.TargetPoint)
            {
                pushPlanProcess.ArmExecutePlan.ArmExecutionData.Add(new ArmExecutionData()
                {
                    Type = ArmExecutionData.Types.Type.Ptp,
                    TargetPoint = {
                        new TargetPoint()
                        {
                            ExternalAxis = {targetPoint.ExternalAxis[0], extVal },
                            Positions = { targetPoint.Positions}
                        }
                    }
                });
            }
            //TODO 添加偏移字段
            pushScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " !PR[30]=LPOS - LPOS"} });
            pushScriptProcess.ProcessSequence.ProcessList.Add(pushPlanProcess);
            //
            Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(pushScriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }
            this.LogInfo($"End PushToCuttingPosition.----------------------------------MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            return ActivityResult.Completed;

        }

        /// <summary>
        /// 靠近
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override async Task<ActivityResult> ApproachArm(MacroContext activityContext)
        {
            this.LogInfo($"Start ApproachArm----------------------------------MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            Robim.Data.Process.Process approachScriptProcess = new Data.Process.Process();
            approachScriptProcess.ProcessSequence = new ProcessSequence() { Name = "RP_ApproachArm" };
            Robim.Data.Process.Process macroProcess = activityContext.Data.PlannedProcess;
            //TODO 添加偏移字段
            approachScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " !PR[30]=LPOS - LPOS" } });
            for (int cutIdx = 0; cutIdx < macroProcess.ProcessSequence.ProcessList.Count; cutIdx++)
            {
                var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[cutIdx];
                Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData = oneCutGroupProcess.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;
                if (armExecutionData.Count < 2)
                {
                    throw new Exception($"未匹配到靠近对应的规划数据，MacroId:{macroProcess.ProcessSequence.FabName}");
                }
                ArmExecutionData approchArmExecutionData = armExecutionData[1];
                RDP.Process approachPlanData = new RDP.Process() { ArmExecutePlan = new ProcArmExecutePlan()};
                approachPlanData.ArmExecutePlan.ArmExecutionData.Add(approchArmExecutionData);
                approachScriptProcess.ProcessSequence.ProcessList.Add(approachPlanData);
                break;
            }
            Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(approachScriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }
            this.LogInfo($"End ApproachArm.----------------------------------MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 切割
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override async Task<ActivityResult> Cut(MacroContext activityContext)
        {
            this.LogInfo($"Start Cut----------------------------------MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_CUT";
            Robim.Data.Process.Process macroProcess = activityContext.Data.PlannedProcess;
            //TODO 添加偏移字段
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " !PR[30]=LPOS - LPOS" } });
            for (int cutIdx = 0; cutIdx < macroProcess.ProcessSequence.ProcessList.Count; cutIdx++)
            {
                //每一刀
                var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[cutIdx];
                //第一段是推料、靠近，后面是开关弧、切割
                int cutStartIdx = 1;
                if (cutIdx > 0)
                {
                    //第二刀不区分推料、靠近
                    cutStartIdx = 0;
                }
                for (; cutStartIdx < oneCutGroupProcess.ProcessSequence.ProcessList.Count; cutStartIdx++)
                {
                    Robim.Data.Process.Process fabProcess = oneCutGroupProcess.ProcessSequence.ProcessList[cutStartIdx];
                    scriptProcess.ProcessSequence.ProcessList.Add(fabProcess);
                }
            }
            Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }
            this.LogInfo($"End Cut.----------------------------------MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            return ActivityResult.Completed;
        }

    }
}