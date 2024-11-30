using Assimp;
using Google.Protobuf.WellKnownTypes;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Opc.Ua;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Ocsp;
using Robim.Data;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using Robim.Logging;
using System;
using System.Data;
using System.IO;
using System.Security.Policy;
using System.ServiceModel.Channels;
using System.Text;
using System.Xml.Linq;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace Robim.Execution.ProfileCutting
{
    /// <summary>
    /// NestNestWorkflow 上下文
    /// </summary>
    public class NestContext : ActivityContext<Robim.Data.Process.Cutting.Nest>
    {
        //Robim.Data.Process 
        public NestContext(Nest data) : base(data)
        {
        }
    }

    /// <summary>
    /// Nest加工流程
    /// </summary>
    public class NestWorkflow : Robim.Execution.Workflow.Sequence<NestContext, Actions, PartContext>
    {
        #region Properties

        protected Robim.Data.DumpHelper DumpHelper => new Data.DumpHelper(@"Dump/NestWorkflow");

        /// <summary>
        /// Nest工作流配置文件
        /// </summary>
        public Robim.Data.Process.Cutting.WorkflowConfig Config { get; protected set; }

        /// <summary>
        /// 设备管理器
        /// </summary>
        public DeviceManager DeviceManager { get; protected set; }
        /// <summary>
        /// 执行器
        /// </summary>
        public ProfileCuttingExecutor Executor { get; protected set; }
        /// <summary>
        /// 宏处理子流程
        /// </summary>
        //public MacroWorkflow MacroWorkflow { get; protected set; }
        public PartWorkflow PartWorkflow { get; protected set; }

        public MacroWorkflow MacroWorkflow
        {
            get
            {
                return PartWorkflow?.MacroWorkflow;
            }
        }

        /// <summary>
        /// 是true的时候屏蔽PLC下料信号
        /// </summary>
        public bool DisablePlcBlankingSignal { get; set; } = false;

        public NestSprayWorkflow NestSprayWorkflow { get; protected set; }

        /// <summary>
        /// 工艺客户端
        /// </summary>
        public CuttingProcessClient CuttingProcessClient { get; protected set; }

        /// <summary>
        /// 配置文件目录
        /// </summary>
        public string ConfigRootDir { get; protected set; } = "cfg";

        /// <summary>
        /// 子配置文件目录
        /// </summary>
        public string ConfigDir { get; protected set; } = "cfg";

        /// <summary>
        /// 设备通知接口
        /// </summary>
        public IMachineEventHandler MachineEventHandler { get; set; }

        /// <summary>
        /// Nest改变事件
        /// </summary>
        public event EventHandler NestChanged;
        /// <summary>
        /// 零件改变事件
        /// </summary>
        public event EventHandler CurPartChanged;
        /// <summary>
        /// 宏改变事件
        /// </summary>
        public event EventHandler CurMacroChanged;
        /// <summary>
        /// 工作流状态改变事件
        /// </summary>
        public event NestWorkflowEventHandler NestWorkflowStateChanged;

        /// <summary>
        /// 有新的型材到位，请求新Nest数据
        /// </summary>
        Func<string, Task<Nest>> feedNestRequest_;
        public Func<string, Task<Nest>> FeedNestRequest
        {
            get
            {
                return feedNestRequest_;
            }
            set
            {
                feedNestRequest_ = value;
                this.NestSprayWorkflow.FeedNestRequest = value;
            }
        }

        /// <summary>
        /// 重载Logger，统一和MacroWorkflow用同一个Logger
        /// </summary>
        public override ILogger Logger
        {
            get
            {
                return Logger_;
            }
            set
            {
                Logger_ = value;
                if(PartWorkflow != null)
                    PartWorkflow.Logger = value;
                if(Executor != null)
                    Executor.Logger = value;
                if(DeviceManager != null)
                    DeviceManager.Logger = value;
                if (NestSprayWorkflow != null)
                    NestSprayWorkflow.Logger = value;
            }
        }

        public ILogger<NestWorkflow> Logger2;

        public bool IsSimulationMode { get; set; } = false;

        public bool IsLaserEnable { get; set; } = false;

        /// <summary>
        /// 工单下切割任务按顺序排序
        /// </summary>
        public bool TaskSequenceEnable { get; set; } = false;

        /// <summary>
        /// 工单下切割任务按顺序排序
        /// </summary>
        public bool DataSentToCentralControllerIsBlocked { get; set; } = false;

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
                Nest newNest = null;
                if(null != value) newNest = value.Clone();
                try
                {
                    if (newNest != null)
                    {
                        DumpHelper.DumpMsg(newNest, $"Nest_{newNest.SerialNumber}.json", true);
                        if (null == newNest.Profile)
                        {
                            this.LogWarn($"Nest:{newNest.SerialNumber}.Profile 为空！");
                        }
                        if(null == newNest.Workpiece)
                        {
                            this.LogWarn($"Nest:{newNest.SerialNumber}.Workpiece 为空！");
                        }
                        if (newNest.CutParamList.Count < 1)
                        {
                            this.LogWarn($"Nest:{newNest.SerialNumber}.CutParamList.Count=0!");
                        }
                        if (newNest.Profile.Planes.Count < 1)
                        {
                            if (Config.ProjectNamespace.StartsWith("JingHang"))
                            {
                                this.LogWarn($"Nest:{newNest.SerialNumber}.Profile.Planes.Count=0!,调用工艺重新计算型材平面。");
                                newNest = CuttingProcessClient.GetNestGeomery(value);
                                this.LogDebug("New Cut nest GetNestGeomery done.");
                            }
                        }
                    }

                }
                catch (Exception ex)
                {
                    this.LogError($"CuttingProcessClient.GetNestGeomery Error.{ex.Message + ex.InnerException?.Message}");
                }

                ((NestContext)Context).Data = newNest;

                NestChanged?.Invoke(this, EventArgs.Empty);

                Reset();

                this.LogDebug($"切割New Nest: {Nest?.SerialNumber} (id={Nest?.Id}) data has been set.");
                // 触发NestWorkflowStateChanged事件
                var nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Nest, ActivityEvent.Initialized);
                this.LogInfo($"setNest触发NestWorkflowStateChanged事件. {nwe}");
                TriggerNestWorkflowStateChanged(nwe);
                //NestWorkflowStateChanged?.Invoke(this, nwe);
            }
        }

        int curPartIndex_ = 0;
        /// <summary>
        /// 当前加工零件索引
        /// </summary>
        public int CurPartIndex
        {
            get
            {
                return curPartIndex_;
            }
            set
            {
                if (value >= 0 && value < PartCount)
                {
                    curPartIndex_ = value;
                    PartWorkflow.Part = CurPart;
                    CurPartChanged?.Invoke(this, EventArgs.Empty);
                    //CurMacroIndex = 0;
                }
            }
        }

        //int curMacroIndex_ = 0;
        /// <summary>
        /// 当前加工宏索引
        /// </summary>
        public int CurMacroIndex
        {
            get
            {
                return PartWorkflow.CurMacroIndex;
                //return curMacroIndex_;
            }
            set
            {
                //if (value >= 0 && value < CurPartMacroCount)
                //{
                //    curMacroIndex_ = value;
                //    CurMacroChanged?.Invoke(this, EventArgs.Empty);
                //}
                PartWorkflow.CurMacroIndex = value;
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

        /// <summary>
        /// 当前切割零件
        /// </summary>
        public Part CurPart
        {
            get
            {
                if (Nest == null)
                    return null;
                if (PartCount <= CurPartIndex)
                    return null;
                // 加工顺序按零件顺序！ 不用倒序
                return Nest.Parts[CurPartIndex];
            }
        }

        /// <summary>
        /// 当前零件的宏数量
        /// </summary>
        public int CurPartMacroCount
        {
            get
            {
                if (Nest == null)
                    return 0;

                //return CurPart.MidMacros.Count + 2;
                return PartWorkflow.MacroCount;
            }
        }

        /// <summary>
        /// 当前切割宏
        /// </summary>
        public Macro CurMacro
        {
            get
            {
                if (null == CurPart)
                    return null;
                //if (CurPartMacroCount <= CurMacroIndex)
                //    return null;

                //if (0 == CurMacroIndex)
                //    return CurPart.LeftMacro;
                //else if (CurPartMacroCount == CurMacroIndex + 1)
                //    return CurPart.RightMacro;
                //else
                //    return CurPart.MidMacros[CurMacroIndex - 1];
                return PartWorkflow.CurMacro;
            }
        }

        /// <summary>
        /// 当前是否为最后一个零件
        /// </summary>
        public bool IsLastPart
        {
            get
            {
                return CurPartIndex + 1 >= PartCount;
            }
        }

        /// <summary>
        /// 当前是否为第一个零件
        /// </summary>
        public bool IsFirstPart
        {
            get
            {
                return CurPartIndex == 0;
            }
        }

        /// <summary>
        /// 当前是否为最后一个零件中的最后一个宏
        /// </summary>
        public bool IsLastMacro
        {
            get
            {
                if (CurPart == null)
                    return true;

                return (IsLastPart && PartWorkflow.IsLastMacro);
            }
        }

        /// <summary>
        /// 当前是否为第一个零件中的第一个宏
        /// </summary>
        public bool IsFirstMacro
        {
            get
            {
                if (CurPart == null)
                    return false;

                return (IsFirstPart && PartWorkflow.IsFirstMacro);
            }

        }
        /// <summary>
        /// 第一个宏
        /// </summary>
        public Macro FirstMacro
        {
            get
            {
                if (Nest == null)
                    return null;
                //foreach (var part in Nest.Parts)
                //{
                //    if (part.LeftMacro != null)
                //        return part.LeftMacro;
                //    if (part.MidMacros.Count > 0)
                //        return part.MidMacros[0];
                //    if (part.RightMacro != null)
                //        return part.RightMacro;
                //}
                if (CurPart == null)
                    return null;

                return PartWorkflow.FirstMacro;
            }
        }

        /// <summary>
        /// 返回需要加工的第一个零件
        /// </summary>
        public Part FirstPart
        {
            get
            {
                if (Nest == null)
                    return null;
                if (Nest.Parts.Count < 1)
                    return null;

                return Nest.Parts[0];
            }
        }

        /// <summary>
        /// 上一个零件
        /// </summary>
        public Part PrePart
        {
            get
            {
                if (Nest == null)
                    return null;
                if (IsFirstPart)
                    return null;
                return Nest.Parts[CurPartIndex - 1];
            }
        }

        /// <summary>
        /// 下一个零件
        /// </summary>
        public Part NextPart
        {
            get
            {
                if (Nest == null)
                    return null;
                if (IsLastPart)
                    return null;
                return Nest.Parts[CurPartIndex + 1];
            }
        }

        /// <summary>
        /// 全局的上一个宏
        /// </summary>
        public Macro PreMacro
        {
            get
            {
                Macro preMacro = null;
                if (CurPart == null)
                    return null;
                preMacro = PartWorkflow.PreMacro;
                if(null == preMacro)
                {
                    Part prePart = PrePart;
                    preMacro = prePart?.LeftMacro;

                }
                return preMacro;
            }
        }

        /// <summary>
        /// 全局下一个宏
        /// </summary>
        public Macro NextMacro
        {
            get
            {
                Macro nextMacro = null;
                if (CurPart == null)
                    return null;
                nextMacro = PartWorkflow.NextMacro;
                if( null == nextMacro)
                {
                    Part nextPart = NextPart;
                    nextMacro = nextPart?.RightMacro;
                }
                return nextMacro;
            }
        }

        #endregion  Properties


        #region Constructor
        //static NestWorkflow? instance_ = null;
        private static readonly Lazy<NestWorkflow> instance_ = new Lazy<NestWorkflow>(() => new NestWorkflow());

        /// <summary>
        /// 单例
        /// </summary>
        public static NestWorkflow Instance
        {
            get
            {
                return instance_.Value;
            }
            //protected set
            //{
            //    instance_.Value = value;
            //}
        }

        static ILogger slogger_ = null;
        public static ILogger SetLogger(ILogger logger)
        {
            var old = slogger_;
            slogger_ = logger;
            return old;
        }

        public static ILogger GetLogger()
        {
            return slogger_;
        }


        /// <summary>
        /// NestWorkflow 构造函数
        /// </summary>
        protected NestWorkflow()
            : base()
        {
            if(slogger_ != null)
                Logger = slogger_;

            LoadConfig();

            DeviceManager = new DeviceManager();
            DeviceManager.Logger = Logger;
            DeviceManager.LoadConfigFile(Path.Combine(ConfigDir, "DeviceManager.json"));

            Executor = new ProfileCuttingExecutor();
            Executor.Logger = Logger;
            Executor.DeviceManager = DeviceManager;

            this.CuttingProcessClient = new CuttingProcessClient("127.0.0.1", 7979);

            var nestContext = new NestContext(null) { };
            Context = nestContext;

            var partContext = new PartContext(null)
            {
                Executor = Executor,
                ICuttingService = CuttingProcessClient,
                IPointLaserAdjustment = CuttingProcessClient,
                //Nest = Nest
            };
            //this.PartWorkflow = new PartWorkflow(partContext, this);
            this.PartWorkflow = CreateObjByProjectNamespace< PartWorkflow>(partContext, this);
            PartWorkflow.Logger = Logger;
            PartWorkflow.StateChanged += PartWorkflow_StateChanged;
            PartWorkflow.CurMacroChanged += PartWorkflow_CurMacroChanged;
            PartWorkflow.Init();
            this.CurPartChanged += NestWorkflow_CurPartChanged;

            NestSprayWorkflow = new NestSprayWorkflow(this);
            NestSprayWorkflow.Logger = Logger;
            //ShowDebugWindow();
        }

        public class ConfigFile
        {
            public string config { get; set; }
        }

        public string ConfigName { get; set; }
        bool LoadConfig(string cfgFile = "config.json")
        {
            string currentPath = AppDomain.CurrentDomain.BaseDirectory;
            ConfigRootDir = Path.Combine(currentPath, ConfigRootDir);
            if (!Directory.Exists(ConfigRootDir))
            {
                Directory.CreateDirectory(ConfigRootDir);
            }
            string configFile0 = Path.Combine(ConfigRootDir, cfgFile);
            ConfigFile cfgFileObj = null;
            if (System.IO.File.Exists(configFile0))
            {
                try
                {
                    string jsonContent = System.IO.File.ReadAllText(configFile0);
                    cfgFileObj = JsonConvert.DeserializeObject<ConfigFile>(jsonContent);
                }
                catch (Exception ex)
                {
                    this.LogWarn($"配置文件{configFile0}读取失败。{ex.Message}");
                }
            }
            else
            {
                this.LogWarn($"配置文件{configFile0}不存在！");
            }

            if(null == cfgFileObj)
            {
                const string defaultConfig = "xn_b_sim";
                cfgFileObj = new ConfigFile()
                {
                    config = defaultConfig
                };
                string jsonContent = JsonConvert.SerializeObject(cfgFileObj, Formatting.Indented);
                System.IO.File.WriteAllText(configFile0, jsonContent);
                this.LogWarn($"无配置，保存默认配置文件：{configFile0},内容是：{jsonContent}");
            }
            ConfigName = cfgFileObj.config;

            ConfigDir = Path.Combine(ConfigRootDir, ConfigName);
            this.LogInfo($"配置文件目录为：{ConfigDir}");
            // 加载配置文件
            string configFile = Path.Combine(ConfigDir, "NestWorkflow.json");
            if (System.IO.File.Exists(configFile))
            {
                Config = Robim.Data.Utility.FromJsonFile<Robim.Data.Process.Cutting.WorkflowConfig>(configFile);
                this.LogInfo($"NestWorkflow读取配置:{configFile}");
            }
            else
            {
                Config = new WorkflowConfig();
                Config.ProjectNamespace = "JingHang";
                Config.ToJsonFile(configFile, true);
                this.LogInfo($"NestWorkflow无配置文件，生成默认配置文件:{configFile}");
            }

            return true;
        }


        public bool Init(Robim.Data.Device.ProductionLineInfo productionLineInfo = null)
        {
            if(null != productionLineInfo)
            {
                DeviceManager.Configuration.ProductionLineInfo.MergeFrom(productionLineInfo);
            }

            var plc0 = DeviceManager.GetDevice<Robim.Device.PLC.PLC>();
            Robim.Device.PLC.ProfilePLC plc = plc0 as Robim.Device.PLC.ProfilePLC;
            if (null != plc)
            {
                plc.OnSubscription += Plc_OnSubscription;
                //plc.SprayStatusChanged += Plc_SprayStatusChanged;
                plc.CutStatusChanged += Plc_CutStatusChanged;
                plc.CutControlByteChanged += Plc_CutControlByteChanged;
                plc.BlankingStatusChanged += Blanking_StatusChanged;
                //plc.UnloadPartControlByteChanged += Plc_UnloadPartControlByteChanged;
                //plc.UnloadProfileControlByteChanged += Plc_UnloadProfileControlByteChanged;
            }
            else
            {
                this.LogError("未正确配置PLC设备");
            }

            // 复位机械臂
            var robot = Executor.CutRobot;
            //var bret = robot.ResetScriptFlag(CancellationToken);
            const string RunFlagReg2 = "R[159]";
            var ret2 = robot.RpRobotInterface.WriteVar($"{RunFlagReg2}", "1", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);

            return NestSprayWorkflow.Init();
            //return true;
        }

        public T CreateObjByProjectNamespace<T>(params object?[]? args) where T : class 
        {
            string nsRoot = "Robim.Execution.ProfileCutting.";
            nsRoot += Config.ProjectNamespace + ".";
            string macroWfTypeName = nsRoot + typeof(T).Name;
            System.Type typeMacroWf = System.Type.GetType(macroWfTypeName);
            if (null == typeMacroWf)
            {
                this.LogError($"G了找不到{macroWfTypeName}， 创建失败。");
                return null;
            }
            var obj = (T)Activator.CreateInstance(typeMacroWf, args);
            this.LogInfo($"创建{macroWfTypeName}完成。");

            return obj;
        }

        #endregion  Constructor

        #region EventHandler

        private void NestWorkflow_CurPartChanged(object? sender, EventArgs e)
        {
            //this.LogInfo($"OnCurPartChanged(), CurPart={CurPartIndex + 1}, CurMacro={CurMacroIndex + 1}， 写入PLC:切割工位零件索引。");
            //var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            //var bret = plc.WriteValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引, (Int16)(CurPartIndex + 1), true);
        }

        private void PartWorkflow_CurMacroChanged(object? sender, EventArgs e)
        {
            //this.LogInfo($"OnCurMacroChanged(), CurPart={CurPartIndex + 1}, CurMacro={CurMacroIndex + 1}， 写入PLC:切割工位宏索引。");
            //var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            //var bret = plc.WriteValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引, (Int16)(CurMacroIndex + 1), true);

            CurMacroChanged?.Invoke(this, e);
            ////触发NestWorkflowStateChanged事件
            //var nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Macro, ActivityEvent.AllCompleted);
            //nwe.PartResult.State = ActivityState.AllCompleted;
            //this.LogInfo($"PartWorkflow_StateChanged触发NestWorkflowStateChanged事件.{nwe}");
            //TriggerNestWorkflowStateChanged(nwe);
            //NestWorkflowStateChanged?.Invoke(this, nwe);
        }

        /// <summary>
        /// 触发加工事件
        /// </summary>
        /// <param name="e"></param>
        protected void TriggerNestWorkflowStateChanged(NestWorkflowEventArgs e)
        {
            try
            {
                System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                this.LogDebug($"开始执行WebCam的NestWorkflowStateChanged处理{e.ToString()}");
                NestWorkflowStateChanged?.Invoke(this, e);
                this.LogDebug($"完成执行WebCam的NestWorkflowStateChanged处理。使用时间{sw}");
            }
            catch (Exception ex)
            {
                this.LogError($"TriggerNestWorkflowStateChanged Error. {ex}");
            }
        }

        /// <summary>
        /// 触发产线事件
        /// </summary>
        /// <param name="eventType"></param>
        /// <param name="lineEvent"></param>
        public void TriggerNestWorkflowStateChanged(NestWorkflowEventType eventType, ProductionLineEvent lineEvent)
        {
            eventType |= NestWorkflowEventType.ProductionLine;
            NestWorkflowEventArgs e = new NestWorkflowEventArgs(this, eventType, lineEvent);
            TriggerNestWorkflowStateChanged(e);
        }

        private void PartWorkflow_StateChanged(object sender, EventArgs e)
        {
            ////触发NestWorkflowStateChanged事件
            //var nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Part, ActivityEvent.AllCompleted);
            //this.LogInfo($"PartWorkflow_StateChanged触发NestWorkflowStateChanged事件.{nwe}");
            ////NestWorkflowStateChanged?.Invoke(this, nwe);
            //TriggerNestWorkflowStateChanged(nwe);
        }

        protected override async Task<bool> OnAfterExecute(ActivityContext activityContext)
        {
            //// 触发NestWorkflowStateChanged事件
            //var nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
            //this.LogInfo($"OnAfterExecute(ActivityContext)触发NestWorkflowStateChanged事件. {nwe}");
            //TriggerNestWorkflowStateChanged(nwe);
            ////NestWorkflowStateChanged?.Invoke(this, nwe);
            return await base.OnAfterExecute(activityContext);
        }

        protected override async Task<bool> OnBeforeExecute(ActivityContext activityContext)
        {
            // 新能要加一个型材出料
            if (Config.ProjectNamespace.Contains("xn_"))
            {
                this.LogInfo($"执行型材出料。");
                var ret = await MacroWorkflow.RunAsync(Actions.UnloadProfile);
                WaitForRobotFinish(ret, false);
            }

            var nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Nest, ActivityEvent.Started);
            this.LogInfo($"OnBeforeExecute(ActivityContext)触发NestWorkflowStateChanged事件.{nwe}");
            TriggerNestWorkflowStateChanged(nwe);
            //NestWorkflowStateChanged?.Invoke(this, nwe);
            return await base.OnBeforeExecute(activityContext);
        }

        #endregion EventHandler

        #region Execution
        /// <summary>
        /// 执行下一个任务
        /// </summary>
        /// <returns></returns>
        public override async Task<ActivityResult> NextAsync()
        {
            ActivityResult ar = null;


            // 先执行当前零件的加工
            // 如果这个零件都完成了则切到下一个
            if (PartWorkflow.Part == null)
            {
                PartWorkflow.Part = CurPart;
            }
            State = ActivityState.InProgress;

            // 如果当前零件还没有加工完成，则继续加工当前零件
            if (PartWorkflow.State != ActivityState.AllCompleted)// || MacroWorkflow.State == ActivityState.NotStarted)
            {
                ar = await PartWorkflow.NextAsync();
                SubResult = ar;
                if (PartWorkflow.State == ActivityState.AllCompleted && IsLastPart)
                {
                    State = ActivityState.AllCompleted;
                    return ar;
                }
                else
                {
                    State = ActivityState.Paused;
                    return ar;
                }
            }


            // 切下一个
            bool hasNext = false;
            if (CurPartIndex + 1 < PartCount)
            {
                this.LogInfo($"Part[{CurPartIndex}]已经执行完成，准备切下一个Part[{CurPartIndex+1}]");
                CurPartIndex++;
                hasNext = true;
            }
            // 如果所有的part和macro都执行完了，则返回AllCompleted
            else
            {
                this.LogInfo($"所有的part和macro都执行完了");
                Result = new ActivityResult(ActivityState.AllCompleted);
                return Result;
            }

            if (hasNext)
            {
                PartWorkflow.Part = CurPart;
                ar = await PartWorkflow.NextAsync();
                SubResult = ar;
                if (PartWorkflow.State == ActivityState.AllCompleted && IsLastPart)
                {
                    State = ActivityState.AllCompleted;
                }
                else
                {
                    State = ActivityState.Paused;
                }
                return ar;
            }

            return new ActivityResult(ActivityState.Failed);
            //return await base.NextAsync();
        }

        public override void Reset()
        {
            base.Reset();
            PartWorkflow?.Reset();
            MacroWorkflow?.Reset();

            CurPartIndex = 0;
            //CurMacroIndex = 0;
            State = ActivityState.NotStarted;
            //MacroWorkflow.Macro = FirstMacro;
            //((MacroContext)MacroWorkflow.Context).Nest = newNest;
            //PartWorkflow.Part = FirstPart;
            //((PartContext)PartWorkflow.Context).Nest = newNest;
            if ((CancellationToken.IsCancellationRequested))
            {
                CancellationTokenSource = new CancellationTokenSource();
            }
        }

        /// <summary>
        /// 停止执行
        /// </summary>
        /// <returns></returns>
        public override async Task<ActivityResult> StopAsync()
        {
            var r = await base.StopAsync();
            await PartWorkflow.StopAsync();
            await MacroWorkflow.StopAsync();
            return r;
        }


        /// <summary>
        /// 工艺生成
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        public async Task<ActivityResult> ProcessGeneration(NestContext activityContext)
        {
            this.LogDebug("Start ProcessGeneration.");

            this.LogDebug("Start GetNestGeomery.");
            DumpMsg(Nest, "GetNestGeomery_in.json", true);
            Nest = CuttingProcessClient.GetNestGeomery(Nest);
            DumpMsg(Nest, "GetNestGeomery_out.json", true);
            this.LogDebug("End GetNestGeomery.");

            this.LogDebug("Start GenerateCuttingProcess_in.");
            DumpMsg(Nest, "GenerateCuttingProcess_in.json", true);
            Nest = CuttingProcessClient.GenerateCuttingProcess(Nest);
            DumpMsg(Nest, "GenerateCuttingProcess_out.json", true);
            this.LogDebug("End GenerateCuttingProcess_in.");

            this.LogDebug("Start GenerateCuttingPath.");
            DumpMsg(Nest, "GenerateCuttingPath_in.json", true);
            Nest = CuttingProcessClient.GenerateCuttingPath(Nest);
            DumpMsg(Nest, "GenerateCuttingPath_out.json", true);
            this.LogDebug("End GenerateCuttingPath.");

            this.LogDebug("End ProcessGeneration.");
            return ActivityResult.Completed;
        }




        /// <summary>
        /// 构建点激光规划路径
        /// </summary>
        /// <param name="measurementWayPointList"></param>
        /// <param name="startPositions"></param>
        /// <param name="workpieceMesh"></param>
        /// <param name="workBlankMesh"></param>
        /// <returns></returns>
        public Project BuildLaserProject(MeasurementWayPointList? measurementWayPointList, JointPositions startPositions, Robim.Data.Geometry.Mesh workpieceMesh, Robim.Data.Geometry.Mesh workBlankMesh)
        {
            //构建点激光规划路径
            var laserProcess = new Robim.Data.Process.Process
            {
                ProcessSequence = new ProcessSequence
                {
                    Name = "laserProcess",
                    FabName = "laserProcess",
                },
            };
            // 使用measurementWayPoint构建测量路径                
            //measurementWayPointList.ToJsonFile(GetSaveFilePath("WayPtListBeforePlane"));
            var addProcessWithArmP2P = (ProcArmP2P procArmP2P) =>
            {
                string procName = procArmP2P.Name;
                Robim.Data.Process.Process procPnt = new Robim.Data.Process.Process
                {
                    ProcessSequence = new ProcessSequence
                    {
                        Name = procName,
                        FabName = procName,
                        ProcessList =
                            {
                                new Robim.Data.Process.Process { ArmP2P = procArmP2P },
                            }
                    },
                };
                laserProcess.ProcessSequence.ProcessList.Add(procPnt);
            };

            for (int i = 0; i < measurementWayPointList?.Items.Count; i++)
            {

                var measureWP = measurementWayPointList.Items[i];
                string procName = measureWP.IsMeasurementPoint ? $"measurePoint{i}" : $"passPoint{i}";
                var procArmP2P = new ProcArmP2P()
                {
                    Target = new Waypoint()
                    {
                        Pose = measureWP.Pose,
                    },
                    Name = procName,
                    ObstacleAvoidance = true,
                    //Options = p2pPlanOption,
                };
                addProcessWithArmP2P(procArmP2P);
            }

            // 测量完再回到起始位置
            {
                var procArmP2P = new ProcArmP2P()
                {
                    Name = $"passPoint{measurementWayPointList?.Items.Count}",
                    ObstacleAvoidance = true,
                };
                foreach (var position in startPositions.Positions)
                {
                    procArmP2P.Positions.Add(position);
                }
                addProcessWithArmP2P(procArmP2P);
            }

            var laserProject = new Project()
            {
                Name = DateTime.Now.ToString("yyyyMMddHHmmssfff"),
                Description = DateTime.Now.ToString("yyyyMMddHHmmssfff"),
                Workpiece = new Workpiece()
                {
                    Mesh = workpieceMesh,
                    WorkBlank = new WorkBlank()
                    {
                        ShapeData = Any.Pack(workBlankMesh)
                    }
                },
                Process = laserProcess
            };
            return laserProject;
        }

        #endregion  Execution


        #region PLC

        /// <summary>
        /// PLC消息处理
        /// </summary>
        /// <param name="key"></param>
        /// <param name="nodeId"></param>
        /// <param name="newValue"></param>
        private void Plc_OnSubscription(string key, string nodeId, object newValue)
        {
            if (MachineEventHandler == null)
            {
                return;
            }

            // 发送设备消息通知
            MachineEventHandler.OnMachineNotifications(MachineNotifications.Unkown, "nestID", 0, 0, "");
        }

        public async Task<ActivityResult> WritePlcNestInfoAsync(NestContext activityContext)
        {
            this.LogDebug("Start WritePlcNestInfo.");

            var ret = await Task.Run(() => Executor.WritePlcNestInfo(Nest));

            this.LogDebug("End WritePlcNestInfo.");

            return ToActivityResult(ret);
        }

        public async Task<string> WriteBlankingPartData(Dictionary<string, object> valuesOnlyDict)
        {
            this.LogDebug("Start WriteBlankingPartData.");

            //var uri = "http://10.0.10.28:9201/hgload/zk/interface/downPartReceived";
            var uri = $"{DeviceManager.Configuration.ProductionLineInfo.VisionSortingUrl}/hgload/zk/interface/downPartReceived";
            string ret = null;

            Dictionary<string, object> values = new Dictionary<string, object>();

            foreach (KeyValuePair<string, object> pair in valuesOnlyDict)
            {
                var value = pair.Value;// as List<object>;
                if (value != null)
                {
                    if (!string.IsNullOrEmpty(value?.ToString()?.Trim()))
                    {
                        values.Add(pair.Key, value);
                    }
                    else
                    {
                        values.Add(pair.Key, "0");
                    }
                    
                }
                else
                {
                    values.Add(pair.Key, "0");
                }
            }
            //var taskCodeTemp = values.ContainsKey("任务编号") ? values["任务编号"]?.ToString() ?? "0" : "0";
            var taskCodeTemp = values.TryGetValue("任务编号", out var val) ? val.ToString() ?? "0" : "0";
            if (taskCodeTemp != "0" && !string.IsNullOrEmpty(taskCodeTemp))
            {
                //var stationCode = DeviceManager.Configuration.ProductionLineInfo.VisionSortingStationId;
                //var weight = values.ContainsKey("物料重量") ? double.Parse(values["物料重量"]?.ToString() ?? "0") : 0;
                //var taskCode = values.ContainsKey("任务编号") ? values["任务编号"]?.ToString() ?? "0" : "0";
                //var oddmentType = values.ContainsKey("物料类型") ? Int16.Parse(values["物料类型"]?.ToString() ?? "0") : 0;
                //var partType = values.ContainsKey("物料流向") ? values["物料流向"]?.ToString() ?? "0" : "0";
                //var partCode = values.ContainsKey("物料编号") ? values["物料编号"]?.ToString() ?? "0" : "0";
                //var length = values.ContainsKey("零件长度") ? Int16.Parse(values["零件长度"]?.ToString() ?? "0") : 0;
                //var width = values.ContainsKey("零件宽度") ? Int16.Parse(values["零件宽度"]?.ToString() ?? "0") : 0;
                //var height = values.ContainsKey("零件高度") ? Int16.Parse(values["零件高度"]?.ToString() ?? "0") : 0;


                var needSortTemp = values.ContainsKey("最后零件") ? values["最后零件"]?.ToString() ?? "0" : "0";
                string prefix = "";
                if (taskCodeTemp != null && taskCodeTemp.Length >= 2)
                {
                    prefix = taskCodeTemp.Substring(0, 2);
                    bool isPP = prefix == "PP";
                    if (!isPP && needSortTemp == "1")
                    {
                        needSortTemp = "1";
                    }
                    else
                    {
                        needSortTemp = "0";
                    }
                }
                else
                {
                    needSortTemp = "0";
                }


                string str1 = values.ContainsKey("是否外发") ? values["是否外发"]?.ToString() ?? "0" : "0";
                string str2 = "";
                if (str1=="1")
                {
                    str2 = "4";
                }
                else
                {
                    str2 = values.ContainsKey("物料流向") ? values["物料流向"]?.ToString() ?? "0" : "0";
                }



                var requestBody = new
                {
                    //stationCode = values.ContainsKey("工位编号") ? values["工位编号"]?.ToString() ?? "" : "",
                    stationCode = DeviceManager.Configuration.ProductionLineInfo.VisionSortingStationId,
                    weight = values.ContainsKey("物料重量") ? float.Parse(values["物料重量"]?.ToString() ?? "0") : 0,
                    taskCode = values.ContainsKey("任务编号") ? values["任务编号"]?.ToString() ?? "0" : "0",
                    oddmentType = values.ContainsKey("物料类型") ? values["物料类型"]?.ToString() ?? "0" : "0",
                    //partType = values.ContainsKey("物料流向") ? values["物料流向"]?.ToString() ?? "0" : "0",
                    partType = str2,
                    partCode = values.ContainsKey("物料编号") ? values["物料编号"]?.ToString() ?? "0" : "0",
                    length = values.ContainsKey("零件长度") ? float.Parse(values["零件长度"]?.ToString() ?? "0") : 0,
                    width = values.ContainsKey("零件宽度") ? float.Parse(values["零件宽度"]?.ToString() ?? "0") : 0,
                    height = values.ContainsKey("零件高度") ? float.Parse(values["零件高度"]?.ToString() ?? "0") : 0,
                    needSort = needSortTemp,
                    grabMaterial = values.ContainsKey("是否抓料") ? values["是否抓料"]?.ToString() ?? "0" : "0",
                    outFlag = values.ContainsKey("是否外发") ? values["是否外发"]?.ToString() ?? "0" : "0",
                    specialPurchaseTypeCode = values.ContainsKey("自制外协") ? values["自制外协"]?.ToString() ?? "0" : "0",
                    blockCode = values.ContainsKey("流向代码") ? values["流向代码"]?.ToString() ?? "0" : "0",
                    partId = values.ContainsKey("零件ID") ? values["零件ID"]?.ToString() ?? "0" : "0"
                };

                try
                {
                    using (var client = new HttpClient())
                    {
                        client.DefaultRequestHeaders.Add("Authorization", "Bearer your-token-here");
                        var objectTojson = JsonConvert.SerializeObject(requestBody);
                        var content = new StringContent(objectTojson, Encoding.UTF8, "application/json");

                        this.LogInfo($"写下料零件信息给下料视觉: {objectTojson}");

                        var response = await client.PostAsync(uri, content);

                        if (response.IsSuccessStatusCode)
                        {
                            var result = await response.Content.ReadAsStringAsync();
                            this.LogInfo($"下料视觉响应: {result}");
                            ret = "OK";
                        }
                        else
                        {
                            this.LogError($"请求下料视觉失败，状态码: {response.StatusCode}");
                            ret = "NG";
                        }
                    }
                }
                catch (HttpRequestException e)
                {
                    this.LogError($"网络请求失败: {e.Message}");
                    ret = "NG";
                }
                catch (TaskCanceledException e)
                {
                    this.LogError($"请求被取消: {e.Message}");
                    ret = "NG";
                }
                catch (JsonSerializationException e)
                {
                    this.LogError($"JSON 序列化错误: {e.Message}");
                    ret = "NG";
                }
                catch (Exception e)
                {
                    this.LogError($"未知错误: {e.Message}");
                    ret = "NG";
                }
                this.LogDebug("End WriteBlankingPartData.");

            }
            else
            {
                this.LogError($"从plc读取任务编号为空{taskCodeTemp}");
                ret = "NG";
            }
            return ret;
        }


        public bool AutoRun { get; set; } = false;

        public bool ShouldWriteCutInfo { get; set; } = false;

        /// <summary>
        /// 加工一个指定的宏
        /// </summary>
        /// <param name="partIndex">零件索引</param>
        /// <param name="macroIndex">宏索引</param>
        /// <returns></returns>
        public async Task<ActivityResult> ProcessMacro(int partIndex, int macroIndex, bool runProcess = true)
        {
            if(partIndex != CurPartIndex)
            {
                if(partIndex < 0 || partIndex+1>PartCount)
                {
                    this.LogError($"切换零件{partIndex + 1}失败。零件数量{PartCount}");
                    return ActivityResult.Failed;
                }
                CurPartIndex = partIndex;
                this.LogInfo($"切换到第{partIndex + 1}个零件。");
            }
            if (macroIndex != CurMacroIndex)
            {
                if (macroIndex < 0 || macroIndex + 1 > CurPartMacroCount)
                {
                    this.LogError($"切换宏{macroIndex + 1}失败。宏数量{CurPartMacroCount}");
                    return ActivityResult.Failed;
                }
                CurMacroIndex = macroIndex;
                this.LogInfo($"切换到第{macroIndex + 1}个宏。");
            }

            // 如果是跳点切割需要修改Macro的路径
            if (runProcess)
            {
                MacroWorkflow.Reset();
                // 如果是第一个宏，则报告零件开始
                if(IsFirstMacro)
                {
                    var nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Part, ActivityEvent.Started);
                    nwe.PartResult.State = ActivityState.InProgress;
                    this.LogInfo($"PLC触发NestWorkflowStateChanged事件.{nwe}");
                    TriggerNestWorkflowStateChanged(nwe);
                }

                if (!IsSimulationMode)
                {
                    return await MacroWorkflow.RunAsync();
                }
                else
                {
                    this.LogWarn($"仿真模式，宏加工不会实际执行。");

                }
            }
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 加工一个指定的零件
        /// </summary>
        /// <param name="partIndex">零件索引</param>
        /// <returns></returns>
        public async Task<ActivityResult> ProcessPart(int partIndex)
        {
            if (partIndex != CurPartIndex)
            {
                if (partIndex < 0 || partIndex + 1 > PartCount)
                {
                    this.LogError($"切换零件{partIndex + 1}失败。零件数量{PartCount}");
                    return ActivityResult.Failed;
                }
                CurPartIndex = partIndex;
                this.LogInfo($"切换到第{partIndex + 1}个零件。");
            }

            return await PartWorkflow.RunAsync();
        }

        public override async Task<ActivityResult> RunAsync()
        {
            var task =  new Task<ActivityResult>( () =>
            {
                var r = base.RunAsync();

                WaitForRobotFinish(r.Result, false);

                return r.Result;
            });
            task.Start();
            return await task;
        }

        /// <summary>
        /// 新型材切割到位执行的逻辑
        /// </summary>
        public async Task<Nest> OnProfileFeedAsync(bool simNestID = false)
        {
            this.LogInfo("切割位型材到位信号触发.");
            //this.LogInfo("不拉工单了，临时用的！！！！！！！！！！！！！！！.");
            //return this.Nest;

            if (FeedNestRequest == null)
            {
                this.LogError("未设置FeedNestRequest！");
                this.Nest = null;
                NestSprayWorkflow.Nest = null;
                return null;
            }
            try
            {
                var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
                string nestID = "";
                // 如果手工按键模拟上料，跳过喷码流程，直接取新工单切割
                if (simNestID)
                {
                    this.LogWarn($"手工按键模拟上料，跳过喷码流程，直接取新工单切割");
                    this.Nest = await FeedNestRequest.Invoke(null);
                    this.LogInfo($"获取到切割工位型材ID为：{this.Nest?.Id}  工单NO为：{this.Nest?.No}  工单任务为:{this.Nest?.SerialNumber}");
                    if(null == this.Nest)
                    {
                        this.LogError($"切割工位型材ID为空，无法继续。");
                    }
                    nestID = await plc.ReadValueAsync<string>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位型材ID, true);
                    this.LogInfo($"当前PLC的切割工位型材ID={nestID}");
                    this.LogInfo($"写入PLC的切割工位型材ID={Nest.Id}");
                    await plc.WriteValueAsync<string>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位型材ID, Nest.Id, true);
                    var writeNestID = await plc.ReadValueAsync<string>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位型材ID, true);
                    this.LogInfo($"读取写入后PLC的切割工位型材ID={writeNestID}");
                    if (ShouldWriteCutInfo)
                    {
                        plc.WriteCutNestInfo(this.Nest, CurPartIndex);
                    }
                    return this.Nest;
                }

                // 仿真模式直接从喷码取
                if (IsSimulationMode)
                {
                    nestID = NestSprayWorkflow.Nest.Id;
                }
                else
                {
                    nestID = plc.ReadValue<string>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位型材ID, true);
                }

                if (nestID == null || nestID == "")
                {
                    this.LogError($"从PLC读取切割工位型材ID失败。");
                    //if (simNestID && NestSprayWorkflow.Nest != null)// && (this.Nest == null || NestSprayWorkflow.Nest.Id != this.Nest?.Id))
                    //{
                    //    this.LogWarn($"仿真尝试使用喷码型材ID替换切割工位型材ID。");
                    //    nestID = NestSprayWorkflow.Nest.Id;
                    //    //this.Nest = await FeedNestRequest.Invoke(NestSprayWorkflow.Nest.Id);
                    //    //this.Nest = NestSprayWorkflow.Nest;
                    //}
                }
                this.LogInfo($"切割工位型材ID为：{nestID}");
                if (null == nestID)
                {
                    this.LogError($"切割工位型材ID为空，无法继续。");
                }
                else
                {
                    this.Nest = await FeedNestRequest.Invoke(nestID);
                    this.LogInfo($"获取到切割工位型材ID为：{this.Nest?.Id}  工单NO为：{this.Nest?.No}  工单任务为:{this.Nest?.SerialNumber}");

                    // 只有当id相同的时候才清空喷码nest
                    if (nestID == NestSprayWorkflow.Nest?.Id)
                    {
                        NestSprayWorkflow.Nest = null;
                        this.LogInfo($"喷码型材已经全部移置切割位，置空等待新的型材。");
                    }
                }
            }
            catch (Exception ex)
            {
                this.LogError($"获取型材信息异常:{ex.Message}，{ex.StackTrace},InnerException={ex.InnerException}");
                return null;
            }

            if(Nest == null)
            {
                this.LogWarn("咋获取到的型材为null呢？执行不下去了。");
                return null;
            }

            if(AutoRun)
            {
                this.LogInfo($"开始自动执行({this.Nest.SerialNumber}).");
                await RunAsync();
                this.LogInfo($"开始自动执行完成({this.Nest.SerialNumber}).");
            }

            return this.Nest;
        }

