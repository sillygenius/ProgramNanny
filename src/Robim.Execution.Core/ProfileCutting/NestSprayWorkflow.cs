using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using RP.Log;

namespace Robim.Execution.ProfileCutting
{
    /// <summary>
    /// Nest喷码加工流程
    /// </summary>
    public class NestSprayWorkflow : ProfileCuttingWorkflowBase<NestContext, Actions, PartContext>
    {
        #region Properties
        protected Robim.Data.DumpHelper DumpHelper => new Data.DumpHelper(@"Dump/NestSprayWorkflow");

        /// <summary>
        /// 设备管理器
        /// </summary>
        public DeviceManager DeviceManager { get; protected set; }
        /// <summary>
        /// 执行器
        /// </summary>
        public ProfileCuttingExecutor Executor { get; protected set; }

        /// <summary>
        /// 工艺客户端
        /// </summary>
        public CuttingProcessClient CuttingProcessClient { get; protected set; }

        public NestWorkflow NestWorkflow { get; protected set; }
        /// <summary>
        /// Nest改变事件
        /// </summary>
        public event EventHandler NestChanged;

        /// <summary>
        /// 零件改变事件
        /// </summary>
        public event EventHandler CurPartChanged;

        /// <summary>
        /// 请求Nest数据
        /// </summary>
        public Func<string,bool, Task<Nest>> FeedNestRequest { get; set; }

        /// <summary>
        /// 当前加工的Nest
        /// </summary>
        public Nest Nest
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
                        newNest = CuttingProcessClient.GetNestGeomery(value);
                        NestWorkflow?.DumpNestDebugInfo("Spray_new", newNest);
                        this.LogDebug("New nest GetNestGeomery done.");
                    }
                }
                catch (Exception ex)
                {
                    this.LogError($"CuttingProcessClient.GetNestGeomery Error.{ex.Message + ex.InnerException?.Message}");
                }

                ((NestContext)Context).Data = newNest;

                NestChanged?.Invoke(this, EventArgs.Empty);
                State = ActivityState.NotStarted;
                CurPartIndex = 0;
                this.LogDebug($"喷码New Nest: {Nest?.SerialNumber} (id={Nest?.Id}) data has been set.");

            }
        }

        /// <summary>
        /// 零件数量
        /// </summary>
        public int PartCount
        {
            get
            {
                if (Nest == null)
                    return 0;
                return Nest.Parts.Count;
            }
        }


        int _curPartIndex = 0;
        /// <summary>
        /// 当前加工零件索引
        /// </summary>
        public int CurPartIndex
        {
            get
            {
                return _curPartIndex;
            }
            set
            {
                if (value >= 0 && value < PartCount)
                {
                    //if (_curPartIndex != value)
                    {
                        _curPartIndex = value;
                        CurPartChanged?.Invoke(this, EventArgs.Empty);
                    }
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

        public async Task<ActivityResult> WritePlcNestInfoAsync(NestContext activityContext)
        {
            //DumpHelper.DumpMsg(Nest, $"Nest_{Nest.SerialNumber}.json", true);
            //return ActivityResult.Completed;

            this.LogDebug("Start WritePlcNestInfo.");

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
                var newNest = await FeedNestRequest.Invoke(null,true);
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

            if(Nest == null)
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
                    if(null == newNest)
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







    }
}
