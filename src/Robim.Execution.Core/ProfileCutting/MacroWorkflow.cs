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
        ProcessGeneration,          // 工艺生成
        UpPressureRoller,           // 抬起压辊
        PushToCuttingPosition = 3,  // 3推料
        DownPressureRoller = 4,     // 4压辊下压并测量
        PressureRollerCompensation, // 压辊补偿
        MeasureLaserPoint = 5,      // 5点激光测量
        LaserPointCompensation,    // 点激光补偿
        ApproachArm = 6,            // 6机械臂靠近
        Cut = 7,                    // 7起弧切割
        FullMacroCut,               // 整个宏切割
        UnloadPart = 8,             // 8出料
        ShiftCutting = 9,           // 9移位切割
        CancelAction = 10,          // 10取消
        RedoAction = 11,            // 11重新执行
        MoveToHomePosition = 12,    // 12回Home点 

    };


    public class MacroContext : ActivityContext<Robim.Data.Process.Cutting.Macro>
    {
        public MacroContext(Macro data) : base(data)
        {
        }
        public ProfileCuttingExecutor Executor { get; set; }

        public Robim.Process.Cutting.ICuttingService ICuttingService { get; set; }
        public Robim.Process.Cutting.IPointLaserAdjustment IPointLaserAdjustment { get; set; }

        public Nest Nest { get; set; }
        public Part Part { get; set; }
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
                LogDebug($"New Macro(id={Macro?.Id}) data has been set.");
                MacroChanged?.Invoke(this, EventArgs.Empty);
                Reset();
            }
        }

        public MacroWorkflow()
            : this(new MacroContext(null))
        {

        }


        public MacroWorkflow(MacroContext macroContext)
            : base()
        {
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
                    Name = "Z_Air_cylider_control"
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
        /// 抬压辊
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected async Task<ActivityResult> UpPressureRoller(MacroContext activityContext)
        {
            LogInfo("Start UpPressureRoller.");

            var ret = await PressureRollerOp("RP_Up_Roller", activityContext, 1, 1, 1, 1);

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

            var ret = await PressureRollerOp("RP_Down_Roller", activityContext, 2, 2, 2, 2);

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
                 MacroExtraData = activityContext.Data.ExtraData,
                 NestParam = activityContext.Nest.NestParam,
                 Process = activityContext.Data.PlannedProcess,
            };
            adjustProcessParam.CutParamList.AddRange(activityContext.Nest.CutParamList);
            // 宽在前，高在后
            adjustProcessParam.MeasurementData.Add(138.51f);
            adjustProcessParam.MeasurementData.Add(74.72f);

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
            LogInfo("Start FullMacroCut.");
            var procPush = activityContext.Executor.GetPushToCuttingPositionProcess(activityContext.Data.PlannedProcess);
            var procCut = ProfileCuttingExecutor.GetCuttingProcess(activityContext.Data.PlannedProcess);

            if (procPush.ProcessCase != RDP.Process.ProcessOneofCase.ProcessSequence)
                return ActivityResult.Failed;
            if (procCut.ProcessCase != RDP.Process.ProcessOneofCase.ProcessSequence)
                return ActivityResult.Failed;

            RDP.ActionResult ar = new RDP.ActionResult();
            if(procCut.ProcessSequence.ProcessList.Count != procPush.ProcessSequence.ProcessList.Count)
            {
                LogError($"Cut count({procCut.ProcessSequence.ProcessList.Count}) does not match Push count({procPush.ProcessSequence.ProcessList.Count}).");
                return ActivityResult.Failed;
            }
            for (int i = 0; i < procCut.ProcessSequence.ProcessList.Count; i++)
            {
                int idx = i + 1;
                LogDebug($"Start Push [{idx}]");
                //procPush.ProcessSequence.ProcessList[i].ProcessSequence.Name = $"RP_Push_{idx}";
                var processSeqence = new Robim.Data.Process.Process()
                {
                    ProcessSequence = new RDP.ProcessSequence
                    {
                        Name = $"RP_Push_{idx}",
                        ProcessList =
                        {
                            procPush.ProcessSequence.ProcessList[i]
                        }
                    }
                };
                ar =  activityContext.Executor.DoProcess(processSeqence);
                LogDebug($"End Push [{idx}] {ar}");

                LogDebug($"Start Cut [{idx}]");

                var processSeqence2 = new Robim.Data.Process.Process()
                {
                    ProcessSequence = new RDP.ProcessSequence
                    {
                        Name = $"RP_Cut_{idx}",
                        ProcessList =
                        {
                            procCut.ProcessSequence.ProcessList[i]
                        }
                    }
                };
                ar = activityContext.Executor.DoProcess(processSeqence2);
                LogDebug($"End Cut [{idx}] {ar}");
            }

            //activityContext.Data.PlannedProcess.ProcessSequence.Name = "RP_FullMacroCut";
            //Robim.Data.Process.ActionResult ret = activityContext.Executor.DoProcess(activityContext.Data.PlannedProcess);

          //activityContext.Data
            Sleep();
            LogInfo("End FullMacroCut.");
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
