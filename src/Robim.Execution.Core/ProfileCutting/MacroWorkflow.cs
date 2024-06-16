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

namespace Robim.Execution.ProfileCutting
{
    // --------- 单步模式 ----------
    // 1上料至辊道
    // DoProcess
    // 2夹持进料
    // DoProcess
    // 3推料
    // DoProcess
    // 4压辊测量
    // ....
    // 5激光测量
    // ..
    // 6机械臂靠近
    // 7起弧切割
    // 8出料
    // 移位切割
    // 重新切割
    // 取消
    // 重新执行宏
    // 回Home点
    public enum Actions
    {
        Unknown = 0,
        //FeedToRollBed = 1,          // 1上料至辊道
        //GripperFeed = 2,            // 2夹持进料
        ProcessGeneration = 3,          // 工艺生成
        UpPressureRoller = 4,           // 抬起压辊
        PushToCuttingPosition = 5,  // 3推料
        DownPressureRoller = 6,     // 4压辊下压并测量
        PressureRollerCompensation = 7, // 压辊补偿
        MeasureLaserPoint = 8,      // 5点激光测量
        LaserPointCompensation = 9,    // 点激光补偿
        ApproachArm = 10,            // 6机械臂靠近
        Cut = 11,                    // 7起弧切割
        FullMacroCut = 12,               // 整个宏切割
        UnloadPart = 13,             // 8出料
        ShiftCutting = 14,           // 9移位切割
        CancelAction = 15,          // 10取消
        RedoAction = 16,            // 11重新执行
        MoveToHomePosition = 17,    // 12回Home点 

    };


    public class MacroContext : ActivityContext<Robim.Data.Process.Cutting.Macro>
    {
        public MacroContext(Macro data) : base(data)
        {
        }
        public ProfileCuttingExecutor Executor { get; set; }

        public Robim.Process.Cutting.ICuttingService ICuttingService { get; set; }
        public Robim.Process.Cutting.IPointLaserAdjustment IPointLaserAdjustment { get; set; }

        //public Nest Nest { get; set; }
        //public Part Part { get; set; }
    }


    public class MacroWorkflow : Robim.Execution.Workflow.Sequence<MacroContext, Actions, MacroContext>
    {
        public Robim.Data.Process.Cutting.WorkflowConfig Config {  get; protected set; }

        public event EventHandler MacroChanged;

        /// <summary>
        /// 当前加工的Macro
        /// </summary>
        public Macro Macro
        {
            get
            {
                return ((MacroContext)Context).Data;
            }
            set
            {
                ((MacroContext)Context).Data = value;
                ((MacroContext)ChildContext).Data = value;
                LogDebug($"New {Macro.Position} Macro[{PartWorkflow.CurMacroIndex}](id={Macro?.Id}) data has been set.");
                MacroChanged?.Invoke(this, EventArgs.Empty);
                Reset();
            }
        }

        public PartWorkflow PartWorkflow { get; protected set; }

        public NestWorkflow NestWorkflow
        {
            get
            {
                return PartWorkflow.NestWorkflow;
            }
        }

        //public MacroWorkflow()
        //    : this(new MacroContext(null))
        //{

        //}


        internal MacroWorkflow(MacroContext macroContext, PartWorkflow partWorkflow)
            : base()
        {
            this.PartWorkflow = partWorkflow;
            Config = new WorkflowConfig();

            Context = macroContext;
            ChildContext = macroContext;

            //AddChildActivity()
            AddChildActivity(Actions.UpPressureRoller, UpPressureRoller);
            AddChildActivity(Actions.PushToCuttingPosition, PushToCuttingPosition);
            AddChildActivity(Actions.DownPressureRoller, DownPressureRoller);
            AddChildActivity(Actions.PressureRollerCompensation, PressureRollerCompensation);
            AddChildActivity(Actions.ApproachArm, ApproachArm);
            // enable=fasle代表不会在流程中执行，只能手动执行
            AddChildActivity(Actions.MeasureLaserPoint, MeasureLaserPoint, false);
            AddChildActivity(Actions.Cut, Cut);
            AddChildActivity(Actions.FullMacroCut, FullMacroCut, false);
        }

        #region Actions

        void Sleep()
        {
            Thread.Sleep(1000 * 1);
        }