#if false
        private async void Plc_SprayStatusChanged(object? sender, int e)
        {
            ActivityResult ret = ActivityResult.Completed;
            bool bret = false;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            // 1：型材到达喷码位，请求型材信息 
            // 2：信息发送完成
            // 3：端面测量程序中
            // 4：宽度测量程序中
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
                    await OnProfileFeedAsync();
                    if(null == this.Nest)
                    {
                        this.LogError($"获取Nest信息失败，无法发送喷码信息。");
                        return;
                    }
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
                    break;
                case 7:
                    this.LogInfo($"喷码状态字节={e},喷码完成");
                    break;
                case 100:
                    this.LogInfo($"喷码状态字节={e},型材比对OK");
                    break;
                case 101:
                    this.LogInfo($"喷码状态字节={e},型材比对NG");
                    break;
            }
        }
#endif

        private async void Plc_CutStatusChanged(object? sender, int e)
        {
            await OnPlcCutStatusChangedAsync(sender, e);
        }


        private async Task OnPlcCutStatusChangedAsync(object? sender, int e)
        {
            try
            {
                ActivityResult ret = ActivityResult.Completed;
                bool bret = false;
                var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

                // 切割工位状态字节为1：型材归零位，准备切割
                // 切割工位状态字节为2：PC 切割准备完整
                switch (e)
                {
                    case 1:
                        this.LogInfo($"切割工位状态字节为={e},型材归零位，准备切割");
                        var newNest = await OnProfileFeedAsync();
                        if (newNest != null)
                        {
                            //ret = await WritePlcNestInfoAsync((NestContext)Context);
                            bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割工位状态, (Byte)2, true);
                            this.LogInfo($"写切割工位状态字节为=2,信息发送完成");
                        }
                        else
                        {
                            this.LogError($"获取切割上料Nest信息失败！不会发送切割工位状态字节为=2。");
                        }
                        //this.LogInfo($"开始自动执行({this.Nest.SerialNumber}).");

                        ////await RunAsync();
                        //this.LogInfo($"开始自动执行完成({this.Nest.SerialNumber}).");

                        break;

                    case 2:
                        break;

                    case 20:    // 起弧失败
                        this.LogWarn($"收到工位状态字节为={e}, 起弧失败. 停止继续执行.");
                        await StopAsync();
                        //this.LogInfo($"停止完成，入切割控制字节=20,PC执行宏切割停止。");
                        //bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)20, true);
                        break;
                    case 30:    // 断弧
                        this.LogWarn($"收到工位状态字节为={e}, 断弧失败. 停止继续执行.");
                        await StopAsync();
                        //this.LogInfo($"停止完成，入切割控制字节=20,PC执行宏切割停止。");
                        //bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)20, true);
                        break;

                    default:
                        this.LogWarn($"收到工位状态字节为={e}.");
                        break;
                }
            }
            catch(Exception ex)
            {
                this.LogError($"Plc_CutStatusChanged异常:{ex.Message},{ex.StackTrace}");
            }
        }

        private void Plc_CutControlByteChanged(object? sender, int e)
        {
            OnPlcCutControlByteChangedAsync(sender, e);
        }

        private async Task OnPlcCutControlByteChangedAsync(object? sender, int e)
        {
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            ActivityResult ret = ActivityResult.Completed;
            bool bret = false;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

            int partIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引, true);
            int macroIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引, true);
            Robim.Device.PLC.ProfilePLC.切割参数字节_Value cutParam = (Robim.Device.PLC.ProfilePLC.切割参数字节_Value)plc.ReadValue<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割参数字节1, true);
            this.LogInfo($"收到切割控制字节={e},partIdx={partIdx},macroIdx={macroIdx}, 切割参数字节={cutParam}({(int)cutParam})");

            if (3 == e || 7 == e || 30==e || 6==e)
            {
                bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)100, true);
                this.LogInfo($"写入上位机切割状态字节=100,表示上位机收到切割控制字节。并等待控制字节清零。。。");
                int controlByte = e;
                while (controlByte != 0 && !CancellationToken.IsCancellationRequested)
                {
                    Thread.Sleep(100);
                    //controlByte = plc.ReadValue<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割控制字节, true);
                    controlByte = await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割控制字节, true);
                }
                //bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割控制字节, (Byte)0, true);
                this.LogInfo($"等待控制字节清零OK.继续执行。");
            }
            //切割控制字节3：PLC 发送索引完成
            //切割控制字节4：PC 当前宏切割完成 宏索引+1
            //切割控制字节10：PLC所有切割完成
            //切割控制字节6：PC自动切割整个型材Nest
            //切割控制字节9：PC自动切割整个型材完成
            NestWorkflowEventArgs nwe;
            switch (e)
            {
                case 3:
                    MacroWorkflow.Reset();

                    switch (cutParam)
                    {
                        case Device.PLC.ProfilePLC.切割参数字节_Value.正常切割:
                            this.LogInfo($"执行正常切割零件[{partIdx}]宏[{macroIdx}]。");
                            ret = await ProcessMacro(partIdx - 1, macroIdx - 1);
                            break;
                        case Device.PLC.ProfilePLC.切割参数字节_Value.重复切割当前宏:
                            this.LogInfo($"执行重复切割当前宏：零件[{partIdx}]宏[{macroIdx}]。");
                            // 先回home点
                            this.LogInfo($"先回home点。");
                            ret = await MacroWorkflow.RunAsync(Actions.MoveToHomePosition);
                            WaitForRobotFinish(ret, false);
                            // 再继续切割
                            this.LogInfo($"再继续切割。");
                            ret = await ProcessMacro(partIdx - 1, macroIdx - 1);
                            break;
                        case Device.PLC.ProfilePLC.切割参数字节_Value.跳过切割当前宏:
                            this.LogWarn($"跳过切割当前宏。执行回Home点。");
                            ret = await MacroWorkflow.RunAsync(Actions.MoveToHomePosition);
                            WaitForRobotFinish(ret, false);
                            break;
                        case Device.PLC.ProfilePLC.切割参数字节_Value.跳点切割指令:
                            this.LogWarn($"跳点切割指令。");
                            ret = await MacroWorkflow.RunAsync(Actions.NextPointArc);
                            //ret = await ProcessMacro(partIdx - 1, macroIdx - 1);
                            break;
                        case Device.PLC.ProfilePLC.切割参数字节_Value.异常回Home:
                            this.LogInfo($"执行回home点。");
                            ret = await MacroWorkflow.RunAsync(Actions.MoveToHomePosition);
                            WaitForRobotFinish(ret, false);
                            break;
                        case Device.PLC.ProfilePLC.切割参数字节_Value.零件出料:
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
                            nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Part, ActivityEvent.AllCompleted);
                            nwe.PartResult.State = ActivityState.AllCompleted;
                            this.LogInfo($"PLC触发NestWorkflowStateChanged事件.{nwe}");
                            TriggerNestWorkflowStateChanged(nwe);
                            break;
                        case Device.PLC.ProfilePLC.切割参数字节_Value.型材出料:
                            this.LogInfo($"执行型材出料。");
                            ret = await ProcessMacro(partIdx - 1, macroIdx - 1, false);
                            if (!IsSimulationMode)
                            {
                                ret = await MacroWorkflow.RunAsync(Actions.UnloadProfile);
                                WaitForRobotFinish(ret, false);
                            }
                            else
                            {
                                this.LogWarn($"仿真模式，型材出料不会实际执行。");

                            }
                            nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
                            nwe.NestResult.State = ActivityState.AllCompleted;
                            this.LogInfo($"PLC触发NestWorkflowStateChanged事件. {nwe}");
                            TriggerNestWorkflowStateChanged(nwe);
                            break;
                        default:
                            this.LogError($"未知切割参数{cutParam}");
                            break;
                    }

                    if (ret.State == ActivityState.Completed || ret.State == ActivityState.AllCompleted)
                    {
                        // 这里放在一个线程里写4是因为PLC收到4后有可能会立刻发送下一条指令
                        // 如果此消息函数不及时退出，会导致丢失后续指令消息
                        int waitSec = 2000 - (int)sw.Elapsed.TotalMilliseconds;
                        Task.Run(() =>
                        {
                            if (waitSec > 0)
                            {
                                this.LogInfo($"Sleep({waitSec})");
                                Thread.Sleep(waitSec);
                            }
                            int ctrlByte = plc.ReadValue<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割控制字节, true);
                            this.LogInfo($"写入上位机切割状态字节=4,PC执行宏切割完成。此时切割控制字节={ctrlByte}");
                            bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)4, true);
                        });
                    }
                    else
                    {
                        this.LogError($"Plc_CutControlByteChanged执行:{cutParam}，失败：{ret}");
                        //// 如果是机械臂错误不给plc写20
                        //if (!ret.Tags.Contains("robot_error"))
                        //{
                        bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)20, true);
                        this.LogInfo($"写入上位机切割状态字节=20,PC执行宏切割停止。ret={ret},ret.Tags={ret.Tags.ToString()}");
                        //}
                        //else
                        //{
                        //    this.LogInfo($"机械臂错误,PC执行宏切割停止。不给PLC写20.");
                        //}
                    }
                    //this.LogInfo($"开始自动执行({this.Nest.SerialNumber}).");

                    ////await RunAsync();
                    //this.LogInfo($"开始自动执行完成({this.Nest.SerialNumber}).");

                    break;

                case 10:
                    this.LogInfo($"收到切割控制字节={e}, PLC所有切割完成。");
                    break;

                case 6:
                    this.LogInfo($"收到切割控制字节={e}, 准备自动执行整个Nest切割。");
                    int cutStatus = plc.ReadValue<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位状态, true);
                    if(2 != cutStatus)
                    {
                        this.LogError($"切割工位状态错误，期望为2实际为{cutStatus}. 验证保护触发，不进行自动切割！");
                        return;
                    }
                    this.LogInfo($"开始自动执行整个Nest切割({this.Nest.SerialNumber})-{this.Nest.Id}.");
                    ret = await RunAsync();

                    WaitForRobotFinish(ret, true);

                    break;

                case 7:
                    // PLC获取点激光参数时,先切割到对应宏
                    ret = await ProcessMacro(partIdx - 1, macroIdx - 1, false);
                    byte curParam2 = (IsFirstMacro || IsLastMacro) ? (byte)1 : (byte)0;
                    this.LogInfo($"收到切割控制字节={e},当前 partId={CurPartIndex + 1}, macroId={CurMacroIndex + 1}准备写入默认[切割参数字节2]={curParam2}。");
                    bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割参数字节2, (Byte)curParam2, true);

                    this.LogInfo($"写入[上位机切割状态字节]=8,表示写入默认[切割参数字节2]完成。");
                    bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)8, true);
                    break;

                // 执行型材对比
                case 30:
                    this.LogInfo($"执行型材对比。");
                    nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Nest, ActivityEvent.Started);
                    this.LogInfo($"PLC 触发NestWorkflowStateChanged事件.{nwe}");
                    TriggerNestWorkflowStateChanged(nwe);

                    Reset();
                    ret = await MacroWorkflow.RunAsync(Actions.ProfileLenMeasure);
                    bret = await WaitForRobotFinish(ret, false);
                    this.LogInfo($"执行型材完成。ret={ret.ToString()}。写入[切割控制字节]=31。");
                    bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)31, true);
                    break;
                case 100:
                    this.LogInfo($"PLC请求，写入上位机切割状态字节=100.");
                    bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)100, true);
                    break;
                default:
                    this.LogInfo($"收到切割控制字节={e}。");
                    break;
            }
        }

        /// <summary>
        /// 等待机械臂结束
        /// </summary>
        /// <returns></returns>
        public async Task<bool> WaitForRobotFinish(ActivityResult ret, bool writePLC = false)
        {
            bool bret = false;
            try
            {
                var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
                if (false == ret.IsCompleted)
                {
                    this.LogError($"执行Nest[{this.Nest?.SerialNumber}]失败：{ret}");
                    if (writePLC)
                    {
                        bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)20, true);
                        this.LogInfo($"写入上位机切割状态字节=20,PC执行宏切割停止。{bret}");
                    }
                    return false;
                }
                this.LogInfo($"等待机械臂执行结束 ...");
                var robot = Executor.CutRobot;
                var wret = await robot.WaitForScriptFinish(CancellationToken);
                this.LogInfo($"等待机械臂执行结束完成。返回值({wret})");
                bret = (wret == Device.Robot.Robot.WaitResult.Ok);

                if (writePLC)
                {
                    this.LogInfo($"自动执行完成({this.Nest?.SerialNumber}).");
                    bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)9, true);
                    this.LogInfo($"写入上位机切割状态字节=9,PC执行整个Nest切割完成。");
                }
            }
            catch (Exception ex)
            {
                this.LogError($"WaitForRobotFinish异常:{ex.Message},{ex.StackTrace}");
            }
            return bret;

        }


        private async void Blanking_StatusChanged(object? sender, int e)
        {
            // TODO: DisablePlcBlankingSignal 表示是否屏蔽Plc出料信号
            string ret = null;
            bool bret = false;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            await Task.Delay(1000);
            // 桁架取料信号1取短料：桁架在安全位等待抓料，读取PLC下料数据发送给下料视觉 (PLC-上位机)
            // 桁架取料信号2取长料：桁架在安全位等待抓料，读取PLC下料数据发送给下料视觉 (PLC-上位机)
            // 3: 下料零件数据发送给下料视觉失败 (上位机-PLC)
            switch (e)
            {
                case 2:
                    this.LogInfo($"桁架取料信号为={e},收到桁架取短料信号，准备从PLC读取短料数据下发给下料视觉");
                    var BlankingData = plc.ReadPartInfo1();
                    if (BlankingData != null)
                    {
                        if (DisablePlcBlankingSignal)
                        {
                            this.LogWarn($"屏蔽桁架取料信号了！！！");
                        }
                        else
                        {
                            ret = await WriteBlankingPartData(BlankingData);
                        }
                        if (ret == "OK")
                        {
                            bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_桁架取料信号, (Int16)0, true);
                            this.LogInfo($"写桁架取料信号=0,下料零件信息发送给下料视觉完成");
                        }
                        else
                        {
                            bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_桁架取料信号, (Int16)3, true);
                            this.LogError($"写桁架取料信号=3,下料零件信息发送给下料视觉失败");
                        }
                    }
                    else
                    {
                        bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_桁架取料信号, (Int16)3, true);
                        this.LogError($"写桁架取料信号=3,下料零件信息发送给下料视觉失败");
                    }
                    // 触发零件开始下料消息
                    //BlankingData.
                    //TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ProductionLineEvent.EndUnloading);
                    break;
                case 1:
                    this.LogInfo($"桁架取料信号为={e},收到桁架取长料信号，准备从PLC读取长料数据下发给下料视觉");
                    BlankingData = plc.ReadPartInfo2();
                    if (BlankingData != null)
                    {
                        if (DisablePlcBlankingSignal)
                        {
                            this.LogWarn($"屏蔽桁架取料信号了！！！");
                        }
                        else
                        {
                            ret = await WriteBlankingPartData(BlankingData);
                        }
                        if (ret == "OK")
                        {
                            bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_桁架取料信号, (Int16)0, true);
                            this.LogInfo($"写桁架取料信号=0,下料零件信息发送给下料视觉完成");
                        }
                        else
                        {
                            bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_桁架取料信号, (Int16)3, true);
                            this.LogError($"写桁架取料信号=3,下料零件信息发送给下料视觉失败");
                        }
                    }
                    else
                    {
                        bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_桁架取料信号, (Int16)3, true);
                        this.LogError($"写桁架取料信号=3,下料零件信息发送给下料视觉失败");
                    }
                    break;
                default:
                    this.LogWarn($"收到下料工位状态字节为={e}.");
                    break;
            }


        }
