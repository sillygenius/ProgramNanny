using Robim.Data.Common;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using RP.Log;

namespace Robim.Execution.ProfileCutting
{
    /// <summary>
    /// Nest喷码加工流程
    /// </summary>
    public class NestSprayWorkflow : NestWorklowBase
    {
        public enum PrintLineType
        {
            Unknown,
            逆直线,
            装配线,
        };

        #region Properties

        Robim.Data.DumpHelper _dumpHelper = new Data.DumpHelper(@"Dump/NestSprayWorkflow");
        protected new Robim.Data.DumpHelper DumpHelper => _dumpHelper;


        public NestWorkflow NestWorkflow { get; protected set; }

        /// <summary>
        /// 当前加工的Nest
        /// </summary>
        public override Nest Nest
        {
            get
            {
                return ((NestContext)Context).Data;
            }
            set
            {
                var newNest = value;
                try
                {
                    if (newNest != null)
                    {
                        DumpHelper.DumpMsg(newNest, $"Nest_{newNest.SerialNumber}.json", true);
                        NestWorkflow?.DumpNestDebugInfo("Spray_old", newNest);
                        //newNest = CuttingProcessClient.GetNestGeomery(value);
                        NestWorkflow?.DumpNestDebugInfo("Spray_new", newNest);
                        this.LogDebug("New nest GetNestGeomery done.");
                    }
                }
                catch (Exception ex)
                {
                    this.LogError($"CuttingProcessClient.GetNestGeomery Error.{ex.Message + ex.InnerException?.Message}");
                }

                ((NestContext)Context).Data = newNest;

                RaiseNestChanged();
                State = ActivityState.NotStarted;
                CurPartIndex = 0;
                CurMacroIndex = 0;
                this.LogDebug($"喷码New Nest: {Nest?.SerialNumber} (id={Nest?.Id}) data has been set.");

            }
        }

        /// <summary>
        /// 当前零件的画线宏数量
        /// </summary>
        public override int CurPartMacroCount
        {
            get
            {
                if (Nest == null)
                    return 0;

                if (CurPart == null)
                    return 0;

                int bendingCount = CurPart.BendingTableGroup?.ContourCurves.Count ?? 0;
                int markingCount = CurPart.GeneraMarkingDataGroup?.ContourCurves.Count ?? 0;
                int macroCount = bendingCount + markingCount;
                return macroCount;
            }
        }

        public override int CurPartIndex
        {
            get => base.CurPartIndex;
            set
            {
                if (base.CurPartIndex != value)
                {
                    base.CurPartIndex = value;
                    CurMacroIndex = 0;
                }
            }
        }

        #endregion  Properties


        #region Constructor
        /// <summary>
        /// NestWorkflow 构造函数
        /// </summary>
        public NestSprayWorkflow(NestWorkflow nw)
            : base()
        {
            this.NestWorkflow = nw;

            DeviceManager = nw.DeviceManager;
            Executor = nw.Executor;
            this.CuttingProcessClient = nw.CuttingProcessClient;

            //var nestContext = nw.Context;
            var nestContext = new NestContext(null) { };
            Context = nestContext;
        }


        public virtual bool Init()
        {
            var plc0 = DeviceManager.GetDevice<Robim.Device.PLC.PLC>();
            Robim.Device.PLC.ProfilePLC plc = plc0 as Robim.Device.PLC.ProfilePLC;
            if (null != plc)
            {
                plc.SprayStatusChanged += Plc_SprayStatusChanged;
            }
            else
            {
                this.LogError("未正确配置PLC设备");
            }

            return true;
        }

        #endregion  Constructor

        #region EventHandler



        protected override async Task<bool> OnAfterExecute(ActivityContext activityContext)
        {
            // 触发NestWorkflowStateChanged事件
            this.LogInfo($"OnAfterExecute(ActivityContext)触发NestWorkflowStateChanged事件.");
            //NestWorkflowStateChanged?.Invoke(this, new NestWorkflowEventArgs(this));
            return await base.OnAfterExecute(activityContext);
        }

        protected override async Task<bool> OnBeforeExecute(ActivityContext activityContext)
        {
            this.LogInfo($"OnBeforeExecute(ActivityContext)触发NestWorkflowStateChanged事件.");
            //NestWorkflowStateChanged?.Invoke(this, new NestWorkflowEventArgs(this));
            return await base.OnBeforeExecute(activityContext);
        }

        //protected override bool OnBeforeExecute(NestContext activityContext)
        //{
        //    return base.OnBeforeExecute(activityContext);
        //}

        #endregion EventHandler

        #region Execution

        #endregion  Execution


        #region PLC

