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

namespace Robim.Execution.ProfileCutting.JingHang
{
    public class MacroWorkflow : Robim.Execution.ProfileCutting.MacroWorkflow
    {
        public MacroWorkflow(MacroContext macroContext, PartWorkflow partWorkflow) : base(macroContext, partWorkflow)
        {
        }



        protected override async Task<ActivityResult> MeasureLaserPoint(MacroContext activityContext)
        {
            this.LogInfo($"Start MeasureLaserPoint.MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            if (activityContext.GetParam<bool>("laser_no_arm_action") == true)
            {
                this.LogWarn($"不实际执行点激光测量.");
                var r = await PositionCompensaionByLaser(activityContext);
                this.LogInfo("End MeasureLaserPoint.");
                return r;
            }

            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_LASER_MEASURE";
            RDP.Cutting.Macro macro = activityContext.Data;
            int laserHeightRegisterAddr = 60;
            int laserPoseRegisterAddr = 230;
            if (!activityContext.GetParam<bool>("use_laser_script") == true)
            {
                this.LogDebug($"使用规划路径进行点激光测量。");
                //初始化
                //scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_LASER_INIT" } });
                //foreach (var onePointProcess in macro.AdjustedProcess.ProcessSequence.ProcessList)
                //{
                //    //移动
                //    scriptProcess.ProcessSequence.ProcessList.Add(onePointProcess);
                //    if (onePointProcess.ProcessSequence.Name.StartsWith("measurePoint"))
                //    {
                //        //设置坐标系
                //        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" UFRAME_NUM=0" } });
                //        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" UTOOL_NUM=10" } });
                //        //采集数据
                //        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" WAIT   2.00(sec)" } });
                //        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{laserPoseRegisterAddr++}]=R[112] " } });
                //        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" PR[{laserHeightRegisterAddr++}]=LPOS  " } });
                //        //恢复坐标系
                //        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" UFRAME_NUM=1" } });
                //        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" UTOOL_NUM=1" } });
                //    }
                //    else
                //    {
                //        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" --ch:transition" } });
                //    }
                //};
            }
            else
            {
                this.LogWarn($"使用示教程序进行点激光测量。");
                //if (activityContext.GetParam<bool>("use_AdjustProcess") == true)
                //{
                //    this.LogWarn($"使用示教程序进行点激光测量。");
                //    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_LASER_CAL" } });
                //}
            }
            Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            var robot = NestWorkflow.Executor.CutRobot;
            robot.WaitForScriptFinish(CancellationToken);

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
                Process = Macro.PlannedProcess,
                Profile = this.NestWorkflow.Nest.Profile,
            };
            if (activityContext.GetParam<bool>("use_test_data") == true)
            {
                string paramFileName = @"D:\Downloads\LaserAdjustProcessParam.json";
                adjustProcessParam = Robim.Data.Utility.FromJsonFile<RDP.Cutting.AdjustProcessParam>(paramFileName);
                this.LogDebug($"使用{paramFileName}文件进行点激光补偿。");
                adjustProcessParam.MacroExtraData = Macro.ExtraData;
                adjustProcessParam.Process = Macro.PlannedProcess;
            }
            else
            {
                //if (activityContext.GetParam<bool>("use_AdjustProcess") == true)
#if false
            string p1 = robot.RpRobotInterface.ReadVar("PR[53]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_CART);
            string p2 = robot.RpRobotInterface.ReadVar("PR[54]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_CART);
            string p3 = robot.RpRobotInterface.ReadVar("PR[55]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_CART);
#else
                string p1 = "1424.564, 212.009, 1254.950, 134.232, -39.509, -147.708, 0.000, 0.000, 0.000, 0, 0, 0";
                string p2 = "1424.564, 212.009, 1254.950, 134.232, -39.509, -147.708, 0.000, 0.000, 0.000, 0, 0, 0";
                string p3 = "1424.564, 212.009, 1254.950, 134.232, -39.509, -147.708, 0.000, 0.000, 0.000, 0, 0, 0";
#endif
                this.LogInfo($"点激光测量点p1={p1}");
                this.LogInfo($"点激光测量点p2={p2}");
                this.LogInfo($"点激光测量点p3={p3}");

                {
                    this.LogDebug($"从机械臂R[230-241],RP[60-71]读取激光测量数据");
                    for (int i = 0; i < 13; i++)
                    {
                        float mData = robot.RpRobotInterface.ReadVarFloat($"R[{230 + i}]");
                        adjustProcessParam.MeasurementData.Add(mData);
                        RDP.Pose mPose = robot.RpRobotInterface.ReadVarPose($"PR[{60 + i}]");
                        adjustProcessParam.LaserMeasurementPose.Add(mPose);
                    }
                    // 边沿数值寄存在228和229
                    // 外翼上沿
                    adjustProcessParam.MeasurementData[9] = robot.RpRobotInterface.ReadVarFloat($"R[227]");
                    // 外翼下沿
                    adjustProcessParam.MeasurementData[10] = robot.RpRobotInterface.ReadVarFloat($"R[228]");
                    // 内翼上沿
                    adjustProcessParam.MeasurementData[11] = robot.RpRobotInterface.ReadVarFloat($"R[229]");
                    // 内翼下沿
                    adjustProcessParam.MeasurementData[12] = robot.RpRobotInterface.ReadVarFloat($"R[239]");
                }
      
            }

            adjustProcessParam.NestParam = NestWorkflow.Nest.NestParam.Clone();
            adjustProcessParam.CutParamList.AddRange(NestWorkflow.Nest.CutParamList);
            //if (activityContext.GetParam<bool>("use_AdjustProcess") == true)
            {
                this.LogDebug($"点激光补偿方法：AdjustProcess");
                var identityPose = new RDP.Pose { Position = new Data.Geometry.Point { X = 0, Y = 0, Z = 0 }, Orientation = new Quaternion { X = 0, Y = 0, Z = 0, W = 1 } };
                var originPose = NestWorkflow.Nest.Workpiece.OriginPose.Clone();
                DumpPose("工件位置为:", originPose);
                // 得到推料外部轴的位置
                var exVaule = ExtractMacroMaxPushVal(activityContext.Data.PlannedProcess, 1);
                this.LogDebug($"推料位置为:{exVaule}");

                var worldOriginPoseList = NestWorkflow.Executor.CutRobot.Planner.RobotSystem.GetLaserCapPose(
                    new List<RDP.Pose> { identityPose.Clone() },   // cap pose就是张艺工件坐标系下的pose,
                    originPose.Clone(), // workpose就是之前说的 那个oriGin pose,
                                        // tcp pose就是如果你想返回是法兰的POSE， 就给TCP pose, 想获取工具头末端的就给个单位阵
                    identityPose.Clone(),
                    exVaule, // ex就是外部轴值
                    true // 如果你想最后获得的是机器人坐标系下的，就给TRUE
                    );
                worldOriginPoseList[0].Euler = worldOriginPoseList[0].Orientation.ToEuler();
                DumpPose("工件原点世界坐标为:", worldOriginPoseList[0]);
                adjustProcessParam.WorkpieceOriginPose = worldOriginPoseList[0];

                DumpMsg(adjustProcessParam, "LaserAdjustProcessParam.json", true);
                DumpMsg(Macro.PlannedProcess, "BeforeLaserAdjustProcess.json", true);
                Macro.PlannedProcess = await NestWorkflow.CuttingProcessClient.AdjustProcessAsync(adjustProcessParam);
            }


            DumpMsg(Macro.PlannedProcess, "AfterLaserAdjustProcess.json", true);

            return ActivityResult.Completed;
        }

        RDP.Pose GetWorkpieceOriginPose()
        {
            // 得到推料外部轴的位置
            var exVaule = ExtractMacroMaxPushVal(this.Macro.PlannedProcess, 1);
            this.LogDebug($"推料位置为:{exVaule}");

            var identityPose = new RDP.Pose { Position = new Data.Geometry.Point { X = 0, Y = 0, Z = 0 }, Orientation = new Quaternion { X = 0, Y = 0, Z = 0, W = 1 } };
            var originPose = NestWorkflow.Nest.Workpiece.OriginPose.Clone();
            var worldOriginPoseList = NestWorkflow.Executor.CutRobot.Planner.RobotSystem.GetLaserCapPose(
                    new List<RDP.Pose> { identityPose.Clone() },   // cap pose就是张艺工件坐标系下的pose,
                    originPose.Clone(),     // workpose就是之前说的 那个oriGin pose,                                 
                    identityPose.Clone(),   // tcp pose就是如果你想返回是法兰的POSE， 就给TCP pose, 想获取工具头末端的就给个单位阵
                    exVaule,                // ex就是外部轴值
                    true           // 如果你想最后获得的是机器人坐标系下的，就给TRUE
                    );
            worldOriginPoseList[0].Euler = worldOriginPoseList[0].Orientation.ToEuler();
            DumpPose("工件原点世界坐标为:", worldOriginPoseList[0]);
            return worldOriginPoseList[0];
        }
    }
}