        /// <summary>
        /// 操作压辊
        /// </summary>
        /// <param name="activityContext"></param>
        /// <param name="inV">进料口垂直压辊  1：打开、2：关闭</param>
        /// <param name="inH">进料口水平压辊  1：打开、2：关闭</param>
        /// <param name="outV">出料口垂直压辊  1：打开、2：关闭</param>
        /// <param name="outH">出料口水平压辊  1：打开、2：关闭</param>
        /// <returns></returns>
        protected async Task<ActivityResult> PressureRollerOp(string scriptName, MacroContext activityContext, int inV, int inH, int outV, int outH)
        {
            LogDebug("Start PressureRollerOp.");

            RDP.ProcExecuteSrc procSrc = new RDP.ProcExecuteSrc()
            {
                Operation = RDP.ProcExecuteSrc.Types.Operation.Run,
                Src = new RDP.SrcFile
                {
                    Name = "a_air_cylider_judgment_q"
                }
            };

            RDP.Process process = new RDP.Process()
            {
                ProcessSequence = new RDP.ProcessSequence()
                {
                    Name = scriptName,
                    ProcessList =
                    {
                        // 进料口垂直压辊  1：打开、2：关闭
                        RDP.ProcessExtention.CreateProcSetVar(6, inV),
                        // 进料口水平压辊
                        RDP.ProcessExtention.CreateProcSetVar(7, inH),
                        // 出料口垂直压辊
                        RDP.ProcessExtention.CreateProcSetVar(8, outV),
                        // 出料口水平压辊
                        RDP.ProcessExtention.CreateProcSetVar(9, outH),
                        // 执行后处理
                        new RDP.Process
                        {
                            ExecuteSrc = procSrc,
                        }
                    }
                }
            };

            DumpMsg(process, "PressureRollerOp_out.json", true);

            Robim.Data.Process.ActionResult ret =
                await Task.FromResult(activityContext.Executor.DoProcess(process));

            LogDebug("End PressureRollerOp.");
            return ToActivityResult(ret);
        }

        /// <summary>
        /// 压辊自动操作
        /// </summary>
        /// <param name="scriptName"></param>
        /// <param name="activityContext"></param>
        /// <param name="rightUnclamped">是否脱手切割</param>
        /// <param name="macroPosition">型材序号	1：第一个宏；2：不是第一个宏；3：最后一个宏</param>
        /// <param name="macroType">零件序号	1：左端宏；2：中间宏；3：右端宏</param>
        /// <param name="profileHeight">型材界面高度</param>
        /// <param name="profileWidth">型材界面宽度</param>
        /// <returns></returns>
        protected async Task<ActivityResult> PressureRollerAutoOp(string scriptName, MacroContext activityContext, bool rightUnclamped, int macroPosition, int macroType, float profileHeight, float profileWidth)
        {
            LogDebug("Start PressureRollerAutoOp.");

            RDP.ProcExecuteSrc procSrc = new RDP.ProcExecuteSrc()
            {
                Operation = RDP.ProcExecuteSrc.Types.Operation.Run,
                Src = new RDP.SrcFile
                {
                    Name = "a_air_cylider_judgment_f"
                }
            };

            RDP.Process process = new RDP.Process()
            {
                ProcessSequence = new RDP.ProcessSequence()
                {
                    Name = scriptName,
                    ProcessList =
                    {
                        // 是否脱手切割,1：脱手；2：非脱手
                        RDP.ProcessExtention.CreateProcSetVar(113, rightUnclamped?1:2),
                        // 型材序号	1：第一个宏；2：不是第一个宏；3：最后一个宏
                        RDP.ProcessExtention.CreateProcSetVar(114, macroPosition),
                        // 零件序号	1：左端宏；2：中间宏；3：右端宏
                        RDP.ProcessExtention.CreateProcSetVar(115, macroType),
                        // 型材界面高度
                        RDP.ProcessExtention.CreateProcSetVar(117, profileHeight),
                        // 型材界面宽度
                        RDP.ProcessExtention.CreateProcSetVar(118, profileWidth),
                        // 执行后处理
                        new RDP.Process
                        {
                            ExecuteSrc = procSrc,
                        }
                    }
                }
            };

            DumpMsg(process, "PressureRollerAutoOp_out.json", true);

            Robim.Data.Process.ActionResult ret =
                await Task.FromResult(activityContext.Executor.DoProcess(process));

            LogDebug("End PressureRollerAutoOp.");
            return ToActivityResult(ret);
        }