        /// <summary>
        /// 写Nest信息到Plc
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> WritePlcNestInfoAsync(NestContext activityContext)
        {
            //DumpHelper.DumpMsg(Nest, $"Nest_{Nest.SerialNumber}.json", true);
            //return ActivityResult.Completed;

            this.LogDebug("Start WritePlcNestInfo.");

            float safetyMargin = NestWorkflow.Config.InkjetPrinterSafetyMargin;
            if (Profile.Types.ShapeType.L == Nest.Profile.Type)
            {
                safetyMargin = NestWorkflow.Config.InkjetPrinterSafetyMarginL;
                log.Info($"[角钢]喷头到工件边沿的安全距离={safetyMargin:F2}");
            }
            else
            {
                safetyMargin = NestWorkflow.Config.InkjetPrinterSafetyMargin;
                log.Info($"[球扁钢]喷头到工件边沿的安全距离={safetyMargin:F2}");
            }

            for (int i = 0; i < Nest.Parts.Count; i++)
            {
                var part = Nest.Parts[i];
                if (part.TagPose.Euler == null)
                {
                    part.TagPose.Euler = part.TagPose.Orientation.ToEuler();
                    log.Warn($"检测到零件[{i + 1}]TagPose.Euler为空，使用Orientation生成Euler={part.TagPose.Euler.ToStr()}。");
                }
            }
            if (safetyMargin > 0)
            {
                double angleFlange = Nest.Profile.FlangeTiltAngle;
                double angleWeb = 90 - angleFlange;
                log.Debug($"面板水平夹角={angleFlange:F2}°，腹板水平夹角={angleWeb:F2}°");
                for (int i = 0; i < Nest.Parts.Count; i++)
                {
                    var part = Nest.Parts[i];
                    float safetyMarginY = (float)(safetyMargin * Math.Cos(angleWeb * Math.PI / 180));
                    float y = (float)part.TagPose.Position.Y;
                    log.Debug($"零件[{i + 1}]:安全边距={safetyMargin:F2}，安全边距Y轴投影={safetyMarginY:F2}, 喷码Y坐标为{y:F2}");
                    if (y < safetyMarginY)
                    {
                        log.Warn($"零件[{i + 1}]:喷码Y坐标为{y:F2},小于安全边距Y轴投影，强制y={safetyMarginY:F2}");
                        y = safetyMarginY;
                        part.TagPose.Position.Y = y;
                    }
                }
            }

            var ret = await Task.Run(() => Executor.WritePlcNestInfo(Nest));

            this.LogDebug("End WritePlcNestInfo.");

            return ToActivityResult(ret);
        }



        /// <summary>
        /// 新型材到位执行的逻辑
        /// </summary>
        public async Task<Nest> OnProfileFeedAsync()
        {
            this.LogInfo("喷码型材到位ProfileFeed 信号触发.");

            // 获取当前调用堆栈信息
            //var stackTrace = new System.Diagnostics.StackTrace(true);
            //this.LogDebug($"{stackTrace.ToString()}");

            if (FeedNestRequest == null)
            {
                this.LogError("未设置FeedNestRequest！");
                return null;
            }
            try
            {
                Nest? newNest = null;
                if (NestWorkflow.Config.Parameters.GetParam<bool>("get_marking_nest_with_id") == true)
                {
                    var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
                    // "DB721_OPC_UA_IF"."PLC-PC"."喷码型材信息"."型材ID"
                    const string nestId_NodeID = "\"PLC-PC\".\"喷码型材信息\".\"型材ID\"";
                    string nestID = plc.ReadValue<string>(nestId_NodeID, true);
                    log.Info($"B线PLC请求nestOrderId为: {nestID}");
                    newNest = await FeedNestRequest.Invoke(nestID, true);
                }
                else
                {
                    newNest = await FeedNestRequest.Invoke(null, true);
                }

                if (null == newNest)
                {
                    this.LogWarn($"FeedNestRequest得到Nest为null！");
                }
                else
                {
                    this.LogInfo($"FeedNestRequest得到newNest.ID={newNest.Id}");
                }
                this.Nest = newNest;
            }
            catch (Exception ex)
            {
                this.LogError($"获取型材信息异常:{ex.Message}，{ex.StackTrace},InnerException={ex.InnerException}");
                this.Nest = null;
                return null;
            }

            if (Nest == null)
            {
                this.LogWarn("咋获取到的型材为null呢？执行不下去了。");
                return null;
            }

            return this.Nest;
        }

        public async void Plc_SprayStatusChanged(object? sender, int e)
        {
            // 开启一个新的线程处理喷码，不会和切割互相卡
            await Task.Run(async () => { await OnPlcSprayStatusChanged(sender, e); });
        }

