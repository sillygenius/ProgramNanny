using Robim.Data;
using Robim.Data.Math;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Data.Service;
using Robim.Device;
using Robim.Device.Core.Robot.ArmScript.Act.Fanuc;
using Robim.Device.Robot;
using Robim.Device.Robot.ArmScript.Act.Fanuc;
using Robim.Execution.Workflow;
using RP.Log;
using System.Globalization;
using System.Text.Json;
using static Robim.Device.Robot.Robot;
using RDC = Robim.Data.Common;
using RDP = Robim.Data.Process;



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
        FeedToRollBed = 100,          // 1上料至辊道
        //GripperFeed = 2,            // 2夹持进料
        ProfileLenMeasure = 1,         // 型材长度测量
        ProfileLenOffset = 2,         // 型材长度偏移
        ProcessGeneration = 3,          // 工艺生成
        UpPressureRoller = 4,           // 抬起压辊
        PushToCuttingPosition = 5,  // 3推料
        DownPressureRoller = 6,     // 4压辊下压并测量
        PressureRollerCompensation = 7, // 压辊补偿
        CustomCompensation = 8,     // 自定义补偿
        MeasureLaserPoint = 9,      // 5点激光测量
        LaserPointCompensation = 10,    // 点激光补偿
        ApproachArm = 11,            // 6机械臂靠近
        Cut = 12,                    // 7起弧切割
        FullMacroCut = 13,               // 整个宏切割
        UnloadPart = 14,             // 8出料
        ShiftCutting = 15,           // 9移位切割
        CancelAction = 16,          // 10取消
        RedoAction = 17,            // 11重新执行
        MoveToHomePosition = 18,    // 12回Home点 
        UnloadProfile = 19,         // 型材下料 
        PushMeasurement = 20,           //推料测量
        NextPointArc = 21,         // 跳点起弧修正
        WriteUnloardPartToPlc = 22, // 写零件下料信息到PLC
        WriteUnloadProfileToPlc = 23,   // 写型材余料信息到PLC
        MoveToStartPoint = 24,      // 从当前位置移动到该宏路径的起始点
        MoveToEndPoint = 25,      // 从当前位置移动到该宏路径的结束
        CartMoveToHomePosition = 26,
        PartLengthCompensation = 27, //零件长度补偿
        ApplyCompensationParam = 28, // 根据配置参数进行补偿
        SetCuttingTorchParam = 29,  // 设置切割电源工艺参数
        CarSearchMaterial = 30,     // 小车寻料
        CheckOffcut = 31,           // 废料检测
    };


    public class MacroContext : ActivityContext<Robim.Data.Process.Cutting.Macro>
    {
        public MacroContext(Macro data) : base(data)
        {
        }

        public MacroContext(MacroContext macroContext) : base(macroContext)
        {
            Executor = macroContext.Executor;
            ICuttingService = macroContext.ICuttingService;
            IPointLaserAdjustment = macroContext.IPointLaserAdjustment;
        }


        public ProfileCuttingExecutor Executor { get; set; }

        public Robim.Process.Cutting.ICuttingService ICuttingService { get; set; }
        public Robim.Process.Cutting.IPointLaserAdjustment IPointLaserAdjustment { get; set; }

        //public Nest Nest { get; set; }
        //public Part Part { get; set; }

        public override ActivityContext Clone()
        {
            return new MacroContext(this);
        }

        public MacroContext Clone(Macro data)
        {
            MacroContext c = (MacroContext)Clone();
            c.Data = data;
            return c;
        }
    }


    public class MacroWorkflow : ProfileCuttingWorkflowBase<MacroContext, Actions, MacroContext>
    {
        //跳过
        public const string TAG_SKIP_MACRO = "skip_macro";
        //脱手联动
        public const string TAG_UNCLAMPED_COORD = "unclamped_coord";
        // 是否已经检测过废料长度
        public const string TAG_OFFCUT_CHECKED = "offcut_checked";
        // 废料长度检测结果失败，用于切割失败后判断这个标志表示出错原因是废料长度过长
        public const string TAG_OFFCUT_CHECKED_FAILD = "offcut_checked_faild";


        /// <summary>
        /// 脱手宏推料阈值
        /// </summary>
        //public static readonly double RELEASE_HAND_PUSH_VAL = 200;
        //public virtual double RELEASE_HAND_PUSH_VAL => 200;

        /// <summary>
        /// 出料水平阈值
        /// </summary>
        //public static double[] OUT_ROLLER_HORIZONTAL_DIS_ARR = new double[] { 1014.808 - 80, 1014.808 };
        //public virtual double[] OUT_ROLLER_HORIZONTAL_DIS_ARR => new double[] { 1014.808 - 80, 1014.808 };

        /// <summary>
        /// 出料垂直阈值 
        /// </summary>
        //public static double[] OUT_ROLLER_VERTICAL_DIS_ARR = new double[] { 1150.311 - 80, 1150.311 };
        //public virtual double[] OUT_ROLLER_VERTICAL_DIS_ARR => new double[] { 1150.311 - 80, 1150.311 };

        /// <summary>
        /// 板链同步阈值
        /// </summary>
        //public static double PLANT_CHAIN_HORIZONTAL_DIS = 1150.311;

        /// <summary>
        /// 脱手宏型材剩余长度阈值
        /// </summary>
        //public static double RELEASE_HAND_PROFILE_REST_LEN = 500;

        /// <summary>
        /// 零件出料长度阈值
        /// </summary>
        //public static double TRANSLATE_PART_LEN = 500;

        /// <summary>
        /// 是否是缺口宏
        /// </summary>
        public static HashSet<string> HOLE_MACRO = new HashSet<string> { "KD", "KE", "KO", "KR", "KU", "KUF", "R" };

        /// <summary>
        /// 当robot执行出错的时候，上位机是否报告给plc上位机执行出错。
        /// 目前是新能要求：不要报告
        /// 中远B的要求是：要报告
        /// </summary>
        public virtual bool EnableReportErrorToPlcWhenRobotFails { get; set; } = false;

        public Robim.Data.Process.Cutting.WorkflowConfig Config { get; protected set; }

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
                this.LogDebug($"New {Macro.Position} Macro[{PartWorkflow.CurMacroIndex}](id={Macro?.Id},OriginDistanc={Macro?.OriginDistance}) data has been set.");
                if (value?.PlannedProcess == null)
                {
                    this.LogError($"PlannedProcess为空，等下不能加工哦！！");
                }
                CuttingProcess = null;
                MacroChanged?.Invoke(this, EventArgs.Empty);
                //Reset();
                DumpDebugMessage();
            }
        }

        public void DumpDebugMessage()
        {
            if (Macro == null)
                return;
            var position = Macro.Position;  // "LEFT"
            var serial_number = Macro.SerialNumber; // "121"
            var origin_distance = Macro.OriginDistance; // 3002
            var process = Macro.Process;
            var planned_process = Macro.PlannedProcess;
            double? min_x = null;
            double? max_x = null;
            process!.ForEach<ProcArmMoveLine>( (ProcArmMoveLine x) =>
            {
                foreach (var p in x.WaypointList)
                {
                    if (min_x == null || min_x > p.Pose.Position.X)
                        min_x = p.Pose.Position.X;
                    if (max_x == null || max_x < p.Pose.Position.X)
                        max_x = p.Pose.Position.X;
                }
                return true;
            });

            double? push_min = null;
            double? push_max = null;
            process!.ForEach<ProcArmExecutePlan>((ProcArmExecutePlan x) =>
            {
                foreach (var p in x.ArmExecutionData)
                {
                    if(p.Type == ArmExecutionData.Types.Type.Line)
                    {

                    }
                }
                return true;
            });


            log.Debug($"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]工艺X[{min_x:F2},{max_x:F2}]");
        }

        public Macro? PreMacro
        {
            get
            {
                return PartWorkflow?.PreMacro;
            }
        }

        public Macro? NextMacro
        {
            get
            {
                if (PartWorkflow == null)
                    return null;
                if (MacroIndex + 1 < PartWorkflow.MacroCount)
                    return PartWorkflow?.NextMacro;

                if (PartIndex + 1 < NestWorkflow.Nest?.Parts.Count)
                {
                    Part nextPart = NestWorkflow.Nest.Parts[PartIndex + 1];
                    return nextPart.GetMacro(0);
                }

                return null;
            }
        }


        /// <summary>
        /// 用于执行的Process
        /// </summary>
        public RDP.Process WorkProcess
        {
            get
            {
                return GetWorkProcess(this.Macro);
            }
            set
            {
                if (Macro != null)
                    Macro.AdjustedProcess = value;
            }
        }

        public static RDP.Process GetWorkProcess(Macro macro)
        {
            if (null == macro)
            {
                return null;
            }
            if (macro.PlannedProcess == null)
                return null;
            macro.AdjustedProcess ??= macro.PlannedProcess.Clone();
            return macro.AdjustedProcess;
        }


        public PartWorkflow PartWorkflow { get; protected set; }

        public NestWorkflow NestWorkflow
        {
            get
            {
                return PartWorkflow.NestWorkflow;
            }
        }

        /// <summary>
        /// 当前型材
        /// </summary>
        public Nest? Nest
        {
            get
            {
                return NestWorkflow?.Nest;
            }
        }

        /// <summary>
        /// 当前零件索引
        /// </summary>
        public int PartIndex => NestWorkflow.CurPartIndex;

        /// <summary>
        /// 当前宏索引
        /// </summary>
        public int MacroIndex => PartWorkflow.CurMacroIndex;

        /// <summary>
        /// 当前零件
        /// </summary>
        public Part? Part => NestWorkflow?.CurPart;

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


        }

        public override void Initialize()
        {
            //AddChildActivity()
            AddChildActivity(Actions.ProfileLenMeasure, ProfileLenMeasure, false);  // 切割工位状态字节为=0,型材归零位，的时候触发，不放到宏切割流程
            AddChildActivity(Actions.ProfileLenOffset, ProfileLenOffset, true, false);
            //AddChildActivity(Actions.UpPressureRoller, UpPressureRoller);
            AddChildActivity(Actions.PartLengthCompensation, PartLengthCompensation, true, false);//零件长度补偿
            AddChildActivity(Actions.PushToCuttingPosition, PushToCuttingPosition);
            //AddChildActivity(Actions.DownPressureRoller, DownPressureRoller);
            AddChildActivity(Actions.PressureRollerCompensation, PressureRollerCompensation, true);
            AddChildActivity(Actions.CustomCompensation, CustomCompensation, true);
            // enable=fasle代表不会在流程中执行，只能手动执行
            AddChildActivity(Actions.MeasureLaserPoint, MeasureLaserPoint, false);
            AddChildActivity(Actions.ApplyCompensationParam, ApplyCompensationParam, true);
            AddChildActivity(Actions.ApproachArm, ApproachArm);
            AddChildActivity(Actions.Cut, Cut);
            AddChildActivity(Actions.FullMacroCut, FullMacroCut, false);
            AddChildActivity(Actions.UnloadPart, UnloadPart, false);    // 零件下料放在零件里执行
            AddChildActivity(Actions.UnloadProfile, UnloadProfile, false);  // 型材下料放到型材Nest执行流程里
            AddChildActivity(Actions.MoveToHomePosition, GoArmHome, false);
            AddChildActivity(Actions.MoveToStartPoint, MoveToStartPoint, false);
            AddChildActivity(Actions.NextPointArc, NextPointArc, false);
            AddChildActivity(Actions.ShiftCutting, ShiftCutting, false);

            AddChildActivity(Actions.WriteUnloardPartToPlc, WriteUnloadPartToPlc, false);
            AddChildActivity(Actions.WriteUnloadProfileToPlc, WriteUnloadProfileToPlc, false);

            AddChildActivity(Actions.MoveToEndPoint, MoveToEndPoint, false);
            AddChildActivity(Actions.CheckOffcut, CheckOffcut, false);
        }

        #region Actions
        protected override async Task<ActivityResult> OnBeforeExecuteChild(ChildActivity<Actions, MacroContext> childActivity)
        {
            this.LogDebug($"OnBeforeExecuteChild({childActivity.ActionType})");
            var robot = NestWorkflow.Executor.CutRobot;
            var bret = await robot.ResetScriptFlag(CancellationToken);
            return await base.OnBeforeExecuteChild(childActivity);
        }

        protected override async Task<ActivityResult> OnAfterExecuteChild(Workflow.ChildActivity<Actions, MacroContext> childActivity)
        {
            //System.Diagnostics.StackTrace stackTrace = new(true); // 传入true获取文件名、行号等信息
            //log.Debug($"MacroWorkflow.OnAfterExecuteChild({childActivity.ActionType}).\n {stackTrace.ToSt
            log.Debug($"MacroWorkflow.OnAfterExecuteChild({childActivity.ActionType}).");
            if (null != Macro)
            {
                Macro.Tags.AddTag(childActivity.ActionType.ToString());
            }

            if (Actions.UnloadPart == CurrentActivity.ActionType)
            {
                this.LogDebug($"OnAfterExecuteChild({childActivity.ActionType}).零件下料不等待结束，节拍优化继续推料。");
                return await base.OnAfterExecuteChild(childActivity);
            }

            if (Actions.NextPointArc == CurrentActivity.ActionType)
            {
                this.LogDebug($"OnAfterExecuteChild({childActivity.ActionType})无需等待机械臂结束。");
                return await base.OnAfterExecuteChild(childActivity);
            }

            this.LogDebug($"OnAfterExecuteChild({childActivity.ActionType}).等待机器人执行结束....");
            var robot = NestWorkflow.Executor.CutRobot;
            var wret = await robot.WaitForScriptFinish(CancellationToken);
            this.LogDebug($"OnAfterExecuteChild({childActivity.ActionType}).等待机器人执行结束返回:{wret}");
            if (WaitResult.Ok != wret)
            {
                if ((!EnableReportErrorToPlcWhenRobotFails) && WaitResult.Error == wret)
                {
                    string warnStr = $"OnAfterExecuteChild({childActivity.ActionType}).等待机器人执行失败{wret}，停止整个流程将停止，但是不会发送报错信息给plc。";
                    this.LogWarn(warnStr);
                    ActivityResult ar = new(ActivityState.Failed, warnStr);
                    ar.Tags.AddTag("robot_error");
                    return ar;
                }
                else
                {
                    return ActivityResult.Failed;
                }
                //await NestWorkflow.StopAsync();
            }
            else
            {
                // 在型材长度测量完，统一把所有宏执行偏移的动作
                if (Actions.ProfileLenMeasure == CurrentActivity.ActionType)
                {
                    log.Info($"型材[{Nest?.SerialNumber}]长度测量完。先把补偿数据全部复位。");
                    NestWorkflow.Reset(Nest);
                    ProfileLenOffset(Nest);
                    //标记自动跳过的宏
                    MarkUnclampedCoordMacro(Nest);
                    //计算实际零件长度, 考虑跳过的端宏
                    UpdatePartLength(Nest);

                    // 如果是中远B的项目，则在型材长度测量完后写入余料信息到PLC
                    if (NestWorkflow is Robim.Execution.ProfileCutting.ZhongYuan_b.NestWorkflow zybNestWorkflow)
                    {
                        log.Info($"长度测量完写入余料信息到PLC。");
                        ActivityResult? aret = await zybNestWorkflow?.UnloadWorkflow?.WriteUnloadProfileToPlc(Nest);
                        if (aret == null || !aret.IsCompleted)
                        {
                            log.Warn($"写入余料信息到PLC失败。");
                            return aret ?? ActivityResult.Failed;
                        }
                    }
                }
            }
            
            // 切割完成后进行废料检测
            if (Actions.Cut == CurrentActivity.ActionType)
            {
                return await CheckOffcut(Context as MacroContext);
            }


            return await base.OnAfterExecuteChild(childActivity);
        }

        protected void Sleep()
        {
            Thread.Sleep(10 * 1);
        }

        /// <summary>
        /// 型材长度测量
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> ProfileLenMeasure(MacroContext activityContext)
        {
            // 触发型材开始加工事件
            NestWorkflow.State = ActivityState.InProgress;
            NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.Started);

            //零件索引
            int partIdx = CalcPartIndex(NestWorkflow.Nest, activityContext.Data);
            //型材理论剩余长度
            float profileRestLen = NestWorkflow.Nest.Profile.RawLength - NestWorkflow.Nest.Profile.UsedLength;
            //宏的索引
            int macroIdx = 0;
            Part part = NestWorkflow.Nest.Parts[partIdx];
            List<Macro> partMacros = CollectPartMacros(part);
            for (; macroIdx < partMacros.Count; macroIdx++)
            {
                if (partMacros[macroIdx].Id == activityContext.Data.Id)
                {
                    break;
                }
            }
            if (partIdx != 0 || macroIdx != 0)
            {
                this.LogDebug($"只有型材第一个宏才进行型材测量动作，这是第[{partIdx + 1}]个零件第[{macroIdx + 1}]个宏，不执行。");
                return ActivityResult.Completed;
            }

            this.LogInfo("Start ProfileLenMeasure.------------------------------------------");
            Robim.Data.Process.Process compareScriptProcess = new Data.Process.Process();
            compareScriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            compareScriptProcess.ProcessSequence.Name = "RP_COMPARE_E";
            compareScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process()
            {
                ExecuteSrc = new RDP.ProcExecuteSrc()
                {
                    Src = new RDP.SrcFile()
                    {
                        Name = compareScriptProcess.ProcessSequence.Name,
                        Content = new ProfileLenCompareScript()
                        {
                            ProgName = compareScriptProcess.ProcessSequence.Name,
                            ProfileLen = NestWorkflow.Nest.Profile.RawLength,
                            ProfileRestLen = NestWorkflow.Nest.Profile.RawLength - NestWorkflow.Nest.Profile.UsedLength
                        }.Print().ToString()
                    }
                }
            });
            log.Info($"程序名称:{compareScriptProcess.ProcessSequence.Name},型材理论长度:{NestWorkflow.Nest.Profile.RawLength:F3},余料理论长度:{(NestWorkflow.Nest.Profile.RawLength - NestWorkflow.Nest.Profile.UsedLength):F3}");

            Robim.Data.Process.ActionResult actionResult = await Task.FromResult(activityContext.Executor.DoProcess(compareScriptProcess, "", CancellationToken));
            if (actionResult.Ret != RDP.ErrorCode.Ok)
            {
                this.LogInfo($"ProfileLenMeasure,执行后处理失败:{actionResult}.");

                return ActivityResult.Failed;
            }

            #region 对比结果

            //等待型材测量后处理执行完成
            NestWorkflow.Executor.CutRobot.WaitForScriptFinish(CancellationToken);


            //读取测量结果
            string? compareVal = NestWorkflow.Executor.CutRobot.ReadVar("R[45]", Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            if (compareVal.IsNullOrEmpty())
            {
                this.LogInfo($"ProfileLenMeasure：读取型材长度校验结果失败.零件[{partIdx}]型材剩余长度 ={profileRestLen:F2},读取测量结果R[45]={compareVal}");
                return ActivityResult.Failed;
            }
            this.LogInfo($"ProfileLenMeasure 型材长度校验结果:{compareVal}");
            if (compareVal.Equals("2"))
            {
                return ActivityResult.Failed;
            }
            string? realProfileLenStr = NestWorkflow.Executor.CutRobot.ReadVar("R[94]", Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            if (realProfileLenStr.IsNullOrEmpty())
            {
                this.LogInfo($"ProfileLenMeasure：读取型材实测长度失败");
                return ActivityResult.Failed;
            }
            float realProfileLen = float.Parse(realProfileLenStr);
            float realProfileRestLen = realProfileLen - NestWorkflow.Nest.Profile.UsedLength;
            this.LogInfo($"ProfileLenMeasure,理论长度:{NestWorkflow.Nest.Profile.RawLength},实际长度:{realProfileLenStr},理论剩余长度：{profileRestLen:F3},实际余料长度:{realProfileRestLen:F3}");
            NestWorkflow.Executor.CutRobot.RpRobotInterface.WriteVar("R[142]", $"{realProfileRestLen:F3}", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_FLOAT);
            log.Info($"写入余料长度R[142]={realProfileRestLen:F3}");

            //校验
            float offsetLen = NestWorkflow.Nest.Profile.RawLength - realProfileLen;
            //实际长度短 && 余料长度不够用
            if (offsetLen > 0 && offsetLen >= profileRestLen)
            {
                this.LogInfo($"ProfileLenMeasure，余料长度不足，偏移值：{offsetLen} >= 型材理论剩余长度：{profileRestLen}");
                return ActivityResult.Failed;
            }

            #endregion 对比结果

            //记录型材实际长度
            NestWorkflow.Nest.Profile.ActualLength = realProfileLen;

            this.LogInfo("End ProfileLenMeasure.------------------------------------------");
            return ActivityResult.Completed;
        }

        protected static List<Macro> CollectPartMacros(Part part)
        {
            List<Macro> partMacros = new List<Macro>();
            partMacros.Add(part.RightMacro);
            if (part.MidMacros != null)
            {
                partMacros.AddRange(part.MidMacros.OrderByDescending(p => p.OriginDistance));
            }
            partMacros.Add(part.LeftMacro);
            return partMacros;
        }

        /// <summary>
        /// 标记脱手联动宏
        /// </summary>
        /// <param name="nest"></param>
        public void MarkUnclampedCoordMacro(Nest nest)
        {
            foreach (var part in nest.Parts)
            {
                MarkUnclampedCoordMacro(part.RightMacro);
                if (part.MidMacros != null && part.MidMacros.Count > 0)
                {
                    foreach (var midMacro in part.MidMacros)
                    {
                        MarkUnclampedCoordMacro(midMacro);
                    }
                }
                MarkUnclampedCoordMacro(part.LeftMacro);
            }
        }

        public void MarkUnclampedCoordMacro(Macro macro)
        {
            bool unclamped = IsUnclamped(macro);
            if (unclamped)
            {
                bool? coord = IsCoordCut(macro, 0, null);
                if (coord != null && coord == true)
                {
                    if (!macro.Tags.Contains(TAG_UNCLAMPED_COORD))
                    {
                        //标记为脱手联动
                        macro.Tags.Add(TAG_UNCLAMPED_COORD);
                    }
                    if (!macro.Tags.Contains(TAG_SKIP_MACRO))
                    {
                        //自动标记为跳过
                        macro.Tags.Add(TAG_SKIP_MACRO);
                    }
                    log.Info($"联动脱手宏，宏编号:{macro.SerialNumber}, 宏id:{macro.Id}");
                }
            }
        }

        /// <summary>
        /// 偏移所有宏的推料值
        /// </summary>
        /// <param name="nest"></param>
        public static void ProfileLenOffset(Nest nest)
        {
            log.Info($"开始执行偏移所有宏的推料值。");
            float offsetLen = nest.Profile.RawLength - nest.Profile.ActualLength;
            foreach (var part in nest.Parts)
            {
                OffsetPushAxis(GetWorkProcess(part.RightMacro), offsetLen);
                if (part.MidMacros != null && part.MidMacros.Count > 0)
                {
                    foreach (var midMacro in part.MidMacros)
                    {
                        OffsetPushAxis(GetWorkProcess(midMacro), offsetLen);
                    }
                }
                OffsetPushAxis(GetWorkProcess(part.LeftMacro), offsetLen);
            }
            log.Info($"完成执行偏移所有宏的推料值。");
        }

        /// <summary>
        /// 型材长度对比
        /// </summary>
        /// <param name="context"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> ProfileLenOffset(MacroContext context)
        {
            this.LogInfo("Start ProfileLenOffset.");
            // 如果是第一个宏则触发一条开始零件切割的消息
            if (PartWorkflow.IsFirstMacro)
            {
                // 如果型材NestWorkflow没开始，则设置型材加工状态为进行中
                if (NestWorkflow.State != ActivityState.InProgress || NestWorkflow.State != ActivityState.Paused)
                {
                    NestWorkflow.State = ActivityState.InProgress;
                    NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.Started);
                }
                // 如果零件PartWorkflow没开始，则设置零件加工状态为进行中
                if (PartWorkflow.State != ActivityState.InProgress || PartWorkflow.State != ActivityState.Paused)
                {
                    PartWorkflow.State = ActivityState.InProgress;
                    NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ActivityEvent.Started);
                }
                NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ProductionLineEvent.StartCutting);
                NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ActivityEvent.Started);
            }

            //零件索引
            int partIdx = CalcPartIndex(NestWorkflow.Nest, context.Data);
            //型材理论剩余长度
            float profileRestLen = NestWorkflow.Nest.Profile.RawLength - NestWorkflow.Nest.Profile.UsedLength;
            //读取测量结果
            string? compareVal = NestWorkflow.Executor.CutRobot.ReadVar("R[45]", Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            if (compareVal.IsNullOrEmpty())
            {
                this.LogInfo($"ProfileLenOffset：读取型材长度校验结果失败.零件[{partIdx}]型材剩余长度 ={profileRestLen:F2},读取测量结果R[45]={compareVal}");
                return ActivityResult.Failed;
            }
            this.LogInfo($"ProfileLenOffset 型材长度校验结果:{compareVal}");
            if (compareVal.Equals("2"))
            {
                return ActivityResult.Failed;
            }
            string? realProfileLenStr = NestWorkflow.Executor.CutRobot.ReadVar("R[94]", Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            //realProfileLenStr = NestWorkflow.Nest.Profile.RawLength.ToString();
            if (realProfileLenStr.IsNullOrEmpty())
            {
                this.LogInfo($"ProfileLenOffset：读取型材实测长度失败");
                return ActivityResult.Failed;
            }
            float realProfileLen = float.Parse(realProfileLenStr);
            float realProfileRestLen = realProfileLen - NestWorkflow.Nest.Profile.UsedLength;
            //this.LogInfo($"ProfileLenMeasure,理论长度:{NestWorkflow.Nest.Profile.RawLength},实际长度:{realProfileLenStr},理论剩余长度：{profileRestLen},实际余料长度:{realProfileRestLen:F3}");
            //校验
            float offsetLen = NestWorkflow.Nest.Profile.RawLength - realProfileLen;
            //实际长度短 && 余料长度不够用
            //if (offsetLen > 0 && offsetLen >= profileRestLen)
            //{
            //    this.LogInfo($"ProfileLenOffset，余料长度不足，偏移值：{offsetLen} >= 型材剩余长度：{profileRestLen}");
            //    return ActivityResult.Failed;
            //}
            //偏移
            this.LogInfo($"ProfileLenOffset,理论长度:{NestWorkflow.Nest.Profile.RawLength},实际长度:{realProfileLenStr},理论剩余长度:{profileRestLen:F3},实际余料长度:{realProfileRestLen:F3},offsetLen:{offsetLen:F3}");
            DumpMsg(GetWorkProcess(context.Data), "ProfileLenOffset_in.json", true);
            float pushAxisVal = ExtractMacroPreparePushVal(GetWorkProcess(context.Data), 0);
            OffsetPushAxis(GetWorkProcess(context.Data), offsetLen);
            float pushAxisVal2 = ExtractMacroPreparePushVal(GetWorkProcess(context.Data), 0);
            this.LogInfo($"End ProfileLenOffset.旧推料值:{pushAxisVal},新推料值:{pushAxisVal2}");
            //记录型材实际长度
            NestWorkflow.Nest.Profile.ActualLength = realProfileLen;
            DumpMsg(GetWorkProcess(context.Data), "ProfileLenOffset_out.json", true);
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 偏移推料轴值
        /// </summary>
        /// <param name="plannedProcess"></param>
        /// <param name="offsetLen"></param>
        /// <exception cref="NotImplementedException"></exception>
        private static void OffsetPushAxis(RDP.Process plannedProcess, float offset)
        {
            if (plannedProcess == null)
            {
                log.Warn($"plannedProcess为空，无法OffsetPushAxis");
                return;
            }


            if (plannedProcess.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence)
            {
                foreach (var subProcess in plannedProcess.ProcessSequence.ProcessList)
                {
                    OffsetPushAxis(subProcess, offset);
                }
            }
            else if (plannedProcess.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
            {
                foreach (var armExecutionData in plannedProcess.ArmExecutePlan.ArmExecutionData)
                {
                    foreach (var targetPoint in armExecutionData.TargetPoint)
                    {
                        targetPoint.ExternalAxis[0] = targetPoint.ExternalAxis[0] + offset;
                    }
                }
            }
        }

        /// <summary>
        /// 判断当前宏是否为脱手宏
        /// 新能：推料值，寄存器地址：R113
        /// 中远B：宏相对小车的实际距离(余料长度), 寄存器地址：R119
        /// </summary>
        /// <returns></returns>
        public virtual bool IsUnclamped()
        {
            ////当前推料轴值
            //float pushAxisVal = ExtractMacroMaxPushVal(GetWorkProcess(Macro), 0);
            ////是否是脱手宏
            //var rightUnclamped = pushAxisVal >= RELEASE_HAND_PUSH_VAL;
            //if (rightUnclamped)
            //{
            //    DumpMsg(GetWorkProcess(Macro), "IsUnclamped_out.json", true);
            //}
            //return rightUnclamped;
            return IsUnclamped(Macro);
        }

        public virtual bool IsUnclamped(Macro? macro)
        {
            if (null == macro)
            {
                return false;
            }
            //当前推料轴值
            float pushAxisVal = ExtractMacroMaxPushVal(GetWorkProcess(macro), 0);
            //是否是脱手宏
            var rightUnclamped = pushAxisVal >= NestWorkflow.LocalConfig.ReleaseHandPushVal;
            if (rightUnclamped)
            {
                DumpMsg(GetWorkProcess(Macro), "IsUnclamped_out.json", true);
            }
            return rightUnclamped;
        }

        /// <summary>
        /// 抬压辊
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        //protected virtual async Task<ActivityResult> UpPressureRoller(MacroContext activityContext)
        //{
        //    Macro macro = activityContext.Data;
        //    this.LogInfo($"Start UpPressureRoller.MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
        //    //当前零件索引
        //    int curpartIdx = CalcPartIndex(NestWorkflow.Nest, activityContext.Data);
        //    //上一次零件索引
        //    int prepartIdx = curpartIdx - 1;
        //    //上一次零件长度
        //    float prepartlen = 0;
        //    if (prepartIdx < 0)
        //    {
        //        prepartlen = 0;
        //    }
        //    else
        //    {
        //        prepartlen = NestWorkflow.Nest.Parts[prepartIdx].Length;
        //    }
        //    // 余料长度
        //    float offcuts = NestWorkflow.Nest.Profile.RawLength - NestWorkflow.Nest.Profile.UsedLength;
        //    // 是否脱手宏
        //    bool rightUnclamped = (NestWorkflow.IsLastMacro && (offcuts < 500));
        //    // 型材序号	1：第一个宏；2：不是第一个宏；3：最后一个宏
        //    int macroPosition = NestWorkflow.IsFirstMacro ? 1 : NestWorkflow.IsLastMacro ? 3 : 2;
        //    // 零件序号	1：左端宏；2：中间宏；3：右端宏
        //    // 机械臂理解的左端宏和套料是反的！！！！！！！！！！！
        //    int macroType = Macro.Position == Macro.Types.Position.Left ? 3 : Macro.Position == Macro.Types.Position.Mid ? 2 : 1;
        //    // 型材界面高度
        //    float profileHeight = (float)NestWorkflow.Nest.Profile.IdealHeight;
        //    // 型材界面宽度
        //    float profileWidth = (float)NestWorkflow.Nest.Profile.IdealWidth;
        //    //上一次的推料值
        //    float prePushVal = 0;
        //    //上一个宏是否是缺口
        //    int preHole = 0;
        //    //当前推料轴值
        //    float pushAxisVal = ExtractMacroPreparePushVal(GetWorkProcess(Macro), 0);
        //    //上一个宏
        //    Macro preMacro = PartWorkflow.GetMacro(PartWorkflow.CurMacroIndex - 1);
        //    if (preMacro == null && NestWorkflow.CurPartIndex > 0)
        //    {
        //        Part prePart = NestWorkflow.Nest.Parts[NestWorkflow.CurPartIndex - 1];
        //        preMacro = prePart.LeftMacro;
        //    }
        //    List<Macro> profileMacros = new List<Macro>();
        //    for (int partIdx = 0; partIdx < NestWorkflow.Nest.Parts.Count; partIdx++)
        //    {
        //        Part part = NestWorkflow.Nest.Parts[partIdx];
        //        profileMacros.AddRange(CollectPartMacros(part));
        //    }
        //    for (int i = 0; i < profileMacros.Count; i++)
        //    {
        //        Macro curtMacro = profileMacros[i];
        //        if (curtMacro.Id.Equals(activityContext.Data.Id))
        //        {
        //            break;
        //        }
        //        preMacro = curtMacro;
        //    }
        //    if (preMacro == null)
        //    {
        //        prePushVal = pushAxisVal;
        //    }
        //    else
        //    {
        //        prePushVal = ExtractMacroPreparePushVal(GetWorkProcess(preMacro), 0);
        //        if (preMacro.Position == Macro.Types.Position.Mid)
        //        {
        //            preHole = HOLE_MACRO.Contains(preMacro.SerialNumber) ? 2 : 1;
        //        }
        //    }
        //    //是否是脱手宏
        //    rightUnclamped = IsUnclamped();
        //    //第几个脱手宏
        //    int releaseHandNum = CalcReleaseHandMacroNo(profileMacros, activityContext.Data, 0);
        //    this.LogInfo($"Start UpPressureRoller.PrePushVal:{prePushVal}，是否是脱手宏={rightUnclamped}，第{releaseHandNum}个脱手宏");
        //    //小车是否超进料压辊
        //    bool? carOverInVerticalRoller = CarOverInVerticalRoller(macro);
        //    var ret = await PressureRollerAutoOp("RP_Up_Roller", activityContext, rightUnclamped, macroPosition, macroType, profileHeight, profileWidth,
        //        prePushVal, releaseHandNum, prepartlen, preHole, carOverInVerticalRoller);

        //    this.LogInfo("End UpPressureRoller.");
        //    return ret;
        //}

        /// <summary>
        /// 生成推料前压辊控制后处理
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected RDP.Process CreatePrePushRollerControlScript(MacroContext activityContext)
        {
            Macro macro = activityContext.Data;
            this.LogInfo($"Start 生成推料前压辊控制处理.MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            //当前零件索引
            int curpartIdx = CalcPartIndex(NestWorkflow.Nest, activityContext.Data);
            //上一次零件索引
            int prepartIdx = curpartIdx - 1;
            //上一次零件长度
            float prepartlen = 0;
            if (prepartIdx < 0)
            {
                prepartlen = 0;
            }
            else
            {
                prepartlen = NestWorkflow.Nest.Parts[prepartIdx].Length;
            }
            //当前零件长度
            float partLen = NestWorkflow.Nest.Parts[curpartIdx].Length;
            // 余料长度
            float offcuts = NestWorkflow.Nest.Profile.RawLength - NestWorkflow.Nest.Profile.UsedLength;
            // 是否脱手宏
            bool rightUnclamped = (NestWorkflow.IsLastMacro && (offcuts < 500));
            // 型材序号	1：第一个宏；2：不是第一个宏；3：最后一个宏
            int macroPosition = NestWorkflow.IsFirstMacro ? 1 : NestWorkflow.IsLastMacro ? 3 : 2;
            // 零件序号	1：左端宏；2：中间宏；3：右端宏
            // 机械臂理解的左端宏和套料是反的！！！！！！！！！！！
            int macroType = Macro.Position == Macro.Types.Position.Left ? 3 : Macro.Position == Macro.Types.Position.Mid ? 2 : 1;
            // 型材界面高度
            float profileHeight = (float)NestWorkflow.Nest.Profile.IdealHeight;
            // 型材界面宽度
            float profileWidth = (float)NestWorkflow.Nest.Profile.IdealWidth;
            //上一次的推料值
            float prePushVal = 0;
            //上一个宏是否是缺口
            int preHole = 0;
            //当前推料轴值
            float pushAxisVal = ExtractMacroPreparePushVal(GetWorkProcess(Macro), 0);
            //上一个宏
            Macro preMacro = PartWorkflow.GetMacro(PartWorkflow.CurMacroIndex - 1);
            if (preMacro == null && NestWorkflow.CurPartIndex > 0)
            {
                Part prePart = NestWorkflow.Nest.Parts[NestWorkflow.CurPartIndex - 1];
                preMacro = prePart.LeftMacro;
            }
            List<Macro> profileMacros = new List<Macro>();
            for (int partIdx = 0; partIdx < NestWorkflow.Nest.Parts.Count; partIdx++)
            {
                Part part = NestWorkflow.Nest.Parts[partIdx];
                profileMacros.AddRange(CollectPartMacros(part));
            }
            for (int i = 0; i < profileMacros.Count; i++)
            {
                Macro curtMacro = profileMacros[i];
                if (curtMacro.Id.Equals(activityContext.Data.Id))
                {
                    break;
                }
                preMacro = curtMacro;
            }
            if (preMacro == null)
            {
                prePushVal = pushAxisVal;
            }
            else
            {
                prePushVal = ExtractMacroPreparePushVal(GetWorkProcess(preMacro), 0);
                if (preMacro.Position == Macro.Types.Position.Mid)
                {
                    //preHole = HOLE_MACRO.Contains(preMacro.SerialNumber) ? 2 : 1;
                    preHole = MacroHoleType(preMacro);
                }
            }
            //是否是脱手宏
            rightUnclamped = IsUnclamped();
            //第几个脱手宏
            int releaseHandNum = CalcReleaseHandMacroNo(profileMacros, activityContext.Data, 0);
            this.LogInfo($"生成推料前压辊控制处理.PrePushVal:{prePushVal}，是否是脱手宏={rightUnclamped}，第{releaseHandNum}个脱手宏");
            //小车是否超进料压辊
            bool? carOverInVerticalRoller = CarOverInVerticalRoller(macro, 0);
            //推料次数
            int pushNum = MacroPushNum(macro);
            //是否联动切割
            bool? isCoordCut = IsCoordCut(Macro, 0, null);
            var scriptProcess = CreatePrePushRollerControlScript(activityContext, rightUnclamped, macroPosition, macroType, profileHeight, profileWidth,
                prePushVal, releaseHandNum, prepartlen, partLen, preHole, carOverInVerticalRoller, pushNum, isCoordCut);
            this.LogInfo($"End 生成推料前压辊控制处理.MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            return scriptProcess;
        }

        protected RDP.Process CreatePrePushRollerControlScript(MacroContext activityContext, bool rightUnclamped, int macroPosition, int macroType,
            float profileHeight, float profileWidth, float prePushVal, int releaseHandNo, float prepartlen, float partlen, int preHole, bool? carOverInVerticalRoller,
            int pushNum, bool? isCoordCut)
        {
            this.LogDebug("Start 组装推料前压辊控制处理process.");
            RDP.ProcExecuteSrc procSrc = new RDP.ProcExecuteSrc()
            {
                Operation = RDP.ProcExecuteSrc.Types.Operation.Run,
                Src = new RDP.SrcFile
                {
                    Name = "a_air_cylider_judgment_f"
                }
            };
            int hole = MacroHoleType(activityContext.Data);
            //if (macroType == 2)
            //{
            //    hole = HOLE_MACRO.Contains(activityContext.Data.SerialNumber) ? 2 : 1;
            //}
            RDP.Process process = new RDP.Process()
            {
                ProcessSequence = new RDP.ProcessSequence()
                {
                    ProcessList =
                    {
                        // 是否脱手切割,1：脱手；2：非脱手
                        RDP.ProcessExtension.CreateProcSetVar(113, rightUnclamped?1:2),
                        RDP.ProcessExtension.CreateProcSetVar(143, releaseHandNo),
                        //上一次的推料值
                        RDP.ProcessExtension.CreateProcSetVar(144, prePushVal),
                        // 型材序号	1：第一个宏；2：不是第一个宏；3：最后一个宏
                        RDP.ProcessExtension.CreateProcSetVar(114, macroPosition),
                        // 零件序号	1：左端宏；2：中间宏；3：右端宏
                        RDP.ProcessExtension.CreateProcSetVar(115, macroType),
                        //是否是穿孔
                        RDP.ProcessExtension.CreateProcSetVar(145, hole),
                        //上一个宏是否是穿孔
                        RDP.ProcessExtension.CreateProcSetVar(155, preHole),
                        // 型材界面高度
                        RDP.ProcessExtension.CreateProcSetVar(117, profileHeight),
                        // 型材界面宽度
                        RDP.ProcessExtension.CreateProcSetVar(118, profileWidth),
                        //上一次零件长度
                        RDP.ProcessExtension.CreateProcSetVar(140, prepartlen),
                        //当前零件长度
                       //RDP.ProcessExtension.CreateProcSetVar(141, partlen),
                        //当前是第几刀
                        RDP.ProcessExtension.CreateProcSetVar(148, 1),
                        //推料次数
                        RDP.ProcessExtension.CreateProcSetVar(162, pushNum),
                    }
                }
            };
            if (isCoordCut != null)
            {
                //是否联动
                process.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(132, (bool)isCoordCut ? 1 : 2));
            }
            //1:小车超进料压辊 2：不超压辊
            if (carOverInVerticalRoller != null)
            {
                process.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(119, (bool)carOverInVerticalRoller ? 1 : 2));
            }
            //调用子程序
            process.ProcessSequence.ProcessList.Add(
                new RDP.Process
                {
                    ExecuteSrc = procSrc,
                }
            );
            DumpMsg(process, "PressureRollerAutoOp_out.json", true);
            this.LogDebug("End 组装推料前压辊控制处理process.");
            return process;
        }

        /// <summary>
        /// 中间宏
        /// </summary>
        /// <param name="macroNo"></param>
        /// <returns></returns>
        protected int MacroHoleType(Macro macro)
        {
            int hole = 0;
            if (macro.Position == Macro.Types.Position.Mid)
            {
                hole = HOLE_MACRO.Contains(macro.SerialNumber) ? 2 : 1;
            }
            return hole;
        }

        /// <summary>
        /// 小车是否超过进料垂直压辊
        /// </summary>
        /// <returns></returns>
        protected virtual bool? CarOverInVerticalRoller(Macro macro, int? cutIndex)
        {
            //新能不需要
            return null;
        }

        /// <summary>
        /// 小车夹爪和宏的距离是否安全
        /// </summary>
        /// <returns></returns>
        public virtual bool? CarCutEdgeDistanceSafe(Macro macro)
        {
            //新能不需要
            return null;
        }

        /// <summary>
        /// 小车夹爪和宏的距离是否安全
        /// </summary>
        /// <param name="macro"></param>
        /// <param name="cutIndex">第几刀</param>
        /// <returns></returns>
        public virtual bool? CarCutEdgeDistanceSafe(Macro macro, int cutIndex)
        {
            //新能不需要
            return null;
        }

        /// <summary>
        /// 是否联动切割
        /// </summary>
        /// <param name="macro"></param>
        /// <param name="extIdx">推料轴值索引</param>
        /// <param name="cutIndex">第几刀，否则任意一刀联动就返回true</param>
        /// <returns></returns>
        protected virtual bool? IsCoordCut(Macro macro, int extIdx, int? cutIndex)
        {
            return null;
        }

        /// <summary>
        /// 计算当前是第几个脱手宏
        /// </summary>
        /// <param name="profileMacros"></param>
        /// <param name="curtMacro"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        protected int CalcReleaseHandMacroNo(List<Macro> profileMacros, Macro curtMacro, int idx)
        {
            int no = 0;
            for (int i = 0; i < profileMacros.Count; i++)
            {
                var macro = profileMacros[i];
                // 计算之需要前保证已经型材长度补偿过了
                if (RunOnceAsync(Actions.ProfileLenOffset, true, ((MacroContext)Context).Clone(macro)).Result.IsCompleted)
                {
                    this.LogWarn($"计算脱手宏的需要，第[{i + 1}]个宏进行了长度补偿。");
                }
                RDP.Process process = GetWorkProcess(macro);
                float extVal = ExtractMacroMaxPushVal(process, idx);
                if (extVal >= NestWorkflow.LocalConfig.ReleaseHandPushVal)
                {
                    DumpMsg(process, "CalcReleaseHandMacroNo_in.json", true);
                    this.LogDebug($"第[{i + 1}]是个脱手宏，最大推料轴值为{extVal:F2}>阈值{NestWorkflow.LocalConfig.ReleaseHandPushVal:F2}");
                    no++;
                }
                if (macro.Id.Equals(curtMacro.Id))
                {
                    break;
                }
            }
            return no;
        }

        /// <summary>
        /// 提取最大推料轴值
        /// </summary>
        /// <param name="process"></param>
        /// <param name="maxExtVal"></param>
        public static float ExtractMacroMaxPushVal(Robim.Data.Process.Process process, int extIdx)
        {
            float[] extArr = new float[] { -99999999 };
            ExtractMacroMaxPushVal(process, extArr, extIdx);
            return extArr[0];
        }

        protected static void ExtractMacroMaxPushVal(Robim.Data.Process.Process process, float[] maxExtVal, int extIdx)
        {
            if (process.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence)
            {
                if (process.ProcessSequence.Name.Contains("HOME"))
                {
                    //忽略回home的外部轴
                    return;
                }
                foreach (var subProcss in process.ProcessSequence.ProcessList)
                {
                    ExtractMacroMaxPushVal(subProcss, maxExtVal, extIdx);
                }
            }
            else if (process.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
            {
                foreach (var armExecutionData in process.ArmExecutePlan.ArmExecutionData)
                {
                    if (armExecutionData.Type == ArmExecutionData.Types.Type.Ptp)
                    {
                        //排除ptp，只取切割段中的外部轴
                        continue;
                    }
                    foreach (var targetPoint in armExecutionData.TargetPoint)
                    {
                        if (maxExtVal[0] < targetPoint.ExternalAxis[extIdx])
                        {
                            maxExtVal[0] = ((float)targetPoint.ExternalAxis[extIdx]);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// 零件长度补偿，通过调整推料值来实现
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> PartLengthCompensation(MacroContext activityContext)
        {
            this.LogInfo($"Start零件长度补偿.MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            //if (Macro.Position == Macro.Types.Position.Mid)
            //{
            //    this.LogInfo($"不是端宏，不执行零件长度补偿，宏：{Macro.SerialNumber}，MacroId:{Macro.Id}");
            //    return ActivityResult.Completed;
            //}
            //补偿值
            float offsetLen = 0;
            //获取补偿配置
            CompensationPartLength compensation = await GetPartLengthCompensationAsync();
            //腹板坡口类型
            BevelType bevelType = Macro.WebBevelType;
            if (bevelType == RDP.Cutting.BevelType.None)
            {
                //兼容老数据，重新算一遍
                bevelType = CalcBevelType("BEVW");
            }
            //匹配补偿值
            if (Macro.Position == Macro.Types.Position.Left)
            {
                //是否是脱手宏
                if (IsUnclamped())
                {
                    if (bevelType == BevelType.None)
                    {
                        offsetLen = compensation.UnclampStraight;
                    }
                    else if (bevelType == BevelType.TopBevel)
                    {
                        offsetLen = compensation.UnclampPositiveBevel;
                    }
                    else if (bevelType == BevelType.BottomBevel)
                    {
                        offsetLen = compensation.UnclampNegativeBevel;
                    }
                }
                else
                {
                    if (bevelType == BevelType.None)
                    {
                        offsetLen = compensation.RightStraight;
                    }
                    else if (bevelType == BevelType.TopBevel)
                    {
                        offsetLen = compensation.RightPositiveBevel;
                    }
                    else if (bevelType == BevelType.BottomBevel)
                    {
                        offsetLen = compensation.RightNegativeBevel;
                    }
                }
            }
            else if (Macro.Position == Macro.Types.Position.Right)
            {
                if (bevelType == BevelType.None)
                {
                    offsetLen = -compensation.LeftStraight;
                }
                else if (bevelType == BevelType.TopBevel)
                {
                    offsetLen = -compensation.LeftPositiveBevel;
                }
                else if (bevelType == BevelType.BottomBevel)
                {
                    offsetLen = -compensation.LeftNegativeBevel;
                }
            }
            else if (Macro.Position == Macro.Types.Position.Mid)
            {
                if (bevelType == BevelType.None)
                {
                    offsetLen = -compensation.MidStraight;
                }
                else if (bevelType == BevelType.TopBevel)
                {
                    offsetLen = -compensation.MidPositiveBevel;
                }
                else if (bevelType == BevelType.BottomBevel)
                {
                    offsetLen = -compensation.MidNegativeBevel;
                }
            }
            int partIdx = CalcPartIndex(NestWorkflow.Nest, activityContext.Data);
            //TODO 校验余料是否够用
            //偏移推料值
            float oldPushAxisVal = ExtractMacroPreparePushVal(GetWorkProcess(Macro), 0);
            OffsetPushAxis(GetWorkProcess(Macro), offsetLen);
            float curtPushAxisVal = ExtractMacroPreparePushVal(GetWorkProcess(Macro), 0);
            this.LogInfo($"End零件长度补偿.补偿值：{offsetLen}, 旧推料值:{oldPushAxisVal}, 新推料值:{curtPushAxisVal}");

            return ActivityResult.Completed;
        }

        /// <summary>
        /// 获取WebCam服务端口
        /// </summary>
        /// <returns></returns>
        public virtual int GetWebCamPort()
        {
            return NestWorkflow.GetWebCamPort();
        }

        public async Task<CompensationPartLength> GetPartLengthCompensationAsync()
        {
            CompensationPartLength compensation = new CompensationPartLength();
            using var httpClient = new HttpClient();
            try
            {
                string url = $"http://localhost:{GetWebCamPort()}/web-cam/api/compensation/getCompensation";
                HttpResponseMessage response = await httpClient.GetAsync(url);
                response.EnsureSuccessStatusCode();
                string responseBody = await response.Content.ReadAsStringAsync();
                this.LogDebug(responseBody);
                using JsonDocument jsonDoc = JsonDocument.Parse(responseBody);
                if (jsonDoc.RootElement.TryGetProperty("code", out JsonElement codeElement))
                {
                    int code = codeElement.GetInt32();
                    if (code != 0)
                    {
                        throw new Exception($"获取零件长度补偿配置失败,{responseBody}");
                    }
                    if (jsonDoc.RootElement.TryGetProperty("data", out JsonElement dataElement))
                    {
                        if (dataElement.TryGetProperty("compensationPartLength", out JsonElement compensationPartLengthElement))
                        {
                            string rawText = compensationPartLengthElement.GetRawText();
                            compensation = Utility.FromJson<CompensationPartLength>(rawText);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                this.LogError($"获取零件长度补偿配置异常: {ex.Message} {ex.StackTrace}");
                throw ex;
            }
            return compensation;
        }

        /// <summary>
        /// 坡口类型
        /// </summary>
        /// <param name="paramName">BEVF, BEVW</param>
        /// <returns></returns>
        private BevelType CalcBevelType(string paramName)
        {
            Macro.Types.Parameter? parameter = Macro.Parameters?.FirstOrDefault(x => x.Name.Equals(paramName, StringComparison.OrdinalIgnoreCase));
            if (parameter == null || parameter.Value == 0)
            {
                return BevelType.None;
            }
            if (parameter.Value > 0)
            {
                return BevelType.TopBevel;
            }
            return BevelType.BottomBevel;
        }

        /// <summary>
        /// 推料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected virtual async Task<ActivityResult> PushToCuttingPosition(MacroContext activityContext)
        {
            this.LogInfo($"Start PushToCuttingPosition.MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            //退料前压辊控制
            RDP.Process prePushRollerContolScript = CreatePrePushRollerControlScript(activityContext);
            //推料
            RDP.Process? pushScriptProcess = GeneratePushScriptProcess(activityContext, 0);
            if (null == pushScriptProcess)
            {
                log.Error($"生成推料后处理失败！");
                return ActivityResult.Failed;
            }
            float curtPushAxisVal = ExtractMacroPreparePushVal(GetWorkProcess(Macro), 0, out Pose refSys);
            this.LogInfo($"零件[{NestWorkflow.CurPartIndex + 1}]宏[{PartWorkflow.CurMacroIndex + 1}]推料值:{pushScriptProcess:F2}, 推料+refSys.Z={curtPushAxisVal + refSys.Position.Z:F2}");

            //推料后压辊控制
            RDP.Process postPushRollerControlScript = CreatePostPushRollerControlScript(activityContext, 0);

            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_PUSH";
            AddSetVar(scriptProcess, 125, NestWorkflow.IsLastPart ? 1 : 0, "是否最后一个零件");
            // 余料长度
            float restLen = NestWorkflow.MacroWorkflow.GetRemnantLength(NestWorkflow.Nest);
            AddSetVar(scriptProcess, 142, restLen, "余料长度");

            scriptProcess.ProcessSequence.ProcessList.AddRange(prePushRollerContolScript.ProcessSequence.ProcessList);
            scriptProcess.ProcessSequence.ProcessList.AddRange(pushScriptProcess.ProcessSequence.ProcessList);
            scriptProcess.ProcessSequence.ProcessList.AddRange(postPushRollerControlScript.ProcessSequence.ProcessList);
            Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            Sleep();

            // 新能需要给PLC写零件索引和宏索引来触发PLC上料
            if (NestWorkflow.Config.ProjectNamespace.Contains("xn_"))
            {
                if (ret.Ret != ErrorCode.Ok)
                {
                    return ToActivityResult(ret);
                }
                // TODO: 这里给PLC写零件索引和宏索引
                var plc = activityContext.Executor.DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
                if (plc != null)
                {
                    bool retTemp1 = false;
                    bool retTemp2 = false;
                    this.LogInfo($"推料后上位机写零件索引{partIdx + 1}和宏索引{macroIdx + 1}给PLC");
                    retTemp1 = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引_PC_PLC, (Int16)(partIdx + 1), true);
                    retTemp2 = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引_PC_PLC, (Int16)(macroIdx + 1), true);
                    if (retTemp1 == true && retTemp2 == true)
                    {
                        this.LogInfo($"推料后上位机写零件索引{partIdx + 1}和宏索引{macroIdx + 1}给PLC完成");
                    }
                    else
                    {
                        ret = new ActionResult { Ret = ErrorCode.Error, Info = $"推料后上位机写零件索引{partIdx + 1}和宏索引{macroIdx + 1}给PLC完成PLC失败" };
                    }
                }
                else
                {
                    ret = new ActionResult { Ret = ErrorCode.Error, Info = $"推料，plc设备为null" };
                }
            }

            this.LogInfo($"End PushToCuttingPosition. {ret}");

            return ToActivityResult(ret);
        }

        protected virtual RDP.Process? GeneratePushScriptProcess(MacroContext activityContext, int? cutIndex)
        {
            ProfileCutPushScript pushScript = GeneratePushScript(activityContext, cutIndex);
            Robim.Data.Process.Process pushScriptProcess = new Data.Process.Process();
            pushScriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            pushScriptProcess.ProcessSequence.Add(RDP.ProcessExtension.CreateProcSetVar(120, 0));
            pushScriptProcess.ProcessSequence.Add(RDP.ProcessExtension.CreateProcSetVar(139, pushScript.partIdx));
            // 脱手宏
            // 如果当前宏为脱手宏并且零件长度小于安全阈值就触发异常给到PLC，PLC显示异常处理方式
            // 目前统一都是1200mm
            // https://applink.feishu.cn/client/message/link/open?token=AmeNskKDh4ACaPcwtWHbgAM%3D
            const float minSafePartLenght = 1000f;
            if (false == pushScript.CarSafe)
            {
                if (Part.ActualLength < minSafePartLenght)
                {
                    log.Error($"零件[{pushScript.partIdx}]实际长度为:{Part.ActualLength:F2},小于零件长度安全阈值{minSafePartLenght:F2},无法执行。");
                    return null;
                }
            }
            if (pushScript.WaitPartTrslateSignal)
            {
                if (pushScript.WaitPartTrslateSignalDiCondition)
                {
                    pushScriptProcess.ProcessSequence.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $"IF (DI[38]=OFF) THEN" } });
                    pushScriptProcess.ProcessSequence.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " WAIT R[130] = 1" } });
                    pushScriptProcess.ProcessSequence.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = "ENDIF" } });
                }
                else
                {
                    pushScriptProcess.ProcessSequence.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" WAIT R[130] = 1" } });
                }
            }
            pushScriptProcess.ProcessSequence.Add(RDP.ProcessExtension.CreateProcSetVar(111, pushScript.PlateChainMove ? 1 : 2));
            float pushVal = ((float)Math.Round(pushScript.PushVal, 3));
            pushScriptProcess.ProcessSequence.Add(RDP.ProcessExtension.CreateProcSetVar(110, pushVal));
            pushScriptProcess.ProcessSequence.Add(RDP.ProcessExtension.CreateProcSetVar(116, pushVal));
            if (pushScript.CarSafe != null)
            {
                //1:脱手 2:不脱手
                pushScriptProcess.ProcessSequence.Add(RDP.ProcessExtension.CreateProcSetVar(134, pushScript.CarSafe == true ? 2 : 1));
            }
            if (pushScript.PrePushVal != null)
            {
                pushScriptProcess.ProcessSequence.Add(RDP.ProcessExtension.CreateProcSetVar(156, (float)Math.Round((double)pushScript.PrePushVal, 3)));
            }
            if (pushScript.PreCutType != null)
            {
                pushScriptProcess.ProcessSequence.Add(RDP.ProcessExtension.CreateProcSetVar(157, (int)pushScript.PreCutType));
            }
            // 推料要刷零件长度
            pushScriptProcess.ProcessSequence.Add(RDP.ProcessExtension.CreateProcSetVar(141, Part.ActualLength));
            // 当前套料内零件的长度总和，不包括零件间距
            int totalPartLen = NestWorkflow?.Nest?.Parts.Sum(x => (int)x.ActualLength) ?? 0;
            pushScriptProcess.ProcessSequence.Add(RDP.ProcessExtension.CreateProcSetVar(121, totalPartLen));

            pushScriptProcess.ProcessSequence.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " CALL a_pushmacro" } });
            return pushScriptProcess;
        }
        //当前零件索引       
        private int partIdx;
        //当前宏零件索引
        private int macroIdx;
        protected virtual ProfileCutPushScript GeneratePushScript(MacroContext activityContext, int? cutIndex)
        {
            return GeneratePushScript(activityContext.Data, cutIndex);
        }
        protected virtual ProfileCutPushScript GeneratePushScript(Macro macro, int? cutIndex = null)
        {
            Robim.Data.Process.Process macroProcess = GetWorkProcess(macro);
            //零件索引
            partIdx = CalcPartIndex(NestWorkflow.Nest, macro);
            //型材剩余长度
            float profileRestLen = CalcPartLeftProfileDis(NestWorkflow.Nest, partIdx);
            //宏的索引
            Part part = NestWorkflow.Nest.Parts[partIdx];
            List<Macro> partMacros = CollectPartMacros(part);
            macroIdx = 0;
            for (; macroIdx < partMacros.Count; macroIdx++)
            {
                if (partMacros[macroIdx].Id == macro.Id)
                {
                    break;
                }
            }
            //每一刀
            var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[0];
            //第1段
            Google.Protobuf.Collections.RepeatedField<RDP.ArmExecutionData> armExecutionData = oneCutGroupProcess.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;
            ////第一个ptp
            //RDP.ArmExecutionData pushArmExecutionData = armExecutionData[0];
            //if (pushArmExecutionData.Type != RDP.ArmExecutionData.Types.Type.Ptp)
            //{
            //    throw new Exception($"未匹配到推料对应的规划数据，MacroId:{macroProcess.ProcessSequence.FabName}");
            //}
            ////提取最后一个外部轴
            ////TODO 每一刀推料可能会不同，存在前后、后退的情况
            //RDP.TargetPoint lastPushPoint = pushArmExecutionData.TargetPoint.Last();
            ////TODO 可能有多个外部轴
            //double extVal = lastPushPoint.ExternalAxis[0];
            //第一个ptp后的line中外部轴也会动
            double extVal = ExtractMacroPreparePushVal(macroProcess, 0);
            string extValStr = Math.Round(extVal, 3).ToString("F3");
            this.LogDebug($"推料外部轴位置：{extVal:F3}");

            //return ActivityResult.Completed;

            //板链同步
            double profileLeft = profileRestLen + extVal;
            //bool plateChainMove = profileLeft >= PLANT_CHAIN_HORIZONTAL_DIS;
            this.LogDebug($"型材左端位置：{profileLeft}，板链同步阈值：{NestWorkflow.LocalConfig.PlantChainHorizontalDis}");
            //左端宏：不同步，中、右端宏：同步
            bool plateChainMove = Macro.Position != Macro.Types.Position.Right;
            //等待下料完成
            bool waitPartTrslateSignal = false;
            if (partIdx > 0)
            {
                if (macroIdx == 1)
                {
                    //TODO 前一个零件可能掉料框了
                    waitPartTrslateSignal = true;
                }
            }
            ProfileCutPushScript profileCutPushScript = new ProfileCutPushScript()
            {
                ProgName = "RP_PUSH",
                PushVal = extVal,
                PlateChainMove = plateChainMove,
                WaitPartTrslateSignal = waitPartTrslateSignal,
                WaitPartTrslateSignalDiCondition = false,
                partIdx = partIdx,
            };
            return profileCutPushScript;

        }

        /// <summary>
        /// 计算零件左端相对型材端头的距离
        /// </summary>
        /// <param name="nest"></param>
        /// <param name="macro"></param>
        /// <param name="lowerPoint">取宏路径相对小车的最近点</param>
        /// <returns></returns>
        protected float CalcPartLeftProfileDis(Nest nest, Macro macro, bool lowerPoint = false)
        {
            int partIdx = CalcPartIndex(nest, macro);
            return CalcPartLeftProfileDis(nest, partIdx, lowerPoint);
        }

        protected float CalcPartLeftProfileDis(Nest nest, int curtPartIdx, bool lowerPoint = false)
        {
            float profileLength = nest.Profile.ActualLength;
            //if (nest.Profile.ActualLength == null || nest.Profile.ActualLength <= 0)
            //{
            //    profileLength = nest.Profile.RawLength;
            //}
            //if (curtPartIdx <= 0)
            //{
            //    return profileLength;
            //}
            //float edgeDistance = nest.NestParam.EdgeDistance;
            //float partClearance = nest.NestParam.PartClearance;
            //float bevelPartClearance = nest.NestParam.BevelPartClearance;
            //if (edgeDistance == null || edgeDistance <= 0)
            //{
            //    edgeDistance = 10;
            //}
            //if (partClearance == null || partClearance <= 0)
            //{
            //    partClearance = 15;
            //}
            //if (bevelPartClearance == null || bevelPartClearance <= 0)
            //{
            //    bevelPartClearance = 20;
            //}
            //float profileRestLenTemp = profileLength - edgeDistance;
            //for (int partIdx = 0; partIdx < curtPartIdx; partIdx++)
            //{
            //    Part part = nest.Parts[partIdx];
            //    profileRestLenTemp = profileRestLenTemp - part.Length;
            //    if (partIdx > 0)
            //    {
            //        Part prePart = nest.Parts[partIdx - 1];
            //        if (prePart.LeftMacro.WebBevelType != BevelType.None || prePart.LeftMacro.FlangeBevelType != BevelType.None)
            //        {
            //            //有坡口
            //            profileRestLenTemp = profileRestLenTemp - bevelPartClearance;
            //        }
            //        else
            //        {
            //            //无坡口
            //            profileRestLenTemp = profileRestLenTemp - partClearance;
            //        }
            //    }
            //}
            //return profileRestLenTemp;

            Part curPart = Nest.Parts[partIdx];
            //左端宏
            Macro rightMacro = curPart.RightMacro;
            //型材剩余长度，取左端宏路径中距离小车最近的点 
            float profileRestLen = GetRemnantLength(NestWorkflow.Nest, rightMacro, lowerPoint);
            //零件左端值
            this.LogInfo($"型材剩余长度:{profileRestLen}, 取宏路径最近点：{lowerPoint}，零件:{curPart.SerialNumber},{curPart.Id},零件的左端宏：{rightMacro.SerialNumber},{rightMacro.Id}");
            return profileRestLen;
        }

        /// <summary>
        /// 计算零件左端相对小车的距离
        /// </summary>
        /// <param name="nest"></param>
        /// <param name="macro"></param>
        /// <param name="lowerPoint"></param>
        /// <param name="extIndex"></param>
        /// <returns></returns>
        protected float CalcPartLeftCarDis(Nest nest, Macro macro, bool lowerPoint = false, int extIndex = 0)
        {
            //计算左端宏最近点位置
            float leftMacroX = CalcPartLeftProfileDis(nest, macro, lowerPoint);
            //最后推料值
            float pushVal = ExtractMacroLastPushVal(WorkProcess, extIndex);
            //零件左端值
            float partLeftOriginDis = pushVal + leftMacroX;
            this.LogInfo($"零件左端最近点X(相对小车零点):{partLeftOriginDis:F3}, 零件左端最近点X：{leftMacroX:F3}, 最后推料值：{pushVal:F3}, 垂直压辊阈值：{NestWorkflow.LocalConfig.OutVerticalRollerPosLower},{NestWorkflow.LocalConfig.OutVerticalRollerPosUpper},宏:{macro.SerialNumber},{macro.Position},{macro.Id}");
            return partLeftOriginDis;
        }


        /// <summary>
        /// 零件索引
        /// </summary>
        /// <param name="nest"></param>
        /// <param name="macro"></param>
        /// <returns></returns>
        protected static int CalcPartIndex(Nest nest, Macro macro)
        {
            int partIdx = 0;
            for (; partIdx < nest.Parts.Count; partIdx++)
            {
                Part part = nest.Parts[partIdx];
                if (part.LeftMacro.Id.Equals(macro.Id))
                {
                    break;
                }
                if (part.RightMacro.Id.Equals(macro.Id))
                {
                    break;
                }
                if (part.MidMacros != null)
                {
                    bool hit = false;
                    foreach (var midMacro in part.MidMacros)
                    {
                        if (midMacro.Id.Equals(macro.Id))
                        {
                            hit = true;
                            break;
                        }
                    }
                    if (hit)
                    {
                        break;
                    }
                }
            }
            return partIdx;
        }




        /// <summary>
        /// 初始外部轴值
        /// </summary>
        /// <param name="nestProcess"></param>
        /// <returns></returns>
        private double? FistPushExtVal(Robim.Data.Process.Process nestProcess)
        {
            for (int partIdx = 0; partIdx < nestProcess.ProcessSequence.ProcessList.Count; partIdx++)
            {
                //零件
                Robim.Data.Process.Process partProcess = nestProcess.ProcessSequence.ProcessList[partIdx];
                for (int macroIdx = 0; macroIdx < partProcess.ProcessSequence.ProcessList.Count; macroIdx++)
                {
                    //宏
                    Robim.Data.Process.Process macroProcess = partProcess.ProcessSequence.ProcessList[macroIdx];
                    for (int cutIdx = 0; cutIdx < macroProcess.ProcessSequence.ProcessList.Count; cutIdx++)
                    {
                        //每一刀
                        var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[cutIdx];
                        foreach (Robim.Data.Process.Process fabProcess in oneCutGroupProcess.ProcessSequence.ProcessList)
                        {
                            if (fabProcess.ProcessCase == Robim.Data.Process.Process.ProcessOneofCase.ArmExecutePlan)
                            {
                                foreach (var armExecutionData in fabProcess.ArmExecutePlan.ArmExecutionData)
                                {
                                    if (armExecutionData.Type == Robim.Data.Process.ArmExecutionData.Types.Type.Ptp)
                                    {
                                        //TODO 不一定是0
                                        double extJointVal = armExecutionData.TargetPoint[0].ExternalAxis[0];
                                        return extJointVal;
                                    }
                                    else if (armExecutionData.Type == Robim.Data.Process.ArmExecutionData.Types.Type.Line)
                                    {
                                        double extJointVal = armExecutionData.TargetPoint[0].ExternalAxis[0];
                                        return extJointVal;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// 压下压辊并测量
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        //protected virtual async Task<ActivityResult> DownPressureRoller(MacroContext activityContext)
        //{
        //    this.LogInfo($"Start DownPressureRoller..MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");

        //    //var ret = await PressureRollerOp("RP_Down_Roller", activityContext, 1, 1, 2, 2);

        //    int inVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
        //    int inHorizontalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
        //    int outVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
        //    int outHorizontalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
        //    //型材剩余长度
        //    float profileRestLen = CalcProfileRestLen(NestWorkflow.Nest, activityContext.Data);
        //    //推料值
        //    float pushVal = ExtractMacroMaxPushVal(WorkProcess, 0);
        //    //零件左端值
        //    float partLeftOriginDis = pushVal + profileRestLen;
        //    //零件左端是否超过出料水平压辊
        //    if (partLeftOriginDis > OUT_ROLLER_HORIZONTAL_DIS_ARR[1])
        //    {
        //        //水平压辊是否干涉
        //        outHorizontalSignal = RollerIntersectMacro(activityContext.Data, OUT_ROLLER_HORIZONTAL_DIS_ARR) ?
        //            ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
        //    }
        //    else
        //    {
        //        outHorizontalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
        //    }
        //    //零件左端是否超过出料垂直压辊
        //    if (partLeftOriginDis > OUT_ROLLER_VERTICAL_DIS_ARR[1])
        //    {
        //        //outVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
        //        //垂直压辊是否干涉
        //        outVerticalSignal = RollerIntersectMacro(activityContext.Data, OUT_ROLLER_VERTICAL_DIS_ARR) ?
        //            ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
        //    }
        //    else
        //    {
        //        outVerticalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
        //    }
        //    //是否是脱手宏
        //    bool isReleaseHandMacro = IsUnclamped();
        //    if (isReleaseHandMacro)
        //    {
        //        //脱手宏，开进料垂直、水平压辊
        //        inVerticalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
        //        inHorizontalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
        //    }
        //    //中远B，小车是否超进料压辊
        //    bool? carOverInRoller = CarOverInVerticalRoller(Macro);
        //    if (carOverInRoller != null)
        //    {
        //        inVerticalSignal = carOverInRoller == true ? ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
        //        inHorizontalSignal = inVerticalSignal;
        //        this.LogInfo($"推料后压辊控制，小车超进料压辊, MacroId:{activityContext.Data.Id}");
        //    }
        //    //是否联动
        //    bool? isCoordCut = IsCoordCut(Macro, 0);
        //    var ret = await PressureRollerOp("RP_Down_Roller", activityContext, inVerticalSignal, inHorizontalSignal, outVerticalSignal, outHorizontalSignal, isCoordCut);
        //    this.LogInfo($"End DownPressureRoller. {ret}");
        //    return ret;
        //}

        /// <summary>
        /// 生成推料后压辊控制后处理
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual RDP.Process CreatePostPushRollerControlScript(MacroContext activityContext, int? cutIndex)
        {
            this.LogInfo($"Start 生成推料后压辊控制处理..MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            int inVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
            int inHorizontalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
            int outVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
            int outHorizontalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
            //型材剩余长度
            float profileRestLen = CalcPartLeftProfileDis(NestWorkflow.Nest, activityContext.Data);
            //推料值
            float pushVal = ExtractMacroMaxPushVal(WorkProcess, 0);
            //零件左端值
            float partLeftOriginDis = pushVal + profileRestLen;
            //零件左端是否超过出料水平压辊
            if (partLeftOriginDis > NestWorkflow.LocalConfig.OutHorizontalRollerPosUppper)
            {
                //水平压辊是否干涉
                outHorizontalSignal = RollerIntersectMacro(activityContext.Data, new double[] { NestWorkflow.LocalConfig.OutHorizontalRollerPosLower, NestWorkflow.LocalConfig.OutHorizontalRollerPosUppper }) ?
                    ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
            }
            else
            {
                outHorizontalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
            }
            //零件左端是否超过出料垂直压辊
            if (partLeftOriginDis > NestWorkflow.LocalConfig.OutVerticalRollerPosUpper)
            {
                //outVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
                //垂直压辊是否干涉
                outVerticalSignal = RollerIntersectMacro(activityContext.Data, new double[] { NestWorkflow.LocalConfig.OutVerticalRollerPosLower, NestWorkflow.LocalConfig.OutVerticalRollerPosUpper }) ?
                    ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
            }
            else
            {
                outVerticalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
            }
            //是否是脱手宏
            bool isReleaseHandMacro = IsUnclamped();
            if (isReleaseHandMacro)
            {
                //脱手宏，开进料垂直、水平压辊
                inVerticalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
                inHorizontalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
            }

            //不是脱手宏，是中间宏，开出料压辊          
            if (!isReleaseHandMacro && Macro.Position == Macro.Types.Position.Mid)
            {
                outVerticalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
                outHorizontalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
            }

            //中远B，小车是否超进料压辊
            bool? carOverInRoller = CarOverInVerticalRoller(Macro, cutIndex);
            if (carOverInRoller != null)
            {
                inVerticalSignal = carOverInRoller == true ? ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
                inHorizontalSignal = inVerticalSignal;
                this.LogInfo($"推料后压辊控制，小车超进料压辊, MacroId:{activityContext.Data.Id}");
            }
            //是否联动
            bool? isCoordCut = IsCoordCut(Macro, 0, 0);
            var ret = CreatePostPushRollerControlScript(activityContext, inVerticalSignal, inHorizontalSignal, outVerticalSignal, outHorizontalSignal, isCoordCut);
            this.LogInfo($"End 生成推料后压辊控制处理. {ret}");
            return ret;
        }

        protected RDP.Process CreatePostPushRollerControlScript(MacroContext activityContext, int inV, int inH, int outV, int outH, bool? isCoordCut)
        {
            this.LogDebug("Start 组装推料后压辊控制处理Process.");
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
                    ProcessList =
                    {
                        // 进料口垂直压辊  1：关闭、2：打开
                        RDP.ProcessExtension.CreateProcSetVar(6, inV),
                        // 进料口水平压辊
                        RDP.ProcessExtension.CreateProcSetVar(7, inH),
                        // 出料口垂直压辊
                        RDP.ProcessExtension.CreateProcSetVar(8, outV),
                        // 出料口水平压辊
                        RDP.ProcessExtension.CreateProcSetVar(9, outH),
                    }
                }
            };
            process.ProcessSequence.ProcessList.Add(new RDP.Process
            {
                ExecuteSrc = procSrc,
            });
            DumpMsg(process, "PressureRollerOp_out2.json", true);

            this.LogDebug("End 组装推料后压辊控制处理Process.");
            return process;
        }

        /// <summary>
        /// 压辊补偿
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected virtual async Task<ActivityResult> PressureRollerCompensation(MacroContext activityContext)
        {
            this.LogInfo("Start PressureRollerCompensation.");

            //if(NestWorkflow.LocalConfig.)

            ActivityResult ar = ActivityResult.Completed;
            try
            {
                DumpMsg(WorkProcess, "PressureRollerCompensation_in.json", true);

                AdjustProcessParam adjustProcessParam = new AdjustProcessParam()
                {
                    MacroExtraData = Macro.ExtraData,
                    NestParam = NestWorkflow.Nest.NestParam,
                    Process = WorkProcess,
                    Profile = NestWorkflow.Nest.Profile,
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

                float minH = NestWorkflow.Nest.Profile.IdealWidth * 0.9f;
                float maxH = NestWorkflow.Nest.Profile.IdealWidth * 1.1f;
                float minV = NestWorkflow.Nest.Profile.IdealHeight * 0.9f;
                float maxV = NestWorkflow.Nest.Profile.IdealHeight * 1.1f;
                var isInRange = (float x, float min, float max) => { return x >= min && x <= max; };
                var getValidValue = (float x1, float x2, float min, float max) =>
                {
                    bool valid1 = isInRange(x1, min, max);
                    bool valid2 = isInRange(x2, min, max);
                    if (valid1 && valid2) { return (x1 + x2) / 2; }
                    else if (valid1) return x1;
                    else if (valid2) return x2;

                    return -1;
                };

                float valueH = getValidValue(inH, outH, minH, maxH);
                float valueV = getValidValue(inV, outV, minV, maxV);
                this.LogInfo($"压辊水平值={valueH}[{minH}-{maxH}], 压辊垂直值={valueV}[{minV}-{maxV}]");

                // 宽在前，高在后
                //adjustProcessParam.MeasurementData.Add(138.51f);
                //adjustProcessParam.MeasurementData.Add(74.72f);
                //adjustProcessParam.MeasurementData.Add(inH);
                //adjustProcessParam.MeasurementData.Add(inV);
                //adjustProcessParam.MeasurementData.Add(outH);
                //adjustProcessParam.MeasurementData.Add(outV);
                adjustProcessParam.MeasurementData.Add(valueH);
                adjustProcessParam.MeasurementData.Add(valueV);

                var originPose = NestWorkflow.Nest.Workpiece.OriginPose.Clone();
                originPose.Position.X = -originPose.Position.X;
                originPose.Position.Y = -originPose.Position.Y;
                originPose.Position.Z = -originPose.Position.Z;
                originPose.Orientation.W = 1;
                var identityPose = new RDP.Pose { Position = new Data.Geometry.Point { X = 0, Y = 0, Z = 0 }, Orientation = new Quaternion { X = 0, Y = 0, Z = 0, W = 1 } };
                var baseOriginPoseList = NestWorkflow.Executor.CutRobot.Planner.GetLaserCapPose(
                    new List<RDP.Pose> { identityPose.Clone() },   // cap pose就是张艺工件坐标系下的pose,
                    originPose.Clone(), // workpose就是之前说的 那个oriGin pose,
                                        // tcp pose就是如果你想返回是法兰的POSE， 就给TCP pose, 想获取工具头末端的就给个单位阵
                    identityPose.Clone(),
                    0, // ex就是外部轴值
                    false // 如果你想最后获得的是机器人坐标系下的，就给TRUE
                    );
                baseOriginPoseList[0].Euler = baseOriginPoseList[0].Orientation.ToEuler();
                //dumpPose("工件原点世界坐标为:", baseOriginPoseList[0]);

                adjustProcessParam.WorkpieceOriginPose = baseOriginPoseList[0];

                var processNew = activityContext.IPointLaserAdjustment.PressureRollerCompensate(adjustProcessParam);
                if (processNew is null)
                {
                    log.Error($"PressureRollerCompensate 返回为null. 压辊补偿失败");
                }
                else
                {
                    DumpMsg(processNew, "PressureRollerCompensation_out.json", true);
                    WorkProcess = processNew;
                }
            }
            catch (Exception ex)
            {
                this.LogError($"{ex}-{ex.StackTrace}");
                ar = new ActivityResult(ActivityState.Failed, $"{ex}-{ex.StackTrace}");
            }
            this.LogInfo("End PressureRollerCompensation.");
            return ar;
        }




        /// <summary>
        /// 机械臂靠近
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> ApproachArm(MacroContext activityContext)
        {
            this.LogInfo($"Start ApproachArm..MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");

            var aRet = ActivityResult.Completed;
            var macro = activityContext.Data;
            if (macro.Tags.Contains(TAG_SKIP_MACRO))
            {
                log.Warn($"宏[{macro.Id}]标记了{TAG_SKIP_MACRO},自动跳过，不靠近和切割。");
                log.Info($"End ApproachArm. {aRet}");
                return aRet;
            }

            if (NestWorkflow.IsLastPart)
            {
                // 最后两个宏执行点激光
                //if (PartWorkflow.CurMacroIndex+2 >= PartWorkflow.MacroCount)
                //{
                //    this.LogInfo($"最后零件，宏[{PartWorkflow.CurMacroIndex+1}], 自动执行点激光补偿。。。");
                //    //var retR = await NestWorkflow.ProcessGeneration((NestContext)NestWorkflow.Context);
                //    var retR = await RunAsync(Actions.MeasureLaserPoint);
                //    //等待型材下料后处理执行完成
                //    NestWorkflow.Executor.CutRobot.WaitForScriptFinish(CancellationToken);
                //}
            }

            // 加一个判断下一个是脱手宏的时候，前一个宏切割完得让机器人回home，那么这个宏为了安全，要从当前位置规划到靠近的起始点
            bool? carSafe = CarCutEdgeDistanceSafe(macro);  //小车是否安全
            //if (IsUnclamped(Macro))
            if (carSafe == false)
            {
                log.Warn($"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]是脱手宏(小车不安全），靠近前要从当前位置规划到靠近的起始点");
                RDP.Process approachProcess = ProfileCuttingExecutor.GetApproachArmProcess(WorkProcess, NestWorkflow.EnableFlyingStart);
                DumpMsg(approachProcess, "ApproachArmProcess.json");
                var targetJoints = approachProcess.GetFirstTargetPoint();
                if (targetJoints != null)
                {
                    var targetP2p = new RDP.ProcArmP2P(targetJoints);
                    //var p2pProc = GetGoCustomPoseProcess(targetP2p, "RP_P2P").Result;
                    //if (null == p2pProc)
                    //{
                    //    log.Error($"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]计算从当前位置规划到靠近的起始点失败");
                    //}

                    aRet = await GoCustomPose(activityContext, targetP2p, "RP_P2P_From_Current_To_Approach");
                    if (!aRet.IsCompleted)
                    {
                        log.Error($"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]执行从当前位置规划到靠近的起始点失败");
                        return aRet;
                    }
                    var robot = NestWorkflow.Executor.CutRobot;
                    var wr = await robot.WaitForScriptFinish(CancellationToken);
                    if (Device.Robot.Robot.WaitResult.Ok != wr)
                    {
                        this.LogError($"等待机械臂执行失败：{wr}");
                        return ActivityResult.Failed;
                    }

                }
                else
                {
                    log.Error($"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]是脱手宏，但无法获取其开始关节状态，无法插入回HOME点指令");
                }
            }


            //Robim.Data.Process.ActionResult ret = activityContext.Executor.ApproachArm(WorkProcess, CancellationToken);
            Robim.Data.Process.ActionResult ret = activityContext.Executor.ApproachArm(WorkProcess, CancellationToken, NestWorkflow.EnableFlyingStart);
            //activityContext.Data
            Sleep();
            if (ret.Ret == ErrorCode.Ok)
            {
                // 一边靠近一边上传切割后处理
                RDP.Process cutProcess = CuttingProcess;
                var cutSrc = NestWorkflow.Executor.CutRobot.GenerateRobotProgram(cutProcess);
                this.LogInfo($"生成切割后处理{cutSrc.Name},开始上传...");
                var bret = NestWorkflow.Executor.CutRobot.UploadScript(cutSrc);
                if (!bret)
                {
                    this.LogError($"切割后处理{cutSrc.Name}上传失败！停止切割。");
                    ret.Ret = ErrorCode.Error;
                }
                else
                {
                    this.LogInfo($"切割后处理{cutSrc.Name},上传成功。");
                    Macro.Tags.Add("CUT_UPLOADED");
                }
            }

            this.LogInfo($"End ApproachArm. {ret}");
            return ToActivityResult(ret);
            //return ActivityResult.Completed;
        }


        /// <summary>
        /// 起弧切割
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> Cut(MacroContext activityContext)
        {
            this.LogInfo($"Start Cut..MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            ////Robim.Data.Process.ActionResult ret = activityContext.Executor.Cut(WorkProcess);
            //RDP.Process scriptProcess = GetCuttingProcess(activityContext.Data);
            //Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            // 执行切割前的其它逻辑
            await BeforeDoCutAsync(activityContext);

            //DumpMsg(Macro.Process, $"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]_Process.json");
            //DumpMsg(Macro.PlannedProcess, $"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]_PlannedProcess.json");
            //DumpMsg(Macro.AdjustedProcess, $"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]_AdjustedProcess.json");

            ActivityResult aRet = ActivityResult.Completed;
            var macro = activityContext.Data;
            if (macro.Tags.Contains(TAG_SKIP_MACRO))
            {
                log.Warn($"宏[{macro.Id}]标记了{TAG_SKIP_MACRO},自动跳过，不切割。");
                log.Info($"End Cut. {aRet}");
                return aRet;
            }

            if (!Macro.Tags.HasTag("CUT_UPLOADED"))
            {
                // 后处理没上传，先上传再执行
                RDP.Process cutProcess = CuttingProcess;
                var cutSrc = NestWorkflow.Executor.CutRobot.GenerateRobotProgram(cutProcess);
                this.LogInfo($"生成切割后处理{cutSrc.Name},开始上传...");
                var bret = NestWorkflow.Executor.CutRobot.UploadScript(cutSrc);
                if (!bret)
                {
                    this.LogError($"切割后处理{cutSrc.Name}上传失败！停止切割。");
                    aRet = new ActivityResult(ActivityState.Failed, $"切割后处理{cutSrc.Name}上传失败！停止切割。");
                }
                else
                {
                    this.LogInfo($"切割后处理{cutSrc.Name},上传成功。");
                    Macro.Tags.Add("CUT_UPLOADED");
                    aRet = ActivityResult.Completed;
                }
            }
            if (!aRet.IsCompleted)
                return aRet;

            var ret = NestWorkflow.Executor.CutRobot.RunScript("RP_CUT", CancellationToken);
            //activityContext.Data
            Sleep();
            this.LogInfo($"End Cut. {ret}");

            //return ToActivityResult(ret);
            return ret ? ActivityResult.Completed : ActivityResult.Failed;
        }

        /// <summary>
        /// 执行Cut前触发的逻辑
        /// </summary>
        /// <param name="activityContext"></param>
        /// <exception cref="NotImplementedException"></exception>
        protected virtual async Task BeforeDoCutAsync(MacroContext activityContext)
        {

        }

        /// <summary>
        /// 得到切割路径的Process（可能包含n刀，n>1)
        /// </summary>
        /// <param name="nest"></param>
        /// <param name="macro"></param>
        /// <param name="cutIdx">表示从第几刀开始，默认为第0刀</param>
        /// <param name="enableFlyingStart">是否使用飞行起弧</param>
        /// <returns></returns>
        public Robim.Data.Process.Process GetCuttingProcess(Nest nest, Macro macro, int cutIdx = 0)
        {
            bool enableFlyingStart = NestWorkflow.EnableFlyingStart;
            MakeTestFlyStartProcess(macro.PlannedProcess);

            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_CUT";
            Robim.Data.Process.Process macroProcess = GetWorkProcess(macro).Clone();
            //DumpHelper.DumpMsg(macroProcess, $"macroProcess_{PartIndex + 1}_{MacroIndex + 1}.json");
            //零件
            int partIdx = CalcPartIndex(nest, macro);
            Part part = nest.Parts[partIdx];
            //宏的索引
            int macroIdx = 0;
            List<Macro> partMacros = CollectPartMacros(part);
            for (; macroIdx < partMacros.Count; macroIdx++)
            {
                if (partMacros[macroIdx].Id == macro.Id)
                {
                    break;
                }
            }
            //
            float profileRestLen = CalcPartLeftProfileDis(nest, partIdx);
            //切割前的推料值
            float preparePushVal = ExtractMacroPreparePushVal(macroProcess, 0);
            //零件左端值
            //float partLeftOriginDis = pushVal + profileRestLen;
            //上一个宏
            Macro preMacro = PartWorkflow.GetMacro(PartWorkflow.CurMacroIndex - 1);
            //是否是脱手宏
            List<Macro> profileMacros = new List<Macro>();
            for (int pidx = 0; pidx < NestWorkflow.Nest.Parts.Count; pidx++)
            {
                profileMacros.AddRange(CollectPartMacros(NestWorkflow.Nest.Parts[pidx]));
            }
            bool rightUnclamped = IsUnclamped();
            //第几个脱手宏
            int releaseHandNum = CalcReleaseHandMacroNo(profileMacros, macro, 0);
            //是否联动切割，没有分下发，任意一刀联动就算联动
            bool isCoordinateCut = false;
            for (int i = cutIdx; i < macroProcess.ProcessSequence.ProcessList.Count; i++)
            {
                var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[i];
                if (oneCutGroupProcess.ProcessSequence.Name.Contains("RP_GO_HOME"))
                {
                    continue;
                }
                //每一刀的推料范围
                double[] extRange = MacroCutExtRange(macro, i, 0);
                isCoordinateCut = Math.Abs(extRange[0] - extRange[1]) > 0.01;
                if (isCoordinateCut)
                {
                    //联动切割标志
                    //scriptProcess.AddTag("coord");
                    this.LogInfo($"联动切割推料轴范围:({extRange[0]}，{extRange[1]})，第{i + 1}刀，宏编号：{macro.SerialNumber},宏Id:{macro.Id}");
                    break;
                }
            }
            //推料次数
            int pushNum = MacroPushNum(macro);
            //板链标零
            int planteChainAxis = 0;
            if (isCoordinateCut && macro.Position != Macro.Types.Position.Right)
            {
                scriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = " CALL a_zero_demarcate_e2" } });
            }
            //重置切割完成标记
            scriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = " R[109]=0" } });
            //重置单步指令
            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(120, 0));
            //切割过程中检测压辊压空或者压过条件
            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(77, 1));
            //不联动 & 脱手宏
            if (!isCoordinateCut && rightUnclamped)
            {
                //使用OFFSET附加动作指令
                //scriptProcess.SetParam("use_offset", "0");
                scriptProcess.Paramters.Add(new RDC.Parameter() { Name = "use_offset", Value = "30" });
            }
            for (; cutIdx < macroProcess.ProcessSequence.ProcessList.Count; cutIdx++)
            {
                //每一刀
                var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[cutIdx];
                //第一刀的推料、靠近已经在前面的单步执行了
                int cutStartIdx = 1;
                if (cutIdx > 0)
                {
                    //后续每一刀也可能有推料、靠近，没有在流程中控制，直接写在了切割程序中了
                    cutStartIdx = 0;
                }
                //当前刀是否联动 1：联动 2：不联动
                bool? curtCutIsCoordSect = IsCoordCut(Macro, 0, cutIdx);
                bool? curtCutIsCoordAll = IsCoordCut(Macro, 0, null);
                bool? curtCutIsCoord = curtCutIsCoordAll;
                log.Info($"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]第[{cutIdx + 1}]刀是否联动={curtCutIsCoordSect},整体联动={curtCutIsCoord},判断联动={curtCutIsCoord}");
                if (curtCutIsCoord != null)
                {
                    if ((bool)curtCutIsCoord)
                    {
                        //标记当前刀为联动切割
                        foreach (var fabProcess in oneCutGroupProcess.ProcessSequence.ProcessList)
                        {
                            fabProcess.AddTag("coord");
                        }
                    }
                }
                for (; cutStartIdx < oneCutGroupProcess.ProcessSequence.ProcessList.Count; cutStartIdx++)
                {
                    Robim.Data.Process.Process fabProcess = oneCutGroupProcess.ProcessSequence.ProcessList[cutStartIdx];

                    // 处理飞行起弧
                    bool isFlyArc = ProcessFlyStart(oneCutGroupProcess, fabProcess, cutIdx, scriptProcess, enableFlyingStart);

                    if (fabProcess.ProcessCase == Robim.Data.Process.Process.ProcessOneofCase.ArmExecutePlan)
                    {
                        foreach (var armExecutionData in fabProcess.ArmExecutePlan.ArmExecutionData)
                        {
                            if (armExecutionData.Type == Robim.Data.Process.ArmExecutionData.Types.Type.Ptp)
                            {
                                if (oneCutGroupProcess.ProcessSequence.Name.Contains("RP_GO_HOME"))
                                {
                                    //可能是脱手宏、最后一刀回home, 保持外部轴不动
                                    for (int ptpIdx = 1; ptpIdx < armExecutionData.TargetPoint.Count; ptpIdx++)
                                    {
                                        var ptpPoint = armExecutionData.TargetPoint[ptpIdx];
                                        for (int ei = 0; ei < ptpPoint.ExternalAxis.Count; ei++)
                                        {
                                            ptpPoint.ExternalAxis[ei] = armExecutionData.TargetPoint[0].ExternalAxis[ei];
                                        }
                                    }
                                }
                                else if (curtCutIsCoord != true)
                                {

                                    double firstExtAxisVal = armExecutionData.TargetPoint.First().ExternalAxis[0];
                                    //double lastExtAxisVal = armExecutionData.TargetPoint.Last().ExternalAxis[0];
                                    double lastExtAxisVal = ExtractMacroPreparePushVal(fabProcess, 0);
                                    if (Math.Abs(firstExtAxisVal - lastExtAxisVal) > 0.001)
                                    {
                                        //推料前压辊控制
                                        //当前零件索引
                                        int curpartIdx = CalcPartIndex(NestWorkflow.Nest, macro);
                                        //上一次零件索引
                                        int prepartIdx = curpartIdx - 1;
                                        //上一次零件长度
                                        float prepartlen = 0;
                                        if (prepartIdx < 0)
                                        {
                                            prepartlen = 0;
                                        }
                                        else
                                        {
                                            prepartlen = NestWorkflow.Nest.Parts[prepartIdx].Length;
                                        }
                                        // 型材序号	1：第一个宏；2：不是第一个宏；3：最后一个宏
                                        int macroPosition = NestWorkflow.IsFirstMacro ? 1 : NestWorkflow.IsLastMacro ? 3 : 2;
                                        // 零件序号	1：左端宏；2：中间宏；3：右端宏
                                        int macroType = Macro.Position == Macro.Types.Position.Left ? 3 : Macro.Position == Macro.Types.Position.Mid ? 2 : 1;
                                        // 型材界面高度
                                        float profileHeight = (float)NestWorkflow.Nest.Profile.IdealHeight;
                                        // 型材界面宽度
                                        float profileWidth = (float)NestWorkflow.Nest.Profile.IdealWidth;
                                        //上一次的推料值
                                        float prePushVal = (float)firstExtAxisVal;
                                        //当前推料轴值
                                        double pushAxisVal = (float)lastExtAxisVal;
                                        //
                                        //List<Macro> profileMacros = new List<Macro>();
                                        //for (int pidx = 0; pidx < NestWorkflow.Nest.Parts.Count; pidx++)
                                        //{
                                        //    profileMacros.AddRange(CollectPartMacros(NestWorkflow.Nest.Parts[pidx]));
                                        //}
                                        //是否是脱手宏
                                        //bool rightUnclamped = pushAxisVal >= RELEASE_HAND_PUSH_VAL;
                                        //第几个脱手宏
                                        //int releaseHandNum = CalcReleaseHandMacroNo(profileMacros, macro, 0);
                                        this.LogInfo($"多刀间推料，第{cutIdx + 1}刀，上一次推料值:{prePushVal}，当前推料值：{lastExtAxisVal}, 是否是脱手宏={rightUnclamped}，第{releaseHandNum}个脱手宏");
                                        int hole = MacroHoleType(macro);
                                        int preHole = preMacro == null ? 0 : MacroHoleType(preMacro);
                                        //if (macro.Position == Macro.Types.Position.Mid)
                                        //{
                                        //    hole = HOLE_MACRO.Contains(macro.SerialNumber) ? 1 : 2;
                                        //}
                                        //if (preMacro != null && preMacro.Position == Macro.Types.Position.Mid)
                                        //{
                                        //    preHole = HOLE_MACRO.Contains(preMacro.SerialNumber) ? 1 : 2;
                                        //}
                                        // 是否脱手切割,1：脱手；2：非脱手
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(113, rightUnclamped ? 1 : 2));
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(143, releaseHandNum));
                                        //上一次的推料值
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(144, prePushVal));
                                        // 型材序号	1：第一个宏；2：不是第一个宏；3：最后一个宏
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(114, macroPosition));
                                        // 零件序号	1：左端宏；2：中间宏；3：右端宏
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(115, macroType));
                                        //是否是穿孔
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(145, hole));
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(155, preHole));
                                        // 型材界面高度
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(117, profileHeight));
                                        // 型材界面宽度
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(118, profileWidth));
                                        //上一次零件长度
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(140, prepartlen));
                                        //当前是第几刀
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(148, cutIdx + 1));
                                        //小车是否超进料压辊
                                        bool? carOverInVerticalRoller = CarOverInVerticalRoller(macro, cutIdx);
                                        if (carOverInVerticalRoller != null)
                                        {
                                            //1:小车超进料压辊 2：不超压辊
                                            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(119, (bool)carOverInVerticalRoller ? 1 : 2));
                                        }
                                        if (curtCutIsCoord != null)
                                        {
                                            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(132, (bool)curtCutIsCoord ? 1 : 2));
                                        }
                                        //推料次数
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(162, pushNum));

                                        // 只有在非联动切割情况下才控制压辊
                                        // https://applink.feishu.cn/client/message/link/open?token=Ami6T100CYABabfDwG3CTOA%3D
                                        if (isCoordinateCut)
                                        {
                                            log.Warn($"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]第[{cutIdx + 1}]刀为联动切割，不差插入推料前压辊控制。");
                                        }
                                        else
                                        {
                                            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = $" CALL a_air_cylider_judgment_f" } });
                                        }

                                        //推料
                                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = $" R[110] = {Math.Round(lastExtAxisVal, 2)}" } });
                                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = $" R[116] = {Math.Round(lastExtAxisVal, 2)}" } });
                                        //小车是否安全
                                        bool? carSafe = CarCutEdgeDistanceSafe(macro);
                                        if (carSafe != null)
                                        {
                                            //1:不安全(脱手) 2：安全
                                            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(134, (bool)carSafe ? 2 : 1));
                                        }
                                        //上一个推料轴值
                                        scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(156, prePushVal));
                                        //上一个宏的切割方式，1：小车夹持 2：小车脱手 3：板链输送
                                        //存在上一个宏 & 当前宏的小车不安全
                                        bool? preCarOverInVerticalRoller = null;
                                        bool? preCarSafe = null;
                                        if (preMacro == null)
                                        {
                                            if (cutIdx > 0)
                                            {
                                                //当前宏的上一刀
                                                //小车是否超进料压辊
                                                preCarOverInVerticalRoller = CarOverInVerticalRoller(macro, cutIdx - 1);
                                                //小车夹爪和宏的距离是否安全
                                                preCarSafe = CarCutEdgeDistanceSafe(macro, 0);
                                            }
                                        }
                                        else
                                        {
                                            if (cutIdx > 0)
                                            {
                                                //当前宏的上一刀
                                                //小车是否超进料压辊
                                                preCarOverInVerticalRoller = CarOverInVerticalRoller(macro, cutIdx - 1);
                                                //小车夹爪和宏的距离是否安全
                                                preCarSafe = CarCutEdgeDistanceSafe(macro, 0);
                                            }
                                            else
                                            {
                                                //上一个宏
                                                //小车是否超进料压辊
                                                preCarOverInVerticalRoller = CarOverInVerticalRoller(preMacro, null);
                                                //小车夹爪和宏的距离是否安全
                                                preCarSafe = CarCutEdgeDistanceSafe(preMacro);
                                            }
                                        }
                                        //上一个宏|刀的切割方式
                                        if (preCarOverInVerticalRoller != null && preCarSafe != null)
                                        {
                                            CutType preCutType = CutType.CarClamp;
                                            if (preCarOverInVerticalRoller == false)
                                            {
                                                preCutType = CutType.CarClamp;
                                            }
                                            else
                                            {
                                                if (preCarSafe == true)
                                                {
                                                    preCutType = CutType.CarClamp;
                                                }
                                                else
                                                {
                                                    preCutType = CutType.CarUnClamp;
                                                }
                                            }
                                            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(157, (int)preCutType));
                                        }

                                        // 如果是脱手宏，在推料之前先回home，推完再从home回来
                                        if (rightUnclamped)
                                        {
                                            TargetPoint firstTargetPoint = fabProcess.GetFirstTargetPoint();
                                            DumpMsg(fabProcess, "fabProcess.json");
                                            if (firstTargetPoint == null)
                                            {
                                                log.Error($"多刀间推料，无法获取第一个目标点，宏编号：{macro.SerialNumber},宏Id:{macro.Id}");
                                                continue;
                                            }
                                            var fromHomeProc = GetPlannedPtpProcess(firstTargetPoint, Robim.Device.Robot.RobotPlannerCfg.StartJointState, "RP_HOME_TO_TARG").Result;
                                            DumpMsg(fromHomeProc, "fromHomeProc.json");

                                            if (fromHomeProc == null)
                                            {
                                                log.Error($"多刀间推料，计算HOME点到目标点失败，宏编号：{macro.SerialNumber},宏Id:{macro.Id}");
                                                continue;
                                            }
                                            var toHomeProc = fromHomeProc.Clone();
                                            toHomeProc.ProcessSequence.Name = "RP_TARG_TO_HOME";
                                            toHomeProc.InplaceReverse(true);
                                            DumpMsg(toHomeProc, "toHomeProc.json");
                                            scriptProcess.ProcessSequence.ProcessList.Add(toHomeProc);
                                            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = " CALL a_pushmacro" } });
                                            scriptProcess.ProcessSequence.ProcessList.Add(fromHomeProc);
                                        }
                                        else
                                        {
                                            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = " CALL a_pushmacro" } });
                                        }

                                        ////推料到开弧点的外部轴位置
                                        //TargetPoint firstPtpPoint = armExecutionData.TargetPoint[0];
                                        //TargetPoint pushPtpPoint = firstPtpPoint.Clone();
                                        //pushPtpPoint.Cnt = 0;
                                        //pushPtpPoint.ExternalAxis[0] = pushAxisVal;
                                        //scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process()
                                        //{
                                        //    ArmExecutePlan = new ProcArmExecutePlan()
                                        //    {
                                        //        ArmExecutionData = {
                                        //            new ArmExecutionData
                                        //            {
                                        //                TargetPoint = { pushPtpPoint },
                                        //                Type = ArmExecutionData.Types.Type.Ptp,
                                        //            }
                                        //        }
                                        //    }
                                        //});
                                        ////靠近时外部轴不动
                                        //foreach (var targetPoint in armExecutionData.TargetPoint)
                                        //{
                                        //    targetPoint.ExternalAxis[0] = pushAxisVal;    
                                        //}
                                        //if (fabProcess.ArmExecutePlan.ArmExecutionData.Count > 1)
                                        //{
                                        //    if (fabProcess.ArmExecutePlan.ArmExecutionData[1].Type == ArmExecutionData.Types.Type.Line)
                                        //    {
                                        //        ArmExecutionData approchLineData = fabProcess.ArmExecutePlan.ArmExecutionData[1];
                                        //        foreach (var p in approchLineData.TargetPoint)
                                        //        {
                                        //            p.ExternalAxis[0] = pushAxisVal;
                                        //        }
                                        //    }
                                        //}

                                        // 只有在非联动切割情况下才控制压辊
                                        // https://applink.feishu.cn/client/message/link/open?token=Ami6T100CYABabfDwG3CTOA%3D
                                        if (isCoordinateCut)
                                        {
                                            log.Warn($"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]第[{cutIdx + 1}]刀为联动切割，不差插入推料后压辊控制。");
                                        }
                                        else
                                        {
                                            //推料后压辊控制
                                            int inVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
                                            int inHorizontalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
                                            int outVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
                                            int outHorizontalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
                                            //推料值
                                            float pushVal = (float)lastExtAxisVal;
                                            //零件左端值
                                            float partLeftOriginDis = pushVal + profileRestLen;
                                            //零件左端是否超过出料水平压辊
                                            if (partLeftOriginDis > NestWorkflow.LocalConfig.OutHorizontalRollerPosUppper)
                                            {
                                                //宏是否和水平压辊干涉
                                                outHorizontalSignal = RollerIntersectMacro(macro, new double[] { NestWorkflow.LocalConfig.OutHorizontalRollerPosLower, NestWorkflow.LocalConfig.OutHorizontalRollerPosUppper }) ? ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
                                            }
                                            else
                                            {
                                                outHorizontalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
                                            }
                                            //零件左端是否超过出料垂直压辊
                                            if (partLeftOriginDis > NestWorkflow.LocalConfig.OutVerticalRollerPosUpper)
                                            {
                                                //outVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
                                                //宏是否和垂直压辊干涉
                                                outVerticalSignal = RollerIntersectMacro(macro, new double[] { NestWorkflow.LocalConfig.OutVerticalRollerPosLower, NestWorkflow.LocalConfig.OutVerticalRollerPosUpper }) ? ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
                                            }
                                            else
                                            {
                                                outVerticalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
                                            }
                                            //脱手宏，开进料垂直、水平压辊
                                            inVerticalSignal = rightUnclamped ? ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
                                            inHorizontalSignal = rightUnclamped ? ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
                                            //中远B，小车是否超进料压辊
                                            bool? carOverInRoller = CarOverInVerticalRoller(Macro, cutIdx);
                                            if (carOverInRoller != null)
                                            {
                                                inVerticalSignal = carOverInRoller == true ? ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
                                                inHorizontalSignal = inVerticalSignal;
                                            }
                                            //scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = $" R[8] = 2" } });
                                            // 进料口垂直压辊  1：打开、2：关闭
                                            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(6, inVerticalSignal));
                                            // 进料口水平压辊
                                            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(7, inHorizontalSignal));
                                            // 出料口垂直压辊
                                            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(8, outVerticalSignal));
                                            // 出料口水平压辊
                                            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(9, outHorizontalSignal));
                                            // 执行后处理
                                            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = $" CALL a_air_cylider_judgment_q" } });
                                        }
                                    }
                                }
                                //最后一个ptp精确到达
                                //TODO 结合下一段指令综合判断
                                foreach (var targetPoint in armExecutionData.TargetPoint)
                                {
                                    //默认给100
                                    if (targetPoint.Cnt <= 0)
                                    {
                                        targetPoint.Cnt = 100;
                                    }
                                }
                                armExecutionData.TargetPoint.Last().Cnt = 0;
                            }
                        }
                    }
                    //else if (fabProcess.ProcessCase == Robim.Data.Process.Process.ProcessOneofCase.ToolOperation && fabProcess.ToolOperation.Name == "Open_Cutting")
                    else if (fabProcess.ProcessCase == Robim.Data.Process.Process.ProcessOneofCase.ToolOperation
                        //&& fabProcess.ToolOperation.Value == 1
                        && fabProcess.ToolOperation.Name == "Open_Cutting") 
                    {
                        if (fabProcess.ToolOperation.Value == 1)
                        {
                            if (!isFlyArc)// 不使用飞行起弧时，插入开弧指令
                            {
                                scriptProcess.AddCustomCommand("CALL A_OPEN_CUTTING");
                            }
                            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(151, cutIdx));
                        }
                        else
                        {
                            scriptProcess.AddCustomCommand("CALL A_CLOSE_CUTTING");
                        }
                    }

                    if (oneCutGroupProcess.ProcessSequence.Name.Contains("RP_GO_HOME"))
                    {

                    }


                    scriptProcess.ProcessSequence.ProcessList.Add(fabProcess);
                }
            }
            if (partIdx >= nest.Parts.Count - 1 && macroIdx >= partMacros.Count - 1)
            {
                //scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = " PR[50]=LPOS" } });
                //scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = " PR[GP1:50,3]=PR[GP1:50,3] + 100" } });
                //scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = " L PR[50] 100mm/sec CNT100" } });
                //scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = " CALL RP_HOME" } });
            }
            //重置检测压辊压空或者压过条件
            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(77, 0));
            //重置脱手宏偏移
            scriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = "PR[30]=LPOS - LPOS" } });
            //堆站记数
            scriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = "R[152]=R[152] + 1" } });
            //最后一个宏，添加切割完成标记
            if (NestWorkflow.IsLastMacro)
            {
                scriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = "R[109]=1" } });
            }

            // 加一个判断下一个是脱手宏的时候，前一个宏切割完得让机器人回home，不加这里会触发的聂那边的保护卡在那
            var nextMacro = NextMacro;
            bool? nextCarSafe = CarCutEdgeDistanceSafe(nextMacro);  //小车是否安全
            //if (IsUnclamped(nextMacro))
            if (false == nextCarSafe)
            {
                log.Warn($"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]下一个宏是脱手宏(小车不安全)，切割完后需要插入移动到home点指令");
                var startJoints = WorkProcess.GetSimulationLastJointState();
                //var pushScript = GeneratePushScript(macro);
                // 推料最后外部轴值
                var extAxisLast = ExtractLastLinePushVal(WorkProcess, 0);
                var extAxisFirst = ExtractMacroPreparePushVal(WorkProcess, 0);
                if (startJoints != null)
                {
                    startJoints = startJoints.RadiansToDegrees();   // 仿真数据是弧度和米，需要转换为度和毫米再规划
                    var targetP2p = new RDP.ProcArmP2P(Robim.Device.Robot.RobotPlannerCfg.StartJointState);
                    var extAxis = startJoints.Position.Last();
                    //var extAxis2 = pushScript.PushVal;
                    startJoints.Position[startJoints.Position.Count - 1] = extAxisLast; // 起始点外部轴值修改为推料最后的外部轴值
                    targetP2p.Positions[targetP2p.Positions.Count - 1] = extAxisLast;   // 目标外部轴值和起始点保持一致
                    string startJointsStr = $"[{string.Join(", ", startJoints.Position.Select(x => x.ToString("F2")))}]";
                    string targetJointsStr = $"[{string.Join(", ", targetP2p.Positions.Select(x => x.ToString("F2")))}]";
                    log.Debug($"当前宏最后位置回Home外部轴值为:Target:[{extAxisFirst:F2},{extAxisLast:F2}],仿真{extAxis:F2}, 执行从{startJointsStr} 到 {targetJointsStr}");
                    var goHomeProc = GetPlannedPtpProcess(targetP2p, startJoints, "RP_GO_HOME").Result;
                    if (null == goHomeProc)
                    {
                        log.Error($"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]回HOME点规划失败！");
                        //throw new Exception("计算回HOME点失败");
                    }
                    scriptProcess.AddProc(goHomeProc);
                }
                else
                {
                    log.Error($"零件[{PartIndex + 1}]宏[{MacroIndex + 1}]下一个宏是脱手宏，但无法获取其开始关节状态，无法插入回HOME点指令");
                }
            }

            //开弧检测
            // 只有不飞行起弧的后处理才加这个
            if (!IsFlyArc())
            {
                OpenCutMonitor(scriptProcess);
            }
            else
            {
                // 飞行起弧增加两个标签
                // https://roboticplus.feishu.cn/wiki/MdF3w2tn3i917MkzpG4cVeCXnne
                scriptProcess.AddCustomCommand("LBL[1]");
                scriptProcess.AddCustomCommand("LBL[2]");
            }

            //组掩码
            string groupMask = "1,*,*,*,*";
            if (isCoordinateCut)
            {
                if (macro.Position == Macro.Types.Position.Right)
                {
                    groupMask = "1,*,1,*,*";
                }
                else
                {
                    //计算板链的轴值
                    CalcPlateChainAxis(scriptProcess, 0);
                    //脱手宏
                    if (rightUnclamped)
                    {
                        groupMask = "1,1,*,*,*";
                    }
                    else
                    {
                        groupMask = "1,1,1,*,*";
                    }
                }
            }
            //else if (pushNum > 1)
            //{
            //    groupMask = "1,*,1,*,*";
            //}
            //scriptProcess.SetParam("group_mask", groupMask);
            scriptProcess.Paramters.Add(new RDC.Parameter() { Name = "group_mask", Value = groupMask });
            DumpMsg(scriptProcess, $"cut_script_process_{macro.Id}.json", true);
            scriptProcess.SetParam("low_speed", 0.5);
            return scriptProcess;
        }

        /// <summary>
        /// 判断Process是否是飞行起弧的Process
        /// 包含直接标记了IsFlyArc参数的Process或者其子Process中有标记了IsFlyArc参数的Process
        /// </summary>
        /// <param name="proc"></param>
        /// <returns></returns>
        public static bool IsFlyArc(RDP.Process? proc)
        {
            const string IsFlyArcParamName = "IsFlyArc";

            if (proc == null)
                return false;
            if (proc.GetParam<bool>(IsFlyArcParamName) == true)
                return true;

            // 这个ForEach不会包含ProcessSequence，后面完善一下设计
            //proc.ForEach((RDP.Process subProc, ProcessSequence seq, int index) =>
            //{
            //    if (subProc.GetParam<bool>(IsFlyArcParamName) == true)
            //    {
            //        return true;
            //    }
            //    return true;
            //});

            if(proc.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence)
            {
                foreach(var subProcL2 in proc.ProcessSequence.ProcessList)
                {
                    if (subProcL2.GetParam<bool>(IsFlyArcParamName) == true)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool IsFlyArc(Macro macro)
        {
            var proc = GetWorkProcess(macro);
            return IsFlyArc(proc);
        }

        public bool IsFlyArc()
        {
            if(!NestWorkflow.EnableFlyingStart)
            {
                return false;
            }
            return IsFlyArc(Macro);
        }

        /// <summary>
        /// 处理飞行起弧
        /// </summary>
        /// <param name="oneCutGroupProcess"></param>
        /// <param name="fabProcess"></param>
        /// <param name="cutIdx"></param>
        /// <param name="scriptProcess"></param>
        /// <param name="enableFlyingStart"></param>
        /// <returns>是否飞行起弧</returns>
        bool ProcessFlyStart(RDP.Process oneCutGroupProcess, RDP.Process fabProcess, int cutIdx, RDP.Process scriptProcess, bool enableFlyingStart = false)
        {
            if (!enableFlyingStart)
            {
                fabProcess.RemoveTag("fly_start_slow_point");
                return false;
            }
            else
            {
                if (IsFlyArc(oneCutGroupProcess))
                {
                    var slow_speed_ratio = oneCutGroupProcess.GetParam<double>("slow_speed_ratio", 0.5);
                    if (fabProcess.HasTag("On_Near"))
                    {
                        fabProcess.AddTag("fly_start_slow_point");
                        fabProcess.SetParam("slow_speed_ratio", slow_speed_ratio);
                    }
                }
                else
                {
                    return false;
                }
            }

            if (fabProcess.ProcessCase == Robim.Data.Process.Process.ProcessOneofCase.ToolOperation
                && fabProcess.ToolOperation.Value == 1
                && fabProcess.ToolOperation.Name == "FlyArc")
            {
                //scriptProcess.AddCustomCommand("--ch:调用飞行切割起弧子程序");
                scriptProcess.AddCustomCommand("CALL A_OPEN_CUTTING_FIYING");
                scriptProcess.AddProc(RDP.ProcessExtension.CreateProcSetVar(151, cutIdx));
                scriptProcess.AddCustomCommand("IF(R[127] = 1) THEN");  // 引导弧失败标志
                scriptProcess.AddCustomCommand("R[160] = 10");  // 上位机全局功能码
                scriptProcess.AddCustomCommand("JMP LBL[1]");
                scriptProcess.AddCustomCommand("ENDIF");
            }

            if (fabProcess.ProcessCase == Robim.Data.Process.Process.ProcessOneofCase.ArmExecutePlan)
            {
                foreach (var armExecutionData in fabProcess.ArmExecutePlan.ArmExecutionData)
                {
                    if (armExecutionData.Type == ArmExecutionData.Types.Type.Line)
                    {
                        //飞行起弧，插入开弧指令
                    }
                }
            }

            return true;
        }

        RDP.Process MakeTestFlyStartProcess(RDP.Process proc)
        {
            //DumpHelper.DumpMsg()
            DumpHelper.DumpMsg(Macro.Process, $"Process_{PartIndex + 1}_{MacroIndex + 1}.json", false);
            DumpHelper.DumpMsg(Macro.PlannedProcess, $"PlannedProcess_{PartIndex + 1}_{MacroIndex + 1}.json", false);
            DumpHelper.DumpMsg(Macro.AdjustedProcess, $"AdjustedProcess_{PartIndex + 1}_{MacroIndex + 1}.json", false);
            return proc;

            var proc1 = proc.ProcessSequence.ProcessList[0];


            for (int i = 0; i < proc1.ProcessSequence.ProcessList.Count; i++)
            {
                var subProc = proc1.ProcessSequence.ProcessList[i];

                //if(subProc.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
                

                if (0 == i)
                {
                    var armExes = subProc?.ArmExecutePlan?.ArmExecutionData;
                    // 第一段是安全线
                    subProc?.AddTag("Safe");
                    for (int j = 0; j < armExes?.Count; j++)
                    {
                        var armExe = armExes[i];
                    }
                }

                // Open_Cutting
                if (1 == i)
                {
                }
                if (2 == i)
                {
                    // 第2段是引弧
                    subProc?.AddTag("Lead");
                    var armExes = subProc?.ArmExecutePlan?.ArmExecutionData;

                    var armExe1 = armExes[0];
                    var armExe2 = armExe1.Clone();

                }
                if (3 == i)
                {
                    // 第2段是引弧
                    subProc?.AddTag("Slow");
                    var armExes = subProc?.ArmExecutePlan?.ArmExecutionData;
                    var armExe1 = armExes[0];
                    if (false)
                    {
                        var armExe2 = armExe1.Clone();
                        var removeCount = Math.Min(3, armExe1.TargetPoint.Count);
                        for (int k = 0; k < removeCount; k++)
                        {
                            armExe1.TargetPoint.RemoveAt(0);
                        }
                        var keep = armExe2.TargetPoint.Take(3).Select(p => p.Clone()).ToList();
                        armExe2.TargetPoint.Clear();
                        armExe2.TargetPoint.Add(keep);

                        // 包装成新的Process
                        var newProc = new RDP.Process
                        {
                            ArmExecutePlan = new ProcArmExecutePlan()
                        };
                        newProc.ArmExecutePlan.ArmExecutionData.Add(armExe2);

                        // 如需继承tag可加
                        newProc.Tags.AddRange(subProc.Tags);

                        // 插入到subProc前面
                        proc1.ProcessSequence.ProcessList.Insert(i, newProc);

                        // 跳过刚插入的newProc，继续处理原subProc
                        i++;
                    }
                }



            }

            return proc;
        }

        /// <summary>
        /// 宏的推料次数
        /// </summary>
        /// <param name="macro"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        private int MacroPushNum(Macro macro)
        {
            int pushNum = 1;
            RDP.Process macroProcess = GetWorkProcess(macro).Clone();
            //所有刀，排除回home
            List<RDP.Process> allCutProcess = new List<RDP.Process>();
            for (int i = 0; i < macroProcess.ProcessSequence.ProcessList.Count; i++)
            {
                var currentCutGroupProcess = macroProcess.ProcessSequence.ProcessList[i];
                if (currentCutGroupProcess.ProcessSequence.Name.Contains("RP_GO_HOME"))
                {
                    continue;
                }
                allCutProcess.Add(currentCutGroupProcess);
            }
            //判断多刀间外部轴是否变化
            if (allCutProcess.Count <= 1)
            {
                return pushNum;
            }
            RDP.Process preProcess = allCutProcess[0];
            float prePushVal = ExtractMacroPreparePushVal(preProcess, 0);
            for (int i = 1; i < allCutProcess.Count; i++)
            {
                RDP.Process currentProcess = allCutProcess[i];
                float currentPushVal = ExtractMacroPreparePushVal(currentProcess, 0);
                if (Math.Abs(currentPushVal - prePushVal) > 0.001)
                {
                    pushNum++;
                }
                prePushVal = currentPushVal;
            }
            return pushNum;
        }

        /// <summary>
        /// 添加开弧检测指令
        /// </summary>
        /// <param name="scriptProcess"></param>
        protected virtual void OpenCutMonitor(RDP.Process scriptProcess)
        {

        }

        private void CalcPlateChainAxis(RDP.Process scriptProcess, double planChainInitVal)
        {
            //提取第一个点的推料值
            double firtPushExtVal = FirstPushValInCut(scriptProcess);
            //计算推料轴和板链轴的差值
            double offsetVal = planChainInitVal - firtPushExtVal;
            //
            OffsetPlateChainAxis(scriptProcess, offsetVal);
        }

        private double FirstPushValInCut(RDP.Process scriptProcess)
        {
            foreach (var process in scriptProcess.ProcessSequence.ProcessList)
            {
                if (process.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence)
                {
                    FirstPushValInCut(process);
                }
                else if (process.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
                {
                    foreach (var armExecutionData in process.ArmExecutePlan.ArmExecutionData)
                    {
                        foreach (var targetPoint in armExecutionData.TargetPoint)
                        {
                            return targetPoint.ExternalAxis[0];
                        }
                    }
                }
            }
            throw new Exception("计算板链轴值失败，未提取到推料值");
        }

        /// <summary>
        /// 根据推料值偏移计算板链值
        /// </summary>
        /// <param name="scriptProcess"></param>
        /// <param name="offsetVal"></param>
        private void OffsetPlateChainAxis(RDP.Process scriptProcess, double offsetVal)
        {
            foreach (var process in scriptProcess.ProcessSequence.ProcessList)
            {
                if (process.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence)
                {
                    OffsetPlateChainAxis(process, offsetVal);
                }
                else if (process.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
                {
                    foreach (var armExecutionData in process.ArmExecutePlan.ArmExecutionData)
                    {
                        foreach (var targetPoint in armExecutionData.TargetPoint)
                        {
                            double chainVal = targetPoint.ExternalAxis[0] + offsetVal;
                            if (targetPoint.ExternalAxis.Count < 2)
                            {
                                targetPoint.ExternalAxis.Add(chainVal);
                            }
                            else
                            {
                                targetPoint.ExternalAxis[1] = chainVal;
                            }
                        }
                    }
                }
            }
        }


        /// <summary>
        /// 生成MacroPosition
        /// </summary>
        /// <returns></returns>
        public WorkflowConfig.Types.MacroPosition GetMacroPosition()
        {
            WorkflowConfig.Types.MacroPosition flags = WorkflowConfig.Types.MacroPosition.None;
            if (NestWorkflow.IsFirstMacro)
            {
                flags |= WorkflowConfig.Types.MacroPosition.First;
            }
            if (NestWorkflow.IsLastMacro)
            {
                flags |= WorkflowConfig.Types.MacroPosition.Last;
            }
            if (Macro.Position == Macro.Types.Position.Left)
            {
                flags |= WorkflowConfig.Types.MacroPosition.Left;
            }
            else if (Macro.Position == Macro.Types.Position.Mid)
            {
                flags |= WorkflowConfig.Types.MacroPosition.Mid;
            }
            else if (Macro.Position == Macro.Types.Position.Right)
            {
                flags |= WorkflowConfig.Types.MacroPosition.Right;
            }

            if (IsUnclamped())
            {
                flags |= WorkflowConfig.Types.MacroPosition.UnClamped;
            }
            return flags;
        }


        /// <summary>
        /// 移位切割
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> ShiftCutting(MacroContext activityContext)
        {
            const float SHIFT_VAL = 10;
            float shiftVal = SHIFT_VAL;
            if (activityContext?.HasParam("SHIFT_VAL") == true)
            {
                shiftVal = activityContext.GetParam<float>("SHIFT_VAL");
            }

            DumpHelper.DumpMsg(Macro.PlannedProcess, $"ShiftCutting_Before.json");

            Nest.ForEachPart((Part part, int partIndex) =>
            {
                part.ForEachMacro((Macro macro, int macroIndex) =>
                {
                    RDP.Process? process = null;
                    process = macro.PlannedProcess;
                    log.Debug($"移位切割补偿宏[{partIndex + 1}][{macroIndex + 1}], id={macro?.Id}");
                    DumpHelper.DumpMsg(process, $"ShiftCutting_Before_{partIndex + 1}_{macroIndex + 1}.json", true);

                    process.ForEach<RDP.ProcArmExecutePlan>((armExecutePlan) =>
                    {
                        for (int i = 0; i < armExecutePlan.ArmExecutionData.Count; i++)
                        {
                            var armExecuteData = armExecutePlan.ArmExecutionData[i];
                            foreach (var targetPoint in armExecuteData.TargetPoint)
                            {
                                targetPoint.ExternalAxis[0] += shiftVal;

                                //if (armExecuteData.Type == ArmExecutionData.Types.Type.Line)
                                //{
                                //    targetPoint.Pose.Position.X += shiftVal;
                                //}
                            }
                        }
                        return true;
                    });

                    DumpHelper.DumpMsg(process, $"ShiftCutting_After_{partIndex + 1}_{macroIndex + 1}.json", true);
                });
            });

            DumpHelper.DumpMsg(Macro.PlannedProcess, $"ShiftCutting_After.json");

            return await Task.FromResult(ActivityResult.Completed);
        }


        /// <summary>
        /// 整个宏的完整切割步骤
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> FullMacroCut(MacroContext activityContext)
        {
#if false
            this.LogInfo("Start FullMacroCut.");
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
            this.LogDebug($"End Push {ar}");
            if (ar != Executor.ResultOk)
            {
                return ActivityResult.Failed;
            }
            //靠近
            this.LogDebug($"Start Approach");
            ar = activityContext.Executor.DoProcess(procApproach);
            this.LogDebug($"End Approach {ar}");
            if (ar != Executor.ResultOk)
            {
                return ActivityResult.Failed;
            }
            //切割
            this.LogDebug($"Start Cut []");
            ar = activityContext.Executor.DoProcess(procCut);
            this.LogDebug($"End Cut [] {ar}");
            if (ar != Executor.ResultOk)
            {
                return ActivityResult.Failed;
            }

            //activityContext.Data.PlannedProcess.ProcessSequence.Name = "RP_FullMacroCut";
            //Robim.Data.Process.ActionResult ret = activityContext.Executor.DoProcess(activityContext.Data.PlannedProcess);

            //activityContext.Data
            Sleep();
            this.LogInfo("End FullMacroCut.");
#endif
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 零件下料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> UnloadPart(MacroContext activityContext)
        {
            this.LogInfo($"start -----------------零件下料..MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            if (PartWorkflow.IsLastMacro)
            {
                // 触发零件线体节拍切割完成消息
                NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ProductionLineEvent.EndCutting);

                // WebCam消息
                if (PartWorkflow.State != ActivityState.AllCompleted)
                {
                    PartWorkflow.State = ActivityState.AllCompleted;
                }
                NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ActivityEvent.AllCompleted);

                // 触发零件开始下料消息
                NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ProductionLineEvent.StartUnloading);

                // 记录已经加工的零件信息，供切割查重使用
                CheckAndRecordIfFirstSeen(Part?.Id, "Dump/Execution/processed_part_records.txt", true);
            }

            Macro macro = activityContext.Data;
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_PART_UNLOAD";
            Robim.Data.Process.Process macroProcess = WorkProcess;
            //零件
            int partIdx = CalcPartIndex(NestWorkflow.Nest, macro);
            Part part = NestWorkflow.Nest.Parts[partIdx];
            //宏的索引
            int macroIdx = 0;
            List<Macro> partMacros = CollectPartMacros(part);
            for (; macroIdx < partMacros.Count; macroIdx++)
            {
                if (partMacros[macroIdx].Id == macro.Id)
                {
                    break;
                }
            }
            //余料长度
            //float profileRestLen = CalcProfileRestLen(NestWorkflow.Nest, partIdx);
            //推料值
            float pushVal = ExtractMacroMaxPushVal(macroProcess, 0);
            //零件左端值
            //float partLeftOriginDis = pushVal + profileRestLen;
            //同步执行零件出料
            //bool unloadPart = false;
            if (macroIdx >= partMacros.Count - 1)
            {
                float partlen = NestWorkflow.Nest.Parts[partIdx].Length;
                //bool partTranslate = partLeftOriginDis - OUT_ROLLER_HORIZONTAL_DIS_ARR[0] >= partlen * 0.5;
                bool partTranslate = true;
                //设置零件长度
                //scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = $" R[141] = {Math.Round(partlen, 3).ToString("F3")}" } });
                //同步运行下料程序
                //scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = " RUN A_Job_Transfer" } });
                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process()
                {
                    ExecuteSrc = new RDP.ProcExecuteSrc()
                    {
                        Src = new RDP.SrcFile()
                        {
                            Name = scriptProcess.ProcessSequence.Name,
                            Content = new ProfileCutPartDischargeScript()
                            {
                                ProgName = scriptProcess.ProcessSequence.Name,
                                PartLen = partlen,
                                IsLastMacro = NestWorkflow.IsLastMacro,
                                Translate = partTranslate,
                            }.Print().ToString()
                        }
                    }
                });
            }
            Sleep();
            if (PartWorkflow.IsLastMacro)
            {
                //当前Nest是否是工单最后一个Nest
                var isLastNestAndPart = this.NestWorkflow.Nest.IsLastNest && NestWorkflow.IsLastPart;

                Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
                if (ret.Ret != ErrorCode.Ok)
                {
                    return ToActivityResult(ret);
                }
                // TODO: 这里给PLC写零件下料信息
                var aret = await WriteUnloadPartToPlc(activityContext);
                if (!aret.IsCompleted)
                {
                    ret = ToActionResult(aret);
                }

                this.LogInfo($"End 零件下料--------------. {ret}");
                return ToActivityResult(ret);
            }

            // 如果是最后一个零件
            if (NestWorkflow.IsLastPart)
            {
                // 中远B余料废料不走出料逻辑，所以最后一个零件出料后直接设置状态为型材全部完成
                if (NestWorkflow.Config.ProjectNamespace == "ZhongYuan_b")
                {
                    // 余料长度
                    float restLen = Nest.Profile.ActualLength - Nest.Profile.UsedLength;
                    if (restLen < 500)  // 废料
                    {
                        this.LogInfo($"余料为废料不需要下料，余料长度:{restLen:F2}.整根型材加工完成。");
                        NestWorkflow.State = ActivityState.AllCompleted;
                        NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
                    }
                }
            }

            this.LogInfo($"End 零件下料-不需要下料--------------");
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 写零件下料信息到plc
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> WriteUnloadPartToPlc(MacroContext activityContext)
        {
            ActionResult ret = new ActionResult { Ret = ErrorCode.Ok };
            //当前Nest是否是工单最后一个Nest
            var isLastNestAndPart = this.NestWorkflow.Nest.IsLastNest && NestWorkflow.IsLastPart;
            var plc = activityContext.Executor.DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            if (plc != null)
            {
                bool retTemp = false;
                this.LogInfo($"零件切割完成，准备把零件信息写入PLC");
                retTemp = plc.WriteBlankPartDataToPlc(NestWorkflow.Nest, NestWorkflow.CurPartIndex, isLastNestAndPart);
                if (retTemp == true)
                {
                    this.LogInfo($"零件切割完成，零件信息写入PLC完成");
                }
                else
                {
                    ret = new ActionResult { Ret = ErrorCode.Error, Info = $"零件切割完成，零件信息写入PLC失败" };
                }
            }
            else
            {
                ret = new ActionResult { Ret = ErrorCode.Error, Info = $"零件下料，plc设备为null" };
            }
            return ToActivityResult(ret);
        }

        /// <summary>
        /// 型材下料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> UnloadProfile(MacroContext activityContext)
        {
            this.LogInfo($"Start -----------------------型材下料..MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            Macro macro = activityContext.Data;
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_PROFILE_UNLOAD";
            Robim.Data.Process.Process macroProcess = WorkProcess;
            //零件
            int partIdx = CalcPartIndex(NestWorkflow.Nest, macro);
            Part part = NestWorkflow.Nest.Parts[partIdx];
            //宏的索引
            int macroIdx = 0;
            List<Macro> partMacros = CollectPartMacros(part);
            for (; macroIdx < partMacros.Count; macroIdx++)
            {
                if (partMacros[macroIdx].Id == macro.Id)
                {
                    break;
                }
            }
            //余料长度
            //float profileRestLen = CalcProfileRestLen(NestWorkflow.Nest, partIdx);
            //推料值
            float pushVal = ExtractMacroMaxPushVal(macroProcess, 0);
            //零件左端值
            //float partLeftOriginDis = pushVal + profileRestLen;
            //同步执行零件出料
            bool unloadProfile = false;
            if (macroIdx >= partMacros.Count - 1)
            {
                float partlen = NestWorkflow.Nest.Parts[partIdx].Length;
                //bool partTranslate = partLeftOriginDis - OUT_ROLLER_HORIZONTAL_DIS_ARR[0] >= partlen * 0.5;
                bool partTranslate = true;
                //型材下料
                if (partIdx >= NestWorkflow.Nest.Parts.Count - 1)
                {
                    float restLen = CalcPartLeftProfileDis(NestWorkflow.Nest, partIdx + 1);
                    float pushAxisVal = ExtractMacroMaxPushVal(GetWorkProcess(macro), 0);
                    bool releaseHand = pushAxisVal >= NestWorkflow.LocalConfig.ReleaseHandPushVal;
                    this.LogInfo($"型材下料,余料长度:{restLen},脱手宏：{releaseHand}");
                    if (!releaseHand)
                    {
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process()
                        {
                            ExecuteSrc = new RDP.ProcExecuteSrc()
                            {
                                Src = new RDP.SrcFile()
                                {
                                    Name = scriptProcess.ProcessSequence.Name,
                                    Content = new ProfileCutNestDischargeScript()
                                    {
                                        ProgName = scriptProcess.ProcessSequence.Name,
                                        ProfileRestLen = restLen,
                                        //等零件下料完成
                                        WaitPartDischarge = partTranslate
                                    }.Print().ToString()
                                }
                            }
                        });
                        unloadProfile = true;
                    }
                }
            }
            Robim.Data.Process.ActionResult ret;
            ActivityResult ar = ActivityResult.Completed;
            if (unloadProfile)
            {
                ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
                if (ret.Ret != ErrorCode.Ok)
                {
                    return ToActivityResult(ret);
                }
                //等待型材下料后处理执行完成
                NestWorkflow.Executor.CutRobot.WaitForScriptFinish(CancellationToken);
                // TODO: 这里给PLC写余料(废料)下料信息
                var aret = await WriteUnloadProfileToPlc(activityContext);
                if (!aret.IsCompleted)
                {
                    ret = ToActionResult(aret);
                }

                this.LogInfo($"End 型材下料-----------------------. {ret}");
                ar = ToActivityResult(ret);
            }
            else
            {
                this.LogInfo($"End 型材下料-不需要下料-----------------------");
            }

            // 型材加工结束
            NestWorkflow.State = ActivityState.AllCompleted;
            NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);

            return ar;
        }

        /// <summary>
        /// 这里给PLC写余料(废料)下料信息
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> WriteUnloadProfileToPlc(MacroContext activityContext)
        {
            ActionResult ret = new ActionResult { Ret = ErrorCode.Ok };

            var plc = activityContext.Executor.DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            if (plc != null)
            {
                bool retTemp = false;
                this.LogInfo($"型材下料完成，准备把型材下料信息写入PLC");
                retTemp = plc.WriteBlankProfileDataToPlc(NestWorkflow.Nest);
                if (retTemp == true)
                {
                    this.LogInfo($"型材下料完成，型材下料信息写入PLC完成");
                }
                else
                {
                    ret = new ActionResult { Ret = ErrorCode.Error, Info = $"型材下料完成，型材下料信息写入PLC失败" };
                }
            }
            else
            {
                ret = new ActionResult { Ret = ErrorCode.Error, Info = $"型材下料，plc设备为null" };
            }

            return ToActivityResult(ret);
        }

        /// <summary>
        /// 把posex的内容dump出来
        /// </summary>
        /// <param name="label"></param>
        /// <param name="x"></param>
        public void DumpPose(string label, RDP.Pose x)
        {
            // 发那科 W,P,R是绕 x,y,z旋转
            // 欧拉的A, B, C是绕 ZYX
            if (x.Euler == null)
                x.Euler = x.Orientation?.ToEuler();
            this.LogInfo($"{label}(X:{x.Position?.X:F2},Y:{x.Position?.Y:F2},Z:{x.Position?.Z:F2}),(W={x.Euler?.C:F2},P={x.Euler?.B:F2},R={x.Euler?.A:F2})");
        }

        /// <summary>
        /// 点激光测量
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> MeasureLaserPoint_old(MacroContext activityContext)
        {
            this.LogDebug("Start MeasureLaserPoint.");

            var robot = activityContext.Executor.CutRobot;

            //var client = new Robim.Service.CommonClient(Config.ProcessServer.Address, Config.ProcessServer.Port);
            //MeasurementWayPointList? measurementWayPointList =
            //    await client.DoCmdAsync<BinaryParam, MeasurementWayPointList>(
            //        "get_measurement_way_pointList_old", 
            //        new BinaryParam() { Value = activityContext.Data.ExtraData }
            //        );

            //MeasurementWayPointList? measurementWayPointList = activityContext.Data.LaserWayPoint;

            //activityContext.Data.

            var identityPose = new RDP.Pose { Position = new Data.Geometry.Point { X = 0, Y = 0, Z = 0 }, Orientation = new Quaternion { X = 0, Y = 0, Z = 0, W = 1 } };
            var originPose = NestWorkflow.Nest.Workpiece.OriginPose.Clone();
            originPose.Position.X = -originPose.Position.X;
            originPose.Position.Y = -originPose.Position.Y;
            originPose.Position.Z = -originPose.Position.Z;
            originPose.Orientation.W = 1;

            // 得到推料外部轴的位置
            (var process, var exVaule) = NestWorkflow.Executor.GetPushToCuttingPositionProcess(WorkProcess);

#if false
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


            DumpPose("点激光测量点工件坐标为:", pose);
            this.LogInfo($"推料外部轴的值={exVaule:F3}");
            var poseList = new List<RDP.Pose>()
            {
                pose,
            };


            DumpMsg(pose, "capPose.json", true);
            DumpMsg(originPose, "originPose.json", true);


            var basePoseList = NestWorkflow.Executor.CutRobot.Planner.RobotSystem.GetLaserCapPose(
                poseList,   // cap pose就是张艺工件坐标系下的pose,
                originPose.Clone(), // workpose就是之前说的 那个oriGin pose,
                identityPose.Clone(),            // tcp pose就是如果你想返回是法兰的POSE， 就给TCP pose, 想获取工具头末端的就给个单位阵
                exVaule, // ex就是外部轴值
               true // 如果你想最后获得的是机器人坐标系下的，就给TRUE
                );


            var basePose = basePoseList.First();
            basePose.Euler = basePose.Orientation.ToEuler();
            DumpPose("点激光测量点base坐标为：", basePose);

            var baseOriginPoseList = NestWorkflow.Executor.CutRobot.Planner.RobotSystem.GetLaserCapPose(
                new List<RDP.Pose> { identityPose.Clone() },   // cap pose就是张艺工件坐标系下的pose,
                originPose.Clone(), // workpose就是之前说的 那个oriGin pose,
                                    // tcp pose就是如果你想返回是法兰的POSE， 就给TCP pose, 想获取工具头末端的就给个单位阵
                identityPose.Clone(),
                exVaule, // ex就是外部轴值
                true // 如果你想最后获得的是机器人坐标系下的，就给TRUE
                );
            baseOriginPoseList[0].Euler = baseOriginPoseList[0].Orientation.ToEuler();
            DumpPose("工件原点base坐标为:", baseOriginPoseList[0]);

            // ------------------------------------------------------------- //
            // 这里调用点激光后处理 //
            // ------------------------------------------------------------- //

            // RP[53] RP[54] RP[55]

#endif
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

            var parsePose = (string str) =>
            {
                // 去除括号并按逗号分割字符串
                string[] valuesStr = str.Trim('(', ')').Split(',');
                // 检查分割后的数组长度是否正确
                //if (valuesStr.Length != 9)
                //{
                //    throw new ArgumentException("The input string does not contain the correct number of values.");
                //}
                // 将字符串数组转换为double数组
                double[] values = new double[valuesStr.Length];
                for (int i = 0; i < valuesStr.Length; i++)
                {
                    values[i] = double.Parse(valuesStr[i]);//, CultureInfo.InvariantCulture);
                }
                // 创建Pose对象并赋值
                Pose pose = new Pose
                {
                    Position = new Robim.Data.Geometry.Point
                    {
                        X = values[0],
                        Y = values[1],
                        Z = values[2]
                    },
                    Euler = new Robim.Data.Math.Euler
                    {
                        C = values[3],
                        B = values[4],
                        A = values[5]
                    }
                };
                pose.Orientation = pose.Euler.ToQuaternion();
                return pose;
            };
            //Pose pose1 = Robim.Data.Process.ProcessExtension.CreatePose();
            //Pose pose2 = Robim.Data.Process.ProcessExtension.CreatePose();
            //Pose pose3 = Robim.Data.Process.ProcessExtension.CreatePose();
            Pose pose1 = parsePose(p1);
            Pose pose2 = parsePose(p2);
            Pose pose3 = parsePose(p3);

            var laserPointPoseList = NestWorkflow.Executor.CutRobot.Planner.GetLaserCapPose(
                new List<RDP.Pose> { pose1.Clone(), pose2.Clone(), pose3.Clone() },   // cap pose就是张艺工件坐标系下的pose,
                originPose.Clone(), // workpose就是之前说的 那个oriGin pose,
                                    // tcp pose就是如果你想返回是法兰的POSE， 就给TCP pose, 想获取工具头末端的就给个单位阵
                identityPose.Clone(),
                exVaule, // ex就是外部轴值
                false // 如果你想最后获得的是机器人坐标系下的，就给TRUE
                );

            DumpPose("点激光测量平面点1坐标:", laserPointPoseList[0]);
            DumpPose("点激光测量平面点2坐标:", laserPointPoseList[1]);
            DumpPose("点激光测量平面点3坐标:", laserPointPoseList[2]);


            //pose1, pose2, pose3
            var adjustProcessParam = new AdjustProcessParam()
            {
                MacroExtraData = Macro.ExtraData,
                NestParam = NestWorkflow.Nest.NestParam,
                Process = WorkProcess,
                MeasurementData = { 10, 10, 10 },
                LaserPointOnSurface = { laserPointPoseList[0], laserPointPoseList[1], laserPointPoseList[2] },
                LaserPointOnSurfaceByWorldSys = { laserPointPoseList[0], laserPointPoseList[1], laserPointPoseList[2] },
                //RefSystem = 
            };
            try
            {
                //return await client.DoCmdAsync<AdjustProcessParam, RDP.Process >("adjust_process", param);
                //var compensationedProc = NestWorkflow.CuttingProcessClient.Test3LaserPointAdjustProcess(adjustProcessParam);

                var compensationedProc = NestWorkflow.CuttingProcessClient.AdjustProcess(adjustProcessParam);
                WorkProcess = compensationedProc;
            }
            catch (Exception ex)
            {
                this.LogError($"点激光补偿计算失败.{ex} - {ex.InnerException}");
            }

            this.LogDebug("End MeasureLaserPoint.");
            return ActivityResult.Completed;
        }

        protected virtual async Task<ActivityResult> MeasureLaserPoint(MacroContext activityContext)
        {
            this.LogInfo($"Start MeasureLaserPoint.MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");

            var aRet = ActivityResult.Completed;
            var macro = activityContext.Data;
            if (macro.Tags.Contains(TAG_SKIP_MACRO))
            {
                log.Warn($"宏[{macro.Id}]标记了{TAG_SKIP_MACRO},自动跳过，不进行点激光、靠近和切割。");
                log.Info($"End MeasureLaserPoint. {aRet}");
                return aRet;
            }

            if (!NestWorkflow.IsLaserEnable)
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
            int laserHeightRegisterAddr = 60;
            int laserPoseRegisterAddr = 230;
            // 读取当前轴位置
            JointState curJoints = robot.RpRobotInterface.GetJointState();
            var cruExJointState = double.Parse(robot?.RpRobotInterface.ReadVar("R[63]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_FLOAT));

            Robim.Device.Robot.Robot.WaitResult wr = Device.Robot.Robot.WaitResult.Ok;
            // 默认使用机械臂示教程序进行点激光测量


            //if (!activityContext.GetParam("use_plan_mode", false))
            //if (ExecutionMode.TeachingMode == NestWorkflow.LocalConfig.LaserExeMode)
            // 是否使用示教程序
            if (ExecutionMode.PlanningMode != NestWorkflow.LocalConfig.LaserExeMode)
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
                WorkProcess.ForEach<RDP.ProcArmExecutePlan>((x) =>
                {
                    foreach (var exeData in x.ArmExecutionData)
                    {
                        if (exeData.Type == ArmExecutionData.Types.Type.Line)
                        {
                            refSysPose = exeData.RefSys;
                            firstPose = exeData.TargetPoint.First().Pose;
                            return false;
                        }
                    }
                    return true;
                });
                if (null == firstPose)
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
            // 使用规划程序进行点激光测量
            else
            {
                this.LogInfo($"使用规划程序进行点激光测量。");

                //var aRet = await GenLaserProcess(Macro);
                //if (!aRet.IsCompleted)
                //{
                //    return aRet;
                //}
                scriptProcess = Macro.LaserMeasurementProcess;
            }

            if (scriptProcess is null)
            {
                this.LogError("LaserMeasurementProcess点激光Process为空，无法执行.");
                return ActivityResult.Failed;
            }

            DumpMsg(scriptProcess, "MeasureLaserPoint.json", true);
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
        protected virtual async Task<ActivityResult> PositionCompensaionByLaser(MacroContext activityContext)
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
                        // 示教的程序PR直接帮换算成点激光测量点了,测量值就写0
                        if (ExecutionMode.PlanningMode != NestWorkflow.LocalConfig.LaserExeMode)
                            adjustProcessParam.MeasurementData.Add(0);
                        else
                            adjustProcessParam.MeasurementData.Add(mData);  // 规划的程序PR[242+i]为点激光tcp的pose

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

        /// <summary>
        /// 根据LaserWayPoint规划点激光测量路径，并把结果写到LaserMeasurementProcess
        /// </summary>
        /// <param name="macro"></param>
        /// <param name="workpiece"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> GenLaserProcess(RDP.Cutting.Macro macro, RDP.Workpiece workpiece = null, RDP.Tool? laserTool = null)
        {
            if (macro.LaserWayPoint is null)
            {
                this.LogError("点激光测量点为空");
                return ActivityResult.Failed;
            }

            if (macro.LaserWayPoint.Items.Count < 3)
            {
                this.LogError($"点激光测量点数量不足，应该为3个，实际为{Macro.LaserWayPoint.Items.Count}");
                return ActivityResult.Failed;
            }
            // 得到推料外部轴的位置
            float exVaule = ExtractMacroPreparePushVal(macro.PlannedProcess, 0);

            this.LogDebug($"推料外部轴的位置={exVaule:F2}");

            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_LASER_MEASURE";

            var cut_robot = NestWorkflow.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var startJoint = Robim.Device.Robot.RobotPlannerCfg.StartJointState.Clone();
            startJoint.Position[6] = exVaule;

            RDP.ProcArmMoveLine moveLine = new RDP.ProcArmMoveLine();
            moveLine.StartJointState = new JointPositions();
            moveLine.StartJointState.Positions.AddRange(startJoint.Position);
            scriptProcess.AddProc(new RDP.Process().AddProc(moveLine));
            this.LogDebug($"从机械臂PR[242-247],R[242-247]读取激光测量数据");
            for (int i = 0; i < macro.LaserWayPoint.Items.Count; i++)
            {
                var wp = macro.LaserWayPoint.Items[i];
                if (wp == null)
                {
                    this.LogError($"点激光测量点p[{i + 1}]为空");
                    continue;
                }
                this.LogInfo($"点激光测量点p[{i + 1}][{wp.FaceType}]={wp.Pose.ToStr()}");
                var pose = wp.Pose.Clone();
                //if(laserToCutPose != null)
                //{
                //    pose = pose.Multiply(laserToCutPose);
                //}
                //var p2p = RDP.ProcArmP2P.Create(pose);
                //p2p.Target.ExternalAxis.Add(exVaule);
                moveLine.WaypointList.Add(new Waypoint
                {
                    Pose = pose,
                    Constraint = new PoseConstraint
                    {
                        Orientation = new ConstraintXYZ()
                        {
                            Z = new Limitation { Min = -180, Max = 180 }
                        }
                    }
                });
            }

            if (workpiece == null && NestWorkflow.Nest != null)
            {
                workpiece = NestWorkflow.Nest?.Workpiece.Clone();
                var workpiecePose = workpiece.OriginPose.Clone();
                //调整工件位置
                if (workpiecePose.Orientation.W == -1)
                {
                    workpiecePose.Position.Y = -workpiecePose.Position.Y;
                    workpiecePose.Position.Z = -workpiecePose.Position.Z;
                    workpiecePose.Orientation.W = 1;
                }
                workpiece.OriginPose = workpiecePose;
            }

            RDP.Project project = new Project()
            {
                Workpiece = workpiece,
                Process = scriptProcess,
                //Process = Macro.Process,
            };

            DumpMsg(project.Process, "laser_process_before_plan.json", true);
            var projectPlanned = await cut_robot.Planner.PlanAndGetResultAsync(project, startJoint, laserTool);

            if (null == projectPlanned || projectPlanned?.Process?.ProcessSequence?.ProcessList.Count < 1)
            {
                this.LogError($"点激光测量路径规划失败！");
                return ActivityResult.Failed;
            }
            DumpMsg(projectPlanned.Process, "laser_process_after_plan.json", true);

            // 得到规划后的点，然后插入点激光测量指令
            var armExecutePlanOrg = projectPlanned.Process.ProcessSequence.ProcessList[0].ProcessSequence.ProcessList[0].ArmExecutePlan;
            var armExecutionDataOrg = armExecutePlanOrg.ArmExecutionData;
            // 第一个执行是ptp的
            var exePTP = armExecutionDataOrg[0];
            // 后面是要给line
            var exeLine = armExecutionDataOrg[1];
            var laserProcess = new RDP.Process();
            var laserProcessLevel3 = new RDP.Process().AddProc(laserProcess);
            var laserProcessLevel2 = new RDP.Process().AddProc(laserProcessLevel3);
            var laserProcessRoot = new RDP.Process().AddProc(laserProcessLevel2);
            for (int i = 0; i < exeLine.TargetPoint.Count; i++)
            {
                var armExecutePlan = new Robim.Data.Process.ProcArmExecutePlan();
                var exeData = new RDP.ArmExecutionData();
                // 第一个点要加上起始ptp
                if (0 == i)
                {
                    armExecutePlan.ArmExecutionData.Add(exePTP.Clone());
                    // 第一个点把仿真数据也加上吧
                    armExecutePlan.ArmPlanData.AddRange(armExecutePlanOrg.ArmPlanData);
                }

                // MoveLine到第n个点
                var nPoint = exeLine.TargetPoint[i];
                var nLine = exeLine.Clone();
                nLine.TargetPoint.Clear();
                nLine.TargetPoint.Add(nPoint);
                armExecutePlan.ArmExecutionData.Add(nLine);
                laserProcess.AddProc(armExecutePlan);

                // 加入测量指令
                // 延时100ms
                laserProcess.AddProc(new RDP.Process().AddProc(new RDP.ProcDelay { Millisecond = 100 }));
                // 读点激光测量值到R[242+i]
                laserProcess.AddProc(new RDP.Process().AddProc(RDP.ProcSetVar.Create(242 + i, "R[21]")));
                // 读点激光测量点到PR[242+i]
                laserProcess.AddProc(new RDP.Process().AddProc(RDP.ProcSetVar.Create(242 + i, "LPOS", VariableType.Pr)));
            }

            laserProcessRoot.ProcessSequence.Name = "RP_LASER_MEASURE";
            DumpMsg(laserProcessRoot, "laser_process.json", true);

            macro.LaserMeasurementProcess = laserProcessRoot;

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


        protected async Task<ActivityResult> GoArmHome(MacroContext activityContext)
        {
            RDP.JointState homeJoints = new JointState();
            homeJoints.Position.AddRange(Robim.Device.Robot.RobotPlannerCfg.StartJointState.Position);
            return await GoCustomPose(activityContext, homeJoints, "RP_GO_HOME");
#if false
            // 取当前机械臂位置
            var cut_robot = NestWorkflow.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            if (cut_robot == null)
            {
                this.LogError($"切割机器人:robot获取失败。");
                return ActivityResult.Failed;

            }
            else
            {
            }
#if true
            // [ 0, -49.533626556396484, -31.37984275817871, -22.71017837524414, 89.76178741455078, 85.95903015136719, -7.434450149536133 ]
            var cutJoints = cut_robot.RpRobotInterface.GetJointState();
            var exJointState = double.Parse(cut_robot?.RpRobotInterface.ReadVar("R[63]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_FLOAT));

#else
            RDP.JointState cutJoints = new RDP.JointState()
            {
                Position ={
                    0,
                    -49.533626556396484,
                    -31.37984275817871,
                    -22.71017837524414,
                    89.76178741455078,
                    85.95903015136719,
                    -7.434450149536133,
                    }
            };
            double exJointState = -1200;
#endif
            exJointState = 0;


            RDP.JointState curJoints = new JointState();
            curJoints.Position.AddRange(cutJoints.Position.Where((x, i) => i > 0));
            curJoints.Position.Add(exJointState);
            this.LogInfo($"切割机器人轴值: {curJoints.Position}");

            RDP.ProcArmP2P p2p = new ProcArmP2P();
            //p2p.Positions.AddRange(cut_robot.DeviceData.StartJointState.Position);
            p2p.Positions.AddRange(Robim.Device.Core.Robot.RobotPlannerCfg.StartJointState.Position);
            p2p.Positions[6] = exJointState;

            //p2p.Positions.AddRange(cutJoints.Position.Where((x, i) => i > 0));
            ////for (int i = cutJoints.Position.Count - 1; i > 0; i--)
            ////{
            ////    p2p.Positions.Add(cutJoints.Position[i]);
            ////}
            //p2p.Positions.Add(double.Parse(exJointState));

            this.LogInfo($"目标轴值: {p2p.Positions}");

            RDP.Process proc = new RDP.Process
            {
                ProcessSequence = new ProcessSequence
                {
                    Name = "RP_GO_HOME",
                    ProcessList =
                    {
                        new RDP.Process()
                        {
                            ArmP2P = p2p,
                        }
                    }
                }
            };

            RDP.Workpiece workpiece = null;
            if (NestWorkflow.Nest != null)
            {
                workpiece = NestWorkflow.Nest?.Workpiece.Clone();
                var workpiecePose = workpiece.OriginPose.Clone();
                //调整工件位置
                if (workpiecePose.Orientation.W == -1)
                {
                    workpiecePose.Position.Y = -workpiecePose.Position.Y;
                    workpiecePose.Position.Z = -workpiecePose.Position.Z;
                    workpiecePose.Orientation.W = 1;
                }
                //// 把两个位置叠加
                //var tf1 = Robim.Data.Math.MathExtension.ToMatrix4x4(workpiecePoseGlobal);
                //var tf2 = Robim.Data.Math.MathExtension.ToMatrix4x4(workpiecePose);
                //var tf12 = tf1 * tf2;
                //workpiecePose = Robim.Data.Math.MathExtension.ToPose(tf12);
                workpiece.OriginPose = workpiecePose;
            }

            RDP.Project project = new Project()
            {
                Workpiece = workpiece,
                Process = proc,
            };



            //var proc_planned = await cut_robot.Planner.PlanAndGetResultAsync(project, cut_robot.DeviceData.StartJointState);
            var proc_planned = await cut_robot.Planner.PlanAndGetResultAsync(project, curJoints);

            var ar = NestWorkflow.Executor.DoProcess(proc_planned.Process, "", CancellationToken);

            return ToActivityResult(ar);
#endif
        }


        protected async Task<ActivityResult> GoCustomPose(MacroContext activityContext, RDP.Pose pose, string procName)
        {

            RDP.ProcArmP2P p2p = new ProcArmP2P();
            p2p.Target = new Waypoint
            {
                Pose = pose
            };

            return await GoCustomPose(activityContext, p2p, procName);
        }

        /// <summary>
        /// 移动到指定轴值
        /// </summary>
        /// <param name="activityContext"></param>
        /// <param name="targetJoints">轴值不包括外部轴，从jont0开始</param>
        /// <param name="procName"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> GoCustomPose(MacroContext activityContext, RDP.JointState targetJoints, string procName)
        {
            RDP.ProcArmP2P p2p = new ProcArmP2P();
            //p2p.Positions.AddRange(cut_robot.DeviceData.StartJointState.Position);
            p2p.Positions.AddRange(targetJoints.Position);

            return await GoCustomPose(activityContext, p2p, procName);
        }

        protected async Task<ActivityResult> GoCustomPose(MacroContext activityContext, RDP.ProcArmP2P p2p, string procName)
        {

            RDP.Process? plannedProcess = await GetGoCustomPoseProcess(p2p, procName);

            if (null == plannedProcess)
            {
                this.LogError($"P2P规划失败！");
                return ActivityResult.Failed;
            }

            var ar = NestWorkflow.Executor.DoProcess(plannedProcess, "", CancellationToken);

            return ToActivityResult(ar);
        }

        protected async Task<RDP.Process?> GetGoCustomPoseProcess(RDP.ProcArmP2P p2p, string procName)
        {
            // 取当前机械臂位置
            var cut_robot = NestWorkflow.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            if (cut_robot == null)
            {
                this.LogError($"切割机器人:robot获取失败。");
                return null;

            }
            else
            {
            }
#if true
            // [ 0, -49.533626556396484, -31.37984275817871, -22.71017837524414, 89.76178741455078, 85.95903015136719, -7.434450149536133 ]
            var cutJoints = cut_robot.RpRobotInterface.GetJointState();
            var exJointState = double.Parse(cut_robot?.RpRobotInterface.ReadVar("R[63]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_FLOAT));
#else
            RDP.JointState cutJoints = new RDP.JointState()
            {
                Position ={
                    0,
                    -49.533626556396484,
                    -31.37984275817871,
                    -22.71017837524414,
                    89.76178741455078,
                    85.95903015136719,
                    -7.434450149536133,
                    }
            };
            double exJointState = -1200;
#endif
            exJointState = 0;


            RDP.JointState curJoints = new JointState();
            // RpRobotInterface.GetJointState取到的第一个值是外部轴，所以从>0的开始
            curJoints.Position.AddRange(cutJoints.Position.Where((x, i) => i > 0));
            curJoints.Position.Add(exJointState);
            if (NestWorkflow.IsSimulationMode)
            {
                curJoints = Robim.Device.Robot.RobotPlannerCfg.StartJointState;
                exJointState = curJoints.Position.Last();
            }

            this.LogInfo($"切割机器人轴值: {curJoints.Position}");

            RDP.Process? plannedProcess = await GetPlannedPtpProcess(p2p, curJoints, procName);

            if (null == plannedProcess)
            {
                this.LogError($"P2P规划失败！");
                return null;
            }

            return plannedProcess;
        }

        protected async Task<RDP.Process?> GetPlannedPtpProcess(TargetPoint targetPoint, RDP.JointState? startJoints = null, string procName = "", bool fixExtAxis = true)
        {
            startJoints ??= Robim.Device.Robot.RobotPlannerCfg.StartJointState.Clone();
            var targetP2p = new RDP.ProcArmP2P(targetPoint);
            int extPos = startJoints.Position.Count - 1;
            var targetExtAxis = targetP2p.Positions[extPos];
            var startExtAxis = startJoints.Position[extPos];
            if (targetP2p.Positions.Count == startJoints.Position.Count)
            {
                //startJointState.Position[extPos] = targetP2p.Positions[extPos];// = -2000;
                targetP2p.Positions[extPos] = startExtAxis;
            }
            else
            {
                targetP2p.Target.ExternalAxis.Clear();
                targetP2p.Target.ExternalAxis.Add(startExtAxis);
            }
            var proc = GetPlannedPtpProcess(targetP2p, startJoints, procName).Result;
            foreach (var armExeData in proc?.ProcessSequence?.ProcessList[0].ArmExecutePlan?.ArmExecutionData)
            {
                foreach (var tp in armExeData.TargetPoint)
                {
                    if (tp.Positions.Count > extPos)
                    {
                        tp.Positions[extPos] = targetExtAxis;
                    }
                    else
                    {
                        tp.ExternalAxis.Clear();
                        tp.ExternalAxis.Add(targetExtAxis);
                    }
                }
            }
            return proc;
        }

        protected async Task<RDP.Process?> GetPlannedPtpProcess(RDP.ProcArmP2P targetP2p, RDP.JointState? startJoints = null, string procName = "", bool disableStartJoints = false)
        {
            // 取当前机械臂位置
            var cut_robot = NestWorkflow.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            if (cut_robot == null)
            {
                this.LogError($"切割机器人:robot获取失败。");
                return null;

            }
            else
            {
            }

            RDP.Process proc = new RDP.Process
            {
                ProcessSequence = new ProcessSequence
                {
                    Name = procName,
                    ProcessList =
                    {
                        new RDP.Process()
                        {
                            ArmP2P = targetP2p,
                        }
                    }
                }
            };
            if (disableStartJoints)
            {
                proc.AddTag("DISABLE_START_JOINTS");
            }

            // 2026-03-28 规划要求启用ExtraBoxEnable
            // https://applink.feishu.cn/client/message/link/open?token=AmfNcnjWgcACacdoWRJAjM8%3D
            RobotPlanner.SetPlanParamExtraBoxEnable(proc, true);

            RDP.Workpiece workpiece = null;
            if (NestWorkflow.Nest != null)
            {
                workpiece = NestWorkflow.Nest?.Workpiece.Clone();
                var workpiecePose = workpiece.OriginPose.Clone();
                //调整工件位置
                if (workpiecePose.Orientation.W == -1)
                {
                    workpiecePose.Position.Y = -workpiecePose.Position.Y;
                    workpiecePose.Position.Z = -workpiecePose.Position.Z;
                    workpiecePose.Orientation.W = 1;
                }
                //// 把两个位置叠加
                //var tf1 = Robim.Data.Math.MathExtension.ToMatrix4x4(workpiecePoseGlobal);
                //var tf2 = Robim.Data.Math.MathExtension.ToMatrix4x4(workpiecePose);
                //var tf12 = tf1 * tf2;
                //workpiecePose = Robim.Data.Math.MathExtension.ToPose(tf12);
                workpiece.OriginPose = workpiecePose;
            }

            RDP.Project project = new Project()
            {
                Workpiece = workpiece,
                Process = proc,
            };

            startJoints ??= Robim.Device.Robot.RobotPlannerCfg.StartJointState;

            //project = Robim.Data.Utility.FromJsonFile<RDP.Project>(@"H:\Downloads\RobotPlanner\project_in_260128_164923.json");
            //startJoints = Robim.Data.Utility.FromJsonFile<RDP.JointState>(@"H:\Downloads\RobotPlanner\jointState_260128_164923.json");
            //project.Process.ToJsonFile(@"H:\Downloads\RobotPlanner\process_in.json", true);

            var proc_planned = await cut_robot.Planner.PlanAndGetResultAsync(project, startJoints);

            if (null == proc_planned)
            {
                this.LogError($"P2P规划失败！");
                return null;
            }

            return proc_planned.Process;
        }


        /// <summary>
        /// 自定义补偿
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> CustomCompensation(MacroContext activityContext)
        {
            //return await ShiftArcStart(activityContext);

            // 从配置获取调整Pose
            //var adjustPose = NestWorkflow.Config.CustomCompensationPose;
            var adjustPose = NestWorkflow.LocalConfig.CustomCompensationPose;
#if false
            // 这里可以强制写死调整的pose
            adjustPose = RDP.ProcessExtension.CreatePoseWithEuler(
                0, 0, 0,        // x, y, z
                0, 0, 0       // (弧度）绕x轴旋转， 绕y轴旋转， 绕z轴旋转
                );
#endif
            // 从调试工具参数中获取调整的pose
            var adjustPoseParam = activityContext.GetParam<RDP.Pose>("custom_compensation");
            adjustPose = adjustPoseParam ?? adjustPose;

            if (null == adjustPose)
            {
                return ActivityResult.Completed;
            }

            var oldAdjustPose = NestWorkflow.LocalConfig.CustomCompensationPose;
            if ((oldAdjustPose == null && adjustPose != null) || (oldAdjustPose != null && !oldAdjustPose.Equals(adjustPose)))
            {
                NestWorkflow.LocalConfig.CustomCompensationPose = adjustPose.Clone();
                var saveRet = NestWorkflow.SaveLocalCfgToFile();
                log.Info($"CustomCompensationPose发生变化，已保存LocalConfig。saveRet={saveRet}");
            }


            if (null == adjustPose.Orientation)
                adjustPose.Orientation = adjustPose.Euler.ToQuaternion();

            this.LogInfo("Start CustomCompensation. ");
            this.LogInfo($"adjustPose={adjustPose.ToStr()}");

            DumpMsg(WorkProcess, "CustomCompensation_before.json", false);
            //WorkProcess.Transform(poseByWorkpiece, true);
            ApplyPositionCompensation(WorkProcess, adjustPose, true);
            DumpMsg(WorkProcess, "CustomCompensation_after.json", false);

            return ActivityResult.Completed;
        }
        public RDP.Pose GetWorkpieceOriginPose()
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
            DumpMsg(worldOriginPoseList[0], "WorkpieceOriginPose.json");
            return worldOriginPoseList[0];
        }


        /// <summary>
        /// 当前起弧点索引，从第几到开始
        /// </summary>
        int CurStartArcIndex = 0;
        ///// <summary>
        ///// 已经跳点多少次了
        ///// </summary>
        //int HasJumpedPointsCount = 0;

        RDP.Process cutProcess_ = null;
        /// <summary>
        /// 当前切割Process
        /// </summary>
        public RDP.Process CuttingProcess
        {
            get
            {
                if (cutProcess_ == null)
                    cutProcess_ = GetCuttingProcess(Nest, Macro, CurStartArcIndex);
                return cutProcess_;
            }
            protected set
            {
                cutProcess_ = value;
            }
        }

        /// <summary>
        /// 切割路径跳点起弧
        /// </summary>
        /// <param name="proc">纯切割路径，不带接近</param>
        /// <param name="hasJumpedPointsCount">已经跳过点的次数</param>
        /// <returns></returns>
        public RDP.Process GetNextPointArcProcess(RDP.Process proc, int hasJumpedPointsCount = 0)
        {
            proc = proc.Clone();
            //proc = Robim.Data.Utility.FromJsonFile<RDP.Process>(@"H:\Downloads\CuttingProcess[0]_before.json");
            //process.ToJsonFile(@"D:\Download\process.json", true);
            // 找到开弧点 name = Open_Cutting or arc
            (var toolOp, var processSequence, var toolIndex) = proc.FindFirst<Robim.Data.Process.ProcToolOperation>((x) => { return (x.Value == 1 && x.Name== "Open_Cutting"); });
            if (null == toolOp)
            {
                //this.LogError($"查找开弧点失败！无法跳点切割，停止切割！");
                return null;
            }
            //DumpMsg(processSequence, "processSequence_before.json");

            // 如果有插入切割前的移动点，那么在开弧指令之前
            int preMoveIndex = toolIndex - 1;
            var preMove = processSequence.ProcessList.ElementAtOrDefault(preMoveIndex);
            //if (null == preMove)
            //{
            //    log.Error($"查找开弧点位置为[{toolIndex}], ");
            //    return null;
            //}

            //DumpMsg(preMove, "preMove.json");
            //var cutList = processSequence.ProcessList[toolIndex + 1];
            //var cutMoveLine = cutList.ArmExecutePlan.ArmExecutionData[0];

            // 由于会在加工前插入其他后处理，这里改用ProcArmExecutePlan类型定位（后期使用Tag定位更精准）
            //(var cutProcess, var processSequence2, var cutIndex) = proc.Find((x) => x.HasTag("CUT"));
            //var cutArmExecutePlan = proc.FindFirst<Robim.Data.Process.ProcArmExecutePlan>();
            // 从toolIndex之后开始查找ProcArmExecutePlan，前面可能还有移动的ShiftArcStart
            (var cutArmExecutePlan, var processSequence2, var cutIndex) = proc.Find<Robim.Data.Process.ProcArmExecutePlan>(null, toolIndex);
            //var cutArmExecutePlan = cutProcess.ArmExecutePlan;
            var cutMoveLine = cutArmExecutePlan.ArmExecutionData[0];
            //DumpMsg(cutMoveLine, "cutMoveLine_before.json");

            //把第一个点重新成成一个Line的proc
            var newApproach = cutMoveLine.Clone();
            var newAppoachPoint = newApproach.TargetPoint.FirstOrDefault();
            if(null == newAppoachPoint)
            {
                log.Warn($"密集点段已经无点可跳！");
                return null;
            }
            newAppoachPoint.Pose.Euler = newAppoachPoint.Pose.Orientation.ToEuler();
            this.LogInfo($"跳点下一个点为：{newAppoachPoint.Pose.ToStr()}");
            newApproach.TargetPoint.Clear();
            newApproach.TargetPoint.Add(newAppoachPoint);
            var newApproachProc = new RDP.Process()
            {
                //ArmExecutePlan = new ProcArmExecutePlan
                //{
                //    ArmExecutionData =
                //    {
                //        newApproach
                //    }
                //},
                Tags = { "ShiftArcStart" }
            };
            // 协调指令的上一条运动指令需要的点动指令, 要不然直接走带COORD的会报错
            // https://applink.feishu.cn/client/message/link/open?token=AmbhLq28iAACaHSeJX%2BZwBM%3D
            // https://applink.feishu.cn/client/message/link/open?token=AmYu%2B8F4RkADaMI4nOtLwAM%3D
            AddCustomCommand(newApproachProc, "WAIT    .20(sec)");
            AddCustomCommand(newApproachProc, "PR[60]=JPOS-JPOS");
            AddCustomCommand(newApproachProc, "PR[60]=JPOS");
            AddCustomCommand(newApproachProc, "J PR[60] 5% FINE");
            var procShiftMoveLine = new RDP.Process()
            {
                ArmExecutePlan = new ProcArmExecutePlan
                {
                    ArmExecutionData =
                    {
                    newApproach
                    }
                }
            };
            procShiftMoveLine.Tags.AddRange(processSequence2.ProcessList[cutIndex].Tags);
            newApproachProc.AddProc(procShiftMoveLine);
            //DumpMsg(newApproach, "newApproach_after.json");

            // 如果已经移位过一次了，则替换上次的移位Process
            if (preMove != null && preMove.Tags.HasTag("ShiftArcStart"))
            {
                //DumpMsg(processSequence.ProcessList[preMoveIndex], "newApproach_before.json");
                processSequence.ProcessList[preMoveIndex] = newApproachProc;
            }
            else
            {
                preMoveIndex = toolIndex;
                processSequence.ProcessList.Insert(toolIndex, newApproachProc);
            }

            // 把切割第一个点给删除了
            cutMoveLine.TargetPoint.RemoveAt(0);
            //DumpMsg(cutMoveLine, "cutMoveLine_after.json");

            // 把移位点之前的ArmExecutePlan项目去掉
            var oldSequence = processSequence.ProcessList.Clone();
            processSequence.ProcessList.Clear();

            processSequence.ProcessList.AddRange(oldSequence.Where((x, i) =>
            {
                return (i >= preMoveIndex) || (x.ProcessCase != RDP.Process.ProcessOneofCase.ArmExecutePlan);
            }));
            //DumpMsg(processSequence, "processSequence_after.json");

            return proc;
        }

        /// <summary>
        /// 后移开弧点
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> NextPointArc(MacroContext activityContext)
        {
            this.LogInfo("Start NextPointArc. ");

            // 读取R[151]
            var robot = NestWorkflow.Executor.CutRobot;
            int arcNum = robot.RpRobotInterface.ReadVarInt("R[151]");
            this.LogInfo($"R[151]={arcNum},表示第{arcNum}刀开弧。");
            // 如果当前暂存的切割路径起始刀索引和获取的不一样，则设置
            if (CurStartArcIndex != arcNum)
            {
                this.LogInfo($"当前切割路径起始刀为第[{CurStartArcIndex}], 设置成第[{arcNum}]刀。");
                CurStartArcIndex = arcNum;
                CuttingProcess = GetCuttingProcess(Nest, Macro, CurStartArcIndex);
            }

            //CuttingProcess = Robim.Data.Utility.FromJsonFile<RDP.Process>(@"H:\Downloads\CuttingProcess[0]_before.json");
            DumpMsg(CuttingProcess, $"CuttingProcess[{CurStartArcIndex}]_before.json", false);
            // 把切割路径跳点
            var nextPointArcProcess = GetNextPointArcProcess(CuttingProcess);
            ActivityResult aret = ActivityResult.Completed;
            if (null == nextPointArcProcess)
            {
                log.Error($"计算跳点后处理失败！");
                aret = ActivityResult.Failed;
            }
            else
            {
                CuttingProcess = nextPointArcProcess;
                DumpMsg(CuttingProcess, $"CuttingProcess[{CurStartArcIndex}]_after.json", false);
                // 不执行Reset而是执行base.Reset这样可以使得CuttingProcess不被复位
                base.Reset();
                var cutSrc = robot.GenerateRobotProgram(CuttingProcess);
                this.LogInfo($"生成切割后处理{cutSrc.Name},开始上传...");
                var bret = robot.UploadScript(cutSrc);
                if (!bret)
                {
                    this.LogError($"切割后处理{cutSrc.Name}上传失败！停止切割。");
                    aret = ActivityResult.Failed;
                }
                else
                {
                    this.LogInfo($"切割后处理{cutSrc.Name},上传成功。执行跳点起弧切割。");
                    //ar = await Cut(activityContext);
                    aret = await RunAsync(Actions.Cut, true);
                }
            }
            this.LogInfo($"End NextPointArc. ret={aret}");
            return aret;
        }


        public override Task<ActivityResult> RunAsync()
        {
            try
            {
                return base.RunAsync();
            }
            catch (Exception ex)
            {
                this.LogError($"宏加工执行失败。{ex}");
            }
            return null;// ActivityResult.Failed;
        }

        /// <summary>
        /// 不需要Macro数据的Action
        /// </summary>
        static HashSet<Actions> actionsDoNotRequireMacroData_ = new HashSet<Actions>
        {
            Actions.CartMoveToHomePosition,
            Actions.MoveToHomePosition,
        };
        protected override async Task<ActivityResult> RunAsync(Actions actionType, bool isInternalCall, Workflow.ActivityContext context = null)
        {
            var macro = null == context ? this.Macro : ((MacroContext)context).Data;
            if (null == macro)
            {
                this.LogWarn($"Macro为空，可能无法执行{actionType}.");
                // 如果需要Macro数据这里直接返回失败，避免后面实现中没判断引发异常
                if (!actionsDoNotRequireMacroData_.Contains(actionType))
                    return ActivityResult.Failed;
            }
            else
            {
                string runTag = actionType.ToString();
                var activity = GetActivity(actionType);
                if (null == activity)
                {
                    this.LogError($"找不到Activity{runTag}],无法执行!");
                    return ActivityResult.Failed;
                }

                if (macro.Tags.HasTag(runTag))
                {

                    if (activity.IsRepeatable)
                    {

                        this.LogWarn($"[{runTag}] 已经执行过了，怎么又执行了一次？");
                    }
                    else
                    {
                        this.LogWarn($"[{runTag}] 已经执行过了，不允许重复执行！");
                        return ActivityResult.Failed;
                    }
                }
                macro.Tags.AddTag(runTag);
            }
            return await base.RunAsync(actionType, isInternalCall, context);
        }

        /// <summary>
        /// 只执行一次actionType，如果已经执行过了则不会再执行
        /// </summary>
        /// <param name="actionType"></param>
        /// <param name="isInternalCall"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> RunOnceAsync(Actions actionType, bool isInternalCall = false, MacroContext context = null)
        {
            var macro = null == context ? this.Macro : ((MacroContext)context).Data;
            string runTag = actionType.ToString();
            if (macro.Tags.HasTag(runTag))
            {
                //this.LogWarn($"RunOnceAsync[{runTag}] 已经执行过了,不需要再执行");
                return ActivityResult.Failed;
            }

            return await RunAsync(actionType, isInternalCall, context);
        }


        /// <summary>
        /// 是否子activity已经完成
        /// </summary>
        /// <param name="childAction"></param>
        /// <returns></returns>
        public override bool IsDone(Actions childAction)
        {
            if (null == Macro)
                return false;
            string runTag = childAction.ToString();
            return Macro.Tags.HasTag(runTag);
        }

        /// <summary>
        /// 清除Macro补偿和加工标记等数据
        /// 恢复到初始状态
        /// </summary>
        /// <param name="macro"></param>
        public void Reset(Macro macro)
        {
            macro.AdjustedProcess = null;
            foreach (var childActivity in activities_)
            {
                // 不能重复执行的不清除
                //if(childActivity.IsRepeatable)
                {
                    Macro.Tags.RemoveTag(childActivity.ActionType.ToString());
                    Macro.Tags.RemoveTag(TAG_OFFCUT_CHECKED);
                }
            }
        }

        public override void Reset()
        {
            this.LogInfo("MacroWorkflow.Reset()");
            base.Reset();
            CuttingProcess = null;
            CurStartArcIndex = 0;
            //HasJumpedPointsCount = 0;
            WorkProcess = null;     // 重置补偿结果

            // 把所有action相关的tag清除
            if (null != Macro)
            {
                Reset(Macro);
            }
        }
        #endregion  // Actions


        /// <summary>
        /// 提取宏的首次推料轴值，不含联动切割的推料
        /// </summary>
        /// <param name="process"></param>
        /// <param name="maxExtVal"></param>
        protected float ExtractMacroPreparePushVal(Robim.Data.Process.Process process, int extIdx, out Pose refSys)
        {
            float[] extArr = new float[] { -99999999 };
            ArmExecutionData? pushData = ExtractMacroFirstLine(process);
            if (pushData == null)
            {
                throw new Exception("提取推料值失败");
            }
            extArr[0] = (float)pushData.TargetPoint[pushData.TargetPoint.Count - 1].ExternalAxis[extIdx];
            refSys = pushData.RefSys;
            return extArr[0];
        }
        protected float ExtractMacroPreparePushVal(Robim.Data.Process.Process process, int extIdx)
        {
            return ExtractMacroPreparePushVal(process, extIdx, out Pose refSys);
        }

        /// <summary>
        /// 提取第一个LINE
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        protected ArmExecutionData? ExtractMacroFirstLine(Robim.Data.Process.Process process)
        {
            ArmExecutionData firstLine = null;
            if (process.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence)
            {
                if (process.ProcessSequence.Name.Contains("HOME"))
                {
                    //忽略回home的外部轴
                    return null;
                }
                foreach (var subProcss in process.ProcessSequence.ProcessList)
                {
                    firstLine = ExtractMacroFirstLine(subProcss);
                    if (firstLine != null)
                    {
                        return firstLine;
                    }
                }
            }
            else if (process.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
            {
                foreach (var armExecutionData in process.ArmExecutePlan.ArmExecutionData)
                {
                    if (armExecutionData.Type == ArmExecutionData.Types.Type.Line)
                    {
                        firstLine = armExecutionData;
                        return firstLine;
                    }
                }
            }
            return null;
        }


        protected float ExtractLastLinePushVal(Robim.Data.Process.Process process, int extIdx, out Pose refSys)
        {
            float[] extArr = new float[] { -99999999 };
            ArmExecutionData? pushData = ExtractMacroLastLine(process);
            if (pushData == null)
            {
                throw new Exception("提取推料值失败");
            }
            extArr[0] = (float)pushData.TargetPoint[pushData.TargetPoint.Count - 1].ExternalAxis[extIdx];
            refSys = pushData.RefSys;
            return extArr[0];
        }
        protected float ExtractLastLinePushVal(Robim.Data.Process.Process process, int extIdx)
        {
            return ExtractLastLinePushVal(process, extIdx, out Pose refSys);
        }

        /// <summary>
        /// 提取最后一个LINE
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        protected ArmExecutionData? ExtractMacroLastLine(Robim.Data.Process.Process process)
        {
            ArmExecutionData lastLine = null;
            if (process.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence)
            {
                if (process.ProcessSequence.Name.Contains("HOME"))
                {
                    //忽略回home的外部轴
                    return null;
                }
                foreach (var subProcss in process.ProcessSequence.ProcessList)
                {
                    var line = ExtractMacroLastLine(subProcss);
                    if (line != null)
                    {
                        lastLine = line;
                    }
                }
                return lastLine;
            }
            else if (process.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
            {
                foreach (var armExecutionData in process.ArmExecutePlan.ArmExecutionData)
                {
                    if (armExecutionData.Type == ArmExecutionData.Types.Type.Line)
                    {
                        var line = armExecutionData;
                        lastLine = line;
                    }

                    return lastLine;
                }
            }
            return null;
        }

        /// <summary>
        /// 提取宏的最后推料值
        /// </summary>
        /// <param name="process"></param>
        /// <param name="extIdx"></param>
        /// <returns></returns>
        protected float ExtractMacroLastPushVal(Robim.Data.Process.Process process, int extIdx)
        {
            double extValue = int.MaxValue;
            ExtractMacroLastPushVal(process, extIdx, ref extValue);
            //if (extValue == int.MaxValue)
            //{
            //    return null;
            //}
            return (float)extValue;
        }

        /// <summary>
        /// 提取切割段的最后一个LINE
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        protected void ExtractMacroLastPushVal(Robim.Data.Process.Process process, int extIdx, ref double extVal)
        {
            if (process.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence)
            {
                if (process.ProcessSequence.Name.Contains("HOME"))
                {
                    //忽略回home的外部轴
                    return;
                }
                foreach (var subProcss in process.ProcessSequence.ProcessList)
                {
                    ExtractMacroLastPushVal(subProcss, extIdx, ref extVal);
                }
            }
            else if (process.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
            {
                foreach (var armExecutionData in process.ArmExecutePlan.ArmExecutionData)
                {
                    if (armExecutionData.Type == ArmExecutionData.Types.Type.Line)
                    {
                        extVal = armExecutionData.TargetPoint.Last().ExternalAxis[extIdx];
                    }
                }
            }
        }

        /// <summary>
        /// 计算当前零件的宏是否和压辊干涉，当前宏、切过的宏都有可能干涉
        /// </summary>
        /// <param name="macro"></param>
        /// <param name="rollerRange"></param>
        /// <param name="extIdx"></param>
        /// <returns></returns>
        /// <exception cref="Exception"></exception>
        protected bool RollerIntersectMacro(Macro macro, double[] rollerRange, int extIdx = 0)
        {
            //当前宏的初始推料位置
            float firstPushVal = ExtractMacroPreparePushVal(GetWorkProcess(macro), 0);
            //当前宏的推料值
            double[] curtMacroExtRange = MacroCutExtRange(macro, 0);
            //小车前后运动的幅度
            double[] extValOffset = [curtMacroExtRange[0] - firstPushVal, curtMacroExtRange[1] - firstPushVal];
            //当前宏是否联动切割
            //bool curtMacroCoordinateCut = Math.Abs(curtMacroExtRange[0] - curtMacroExtRange[0]) > 0.01;
            //查询当前宏、切割的宏
            List<Macro> preMacros = new List<Macro>();
            int curtPartIdx = CalcPartIndex(NestWorkflow.Nest, macro);
            Part part = NestWorkflow.Nest.Parts[curtPartIdx];
            List<Macro> partMacros = CollectPartMacros(part);
            for (int mIdx = 0; mIdx < partMacros.Count; mIdx++)
            {
                Macro macroItem = partMacros[mIdx];
                if (macroItem.Position == Macro.Types.Position.Mid && !HOLE_MACRO.Contains(macroItem.SerialNumber))
                {
                    //跳过非缺口中间宏
                    continue;
                }
                if (macroItem.Id == macro.Id)
                {
                    break;
                }
                preMacros.Add(partMacros[mIdx]);
            }
            preMacros.Add(macro);
            //计算每个宏的轮廓范围是否干涉
            for (int midx = 0; midx < preMacros.Count; midx++)
            {
                Macro macroItem = preMacros[midx];
                float[]? countorRange = MacroCountorRange(macroItem, true);
                if (countorRange == null)
                {
                    throw new Exception($"宏轮廓范围为空,宏名称：{macroItem.SerialNumber}，宏索引：{midx}，宏id:{macroItem.Id}");
                }
                //初始切割范围
                float[] prepareCutRange = [countorRange[0] + firstPushVal, countorRange[1] + firstPushVal];
                //联动切割范围
                double[] dynCutRange = { prepareCutRange[0] + extValOffset[0], prepareCutRange[1] + extValOffset[1] };
                if (dynCutRange[0] <= rollerRange[1] && dynCutRange[1] >= rollerRange[0])
                {
                    this.LogInfo($"宏和压辊干涉，干涉范围：{dynCutRange[0]:F3},{dynCutRange[1]:F3}，宏名称：{macroItem.SerialNumber}，宏索引：{midx}，宏id:{macroItem.Id}");
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 计算宏的轮廓x范围
        /// </summary>
        /// <param name="macro"></param>
        /// <returns></returns>
        //private float[]? MacroCountorRange(Macro macro)
        //{
        //    RDC.Parameter? lowerParameter = macro.PlannedProcess.Paramters.FirstOrDefault(x => x.Name == "macro_contour_x_lower");
        //    RDC.Parameter? upperParameter = macro.PlannedProcess.Paramters.FirstOrDefault(x => x.Name == "macro_contour_x_upper");
        //    if (lowerParameter == null || upperParameter == null)
        //    {
        //        return null;
        //    }
        //    return [float.Parse(lowerParameter.Value), float.Parse(upperParameter.Value)];
        //}


        /// <summary>
        /// 获取真实余料长度
        /// </summary>
        public virtual float GetRemnantLength(Nest nest)
        {
            float restLen = nest.Profile.ActualLength - nest.Profile.UsedLength;

            #region 余料计算逻辑调整2026-04-27
            // --------------------------- 2026-04-27 ----------------------------- //
            // 更新余料计算逻辑，之前的逻辑是如果有没切的宏，会把零件长度叠加到余料上
            // 目前临时修改为：
            // 1. 只处理最后一个宏不切的情况
            // 2. 如果最后一个宏不切，最后一个零件的长度包括余料的长度，余料长度为0
            var lastPart = nest.Parts.LastOrDefault();
            if (lastPart?.LeftMacro.Tags.Contains(TAG_SKIP_MACRO) == true)
            {

                log.Warn($"型材最后一个零件[{lastPart.SerialNumber}]宏[{lastPart.LeftMacro.SerialNumber}]跳过不切割，余料加到零件[{lastPart.SerialNumber}]上，余料长度为0，套料编号:{nest.SerialNumber}, 套料id:{nest.Id}");
                return 0;
            }
            log.Debug($"最后一个宏未跳过，余料为：{restLen:F2}=Profile.ActualLength({nest.Profile.ActualLength:F2})-Profile.UsedLength({nest.Profile.UsedLength:F2})");
            return restLen;
            // -------------------------------------------------------------------- //
            #endregion 余料计算逻辑调整2026-04-27

            //Macro macro = NestWorkflow.GetLastMacro(nest);
            //最后一个切过的端宏
            Macro? lastCutEndMacro = null;
            for (int i = nest.Parts.Count - 1; i >= 0; i--)
            {
                Part part = nest.Parts[i];
                if (!part.LeftMacro.Tags.Contains(TAG_SKIP_MACRO))
                {
                    lastCutEndMacro = part.LeftMacro;
                    break;
                }
                if (!part.RightMacro.Tags.Contains(TAG_SKIP_MACRO))
                {
                    lastCutEndMacro = part.RightMacro;
                    break;
                }
            }
            if (lastCutEndMacro == null)
            {
                restLen = nest.Profile.ActualLength;
                this.LogInfo($"余料长度：{restLen}，最后一个切割的端宏为空，返回整根型材的长度, 套料编号:{nest.SerialNumber}, 套料id:{nest.Id}");
                return restLen;
            }
            restLen = GetRemnantLength(nest, lastCutEndMacro);
            this.LogInfo($"余料长度：{restLen}，最后一个切割的端宏：宏编号:{lastCutEndMacro.SerialNumber},宏id:{lastCutEndMacro.Id},套料编号:{nest.SerialNumber},套料id:{nest.Id}");
            return restLen;
        }

        /// <summary>
        /// 计算指定宏后的余料长度
        /// </summary>
        /// <param name="nest"></param>
        /// <param name="macro"></param>
        /// <param name="lowerPoint ">取宏路径的最小值，值越小距离小车越近</param>
        /// <returns></returns>
        public float GetRemnantLength(Nest nest, Macro macro, bool lowerPoint = false)
        {
            float restLen = nest.Profile.ActualLength - nest.Profile.UsedLength;
            float[]? countorRange = MacroCountorRange(macro, true);
            if (countorRange != null)
            {
                if (macro.Position == Macro.Types.Position.Left)
                {
                    restLen = countorRange[0];
                }
                else
                {
                    if (lowerPoint)
                    {
                        restLen = countorRange[0];
                    }
                    else
                    {
                        restLen = countorRange[1];
                    }
                }
                this.LogInfo($"计算指定宏后的剩余长度，宏路径X范围:({countorRange[0]},{countorRange[1]}),宏编号：{macro.SerialNumber}，宏id:{macro.Id},套料编号:{nest.SerialNumber},套料id:{nest.Id}");
            }
            return restLen;
        }

        /// <summary>
        /// 更新零件长度
        /// </summary>
        /// <param name="nest"></param>
        public void UpdatePartLength(Nest nest)
        {
            foreach (var part in nest.Parts)
            {
                float partLength = GetPartLength(nest, part);
                part.ActualLength = partLength;
            }
        }

        /// <summary>
        /// 计算零件长度，考虑跳过的宏，取距离当前零件最近的两端，差值作为实际零件长度
        /// </summary>
        /// <param name="nest"></param>
        /// <param name="part">当前零件</param>
        /// <returns></returns>
        /// <exception cref="Exception"></exception>
        public float GetPartLength(Nest nest, Part part)
        {
            //this.LogInfo($"计算零件长度, 零件编号:{part.SerialNumber}，零件id:{part.Id}, 套料编号:{nest.SerialNumber}, 套料id:{nest.Id}");
            float partLen = part.Length;
            if (nest.Parts.Count <= 0)
            {
                throw new Exception($"计算零件长度失败，套料中零件为空, 套料编号:{nest.SerialNumber}, 套料id:{nest.Id}");
            }
            //当前零件左右端都切了
            if (!part.RightMacro.Tags.Contains(TAG_SKIP_MACRO) && !part.LeftMacro.Tags.Contains(TAG_SKIP_MACRO))
            {
                this.LogInfo($"计算零件长度，没有跳过的宏，零件长度：{part.Length}, 零件编号:{part.SerialNumber}，零件id:{part.Id}, 套料编号:{nest.SerialNumber}, 套料id:{nest.Id}");
                return part.Length;
            }

            #region 零件长度计算逻辑调整2026-04-27
            // --------------------------- 2026-04-27 ----------------------------- //
            // 更新 零件长度计算逻辑，之前的逻辑是如果有没切的宏，会把零件长度叠加到余料上
            // 目前临时修改为：
            // 1. 只处理最后一个宏不切的情况
            // 2. 如果最后一个宏不切，最后一个零件的长度包括余料的长度，余料长度为0
            var lastPart = nest.Parts.LastOrDefault();
            if(part.SerialNumber == lastPart?.SerialNumber && 
              lastPart?.LeftMacro.Tags.Contains(TAG_SKIP_MACRO) == true)
            {
                partLen = part.Length + (nest.Profile.ActualLength - nest.Profile.UsedLength);
                log.Warn($"零件[{lastPart.SerialNumber}]为最后一个零件，宏[{lastPart.LeftMacro.SerialNumber}]跳过不切割，" +
                         $"余料加到零件[{lastPart.SerialNumber}]上，" +
                         $"零件长度为：{partLen}=PartLength({part.Length})+({nest.Profile.ActualLength} - {nest.Profile.UsedLength})");
                return partLen;
            }
            log.Debug($"零件[{part.SerialNumber}]长度为：{partLen}");
            return partLen;
            #endregion 零件长度计算逻辑调整2026-04-27

            //当前零件右端宏之前的最后一个切割的端宏
            Macro? leftMacro = null;
            //当前零件左端宏之后的第一个切割的端宏
            Macro? rightMacro = null;
            //当前零件索引
            int curtPartIdx = -1;
            for (int i = 0; curtPartIdx < nest.Parts.Count; i++)
            {
                if (nest.Parts[i].Id == part.Id)
                {
                    curtPartIdx = i;
                    break;
                }
            }
            if (curtPartIdx < 0)
            {
                throw new Exception($"计算零件长度失败，零件不在当前套料中, 零件编号:{part.SerialNumber}，零件id:{part.Id}, 套料编号:{nest.SerialNumber}, 套料id:{nest.Id}");
            }
            if (!part.RightMacro.Tags.Contains(TAG_SKIP_MACRO))
            {
                leftMacro = part.RightMacro;
            }
            else if (curtPartIdx > 0)
            {
                for (int i = 0; i < curtPartIdx; i++)
                {
                    Part prePart = nest.Parts[i];
                    if (!prePart.RightMacro.Tags.Contains(TAG_SKIP_MACRO))
                    {
                        leftMacro = part.RightMacro;
                    }
                    if (!prePart.LeftMacro.Tags.Contains(TAG_SKIP_MACRO))
                    {
                        leftMacro = part.LeftMacro;
                    }
                }
            }
            if (!part.LeftMacro.Tags.Contains(TAG_SKIP_MACRO))
            {
                rightMacro = part.LeftMacro;
            }
            else if (curtPartIdx + 1 <= nest.Parts.Count)
            {
                for (int i = curtPartIdx + 1; i < nest.Parts.Count; i++)
                {
                    Part nextPart = nest.Parts[i];
                    if (!nextPart.RightMacro.Tags.Contains(TAG_SKIP_MACRO))
                    {
                        rightMacro = part.RightMacro;
                        break;
                    }
                    if (!nextPart.LeftMacro.Tags.Contains(TAG_SKIP_MACRO))
                    {
                        rightMacro = part.LeftMacro;
                        break;
                    }
                }
            }
            //零件实际左右端的X, 左大右小
            float leftX = nest.Profile.ActualLength;
            float rightX = 0;
            if (leftMacro != null)
            {
                float[]? leftXRangeArr = MacroCountorRange(leftMacro, true);
                //取轮廓最左端
                leftX = leftXRangeArr[1];
            }
            if (rightMacro != null)
            {
                float[]? leftXRangeArr = MacroCountorRange(rightMacro, true);
                //取轮廓最右端
                leftX = leftXRangeArr[0];
            }
            partLen = Math.Abs(leftX - rightX);
            this.LogInfo($"计算零件长度，有跳过的宏，零件长度：{partLen}=({leftX} - {rightX}), leftMacro:{leftMacro?.SerialNumber},{leftMacro?.Id}, rightMacro:{rightMacro?.SerialNumber},{rightMacro?.Id}, 零件编号:{part.SerialNumber}，零件id:{part.Id}, 套料编号:{nest.SerialNumber}, 套料id:{nest.Id}");
            return partLen;
        }

        /// <summary>
        /// 计算宏轮廓X范围
        /// </summary>
        /// <param name="macro"></param>
        /// <param name="useProfileOffset">是否考虑作用在推料上的补偿</param>
        /// <param name="cutIndex"></param>
        /// <returns></returns>
        /// <exception cref="Exception"></exception>
        public static float[]? MacroCountorRange(Macro macro, bool useProfileOffset = false, int? cutIndex = null)
        {
            RDP.Process craftProcess = macro.Process;
            if (craftProcess == null)
            {
                return null;
            }
            if (cutIndex != null)
            {
                if (cutIndex < 0)
                {
                    cutIndex = null;
                    log.Info($"提取宏X范围，刀索引{cutIndex}<0，默认计算整个宏，MacroId:{macro.Id}");
                }
                else if (cutIndex >= craftProcess.ProcessSequence.ProcessList.Count)
                {
                    cutIndex = craftProcess.ProcessSequence.ProcessList.Count - 1;
                    log.Info($"提取宏X范围，刀索引{cutIndex}超过总刀数{craftProcess.ProcessSequence.ProcessList.Count}，默认计算最后一刀，MacroId:{macro.Id}");
                }
            }
            //宏轮廓X范围
            double xlower = int.MaxValue;
            double xupper = int.MinValue;
            //foreach (var oneCutProcess in craftProcess.ProcessSequence.ProcessList)
            for (int i = 0; i < craftProcess.ProcessSequence.ProcessList.Count; i++)
            {
                if (cutIndex != null && i != cutIndex)
                {
                    log.Info($"提取宏X范围，刀索引{cutIndex},跳过当前刀索引：{i}，MacroId:{macro.Id}");
                    continue;
                }
                var oneCutProcess = craftProcess.ProcessSequence.ProcessList[i];
                if (oneCutProcess.ProcessSequence.Name.Contains("RP_GO_HOME"))
                {
                    continue;
                }
                RDP.ProcToolOperation toolOperation = null;
                foreach (var p in oneCutProcess.ProcessSequence.ProcessList)
                {
                    if (p.ProcessCase == RDP.Process.ProcessOneofCase.ArmMoveLine)
                    {
                        if (toolOperation == null)
                        {
                            continue;
                        }
                        if (toolOperation.Value == 0)
                        {
                            //一刀只有一组开关弧
                            continue;
                        }
                        if (toolOperation.Value == 1)
                        {
                            //只取开弧后的点
                            foreach (var waypoint in p.ArmMoveLine.WaypointList)
                            {
                                if (waypoint.Pose.Position.X < xlower)
                                {
                                    xlower = waypoint.Pose.Position.X;
                                }
                                if (waypoint.Pose.Position.X > xupper)
                                {
                                    xupper = waypoint.Pose.Position.X;
                                }
                            }
                        }
                    }
                    else if (p.ProcessCase == RDP.Process.ProcessOneofCase.ToolOperation)
                    {
                        toolOperation = p.ToolOperation;
                    }
                }
            }
            if (Math.Abs(xlower - int.MaxValue) < 0.001 || Math.Abs(xupper - int.MinValue) < 0.001)
            {
                string msg = $"提取宏X范围失败，刀索引{cutIndex}，MacroCountorRange:[{xlower},{xupper}]，MacroId:{macro.Id}";
                log.Info(msg);
                throw new Exception(msg);
            }
            if (useProfileOffset)
            {
                double offset = 0;
                //考虑型材长度补偿、零件长度补偿等作用在推料上的补偿
                //原始推料
                double originPushVal = ExtractMacroLastExtVal(macro.PlannedProcess);
                //前推料值
                double curtPushVal = ExtractMacroLastExtVal(GetWorkProcess(macro));
                offset = originPushVal - curtPushVal;
                double xlowerTemp = xlower;
                double xupperTemp = xupper;
                xlower = xlower + offset;
                xupper = xupper + offset;
                log.Info($"MacroCountorRange:[{xlowerTemp},{xupperTemp}],MacroCountorRangeOffset:[{xlower},{xupper}],Offset:{offset}，originPushVal:{originPushVal},curtPushVal:{curtPushVal},MacroId:{macro.Id}");
            }
            return new float[] { (float)xlower, (float)xupper };
        }

        /// <summary>
        /// 提取切割路径中的最后一个推料值
        /// </summary>
        /// <param name="macro"></param>
        /// <exception cref="NotImplementedException"></exception>
        private static double ExtractMacroLastExtVal(RDP.Process process)
        {
            double extValue = 0;
            ExtractMacroLastExtVal(process, ref extValue);
            return extValue;
        }

        /// <summary>
        /// 提取加工段中的最后一个line
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        protected static void ExtractMacroLastExtVal(RDP.Process process, ref double extValue)
        {
            if (process.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence)
            {
                if (process.ProcessSequence.Name.Contains("HOME"))
                {
                    //忽略回home的外部轴
                    return;
                }
                foreach (var subProcss in process.ProcessSequence.ProcessList)
                {
                    ExtractMacroLastExtVal(subProcss, ref extValue);
                }
            }
            else if (process.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
            {
                foreach (var armExecutionData in process.ArmExecutePlan.ArmExecutionData)
                {
                    if (armExecutionData.Type == ArmExecutionData.Types.Type.Line)
                    {
                        extValue = armExecutionData.TargetPoint.Last().ExternalAxis[0];
                    }
                }
            }
        }

        /// <summary>
        /// 每一刀的范围
        /// </summary>
        /// <param name="macro"></param>
        /// <param name="cutIdx"></param>
        /// <returns></returns>
        //protected float[]? OneCutCountorRange(Macro macro, int cutIdx)
        //{
        //    RDP.Process plannedProcess = macro.PlannedProcess;
        //    var oneCutProcess = plannedProcess.ProcessSequence.ProcessList[cutIdx];
        //    RDC.Parameter? lowerParameter = oneCutProcess.Paramters.FirstOrDefault(x => x.Name == "macro_contour_x_lower");
        //    RDC.Parameter? upperParameter = oneCutProcess.Paramters.FirstOrDefault(x => x.Name == "macro_contour_x_upper");
        //    if (lowerParameter == null || upperParameter == null)
        //    {
        //        return null;
        //    }
        //    return [float.Parse(lowerParameter.Value), float.Parse(upperParameter.Value)];
        //}

        /// <summary>
        /// 计算宏的推料范围
        /// </summary>
        /// <param name="macro"></param>
        /// <param name="extIdx"></param>
        /// <returns></returns>
        protected double[] MacroCutExtRange(Macro macro, int extIdx)
        {
            double[] extRange = new double[2] { int.MaxValue, int.MinValue };
            RDP.Process plannedProcess = GetWorkProcess(macro);
            for (int i = 0; i < plannedProcess.ProcessSequence.ProcessList.Count; i++)
            {
                double[] oneCutExtRange = MacroCutExtRange(macro, i, extIdx);
                extRange[0] = Math.Min(oneCutExtRange[0], extRange[0]);
                extRange[1] = Math.Max(oneCutExtRange[1], extRange[1]);
            }
            this.LogInfo($"宏外部轴范围：{extRange[0]},{extRange[1]}, 宏：{macro.SerialNumber}，宏id：{macro.Id}");
            return extRange;
        }

        /// <summary>
        /// 计算宏的每一刀的外部轴范围
        /// </summary>
        /// <param name="macro"></param>
        /// <returns></returns>
        protected double[] MacroCutExtRange(Macro macro, int cutIdx, int extIdx)
        {
            double[] rangeArr = new double[2] { int.MaxValue, int.MinValue };
            RDP.Process plannedProcess = GetWorkProcess(macro);
            var oneCutProcess = plannedProcess.ProcessSequence.ProcessList[cutIdx];
            if (oneCutProcess.ProcessSequence.Name.Contains("RP_GO_HOME"))
            {
                this.LogInfo($"每一刀的外部轴范围，不是切割路径，宏：{macro.SerialNumber}, 刀索引：{cutIdx}，宏id：{macro.Id}");
                return rangeArr;
            }
            ProcToolOperation toolOperation = null;
            foreach (var p in oneCutProcess.ProcessSequence.ProcessList)
            {
                if (p.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
                {
                    if (toolOperation == null)
                    {
                        continue;
                    }
                    if (toolOperation.Value == 0)
                    {
                        break;
                    }
                    foreach (var executionData in p.ArmExecutePlan.ArmExecutionData)
                    {
                        if (executionData.Type == ArmExecutionData.Types.Type.Line)
                        {
                            foreach (var targetPoint in executionData.TargetPoint)
                            {
                                double extVal = targetPoint.ExternalAxis[extIdx];
                                if (extVal < rangeArr[0])
                                {
                                    rangeArr[0] = extVal;
                                }
                                if (targetPoint.ExternalAxis[extIdx] > rangeArr[1])
                                {
                                    rangeArr[1] = extVal;
                                }
                            }
                        }
                    }
                }
                else if (p.ProcessCase == RDP.Process.ProcessOneofCase.ToolOperation)
                {
                    toolOperation = p.ToolOperation;
                }
            }
            this.LogInfo($"每一刀的外部轴范围，外部轴范围：{rangeArr[0]},{rangeArr[1]}, 宏：{macro.SerialNumber}, 刀索引：{cutIdx}，宏id：{macro.Id}");
            return rangeArr;
        }

        /// <summary>
        /// 回到切割的起始点
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> MoveToStartPoint(MacroContext activityContext)
        {
            if (IsUnclamped())
            {
                log.Warn($"脱手宏的执行起点是home点，执行回Home ...");
                return await GoArmHome(activityContext);
            }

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
                        var targetPoint = exeData.TargetPoint.First();
                        firstJoints.Position.AddRange(targetPoint.Positions);
                        firstJoints.Position.AddRange(targetPoint.ExternalAxis);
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

            return await GoCustomPose(activityContext, firstJoints, "RP_GO_START_POINT");
        }

        /// <summary>
        /// 走到切割的终点
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> MoveToEndPoint(MacroContext activityContext)
        {
            RDP.Pose? refSys = null;
            RDP.Pose? lastPose = null;
            RDP.TargetPoint? lastTargetPoint = null;
            WorkProcess.ForEach<RDP.ProcArmExecutePlan>((x) =>
            {
                foreach (var exeData in x.ArmExecutionData)
                {
                    if (exeData.Type == ArmExecutionData.Types.Type.Line)
                    {
                        lastTargetPoint = exeData.TargetPoint.Last();
                        refSys = exeData.RefSys;
                    }
                }
                return true;
            });
            if (null == lastTargetPoint)
            {
                this.LogError($"找不到可以用的Line数据，无法找到最后一个点");
                return ActivityResult.Failed;
            }
            if (null == refSys)
            {
                this.LogError($"找到的Line数据缺少参考坐标系refSys。");
                return ActivityResult.Failed;
            }
            lastPose = lastTargetPoint.Pose.Clone();
            log.Info($"最后一个点:{lastPose.ToStr()},refSys={refSys.ToStr()}");
            // 这里应该给工艺坐标就可以
            //lastPose = lastPose.Multiply(refSys);   // 变成世界坐标系
            //log.Info($"最后一个点世界坐标为:{lastPose.ToStr()}");

            return await GoCustomPose(activityContext, lastPose, "RP_GO_END_POINT");
        }
        #region Compensation
        /// <summary>
        /// 根据配置参数进行补偿
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> ApplyCompensationParam(MacroContext activityContext)
        {
            log.Info($"Start - 根据配置参数进行补偿:零件[{PartIndex + 1}]宏[{MacroIndex + 1}]");
            ApplyCompensationParam(WorkProcess);
            log.Info($"End - 根据配置参数进行补偿:零件[{PartIndex + 1}]宏[{MacroIndex + 1}]");
            return await Task.FromResult(ActivityResult.Completed);
        }

        public bool ApplyCompensationParam(RDP.Process? process)
        {
            var compParam = NestWorkflow.LocalConfig.Compensation;
            if (compParam is null)
            {
                this.LogError("补偿参数Compensation为空，无法补偿。");
                return false;
            }
            if (compParam.CompensationLocation is null)
            {
                this.LogError("补偿参数CompensationLocation为空，无法补偿。");
                return false;
            }
            //compParam.CompensationPartLength.LeftNegativeBevel
            var macroPosition = GetMacroPosition();
            log.Info($"GetMacroPosition={RP.Common.Utility.EnumFlagPrinter.ToFlagNames(macroPosition)}; Macro.Position={Macro.Position}");
            foreach (var proc in process?.ProcessSequence?.ProcessList!)
            {
                RDP.Cutting.BevelType bevelType = RDP.Cutting.BevelType.None;
                // 面板
                if (proc.HasTag("OnFlange", 3))
                {
                    bevelType = Macro.FlangeBevelType;
                }
                // 腹板
                else if (proc.HasTag("OnWeb", 3))
                {
                    bevelType = Macro.WebBevelType;
                }
                // 两个面都有
                else if (proc.HasTag("Mix", 3))
                {
                    if (Macro.FlangeBevelType != Macro.WebBevelType)
                    {
                        this.LogWarn($"Mix类型，WebBevelType={Macro.WebBevelType}，但是FlangeBevelType={Macro.FlangeBevelType}，不一致。取WebBevelType{Macro.WebBevelType}");
                    }
                    bevelType = Macro.WebBevelType;
                }
                else
                {
                    this.LogWarn($"发现无面板信息的process!Tag={string.Join(", ", proc.Tags)}");
                    continue;
                }

                ApplyCompensationParam(proc, NestWorkflow.LocalConfig.Compensation, macroPosition, bevelType);
            }

            return true;
        }

        /// <summary>
        /// 根据补偿配置对Process进行补偿
        /// </summary>
        /// <param name="process"></param>
        /// <param name="compensationParam"></param>
        /// <param name="macroPosition"></param>
        /// <param name="bevelType"></param>
        public bool ApplyCompensationParam(RDP.Process? process, RDP.Cutting.Compensation compensationParam,
            WorkflowConfig.Types.MacroPosition macroPosition, RDP.Cutting.BevelType bevelType)
        {
            // x方向由零件长度补偿来做
            float offsetX = 0;
            float offsetY = 0;
            float offsetZ = 0;
            string macroTypeStr = "";
            // 脱手宏
            if (macroPosition.HasFlag(WorkflowConfig.Types.MacroPosition.UnClamped))
            {
                macroTypeStr = "脱手宏";
                if (bevelType == BevelType.TopBevel)            // 正破口
                {
                    offsetY = compensationParam.CompensationLocation.UnclampPositiveBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.UnclampPositiveBevelMacroZOffset;
                }
                else if (bevelType == BevelType.BottomBevel)    // 反破口
                {
                    offsetY = compensationParam.CompensationLocation.UnclampNegativeBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.UnclampNegativeBevelMacroZOffset;
                }
                else                                            // 直切
                {
                    offsetY = compensationParam.CompensationLocation.UnclampOrthoBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.UnclampOrthoBevelMacroZOffset;
                }
            }
            // 左端宏,GEN的左右和用户面对设备时的左右时反对，这里为了习惯，对调一下匹配
            else if (macroPosition.HasFlag(WorkflowConfig.Types.MacroPosition.Right))
            {
                macroTypeStr = "左端宏";
                if (bevelType == BevelType.TopBevel)
                {
                    offsetY = compensationParam.CompensationLocation.LeftPositiveBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.LeftPositiveBevelMacroZOffset;
                }
                else if (bevelType == BevelType.BottomBevel)
                {
                    offsetY = compensationParam.CompensationLocation.LeftNegativeBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.LeftNegativeBevelMacroZOffset;
                }
                else
                {
                    offsetY = compensationParam.CompensationLocation.LeftOrthoBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.LeftOrthoBevelMacroZOffset;
                }
            }
            // 右端宏（非脱手宏），GEN的左右和用户面对设备时的左右时反对，这里为了习惯，对调一下匹配
            else if (macroPosition.HasFlag(WorkflowConfig.Types.MacroPosition.Left))
            {
                macroTypeStr = "右端宏（非脱手宏）";
                if (bevelType == BevelType.TopBevel)
                {
                    offsetY = compensationParam.CompensationLocation.RightPositiveBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.RightPositiveBevelMacroZOffset;
                }
                else if (bevelType == BevelType.BottomBevel)
                {
                    offsetY = compensationParam.CompensationLocation.RightNegativeBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.RightNegativeBevelMacroZOffset;
                }
                else
                {
                    offsetY = compensationParam.CompensationLocation.RightOrthoBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.RightOrthoBevelMacroZOffset;
                }
            }
            // 中间宏
            else if (macroPosition.HasFlag(WorkflowConfig.Types.MacroPosition.Mid))
            {
                macroTypeStr = "中间宏";
                if (bevelType == BevelType.TopBevel)
                {
                    offsetY = compensationParam.CompensationLocation.MidPositiveBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.MidPositiveBevelMacroZOffset;
                }
                else if (bevelType == BevelType.BottomBevel)
                {
                    offsetY = compensationParam.CompensationLocation.MidNegativeBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.MidNegativeBevelMacroZOffset;
                }
                else
                {
                    offsetY = compensationParam.CompensationLocation.MidOrthoBevelMacroYOffset;
                    offsetZ = compensationParam.CompensationLocation.MidOrthoBevelMacroZOffset;
                }
            }

            // 型材第一个宏（型材左）
            if (macroPosition.HasFlag(WorkflowConfig.Types.MacroPosition.First))
            {
                macroTypeStr = "型材第一个宏_" + macroTypeStr;
                var deltaX = compensationParam.CompensationLocation.ProfileLeftMacroXOffset;
                var deltaY = compensationParam.CompensationLocation.ProfileLeftMacroYOffset;
                var deltaZ = compensationParam.CompensationLocation.ProfileLeftMacroZOffset;
                offsetX += deltaX;
                offsetY += deltaY;
                offsetZ += deltaZ;
                if (Math.Abs(deltaX) > 0.000001f || Math.Abs(deltaY) > 0.000001f || Math.Abs(deltaZ) > 0.000001f)
                {
                    log.Info($"型材第一个宏，应用ProfileLeftMacro补偿，offsetX={deltaX:F2}, offsetY={deltaY:F2}, offsetZ={deltaZ:F2}");
                }
            }
            else if (macroPosition.HasFlag(WorkflowConfig.Types.MacroPosition.Last))
            {
                macroTypeStr = "型材最后一个宏_" + macroTypeStr;
                var deltaX = compensationParam.CompensationLocation.ProfileRightMacroXOffset;
                var deltaY = compensationParam.CompensationLocation.ProfileRightMacroYOffset;
                var deltaZ = compensationParam.CompensationLocation.ProfileRightMacroZOffset;
                offsetX += deltaX;
                offsetY += deltaY;
                offsetZ += deltaZ;
                if (Math.Abs(deltaX) > 0.000001f || Math.Abs(deltaY) > 0.000001f || Math.Abs(deltaZ) > 0.000001f)
                {
                    log.Info($"型材最后一个宏，叠加ProfileRightMacro补偿，offsetX={deltaX:F2}, offsetY={deltaY:F2}, offsetZ={deltaZ:F2}");
                }
            }

            this.LogInfo($"按照类型【{macroTypeStr}】坡口【{bevelType}】补偿：x={offsetX:F2}, y={offsetY:F2},z={offsetZ:F2}");
            DumpMsg(process, $"BeforeApplyPositionCompensation.json", true);
            ApplyPositionCompensation(process, offsetX, offsetY, offsetZ, true);
            DumpMsg(process, $"AfterApplyPositionCompensation.json", true);

            return true;
        }

        /// <summary>
        /// 根据Pose对Process进行位置补偿
        /// </summary>
        /// <param name="process">需要补偿的Process</param>
        /// <param name="adjustPose">补偿的相对位置</param>
        /// <param name="selfModify">是否在Process自身进行修改</param>
        /// <returns></returns>
        public static RDP.Process ApplyPositionCompensation(RDP.Process process, RDP.Pose adjustPose, bool selfModify = false)
        {
            // 机器人的world吗？向下是世界的正向X，往进料口是Z， 向上X-,向左Z-,向外Y+
            // X跟机械臂世界坐标系的Z是反着的，                向上X+,向左Z+,向外Y+
            // 补偿坐标系，                                 向上Z+，向左X+,向外Y+
            // 手工把工件坐标到用户坐标转换一下(根据实际测试来的，以上用户坐标可能描述有误）
            var poseByWorkpiece = RDP.ProcessExtension.CreatePoseWithEuler(
                -adjustPose.Position.X,
                -adjustPose.Position.Y,
                adjustPose.Position.Z,
                0, 0, 0
                );

            //DumpMsg(process, "ApplyPositionCompensation_before.json", false);
            var compensatedProcess = process.Transform(poseByWorkpiece, selfModify);
            //DumpMsg(compensatedProcess, "ApplyPositionCompensation_after.json", false);

            return compensatedProcess;
        }

        /// <summary>
        /// 对Process进行x,y,z位置补偿
        /// </summary>
        /// <param name="process">需要补偿的Process</param>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <param name="z"></param>
        /// <param name="selfModify">是否在Process自身进行修改</param>
        /// <returns></returns>
        public static RDP.Process ApplyPositionCompensation(RDP.Process process, float x, float y, float z, bool selfModify = false)
        {
            RDP.Pose adjustPose = RDP.ProcessExtension.CreatePoseWithEuler(x, y, z, 0, 0, 0);
            return ApplyPositionCompensation(process, adjustPose, selfModify);
        }


        public virtual async Task<int> GetShortPartBinNumAsync(Part? part)
        {
            return 0;
        }
        #endregion Compensation


        /// <summary>
        /// 是否是右端宏
        /// </summary>
        /// <returns></returns>
        public bool IsRightMacro()
        {
            return (PartWorkflow?.CurMacroIndex == 0);
        }

        /// <summary>
        /// 宏废料检查，
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual Task<ActivityResult> CheckOffcut(MacroContext activityContext)
        {
            //return Task.FromResult(ActivityResult.Completed);

            // 检测前先把上次检测失败的标记去掉，重新检测
            Macro?.Tags.Remove(TAG_OFFCUT_CHECKED_FAILD);

            // 只判断右端宏（零件切的第一个宏）
            if(!IsRightMacro())
            {
                return Task.FromResult(ActivityResult.Completed);
            }
            // 如果工艺没计算废料数据则补处理
            if(Part?.RightMacroOffcut == null)
            {
                return Task.FromResult(ActivityResult.Completed);
            }

            float MAX_OFFCUT_LENGTH = 500;
            if(Nest?.NestParam?.MaxScrapChunkLength > 0)
            {
                MAX_OFFCUT_LENGTH = Nest.NestParam.MaxScrapChunkLength;
            }
            // 废料长度检测
            if(Part?.RightMacroOffcut.SegmentLength <= MAX_OFFCUT_LENGTH)
            {
                return Task.FromResult(ActivityResult.Completed);
            }

            string logInfo = $"检查到零件[{PartIndex + 1}]宏[{MacroIndex + 1}]前端废料长度={Part?.RightMacroOffcut.SegmentLength:F2}大于最大长度：{MAX_OFFCUT_LENGTH:F2}";
            // 如果已经处理过了，下次成功
            if (Macro.Tags.Contains(TAG_OFFCUT_CHECKED))
            {
                log.Warn($"{logInfo},已经处理过:{TAG_OFFCUT_CHECKED}。");
                return Task.FromResult(ActivityResult.Completed);
            }

            if (NestWorkflow.IsFirstMacro)
            {
                log.Warn($"型材第一个宏理论上不会出现废料长度超出最大值的情况，先不用提示人工处理，等待工艺完善。");
                return Task.FromResult(ActivityResult.Completed);
            }

            log.Warn(logInfo);
            log.Error($"！！！！请人工处理，把废料拿掉，不然会引起堵料或者撞击危险！！！");
            Macro.Tags.Add(TAG_OFFCUT_CHECKED);
            Macro.Tags.Add(TAG_OFFCUT_CHECKED_FAILD);

            return Task.FromResult(new ActivityResult(ActivityState.Failed, logInfo));
        }
    }
}
