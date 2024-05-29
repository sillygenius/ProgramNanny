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
            AddChildActivity(Actions.UpPressureRoller, UpPressureRoller);
            AddChildActivity(Actions.PushToCuttingPosition, PushToCuttingPosition);
            AddChildActivity(Actions.DownPressureRoller, DownPressureRoller);
            AddChildActivity(Actions.PressureRollerCompensation, PressureRollerCompensation);
            AddChildActivity(Actions.ApproachArm, ApproachArm);
            AddChildActivity(Actions.MeasureLaserPoint, MeasureLaserPoint);
            AddChildActivity(Actions.Cut, Cut);
            AddChildActivity(Actions.FullMacroCut, FullMacroCut);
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
            LogDebug("Start UpPressureRoller.");

            var ret = await PressureRollerOp("UpPressureRoller", activityContext, 1, 1, 1, 1);

            LogDebug("End UpPressureRoller.");
            return ret;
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
            LogDebug($"End PushToCuttingPosition. {ret}");
            return ActivityResult.Completed;
        }


        /// <summary>
        /// 压下压辊并测量
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected async Task<ActivityResult> DownPressureRoller(MacroContext activityContext)
        {
            LogDebug("Start DownPressureRoller.");

            var ret = await PressureRollerOp("DownPressureRoller", activityContext, 2, 2, 2, 2);

            LogDebug($"End DownPressureRoller. {ret}");
            return ret;
        }

        /// <summary>
        /// 压辊补偿
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected async Task<ActivityResult> PressureRollerCompensation(MacroContext activityContext)
        {
            LogDebug("Start PressureRollerCompensation.");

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

            LogDebug("End PressureRollerCompensation.");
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
            LogDebug($"End ApproachArm. {ret}");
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
            LogDebug($"End Cut. {ret}");
            return ActivityResult.Completed;
        }


        /// <summary>
        /// 整个宏的完整切割步骤
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> FullMacroCut(MacroContext activityContext)
        {
            LogDebug("Start FullMacroCut.");
            var procPush = ProfileCuttingExecutor.GetPushToCuttingPositionProcess(activityContext.Data.PlannedProcess);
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
            LogDebug("End FullMacroCut.");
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




        #region 规划

        /// <summary>
        /// 循环处理nest的每个宏
        /// </summary>
        /// <param name="nest"></param>
        /// <param name="action"></param>
        /// <param name="macroOrder"></param>
        public static void ForEach(Nest nest, System.Action<Macro> action, bool leftToRight = true)
        {
            if (action == null)
            {
                return;
            }

            for (int i = 0; i < nest.Parts.Count; i++)
            {
                ForEach(nest.Parts[i], action, leftToRight);
            }
        }

        /// <summary>
        /// 循环处理part的每个宏
        /// </summary>
        /// <param name="part"></param>
        /// <param name="action"></param>
        /// <param name="macroOrder"></param>
        public static void ForEach(Part part, System.Action<Macro> action, bool leftToRight = true)
        {
            if (action == null)
            {
                return;
            }

            if (leftToRight)
            {
                action(part.LeftMacro);
                foreach (var macro in part.MidMacros)
                {
                    action(macro);
                }
                action(part.RightMacro);
            }
            else
            {
                action(part.RightMacro);
                foreach (var macro in part.MidMacros)
                {
                    action(macro);
                }
                action(part.LeftMacro);
            }
        }
        public static async Task ForEachAsync(Nest nest, Func<Macro, Task> func, bool leftToRight = true)
        {
            if (func == null)
            {
                return;
            }

            for (int i = 0; i < nest.Parts.Count; i++)
            {
                await ForEachAsync(nest.Parts[i], func, leftToRight);
            }
        }

        public static async Task ForEachAsync(Part part, Func<Macro, Task> func, bool leftToRight = true)
        {
            if (func == null)
            {
                return;
            }

            if (leftToRight)
            {
                await func(part.LeftMacro);
                foreach (var macro in part.MidMacros)
                {
                    await func(macro);
                }
                await func(part.RightMacro);
            }
            else
            {
                await func(part.RightMacro);
                foreach (var macro in part.MidMacros)
                {
                    await func(macro);
                }
                await func(part.LeftMacro);
            }
        }

        private static Robim.Robot.RobotSystem? _robotSystem; // 不加载URDF的话是会报错的
        public static Robim.Robot.Arm _arm;
        private Dictionary<int, Robim.Robot.Tool> _tools = new Dictionary<int, Robim.Robot.Tool>(); // 存放工具头信息
        /// <summary>
        /// 规划
        /// </summary>
        /// <param name="project"></param>
        /// <param name="startJointPositions"></param>
        /// <param name="workpieceOriginPose"></param>
        /// <param name="optionNews"></param>
        /// <returns></returns>
        public async Task<Robim.Data.Process.Project> GenerateArmPlanDataAsync(Robim.Data.Process.Project project,
            RDP.OptionNews? optionNews,
            RDP.Pose? workpieceOriginPose,
            RDP.JointPositions? startJointPositions)
        {
            // 1. 根据 optionNews构造规划参数
            Robim.Robot.RobotSystem.PlanParam planParam = GeneratePlanParam(optionNews);
            // 2. 根据配置文件构造工件， 并得支持添加attachedCollisionObject
            project.Workpiece.OriginPose = workpieceOriginPose;

            // 3. 根据WorkPiece在环境中添加工件
            SetAttachedWorkPiece(project.Workpiece);

            //-42.16, -137, 134.56, 88.85, 55.92, -83.66, -4504.34
            var startJointState = new RDP.JointState();
            foreach (var position in startJointPositions!.Positions)
            {
                startJointState.Position.Add(position);
            }

            //await _resourceDomainService.SaveContentToFileAsync(Utility.ToJson(project), GlobalConst.PlanPrepareFileDirectory, $"plan_{_guidGenerator.Create()}_prepare.json", "PlanPrepare", false);

            var retProject = await PlanAndGetResultAsync(project, planParam, startJointState);

            return retProject;
        }


        /// <summary>
        /// 根据输入需求构建规划参数
        /// </summary>
        /// <param name="options"></param>
        /// <returns></returns>
        private Robim.Robot.RobotSystem.PlanParam GeneratePlanParam(Robim.Data.Process.OptionNews options)
        {
            // 可以直接根据options配置param了
            var planParam = new Robim.Robot.RobotSystem.PlanParam()
            {
                step = options.Step
            };

            // 使用初始关节进行过渡段的规划
            planParam.param = Robim.Robot.RobotSystem.GeneratePlanDataParam.Continuous;

            //planParam.CollisionAvoidanceDisable = !options.CollisionAvoidance;
            //planParam.CollisionDetectionDisable = !options.CollisionDetection;

            planParam.CollisionAvoidanceDisable = true;
            planParam.CollisionDetectionDisable = true;
            //象限
            planParam.Quadrants = options.Quadrant.Select(x => x).ToArray();
            //过渡段
            planParam.Continuous = true;
            //if (options.ZHeight != 0)
            //{
            //    planParam.UseRect = true;
            //    planParam.TcpRect = new double[3]
            //    {
            //        0, 0, options.ZHeight
            //    };
            //}
            if (options.RotationAxisZ.Step != 0)
            {
                planParam.Constraints = new Robim.Robot.RobotSystem.PlanParam.Constraint()
                {
                    Steps = options.RotationAxisZ.Step,
                    UpperBound = options.RotationAxisZ.Upper,
                    LowerBound = options.RotationAxisZ.Lower,
                };
            }


            // 设置安全距离
            if (options.SafeDistance != 0)
            {
                planParam.SafeDistance = options.SafeDistance;
            }

            planParam.UsePositioner = true;
            planParam.SeparateTransition = true;

            //中远外部轴参数
            planParam.ExParam = new Robim.Robot.RobotSystem.PlanParam.ExParams()
            {
                ExtSolNum = 200,
                FixDistance = 1.4,
                LowerBound = [0.5, -1000, -1000],
                UpperBound = [1.2, 1000, 1000],
                MoveMode = 0,
                Resolution = 0.1,
            };

            //planParam.UseStartExs = true;
            return planParam;
        }

        /// <summary>
        /// 将project中的规划数据全部拆开，并根据规划数据进行规划
        /// </summary>
        /// <param name="project"></param>
        /// <param name="planParam"></param>
        /// <param name="jointState"></param>
        /// 目前最后输出的project一直到规划失败前的路径段结果都会被保存
        /// <returns></returns>
        private async Task<Robim.Data.Process.Project> PlanAndGetResultAsync(Robim.Data.Process.Project project,
            Robim.Robot.RobotSystem.PlanParam planParam, RDP.JointState jointState)
        {
            var topProcess = project.Process;
            int startIndex = 0;
            //await _resourceDomainService.SaveContentToFileAsync(Utility.ToJson(topProcess), GlobalConst.PlanPrepareFileDirectory, $"plan_{_guidGenerator.Create()}_process_prepare.json", "PlanPrepare", false);
            GeneratePlanningList(topProcess, planParam, jointState, ref startIndex);
            //await _resourceDomainService.SaveContentToFileAsync(Utility.ToJson(topProcess), GlobalConst.PlanPrepareFileDirectory, $"plan_{_guidGenerator.Create()}_process_planed.json", "PlanPrepare", false);

            project.Process = topProcess; // 回复结果

            return project;
        }

        // 递归存储最小单元
        private void GeneratePlanningList(Robim.Data.Process.Process process, Robim.Robot.RobotSystem.PlanParam planParam, RDP.JointState jointState, ref int num)
        {
            if (process.ProcessCase == Robim.Data.Process.Process.ProcessOneofCase.ProcessSequence)
            {
                for (int i = 0; i < process.ProcessSequence.ProcessList.Count; i++)
                {
                    if (process.ProcessSequence.ProcessList[i].ProcessCase !=
                        Robim.Data.Process.Process.ProcessOneofCase.ProcessSequence)
                    {
                        // 配置CartParams
                        num += 1;
                        var newProcess = new Robim.Data.Process.Process();
                        newProcess.ProcessSequence = process.ProcessSequence;
                        var ret = _robotSystem.GetPlanResult1(newProcess, _arm.Id, planParam, jointState, num == 1);
                        if (ret.Item1 == false)
                        {
                            var errorInfo = $"循环第{i}次规划失败!{ret.Item2?.ProcessSequence?.ProcessList[i]?.ArmExecutePlan?.ArmPlanData}";
                            //_logger.LogError(errorInfo);
                            throw new Exception(errorInfo);
                        }
                        process.ProcessSequence.ProcessList.Clear();
                        process.ProcessSequence.ProcessList.AddRange(ret.Item2.ProcessSequence.ProcessList);
                        return;
                    }

                    Robim.Data.Process.Process childProcess = process.ProcessSequence.ProcessList[i];
                    GeneratePlanningList(childProcess, planParam, jointState, ref num);
                    process.ProcessSequence.ProcessList[i] = childProcess;
                }
            }

            return;
        }


        /// <summary>
        /// 设置场景
        /// </summary>
        /// <param name="urdf"></param>
        /// <returns></returns>
        public Task<int> SetScene(string urdf)
        {
            int ret = 0;
            try
            {
                if (_robotSystem == null)
                {
                    _robotSystem = Robim.Robot.RobotSystem.CreateFromUrdf(urdf, "urdf", null);

                    // 根据URDF的string 进行操作
                    if (_robotSystem == null || _robotSystem.Arms.Count == 0)
                    {
                        throw new Exception("Load urdf file failed.");
                        ret = 1; // urdf加载为 1，代表urdf加载失败
                    }
                }

                if (_robotSystem != null)
                {
                    _arm = _robotSystem.Arms[0]; // 最终的规划会使用该arm进行规划
                }
            }
            catch (Exception ex)
            {
                //_logger.LogException(ex);
                //throw new UserFriendlyException("场景设置失败!");
            }

            return Task.FromResult(ret);
        }

        /// <summary>
        /// 根据project中workpiece在robotSystem中setAttachedCollisionObject
        /// </summary>
        /// <param name="workpiece"></param>
        /// <returns></returns>
        private void SetAttachedWorkPiece(Robim.Data.Process.Workpiece workpiece)
        {
            // 第一步解析成workpiece
            //var m = Mesh.Parser.ParseFrom(workpiece.WorkBlank.ShapeData.Value.ToByteArray());

            var m =  workpiece.WorkBlank.ShapeData.Unpack<Robim.Data.Geometry.Mesh>();
            var attachedWorkpiece = new Robim.Robot.Workpiece(m, workpiece.Name, 0);
            attachedWorkpiece.Pose = workpiece.OriginPose;
            attachedWorkpiece.isAttached = true;
            _robotSystem?.ClearAllWorkPiece(); // 更新内部全部的工件
            _robotSystem?.SetWorkPiece(attachedWorkpiece);
        }

        /// <summary>
        /// 设置工具头
        /// </summary>
        /// <param name="tool"></param>
        /// <returns></returns>
        public Task<int> SetTool(Robim.Data.Process.Tool tool)
        {
            int code = 0;

            Robot.Tool newTool = new Robot.Tool(tool.CollisionMesh, Guid.NewGuid().ToString());

            _tools.Add(_tools.Count + 1, newTool);
            _arm.Tool = newTool;
            _arm.Tool.TCP = tool.TcpShift;

            if (newTool == null)
            {
                code = 2; // 工具头加载失败赋值 2
            }

            return Task.FromResult(code);
        }

        #endregion  // 规划
    }
}
