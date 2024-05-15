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
        //FeedToRollBed = 1,          // 1上料至辊道
        //GripperFeed = 2,            // 2夹持进料
        UpPressureRoller,           // 抬起压辊
        PushToCuttingPosition = 3,  // 3推料
        DownPressureRoller = 4,     // 4压辊下压并测量
        PressureRollerCompensation, // 压辊补偿
        MeasureLaserPoint = 5,      // 5点激光测量
        LaserPointCompensation ,    // 点激光补偿
        ApproachArm = 6,            // 6机械臂靠近
        Cut = 7,                    // 7起弧切割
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
            AddChildActivity(Actions.PushToCuttingPosition, PushToCuttingPosition);
            AddChildActivity(Actions.ApproachArm, ApproachArm);
            AddChildActivity(Actions.MeasureLaserPoint, MeasureLaserPoint);
            AddChildActivity(Actions.Cut, Cut);
        }

        #region Actions

        void Sleep()
        {
            Thread.Sleep(1000 * 1);
        }

        /// <summary>
        /// 抬压辊
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected async Task<ActivityResult> UpPressureRoller(MacroContext activityContext)
        {
            LogDebug("Start UpPressureRoller.");

            var NewProcSetVar = (int address, int val) =>
            {
                RDP.ProcSetVar proc = new RDP.ProcSetVar()
                {
                    VarPack = new RDP.VariablePack
                    {
                        VarType = RDP.VariableType.R,
                        Address = address,
                        Count = 1,
                        Vars =
                        {
                            new RDP.Variable
                            {
                                IntValue = val
                            }
                        }
                    }
                };
                return new RDP.Process
                {
                    SetVar = proc,
                };
            };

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
                    ProcessList =
                    {
                        // 进料口垂直压辊  1：打开、2：关闭
                        NewProcSetVar(6, 1),
                        // 进料口水平压辊
                        NewProcSetVar(7, 1),
                        // 出料口垂直压辊
                        NewProcSetVar(8, 1),
                        // 出料口水平压辊
                        NewProcSetVar(9, 1),
                        // 执行后处理
                        new RDP.Process
                        {
                            ExecuteSrc = procSrc,
                        }
                    }
                }
            };




            Robim.Data.Process.ActionResult ret =
                await Task.FromResult(activityContext.Executor.DoProcess(process));

            //if (ret.Ret != ErrorCode.Ok)
            //{
            //    LogError($"UpPressureRoller Error. {ret}");
            //    var r =  new ActivityResult(ActivityState.Failed, (int)ret.Ret, ret.Info);
            //    LogDebug("End UpPressureRoller.");
            //    return r;
            //}

            //Sleep();
            //LogDebug("End UpPressureRoller.");
            return ToActivityResult(ret);
        }

        /// <summary>
        /// 推料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected async Task<ActivityResult> PushToCuttingPosition(MacroContext activityContext)
        {
            LogDebug("Start PushToCuttingPosition.");

            Robim.Data.Process.ActionResult ret = activityContext.Executor.PushToCuttingPosition(activityContext.Data.PlannedProcess);
            if (ret.Ret != RDP.ErrorCode.Ok)
            {

            }

            Sleep();
            LogDebug("End PushToCuttingPosition.");
            return ActivityResult.Completed;
        }


        /// <summary>
        /// 机械臂靠近
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> ApproachArm(MacroContext activityContext)
        {
            LogDebug("Start ApproachArm.");
            Robim.Data.Process.ActionResult ret = activityContext.Executor.ApproachArm(activityContext.Data.PlannedProcess);
            //activityContext.Data
            Sleep();
            LogDebug("End ApproachArm.");
            return ActivityResult.Completed;
        }


        /// <summary>
        /// 起弧切割
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> Cut(MacroContext activityContext)
        {
            LogDebug("Start Cut.");
            Robim.Data.Process.ActionResult ret = activityContext.Executor.Cut(activityContext.Data.PlannedProcess);

            //activityContext.Data
            Sleep();
            LogDebug("End Cut.");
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