#if false
        private async void Plc_UnloadPartControlByteChanged(object? sender, int e)
        {
            return;
            ActivityResult ret = ActivityResult.Completed;
            this.LogInfo($"NodeID_零件出料控制字节={e}");
            bool bret = false;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

            int partIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引, true);
            int macroIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引, true);
            Robim.Device.PLC.ProfilePLC.切割参数字节_Value cutParam = (Robim.Device.PLC.ProfilePLC.切割参数字节_Value)plc.ReadValue<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割参数字节1, true);

            this.LogInfo($"NodeID_零件出料控制字节={e},partIdx={partIdx},macroIdx={macroIdx}, 切割参数字节={cutParam}({(int)cutParam})");
            bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_零件出料上位机状态字节, (Byte)100, true);
            this.LogInfo($"写入NodeID_零件出料上位机状态字节=100。");
            
            if (3 == e)
            {
                this.LogInfo($"执行零件出料。");
                ret = await ProcessMacro(partIdx - 1, macroIdx - 1, false);
                ret = await MacroWorkflow.RunAsync(Actions.UnloadPart);

                bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_零件出料上位机状态字节, (Byte)4, true);
                this.LogInfo($"写入NodeID_零件出料上位机状态字节=4。");

            }
        }

        private async void Plc_UnloadProfileControlByteChanged(object? sender, int e)
        {
            return;
            ActivityResult ret = ActivityResult.Completed;
            this.LogInfo($"NodeID_型材出料控制字节={e}");
            bool bret = false;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

            int partIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引, true);
            int macroIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引, true);
            Robim.Device.PLC.ProfilePLC.切割参数字节_Value cutParam = (Robim.Device.PLC.ProfilePLC.切割参数字节_Value)plc.ReadValue<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割参数字节1, true);

            this.LogInfo($"NodeID_型材出料控制字节={e},partIdx={partIdx},macroIdx={macroIdx}, 切割参数字节={cutParam}({(int)cutParam})");
            bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_型材出料上位机状态字节, (Byte)100, true);
            this.LogInfo($"写入NodeID_型材出料上位机状态字节=100");

            if (3 == e)
            {
                this.LogInfo($"执行型材出料。");
                ret = await ProcessMacro(partIdx - 1, macroIdx - 1, false);
                ret = await MacroWorkflow.RunAsync(Actions.UnloadProfile);

                bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_型材出料上位机状态字节, (Byte)4, true);
                this.LogInfo($"写入NodeID_型材出料上位机状态字节=4。");

            }
        }