        /// <summary>
        /// 抬压辊
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected async Task<ActivityResult> UpPressureRoller(MacroContext activityContext)
        {
            LogInfo("Start UpPressureRoller.");
            // 余料长度
            float offcuts = NestWorkflow.Nest.Profile.RawLength - NestWorkflow.Nest.Profile.UsedLength;
            // 是否脱手宏
            bool rightUnclamped = (NestWorkflow.IsLastMacro && (offcuts < 500));
            // 型材序号	1：第一个宏；2：不是第一个宏；3：最后一个宏
            int macroPosition = NestWorkflow.IsFirstMacro ? 1 : NestWorkflow.IsLastMacro ? 3 : 2;
            // 零件序号	1：左端宏；2：中间宏；3：右端宏
            // 机械臂理解的左端宏和套料是反的！！！！！！！！！！！
            int macroType = Macro.Position == Macro.Types.Position.Left ? 3 : Macro.Position ==  Macro.Types.Position.Mid ? 2 : 1;
            // 型材界面高度
            float profileHeight = (float)NestWorkflow.Nest.Profile.ParamA;
            // 型材界面宽度
            float profileWidth = (float)NestWorkflow.Nest.Profile.ParamB;

            var ret = await PressureRollerAutoOp("RP_Up_Roller", activityContext, rightUnclamped, macroPosition, macroType, profileHeight, profileWidth);

            LogInfo("End UpPressureRoller.");
            return ret;
        }

        /// <summary>
        /// 推料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected async Task<ActivityResult> PushToCuttingPosition(MacroContext activityContext)
        {
            LogInfo("Start PushToCuttingPosition.");


            Robim.Data.Process.ActionResult ret = activityContext.Executor.PushToCuttingPosition(activityContext.Data.PlannedProcess);
            if (ret.Ret != RDP.ErrorCode.Ok)
            {

            }

            Sleep();
            LogInfo($"End PushToCuttingPosition. {ret}");

           return ActivityResult.Completed;
        }


        /// <summary>
        /// 压下压辊并测量
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected async Task<ActivityResult> DownPressureRoller(MacroContext activityContext)
        {
            LogInfo("Start DownPressureRoller.");

            var ret = await PressureRollerOp("RP_Down_Roller", activityContext, 1, 1, 2, 2);

            LogInfo($"End DownPressureRoller. {ret}");
            return ret;
        }