        public async Task OnPlcSprayStatusChanged(object? sender, int e)
        {
            ActivityResult ret = ActivityResult.Completed;
            bool bret = false;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            // 1：型材到达喷码位，请求型材信息 
            // 2：信息发送完成 PC->PLC
            // 3：端面测量程序中
            // 4：宽度测量程序中
            // 99:无可用工单 PC->PLC
            // 100：型材比对OK
            // 101：型材比对NG
            // 5：机器人喷码姿态调整中
            // 6：喷码中
            // 7：喷码完成
            switch (e)
            {
                case 1:
                    this.LogInfo($"喷码状态字节={e},型材到达喷码位，请求型材信息");
                    //this.Nest = await FeedNestRequest.Invoke();
                    var newNest = await OnProfileFeedAsync();
                    if (null == newNest)
                    {
                        this.LogError($"获取Nest信息失败，无法发送喷码信息。");
                        bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_喷码工位状态, (Byte)99, true);
                        this.LogInfo($"写喷码状态字节=99,信息发送完成");
                        return;
                    }
                    NestWorkflow.TriggerNestWorkflowStateChanged(newNest, NestWorkflowEventType.Nest, ProductionLineEvent.StartLoading);

                    ret = await WritePlcNestInfoAsync((NestContext)Context);
                    bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_喷码工位状态, (Byte)2, true);
                    this.LogInfo($"写喷码状态字节=2,信息发送完成");
                    break;
                case 2:
                    break;
                case 3:
                    this.LogInfo($"喷码状态字节={e},端面测量程序中");
                    break;
                case 4:
                    this.LogInfo($"喷码状态字节={e},宽度测量程序中");
                    break;
                case 5:
                    this.LogInfo($"喷码状态字节={e},机器人喷码姿态调整中");
                    break;
                case 6:
                    this.LogInfo($"喷码状态字节={e},喷码中");
                    NestWorkflow.TriggerNestWorkflowStateChanged(Nest, NestWorkflowEventType.Nest, ProductionLineEvent.EndLoading);
                    NestWorkflow.TriggerNestWorkflowStateChanged(Nest, NestWorkflowEventType.Nest, ProductionLineEvent.StartSpray);
                    break;
                case 7:
                    this.LogInfo($"喷码状态字节={e},喷码完成");
                    NestWorkflow.TriggerNestWorkflowStateChanged(Nest, NestWorkflowEventType.Nest, ProductionLineEvent.EndSpray);
                    break;
                case 100:
                    this.LogInfo($"喷码状态字节={e},型材比对OK");
                    break;
                case 101:
                    this.LogInfo($"喷码状态字节={e},型材比对NG");
                    break;
                default:
                    this.LogInfo($"喷码状态字节={e}.");
                    break;
            }
        }

        #endregion  PLC


        /// <summary>
        /// 根据宏索引获取画线类型和子索引
        /// </summary>
        /// <param name="part"></param>
        /// <param name="macroIndex"></param>
        /// <returns></returns>
        public (PrintLineType lineType, int subIndex) GetPrintLine(Part part, int macroIndex)
        {
            if (part == null)
                return (PrintLineType.Unknown, -1);

            int bendingCount = part.BendingTableGroup?.ContourCurves.Count ?? 0;
            int markingCount = part.GeneraMarkingDataGroup?.ContourCurves.Count ?? 0;
            int macroCount = bendingCount + markingCount;

            if (macroIndex < 0 || macroIndex >= macroCount)
                return (PrintLineType.Unknown, -1);

            // 第一根是装配线
            if (macroIndex == 0 && markingCount > 0)
            {
                return (PrintLineType.装配线, 0);
            }
            // 最后一根是装配线
            else if (macroIndex == macroCount - 1 && markingCount > 1)
            {
                return (PrintLineType.装配线, 1);
            }
            else
            {
                return (PrintLineType.逆直线, macroIndex - 1);
            }
        }

        public (PrintLineType lineType, int subIndex) GetPrintLine(int macroIndex)
        {
            return GetPrintLine(CurPart, macroIndex);
        }

        public (PrintLineType lineType, int subIndex) GetPrintLine()
        {
            return GetPrintLine(CurPart, CurMacroIndex);
        }


        // 计算画线的总序号，默认参数为获取画线总数量
        // https://applink.feishu.cn/client/message/link/open?token=AmYu%2B8F4RkADaYrd1%2BMli7o%3D
        public int GetLineOrder(int partIndex = -1, int macroIndex = -1)
        {
            int GetPartLineCout(Part part)
            {
                int bendingCount = part?.BendingTableGroup?.ContourCurves?.Count() ?? 0;
                int markingCount = part?.GeneraMarkingDataGroup?.ContourCurves?.Count() ?? 0;

                return bendingCount + markingCount;
            }

            if (-1 == partIndex)
                partIndex = Nest.Parts.Count();
            int order = 0;
            for (int i = 0; i < partIndex; i++)
            {
                var p = Nest.GetPart(i);
                order += GetPartLineCout(p);
            }

            var part = Nest.GetPart(partIndex);
            if(null != part)
            {
                if(GetPartLineCout(part)> macroIndex)
                    order += macroIndex + 1;
            }

            return order;
        }

    }
}