#endif

        #endregion  PLC


        //Robim.Execution.Test.DebugWindow debugWindow_ = null;
        //public void ShowDebugWindow()
        //{
        //    if(debugWindow_ == null)
        //    {
        //        debugWindow_ = new Test.DebugWindow();
        //    }
        //    debugWindow_.Show();
        //}


        #region Signal
        /// <summary>
        /// 有新的查询，请求新的数据
        /// </summary>
        Func<Task<List<object>>> feedDataBaseRequest_;
        public Func<Task<List<object>>> FeedOrderRecordDataDaseRequest
        {
            get
            {
                return feedDataBaseRequest_;
            }
            set
            {
                feedDataBaseRequest_ = value;
            }
        }

        public async Task<List<object>> GetDataTable()
        {
            var Task = await FeedOrderRecordDataDaseRequest.Invoke();
            return Task;
        }

        public enum SignalState
        {
            Disable = 0,
            On = 1,
            Off = 2
        }

        public class Singal
        {
            public Singal(int id) 
            {
                ID = id;
            }
            public int ID;
            public SignalState State = SignalState.Disable;
            public string Message = "";
            public DateTime LastUpdateTime = DateTime.Now;
        };

        Dictionary<int, Singal> SingalList = new Dictionary<int, Singal>();

        public event EventHandler<Singal> SingalChanged;

        /// <summary>
        /// 设置信号
        /// </summary>
        /// <param name="id"></param>
        /// <param name="signalState"></param>
        /// <param name="msg"></param>
        /// <returns></returns>
        public bool SetSignal(int id, SignalState signalState, string msg = "")
        {
            if (!SingalList.TryGetValue(id, out Singal? singal))
            {
                singal = new Singal(id)
                {
                    State = signalState,
                    Message = msg,
                    LastUpdateTime = DateTime.Now
                };
                SingalList[id] = singal;
            }
            else
            {
                singal.State = signalState;
                singal.Message = msg;
                singal.LastUpdateTime = DateTime.Now;
            }
            SingalChanged?.Invoke(this, singal);
            return true;
        }

        public Singal GetSignal(int id)
        {
            SingalList.TryGetValue(id, out Singal? singal);
            return singal;
        }

        #endregion Signal

        public class CamBlankingTimeDto
        {
            /// <summary>
            /// 零件对应任务号
            /// </summary>
            public required string TaskCode { set; get; }

            /// <summary>
            /// 零件编号
            /// </summary>
            public required string partCode { set; get; }

            /// <summary>
            /// 零件ID
            /// </summary>
            public required string partId { set; get; }

            /// <summary>
            /// 下料分拣开始时间
            /// </summary>
            public required string PartCatchStartTime { set; get; }

            /// <summary>
            /// 下料分拣结束时间
            /// </summary>
            public required string PartCatchEndTime { set; get; }

            /// <summary>
            /// 是否工单最后零件 1：工单最后零件。0：不是工单最后零件。
            /// </summary>
            public required string needSort { set; get; }

            /// <summary>
            /// 零件放入料框编号
            /// </summary>
            public required string frameCode { set; get; }
        }

        public async Task<bool> SimUnloadingNotify(int partIndex)
        {
            try
            {
                var part = Nest.Parts[partIndex];
                CamBlankingTimeDto camBlankingTimeDto = new()
                {
                    TaskCode = Nest.No,
                    partCode = part.SerialNumber,
                    partId = part.Id,
                    PartCatchStartTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    PartCatchEndTime = DateTime.Now.AddSeconds(2).ToString("yyyy-MM-dd HH:mm:ss"),
                    needSort = partIndex+1 >= Nest.Parts.Count? "1":"0",
                    frameCode = (Nest.IsLastNest && partIndex + 1 >= Nest.Parts.Count) ? "1" : "0"
                };
                Thread.Sleep(1000*2);
                var uri = "http://localhost:8081/web-cam/api/xn/notice/camBlankingTime";
                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Add("Authorization", "Bearer your-token-here");
                    var objectTojson = JsonConvert.SerializeObject(camBlankingTimeDto);
                    var content = new StringContent(objectTojson, Encoding.UTF8, "application/json");

                    this.LogInfo($"模拟调用下料节拍通知: {objectTojson}");

                    var response = await client.PostAsync(uri, content);

                    if (response.IsSuccessStatusCode)
                    {
                        var result = await response.Content.ReadAsStringAsync();
                        this.LogInfo($"WebCam响应: {result}");
                    }
                    else
                    {
                        this.LogError($"模拟调用下料节拍通知失败，状态码: {response.StatusCode}");
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                this.LogError($"请求失败: {ex.Message}");
            }

            return false;
        }

        public async Task SimPlcFullWorkflow()
        {
            IsSimulationMode = true;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

            // 1：型材到达喷码位，请求型材信息
            await NestSprayWorkflow.OnPlcSprayStatusChanged(this, 1);
            Thread.Sleep(1000);
            // 6：喷码中
            await NestSprayWorkflow.OnPlcSprayStatusChanged(this, 6);
            Thread.Sleep(2000);
            // 7：喷码完成
            await NestSprayWorkflow.OnPlcSprayStatusChanged(this, 7);
            Thread.Sleep(1000);


            // 型材到位拉取工单
            await OnPlcCutStatusChangedAsync(this, 1);

            // 型材对比
            plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引, 1, true);
            plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引, 1, true);
            Plc_CutControlByteChanged(this, 30);
            for (int partIndex = 0; partIndex < PartCount; partIndex++)
            {
                CurPartIndex = partIndex;
                for(int macroIndex = 0; macroIndex < CurPartMacroCount; macroIndex++)
                {
                    CurMacroIndex  = macroIndex;
                    // 宏切割
                    plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引, CurPartIndex + 1, true);
                    plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引, CurMacroIndex + 1, true);
                    plc.WriteValue<byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割参数字节1, (byte)Device.PLC.ProfilePLC.切割参数字节_Value.正常切割, true);
                    await OnPlcCutControlByteChangedAsync(this, 3);

                    Thread.Sleep(1000);
                }
                // 零件出料
                // Device.PLC.ProfilePLC.切割参数字节_Value.零件出料
                plc.WriteValue<byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割参数字节1, (byte)Device.PLC.ProfilePLC.切割参数字节_Value.零件出料, true);
                Thread.Sleep(1000);
                await OnPlcCutControlByteChangedAsync(this, 3);

                await SimUnloadingNotify(partIndex);
            }
            // 型材出料
            // Device.PLC.ProfilePLC.切割参数字节_Value.型材出料
            plc.WriteValue<byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割参数字节1, (byte)Device.PLC.ProfilePLC.切割参数字节_Value.型材出料, true);
            Thread.Sleep(1000);
            await OnPlcCutControlByteChangedAsync(this, 3);

            // 

            IsSimulationMode = false;


        }


        #region HTTP请求

        /// <summary>
        /// 执行http请求
        /// </summary>
        /// <param name="url"></param>
        /// <param name="requestBody"></param>
        /// <returns></returns>
        public async Task<T> HttpRequest<T>(string url, object requestBody)
        {
            using (var client = new HttpClient())
            {
                StringContent content = null;
                if (null != requestBody)
                {
                    string jsonContent = JsonConvert.SerializeObject(requestBody);
                    content = new StringContent(jsonContent, Encoding.UTF8, "application/json");
                    //ar content = new StringContent((string)requestBody, Encoding.UTF8, "application/json");
                }
                try
                {
                    // 发送 POST 请求
                    HttpResponseMessage response = await client.PostAsync(url, content);
                    // 确保响应状态码是成功的
                    if (response.IsSuccessStatusCode)
                    {
                        // 读取响应内容
                        string responseContent = await response.Content.ReadAsStringAsync();

                        if(typeof(T)  == typeof(string))
                        {
                            return (T)(object)responseContent;
                        }
                        else if(typeof(T) == typeof(bool))
                        {
                            try
                            {
                                // 处理响应内容
                                bool result = bool.Parse(responseContent);
                                return (T)(object)result;
                            }
                            catch (Exception ex)
                            {
                                return (T)(object)false;
                            }
                        }
                        return (T)(object)responseContent;
                    }
                    else
                    {
                        this.LogError($"{url}请求失败，状态码：" + response.StatusCode);
                    }
                }
                catch (Exception e)
                {
                    this.LogError($"{url}请求异常：" + e.Message);
                }
            }
            return default;
        }

        /// <summary>
        /// 设置零件是否已经上报下料
        /// </summary>
        /// <param name="orderPartIdStr"></param>
        /// <param name="hasUnloadingReported"></param>
        /// <param name="addIfNotExit"></param>
        /// <returns></returns>
        public async Task<bool> SetPartHasUnloadingReported(string orderPartIdStr, bool hasUnloadingReported, bool addIfNotExit = false)
        {
            // 构建请求 URL
            string url = $"http://localhost:8081/web-cam/api/xn/notice/setPartHasUnloadingReported?orderPartIdStr={orderPartIdStr}&hasUnloadingReported={hasUnloadingReported}&addIfNotExit={addIfNotExit}";
            bool result = await HttpRequest<bool>(url, null);
            return result;
        }

        /// <summary>
        /// 查询是否零件已经下料信息上报
        /// </summary>
        /// <param name="orderPartIdStr">orderPart的id</param>
        /// <returns>返回是否零件已经下料上报，查询不到零件返回null</returns>
        public async Task<bool> GetPartHasUnloadingReported(string orderPartIdStr)
        {
            // 构建请求 URL
            string url = $"http://localhost:8081/web-cam/api/xn/notice/getPartHasUnloadingReported?orderPartIdStr={orderPartIdStr}";
            bool result = await HttpRequest<bool>(url, null);
            return result;

        }
        #endregion HTTP请求


        public void test()
        {
            //this.LogWarn($"NestWorkflow.test()");
            //var nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
            //nwe.NestResult.State = ActivityState.AllCompleted;
            //this.LogInfo($"PLC触发NestWorkflowStateChanged事件. {nwe}");
            //TriggerNestWorkflowStateChanged(nwe);
        }
    }
}
