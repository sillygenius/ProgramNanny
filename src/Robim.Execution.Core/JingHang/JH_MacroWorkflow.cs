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
using Robim.Logging;
using Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.JingHang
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
            AddChildActivity(Actions.UpPressureRoller, UpPressureRoller);
            AddChildActivity(Actions.PushToCuttingPosition, PushToCuttingPosition);
            AddChildActivity(Actions.DownPressureRoller, DownPressureRoller);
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


        protected override async Task<ActivityResult> MeasureLaserPoint(MacroContext activityContext)
        {
            this.LogInfo($"Start MeasureLaserPoint.MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            if(!NestWorkflow.IsLaserEnable && !NestWorkflow.IsFirstMacro && !NestWorkflow.IsLastMacro)
            {
                this.LogInfo("点激光已经禁止。NestWorkflow.IsLaserEnable=false");
                this.LogInfo("End MeasureLaserPoint.");
                return ActivityResult.Completed;
            }

            if (activityContext.GetParam<bool>("is_manual_action") == true)
            {
                this.LogInfo("本次点激光是手动执行的。is_manual_action=true");
            }
            // 如果不是手动，只有NodeID_切割参数字节2=1的时候才执行点激光
            else
            {
                var laserParam = await activityContext.Executor.PLC.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割参数字节2, true);
                if (1 == laserParam)
                {
                    this.LogInfo($"NodeID_切割参数字节2={laserParam}, 执行点激光测量补偿。");
                }
                else
                {
                    this.LogInfo($"NodeID_切割参数字节2={laserParam}, 不执行点激光测量补偿。");
                    this.LogInfo("End MeasureLaserPoint.");
                    return ActivityResult.Completed;
                }
            }

            if (activityContext.GetParam<bool>("laser_no_arm_action") == true)
            {
                this.LogWarn($"不实际执行点激光测量.");
                var r = await PositionCompensaionByLaser(activityContext);
                this.LogInfo("End MeasureLaserPoint.");
                return r;
            }

            var robot = NestWorkflow.Executor.CutRobot;
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_LASER_MEASURE";
            RDP.Cutting.Macro macro = activityContext.Data;
            int laserHeightRegisterAddr = 60;
            int laserPoseRegisterAddr = 230;
            // 读取当前轴位置
            JointState curJoints = robot.RpRobotInterface.GetJointState();
            var cruExJointState = double.Parse(robot?.RpRobotInterface.ReadVar("R[63]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_FLOAT));

            Robim.Device.Robot.Robot.WaitResult wr = Device.Robot.Robot.WaitResult.Ok;
            //if (!activityContext.GetParam<bool>("use_laser_script") == true)
            {
                if (!NestWorkflow.IsFirstMacro)
                {
                    this.LogInfo("不是第一个宏，要先回Home点。");
                    //await RunAsync(Actions.MoveToHomePosition);
                    // 使用RunAsync会引起Sequence引擎已经执行中报错，改用直接调用方式
                    await GoArmHome(activityContext);
                    this.LogInfo("等待点回Home点执行完成 ...");

                    wr = await robot.WaitForScriptFinish(CancellationToken);
                    if (Device.Robot.Robot.WaitResult.Ok != wr)
                    {
                        this.LogError($"等待机械臂执行失败：{wr}");
                        return ActivityResult.Failed;
                    }
                }

                this.LogWarn($"使用示教程序进行点激光测量。");
                this.LogInfo($"写机器人寄存器");
                // R[230]	型材类型（上位机-机器人）	1：角钢；2：球扁钢
                //robot.RpRobotInterface.WriteVar("R[230]", $"{(NestWorkflow.Nest.Profile.Type==Profile.Types.ShapeType.Hp?2:1)}", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                int profileType = (NestWorkflow.Nest.Profile.Type == Profile.Types.ShapeType.Hp ? 2 : 1);
                scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(230, profileType));
                this.LogInfo($"R[230]型材类型={profileType}。（型材类型（上位机-机器人）\t1：角钢；2：球扁钢)");
                // R[231] 宏位置（上位机-机器人）	1：型材的第一个左端宏；2：型材的最后一个脱手宏
                int macroPos = 0;
                if (NestWorkflow.IsFirstMacro) macroPos = 1;
                else if (NestWorkflow.IsLastMacro) macroPos = 2;
                //robot.RpRobotInterface.WriteVar("R[231]", $"{macroPos}", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(231, macroPos));
                this.LogInfo($"R[231]宏位置={macroPos}。（1：型材的第一个左端宏；2：型材的最后一个脱手宏；否则为0)");
                // R[232]	型材的面板宽度投影（上位机-机器人）
                //robot.RpRobotInterface.WriteVar("R[232]", $"{(int)NestWorkflow.Nest.Profile.FlangeProjectionWidth}", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(232, (int)NestWorkflow.Nest.Profile.FlangeProjectionWidth));
                this.LogInfo($"R[232]型材的面板宽度投影={(int)NestWorkflow.Nest.Profile.FlangeProjectionWidth}");
                // R[233]	型材的腹板宽度投影（上位机-机器人）
                //robot.RpRobotInterface.WriteVar("R[233]", $"{(int)NestWorkflow.Nest.Profile.WebProjectionWidth}", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(233, (int)NestWorkflow.Nest.Profile.WebProjectionWidth));
                this.LogInfo($"R[233]型材的腹板宽度投影={(int)NestWorkflow.Nest.Profile.WebProjectionWidth}");
                // R[234]	型材的面板高度投影（上位机-机器人）
                //robot.RpRobotInterface.WriteVar("R[234]", $"{(int)NestWorkflow.Nest.Profile.IdealHeight}", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(234, (int)NestWorkflow.Nest.Profile.IdealHeight));
                this.LogInfo($"R[234]型材的面板高度投影={(int)NestWorkflow.Nest.Profile.IdealHeight}");

                RDP.Pose firstPose = null;
                RDP.Pose refSysPose = null;
                WorkProcess.ForEach<RDP.ProcArmExecutePlan>((x)=>
                {
                    foreach(var exeData in x.ArmExecutionData)
                    {
                        if(exeData.Type == ArmExecutionData.Types.Type.Line)
                        {
                            refSysPose = exeData.RefSys;
                            firstPose = exeData.TargetPoint.First().Pose;
                            return false;
                        }
                    }
                    return true;
                });
                if(null == firstPose)
                {
                    this.LogError($"找不到可以用的movL数据，无法计算第一个点的世界坐标");
                    return ActivityResult.Failed;
                }
                //firstPose = refSysPose.Multiply(firstPose);
                firstPose = firstPose.Multiply(refSysPose);
                refSysPose.Euler = refSysPose.Orientation.ToEuler();
                this.LogDebug($"refSysPose:{refSysPose.ToStr()}");
                DumpMsg(refSysPose, "refSysPose.json", false);
                this.LogDebug($"宏切割第一个点的坐标为:{firstPose.ToStr()}");
                var wpOrgPose = GetWorkpieceOriginPose();
                double top = wpOrgPose.Position.X;
                double mid = wpOrgPose.Position.Y + NestWorkflow.Nest.Profile.WebProjectionWidth / 2;

                DumpMsg(wpOrgPose, "wpOrgPose.json");
                wpOrgPose.Position.X = top;
                wpOrgPose.Position.Y = mid;
                wpOrgPose.Position.Z = firstPose.Position.Z;
                DumpMsg(wpOrgPose, "LaserMidPose.json");

                // R[235]   腹板打点位置X（上位机-机器人）- 上下
                //robot.RpRobotInterface.WriteVar("R[235]", $"{(int)firstPose.Position.X}", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(235, (int)top));
                this.LogInfo($"R[235]腹板打点位置X（上位机-机器人）- 上下 = {(int)top}");
                // R[236]	腹板打点位置Y（上位机-机器人）- 前后
                //robot.RpRobotInterface.WriteVar("R[236]", $"{(int)firstPose.Position.Y}", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(236, (int)mid));
                this.LogInfo($"R[236]腹板打点位置Y（上位机-机器人）- 前后 = {(int)mid}");
                // R[237]	腹板打点位置Z（上位机-机器人）- 左右
                //robot.RpRobotInterface.WriteVar("R[237]", $"{(int)firstPose.Position.Z}", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(237, (int)firstPose.Position.Z));
                this.LogInfo($"R[237]腹板打点位置Z（上位机-机器人）- 左右 = {(int)firstPose.Position.Z}");
                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL F_POINT_LASER_MEASUREMENT" } });
            }
            Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            this.LogInfo("等待点激光后处理执行完成 ...");
            wr = await robot.WaitForScriptFinish(CancellationToken);
            if (Device.Robot.Robot.WaitResult.Ok != wr)
            {
                this.LogError($"等待机械臂执行失败：{wr}");
                return ActivityResult.Failed;
            }

            this.LogInfo("点激光后处理执行完毕，再回到测量前的位置。");
            // RpRobotInterface.GetJointState取到的第一个值是外部轴，GoCustomPose的参数是从join0开始
            curJoints.Position.Remove(0);
            await GoCustomPose(activityContext, curJoints, "RP_GO_PRE_POSE");
            wr = await robot.WaitForScriptFinish(CancellationToken);
            if (Device.Robot.Robot.WaitResult.Ok != wr)
            {
                this.LogError($"等待机械臂执行失败：{wr}");
                return ActivityResult.Failed;
            }

            try
            {
                // 调用补偿计算
                var ar = await PositionCompensaionByLaser(activityContext);
            }
            catch (Exception ex)
            {
                return ActivityResult.Failed;
            }

            this.LogInfo("End MeasureLaserPoint.");
            return ActivityResult.Completed;

        }


        /// <summary>
        /// 点激光修正工件位置
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> PositionCompensaionByLaser(MacroContext activityContext)
        {
            var robot = activityContext.Executor.CutRobot;
            //string p1 = robot.RpRobotInterface.ReadVar("PR[53]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_CART);

            // 激光测量点是PR[60]-PR[68],一共9个点
            // 测量值是R[230]-R[238],一共9个值
            RDP.Cutting.AdjustProcessParam adjustProcessParam = new RDP.Cutting.AdjustProcessParam()
            {
                MacroExtraData = Macro.ExtraData,
                Process = WorkProcess,
                Profile = this.NestWorkflow.Nest.Profile,
            };
            if (activityContext.GetParam<bool>("use_test_data") == true)
            {
                // 方法2直接自己造数据
                if (activityContext.GetParam<bool>("use_AdjustProcess") == true)
                {
                    var D2R = (double x) => x * Math.PI / 180.0;
                    adjustProcessParam.LaserMeasurementPose.AddRange(new Pose[] {
                    RDP.ProcessExtension.CreatePoseWithEuler(787.917,-103.328,790.443,0.009,-45.014,179.979, true),
                    RDP.ProcessExtension.CreatePoseWithEuler(778.388,-145.760,790.040,0.009,-45.014,179.979, true),
                    RDP.ProcessExtension.CreatePoseWithEuler(786.998,-123.322,1006.042,0.009,-45.014,179.979, true),
                });
                    adjustProcessParam.MeasurementData.AddRange(new float[] { 0, 0, 0 });

                    for (int i = 0; i < adjustProcessParam.LaserMeasurementPose.Count; i++)
                    {
                        this.LogInfo($"点激光测量点p[{i + 1}]={adjustProcessParam.LaserMeasurementPose[i].ToStr()}, value={adjustProcessParam.MeasurementData[i]:F2}");
                    }
                }
                else
                {
                    string paramFileName = @"H:\Downloads\adjustProcessParam.json";
                    adjustProcessParam = Robim.Data.Utility.FromJsonFile<RDP.Cutting.AdjustProcessParam>(paramFileName);
                    this.LogDebug($"使用{paramFileName}文件进行点激光补偿。");
                    adjustProcessParam.Profile = NestWorkflow.Nest.Profile;
                    adjustProcessParam.MacroExtraData = Macro.ExtraData;
                    adjustProcessParam.Process = WorkProcess;
                }
            }
            else
            {
                try
                {
                    //if (activityContext.GetParam<bool>("use_AdjustProcess") == true)
                    this.LogDebug($"从机械臂PR[242-247],R[242-247]读取激光测量数据");
                    for (int i = 0; i < 3; i++)
                    {
                        this.LogDebug($"开始读取R[{242 + i}]");
                        float mData = robot.RpRobotInterface.ReadVarFloat($"R[{242 + i}]");
                        this.LogDebug($"读取R[{242 + i}]={mData:F2}");
                        //adjustProcessParam.MeasurementData.Add(mData);
                        adjustProcessParam.MeasurementData.Add(0);
                        this.LogDebug($"开始读取PR[{242 + i}]");
                        RDP.Pose mPose = robot.RpRobotInterface.ReadVarPose($"PR[{242 + i}]");
                        this.LogDebug($"读取PR[{242 + i}]={mPose.ToStr()}");
                        adjustProcessParam.LaserMeasurementPose.Add(mPose);
                    }
                }
                catch (Exception e)
                {
                    this.LogError($"读取机械臂寄存器失败：{e.Message},{e.StackTrace}");
                    return ActivityResult.Failed;
                }
            }

            adjustProcessParam.NestParam = NestWorkflow.Nest.NestParam.Clone();
            adjustProcessParam.CutParamList.AddRange(NestWorkflow.Nest.CutParamList);
            //if (activityContext.GetParam<bool>("use_AdjustProcess") == true)
            {
                this.LogDebug($"点激光补偿方法：AdjustProcess");
                adjustProcessParam.WorkpieceOriginPose = GetWorkpieceOriginPose();

                DumpMsg(adjustProcessParam, "LaserAdjustProcessParam.json", true);
                DumpMsg(WorkProcess, "BeforeLaserAdjustProcess.json", true);
                WorkProcess = await NestWorkflow.CuttingProcessClient.AdjustProcessAsync(adjustProcessParam);
            }


            DumpMsg(WorkProcess, "AfterLaserAdjustProcess.json", true);

            return ActivityResult.Completed;
        }

        RDP.Pose GetWorkpieceOriginPose()
        {
            var identityPose = new RDP.Pose { Position = new Data.Geometry.Point { X = 0, Y = 0, Z = 0 }, Orientation = new Quaternion { X = 0, Y = 0, Z = 0, W = 1 } };
            var originPose = NestWorkflow.Nest.Workpiece.OriginPose.Clone();
            // 球扁钢工艺的工件原点和规划的工件原点不一致，并且要取反
            originPose.Position.X = -originPose.Position.X;
            originPose.Position.Y = -originPose.Position.Y;
            originPose.Position.Z = -originPose.Position.Z;
            DumpPose("工件位置为:", originPose);
            // 得到推料外部轴的位置
            var exVaule = ExtractMacroMaxPushVal(WorkProcess, 0);
            this.LogDebug($"推料位置为:{exVaule}");

            var worldOriginPoseList = NestWorkflow.Executor.CutRobot.Planner.GetLaserCapPose(
                new List<RDP.Pose> { identityPose.Clone() },   // cap pose就是张艺工件坐标系下的pose,
                originPose.Clone(), // workpose就是之前说的 那个oriGin pose,
                                    // tcp pose就是如果你想返回是法兰的POSE， 就给TCP pose, 想获取工具头末端的就给个单位阵
                identityPose.Clone(),
                exVaule, // ex就是外部轴值
                true // 如果你想最后获得的是机器人坐标系下的，就给TRUE
                );
            worldOriginPoseList[0].Euler = worldOriginPoseList[0].Orientation.ToEuler();
            DumpPose("工件原点世界坐标为:", worldOriginPoseList[0]);
            return worldOriginPoseList[0];
        }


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