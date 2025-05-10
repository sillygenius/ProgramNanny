using Robim.Data.Math;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Execution.Workflow;
using RP.Log;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.JdTestStation
{
    public class MacroWorkflow : Robim.Execution.ProfileCutting.MacroWorkflow
    {
        public MacroWorkflow(MacroContext macroContext, PartWorkflow partWorkflow) : base(macroContext, partWorkflow)
        {
        }

        public override void Initialize()
        {
            //AddChildActivity()
            AddChildActivity(Actions.ProfileLenMeasure, ProfileLenMeasure, false);  // 切割工位状态字节为=0,型材归零位，的时候触发，不放到宏切割流程
            AddChildActivity(Actions.ProfileLenOffset, ProfileLenOffset, true, false);
            //AddChildActivity(Actions.UpPressureRoller, UpPressureRoller);
            AddChildActivity(Actions.PushToCuttingPosition, PushToCuttingPosition);
            //AddChildActivity(Actions.DownPressureRoller, DownPressureRoller);
            AddChildActivity(Actions.PressureRollerCompensation, PressureRollerCompensation, false);
            AddChildActivity(Actions.CustomCompensation, CustomCompensation, false);
            // enable=fasle代表不会在流程中执行，只能手动执行
            AddChildActivity(Actions.MeasureLaserPoint, MeasureLaserPoint, true);
            AddChildActivity(Actions.ApproachArm, ApproachArm);
            AddChildActivity(Actions.Cut, Cut);
            AddChildActivity(Actions.FullMacroCut, FullMacroCut, false);
            AddChildActivity(Actions.UnloadPart, UnloadPart, false);    // 零件下料放在零件里执行
            AddChildActivity(Actions.UnloadProfile, UnloadProfile, false);  // 型材下料放到型材Nest执行流程里
            AddChildActivity(Actions.MoveToHomePosition, GoArmHome, false);
            AddChildActivity(Actions.MoveToStartPoint, MoveToStartPoint, false);

            AddChildActivity(Actions.NextPointArc, NextPointArc, false);

            AddChildActivity(Actions.WriteUnloardPartToPlc, WriteUnloadPartToPlc, false);
            AddChildActivity(Actions.WriteUnloadProfileToPlc, WriteUnloadProfileToPlc, false);

        }


        protected override async Task<bool> OnStop(Workflow.ActivityContext activityContext)
        {
            this.LogDebug($"宏执行结束。");
            return await base.OnStop(activityContext);
        }


        /// <summary>
        /// 回到切割的起始点
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> MoveToStartPoint(MacroContext activityContext)
        {
            //RDP.Pose firstPose = null;
            //RDP.Pose refSysPose = null;
            RDP.JointState firstJoints = null;
            WorkProcess.ForEach<RDP.ProcArmExecutePlan>((x) =>
            {
                foreach (var exeData in x.ArmExecutionData)
                {
                    if (exeData.Type == ArmExecutionData.Types.Type.Ptp)
                    {
                        //refSysPose = exeData.RefSys;
                        //firstPose = exeData.TargetPoint.First().Pose;
                        firstJoints = new JointState();
                        firstJoints.Position.AddRange(exeData.TargetPoint.First().Positions);
                        return false;
                    }
                }
                return true;
            });
            if (null == firstJoints)
            {
                this.LogError($"找不到可以用的Ptp数据，无法找到起始点");
                return ActivityResult.Failed;
            }

            await GoCustomPose(activityContext, firstJoints, "RP_GO_START_POINT");

            return ActivityResult.Completed;
        }
    }
}