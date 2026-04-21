using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Org.BouncyCastle.Ocsp;
using Robim.Data;
using Robim.Data.Common;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using RP.Log;
using System.Data;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using ILogger = RP.Log.ILogger;
using RDP = Robim.Data.Process;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Robim.Execution.ProfileCutting
{
    /// <summary>
    /// Nest加工流程
    /// </summary>
    public class NestWorkflow : NestWorklowBase
    {
        #region Properties
        Robim.Data.DumpHelper _dumpHelper = new Data.DumpHelper(@"Dump/NestWorkflow");
        protected new Robim.Data.DumpHelper DumpHelper => _dumpHelper;

        public enum ActionStep
        {
            Unknown = 0,
            Cut = 1,
            UnloadPart = 2,
            UnloadProfile = 3,
        }

        protected ActionStep NextStep = ActionStep.Unknown;
        /// <summary>
        /// Nest工作流配置文件
        /// </summary>
        public Robim.Data.Process.Cutting.WorkflowConfig Config { get; protected set; }

        /// <summary>
        /// 本地工序配置
        /// </summary>
        public Robim.Data.Process.Cutting.WorkflowLocalConfig LocalConfig
        {
            get
            {
                if(Config.LocalConfig is null)
                {
                    Config.LocalConfig = new Robim.Data.Process.Cutting.WorkflowLocalConfig();
                }
                return Config.LocalConfig;
            }
            set
            {
                Config.LocalConfig = value;
            }
        }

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

        public NestLoadFileWorkflow NestLoadFileWorkflow { get; protected set; }

        /// <summary>
        /// 设备通知接口
        /// </summary>
        public IMachineEventHandler MachineEventHandler { get; set; }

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
        Func<string,bool, Task<Nest>> feedNestRequest_;
        public Func<string,bool, Task<Nest>> FeedNestRequest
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
                return _logger;
            }
            set
            {
                _logger = value;
                if(PartWorkflow != null)
                    PartWorkflow.Logger = value;
                if(Executor != null)
                    Executor.Logger = value;
                if(DeviceManager != null)
                    DeviceManager.Logger = value;
                if (NestSprayWorkflow != null)
                    NestSprayWorkflow.Logger = value;
                if (NestLoadFileWorkflow != null)
                    NestLoadFileWorkflow.Logger = value;
            }
        }

        /// <summary>
        /// RP.Log
        /// </summary>
        protected static new RP.Log.ILogger log = RP.Log.LogManager.GetLogger(typeof(NestWorkflow));

        /// <summary>
        /// 记录节拍的log
        /// </summary>
        protected static RP.Log.ILogger taktLog = RP.Log.LogManager.GetLogger("taktLog", $"Logs/Execution/节拍_{DateTime.Now.ToString("yyyyMMdd_HHmm")}.log");
        // 当前统计节拍的名称
        string currentTaktName_ = "";
        Stopwatch _taktStopwatch = new Stopwatch();

        public bool IsLaserEnable { get; set; } = false;

        /// <summary>
        /// 工单下切割任务按顺序排序
        /// </summary>
        public bool TaskSequenceEnable { get; set; } = false;

        /// <summary>
        /// 屏蔽向中控发送数据
        /// </summary>
        public bool DataSentToCentralControllerIsBlocked { get; set; } = false;

        /// <summary>
        /// 屏蔽重复向下料视觉发送下料零件信息PartId校验
        /// </summary>
        public bool RepeatDataSentToUpLoadCamIsBlocked { get; set; } = false;

        /// <summary>
        /// 是否进行零件重复加工的判断
        /// </summary>
        public bool IsCheckPartDuplicate { get; set; } = true;

        /// <summary>
        /// 是否启用飞行起弧
        /// </summary>
        public bool EnableFlyingStart { get; set; } = false;

        /// <summary>
        /// 当前加工的Nest
        /// </summary>
        public override Nest? Nest
        {
            get
            {
                return ((NestContext)Context).Data;
            }
            set
            {
                Nest? newNest = null;
                if(null != value) newNest = value.Clone();

                newNest = PrepareNest(newNest);

                ((NestContext)Context).Data = newNest;

                //NestChanged?.Invoke(this, EventArgs.Empty);
                RaiseNestChanged();

                Reset();

                this.LogDebug($"切割New Nest: {Nest?.SerialNumber} (id={Nest?.Id}) data has been set.");
                // 触发NestWorkflowStateChanged事件
                TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.Initialized);
                this.LogInfo($"setNest触发NestWorkflowStateChanged事件.");
            }
        }

        private int _isSourceNestChanged = 0; // 0 表示 false，1 表示 true
        /// <summary>
        /// Nest对应的webcam中的数据是否被修改（重新计算）
        /// </summary>
        public bool IsSourceNestChanged
        {
            get => Interlocked.CompareExchange(ref _isSourceNestChanged, 0, 0) != 0;
            set => Interlocked.Exchange(ref _isSourceNestChanged, value ? 1 : 0);
        }

        /// <summary>
        /// 返回是否正在运行
        /// </summary>
        public override bool IsRunning
        {
            get
            {
                return false;
                lock (this)
                {
                    return ((this.State == ActivityState.InProgress) ||
                        ProcessMacroIsRunning ||
                        ProcessPartIsRunning ||
                        ProcessNestIsRunning);
                }
            }
        }


        private readonly SemaphoreSlim _prepareNestSemaphore = new SemaphoreSlim(1, 1);

        public Nest? PrepareNest(Nest? newNest, bool onlyWait = false)
        {
            return  Task.Run(() => PrepareNestAsync(newNest, onlyWait)).Result;
        }

        /// <summary>
        /// Nest数据准备
        /// </summary>
        /// <param name="newNest"></param>
        public virtual async Task<Nest?> PrepareNestAsync(Nest? newNest, bool onlyWait = false)
        {
            if (null == newNest)
                return null;
            try
            {
                log.Info($"开始Nest数据检查:{newNest.SerialNumber}[{newNest.No}] ...");
                DumpHelper.DumpMsg(newNest, $"Nest_{newNest.SerialNumber}.json", true);

                // 尝试立即获取信号量，若失败则提示并等待
                if (!_prepareNestSemaphore.Wait(0))
                {
                    log.Warn("上一个PrepareNest正在执行，等待其完成...");
                    await _prepareNestSemaphore.WaitAsync().ConfigureAwait(false);
                    log.Warn("等待上一个PrepareNest已经完成，不计算了，直接返回.");
                    if(onlyWait)
                        return newNest;
                }
                else
                {
                    // 调试用延时
                    //Thread.Sleep(1000 * 20);
                }

                bool needRecalculateGeomery = false;
                bool needRecalculateProcess = false;

                if (null == newNest.Profile)
                {
                    this.LogWarn($"Nest:{newNest.SerialNumber}.Profile 为空！");
                }
                if (null == newNest.Workpiece)
                {
                    this.LogWarn($"Nest:{newNest.SerialNumber}.Workpiece 为空！");
                }
                if (newNest.CutParamList.Count < 1)
                {
                    this.LogWarn($"Nest:{newNest.SerialNumber}.CutParamList.Count=0!");
                }
                if (newNest.Profile?.Planes.Count < 1)
                {
                    //if (Config.ProjectNamespace.StartsWith("JingHang"))
                    {
                        this.LogWarn($"Nest:{newNest.SerialNumber}.Profile.Planes.Count=0!,调用工艺重新计算型材平面。");
                        needRecalculateGeomery = true;
                    }
                }
                if (newNest.Profile?.FlangeProjectionWidth  < 0.01 || newNest.Profile?.WebProjectionWidth < 0.01)
                {
                    //if (Config.ProjectNamespace.StartsWith("JingHang"))
                    {
                        this.LogWarn($"Nest:{newNest.SerialNumber}.Profile.FlangeProjectionWidth={newNest.Profile.FlangeProjectionWidth}, Profile.WebProjectionWidth={newNest.Profile.WebProjectionWidth}!,调用工艺重新计算型材平面。");
                        needRecalculateGeomery = true;
                    }
                }

                // 工艺路径数据检测
                if (newNest?.Parts.Count > 0 && newNest?.Parts[0]?.LeftMacro?.Process is null)
                {
                    this.LogWarn($"Nest:{newNest.SerialNumber}.工艺路径为空!,调用工艺重新计算工艺路径。");
                    needRecalculateProcess = true;

                }

                // 判断AdjustedProcess是否为空，不为空则强制设置为空
                for (int i = 0; i< newNest?.Parts.Count; i ++)
                {
                    var part = newNest?.Parts[i];
                    if (null != part!.LeftMacro.AdjustedProcess)
                    {
                        log.Warn($"Part[{i}].LeftMacro.AdjustedProcess was not null. Set it to null!");
                        part!.LeftMacro.AdjustedProcess = null;
                    }
                    List<Macro> deleteMacros = new List<Macro>();
                    for(int m = 0; m < part.MidMacros.Count; m++)
                    {
                        var macro = part.MidMacros[m];
                        // 喷码宏和无规划数据宏从中间宏中删除
                        if(macro.SerialNumber == "MARKING_DATA" || macro.PlannedProcess == null || macro.Process == null)
                        {
                            deleteMacros.Add(macro);
                            log.Warn($"零件[{i}]中间宏[{m}]{macro.SerialNumber}无规划数据，从宏中删除");
                        }
                        if (null != macro.AdjustedProcess)
                        {
                            log.Warn($"Part[{i}].MidMacros[{m}].AdjustedProcess was not null. Set it to null!");
                            macro.AdjustedProcess = null;
                        }
                    }
                    foreach (var macro in deleteMacros)
                    {
                        part.MidMacros.Remove(macro);
                    }

                    if (null != part!.RightMacro.AdjustedProcess)
                    {
                        log.Warn($"Part[{i}].RightMacro.AdjustedProcess was not null. Set it to null!");
                        part!.RightMacro.AdjustedProcess = null;
                    }
                }


                if (needRecalculateProcess)
                {
                    newNest = await ProcessGenerationAsync(newNest);
                }
                else if(needRecalculateGeomery)
                {
                    //DumpNestDebugInfo("Cut_old", newNest);
                    newNest = await CuttingProcessClient.GetNestGeomeryAsync(newNest);
                    //DumpNestDebugInfo("Cut_new", newNest);
                    this.LogDebug("New Cut nest GetNestGeomery done.");
                }

                log.Info($"加载后先更新下真实零件长度...");
                MacroWorkflow.UpdatePartLength(newNest);
            }
            catch (Exception ex)
            {
                this.LogError($"CuttingProcessClient.GetNestGeomery Error.{ex.Message + ex.InnerException?.Message}");
            }
            finally
            {
                _prepareNestSemaphore.Release();
            }

            log.Info($"完成Nest数据检查:{newNest.SerialNumber}[{newNest.No}].");

            return newNest;
        }

        /// <summary>
        /// 预加载的Nest
        /// </summary>
        protected Nest? _preloadNest = null;
        protected ManualResetEventSlim _preloadEvent = new ManualResetEventSlim(true);

		//int _curPartIndex = 0;
        /// <summary>
        /// 当前加工零件索引
        /// </summary>
        public override int CurPartIndex
        {
            get
            {
                return _curPartIndex;
            }
            set
            {
                if (value >= 0 && value < PartCount)
                {
                    _curPartIndex = value;
                    PartWorkflow.Part = CurPart;
                    //CurPartChanged?.Invoke(this, EventArgs.Empty);
                    RaiseCurPartChanged();
                    //CurMacroIndex = 0;
                }
            }
        }

        //int curMacroIndex_ = 0;
        /// <summary>
        /// 当前加工宏索引
        /// </summary>
        public override int CurMacroIndex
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
        /// 当前零件的宏数量
        /// </summary>
        public override int CurPartMacroCount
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
        public override Macro? CurMacro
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
        public override Macro? FirstMacro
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

        /// <summary>
        /// 型材余料长度
        /// </summary>
        public float ProfileRestLength
        {
            get
            {
                float profileLength = Nest.Profile.ActualLength;
                if (profileLength <= 0)
                {
                    //型材测量前取理论长度
                    profileLength = Nest.Profile.RawLength;
                }
                float restLength = profileLength - Nest.Profile.UsedLength;
                restLength = restLength > 0 ? restLength : 0;
                return restLength;
            }
        }

        #endregion  Properties

        #region Constructor

        /// <summary>
        /// 根据项目生成不同的NestWorkflow单例
        /// </summary>
        private static readonly Lazy<NestWorkflow> instance_ = new Lazy<NestWorkflow>(() =>
        {
            WorkflowConfig config = GetCfgFromFile();
            var ins = CreateObjByProjectNamespace<NestWorkflow>(config.ProjectNamespace, true, config);
            if (null == ins)
            {
                log.Warn($"创建项目专用NestWorkflow失败，使用通用NestWorkflow！");
                ins = new NestWorkflow();
            }
            return ins;
        });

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


        //public RP.Common.Config.CfgRoot Cfg = new RP.Common.Config.CfgRoot("xn_b_sim");
        public RP.Common.Config.CfgRoot Cfg = RP.Common.Config.CfgRoot.GetInstance("xn_b_sim");
        public string ConfigDir => Cfg.ConfigDir;
        public string ConfigName
        {
            get
            {
                return Cfg.ConfigName;
            }
            set
            {
                Cfg.ConfigName = value;
            }
        }

        /// <summary>
        /// NestWorkflow 构造函数
        /// </summary>
        protected NestWorkflow(WorkflowConfig? config = null)
            : base()
        {
            TaktLogStart($"NestWorkflow初始化。");
            if (slogger_ != null)
                Logger = slogger_;

            Cfg.ConfigChanged += CfgRoot_ConfigChanged;
            LoadConfig(config);

            //DeviceManager = new DeviceManager();
            DeviceManager = CreateObjByProjectNamespace<Robim.Device.DeviceManager>(true);
            DeviceManager.Logger = Logger;
            // 加载设备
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
            this.PartWorkflow = CreateObjByProjectNamespace<PartWorkflow>(true, partContext, this);
            PartWorkflow.Logger = Logger;
            PartWorkflow.StateChanged += PartWorkflow_StateChanged;
            PartWorkflow.CurMacroChanged += PartWorkflow_CurMacroChanged;
            PartWorkflow.Init();
            this.CurPartChanged += NestWorkflow_CurPartChanged;

            //NestSprayWorkflow = new NestSprayWorkflow(this);
            NestSprayWorkflow = CreateObjByProjectNamespace<NestSprayWorkflow>(true, this);
            NestSprayWorkflow.Logger = Logger;

            NestLoadFileWorkflow = new NestLoadFileWorkflow(this);
            NestLoadFileWorkflow.Logger = Logger;
            //ShowDebugWindow();
            TaktLogEnd($"NestWorkflow初始化。");

        }

        private void CfgRoot_ConfigChanged(object? sender, EventArgs e)
        {
            LoadConfig();
        }

        /// <summary>
        /// 从配置目录读取配置文件
        /// </summary>
        /// <param name="fileName"></param>
        /// <param name="saveDefaultFile"></param>
        /// <returns></returns>
        public static T? GetCfgFromFile<T>(string fileName = "NestWorkflow.json") where T : class, IMessage<T>, new ()
        {
            var cfg = RP.Common.Config.CfgRoot.GetInstance("xn_b_sim");

            log.Info($"项目配置名称为：{cfg.ConfigName}");
            log.Info($"配置文件目录为：{cfg.ConfigDir}");
            // 加载配置文件
            string configFile = Path.Combine(cfg.ConfigDir, fileName);
            T? config = null;
            if (System.IO.File.Exists(configFile))
            {
                config = Robim.Data.Utility.FromJsonFile<T>(configFile);
                if(null != config)
                    log.Info($"NestWorkflow读取配置:[{configFile}]成功。");
                else
                    log.Error($"NestWorkflow读取配置:[{configFile}]失败！请检查是否格式不对？");
            }
            return config;
        }

        public static WorkflowConfig? GetCfgFromFile(string fileName = "NestWorkflow.json", bool saveDefaultFile = true)
        {
            WorkflowConfig? config = GetCfgFromFile<WorkflowConfig>(fileName);
            if (config is null && saveDefaultFile)
            {
                config = new WorkflowConfig();
                config.ProjectNamespace = "JingHang";
                config.ToJsonFile(fileName, true);
                log.Info($"NestWorkflow无配置文件，生成默认配置文件:{fileName}");
            }
            return config;
        }


        /// <summary>
        /// 保存配置到文件
        /// </summary>
        /// <param name="config"></param>
        /// <param name="fileName"></param>
        /// <returns></returns>
        public static bool SaveCfgToFile<T>(T config, string fileName) where T : class, IMessage<T>, new()
        {
            var cfg = RP.Common.Config.CfgRoot.GetInstance("xn_b_sim");
            string configFile = Path.Combine(cfg.ConfigDir, fileName);
            config.ToJsonFile(configFile, true);
            log.Info($"NestWorkflow保存配置:{configFile}");
            return true;
        }

        public bool SaveLocalCfgToFile(string fileName = "NestWorkflow.Local.json")
        {
            return SaveCfgToFile(this.Config.LocalConfig, fileName);
        }

        /// <summary>
        /// 加载配置
        /// </summary>
        /// <param name="config">如果传入已经读取好的WorkflowConfig，就不用再次读取了</param>
        /// <returns></returns>
        bool LoadConfig(WorkflowConfig? config = null)
        {
            // 读取配置(目前是从git里拉的，不能修改)
            Config = config ?? GetCfgFromFile()!;
            // 本地自定义的，可以覆盖git里的配置
            var localConfig = GetCfgFromFile<WorkflowLocalConfig>("NestWorkflow.Local.json");
            if(null != localConfig)
            {
                Config.LocalConfig = localConfig;
            }

            // 加载规划
            Device.Robot.RobotPlannerCfg.LoadCfg();

            return true;
        }

        /// <summary>
        /// 根据产线信息初始化工作流
        /// </summary>
        /// <param name="productionLineInfo"></param>
        /// <returns></returns>
        public virtual bool Init(Robim.Data.Device.ProductionLineInfo productionLineInfo = null)
        {
            if(null != productionLineInfo)
            {
                DeviceManager.Configuration.ProductionLineInfo.MergeFrom(productionLineInfo);
            }

            if (Config?.LineCapability?.Cutting == true)
            {
                log.Info($"初始化切割线功能");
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
                NestLoadFileWorkflow.Init();
            }
            else
            {
                log.Warn($"切割线功能配置为[关闭]。");
            }

            return NestSprayWorkflow.Init();
            //return true;
        }

        
        public T? CreateObjByProjectNamespace<T>(bool useBaseClassIfNotFound, params object?[]? args) where T : class 
        {
            return CreateObjByProjectNamespace<T>(Config.ProjectNamespace, useBaseClassIfNotFound, args);
        }

        /// <summary>
        /// 根据项目名称生成对应的专用实例
        /// </summary>
        /// <typeparam name="T">实例类型</typeparam>
        /// <param name="projectName">项目名称</param>
        /// <param name="args">构造函数的参数</param>
        /// <returns>成功返回对象实例，失败返回null</returns>
        public static T? CreateObjByProjectNamespace<T>(string projectName, bool useBaseClassIfNotFound, params object?[]? args) where T : class
        {
            //string nsRoot = "Robim.Execution.ProfileCutting.";
            string className = typeof(T).Name;
            string nsRoot = typeof(T).Namespace + ".";
            string baseClassName = nsRoot + className;
            System.Type? baseClassWf = System.Type.GetType(baseClassName);
            baseClassWf ??= typeof(T);

            nsRoot += projectName + ".";
            string macroWfTypeName = nsRoot + className;
            System.Type? typeMacroWf = System.Type.GetType(macroWfTypeName);
            if (null == typeMacroWf)
            {
                if (useBaseClassIfNotFound)
                {
                    var objBase = (T?)Activator.CreateInstance(baseClassWf, args);
                    log.Info($"未找到项目{projectName}专用类{className}，创建{baseClassName}完成。");
                    return objBase;
                }
                else
                {
                    log.Error($"G了,找不到{macroWfTypeName}， 创建失败。");
                    return null;
                }
            }
            var obj = (T?)Activator.CreateInstance(typeMacroWf, args);
            log.Info($"创建{macroWfTypeName}完成。");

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
                this.LogError($"TriggerNestWorkflowStateChanged Error. {ex}\nInnerException:\n{ex.InnerException}");
            }
        }

        public void TriggerNestWorkflowStateChanged(NestWorkflowEventType eventType, ActivityEvent activityEvent)
        {
            NestWorkflowEventArgs nwe = new NestWorkflowEventArgs(this, eventType, activityEvent);
            // 如果是Nest完成了所有的活动，则将PartResult和MacroResult设置为NestResult
            if (activityEvent == ActivityEvent.AllCompleted && eventType == NestWorkflowEventType.Nest)
            {
                if (nwe.PartResult != nwe.NestResult)
                {
                    nwe.PartResult = nwe.NestResult;
                    log.Warn($"PartResult={nwe.PartResult} != NestResult(AllCompleted). Force set it to AllCompleted");
                }
                nwe.MacroResult = nwe.NestResult;
            }
            TriggerNestWorkflowStateChanged(nwe);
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

        public void TriggerNestWorkflowStateChanged(Nest nest, NestWorkflowEventType eventType, ProductionLineEvent lineEvent)
        {
            eventType |= NestWorkflowEventType.ProductionLine;
            NestWorkflowEventArgs e = new NestWorkflowEventArgs(nest, eventType, lineEvent);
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
            this.LogInfo($"OnBeforeExecute(ActivityContext)触发NestWorkflowStateChanged事件.");          
            TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.Started);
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
        /// 清除Nest补偿和加工标记等数据
        /// 恢复到初始状态
        /// </summary>
        /// <param name="macro"></param>
        public void Reset(Nest? nest)
        {
            if (nest is null)
                return;
            nest.ForEachPart((part, i) =>
            {
                part.ForEachMacro((macro, j) =>
                {
                    MacroWorkflow.Reset(macro);
                });
            });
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


        public void DumpNestDebugInfo(string strInfo="", Nest? nest = null)
        {
            if(!string.IsNullOrEmpty(strInfo))
            {
                this.LogInfo($"{strInfo}-DumpNestDebugInfo:");
            }
            if(nest is null)
            {
                nest = Nest;
            }
            if (nest is null)
                return;
            for (int i = 0; i < nest?.Parts?.Count; i++)
            {
                var part = nest.Parts[i];
                if (part.TagPose is not null)
                {
                    this.LogInfo($"Part[{i}].TagPose.X={part.TagPose.Position.X:F2}, {part.SerialNumber}");
                }
            }
            log.Debug($"nest.Profile.IdealWidth={nest?.Profile?.IdealWidth:F2},nest.Profile.IdealHeight={nest?.Profile?.IdealHeight:F2}");
        }

        public async Task<Nest?> ProcessGenerationAsync(Nest? inNest)
        {
            this.LogDebug("Start ProcessGeneration.");
            DumpNestDebugInfo("CutGen_old");

            //var nest = Nest.Clone();
            //var inNest = activityContext?.Data;
            if (inNest is null)
            {
                this.LogError($"nest为空，无法工艺生成");
                this.LogDebug("End ProcessGeneration.");
                return null;
            }
            var nest = inNest?.Clone();

            var dumpParts = (Robim.Data.Process.Cutting.Nest nestV) =>
            {
                if (nestV is null)
                    return;
                for (int i = 0; i < nestV.Parts.Count; i++)
                {
                    this.LogDebug($"part[{i + 1}]={nestV.Parts[i].SerialNumber}");
                }
            };

            var reverseParts = (Robim.Data.Process.Cutting.Nest nestV) =>
            {
                var parts = nestV.Parts.Clone();
                nestV.Parts.Clear();
                for (int i = parts.Count - 1; i >= 0; i--)
                {
                    nestV.Parts.Add(parts[i]);
                }
            };

            dumpParts(nest);
            this.LogDebug("工艺生成之前先要零件倒序.");
            reverseParts(nest);
            dumpParts(nest);

            this.LogDebug("Start GetNestGeomery.");
            DumpMsg(nest, "GetNestGeomery_in.json", true);
            nest = CuttingProcessClient.GetNestGeomery(nest);
            DumpMsg(nest, "GetNestGeomery_out.json", true);
            this.LogDebug("End GetNestGeomery.");

            this.LogDebug("Start GenerateCuttingProcess_in.");
            DumpMsg(nest, "GenerateCuttingProcess_in.json", true);
            nest = CuttingProcessClient.GenerateCuttingProcess(nest);
            DumpMsg(nest, "GenerateCuttingProcess_out.json", true);
            this.LogDebug("End GenerateCuttingProcess_in.");

            this.LogDebug("Start GenerateCuttingPath.");
            DumpMsg(nest, "GenerateCuttingPath_in.json", true);
            nest = CuttingProcessClient.GenerateCuttingPath(nest);
            DumpMsg(nest, "GenerateCuttingPath_out.json", true);
            this.LogDebug("End GenerateCuttingPath.");

            dumpParts(nest);
            this.LogDebug("工艺生成之后再零件倒序回来.");
            reverseParts(nest);
            dumpParts(nest);

            //Nest = nest;
            //inNest!.MergeFrom(nest);

            this.LogDebug("End ProcessGeneration.");

            DumpNestDebugInfo("CutGen_new");

            return nest;
        }

        /// <summary>
        /// 工艺生成
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        public async Task<ActivityResult> ProcessGeneration(NestContext activityContext)
        {
            //var nest = Nest.Clone();
            if (activityContext is null)
                activityContext = (NestContext)Context;
            var inNest = activityContext?.Data;

            var outNest = await ProcessGenerationAsync(inNest);
            if (null == outNest)
                return ActivityResult.Failed;

            //inNest!.MergeFrom(outNest);
            Nest = outNest;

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
            this.LogDebug("Start WritePlcNestInfo(Cutting).");

            // 生成一个新的Nest数据，把零件长度信息和余料信息写入
            var writeNest = GetNestInfoToPlc(activityContext.Data);
            var ret = await Task.Run(() => Executor.WritePlcNestInfo(writeNest, ProcessType.Cutting));

            //string cuttingId = "\"PLC-PC\".\"切割型材信息\".\"型材ID\"";
            // TODO: 如果不写全路径，会发生整个型材结构只有型材ID写不进去的诡异现象，日后再具体排查
            string cuttingId = "ns=3;s=\"DB720_OPC_UA_IF\".\"PLC-PC\".\"切割型材信息\".\"型材ID\"";
            var plc = Executor.PLC;
            bool bret = await plc.WriteValueAsync(cuttingId, Nest.Id, false);
            log.Info($"写{cuttingId} = {Nest.Id}， {bret}");

            this.LogDebug("End WritePlcNestInfo(Cutting).");

            return ToActivityResult(ret);
        }

        public async Task<string> WriteBlankingPartData(Dictionary<string, object> inputValues)
        {
            this.LogDebug("Start WriteBlankingPartData.");

            var uri = $"{DeviceManager.Configuration.ProductionLineInfo.VisionSortingUrl}/hgload/zk/interface/downPartReceived";
            string ret = "NG";

            try
            {
                // 清理输入数据
                Dictionary<string, object> values = new Dictionary<string, object>();
                foreach (var pair in inputValues)
                {
                    values[pair.Key] = string.IsNullOrEmpty(pair.Value?.ToString()?.Trim()) ? "0" : pair.Value;
                }

                // 获取零件ID
                string partId = GetStringValue(values, "零件ID");
                string partType = GetStringValue(values, "物料流向");
                if (partId=="0" && partType != "4")
                {
                    this.LogError($"零件ID为空或无效: {partId}");
                    return ret;
                }

                // 检查是否已经上报
                bool hasReported = await GetPartHasUnloadingReported(partId);
                if (hasReported && !RepeatDataSentToUpLoadCamIsBlocked)
                {
                    this.LogInfo($"零件ID: {partId} 已经上报过。");
                    return ret;
                }

                // 获取任务编号
                string taskCode = GetStringValue(values, "任务编号");
                if (taskCode == "0")
                {
                    this.LogError($"任务编号为空: {taskCode}");
                    return ret;
                }

                // 处理其他参数
                string needSort = DetermineNeedSort(taskCode, GetStringValue(values, "最后零件"));
                
                //string partType = GetStringValue(values, "是否外发") == "1" ? "4" : GetStringValue(values, "物料流向");

                // 构建请求体
                var requestBody = new
                {
                    stationCode = DeviceManager.Configuration.ProductionLineInfo.VisionSortingStationId,
                    weight = float.Parse(GetStringValue(values, "物料重量")),
                    taskCode,
                    oddmentType = GetStringValue(values, "物料类型"),
                    partType= GetStringValue(values, "物料流向"),
                    partCode = GetStringValue(values, "物料编号"),
                    length = float.Parse(GetStringValue(values, "零件长度")),
                    width = float.Parse(GetStringValue(values, "零件宽度")),
                    height = float.Parse(GetStringValue(values, "零件高度")),
                    needSort,
                    grabMaterial = GetStringValue(values, "是否抓料"),
                    outFlag = GetStringValue(values, "是否外发"),
                    specialPurchaseTypeCode = GetStringValue(values, "自制外协"),
                    blockCode = GetStringValue(values, "流向代码"),
                    partId,
                    ProjectNumber = GetStringValue(values,"船号"),
                    SegmentNumber = GetStringValue(values,"分段号")
                };

                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Add("Authorization", "Bearer your-token-here");
                    var content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

                    this.LogInfo($"写下料零件信息给下料视觉: {JsonConvert.SerializeObject(requestBody)}");

                    var response = await client.PostAsync(uri, content);

                    if (response.IsSuccessStatusCode)
                    {
                        var result = await response.Content.ReadAsStringAsync();
                        try
                        {
                            var jsonResponse = System.Text.Json.JsonSerializer.Deserialize<JsonElement>(result);
                            if (jsonResponse.TryGetProperty("success", out JsonElement success) && !success.GetBoolean())
                            {
                                this.LogError($"下料视觉请求失败: {jsonResponse.GetProperty("message").GetString()}");
                            }
                            else
                            {
                                this.LogInfo($"下料视觉响应: {result}");
                                bool setOk = true;
                                if (partId != "0")
                                {
                                    setOk = await SetPartHasUnloadingReported(partId, true, true);
                                    this.LogInfo($"设置零件ID: {partId} 的下料上报状态为{setOk}");
                                }
                                else
                                {
                                    this.LogInfo($"余料出料零件ID正常为空，余料空零件ID：{partId} 的下料虚假的上报状态为{setOk}");
                                }
                                ret = setOk ? "OK" : "NG";
                            }
                        }
                        catch (System.Text.Json.JsonException ex)
                        {
                            this.LogError($"解析下料视觉响应时发生错误: {ex.Message}");
                        }
                    }
                    else
                    {
                        this.LogError($"请求下料视觉失败，状态码: {response.StatusCode}");
                    }
                }
            }
            catch (Exception e)
            {
                this.LogError($"WriteBlankingPartData失败: {e.Message}");
            }

            this.LogDebug("End WriteBlankingPartData.");
            return ret;

            // 局部函数
            string GetStringValue(Dictionary<string, object> dict, string key)
            {
                return dict.ContainsKey(key) ? dict[key]?.ToString() ?? "0" : "0";
            }

            string DetermineNeedSort(string taskCode, string lastPart)
            {
                if (taskCode.Length >= 2 && taskCode.Substring(0, 2) != "PP" && lastPart == "1")
                {
                    return "1";
                }
                return "0";
            }
        }


        public bool AutoRun { get; set; } = false;
        /// <summary>
        /// 拉去工单后，把工单信息写入PLC
        /// </summary>
        public bool ShouldWriteCutInfo { get; set; } = false;
        /// <summary>
        /// 禁止PLC订单号验证，直接使用工单里的零件信息进行加工。这个是为了应对PLC里订单号不对或者没有订单号的情况，
        /// 谨慎使用！开启后可能会导致加工了错误的零件。
        /// </summary>
        public bool DisablePlcOrderIdValidation { get; set; } = false;

        /// <summary>
        /// 加工一个指定的宏
        /// </summary>
        /// <param name="partIndex">零件索引</param>
        /// <param name="macroIndex">宏索引，-1表示最后一个宏</param>
        /// <param name="runProcess">是否进行加工</param>
        /// <param name="setLaserCfg">是否进行设置点激光使能配置</param>
        /// <returns></returns>
        bool ProcessMacroIsRunning = false;
        public async Task<ActivityResult> ProcessMacro(int partIndex, int macroIndex, bool runProcess = true, bool setLaserCfg = false)
        {
            try
            {
                ProcessMacroIsRunning = true;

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
                if(-1 == macroIndex)    // -1表示最后一个宏
                {
                    macroIndex = CurPartMacroCount - 1;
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

                if (runProcess)
                {
                    // 判断这个零件是否已经加工过
                    bool isProcessed = await GetIsPartProcessed(partIndex, Nest);
                    if (isProcessed)
                    {
                        if (IsCheckPartDuplicate)
                        {
                            this.LogError($"零件[{partIndex}]id ={CurPart.Id}已经加工过！IsCheckPartDuplicate={IsCheckPartDuplicate}，不能继续加工。");
                            return ActivityResult.Failed;
                        }
                        else
                        {
                            this.LogWarn($"零件[{partIndex}]id={CurPart.Id}已经加工过！IsCheckPartDuplicate={IsCheckPartDuplicate}。请注意是否重复加工！");
                        }
                    }

                    MacroWorkflow.Reset();
                    // 如果是第一个宏，则报告零件开始
                    //if(IsFirstMacro)
                    //{
                    //    var nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Part, ActivityEvent.Started);
                    //    nwe.PartResult.State = ActivityState.InProgress;
                    //    this.LogInfo($"PLC触发NestWorkflowStateChanged事件.");
                    //    TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ActivityEvent.Started);
                    //}

                    // 设置点激光使能
                    if (setLaserCfg)
                    {
                        var macroPosition = MacroWorkflow.GetMacroPosition();
                        var s = macroPosition.ToString();
                        byte laserByte = IsLaserEnableInCfg(macroPosition) ? (byte)1 : (byte)0;
                        var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
                        log.Info($"零件{partIndex + 1}宏{macroIndex + 1}为：{macroPosition.ToString()}, 点激光配置为{laserByte}, 写入[NodeID_切割参数字节2]。");
                        var bret = plc.WriteValue<byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割参数字节2, laserByte, true);
                    }

                    if (!IsSimulationMode)
                    {
                        var aret = await MacroWorkflow.RunAsync();
                        if (aret.IsCompleted)
                            NextStep = IsLastMacro ? ActionStep.UnloadPart : ActionStep.Cut;
                        else
                            NextStep = ActionStep.Cut;
                        State = ActivityState.Completed;
                        return aret;
                    }
                    else
                    {
                        this.LogWarn($"仿真模式，宏加工不会实际执行。");

                    }
                }
                NextStep = IsLastMacro ? ActionStep.UnloadPart : ActionStep.Cut;
                return ActivityResult.Completed;
            }
            finally
            {
                ProcessMacroIsRunning = false;
            }
        }

        /// <summary>
        /// 带重试的宏加工
        /// </summary>
        /// <param name="partIndex"></param>
        /// <param name="macroIndex"></param>
        /// <param name="runProcess"></param>
        /// <param name="setLaserCfg"></param>
        /// <param name="maxRetries"></param>
        /// <returns></returns>
        public async Task<ActivityResult> ProcessMacroWithRetry(int partIndex, int macroIndex, bool runProcess = true, bool setLaserCfg = false, int maxRetries = -1)
        {
            if(-1 == maxRetries)
            {
                maxRetries = Config.ArcFailSkipPointRetryCount;
            }

            ActivityResult result = ActivityResult.Failed;
            result = await ProcessMacro(partIndex, macroIndex, runProcess, setLaserCfg);
            bool bret = await WaitForRobotFinish(result, false);
            int retryCount = 0;
            while(true)
            {
                if (bret || maxRetries < 1)
                {
                    return result;
                }

                var robot = Executor.CutRobot;
                // R[169]起弧失败起弧状态状态字 -  10:起弧失败  20:起弧失败异常反馈
                string? arcFlag = robot.RpRobotInterface.ReadVar("R[169]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                log.Debug($"R[169]={arcFlag}");
                // 只有是起弧失败才重试
                if ("10" != arcFlag)
                {
                    log.Info($"读取到R[169]={arcFlag}, 不是10,不是起弧失败，就不自动尝试跳点{maxRetries}次了。");
                    return result;
                }
                var ret2 = robot.RpRobotInterface.WriteVar($"R[169]", "20", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                log.Info($"读取到R[169]={arcFlag}, 写入反馈R[169]=20");

                if(MacroWorkflow.IsFlyArc())
                {
                    log.Info($"飞行起弧模式=ON, 并且介个零件[{partIndex + 1}]宏[{macroIndex + 1}]支持飞行，不进行自动跳点尝试。");
                    return result;
                }

                if (retryCount < maxRetries)
                {
                    retryCount++;
                    log.Warn($"零件[{partIndex + 1}]宏[{macroIndex + 1}]加工失败，正在跳点重试... {retryCount}/{maxRetries}");
                    // 这个NextPointArc内部调用了Cut
                    result = await MacroWorkflow.RunAsync(Actions.NextPointArc);
                    bret = await WaitForRobotFinish(result, false);
                }
                else
                {
                    log.Error($"零件[{partIndex + 1}]宏[{macroIndex + 1}]加工失败，已达到最大重试次数{maxRetries}。");
                    return result;
                }
            }

            return result;
        }


        /// <summary>
        /// 加工一个指定的零件
        /// </summary>
        /// <param name="partIndex">零件索引</param>
        /// <returns></returns>
        bool ProcessPartIsRunning = false;
        public async Task<ActivityResult> ProcessPart(int partIndex, int startMacroIndex = 0)
        {
            try
            {
                ProcessPartIsRunning = true;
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

#if false
            return await PartWorkflow.RunAsync();

#else
                var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
                var bret = true;
                // 如果当前步骤不是切割，则执行切割，否则表示切割已经手动执行完成
                log.Info($"NextStep={NextStep}");
                if (ActionStep.Cut == NextStep || ActionStep.Unknown == NextStep)
                {
                    for (int macroIdx = startMacroIndex; macroIdx < CurPartMacroCount; macroIdx++)
                    {
                        TaktLogStart($"切割-正常切割:零件[{partIndex + 1}]宏[{macroIdx + 1}]");
                        bret = plc.WriteValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引, (Int16)(partIndex + 1), true);
                        bret = plc.WriteValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引, (Int16)(macroIdx + 1), true);

                        var ret = await ProcessMacro(partIndex, macroIdx, true, true);
                        TaktLogEnd($"切割-正常切割:零件[{partIndex + 1}]宏[{macroIdx + 1}]");
                        bret = await WaitForRobotFinish(ret, false);
                        if (!bret)
                        {
                            log.Error($"切割零件[{partIndex + 1}]宏[{macroIdx + 1}]错误！");
                            return ActivityResult.Failed;
                        }
                    }
                }

                //if (plc.IsZYB)
                //{
                //    NextStep = ActionStep.Unknown;
                //    return ActivityResult.Completed;
                //}

                TaktLogStart($"切割-零件出料:零件[{partIndex + 1}]");
                var aret = await MacroWorkflow.RunAsync(Actions.UnloadPart);
                bret = await WaitForRobotFinish(aret, false);
                //if (aret.IsCompleted)
                TaktLogEnd($"切割-零件出料:零件[{partIndex + 1}]");
                if (bret)
                    NextStep = IsLastPart ? ActionStep.UnloadProfile : ActionStep.Cut;
                else
                    return ActivityResult.Failed;

                return aret;
#endif
            }
            finally
            {
                ProcessPartIsRunning = false;
            }


        }

        bool ProcessNestIsRunning = false;
        public override async Task<ActivityResult> RunAsync()
        {
            try
            {
                ProcessNestIsRunning = true;
#if false
            var task =  new Task<ActivityResult>( () =>
            {
                var r = base.RunAsync();

                WaitForRobotFinish(r.Result, false);

                return r.Result;
            });
            task.Start();
            return await task;
#else

                if (null == Nest)
                {
                    log.Error($"Nest为null,无法加工！");
                    return ActivityResult.Failed;
                }

                return await Task.Run(async () =>
                {
                    var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
                    int startPartIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引, true);
                    int startMacroIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引, true);
                    this.LogInfo($"开始从Part[{startPartIdx}].Macro[{startPartIdx}]开始自动执行。");

                    this.LogInfo($"执行型材对比。");
                    TaktLogStart($"型材对比");
                    Reset();
                    var ret = await MacroWorkflow.RunAsync(Actions.ProfileLenMeasure);
                    var bret = await WaitForRobotFinish(ret, false);
                    TaktLogEnd($"型材对比");
                    startPartIdx -= 1;
                    startMacroIdx -= 1;
                    for (int partIdx = startPartIdx; partIdx < PartCount; partIdx++)
                    {
                        //TaktLogStart($"切割-正常切割:零件[{partIdx}]");
                        ret = await ProcessPart(partIdx, startMacroIdx);
                        //TaktLogEnd($"切割-正常切割:零件[{partIdx}]");
                        if (!ret.IsCompleted)
                        {
                            this.LogError($"从Part[{startPartIdx + 1}].Macro[{startPartIdx + 1}]开始自动执行，发生错误，停止执行。当前执行到Part[{partIdx + 1}]");
                            return ret;
                        }
                        startMacroIdx = 0;  // 只有第一个零件从[切割工位宏索引]开始，后面循环就从头开始了
                    }
                    TaktLogStart($"切割-余料出料");
                    var aret = await MacroWorkflow.RunAsync(Actions.UnloadProfile);
                    TaktLogEnd($"切割-余料出料");

                    this.LogInfo($"结束从Part[{startPartIdx}].Macro[{startPartIdx}]开始自动执行。");

                    return aret;
                });
#endif
            }
            finally
            {
                ProcessNestIsRunning = false;
            }
        }

        /// <summary>
        /// 新型材切割到位执行的逻辑
        /// </summary>
        public async Task<Nest> OnProfileFeedAsync(bool simNestID = false, bool foreWritePlc = false)
        {
            if(IsRunning)
            {
                log.Error($"加工正在执行，无法拉取工单！请等待加工完成或停止。");
                return null;
            }
            //return null;

            Nest = await GetNewNestOrderAsync(simNestID, foreWritePlc);

            // 只有当id相同的时候才清空喷码nest
            if (Nest?.Id == NestSprayWorkflow.Nest?.Id)
            {
                NestSprayWorkflow.Nest = null;
                this.LogInfo($"喷码型材已经全部移置切割位，置空等待新的型材。");
            }

            return Nest;
        }

        /// <summary>
        /// 获取新工单
        /// </summary>
        /// <param name="simNestID"></param>
        /// <returns></returns>
        public async Task<Nest> GetNewNestOrderAsync(bool simNestID = false, bool foreWritePlc = false)
        {
            Nest? newNest = null;
            this.LogInfo("根据PLC的NestId从WebCam获取Nest.");
            //this.LogInfo("不拉工单了，临时用的！！！！！！！！！！！！！！！.");
            //return this.Nest;

            if (FeedNestRequest == null)
            {
                this.LogError("未设置FeedNestRequest！");
                //this.Nest = null;
                NestSprayWorkflow.Nest = null;
                return null;
            }
            try
            {
                var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
                string? nestID = "";
                // 如果手工按键模拟上料，跳过喷码流程，直接取新工单切割
                if (simNestID)
                {
                    this.LogWarn($"手工按键模拟上料，跳过喷码流程，直接取新工单切割");
                    newNest = await FeedNestRequest.Invoke(null,false);
                    this.LogInfo($"获取到切割工位型材ID为：{newNest?.Id}  工单NO为：{newNest?.No}  工单任务为:{newNest?.SerialNumber}");
                    if(null == newNest)
                    {
                        this.LogError($"切割工位型材ID为空，无法继续。");
                    }

                    // 模拟拉工单总是会写入PLC
                    if (ShouldWriteCutInfo || foreWritePlc)
                    {
                        nestID = await plc.ReadValueAsync<string>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位型材ID, true);
                        this.LogInfo($"当前PLC的切割工位型材ID={nestID}");
                        this.LogInfo($"写入PLC的切割工位型材ID={newNest?.Id}");
                        //plc.WriteCutNestInfo(newNest, CurPartIndex);
                        this.Nest = newNest;
                        await WritePlcNestInfoAsync((NestContext)Context);

                    //    await plc.WriteValueAsync<string>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位型材ID, newNest?.Id, true);
                    //    var writeNestID = await plc.ReadValueAsync<string>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位型材ID, true);
                    //    this.LogInfo($"读取写入后PLC的切割工位型材ID={writeNestID}");
                    }
                    else
                    {
                        var plcNestID = plc.ReadValue<string>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位型材ID, true);
                        if (plcNestID != newNest?.Id)
                        {
                            log.Warn($"！！！请注意！！！拉取的Nest[{newNest?.SerialNumber}],id=[{newNest?.Id}],没有同步写入PLC，二者目前不一致，plcNestID=[{plcNestID}]！！！请注意！！！");
                        }
                    }
                    return newNest;
                }

                // 仿真模式直接从喷码取
                if (IsSimulationMode)
                {
                    nestID = NestSprayWorkflow?.Nest?.Id;
                }
                else
                {
                    nestID = plc.ReadValue<string>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位型材ID, true);
                }

                if (string.IsNullOrEmpty(nestID))
                {
                    this.LogError($"从PLC读取切割工位型材ID失败。");
                }
                
                this.LogInfo($"切割工位型材ID为：{nestID}");
                
                if (DisablePlcOrderIdValidation)
                {
                    log.Warn($"DisablePlcOrderIdValidation={DisablePlcOrderIdValidation}，不验证PLC订单号，直接使用工单信息进行加工。");
                    nestID = null;
                }
                else if (string.IsNullOrEmpty(nestID))
                {
                    this.LogError($"切割工位型材ID为空，无法继续。");
                }
                
                if (!string.IsNullOrEmpty(nestID) || DisablePlcOrderIdValidation)
                {
                    newNest = await FeedNestRequest.Invoke(nestID, false);
                    this.LogInfo($"获取到切割工位型材ID为：{newNest?.Id}  工单NO为：{newNest?.No}  工单任务为:{newNest?.SerialNumber}");
                }
            }
            catch (Exception ex)
            {
                this.LogError($"获取型材信息异常:{ex.Message}，{ex.StackTrace},InnerException={ex.InnerException}");
                return null;
            }

            if(newNest == null)
            {
                this.LogWarn("咋获取到的型材为null呢？执行不下去了。");
                return null;
            }

            if(AutoRun)
            {
                this.Nest = newNest;
                this.LogInfo($"开始自动执行({this.Nest.SerialNumber}).");
                await RunAsync();
                this.LogInfo($"开始自动执行完成({this.Nest.SerialNumber}).");
            }

            return newNest;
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

        /// <summary>
        /// 节拍记录
        /// </summary>
        /// <param name="msg"></param>
        public void TaktLog(string name, string msg, bool startOrEnd)
        {
            string formattedTime = "";
            if (_taktStopwatch != null)
            {
                _taktStopwatch?.Stop();
                // 获取计时结果
                TimeSpan elapsedTime = _taktStopwatch.Elapsed;
                // 格式化输出为 小时:分钟:秒.毫秒 的形式
                formattedTime = string.Format("{0:D2}:{1:D2}:{2:D2}.{3:D3}",
                    elapsedTime.Hours,
                    elapsedTime.Minutes,
                    elapsedTime.Seconds,
                    elapsedTime.Milliseconds);
            }

            if (startOrEnd)
            {
                taktLog.Info($"[{formattedTime}]{name}:开始:{msg}");
                currentTaktName_ = name;
                _taktStopwatch = Stopwatch.StartNew();
            }
            else
            {

                if (currentTaktName_ != name)
                {
                    taktLog.Warn($"节拍记录不匹配，当前节拍为:{currentTaktName_},当前结束节拍为:{name}");
                }
                taktLog.Info($"[{formattedTime}]{name}:结束:{msg}");
                _taktStopwatch = Stopwatch.StartNew();
            }
        }

        /// <summary>
        /// 记录一个节拍开始
        /// </summary>
        /// <param name="name"></param>
        public void TaktLogStart(string name)
        {
            TaktLog(name, "", true);
        }

        /// <summary>
        /// 记录一个节拍结束
        /// </summary>
        /// <param name="name"></param>
        public void TaktLogEnd(string name)
        {
            TaktLog(name, "", false);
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
                        this.LogInfo($"收到[切割工位状态字节]为={e},型材归零位，准备切割。（切割位型材到位信号触发）");
                        TaktLogStart("型材到切割位");
                        string? nestID = IsSimulationMode ?
                            NestSprayWorkflow?.Nest?.Id :   // 仿真模式下从喷码Nest获取id，真实执行从PLC读取id
                            plc.ReadValue<string>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位型材ID, true);
                        if (_preloadNest?.Id == nestID)
                        {
                            this.LogInfo($"预加载Nest工单匹配，使用预加载工单。");
                            // 等待预处理完成
                            if(!_preloadEvent.Wait(1000 * 60))
                            {
                                log.Error($"等待预处理失败！等了1分钟还没完！");
                            }
                            //await PrepareNestAsync(_preloadNest, true);
                            Nest = _preloadNest;
                            bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割工位状态, (Byte)2, true);
                            this.LogInfo($"写切割工位状态字节为=2,信息发送完成");
                        }
                        else
                        {
                            var newNest = await OnProfileFeedAsync();
                            if (newNest != null)
                            {
                                Nest = newNest;
                                //ret = await WritePlcNestInfoAsync((NestContext)Context);
                                bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割工位状态, (Byte)2, true);
                                this.LogInfo($"写切割工位状态字节为=2,信息发送完成");
                            }
                            else
                            {
                                this.LogError($"获取切割上料Nest信息失败！不会发送切割工位状态字节为=2。");
                            }
                        }
                        TaktLogEnd("型材到切割位");
                        //this.LogInfo($"开始自动执行({this.Nest.SerialNumber}).");

                        ////await RunAsync();
                        //this.LogInfo($"开始自动执行完成({this.Nest.SerialNumber}).");

                        break;

                    case 2:
                        break;

                    case 20:    // 起弧失败
                        this.LogWarn($"收到[切割工位状态字节]为={e}, 起弧失败. 停止继续执行.");
                        await StopAsync();
                        //this.LogInfo($"停止完成，入切割控制字节=20,PC执行宏切割停止。");
                        //bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)20, true);
                        break;
                    case 30:    // 断弧
                        this.LogWarn($"收到[切割工位状态字节]为={e}, 断弧失败. 停止继续执行.");
                        await StopAsync();
                        //this.LogInfo($"停止完成，入切割控制字节=20,PC执行宏切割停止。");
                        //bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)20, true);
                        break;
                    case 3: // 型材到夹爪了
                        TaktLogStart("工单预加载");
                        this.LogInfo($"收到[切割工位状态字节]为={e}, 型材到夹爪了。准备预加载工单");
                        _preloadEvent.Reset();
                        _preloadNest = await GetNewNestOrderAsync();
                        if (_preloadNest != null)
                        {
                            _preloadNest = await PrepareNestAsync(_preloadNest, false);
                            this.LogInfo($"预加载工单成功，型材ID={_preloadNest.Id}");
                            // 后台更新零件信息
                            UpdatePartInfo(_preloadNest);
                        }
                        else
                        {
                            this.LogError($"预加载工单失败。");
                        }
                        _preloadEvent.Set();
                        TaktLogEnd("工单预加载");
                        break;

                    default:
                        this.LogWarn($"收到[切割工位状态字节]为={e}.(不支持的操作）");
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
            Task.Run(() =>
            {
                OnPlcCutControlByteChangedAsync(sender, e);
            });
        }

        /// <summary>
        /// 切割控制字节消息处理
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        /// <returns></returns>
        protected virtual async Task OnPlcCutControlByteChangedAsync(object? sender, int e)
        {
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            ActivityResult ret = ActivityResult.Completed;
            bool bret = false;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

            int partIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引, true);
            int macroIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引, true);
            Robim.Device.PLC.ProfilePLC.切割参数字节_Value cutParam = (Robim.Device.PLC.ProfilePLC.切割参数字节_Value)plc.ReadValue<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割参数字节1, true);
            this.LogInfo($"收到切割控制字节={e},partIdx={partIdx},macroIdx={macroIdx}, 切割参数字节={cutParam}({(int)cutParam})");
            if(0 == e)
            {
                this.LogDebug($"0为握手确认信号，忽略不处理。");
                return;
            }
            int controlByte = await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割控制字节, true);
            if (controlByte != e)
            {
                this.LogWarn($"读取实际控制字节为{controlByte},OPCUA库误报了吧？忽略本次PLC请求。");
                //ret = ActivityResult.Failed;
                return;
            }

            if (3 == e || 7 == e || 30==e || 6==e)
            {
                bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)100, true);
                this.LogInfo($"写入上位机切割状态字节=100,表示上位机收到切割控制字节。并等待控制字节清零。。。");
                controlByte = e;
                if ((CancellationToken.IsCancellationRequested))
                {
                    CancellationTokenSource = new CancellationTokenSource();
                }
                while (controlByte != 0 && !CancellationToken.IsCancellationRequested)
                {
                    Thread.Sleep(100);
                    //controlByte = plc.ReadValue<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割控制字节, true);
                    controlByte = await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割控制字节, true);
                }
                //bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割控制字节, (Byte)0, true);
                this.LogInfo($"等待控制字节清零OK.继续执行。");
            }

            if (!IsSimulationMode)
            {
                // 进行nest id校验
                string plcNestID = plc.ReadValue<string>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位型材ID, true);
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

                if (ret.IsCompleted == false)
                {
                    this.LogError(message: $"获取plcNestID={plcNestID}失败，无法加工。");
                    bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)20, true);
                    this.LogInfo($"写入上位机切割状态字节=20,PC执行宏切割停止。ret={ret},ret.Tags={ret.Tags.ToString()}");
                    return;
                }
            }
            // 

            //切割控制字节3：PLC 发送索引完成
            //切割控制字节4：PC 当前宏切割完成 宏索引+1
            //切割控制字节10：PLC所有切割完成
            //切割控制字节6：PC自动切割整个型材Nest
            //切割控制字节9：PC自动切割整个型材完成
            NestWorkflowEventArgs nwe;
            switch (e)
            {
                case 3:
                    TaktLogStart($"切割-{cutParam}:零件[{partIdx}]宏[{macroIdx}]");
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
                            if (ret.IsCompleted)
                                NextStep = IsLastMacro ? ActionStep.UnloadPart : ActionStep.Cut;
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
                            if (ret.IsCompleted)
                                NextStep = IsLastPart ? ActionStep.UnloadProfile : ActionStep.Cut;
                            else
                                NextStep = ActionStep.UnloadPart;
                            //nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Part, ActivityEvent.AllCompleted);
                            //nwe.PartResult.State = ActivityState.AllCompleted;
                            //this.LogInfo($"PLC触发NestWorkflowStateChanged事件.{nwe}");
                            //TriggerNestWorkflowStateChanged(nwe);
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
                            if (ret.IsCompleted)
                                NextStep = ActionStep.Cut;
                            else
                                NextStep = ActionStep.UnloadProfile;
                            //nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
                            //nwe.NestResult.State = ActivityState.AllCompleted;
                            //this.LogInfo($"PLC触发NestWorkflowStateChanged事件. {nwe}");
                            //TriggerNestWorkflowStateChanged(nwe);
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
                        _ = Task.Run(() =>
                        {
                            //if (waitSec > 0)
                            //{
                            //    this.LogInfo($"Sleep({waitSec})");
                            //    Thread.Sleep(waitSec);
                            //}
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
                    TaktLogEnd($"切割-{cutParam}:零件[{partIdx}]宏[{macroIdx}]");
                    break;

                case 10:
                    this.LogInfo($"收到切割控制字节={e}, PLC所有切割完成。");
                    break;

                case 6:
                    this.LogInfo($"收到切割控制字节={e}, 准备自动执行整个Nest切割。");
                    int cutStatus = plc.ReadValue<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位状态, true);
                    //if(2 != cutStatus)
                    //{
                    //    this.LogError($"切割工位状态错误，期望为2实际为{cutStatus}. 验证保护触发，不进行自动切割！");
                    //    return;
                    //}
                    this.LogInfo($"开始自动执行整个Nest切割({this.Nest?.SerialNumber})-{this.Nest?.Id}.");
                    ret = await RunAsync();

                    WaitForRobotFinish(ret, true);
                    if (ret.IsCompleted)
                    {
                        bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)9, true);
                        this.LogInfo($"写入[上位机切割状态字节]=9，整根型材切割结束。");
                    }
                    else
                    {
                        bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)20, true);
                        this.LogError($"写入[上位机切割状态字节]=20，整根型材切割异常！");
                    }
                    break;

                case 7:
                    // PLC获取点激光参数时,先切换到对应宏
                    ret = await ProcessMacro(partIdx - 1, macroIdx - 1, false);
                    // 小闯要求默认点激光先都启用
                    byte curParam2 = 1;// (IsFirstMacro || IsLastMacro) ? (byte)1 : (byte)0;
                    this.LogInfo($"收到切割控制字节={e},当前 partId={CurPartIndex + 1}, macroId={CurMacroIndex + 1}准备写入默认[切割参数字节2]={curParam2}。");
                    bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_切割参数字节2, (Byte)curParam2, true);

                    this.LogInfo($"写入[上位机切割状态字节]=8,表示写入默认[切割参数字节2]完成。");
                    bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)8, true);
                    break;

                // 执行型材对比
                case 30:
                    this.LogInfo($"执行型材对比。");
                    TaktLogStart($"型材对比");
                    //nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Nest, ActivityEvent.Started);
                    //this.LogInfo($"PLC 触发NestWorkflowStateChanged事件.{nwe}");
                    //TriggerNestWorkflowStateChanged(nwe);

                    Reset();
                    ret = await MacroWorkflow.RunAsync(Actions.ProfileLenMeasure);
                    bret = await WaitForRobotFinish(ret, false);
                    this.LogInfo($"执行型材完成。ret={ret.ToString()}。写入[切割控制字节]=31。");
                    bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (Byte)31, true);
                    TaktLogEnd($"型材对比");
                    NextStep = ActionStep.Cut;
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
        /// <param name="detectArc">断弧检测</param>
        /// <returns></returns>
        public virtual async Task<bool> WaitForRobotFinish(ActivityResult ret, bool writePLC = false, bool detectArc = false)
        {
            bool bret = false;
            try
            {
                var robot = Executor.CutRobot;
                // 先进行断弧检测
                if (detectArc)
                {
                    //var robot = Executor.CutRobot;
                    // R[169]起弧失败起弧状态状态字 -  10:起弧失败  20:起弧失败异常反馈
                    string? arcFlag = robot.RpRobotInterface.ReadVar("R[169]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                    log.Debug($"R[169]={arcFlag}");
                    // 只有是起弧失败才重试
                    if ("10" == arcFlag)
                    {
                        var ret2 = robot.RpRobotInterface.WriteVar($"R[169]", "20", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                        log.Warn($"读取到R[169]={arcFlag}, 起弧失败。写入反馈R[169]=20({ret2})");
                    }
                }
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
        Func<Task<DataTable>> feedDataBaseRequest_;
        public Func<Task<DataTable>> FeedOrderRecordDataDaseRequest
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

        public async Task<DataTable> GetDataTable()
        {
            var Task = await FeedOrderRecordDataDaseRequest.Invoke();
            return Task;
        }

        /// <summary>
        /// 有新的查询，请求新的数据
        /// </summary>
        private Func<string, Task<List<object>>> feedOrderRecordPartDatabaseRequest;

        public Func<string, Task<List<object>>> FeedOrderRecordPartDatabaseRequest
        {
            get { return feedOrderRecordPartDatabaseRequest; }
            set
            {
                // 验证提供的委托是否符合预期签名
                if (value == null || value.Method.GetParameters().Length != 1 ||
                    value.Method.GetParameters()[0].ParameterType != typeof(string) ||
                    value.Method.ReturnType != typeof(Task<List<object>>))
                {
                    this.LogError("The FeedOrderRecordPartDatabaseRequest function must accept a string parameter and return a Task<List<object>>.");
                }

                feedOrderRecordPartDatabaseRequest = value;
            }
        }

        public async Task<List<object>> GetPartDataTable(string no)
        {
            if (FeedOrderRecordPartDatabaseRequest == null)
            {
                this.LogError("FeedOrderRecordPartDatabaseRequest has not been initialized.");
            }

            List<object> result = await FeedOrderRecordPartDatabaseRequest(no);
            return result;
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
                var uri = $"http://localhost:{GetWebCamPort()}/web-cam/api/xn/notice/camBlankingTime";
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
            //await NestSprayWorkflow.OnPlcSprayStatusChanged(this, 1);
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
            plc.WriteValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引,1, true);
            plc.WriteValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引, 1, true);
            Plc_CutControlByteChanged(this, 30);
            for (int partIndex = 0; partIndex < PartCount; partIndex++)
            {
                CurPartIndex = partIndex;
                for(int macroIndex = 0; macroIndex < CurPartMacroCount; macroIndex++)
                {
                    CurMacroIndex  = macroIndex;
                    // 宏切割
                    plc.WriteValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位零件索引, (Int16)(CurPartIndex + 1), true);
                    plc.WriteValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_切割工位宏索引, (Int16)(CurMacroIndex + 1), true);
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
        /// 设置零件是否已经上报下料
        /// </summary>
        /// <param name="orderPartIdStr"></param>
        /// <param name="hasUnloadingReported"></param>
        /// <param name="addIfNotExit"></param>
        /// <returns></returns>
        public async Task<bool> SetPartHasUnloadingReported(string orderPartIdStr, bool hasUnloadingReported, bool addIfNotExit = false)
        {
            // 构建请求 URL
            string url = $"http://localhost:{GetWebCamPort()}/web-cam/api/xn/notice/setPartHasUnloadingReported?orderPartIdStr={orderPartIdStr}&hasUnloadingReported={hasUnloadingReported}&addIfNotExit={addIfNotExit}";
            bool result = await HttpPostRequest<bool>(url, null);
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
            string url = $"http://localhost:{GetWebCamPort()}/web-cam/api/xn/notice/getPartHasUnloadingReported?orderPartIdStr={orderPartIdStr}";
            bool result = await HttpPostRequest<bool>(url, null);
            return result;

        }

        /// <summary>
        /// 查询是否零件已经加工过
        /// </summary>
        /// <param name="orderPartIdStr">orderPart的id</param>
        /// <returns>返回是否零件已经加工过</returns>
        public virtual async Task<bool> GetIsPartProcessed(string orderPartIdStr)
        {
            return await Task.FromResult(false);

        }

        /// <summary>
        /// 查询是否零件已经加工过
        /// </summary>
        /// <param name="partIndex">orderPart的索引</param>
        /// <returns>返回是否零件已经加工过</returns>
        public virtual async Task<bool> GetIsPartProcessed(int partIndex, Nest? nest = null)
        {
            if (nest == null || partIndex < 0 || partIndex >= nest?.Parts.Count)
            {
                log.Error($"GetIsPartProcessed Error. partIndex={partIndex}, nest.Parts.Count={nest?.Parts.Count}");
                return false;
            }

            var part = nest.Parts[partIndex];
            bool isPartProcessed = false;
            if (part.HasParam("IsPartProcessed"))
            {
                isPartProcessed = (part.GetParam<bool>("IsPartProcessed") == true);
                log.Debug($"从参数标签获取GetIsPartProcessed({partIndex})={isPartProcessed}");
            }
            // 如果标签表示没加工过，再次从id查询确认一次
            if(!isPartProcessed)
            {
                isPartProcessed = await GetIsPartProcessed(part.Id);
                part.SetParam("IsPartProcessed", isPartProcessed);
                log.Debug($"设置标签参数GetIsPartProcessed({partIndex})={isPartProcessed}");
            }
            return isPartProcessed;
        }

        /// <summary>
        /// 在新的线程里更新所有零件信息（是否已经加工过）
        /// </summary>
        /// <returns></returns>
        public void UpdatePartInfo(Nest nest)
        {
            if (nest is null)
                return;
            Task.Run(async () =>
            {
                log.Info($"开始更新零件信息共（{nest.Parts.Count}）个。");
                for (int i = 0; i < nest.Parts.Count; i++)
                {
                    bool isPartProcessed = await GetIsPartProcessed(i, nest);
                }
                log.Info($"完成更新零件信息共（{nest.Parts.Count}）个。");
                return true;
            });
        }

        #endregion HTTP请求


        /// <summary>
        /// 通用后处理请求
        /// </summary>
        /// <param name="taskName">任务名称（对任务的描述）</param>
        /// <param name="processName">process名称（生成后处理的名称）</param>
        /// <param name="postScriptName">调用后处理的名称</param>
        /// <param name="procAction">对生成的process进行处理的Action</param>
        /// <param name="robotName">执行后处理的机器人名称</param>
        /// <param name="memberName">调用函数名称（调试用）</param>
        /// <returns>返回后处理执行结果</returns>
        public async Task<ActivityResult> CallPostScript(
            string taskName, string processName, string postScriptName, Action<Robim.Data.Process.Process>? procAction = null,
            string robotName = "spray_robot",
            [CallerMemberName] string memberName = ""
         )
        {
            return await Task.Run(() =>
            {
                return CallPostScript2(taskName, processName, postScriptName, procAction, robotName, memberName);
            });
        }

        public async Task<ActivityResult> CallPostScript2(
            string taskName, string processName, string postScriptName, Action<Robim.Data.Process.Process>? procAction = null,
            string robotName = "spray_robot",
            [CallerMemberName] string memberName = ""
        )
        {
            // A_AUTO_PICK_WORKPIECE
            // A_AUTO_PUSH_WORK

            this.LogInfo($"开始[{taskName}]。{memberName}。");

            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>(robotName);
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = processName;

            if (procAction is not null)
            {
                procAction(scriptProcess);
            }

            if (!string.IsNullOrEmpty(postScriptName))
            {
                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL {postScriptName}" } });
            }

            Robim.Data.Process.ActionResult ret = await Task.FromResult(Executor.DoProcess(scriptProcess, robotName, CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                this.LogError($"机械臂执行失败：{ret.Ret}");
                this.LogInfo($"完成[{taskName}]。{memberName}。");
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            this.LogInfo($"等待[{taskName}]后处理执行完成 ...");
            var wr = await printRobot.WaitForScriptFinish(CancellationToken);
            if (Device.Robot.Robot.WaitResult.Ok != wr)
            {
                this.LogError($"等待机械臂执行失败：{wr}");
                this.LogInfo($"完成[{taskName}]。{memberName}。");
                return ActivityResult.Failed;
            }
            this.LogInfo($"完成[{taskName}]。{memberName}。");

            return ActivityResult.Completed;

        }


        /// <summary>
        /// 获取零件每个宏点激光测量使能字节数组
        /// 用于写给plc
        /// </summary>
        /// <param name="partIndex"></param>
        /// <returns></returns>
        public List<byte> GetPartLaserConfigByte(int partIndex)
        {
            List<byte> laserCtrlBytes = new List<byte>();

            if(Nest is null)
            {
                log.Error($"Nest is null. GetPartLaserConfigByte Error.");
                return laserCtrlBytes;
            }

            if(partIndex < 0 || partIndex < PartCount)
            {
                log.Error($"partIndex is out of range. GetPartLaserConfigByte Error.");
                return laserCtrlBytes;
            }

            var part = Nest.Parts[partIndex];

            // 从右往左加工
            laserCtrlBytes.Add(LocalConfig.LaserEnableMacroPosition.HasFlag(WorkflowConfig.Types.MacroPosition.Right) ? (byte)1 : (byte)0);
            for(int i =0; i < part.MidMacros.Count;i ++)
            {
                laserCtrlBytes.Add(LocalConfig.LaserEnableMacroPosition.HasFlag(WorkflowConfig.Types.MacroPosition.Mid) ? (byte)1 : (byte)0);
            }
            laserCtrlBytes.Add(LocalConfig.LaserEnableMacroPosition.HasFlag(WorkflowConfig.Types.MacroPosition.Left) ? (byte)1 : (byte)0);
            // TODO: 脱手宏判断要放在测量以后

            return laserCtrlBytes;
        }

        /// <summary>
        /// 判断配置中某宏位置是否运行点激光
        /// </summary>
        /// <returns></returns>
        public bool IsLaserEnableInCfg(WorkflowConfig.Types.MacroPosition macroPosition)
        {
            WorkflowConfig.Types.MacroPosition[] testFlags = new WorkflowConfig.Types.MacroPosition[] {
                WorkflowConfig.Types.MacroPosition.Left,
                WorkflowConfig.Types.MacroPosition.Right,
                WorkflowConfig.Types.MacroPosition.Mid,
                WorkflowConfig.Types.MacroPosition.UnClamped
            };

            foreach (var testFlag in testFlags)
            {
                if (LocalConfig.LaserEnableMacroPosition.HasFlag(testFlag) && macroPosition.HasFlag(testFlag))
                    return true;
            }

            return false;
        }

        // 0:废料  1:长料 2:短料  3:超短料
        /// <summary>
        /// 获取零件长度类型
        /// </summary>
        /// <param name="len"></param>
        /// <param name="isRemnant">是否为余料</param>
        /// <returns></returns>
        public virtual WorkpieceLengthType GetWorkpieceLengthType(float len, bool isRemnant)
        {
            // 0:废料  1:长料 2:短料  3:超短料
            // 如果是余料，并且长度小于800，表示废料，partLenType = 0
            //  就是余料是这么区分的：
            // 1、余料小于500: 机器人脱手切完之后掉入废料框，无需出料。
            // 2、余料大于等于500小于等于850: 机器人无法夹持型材送出切割室，只能夹持型材拉出切割室，无需出料。
            // 3、余料大于850: 机器人夹持型材送出切割房，需要出料。
            //      （1）、大于850小于3000: 短余料出料。
            //      （2）、余料大于等于3000；长余料出料。


            WorkpieceLengthConfig cfg = Config.WorkpieceLengthConfig;
            if (isRemnant)
            {
                //if (null == part)
                //{
                //    if(restLen < 500)
                //        partLenType = 0;    // 0:废料
                //    else if(restLen < 1000)
                //        partLenType = 3;    // 3:超短料
                //}

                if (len < cfg.ScrapThreshold)   // 500
                    return WorkpieceLengthType.WorkpieceLengthScrap;    
                else if (len < cfg.UltraShortThreshold) // 1000
                    return WorkpieceLengthType.WorkpieceLengthUltraShort;   
                else if (len < cfg.ShortThreshold)  // 3000
                    return WorkpieceLengthType.WorkpieceLengthShort;        
            }
            else
            {
                //int partLenType = partLen >= 3000 ? 1 : 2;   // 0:废料  1:长料 2:短料  3:超短料
                if (len < cfg.ShortThreshold)
                    return WorkpieceLengthType.WorkpieceLengthShort;    // 小于3000短料
                else
                    return WorkpieceLengthType.WorkpieceLengthStandard; // 长料
            }

            return WorkpieceLengthType.WorkpieceLengthStandard;
        }

        /// <summary>
        /// 生成给PLC用的nest信息，主要更新零件长度类型和余料信息
        /// (目前只给中远B用)
        /// </summary>
        /// <param name="nest"></param>
        /// <param name="includeRemant">是否包括余料</param>
        /// <returns></returns>
        public Nest GetNestInfoToPlc(Nest nest, bool includeRemant = true)
        {
            if(nest == null)
            {
                throw new InvalidOperationException("未加载nest数据！！！");
            }
            // 更新零件长度类型
            foreach (var part in nest.Parts)
            {
                part.LengthType = GetWorkpieceLengthType(part.Length, false);
            }
            // 生成一个新的Nest数据，把余料信息写入
            var plcNest = nest.Clone();

            //if (includeRemant)
            {
                // 余料信息
                float remnantLength = includeRemant ? MacroWorkflow.GetRemnantLength(plcNest) : 0;
                var renmantLengthType = includeRemant ? GetWorkpieceLengthType(remnantLength, true) : WorkpieceLengthType.WorkpieceLengthShort;
                var remnantPart = new Part
                {
                    Id = "offcut",
                    Length = remnantLength,
                    LengthType = renmantLengthType,
                };
                plcNest.Parts.Add(remnantPart);
            }

            return plcNest;
        }


        /// <summary>
        /// 获取WebCam服务端口
        /// </summary>
        /// <returns></returns>
        public override int GetWebCamPort()
        {
            if(Config.Parameters.HasParam("web_cam_port"))
            {
                var port =  Config.Parameters.GetParam<int>("web_cam_port", 8081);
                if (null != port)
                    return port.Value;
            }
            return base.GetWebCamPort();
        }

        record struct NestWorkflowCheckpoint
        {
            static readonly string SavePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Checkpoints");
            static readonly string CheckpointFilePathName = Path.Combine(SavePath, "NestWorkflowCheckpoint.json");
            static readonly string NestFilePathName = Path.Combine(SavePath, "NestWorkflowNest.json");
            static NestWorkflowCheckpoint _checkpoint = new NestWorkflowCheckpoint();

            public NestWorkflowCheckpoint(NestWorkflow nestWorkflow)
            {
                Nest = nestWorkflow.Nest;
                CurPartIndex = nestWorkflow.CurPartIndex;
                CurMacroIndex = nestWorkflow.CurMacroIndex;
            }
            [JsonIgnore]
            public Nest? Nest { get; set; }
            public int CurPartIndex { get; set; }
            public int CurMacroIndex { get; set; }

            public static void Save(NestWorkflow nestWorkflow)
            {
                NestWorkflowCheckpoint checkpoint = new NestWorkflowCheckpoint(nestWorkflow);
                if(_checkpoint == checkpoint)
                {
                    return; // 没有变化，不需要保存
                }
                _checkpoint = checkpoint;
                RP.Common.Json.JsonExtension.ToJsonFile(checkpoint, CheckpointFilePathName);
            }
        }


        /// <summary>
        /// 保存当前工作流的检查点
        /// </summary>
        public override void SaveCheckpoint()
        {


            //RP.Common.Json.JsonExtention.ToJson(
            //    new NestWorkflowCheckpoint(this),
            //    Path.Combine(WorkflowConfig.CheckpointPath, $"{this.GetType().Name}.json"),
            //    true);

        }

        /// <summary>
        /// 恢复工作流到最近的检查点
        /// </summary>
        public override void RestoreFromCheckpoint()
        {
        }

        public void test()
        {
            //this.LogWarn($"NestWorkflow.test()");
            //var nwe = new NestWorkflowEventArgs(this, NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
            //nwe.NestResult.State = ActivityState.AllCompleted;
            //this.LogInfo($"PLC触发NestWorkflowStateChanged事件.{nwe}");
            //TriggerNestWorkflowStateChanged(nwe);
        }
    }
}
