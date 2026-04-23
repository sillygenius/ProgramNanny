using Org.BouncyCastle.Ocsp;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using RP.Log;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using static Robim.Device.PLC.ProfilePLC;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.ZhongYuan_b
{
    /// <summary>
    /// Nest加工流程
    /// </summary>
    public class NestWorkflow : Robim.Execution.ProfileCutting.NestWorkflow
    {
        #region Properties
        //protected Robim.Device.PLC.PlcHostService UnloadService = new Robim.Device.PLC.PlcHostService();

        public NestUnloadWorkflow UnloadWorkflow { get; protected set; }

        #endregion  Properties


        #region Constructor
        /// <summary>
        /// NestWorkflow 构造函数
        /// </summary>
        public NestWorkflow(WorkflowConfig? config = null)
            : base(config)
        {

        }

        public override void Initialize()
        {
            base.Initialize();

            // 初始化下料服务
            //var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            //UnloadService.Init(ZYB_NodeID_出料控制字节, ZYB_NodeID_出料上位机状态字节, plc, OnUnloadCmd, OnBeforeUnloadCmdAck);
        }

        public override bool Init(Robim.Data.Device.ProductionLineInfo productionLineInfo = null)
        {
            var ret = base.Init(productionLineInfo);

            // 只有切割才初始化下料服务
            if (Config?.LineCapability?.Cutting == true)
            {
                // 初始化下料服务
                UnloadWorkflow = new NestUnloadWorkflow(this);
                UnloadWorkflow.Initialize();
            }
            return ret;

        }

        #endregion  Constructor

        #region EventHandler

        public async Task<ActivityResult> PickWorkpiece(NestContext activityContext)
        {
            return await CallPostScript("小车抓取工件", "RP_PICK_WORKPIECE", "A_AUTO_PICK_WORKPIECE",
                (Robim.Data.Process.Process scriptProcess) =>
                {
                    var nest = Nest;
                    AddSetVar(scriptProcess, 172, (float)nest.Profile.RawLength, "小车夹料型材理论长度");
                },
                "robot");
        }

        public async Task<ActivityResult> PushWorkpiece(NestContext activityContext)
        {
            return await CallPostScript("小车型材推料", "RP_PUSH_WORKPIECE", "A_AUTO_PUSH_WORK", null, "robot");
        }

        public async Task<ActivityResult> CartGoHome(NestContext activityContext)
        {
            return await CallPostScript("执行夹料小车回原点", "RP_CART_GO_HOME", postScriptName: "A_E3_GOHOME", null, "robot");
        }

        public async Task<ActivityResult> RobotGoToRepairPosition(NestContext activityContext)
        {
            return await CallPostScript("机器人回维修位", "RP_GO_TO_REPAIR_POS", postScriptName: "A_SERVICE_SLOT", null, "robot");
        }

        private readonly SemaphoreSlim _cutControlGate = new(1, 1);

        protected override async Task OnPlcCutControlByteChangedAsync(object? sender, int e)
        {
            if (!await _cutControlGate.WaitAsync(0))
            {
                log.Warn("上一次[切割]请求还在处理中，忽略本次PLC请求。");
                return;
            }

            try
            {
                await OnPlcCutControlByteChangedAsyncImpl(sender, e);
            }
            catch (Exception ex)
            {
                log.Error($"执行OnPlcCutControlByteChangedAsyncImpl出错{ex}");
            }
            finally
            {
                _cutControlGate.Release();
            }
        }

        protected async Task OnPlcCutControlByteChangedAsyncImpl(object? sender, int e)
        {
            // 只处理 控制字节 为 请求执行 的
            if ((int)切割控制字节_Value.请求执行 != e)
            {
                this.LogDebug($"切割控制字节 = {e} 不等于 {切割控制字节_Value.请求执行}({(int)切割控制字节_Value.请求执行}), 忽略 。。。");
                //ret = ActivityResult.Failed;
                return;
            }

            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            ActivityResult ret = ActivityResult.Completed;
            bool bret = false;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

            // Step1 读取切割控制字节和参数
            int partIdx = plc.ReadValue<Int16>(NodeID_切割工位零件索引, true);
            int macroIdx = plc.ReadValue<Int16>(NodeID_切割工位宏索引, true);
            ZY_切割参数字节_Value param = (ZY_切割参数字节_Value)plc.ReadValue<Byte>(NodeID_切割参数字节1, true);
            this.LogInfo($"收到切割控制字节={e},partIdx={partIdx}, macroId={macroIdx},切割参数字节 ={param}({(int)param})");
            int controlByte = await plc.ReadValueAsync<Byte>(NodeID_切割控制字节, true);
            if (controlByte != e)
            {
                this.LogWarn($"读取实际控制字节为{controlByte},OPCUA库误报了吧？忽略本次PLC请求。");
                //ret = ActivityResult.Failed;
                return;
            }

            // Step2 写入收到控制字节信号等待等待控制字节清零OK
            bret = plc.WriteValue(NodeID_上位机切割状态字节, (Byte)上位机切割状态字节_Value.收到控制字节, true);
            this.LogInfo($"写入上位机切割状态字节={(int)上位机切割状态字节_Value.收到控制字节},表示上位机收到切割控制字节。并等待控制字节清零。。。");
            controlByte = e;
            if ((CancellationToken.IsCancellationRequested))
            {
                CancellationTokenSource = new CancellationTokenSource();
            }
            while (controlByte != 0 && !CancellationToken.IsCancellationRequested)
            {
                Thread.Sleep(100);
                controlByte = await plc.ReadValueAsync<Byte>(NodeID_切割控制字节, true);
            }
            this.LogInfo($"等待切割控制字节清零OK.继续执行。");


            // Step3 进行nest id校验
            ret = ActivityResult.Completed;
            bool needVerifyNest = true;
            HashSet<ZY_切割参数字节_Value > noNeedVerifyNest = new HashSet<ZY_切割参数字节_Value>()
            {
                //ZY_切割参数字节_Value.小车寻料夹料,
                //ZY_切割参数字节_Value.小车推料,
                ZY_切割参数字节_Value.夹料小车回原点,
                ZY_切割参数字节_Value.机器人无料回HOME,
                ZY_切割参数字节_Value.无ID拉取工单,
                ZY_切割参数字节_Value.有ID拉取工单,
            };

            if (noNeedVerifyNest.Contains(param))
            {
                needVerifyNest = false;
            }

            string plcNestID = plc.ReadValue<string>(NodeID_切割工位型材ID, true);
            if (needVerifyNest)
            {
                if (null == Nest)
                {
                    this.LogWarn($"上位机切割Nest为空，从WebCam获取Nest。plcNestID={plcNestID}");
                    if (null == await OnProfileFeedAsync())
                        ret = ActivityResult.Failed;
                }
                else if (Nest.Id != plcNestID)
                {
                    this.LogWarn($"plcNestID={plcNestID},但是上位机切割位NestId={Nest.Id}, No={Nest.No}. 以plc为准从WebCam获取Nest。");
                    if (null == await OnProfileFeedAsync())
                    {
                        ret = ActivityResult.Failed;
                    }
                }
                else if(IsSourceNestChanged)
                {
                    this.LogWarn($"plcNestID={plcNestID},No={Nest.No}. Webcam规划数据已经更新，重新获取。。。");
                    if (null == await OnProfileFeedAsync())
                    {
                        ret = ActivityResult.Failed;
                    }
                }
                IsSourceNestChanged = false;
            }

            上位机切割状态字节_Value CheckOffcut(上位机切割状态字节_Value statusIn)
            {
                //if(statusIn != 上位机切割状态字节_Value.执行完成)
                //{
                //    return statusIn;
                //}
                if (MacroWorkflow.Macro.Tags.Contains(global::Robim.Execution.ProfileCutting.MacroWorkflow.TAG_OFFCUT_CHECKED_FAILD))
                {
                    return 上位机切割状态字节_Value.废料长度过长;
                }
                return statusIn;
            }

            上位机切割状态字节_Value status = 上位机切割状态字节_Value.状态正常;
            if (ret.IsCompleted == false 
                && param != ZY_切割参数字节_Value.机器人回维修位
                && param != ZY_切割参数字节_Value.无ID拉取工单
                && param != ZY_切割参数字节_Value.有ID拉取工单)
            {
                this.LogError(message: $"获取plcNestID={plcNestID}失败，无法加工。");
                status = 上位机切割状态字节_Value.获取Nest信息失败;
            }
            else
            {

                // Step4 根据控制字节执行切割流程
                this.LogInfo($"{param} - 开始执行 ...");
                switch (param)
                {
                    case ZY_切割参数字节_Value.切割当前宏:
                        this.LogInfo($"执行正常切割零件[{partIdx}]宏[{macroIdx}]。");
                        if(CurMacro?.Tags.Contains("need_plan_to_start") == true)
                        {
                            this.LogInfo($"当前宏有need_plan_to_start标签，先规划走到宏的起始点。");
                            ret = await MacroWorkflow.RunAsync(Actions.MoveToStartPoint);
                            bret = await WaitForRobotFinish(ret, false);
                            if (!bret)
                            {
                                log.Error($"零件[{partIdx}]宏[{macroIdx}]规划走到宏的起始点失败。");
                                status = 上位机切割状态字节_Value.切割当前宏失败;
                                break;
                            }
                            CurMacro?.Tags.Remove("need_plan_to_start");
                            log.Info($"规划走到宏的起始点成功，现在执行切割 ...");
                        }

                        ret = await ProcessMacroWithRetry(partIdx - 1, macroIdx - 1);
                        bret = await WaitForRobotFinish(ret, false);
                        status = (ret.IsCompleted && bret) ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.切割当前宏失败;
                        status = CheckOffcut(status);   // 废料长度过长检查
                        break;
                    case ZY_切割参数字节_Value.重复切割当前宏:
                        this.LogInfo($"执行重复切割当前宏：零件[{partIdx}]宏[{macroIdx}]。");
                        // 先回home点
                        this.LogInfo($"先回规划走到宏的起始点。");
                        //ret = await MacroWorkflow.RunAsync(Actions.MoveToHomePosition);
                        ret = await MacroWorkflow.RunAsync(Actions.MoveToStartPoint);
                        bret = await WaitForRobotFinish(ret, false);
                        if (bret)
                        {
                            // 再继续切割
                            this.LogInfo($"再继续切割。");
                            ret = await ProcessMacroWithRetry(partIdx - 1, macroIdx - 1);
                        }
                        else
                        {
                            log.Error($"重复切割零件[{partIdx}]宏[{macroIdx}],规划走到宏的起始点失败。");
                        }
                        status = ret.IsCompleted ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.重复切割当前宏失败;
                        status = CheckOffcut(status);   // 废料长度过长检查
                        break;
                    case ZY_切割参数字节_Value.跳过切割当前宏:
                        //this.LogWarn($"跳过切割当前宏。移动到当前宏的最后一个点。");
                        ////MacroWorkflow.Initialize();
                        //ret = await MacroWorkflow.RunAsync(Actions.MoveToEndPoint);
                        this.LogInfo($"跳过切割当前宏, 执行回home点。");
                        ret = await MacroWorkflow.RunAsync(Actions.MoveToHomePosition);
                        bret = await WaitForRobotFinish(ret, false);
                        status = (ret.IsCompleted && bret) ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.跳过切割当前宏失败;
                        if (NextMacro != null)
                        {
                            NextMacro?.Tags.Add("need_plan_to_start");
                            log.Info($"下一个宏增加need_plan_to_start标签");
                        }
                        status = CheckOffcut(status);   // 废料长度过长检查
                        //if(bret)
                        //{
                        //    if(IsLastMacro)
                        //    {
                        //        log.Info($"这是最后一个宏被跳过了，开始执行回home。");
                        //        ret = await MacroWorkflow.RunAsync(Actions.MoveToHomePosition);
                        //        bret = await WaitForRobotFinish(ret, false);
                        //        status = (ret.IsCompleted && bret) ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.机器人回HOME失败;
                        //    }
                        //}
                        break;
                    case ZY_切割参数字节_Value.跳点切割:
                        this.LogWarn($"跳点切割指令。");
                        ret = await MacroWorkflow.RunAsync(Actions.NextPointArc);
                        //ret = await ProcessMacro(partIdx - 1, macroIdx - 1);
                        bret = await WaitForRobotFinish(ret, false, true);
                        status = (ret.IsCompleted && bret) ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.跳点切割失败;
                        status = CheckOffcut(status);   // 废料长度过长检查
                        break;
                    case ZY_切割参数字节_Value.移位切割:
                        this.LogWarn($"移位切割指令。执行回Home点。零件[{partIdx}]宏[{macroIdx}]");
                        ret = await MacroWorkflow.RunAsync(Actions.MoveToHomePosition);
                        bret = await WaitForRobotFinish(ret, false);
                        if (bret)
                        {
                            // 读取移位值
                            float shiftVal = plc.ReadValue<float>(ZYB_NodeID_移位切割距离, true);
                            log.Info($"从{ZYB_NodeID_移位切割距离}读取移位切割距离={shiftVal:F2}。");
                            var ac = MacroWorkflow.Context.Clone();
                            ac.SetParam("SHIFT_VAL", shiftVal);
                            // 计算移位切割
                            ret = await MacroWorkflow.RunAsync(Actions.ShiftCutting, ac);
                            log.Info($"重新计算推料位置完成, 重新切割零件[{partIdx}]宏[{macroIdx}]");
                            // 重新切割
                            ret = await ProcessMacroWithRetry(partIdx - 1, macroIdx - 1);
                            bret = await WaitForRobotFinish(ret, false);
                            if (bret)
                            {
                                log.Info($"移位切割零件[{partIdx}]宏[{macroIdx}]完成。");
                            }
                            else
                            {
                                log.Error($"移位切割零件[{partIdx}]宏[{macroIdx}]失败。");
                            }
                        }
                        else
                        {
                            log.Error($"回Home点失败，无法执行移位切割零件[{partIdx}]宏[{macroIdx}]。");
                        }
                        status = ret.IsCompleted ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.移位切割失败;
                        status = CheckOffcut(status);   // 废料长度过长检查
                        break;

                    case ZY_切割参数字节_Value.机器人回HOME:
                        this.LogInfo($"执行回home点。");
                        ret = await MacroWorkflow.RunAsync(Actions.MoveToHomePosition);
                        bret = await WaitForRobotFinish(ret, false);
                        status = (ret.IsCompleted && bret) ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.机器人回HOME失败;
                        break;
                    case ZY_切割参数字节_Value.零件出料:
                        this.LogInfo($"执行零件出料。不会等待完成就会并行执行下一个宏切割（节拍优化需要）");
                        ret = await ProcessMacro(partIdx - 1, macroIdx - 1, false);
                        if (!IsSimulationMode)
                        {
                            ret = await MacroWorkflow.RunAsync(Actions.UnloadPart);
                            //WaitForRobotFinish(ret, false);
                        }
                        else
                        {
                            this.LogWarn($"仿真模式，零件出料不会实际执行。");

                        }
                        status = ret.IsCompleted ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.零件出料失败;
                        break;
                    case ZY_切割参数字节_Value.型材出料:
                        this.LogInfo($"执行型材出料。");
                        ret = await ProcessMacro(partIdx - 1, macroIdx - 1, false);
                        if (!IsSimulationMode)
                        {
                            ret = await MacroWorkflow.RunAsync(Actions.UnloadProfile);
                            await WaitForRobotFinish(ret, false);
                        }
                        else
                        {
                            this.LogWarn($"仿真模式，型材出料不会实际执行。");

                        }
                        status = ret.IsCompleted ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.型材出料失败;
                        break;
                    case ZY_切割参数字节_Value.写入默认参数:
                        // PLC获取点激光参数时,先切换到对应宏
                        ret = await ProcessMacro(partIdx - 1, macroIdx - 1, false);
                        // 小闯要求默认点激光先都启用
                        byte curParam2 = 1;// (IsFirstMacro || IsLastMacro) ? (byte)1 : (byte)0;
                        this.LogInfo($"准备写入默认[切割参数字节2]={curParam2}。");
                        bret = plc.WriteValue(NodeID_切割参数字节2, (Byte)curParam2, true);
                        status = bret ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.写入默认参数失败;
                        break;
                    case ZY_切割参数字节_Value.型材对比:
                        this.LogInfo($"执行型材对比。");
                        Reset();
                        ret = await MacroWorkflow.RunAsync(Actions.ProfileLenMeasure);
                        bret = await WaitForRobotFinish(ret, false);
                        status = ret.IsCompleted ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.型材对比失败;
                        break;
                    case ZY_切割参数字节_Value.小车寻料夹料:
                        this.LogInfo($"执行小车寻料夹料。");
                        ret = await PickWorkpiece((NestContext)Context);
                        bret = await WaitForRobotFinish(ret, false);
                        status = (ret.IsCompleted && bret) ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.小车寻料夹料失败;
                        break;
                    case ZY_切割参数字节_Value.小车推料:
                        this.LogInfo($"执行小车推料。");
                        ret = await PushWorkpiece((NestContext)Context);
                        bret = await WaitForRobotFinish(ret, false);
                        status = (ret.IsCompleted && bret) ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.小车推料失败;
                        break;
                    case ZY_切割参数字节_Value.夹料小车回原点:
                        this.LogInfo($"执行夹料小车回原点。");
                        ret = await CartGoHome((NestContext)Context);
                        bret = await WaitForRobotFinish(ret, false);
                        status = (ret.IsCompleted && bret) ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.夹料小车回原点失败;
                        break;
                    case ZY_切割参数字节_Value.机器人无料回HOME:
                        this.LogInfo($"执行机器人无料回HOME。");
                        ret = await MacroWorkflow.RunAsync(Actions.MoveToHomePosition);
                        bret = await WaitForRobotFinish(ret, false);
                        status = (ret.IsCompleted && bret) ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.机器人无料回HOME失败;
                        break;
                    case ZY_切割参数字节_Value.机器人回维修位:
                        this.LogInfo($"机器人回维修位。");
                        ret = await RobotGoToRepairPosition((NestContext)Context);
                        bret = await WaitForRobotFinish(ret, false);
                        status = (ret.IsCompleted && bret) ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.机器人回维修位失败;
                        break;
                    case ZY_切割参数字节_Value.跳过零件:
                        this.LogInfo($"跳过零件:{partIdx}。");
                        Logger.Info("先回Home点");
                        ret = await MacroWorkflow.RunAsync(Actions.MoveToHomePosition);
                        // 先切换到对应的零件
                        ret = await ProcessMacro(partIdx - 1, macroIdx - 1, false);
                        // 触发零件线体节拍切割完成消息
                        TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ProductionLineEvent.EndCutting);
                        // WebCam零件完成消息
                        TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, Workflow.ActivityEvent.AllCompleted);
                        if(IsLastPart)
                        {
                            // WebCam型材完成消息
                            TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, Workflow.ActivityEvent.AllCompleted);
                        }

                        status = ret.IsCompleted ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.跳过零件失败;
                        break;
                        case ZY_切割参数字节_Value.无ID拉取工单:
                            log.Info($"无ID拉取工单(从WebCam拉取一个新的工单到切割位)。");
                            var newNest = await OnProfileFeedAsync(true, true);
                            status = newNest is not null ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.无ID拉取工单失败;
                        break;
                    case ZY_切割参数字节_Value.有ID拉取工单:
                        log.Info($"从PLC的切割位ID拉取工单(从WebCam拉取一个新的工单到切割位)。plcNestID={plcNestID}");
                        if (null == await OnProfileFeedAsync())
                        {
                            ret = ActivityResult.Failed;
                        }
                        else
                        {
                            ret = await WritePlcNestInfoAsync((NestContext)Context);
                        }
                        status = ret.IsCompleted ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.有ID拉取工单失败;
                        break;
                    default:
                        this.LogWarn($"不支持的切割命令参数:{param}({(int)param}).");
                        status = 上位机切割状态字节_Value.参数不支持;
                        break;
                }
            }

            //// 倒数第二个宏执行完成前，写余料信息到PLC
            //if ((上位机切割状态字节_Value.执行完成 == status) && 
            //    IsLastPart &&
            //    (CurMacroIndex + 2 == PartWorkflow.MacroCount) &&
            //    (Nest != null))
            //{
            //    // 切割完成之前把余料信息更新一哈，这样plc才可以判断是否执行余料下料
            //    switch (param)
            //    {
            //        case ZY_切割参数字节_Value.切割当前宏:
            //        case ZY_切割参数字节_Value.重复切割当前宏:
            //        case ZY_切割参数字节_Value.跳点切割:
            //            log.Info($"切割最后一个零件倒数第2个宏完成之前把余料信息更新一哈，这样PLC才可以判断是否执行余料下料。");
            //            Stopwatch swWritePlc = Stopwatch.StartNew();
            //            var aret = await UnloadWorkflow.WriteUnloadProfileToPlc(Nest);
            //            swWritePlc.Stop();
            //            log.Info($"写余料信息完成，耗时{swWritePlc}");
            //            break;
            //        default:
            //            break;
            //    }
            //}

            // 这里放在一个线程里写[切割状态字节]是因为PLC收到[切割状态字节]后有可能会立刻发送下一条指令
            // 如果此消息函数不及时退出，会导致丢失后续指令消息
            int waitSec = 2000 - (int)sw.Elapsed.TotalMilliseconds;
            await Task.Run(() =>
            {
                if (waitSec > 0)
                {
                    this.LogInfo($"Sleep({waitSec})");
                    Thread.Sleep(waitSec);
                }
                bret = plc.WriteValue(NodeID_上位机切割状态字节, (Byte)status, true);
                if (上位机切割状态字节_Value.执行完成 == status)
                {
                    this.LogInfo($"{param} - 执行完成，写入[上位机切割状态字节]={status}({(Byte)status}),信息发送完成");
                }
                else
                {
                    this.LogError($"{param} - 执行失败，写入[上位机切割状态字节]={status}({(Byte)status}),信息发送完成。ret={ret},ret.Tags={ret.Tags.ToString()}");
                }
            });
        }