        /// <summary>
        /// 压辊补偿
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected async Task<ActivityResult> PressureRollerCompensation(MacroContext activityContext)
        {
            LogInfo("Start PressureRollerCompensation.");

            //activityContext.Data.PlannedProcess.ToJsonFile("")
            DumpMsg(activityContext.Data.PlannedProcess, "PressureRollerCompensation_in.json", true);

            AdjustProcessParam adjustProcessParam = new AdjustProcessParam()
            {
                 MacroExtraData = Macro.ExtraData,
                 NestParam = NestWorkflow.Nest.NestParam,
                 Process = Macro.PlannedProcess,
            };
            adjustProcessParam.CutParamList.AddRange(NestWorkflow.Nest.CutParamList);

            var robot = activityContext.Executor.CutRobot;
            // R[10]   进料口垂直压辊真实数据
            // R[11]   进料口水直压辊真实数据
            // R[12]   出料口垂直压辊真实数据
            // R[13]   出料口水平压辊真实数据
            float inV = float.Parse(robot.RpRobotInterface.ReadVar("R[10]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_FLOAT));
            float inH = float.Parse(robot.RpRobotInterface.ReadVar("R[11]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_FLOAT));
            float outV = float.Parse(robot.RpRobotInterface.ReadVar("R[12]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_FLOAT));
            float outH = float.Parse(robot.RpRobotInterface.ReadVar("R[13]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_FLOAT));

            this.LogDebug($"读取到压辊值（inV={inV}，inH={inH}，outV={outV}， outH={outH}）");

            // 宽在前，高在后
            //adjustProcessParam.MeasurementData.Add(138.51f);
            //adjustProcessParam.MeasurementData.Add(74.72f);
            adjustProcessParam.MeasurementData.Add(inH);
            adjustProcessParam.MeasurementData.Add(inV);
            adjustProcessParam.MeasurementData.Add(outH);
            adjustProcessParam.MeasurementData.Add(outV);

            var processNew = activityContext.IPointLaserAdjustment.PressureRollerCompensate(adjustProcessParam);
            DumpMsg(processNew, "PressureRollerCompensation_out.json", true);

            LogInfo("End PressureRollerCompensation.");
            return ActivityResult.Completed;
        }




        /// <summary>
        /// 机械臂靠近
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> ApproachArm(MacroContext activityContext)
        {
            LogInfo("Start ApproachArm.");
            Robim.Data.Process.ActionResult ret = activityContext.Executor.ApproachArm(activityContext.Data.PlannedProcess);
            //activityContext.Data
            Sleep();
            LogInfo($"End ApproachArm. {ret}");
            return ActivityResult.Completed;
        }


        /// <summary>
        /// 起弧切割
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> Cut(MacroContext activityContext)
        {
            LogInfo("Start Cut.");
            Robim.Data.Process.ActionResult ret = activityContext.Executor.Cut(activityContext.Data.PlannedProcess);

            //activityContext.Data
            Sleep();
            LogInfo($"End Cut. {ret}");
            return ActivityResult.Completed;
        }


        /// <summary>
        /// 整个宏的完整切割步骤
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> FullMacroCut(MacroContext activityContext)
        {
#if false
            LogInfo("Start FullMacroCut.");
            var procPush = activityContext.Executor.GetPushToCuttingPositionProcess(activityContext.Data.PlannedProcess);
            procPush.ProcessSequence.Name = "RP_Push";
            var procApproach = ProfileCuttingExecutor.GetApproachArmProcess(activityContext.Data.PlannedProcess);
            procApproach.ProcessSequence.Name = "RP_ApproachArm";
            var procCut = ProfileCuttingExecutor.GetCuttingProcess(activityContext.Data.PlannedProcess);
            procCut.ProcessSequence.Name = "RP_Cut";

            if (procPush.ProcessCase != RDP.Process.ProcessOneofCase.ProcessSequence)
                return ActivityResult.Failed;
            if (procApproach.ProcessCase != RDP.Process.ProcessOneofCase.ProcessSequence)
                return ActivityResult.Failed;
            if (procCut.ProcessCase != RDP.Process.ProcessOneofCase.ProcessSequence)
                return ActivityResult.Failed;

            RDP.ActionResult ar = new RDP.ActionResult();
            //推料
            LogDebug($"Start Push");
            ar = activityContext.Executor.DoProcess(procPush);
            LogDebug($"End Push {ar}");
            if (ar != Executor.ResultOk)
            {
                return ActivityResult.Failed;
            }
            //靠近
            LogDebug($"Start Approach");
            ar = activityContext.Executor.DoProcess(procApproach);
            LogDebug($"End Approach {ar}");
            if (ar != Executor.ResultOk)
            {
                return ActivityResult.Failed;
            }
            //切割
            LogDebug($"Start Cut []");
            ar = activityContext.Executor.DoProcess(procCut);
            LogDebug($"End Cut [] {ar}");
            if (ar != Executor.ResultOk)
            {
                return ActivityResult.Failed;
            }

            //activityContext.Data.PlannedProcess.ProcessSequence.Name = "RP_FullMacroCut";
            //Robim.Data.Process.ActionResult ret = activityContext.Executor.DoProcess(activityContext.Data.PlannedProcess);

            //activityContext.Data
            Sleep();
            LogInfo("End FullMacroCut.");
#endif
            return ActivityResult.Completed;
        }



        /// <summary>
        /// 点激光测量
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> MeasureLaserPoint(MacroContext activityContext)
        {
            LogDebug("Start MeasureLaserPoint.");
            //var client = new Robim.Service.CommonClient(Config.ProcessServer.Address, Config.ProcessServer.Port);
            //MeasurementWayPointList? measurementWayPointList =
            //    await client.DoCmdAsync<BinaryParam, MeasurementWayPointList>(
            //        "get_measurement_way_pointList_old", 
            //        new BinaryParam() { Value = activityContext.Data.ExtraData }
            //        );

            //MeasurementWayPointList? measurementWayPointList = activityContext.Data.LaserWayPoint;

            //activityContext.Data.

            // 得到推料外部轴的位置
            (var process, var exVaule) = NestWorkflow.Executor.GetPushToCuttingPositionProcess(activityContext.Data.PlannedProcess);

            // 获取点激光测量点
            var wpList = await NestWorkflow.CuttingProcessClient.GetOneFaceMeasurementWayPointListAsync(
                    new BinaryParam()
                    {
                        Value = Macro.ExtraData,
                    }
                );

            // 推料外部轴的值
            //float exVaule = ret.Data.Unpack<FloatValue>().Value;
            var pose = wpList.Items.First().Pose;
            pose.Euler = pose.Orientation.ToEuler();

            var dumpPose = (string label, RDP.Pose x) =>
            {
                // 发那科 W,P,R是绕 x,y,z旋转
                // 欧拉的A, B, C是绕 ZYX
                LogInfo($"{label}(X:{x.Position?.X:F2},Y:{x.Position?.Y:F2},Z:{x.Position?.Z:F2}),(W={x.Euler?.C:F2},P={x.Euler?.B:F2},R={x.Euler?.A:F2})");
            };
            dumpPose("点激光测量点工件坐标为:", pose);
            LogInfo($"推料外部轴的值={exVaule:F3}");
            var poseList = new List<RDP.Pose>()
            {
                pose,
            };

            var originPose = NestWorkflow.Nest.Workpiece.OriginPose.Clone();
            originPose.Position.X = -originPose.Position.X;
            originPose.Position.Y = -originPose.Position.Y;
            originPose.Position.Z = -originPose.Position.Z;
            originPose.Orientation.W = 1;


            DumpMsg(pose, "capPose.json", true);
            DumpMsg(originPose, "originPose.json", true);

            var identityPose = new RDP.Pose { Position = new Data.Geometry.Point { X = 0, Y = 0, Z = 0 }, Orientation = new Quaternion { X = 0, Y = 0, Z = 0, W = 1 } };
            var basePoseList = NestWorkflow.Executor.CutRobot.Planner.RobotSystem.GetLaserCapPose(
                poseList,   // cap pose就是张艺工件坐标系下的pose,
                originPose.Clone(), // workpose就是之前说的 那个oriGin pose,
                identityPose.Clone(),            // tcp pose就是如果你想返回是法兰的POSE， 就给TCP pose, 想获取工具头末端的就给个单位阵
                exVaule, // ex就是外部轴值
               true // 如果你想最后获得的是机器人坐标系下的，就给TRUE
                );


            var basePose = basePoseList.First();
            basePose.Euler = basePose.Orientation.ToEuler();
            dumpPose("点激光测量点base坐标为：", basePose);

            var baseOriginPoseList = NestWorkflow.Executor.CutRobot.Planner.RobotSystem.GetLaserCapPose(
    new List<RDP.Pose> { identityPose.Clone() },   // cap pose就是张艺工件坐标系下的pose,
    originPose.Clone(), // workpose就是之前说的 那个oriGin pose,
                // tcp pose就是如果你想返回是法兰的POSE， 就给TCP pose, 想获取工具头末端的就给个单位阵
   identityPose.Clone(),
   exVaule, // ex就是外部轴值
   true // 如果你想最后获得的是机器人坐标系下的，就给TRUE
    );
            baseOriginPoseList[0].Euler = baseOriginPoseList[0].Orientation.ToEuler();
            dumpPose("工件原点base坐标为:", baseOriginPoseList[0]);



            Sleep();
            LogDebug("End MeasureLaserPoint.");
            return ActivityResult.Completed;
        }


        /// <summary>
        /// 取消
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        public async Task<ActivityResult> CancelAction(MacroContext activityContext)
        {
            //activityContext.Data

            return null;
        }


        /// <summary>
        /// 重新执行
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> RedoAction(MacroContext activityContext)
        {
            //activityContext.Data

            return ActivityResult.Completed;
        }

#endregion  // Actions

     }
}