#if false
        public async Task<ActivityResult> WriteNestInfoToPLC(NestContext nest) 
        {
            Robim.Device.PLC.ProfilePLC profilePLC = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

            try
            {
                var res = profilePLC.WriteCutNestInfo(this.Nest, CurPartIndex);
                if (res)
                    return ActivityResult.Completed;
            }
            catch (Exception e)
            {
                return ActivityResult.Failed;
            }
            return ActivityResult.Failed;
        }

        int unloadPartIdx = -1;
        byte unloadParam = 0;
        protected async Task<int> OnBeforeUnloadCmdAck(int cmd)
        {
            unloadPartIdx = await UnloadService.ReadValueAsync<Int16>(ZYB_NodeID_出料工位零件索引);
            unloadParam = await UnloadService.ReadValueAsync<Byte>(ZYB_NodeID_出料参数字节);
            this.LogInfo($"读取到[出料工位零件索引]={unloadPartIdx},[出料参数字节]={unloadParam}。");
            return 0;
        }
        /// <summary>
        /// 下料命令处理
        /// </summary>
        /// <param name="cmd"></param>
        /// <returns></returns>
        protected async Task<int> OnUnloadCmd(int cmd)
        {
            this.LogInfo($"OnUnloadCmd下料执行服务:开始");
            // Step1 读取 下料参数
            //int partIdx = await UnloadService.ReadValueAsync<Int16>(ZYB_NodeID_出料工位零件索引);
            //byte param = await UnloadService.ReadValueAsync<Byte>(ZYB_NodeID_出料参数字节);
            int partIdx = unloadPartIdx;
            byte param = unloadParam;

            上位机切割状态字节_Value status = 上位机切割状态字节_Value.状态正常;
            ActivityResult ret = ActivityResult.Completed;
            // 1   零件出料
            // 2   余料出料
            if (1 == param)
            {
                this.LogInfo($"执行零件出料。不会等待完成就会并行执行下一个宏切割（节拍优化需要）");
                ret = await ProcessMacro(partIdx - 1, -1, false);
                if (!IsSimulationMode)
                {
                    ret = await MacroWorkflow.RunAsync(Actions.UnloadPart);
                    //WaitForRobotFinish(ret, false);
                }
                else
                {
                    this.LogWarn($"仿真模式，零件出料不会实际执行。");

                }
                status = ret.IsCompleted ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.零件出料失败;
            }
            else if (2 == param)
            {
                this.LogInfo($"执行型材出料。");
                ret = await ProcessMacro(partIdx - 1, -1, false);
                if (!IsSimulationMode)
                {
                    ret = await MacroWorkflow.RunAsync(Actions.UnloadProfile);
                    await WaitForRobotFinish(ret, false);
                }
                else
                {
                    this.LogWarn($"仿真模式，型材出料不会实际执行。");

                }
                status = ret.IsCompleted ? 上位机切割状态字节_Value.执行完成 : 上位机切割状态字节_Value.型材出料失败;
            }
            else
            {
                this.LogWarn($"不支持的下料参数={param}, 无法执行。");
                status = 上位机切割状态字节_Value.参数不支持;
                return (int)status;
            }

            // 等待机械臂执行完成
            // R130=1 AND R146=3 表示出料完成
            // R130=0 表示出料未完成
            // R161=10 表示出料异常,上位机写入20表示状态确认
            var robot = Executor.CutRobot;
            int r130 = 0;
            int r146 = 0;
            int r161 = 0;
            //执行之前先清0
            robot.RpRobotInterface.WriteVar("R[161]", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            var waitRet = await UnloadService.WaitForConditionAsync(
                async () =>
                {
                    while (true) 
                    {
                        r130 = robot.RpRobotInterface.ReadVarInt("R[130]");
                        r146 = robot.RpRobotInterface.ReadVarInt("R[146]");
                        r161 = robot.RpRobotInterface.ReadVarInt("R[161]");
                        if (10 == r161)
                        {
                            this.LogError($"机械臂出料异常，R[161]={r161},R[130]={r130},R[146]={r146},写入R[161]=20表示收到10的反馈。");
                            var ret2 = robot.RpRobotInterface.WriteVar("R[161]", "20", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                            throw new Exception($"机械臂出料异常，R[161]={r161},R[130]={r130},R[146]={r146}。");
                        }
                        //Logger.Info($"等待R[146] = 3;当前值：{r146},R[130] = 1, 当前值：{r130}");
                        if (r146 == 3 && r130 == 1) 
                        {
                            break;
                        } 
                    }
                    return await Task.FromResult(r130);
                },
                async (int x) => await Task.FromResult((r130 == 1) && (r146 == 3)),
                cancellationToken: CancellationToken
            );

            if(!waitRet)
            {
                this.LogError($"等待机械臂出料完成失败，R[130]={r130},R[146]={r146}, R[161]={r161}。");
                status = (1 == param) ?  上位机切割状态字节_Value.零件出料失败 : 上位机切割状态字节_Value.型材出料失败;
                return (int)status;
            }

            //return (int)Device.PLC.PlcHostService.状态字节_Value.执行完成;
            return (int)status;
        }
#endif
#endregion EventHandler

    }
}
