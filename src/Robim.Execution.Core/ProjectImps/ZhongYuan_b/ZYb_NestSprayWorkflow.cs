using NPOI.HPSF;
using NPOI.HSSF.Record;
using NPOI.SS.Formula.Functions;
using Org.BouncyCastle.Asn1.Mozilla;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using RP.Log;
using Serilog;
using System.Collections;
using System.Runtime.CompilerServices;
using static Robim.Device.PLC.ProfilePLC;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.ZhongYuan_b
{
    /// <summary>
    /// 点激光测量参数数据结构体
    /// </summary>
    public struct LaserMeasuementParam
    {
        public Pose ToolTcp;                 // 点激光参考坐标系
        public float MinInterval = 10f;        // 点激光打点最小间隔
        public float PreferInterval = 100f;     // 点激光打点推荐间隔
        public float MaxInterval = 300f;        // 点激光打点最大间隔
        public float MinGroupInterval = 10f;    // 每组点激光的最小间隔
        public float PreferGroupInterval = 100f;// 每组点激光的推荐间隔
        public float MaxGroupInterval = 300f;   // 每组点激光的最大间隔
        public float ColumnRangeExpansion = 5;  // 立柱碰撞区间膨胀值
        public float MinAxisX = -1000.0f;       // 左端极限外部轴
        public float MaxAxisX = 20000;          // 右端极限外部轴
        public float ZeroOffsetX = 0;           // 端面寻找值
        public List<Data.Common.Range> SupportColumnXRange = new List<Data.Common.Range>(); // 支持的立柱X范围列表
        public LaserMeasuementParam()
        {

        }

        public static string GetConfigFilePath(string fileName = "LaserMeasuementParam.json")
        {
            var cfg = RP.Common.Config.CfgRoot.GetInstance("xn_b_sim");
            //log.Info($"项目配置名称为：{cfg.ConfigName}");
            //log.Info($"配置文件目录为：{cfg.ConfigDir}");
            // 加载配置文件
            string configFile = Path.Combine(cfg.ConfigDir, fileName);
            return configFile;
        }

        public bool Load(string fileName = "LaserMeasuementParam.json")
        {
            string configFilePath = GetConfigFilePath(fileName);
            LaserMeasuementParam? config = null;
            if (System.IO.File.Exists(configFilePath))
            {
                //ToolTcp = Pose.Create();
                //bool bRet = RP.Common.Json.JsonExtension.FromJsonFile(this, configFilePath);
                config = RP.Common.Json.JsonExtension.FromJsonFile<LaserMeasuementParam>(configFilePath);
                if (null != config)
                {
                    this = config.Value;
                    //log.Info($"喷码点激光读取配置:[{configFilePath}]成功。");
                    return true;
                }
                else
                {
                    //log.Error($"喷码点激光读取配置:[{configFilePath}]失败！请检查是否格式不对？");
                }
            }
            return false;
        }

        public bool Save(string fileName = "LaserMeasuementParam.json")
        {

            string configFilePath = GetConfigFilePath(fileName);

            return RP.Common.Json.JsonExtension.ToJsonFile(this, configFilePath);
        }
    }


    /// <summary>
    /// 喷码Nest加工流程
    /// </summary>
    public class NestSprayWorkflow : Robim.Execution.ProfileCutting.NestSprayWorkflow
    {
        #region Properties

        /// <summary>
        /// 长短零件长度阈值
        /// </summary>
        public virtual float PartLengthThreshold => 500f;

        // 点激光测量参数
        protected LaserMeasuementParam _laserMeasurementParam = new LaserMeasuementParam();
        /// <summary>
        /// 点激光测量参数
        /// </summary>
        public LaserMeasuementParam LaserParam => _laserMeasurementParam;

        public List<MeasurementWayPoint> LaserPlanes = new List<MeasurementWayPoint>();     // 测量点平面信息

        #endregion  Properties


        #region Constructor
        /// <summary>
        /// NestWorkflow 构造函数
        /// </summary>
        public NestSprayWorkflow(NestWorkflow nw)
            : base(nw)
        {

        }
        #endregion  Constructor

        /// <summary>
        /// 是否是短零件
        /// </summary>
        /// <param name="part"></param>
        /// <returns></returns>
        public virtual bool IsShortPart(Part part)
        {
            return part.Length <= PartLengthThreshold;
        }

        /// <summary>
        /// 返回喷码长度
        /// </summary>
        /// <param name="part"></param>
        /// <returns></returns>
        public virtual float GetTagLength(Part part)
        {
            float tagLen = IsShortPart(part) ? 200 : 320;
            return tagLen;
        }

        public override bool Init()
        {
            var plc0 = DeviceManager.GetDevice<Robim.Device.PLC.PLC>();
            Robim.Device.PLC.ProfilePLC plc = plc0 as Robim.Device.PLC.ProfilePLC;
            if (null != plc)
            {
                //plc.SprayStatusChanged += Plc_SprayStatusChanged;
                plc.SprayControlByteChanged += Plc_SprayControlByteChanged_wrapper;
            }
            else
            {
                this.LogError("未正确配置PLC设备");
            }

            return true;
        }
        #region EventHandler

        bool _isRunning = false;
        private async void Plc_SprayControlByteChanged_wrapper(object? sender, int e)
        {
            if (_isRunning)
            {
                log.Warn("上一次喷码请求还在处理中，忽略本次PLC请求。");
                return;
            }
            _isRunning = true;
            bool ok = true;
            try
            {
                await Plc_SprayControlByteChanged(sender, e);
            }
            catch(Exception ex)
            {
                log.Error($"执行Plc_SprayControlByteChanged出错{ex.ToString()}");
                ok = false;
            }

            if (!ok)
            {
                var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
                var bret = plc.WriteValue(NodeID_上位机喷码状态字节, (Byte)上位机喷码状态字节_Value.执行错误, true);
            }
            _isRunning = false;
        }

        private async Task Plc_SprayControlByteChanged(object? sender, int e)
        {
            // 只处理 喷码控制字节 为 请求执行 的
            if ((int)喷码控制字节_Value.请求执行 != e)
            {
                this.LogDebug($"喷码控制字节 = {e} 不等于 {喷码控制字节_Value.请求执行}({(int)喷码控制字节_Value.请求执行}), 忽略 。。。");
                //ret = ActivityResult.Failed;
                return;
            }

            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            ActivityResult ret = ActivityResult.Completed;
            bool bret = false;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

            // Step1 读取喷码控制字节和参数
            int partIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_喷码工位零件索引, true);
            Robim.Device.PLC.ProfilePLC.喷码参数字节_Value param = (Robim.Device.PLC.ProfilePLC.喷码参数字节_Value)plc.ReadValue<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_喷码参数字节, true);
            this.LogInfo($"收到喷码控制字节={e},partIdx={partIdx}, 喷码参数字节={param}({(int)param})");
            int controlByte = await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_喷码控制字节, true);
            if (controlByte != e)
            {
                this.LogWarn($"读取实际控制字节为{controlByte},OPCUA库误报了吧？忽略本次PLC请求。");
                //ret = ActivityResult.Failed;
                return;
            }

            // Step2 写入收到控制字节信号等待等待喷码控制字节清零OK
            bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机喷码状态字节, (Byte)Robim.Device.PLC.ProfilePLC.上位机喷码状态字节_Value.收到控制字节, true);
            this.LogInfo($"写入上位机喷码状态字节={(int)Robim.Device.PLC.ProfilePLC.上位机喷码状态字节_Value.收到控制字节},表示上位机收到喷码控制字节。并等待控制字节清零。。。");
            controlByte = e;
            if ((CancellationToken.IsCancellationRequested))
            {
                CancellationTokenSource = new CancellationTokenSource();
            }
            while (controlByte != 0 && !CancellationToken.IsCancellationRequested)
            {
                Thread.Sleep(100);
                controlByte = await plc.ReadValueAsync<Byte>(Robim.Device.PLC.ProfilePLC.NodeID_喷码控制字节, true);
            }
            this.LogInfo($"等待喷码控制字节清零OK.继续执行。");


            // Step3 进行nest id校验
            //string plcNestID = plc.ReadValue<string>(Robim.Device.PLC.ProfilePLC.NodeID_喷码工位型材ID, true);
            //if (null == Nest)
            //{
            //    this.LogWarn($"上位机喷码Nest为空，从WebCam获取Nest。plcNestID={plcNestID}");
            //    if (null == await OnProfileFeedAsync())
            //        ret = ActivityResult.Failed;
            //}
            //else if (Nest.Id != plcNestID)
            //{
            //    this.LogWarn($"plcNestID={plcNestID},但是上位机喷码NestId={Nest.Id}, No={Nest.No}. 以plc为准从WebCam获取Nest。");
            //    if (null == await OnProfileFeedAsync())
            //    {
            //        ret = ActivityResult.Failed;
            //    }
            //}

            //if (ret.IsCompleted == false)
            //{
            //    this.LogError(message: $"获取plcNestID={plcNestID}失败，无法加工。");
            //    bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机喷码状态字节, (Byte)20, true);
            //    this.LogInfo($"写入上位机切割状态字节=20,PC执行宏切割停止。ret={ret},ret.Tags={ret.Tags.ToString()}");
            //    return;
            //}

            // Step4 根据控制字节执行喷码流程
            //if ((int)Robim.Device.PLC.ProfilePLC.喷码控制字节_Value.请求执行 != controlByte)
            //{
            //    this.LogWarn($"控制字节={controlByte}不是请求执行({(int)喷码控制字节_Value.请求执行})，忽略。");
            //    return;
            //}

            上位机喷码状态字节_Value status = 上位机喷码状态字节_Value.状态正常;
            switch (param)
            {
                case Device.PLC.ProfilePLC.喷码参数字节_Value.请求型材信息:
                    this.LogInfo($"喷码状态字节={e},型材到达喷码位，请求型材信息");
                    //this.Nest = await FeedNestRequest.Invoke();
                    var newNest = await OnProfileFeedAsync();
                    if (null == newNest)
                    {
                        this.LogError($"获取Nest信息失败，无法发送喷码信息。");
                        bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机喷码状态字节, (Byte)上位机喷码状态字节_Value.获取Nest信息失败, true);
                        this.LogInfo($"写上位机喷码状态字节={(Byte)上位机喷码状态字节_Value.获取Nest信息失败},信息发送完成");
                        return;
                    }
                    // 校验NEST数据
                    newNest = await NestWorkflow.PrepareNestAsync(newNest);
                    Nest = newNest;
                    NestWorkflow.TriggerNestWorkflowStateChanged(newNest, NestWorkflowEventType.Nest, ProductionLineEvent.StartLoading);

                    ret = await WritePlcNestInfoAsync((NestContext)Context);
                    bret = plc.WriteValue(NodeID_上位机喷码状态字节, (Byte)上位机喷码状态字节_Value.执行完成, true);
                    this.LogInfo($"写上位机喷码状态字节={(Byte)上位机喷码状态字节_Value.执行完成},信息发送完成");

                    // 启动喷码
                    this.LogInfo($"型材初始后先启动喷码。");
                    var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
                    var res = printer.GetStatus();
                    if (res != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
                        res = printer.StartPrint();
                    return;
                    break;


                case 喷码参数字节_Value.寻找端面:
                    this.LogInfo($"{param} - 执行中");
                    ret = await FindProfilePosition();
                    status = ret.IsCompleted ? 上位机喷码状态字节_Value.执行完成 : 上位机喷码状态字节_Value.寻找端面失败;
                    break;
                case 喷码参数字节_Value.型材对比:
                    this.LogInfo($"{param} - 执行中");
                    ret = await MeasurePrintProfileSize();
                    status = ret.IsCompleted ? 上位机喷码状态字节_Value.执行完成 : 上位机喷码状态字节_Value.型材对比失败;
                    break;
                case 喷码参数字节_Value.喷码:
                    this.LogInfo($"{param} - 执行中");
                    // PLC给的索引从1开始，这里从0开始要减1
                    ret = await PrintQRCode(partIdx - 1);
                    status = ret.IsCompleted ? 上位机喷码状态字节_Value.执行完成 : 上位机喷码状态字节_Value.喷码失败;
                    break;
                case 喷码参数字节_Value.型材喷码:
                    this.LogInfo($"{param} - 执行中");
                    // PLC给的索引从1开始，这里从0开始要减1
                    ret = await NestPrintQRCode(partIdx - 1);
                    status = ret.IsCompleted ? 上位机喷码状态字节_Value.执行完成 : 上位机喷码状态字节_Value.型材喷码失败;
                    break;
                case 喷码参数字节_Value.回Home:
                    this.LogInfo($"{param} - 执行中");
                    ret = await RobotGoHomeAll();
                    status = ret.IsCompleted ? 上位机喷码状态字节_Value.执行完成 : 上位机喷码状态字节_Value.回Home失败;
                    break;
                case 喷码参数字节_Value.本体回Home:
                    this.LogInfo($"{param} - 执行中");
                    ret = await RobotGoHome();
                    status = ret.IsCompleted ? 上位机喷码状态字节_Value.执行完成 : 上位机喷码状态字节_Value.回Home失败;
                    break;
                case 喷码参数字节_Value.点激光定位:
                    this.LogInfo($"{param} - 执行中");
                    CurPartIndex = partIdx - 1;
                    ret = await LaserMeasurement();
                    status = ret.IsCompleted ? 上位机喷码状态字节_Value.执行完成 : 上位机喷码状态字节_Value.点激光定位失败;
                    break;
                case 喷码参数字节_Value.画线:
                    this.LogInfo($"{param} - 执行中");
                    var macroIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.WGQ_NodeID_画线宏索引, true);
                    this.LogInfo($"读取到[画线宏索引]={macroIdx}");
                    // PLC给的索引从1开始，这里从0开始要减1
                    ret = await PrintLine(partIdx - 1, macroIdx - 1);
                    status = ret.IsCompleted ? 上位机喷码状态字节_Value.执行完成 : 上位机喷码状态字节_Value.画线失败;
                    break;
                case 喷码参数字节_Value.型材画线:
                    this.LogInfo($"{param} - 执行中");
                    macroIdx = plc.ReadValue<Int16>(Robim.Device.PLC.ProfilePLC.WGQ_NodeID_画线宏索引, true);
                    this.LogInfo($"读取到[画线宏索引]={macroIdx}");
                    // PLC给的索引从1开始，这里从0开始要减1
                    ret = await NestPrintLine(partIdx - 1, macroIdx - 1);
                    status = ret.IsCompleted ? 上位机喷码状态字节_Value.执行完成 : 上位机喷码状态字节_Value.型材画线失败;
                    break;

                case 喷码参数字节_Value.型材喷码完成:
                    this.LogInfo($"{param} - 执行中");
                    NestWorkflow.State = ActivityState.AllCompleted;
                    NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
                    status = 上位机喷码状态字节_Value.执行完成;
                    //status = ret.IsCompleted ? 上位机喷码状态字节_Value.执行完成 : 上位机喷码状态字节_Value.型材喷码完成失败;
                    break;

                default:
                    this.LogWarn($"不支持的喷码参数:{param}({(int)param}).");
                    status = 上位机喷码状态字节_Value.参数不支持;
                    break;
            }

            bret = plc.WriteValue(NodeID_上位机喷码状态字节, (Byte)status, true);
            if (上位机喷码状态字节_Value.执行完成 == status)
            {
                this.LogInfo($"{param} - 执行完成，写入[上位机喷码状态字节]={status}({(Byte)status}),信息发送完成");
            }
            else
            {
                this.LogError($"{param} - 执行失败，写入[上位机喷码状态字节]={status}({(Byte)status}),信息发送完成");
            }
        }


        public async Task Plc_SprayStatusChanged(object? sender, int e)
        {
            ActivityResult ret = ActivityResult.Completed;
            bool bret = false;
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

            switch (e)
            {
                case 1:
                    this.LogInfo($"喷码状态字节={e},型材到达喷码位，请求型材信息");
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
        #endregion EventHandler



        #region ExecuteMethod
        /// <summary>
        /// 写Nest信息到Plc
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        public override async Task<ActivityResult> WritePlcNestInfoAsync(NestContext activityContext)
        {
            this.LogDebug("Start WritePlcNestInfo.");

            // 生成一个新的Nest数据，把零件长度信息和余料信息写入
            var writeNest = NestWorkflow.GetNestInfoToPlc(activityContext.Data, false);

            var ret = await Task.Run(() => Executor.WritePlcNestInfo(writeNest));

            this.LogDebug("End WritePlcNestInfo.");

            return ToActivityResult(ret);
        }


        public virtual async Task<ActivityResult> MeasurePrintProfileSize()
        {
            float totalProjection = 0;
            var aRet = await CallPostScript("型材对比", "RP_MEASURE_PRINT_PROFILE", "A_HEIGHT_CALCULATION_AUTO",
                (Robim.Data.Process.Process scriptProcess) =>
                {
                    var nest = Nest;
                    // R[50]:型材面板投影
                    // R[51]:型材腹板投影
                    // R[52]:型材总投影
                    // 数据输出
                    // R[100]:宽度测量结果
                    AddSetVar(scriptProcess, 50, (float)nest.Profile.FlangeProjectionWidth, "型材面板投影");
                    AddSetVar(scriptProcess, 51, (float)nest.Profile.WebProjectionWidth, "型材腹板投影");
                    totalProjection = (float)(nest.Profile.FlangeProjectionWidth + nest.Profile.WebProjectionWidth);
                    AddSetVar(scriptProcess, 52, totalProjection, "型材总投影");
                });

            if (!aRet.IsCompleted)
            {
                return aRet;
            }
            //型材对比执行前清理一次喷码缓存，喷码信息发送就不用清了
            var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
            //printer.ClearBuffer();

            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            this.LogDebug($"开始读取R[100]");
            float measureResult = printRobot.RpRobotInterface.ReadVarFloat($"R[100]");
            this.LogDebug($"读取R[100]型材测量结果={measureResult:F2}");

            float errorValue = measureResult - totalProjection;
            //const float errorValueLimit = 10;
            float lowerError = (float)NestWorkflow.Config.ProfileLengthTolerance.Min;
            float upperError = (float)NestWorkflow.Config.ProfileLengthTolerance.Max;
            string strTolerance = $"[{lowerError:F2},{upperError:F2}].";
            //bool isOK = Math.Abs(errorValue) <= errorValueLimit;
            bool isOK = (errorValue >= lowerError && errorValue <= upperError);
            if (isOK)
            {
                this.LogInfo($"型材理论投影宽度={totalProjection:F2},实际测量{measureResult:F2}，实际误差为{errorValue:F2}<误差范围{strTolerance}, 结果OK");
                this.LogInfo("完成型材对比。MeasurePrintProfileSize。");
            }
            else
            {
                this.LogError($"型材理论投影宽度={totalProjection:F2},实际测量{measureResult:F2}，实际误差为{errorValue:F2}>误差范围{strTolerance}, 结果失败!");
                this.LogInfo("完成型材对比。MeasurePrintProfileSize。");
            }

            ActivityResult ar = isOK ? ActivityResult.Completed : ActivityResult.Failed;
            return ar;
        }

        /// <summary>
        /// 寻找端面
        /// </summary>
        /// <returns></returns>
        public virtual async Task<ActivityResult> FindProfilePosition()
        {
            var aRet = await CallPostScript("寻找端面", "RP_FIND_PROFILE_POS", "A_END_FACE_CALCULATION_AUTO",
                (Robim.Data.Process.Process scriptProcess) =>
                {
                    var nest = Nest;
                });

            if (!aRet.IsCompleted)
            {
                return aRet;
            }

            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            this.LogDebug($"开始读取R[101]");
            float measureResult = printRobot.RpRobotInterface.ReadVarFloat($"R[101]");
            this.LogDebug($"读取R[101]型材端面测量差={measureResult:F2}");

            this.LogInfo("完成寻找端面。FindProfilePosition。");

            return ActivityResult.Completed;
        }

        public async Task<ActivityResult> CallPostScript(
            string taskName, string processName, string postScriptName, Action<Robim.Data.Process.Process>? procAction = null,
            [CallerMemberName] string memberName = ""
        )
        {
            return await CallPostScript(taskName, "spray_robot", processName, postScriptName, procAction, memberName);
        }
#if false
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

            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL {postScriptName}" } });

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
#endif

        public virtual string GetSprayStr(int partIndex = -1)
        {
            //return @"@PrintData|2.zhl@TXT1/|N1131-DH2P-LB37B-S3,QR1/|0-0-123,TXT2/|U-DNV/A36,TXT3/|250x9x14x16x12000,TXT4/|2503B0058";
            var nest = Nest;
            var part = Nest.Parts[partIndex];
            string template = IsShortPart(part) ? "1.zhl" : "2.zhl";
            string sprayStr = "";
            string txtLine1 = "";
            string txtLine2 = "";
            string txtLine3 = "";
            string txtLine4 = "";
            if (part.MarkingTextGroup?.Content.Count > 0)
            {
                template = IsShortPart(part) ? "2_1.zhl" : "2_2.zhl";
                log.Info($"发现零件[{partIndex + 1}]模板内置喷码信息，优先使用之。");
                txtLine1 = part.MarkingTextGroup.Content.ElementAtOrDefault(0) ?? "";
                txtLine2 = part.MarkingTextGroup.Content.ElementAtOrDefault(1) ?? "";
                txtLine3 = part.MarkingTextGroup.Content.ElementAtOrDefault(2) ?? "";
                string txtQR = $"{txtLine1} {txtLine2} {txtLine3}";
                sprayStr = $"@PrintData|{template}@TXT1/|{txtLine1},QR1/|{txtQR},TXT2/|{txtLine2},TXT3/|{txtLine3}";
                return sprayStr;
            }

            string timeString = DateTime.Now.ToString("yyMMddHHmm");
            //string sprayStr = $"@PrintData|1.zhl@TXT1/|{part.ProjectNumber}-{part.SegmentNumber}-{part.SerialNumber},QR1/|{part.ProjectNumber}-{part.SegmentNumber}-{part.SerialNumber},TXT2/|Dest:{part.WorkingLacation},TXT3/|Dev:QGJ01,TXT4/|Time:{timeString}";
            // @PrintData|2.zhl@TXT1/|N1131-DH2P-LB37B-S3,QR1/|0-0-123,TXT2/|U-DNV/A36,TXT3/|250x9x14x16x12000,TXT4/|2503B0058\r\n
            // 项目号-分段号-零件编号
            // 二维码
            // 流向-船级社-材质
            // 型材尺寸x零件长度
            // 钢号

            // 分段号先不要了
            // https://applink.feishu.cn/client/message/link/open?token=AmbhLq28iAACZ9efiGmqgAI%3D

            // 项目号
            string projectNumber = part.ProjectNumber;
            //projectNumber = "N1252";
            //船级社
            string certificate = Nest?.Certificate == "" ? "LR+CCS" : Nest?.Certificate;
            string txt1 = $"{projectNumber}-{part.SerialNumber}";
            string workingLacation = part.WorkingLacation;
            if (string.IsNullOrEmpty(workingLacation) || workingLacation == "空")
            {
                workingLacation = "LW";
                log.Warn($"零件{part.SerialNumber}流向为空，强制设置为LW");
            }
            string txt2 = $"{workingLacation}-{certificate}/{part.Quality}";

            //string txt3 = $"{Nest?.Profile.ParamB}x{Nest?.Profile.ParamA}x{Nest?.Profile.ParamC}x{Nest?.Profile.ParamD}x{part.MLength}";
            string txt3 = $"{Nest?.Profile.Dimension}x{part.MLength}";
            string txt4 = $"{Nest?.SteelNumber}";
            txt4 = txt4 == "" ? "000" : $"{Nest?.SteelNumber}";
            //string txt5 = IsShortPart(part) ? "1.zhl" : "2.zhl";
            sprayStr = $"@PrintData|{template}@TXT1/|{txt1},QR1/|{txt1},TXT2/|{txt2},TXT3/|{txt3},TXT4/|{txt4}";
            return sprayStr;
        }

        public async Task<ActivityResult> WritePrinterContent(int partIndex = -1)
        {
            if (null == Nest)
            {
                this.LogError("没加载喷码Nest");
                return ActivityResult.Failed;
            }

            string sprayStr = GetSprayStr(partIndex);
            var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
            //printer.ClearBuffer();
            this.LogInfo($"发送零件[{partIndex + 1}]喷码命令:{sprayStr}");
            var part = Nest.Parts[partIndex];
            log.Debug($"喷码工艺坐标:{part.TagPose.ToStr()}");
            var ret = printer.SendCmd(sprayStr);
            return (ret == Device.InkjetPrinter.XinShanLianPUV.RetValue.Success) ? ActivityResult.Completed : ActivityResult.Failed;
        }

        public async Task<ActivityResult> WritePrinterCurveContent()
        {
            var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();

            string sprayStr = $"@PrintData|3.zhl@$$$$";
            this.LogInfo($"发送喷逆直线模板命令:{sprayStr}");
            var printRet = printer.SendCmd(sprayStr);
            if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
            {
                log.Error($"发送逆直线模板失败，返回值={printRet}");
                return ActivityResult.Failed;
            }
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 进行二维码喷码
        /// </summary>
        /// <param name="partIndex">索引从0开始，-1表示使用NestWorkflow当前零件索引</param>
        /// <returns>返回执行结果</returns>
        public virtual async Task<ActivityResult> PrintQRCode(int partIndex = -1)
        {
            if (null == Nest)
            {
                this.LogError("没加载喷码Nest");
                this.LogInfo($"完成零件[{partIndex + 1}]喷码。PrintQRCode。");
                return ActivityResult.Failed;
            }
            var nest = Nest;

            if (-1 == partIndex)
            {
                partIndex = CurPartIndex;
            }

            if (partIndex >= nest.Parts.Count)
            {
                this.LogError($"零件索引[{partIndex}]超出范围");
                this.LogInfo($"完成零件[{partIndex + 1}]喷码。PrintQRCode。");
                return ActivityResult.Failed;
            }
            CurPartIndex = partIndex;

            var part = nest.Parts[partIndex];
            this.LogDebug($"当前零件索引={partIndex + 1}, serial_number={part.SerialNumber}");

            var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
            //// 1.喷码软件停止
            //var printRet = printer.StopPrint();
            //if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
            //{
            //    log.Warn($"喷码软件停止失败，返回值={printRet}");
            //}

            // 2.1 喷码前先启动在清除（2025/5/16）
            var res = printer.GetStatus();
            int i = 0;
            if (res != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
            {
                while (true)
                {
                    i++;
                    if (CancellationToken.IsCancellationRequested)
                    {
                        Logger.Warn("取消喷码操作");
                        return ActivityResult.Failed;
                    }
                    res = printer.StartPrint();
                    if (res != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
                    {
                        Logger.Error("喷码机重新启动失败！");
                        Task.Delay(1000).Wait();
                    }
                    else
                    {
                        Logger.Info("喷码机重新启动成功。");
                        break;
                    }
                    if (i > 5)
                    {
                        Logger.Error("喷码机重新启动超时");
                        return ActivityResult.Failed;
                    }
                }

                //res = printer.ClearBuffer();
            }
            else
            {
                //res = printer.ClearBuffer();
            }

            //判断喷码机是否上电
            var StatusRes = printer.GetStatus();
            if (StatusRes != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
            {
                Logger.Error($"喷码机未就绪，返回值={StatusRes}");
                return ActivityResult.Failed;
            }

            // 2.切换分页打印模式
            var printRet = printer.PrintMethodPaging();
            if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
            {
                log.Error($"切换分页打印模式失败，返回值={printRet}");
                return ActivityResult.Failed;
            }
            //// 3.喷码软件启动
            //printRet = printer.StartPrint();
            //if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
            //{
            //    log.Error($"喷码软件启动失败，返回值={printRet}");
            //    return ActivityResult.Failed;
            //}

            // 4.发送喷码内容
            var aRet = await WritePrinterContent(partIndex);
            if (!aRet.IsCompleted)
            {
                return aRet;
            }


            // ------------- 临时延时 -------------
            int delaySeconds = 10;
            if (delaySeconds > 0)
            {
                log.Warn($"临时延时{delaySeconds}秒，用于喷码时序问题测试！");
                Task.Delay(1000 * delaySeconds).Wait();
                log.Info($"临时延时{delaySeconds}秒，完成。");
            }
            // ------------- 临时延时 -------------

            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");

            aRet = await CallPostScript($"零件[{partIndex + 1}]喷码", "RP_PRINT_QRCODE", "A_INKJET_AUTO",
            (Robim.Data.Process.Process scriptProcess) =>
            {
                this.LogDebug($"开始读取R[101]");
                float measureResult = printRobot.RpRobotInterface.ReadVarFloat($"R[101]");
                this.LogDebug($"读取R[101]型材端面测量差={measureResult:F2}");


                //R[53]:喷码位喷码轴值=660+喷码位置-R[101]
                //R[50]:型材面板投影
                //R[51]:型材腹板投影
                //R[52]:型材总投影
                //R[54]:喷码X
                //R[55]:喷码Y(取负值）
                //R[56]:喷码Z
                //R[57]:型材角度
                //float tagLen = 125;    // 喷码长度
                double angleFlange = AddScriptParam(scriptProcess, part, measureResult);
                double angleWeb = 90 - angleFlange;
                //AddSetVar(scriptProcess, 54, (float)part.TagPose.Position.X - (tagLen / 2), "喷码X");
                AddSetVar(scriptProcess, 54, (float)part.TagPose.Position.X, "喷码X");

                float saftyMargin = NestWorkflow.Config.InkjetPrinterSafetyMargin;
                float saftyMarginY = (float)(saftyMargin * Math.Cos(angleWeb * Math.PI / 180));
                float y = (float)part.TagPose.Position.Y;
                log.Debug($"面板水平夹角={angleFlange:F2}°，腹板水平夹角={angleWeb:F2}");
                log.Debug($"安全边距={saftyMargin:F2}，安全边距Y轴投影={saftyMarginY:F2}, 喷码Y坐标为{y:F2}");
                if (y < saftyMarginY)
                {
                    log.Warn($"喷码Y坐标为{y:F2},小于安全边距Y轴投影，强制y={saftyMarginY:F2}");
                    y = saftyMarginY;
                }
                AddSetVar(scriptProcess, 55, -y, "喷码Y(取负值）");
                AddSetVar(scriptProcess, 56, (float)part.TagPose.Position.Z, "喷码Z");
                AddSetVar(scriptProcess, 65, (float)part.Length, "零件长度");
                AddSetVar(scriptProcess, 66, (float)part.Length <= 500 ? 1 : 2, "喷码模板");

            });

            if (!aRet.IsCompleted)
            {
                this.LogError($"零件[{partIndex + 1}]喷码失败，返回结果：{aRet}。对喷码机进行复位，等待下次喷码。");
                // 这里不用await,节省时间让喷码机复位在后台慢慢进行
                _ = printer.ResetAsync();
                return aRet;
            }

            // 当最后一个零件喷码完成后停止喷码
            //if (IsLastPart)
            //{
            //    this.LogInfo($"零件[{partIndex + 1}]为最后一个零件，整根型材喷码完成，停止喷码。");
            //    res = printer.StopPrint();
            //}

            return ActivityResult.Completed;
        }

        public async Task<ActivityResult> RobotGoHomeAll()
        {
            //回Home的时候再发停止
            var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
            printer.StopPrint();

            return await CallPostScript("喷码回Home", "RP_GO_HOME", "A_HOME_ALL");
        }

        public async Task<ActivityResult> RobotGoHome()
        {
            //回Home的时候再发停止
            var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
            printer.StopPrint();

            return await CallPostScript("喷码本体回Home", "RP_ROBOT_GO_HOME", "A_HOME");
        }


        /// <summary>
        /// 从工件坐标到打印坐标
        /// </summary>
        /// <param name="pose"></param>
        /// <param name="selfModify"></param>
        /// <returns></returns>
        public virtual RDP.Pose WorkpieceToPrint(RDP.Pose pose, bool selfModify = false)
        {
            RDP.Pose newPose = selfModify ? pose : pose.Clone();

            log.Debug($"x={newPose.Position.X:F2} -> {Nest.Profile.UsedLength - newPose.Position.X:F2}");
            newPose.Position.X = Nest.Profile.UsedLength - newPose.Position.X;
            newPose.Position.Y = -newPose.Position.Y - Nest.Profile.ParamB / 2;
            return newPose;
        }

        /// <summary>
        /// 打印逆直线
        /// </summary>
        /// <param name="partIndex"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> PrintBendingLine(int partIndex = -1)
        {
            return await PrintLine(PrintLineType.逆直线, partIndex);
        }

        /// <summary>
        /// 打印装配线
        /// </summary>
        /// <param name="partIndex"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> PrintAssemblyLine(int partIndex = -1)
        {
            return await PrintLine(PrintLineType.装配线, partIndex);
        }

        /// <summary>
        /// 先左装配线，再逆直线，最后右装配线
        /// </summary>
        /// <param name="partIndex"></param>
        /// <param name="macroIndex"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> PrintLine(int partIndex = -1, int macroIndex = -1)
        {
            if (null == Nest)
            {
                this.LogError("没加载喷码Nest");
                this.LogInfo($"完成零件[{partIndex + 1}]喷码。)。");
                return ActivityResult.Failed;
            }
            var nest = Nest;
            if (-1 == partIndex)
            {
                partIndex = CurPartIndex;
            }
          
            if (partIndex >= nest.Parts.Count)
            {
                this.LogError($"零件索引[{partIndex}]超出范围");
                this.LogInfo($"完成零件[{partIndex + 1}]_画线。PrintLine。");
                return ActivityResult.Failed;
            }
            CurPartIndex = partIndex;
            var part = nest.Parts[partIndex];
            if (-1 == macroIndex)
            {
                macroIndex = CurMacroIndex;
            }
            if (macroIndex >= CurPartMacroCount)
            {
                this.LogError($"画线宏索引[{macroIndex}]超出范围");
                this.LogInfo($"完成零件[{partIndex + 1}]宏[{macroIndex + 1}]_画线。PrintLine。");
                return ActivityResult.Failed;
            }
            CurMacroIndex = macroIndex;

            //int macroCount = (short)part.MarkingMacros.Where(macro => macro.SerialNumber == "MARKING_DATA" || macro.SerialNumber == "BENDING_TABLE").Count();
            int bendingCount = part.BendingTableGroup?.ContourCurves.Count ?? 0;
            int markingCount = part.GeneraMarkingDataGroup?.ContourCurves.Count ?? 0;
            int macroCount = bendingCount + markingCount;
            log.Info($"零件[{partIndex + 1}]画线宏[{macroIndex+1}], 装配线宏数量{markingCount},逆直线数量{bendingCount}, 画线总宏数量:{macroCount}");

            //if (-1 == macroIndex)
            //{
            //    log.Info($"没有指定宏索引，全部打印");
            //    return await PrintLine(PrintLineType.逆直线, partIndex, -1);
            //    //return ActivityResult.Completed;
            //}

            var aret = ActivityResult.Failed;

            (PrintLineType lineType, int subIndex) = GetPrintLine(part, macroIndex);
            if (-1 == macroIndex || lineType == PrintLineType.Unknown)
            {
                log.Error($"无法判断零件[{partIndex + 1}]画线宏[{macroIndex + 1}]类型。");
                return ActivityResult.Failed;
            }

            log.Info($"测量零件[{partIndex + 1}/{PartCount}]画线宏[{macroIndex + 1}/{CurPartMacroCount}]， 类型为{lineType}");
            aret = await LaserMeasurement(macroIndex);
            if(!aret.IsCompleted)
            {
                log.Error($"测量零件[{partIndex + 1}/{PartCount}]画线宏[{macroIndex + 1}/{CurPartMacroCount}]， 类型为{lineType}, 失败！");
                return aret;
            }

            log.Info($"绘制零件[{partIndex + 1}/{PartCount}]画线宏[{macroIndex + 1}/{CurPartMacroCount}]， 类型为{lineType}");
            if (lineType == PrintLineType.逆直线)
            {
                aret =  await PrintLine(PrintLineType.逆直线, partIndex, subIndex);
            }
            else if (lineType == PrintLineType.装配线)
            {
                aret = await PrintLine(PrintLineType.装配线, partIndex, subIndex);
            }

            if (aret.IsCompleted)
                log.Info($"完成绘制零件[{partIndex + 1}/{PartCount}]画线宏[{macroIndex + 1}/{CurPartMacroCount}]， 类型为{lineType}");
            else
                log.Info($"绘制零件[{partIndex + 1}/{PartCount}]画线宏[{macroIndex + 1}/{CurPartMacroCount}] 失败！ 类型为{lineType}");

            return aret;
        }

        /// <summary>
        /// 打印逆直线或者装配线
        /// </summary>
        /// <param name="partIndex"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> PrintLine(PrintLineType lineType, int partIndex = -1, int macroIndex = -1)
        {
            if (null == Nest)
            {
                this.LogError("没加载喷码Nest");
                this.LogInfo($"完成零件[{partIndex + 1}]喷码。PrintLine({lineType})。");
                return ActivityResult.Failed;
            }
            var nest = Nest;

            DumpHelper.DumpMsg(nest, $"PrintLine_{lineType}_Nest.json");

            if (-1 == partIndex)
            {
                partIndex = CurPartIndex;
            }

            if (partIndex >= nest.Parts.Count)
            {
                this.LogError($"零件索引[{partIndex}]超出范围");
                this.LogInfo($"完成零件[{partIndex + 1}]_{lineType}_画线。PrintLine。");
                return ActivityResult.Failed;
            }
            CurPartIndex = partIndex;
            var part = nest.Parts[partIndex];

            this.LogDebug($"当前零件索引={partIndex + 1}, serial_number={part.SerialNumber}。distance_in_profile={part.DistanceInProfile:F2}");

            if (((lineType == PrintLineType.逆直线) && (part.BendingTableGroup == null || part.BendingTableGroup.ContourCurves.Count < 1))
                || (lineType == PrintLineType.装配线 && (part.GeneraMarkingDataGroup == null || part.GeneraMarkingDataGroup.ContourCurves.Count < 1)))
            {
                this.LogWarn($"零件[{partIndex + 1}]没有{lineType}数据，跳过喷{lineType}");
                return ActivityResult.Completed;
            }


            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            this.LogDebug($"开始读取R[369]");
            float measureResult = printRobot.RpRobotInterface.ReadFloat($"R[369]");
            this.LogDebug($"读取R[369]型材端面测量差={measureResult:F2}");


            var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();

            // 生成逆直线后处理
            //var procList = GenBendingScript(part, measureResult);
            var procList = GenLineScript(lineType, part, measureResult);
            log.Info($"零件[{partIndex + 1}]{lineType}数量:{procList.Count}");
            if (-1 != macroIndex)    // 指定宏索引
            {
                log.Info($"指定宏索引{macroIndex + 1}");
            }
            for (int i = 0;i < procList.Count; i ++)
            {
                if(-1 != macroIndex)    // 指定宏索引
                {
                    if(i != macroIndex)
                    {
                        //log.Info($"跳过零件[{partIndex + 1}]{lineType}宏索引[{i}]");
                        continue;
                    }
                }
                log.Info($"开始绘制零件[{partIndex + 1}]{lineType}[{i + 1}/{procList.Count}]");
                //// 1.喷码软件停止
                //var printRet = printer.StopPrint();
                //if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
                //{
                //    log.Warn($"喷码软件停止失败，返回值={printRet}");
                //}
                // 2.切换连续打印模式
                //var printRet = printer.PrintMethodContinuous();
                var printRet = await printer.PrintMethodContinuousAsync();
                if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
                {
                    log.Error($"切换连续打印模式失败，返回值={printRet}");
                    return ActivityResult.Failed;
                }
                // 3.喷码软件启动
                printRet = printer.StartPrint();
                if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
                {
                    log.Error($"喷码软件启动失败，返回值={printRet}");
                    return ActivityResult.Failed;
                }
                //// 4.发送逆直线模板
                //string sprayStr = $"@PrintData|3.zhl@$$$$";
                //this.LogInfo($"发送零件[{partIndex + 1}]喷逆直线模板命令:{sprayStr}");
                //printRet = printer.SendCmd(sprayStr);
                //if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
                //{
                //    log.Error($"发送逆直线模板失败，返回值={printRet}");
                //    return ActivityResult.Failed;
                //}

                var aret = await WritePrinterCurveContent();
                if(!aret.IsCompleted)
                {
                    return ActivityResult.Failed;
                }

                var scriptProcess = procList[i];
                var src = printRobot.GenerateRobotProgram(scriptProcess);
                this.LogInfo($"生成{lineType}后处理{src.Name},开始上传...");
                DumpHelper.DumpMsg(src.Content, $"{src.Name}.LS", true);
                var bret = printRobot.UploadScript(src);
                if (!bret)
                {
                    this.LogError($"{lineType}后处理{src.Name}上传失败！停止执行。");
                    //ret.Ret = ErrorCode.Error;
                }
                else
                {
                    this.LogInfo($"{lineType}后处理{src.Name},上传成功。");
                }

                string processName = lineType == PrintLineType.逆直线 ? "RP_PRINT_BENDING" : "RP_PRINT_ASSEMBLY";
                string postScriptName = lineType == PrintLineType.逆直线 ? "A_LINKING" : "A_ASSEMBLY";

                var startExtAxis = scriptProcess.FindFirst<RDP.ProcArmExecutePlan>().ArmExecutionData.First().TargetPoint.First().ExternalAxis.First();
                var aRet = await CallPostScript($"{lineType}绘制", processName, postScriptName: postScriptName,
                    (Robim.Data.Process.Process scriptProcess) =>
                    {
                        AddSetVar(scriptProcess, 70, GetLineOrder(), "画线总数");
                        AddSetVar(scriptProcess, 71, GetLineOrder(CurPartIndex, CurMacroIndex), "画线当前数");
                        AddSetVar(scriptProcess, 72, (float)startExtAxis, "{lineType}起点外部轴值");

                    });
                if (aRet.IsCompleted)
                {
                    log.Info($"完成绘制零件[{partIndex + 1}]{lineType}[{i + 1}/{procList.Count}]");
                }
                else
                {
                    log.Error($"绘制零件[{partIndex + 1}]{lineType}[{i + 1}/{procList.Count}] 失败！{aRet.Message}");
                    return aRet;
                }
            }    

            return ActivityResult.Completed;
        }


        /// <summary>
        /// 计算喷码坐标原点
        /// </summary>
        /// <param name="part"></param>
        /// <returns></returns>
        protected virtual Robim.Data.Geometry.Point GetTagPoint(Part part)
        {
            float tagLen = GetTagLength(part);
            var point = part.TagPose.Position.Clone();
            point.X -= tagLen / 2;  // 从中心点移动到端点
            return point;
        }
        protected float GetExtAxisValue(Part part , float measureResult)
        {
            float originPos = NestWorkflow.Config.InkjetPrinterExtAxisOrigin;
            //this.LogInfo($"喷码机器人外部轴原点为: {originPos:F2}");
            var tagPoint = GetTagPoint(part);
            //log.Info($"喷码坐标为:{tagPoint.ToStr()}，喷码长度={GetTagLength(part):F2}");
            float extAxisValue = (float)(originPos + tagPoint.X - measureResult);
            return extAxisValue;
        }

        /// <summary>
        /// 因为喷码和喷逆直线都要用到，就把这里单独摘出来了
        /// </summary>
        /// <param name="scriptProcess"></param>
        /// <param name="part"></param>
        /// <param name="measureResult"></param>
        protected double AddScriptParam(RDP.Process scriptProcess, Part part, float measureResult)
        {
            //R[53]:喷码位喷码轴值=460+喷码位置-R[101]
            //R[50]:型材面板投影
            //R[51]:型材腹板投影
            //R[52]:型材总投影
            //R[54]:喷码X
            //R[55]:喷码Y(取负值）
            //R[56]:喷码Z
            //R[57]:型材角度
            //float tagLen = 125;    // 喷码长度
            //float tagLen = part.Length <= 500 ? 200 : 320;
            float tagLen = GetTagLength(part);
            float originPos = NestWorkflow.Config.InkjetPrinterExtAxisOrigin;
            this.LogInfo($"喷码机器人外部轴原点为: {originPos:F2}");
            var tagPoint = GetTagPoint(part);
            log.Info($"喷码坐标为:{tagPoint.ToStr()}，喷码长度={GetTagLength(part):F2}");
            //float extAxisValue = (float)(originPos + tagPoint.X - measureResult);
            float extAxisValue = GetExtAxisValue(part, measureResult);
            this.LogInfo($"喷码位喷码轴值: {originPos:F2}+{tagPoint.X:F2}-{measureResult:F2}={extAxisValue:F2}");
            //AddSetVar(scriptProcess, 53, (float)extAxisValue - (tagLen / 2), "喷码位喷码轴值={originPos:F2}+喷码位置-R[101]");
            AddSetVar(scriptProcess, 53, (float)extAxisValue, $"喷码位喷码轴值={originPos:F2}+喷码位置-R[101]");
            AddSetVar(scriptProcess, 50, (float)Nest.Profile.FlangeProjectionWidth, "型材面板投影");
            AddSetVar(scriptProcess, 51, (float)Nest.Profile.WebProjectionWidth, "型材腹板投影");
            AddSetVar(scriptProcess, 52, (float)(Nest.Profile.FlangeProjectionWidth + Nest.Profile.WebProjectionWidth), "型材总投影");
            //AddSetVar(scriptProcess, 65, (float)part.Length, "零件长度");
            //AddSetVar(scriptProcess, 66, (float)part.Length <= 500 ? 1 : 2, "喷码模板");

            // 角度为面板和水平面的夹角
            //
            //                  \  面板
            //                   \
            //  ------------------
            //      水平面
            float webLen = Nest.Profile.ParamB;
            float webThick = Nest.Profile.ParamD;
            float flangeLen = Nest.Profile.ParamA;
            double adjacentLeg = flangeLen;
            double oppositeLeg = Math.Sqrt(webLen * webLen + webThick * webThick);
            double angleFlange = Math.Atan(oppositeLeg / adjacentLeg) / Math.PI * 180;
            AddSetVar(scriptProcess, 57, (float)angleFlange, "型材角度(Degree)");

            return angleFlange;
        }

        /// <summary>
        /// 生成逆直线后处理
        /// </summary>
        /// <param name="part"></param>
        /// <returns></returns>
        public virtual List<RDP.Process> GenBendingScript(Part part, float measureResult)
        {
            // 生成逆直线后处理的需求聊天记录
            // https://applink.feishu.cn/client/message/link/open?token=AmbhLq28iAACZ%2F42FisFgAM%3D

            //part.BendingTableGroup.BendingTable

            List<RDP.Process> procList = new List<RDP.Process>();

            foreach (var curve in part.BendingTableGroup.ContourCurves)
            {
                if (curve.PolyLineCurve is null)
                    continue;

                var process = curve.PolyLineCurve.ToProcess();

                process.ForEach((Robim.Data.Process.ProcArmExecutePlan armExecutePlan) =>
                {
                    foreach (var armExecutionData in armExecutePlan.ArmExecutionData)
                    {
                        for(int i = 0;i < armExecutionData.TargetPoint.Count; i ++)
                        {
                            var point = armExecutionData.TargetPoint[i];
                            //point.Pose.Orientation = 
                            WorkpieceToPrint(point.Pose, true);
                            //point.Pose.ToMatrix4x4 = measureResult
                            point.Pose.Position.Y /= 2; // 先把尺寸减半为了测试

                            // 定制生成的后处理
                            point.ArmOffset = ArmOffset.Create(ArmOffsetRefType.Tool, ArmOffsetScopeType.SinglePoint, 58);
                        }
                        var t = armExecutionData.TargetPoint.Clone().Reverse();
                        armExecutionData.TargetPoint.Clear();
                        armExecutionData.TargetPoint.AddRange(t);

                    }
                    return true;
                });

                foreach(var bendingTable in part.BendingTableGroup.BendingTable)
                {
                    Robim.Data.Process.ArmExecutionData armExecutionData = new Robim.Data.Process.ArmExecutionData();
                    armExecutionData.Type = RDP.ArmExecutionData.Types.Type.Line;

                    for (int i = 0; i <  bendingTable.Points.Count; i ++)
                    {
                        var point = bendingTable.Points[i];
                        var targPoint = new RDP.TargetPoint
                        {
                            Pose = Pose.Create(point.U, point.V, 0)
                        };
                        armExecutionData.TargetPoint.Add(targPoint);
                    }
                }


                // 生成靠近的移动指令（第一个点靠近)
                var procApproach = process.Clone();
                (ProcArmExecutePlan approachExe, var approachSeq, var approachIndex) = procApproach.Find<ProcArmExecutePlan>();
                var firstPoint = approachExe?.ArmExecutionData[0].TargetPoint[0];
                approachExe?.ArmExecutionData[0].TargetPoint.Clear();
                approachExe?.ArmExecutionData[0].TargetPoint.Add(firstPoint);


                Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
                scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
                scriptProcess.ProcessSequence.Name = $"RP_BENDING_CURVE";

                // 写型材和零件信息
                AddScriptParam(scriptProcess, part, measureResult);


                scriptProcess.AddProc(RDP.ProcDeclareArmOffset.Create(ArmOffsetRefType.User, 58));
                scriptProcess.AddProc(procApproach);
                scriptProcess.AddCustomCommand("CALL A_INKJET_START");
                scriptProcess.AddProc(process);
                scriptProcess.AddCustomCommand("CALL A_INKJET_STOP");

                procList.Add(scriptProcess);
            }

            return procList;
        }

        public virtual List<RDP.Process> GenLineScript(PrintLineType lineType, Part part, float measureResult)
        {
            return GenBendingScript(part, measureResult);

            //if (lineType == PrintLineType.逆直线)
            //    return GenBendingScript(part, measureResult);
            //else
            //    return GenAssemblyLineScript(part, measureResult);
        }



        #region 点激光测量

        protected float ReadRobotFloat(string addr, string name = "")
        {
            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            if (printRobot == null)
            {
                //log.Error($"读取喷码机器人参数失败，喷码机器人未连接！");
                throw new Exception("读取喷码机器人参数失败，喷码机器人未连接！");
            }
            float v = printRobot.RpRobotInterface.ReadFloat(addr);
            log.Debug($"读取喷码机器人{addr},{name}={v:F2}");
            return v;
        }

        #region 旧版读取测量参数
#if false
        public virtual void ReadMeasuementParam_old()
        {

            //float minInterval = 10f;        // 点激光打点最小间隔
            //float preferInterval = 100f;    // 点激光打点推荐间隔
            //float maxInterval = 300f;       // 点激光打点最大间隔
            //                                // 
            //float minGroupInterval = 10f;       // 每组点激光的最小间隔
            //float preferGroupInterval = 100f;   // 每组点激光的推荐间隔
            //float maxGroupInterval = 300f;      // 每组点激光的最大间隔
            //float minAxisX = -1000.0f;      // 左右端极限外部轴
            //float maxAxisX = 20000;
            //float columnRangeExpansionFactor = 1.0f;    // 立柱碰撞区间膨胀系数

            minInterval = ReadRobotFloat("R[364]", "点激光打点最小间隔");
            maxInterval = ReadRobotFloat("R[365]", "点激光打点最大间隔");
            preferInterval = (maxInterval + minInterval) / 2;
            log.Debug($"点激光打点推荐间隔={preferInterval:F2}");
            columnRangeExpansionFactor = ReadRobotFloat("R[366]", "立柱碰撞区间膨胀系数");
            minAxisX = ReadRobotFloat("R[367]", "左端极限外部轴");
            maxAxisX = ReadRobotFloat("R[368]", "右端极限外部轴");
            zeroOffsetX = ReadRobotFloat("R[369]", "端面寻找值");

            _supportColumnXRange.Clear();
            for (int i = 0; i < 26; i++)
            {
                float min = ReadRobotFloat($"R[{310 + i * 2}]", $"第{i + 1}段立柱左侧");
                float max = ReadRobotFloat($"R[{310 + i * 2 + 1}]", $"第{i + 1}段立柱右侧");
                if(max>min)
                    _supportColumnXRange.Add(new Data.Common.Range(min, max));
                else
                {
                    log.Warn($"左边值{min:F2}大于右边{max:F2}了，这条数据无效了");
                }
            }

        }

        public AdjustProcessParam ReadAdjustProcessParam()
        {
            string testFileName = @"D:/喷码机器人测量参数_TEST.json";
            if (System.IO.File.Exists(testFileName))
            {
                return Robim.Data.Utility.FromJsonFile<AdjustProcessParam>(testFileName);
            }
            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            if (printRobot == null)
            {
                log.Error($"读取喷码机器人参数失败，喷码机器人未连接！");
                return null;
            }
            var param = new AdjustProcessParam();
            //printRobot.RpRobotInterface.WriteVar("R[229]", "6", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            // 采集个数
            int meausePointCount = printRobot.RpRobotInterface.ReadVarInt("R[229]");
            log.Debug($"读取喷码机器人R[229]测量点个数:{meausePointCount}");
            param.WorkpieceOriginPose = printRobot.RpRobotInterface.ReadVarPose($"PR[228]");
            log.Debug($"读取喷码机器人PR[228]平面baseRef:{param.WorkpieceOriginPose.ToStr()}");
            param.RefSystem = printRobot.RpRobotInterface.ReadVarPose($"PR[227]");
            log.Debug($"读取喷码机器人PR[227]工具头TCP:{param.RefSystem.ToStr()}");

            param.ZeroOffsetX = -printRobot.RpRobotInterface.ReadVarFloat($"R[220]");
            log.Debug($"读取喷码机器人R[220]端面offsetX:{-param.ZeroOffsetX:F2}, 取负号为:{param.ZeroOffsetX:F2}");
            param.ZeroOffsetY = printRobot.RpRobotInterface.ReadVarFloat($"R[100]");
            log.Debug($"读取喷码机器人R[100]端面offsetY:{param.ZeroOffsetY:F2}");


            int axisStartAddr = printRobot.RpRobotInterface.ReadVarInt($"R[195]");
            log.Debug($"读取喷码机器人R[195]外部轴打点位置:{axisStartAddr}");
            int planStartAddr = printRobot.RpRobotInterface.ReadVarInt($"R[196]");
            log.Debug($"读取喷码机器人R[196]平面储存起始地址:{planStartAddr}");

            //float[] axisValues = new float[meausePointCount];
            //RDP.Pose[] poses = new RDP.Pose[meausePointCount];
            RDP.Pose[] laserPlane = new RDP.Pose[meausePointCount / 3];

            for (int i = 0; i < meausePointCount; i++)
            {
                MeasurementWayPoint wp = new MeasurementWayPoint();
                wp.IsMeasurementPoint = true;
                wp.FaceType = FaceType.Flange;  // 测的都是腹板
                wp.ExternalAixs = printRobot.RpRobotInterface.ReadVarFloat($"R[{axisStartAddr + i}]");
                wp.Pose = printRobot.RpRobotInterface.ReadVarPose($"PR[{planStartAddr + i}]");
                log.Debug($"读取喷码点激光测量数据[{i}]=PR[{planStartAddr + i}]={wp.Pose?.ToStr()}, exAxis=R[{axisStartAddr + i}]={wp.ExternalAixs:F2}");
                param.MeasurementPoints.Add(wp);

                if (i > 0 && i % 3 == 0)
                {
                    int planeIndex = i / 3;

                    //laserPlane[planeIndex] = 
                }
            }

            DumpHelper.DumpMsg(param, "喷码机器人测量参数.json", true);

            return param;
        }
#endif
#endregion 旧版读取测量参数

        public virtual void ReadMeasuementParam()
        {
            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            if (printRobot == null)
            {
                //log.Error($"读取喷码机器人参数失败，喷码机器人未连接！");
                throw new Exception("读取喷码机器人参数失败，喷码机器人未连接！");
            }

            string measureParamFileName = LaserMeasuementParam.GetConfigFilePath();
            if(_laserMeasurementParam.Load(measureParamFileName))
            {
                log.Debug($"点激光测量参数读取成功:{measureParamFileName}");
            }
            else
            {
                log.Warn($"点激光测量参数读取失败:{measureParamFileName}，从喷码机器人重新获取！");

                _laserMeasurementParam.ToolTcp = printRobot.RpRobotInterface.ReadVarPose($"PR[227]");
                log.Debug($"读取喷码机器人PR[227]工具头TCP:{_laserMeasurementParam.ToolTcp.ToStr()}");

                _laserMeasurementParam.PreferInterval = ReadRobotFloat("R[377]", "点激光打点推荐间隔");
                _laserMeasurementParam.MinInterval = ReadRobotFloat("R[364]", "点激光打点最小间隔");
                _laserMeasurementParam.MaxInterval = ReadRobotFloat("R[365]", "点激光打点最大间隔");
                _laserMeasurementParam.ColumnRangeExpansion = ReadRobotFloat("R[366]", "立柱碰撞区间膨胀值");
                _laserMeasurementParam.MinAxisX = ReadRobotFloat("R[367]", "左端极限外部轴");
                _laserMeasurementParam.MaxAxisX = ReadRobotFloat("R[368]", "右端极限外部轴");
                _laserMeasurementParam.PreferGroupInterval = ReadRobotFloat("R[376]", "测量平面推荐间距");
                _laserMeasurementParam.MinGroupInterval = ReadRobotFloat("R[371]", "测量平面最小间距");
                _laserMeasurementParam.MaxGroupInterval = ReadRobotFloat("R[372]", "测量平面最大间距");

                _laserMeasurementParam.SupportColumnXRange.Clear();
                for (int i = 0; i < 26; i++)
                {
                    float min = ReadRobotFloat($"R[{310 + i * 2}]", $"第{i + 1}段立柱左侧");
                    float max = ReadRobotFloat($"R[{310 + i * 2 + 1}]", $"第{i + 1}段立柱右侧");
                    if (max > min)
                        _laserMeasurementParam.SupportColumnXRange.Add(new Data.Common.Range(min, max));
                    else
                    {
                        log.Warn($"左边值{min:F2}大于右边{max:F2}了，这条数据无效了");
                    }
                }

                if(_laserMeasurementParam.Save(measureParamFileName))
                {
                    log.Debug($"点激光测量参数保存成功:{measureParamFileName}");
                }
                else
                {
                    log.Error($"点激光测量参数保存失败:{measureParamFileName}");
                }
            }
            _laserMeasurementParam.ZeroOffsetX = ReadRobotFloat("R[369]", "端面寻找值");
        }

        /// <summary>
        /// 删除喷码机器人点激光测量参数文件
        /// </summary>
        /// <returns></returns>
        public bool RemoveLaserMeasurementParam()
        {
            string measureParamFileName = LaserMeasuementParam.GetConfigFilePath();
            try
            {
                System.IO.File.Delete(measureParamFileName);
                log.Info($"删除喷码机器人点激光测量参数文件：{measureParamFileName}成功。");
            }
            catch(Exception ex)
            {
                log.Error($"删除喷码机器人点激光测量参数文件：{measureParamFileName}失败！");
                return false;
            }
            return true;
        }

        /// <summary>
        /// 得到曲线列表的测量范围
        /// </summary>
        /// <param name="curveList"></param>
        /// <returns></returns>
        protected virtual Robim.Data.Common.Range GetRange(IList<Robim.Data.Geometry.Curve> curveList)
        {
            Robim.Data.Common.Range range = new Robim.Data.Common.Range()
            {
                Max = double.MinValue,
                Min = double.MaxValue
            };

            var techXToLaserPointExtAxis = (double x) =>
            {
                return Nest.Profile.RawLength - x;
            };

            foreach (var curve in curveList)
            {
                if (curve.PolyLineCurve is null)
                    continue;

                foreach (var point in curve.PolyLineCurve.Points)
                {
                    double extAxis = techXToLaserPointExtAxis(point.X);
                    if (extAxis < range.Min)
                        range.Min = extAxis;
                    if (extAxis > range.Max)
                        range.Max = extAxis;
                }
            }
            return range;
        }

        protected virtual Robim.Data.Common.Range GetRange(Robim.Data.Geometry.Curve curve)
        {
            return GetRange(new[] { curve });
        }


        public virtual Robim.Data.Common.Range GetTotalRange(Part part)
        {
            var range = new Robim.Data.Common.Range(
                part.DistanceInProfile,
                part.DistanceInProfile + part.Length);
            return range;
        }

        /// <summary>
        /// 根据画线坐标得到每个零件的测量范围
        /// 测量范围是点激光测量坐标
        /// </summary>
        /// <param name="part"></param>
        /// <returns></returns>
        public virtual Robim.Data.Common.Range GetTotalPrintRange(Part part)
        {
            List<Robim.Data.Geometry.Curve> curveList = new List<Data.Geometry.Curve>();
            if (part.BendingTableGroup != null && part.BendingTableGroup.ContourCurves.Count() > 0)
            {
                curveList.AddRange(part.BendingTableGroup.ContourCurves);
            }
            if (part.GeneraMarkingDataGroup != null && part.GeneraMarkingDataGroup.ContourCurves.Count() > 0)
            {
                curveList.AddRange(part.GeneraMarkingDataGroup.ContourCurves);
            }

            if(curveList.Count > 0 )
            {
                return GetRange(curveList);
            }

            // 如果没有绘制线，按零件范围测量
            var range = GetTotalRange(part);
            log.Warn($"没有逆直线，测量距离按零件范围[{range.Min:F2},{range.Max:F2}]");
            return range;
        }

        /// <summary>
        /// 根据逆直线，装配线返回多段范围
        /// 每段范围用于点激光测量，减少整体测量范围，用于优化测量速度
        /// </summary>
        /// <param name="part"></param>
        /// <param name="macroIndex">如果指定宏索引，则只返回对应宏的范围</param>
        /// <returns></returns>
        public virtual List<Robim.Data.Common.Range> GetRanges(Part part, int macroIndex = -1)
        {
            if (-1 != macroIndex)
            {
                return GetRange(part, macroIndex);
            }

            List<Robim.Data.Common.Range> rangeList = new List<Data.Common.Range>();

            // 如果存在装配线，分别生成每段范围
            if (part.GeneraMarkingDataGroup?.ContourCurves?.Any() == true)
            {
                var ranges = part.GeneraMarkingDataGroup.ContourCurves.Select(GetRange);
                rangeList.AddRange(ranges);
            }
            // 如果存在逆直线，分别生成每段范围
            if (part.BendingTableGroup?.ContourCurves?.Any() == true)
            {
                var ranges = part.BendingTableGroup.ContourCurves.Select(GetRange);
                rangeList.AddRange(ranges);
            }

            return Robim.Data.Common.CommonExtension.MergeOverlapping(rangeList);
        }

        /// <summary>
        /// 根据宏索引获取测量范围
        /// </summary>
        /// <param name="part"></param>
        /// <param name="macroIndex"></param>
        /// <returns></returns>
        public virtual List<Robim.Data.Common.Range> GetRange(Part part, int macroIndex)
        {
            (PrintLineType lineType, int subIndex) = GetPrintLine(part, macroIndex);

            List<Robim.Data.Common.Range> rangeList = new List<Data.Common.Range>();
            if(lineType == PrintLineType.装配线)
            {
                var curve = part.GeneraMarkingDataGroup?.ContourCurves?.ElementAtOrDefault(subIndex);
                if(curve != null)
                {
                    rangeList.Add(GetRange(curve));
                }
            }
            else if (lineType == PrintLineType.逆直线)
            {
                var curve = part.BendingTableGroup?.ContourCurves?.ElementAtOrDefault(subIndex);
                if (curve != null)
                {
                    rangeList.Add(GetRange(curve));
                }
            }
            return rangeList;
        }

        /// <summary>
        /// 点激光测量
        /// </summary>
        /// <returns></returns>
        public virtual async Task<ActivityResult> LaserMeasurement(int macroIdx = -1)
        {

            return await Task.FromResult(ActivityResult.Failed);
        }



        /// <summary>
        /// 返回每个立柱的x坐标范围
        /// </summary>
        /// <returns></returns>
        public List<Data.Common.Range> GetSupportColumnXRange()
        {
            return LaserParam.SupportColumnXRange;
            //return _supportColumnXRange;
            return new List<Data.Common.Range>
            {
                new(-301.302, -251.143),
                new(-118.026, 92.904),
                new(236.251, 442.675),
                new(1149.728, 1194.106),
                new(2044.054, 2094.054),
                new(3061.571, 3105.941),
                new(3614.282, 3824.564),
                new(3973.111, 4181.629),
                new(4918.581, 4960.382),
                new(5488.177, 5702.489),
                new(5841.545, 6052.471),
                new(6808.070, 6850.513),
                new(7362.713, 7576.861),
                new(7711.900, 7919.297),
                new(8248.234, 8297.422),
                new(9229.221, 9441.433),
                new(9577.761, 9782.260),
                new(10412.129, 10456.507),
                new(11102.810, 11311.194),
                new(11445.580, 11651.371),
                new(12210.848, 12250.402),
                new(12947.908, 13163.037),
                new(13307.719, 13518.945),
                new(14187.420, 14230.521),
                new(14835.410, 15049.553),
            };
        }

        public List<Data.Common.Range> GetTotalMeasueSpaceRange()
        {
            // 计算避开立柱后的可用空间 (Safe Spaces)
            var columnRangeList = GetSupportColumnXRange();

            // 每个立柱膨胀之后的之间才是可以测量的区域
            List<Robim.Data.Common.Range> totalSpaceRangeList = new List<Data.Common.Range>();
            double lastX = LaserParam.MinAxisX;
            for (int i = 0; i < columnRangeList.Count; i++)
            {
                var r = columnRangeList[i];
                // 计算膨胀量
                double offset = Math.Abs(LaserParam.ColumnRangeExpansion);
                double x1 = r.Min - offset;
                double x2 = r.Max + offset;
                totalSpaceRangeList.Add(new Data.Common.Range { Min = lastX, Max = x1 });
                lastX = x2;
            }
            totalSpaceRangeList.Add(new Data.Common.Range { Min = lastX, Max = LaserParam.MaxAxisX });

            return totalSpaceRangeList;
        }

        /// <summary>
        /// 根据工艺坐标获取外部轴值
        /// </summary>
        /// <param name="x"></param>
        /// <returns></returns>
        public virtual double GetPrintAxisValueFromTech(double x, double zeroOffsetX)
        {
            double extAxis = Nest.Profile.RawLength - x + zeroOffsetX;
            return extAxis;
        }

        /// <summary>
        /// 获取零件点激光测量范围
        /// </summary>
        /// <returns></returns>
        public virtual async Task<List<Robim.Data.Common.Range>> GetPartMeasurementRange(Part part, int macroIndex = -1)
        {
            List<Robim.Data.Common.Range> rangeList = new List<Data.Common.Range>();
#if false
            var measureRange = GetTotalPrintRange(part);
            var ranges = await GetPartMeasurementRange(measureRange);
            rangeList.AddRange(ranges);

#else
            var curveRanges = GetRanges(part, macroIndex);
            // 合并PreferGroupInterval重叠范围后，再根据推荐间距进行分组
            curveRanges = Robim.Data.Common.CommonExtension.MergeOverlapping(curveRanges, LaserParam.PreferGroupInterval);
            foreach (var curveRange in curveRanges)
            {
                var ranges = await GetPartMeasurementRange(curveRange);
                rangeList.AddRange(ranges);
            }
#endif
            return rangeList;
        }

        /// <summary>
        /// 获取特点区间的点激光测量范围
        /// </summary>
        /// <returns></returns>
        public virtual async Task<List<Robim.Data.Common.Range>> GetPartMeasurementRange(Robim.Data.Common.Range range)
        {
            var rangeList = await GetPartMeasurementRange0(range);
            var rangeEx = range.Clone();
            if (rangeList.Count < 1)
            {
                rangeList = await GetPartMeasurementRange0(range, true);
                string result = rangeList.Count > 0 ? "成功" : "失败";
                log.Warn($"零件测量范围[{range.Min:F2},{range.Max:F2}]，无法生成有效的点激光测量范围！尝试反向查找{result}。");
            }
            if (rangeList.Count < 1)
            {
                rangeEx.Min -= LaserParam.PreferInterval;
                rangeList = await GetPartMeasurementRange0(rangeEx, false);
                string result = rangeList.Count > 0 ? "成功" : "失败";
                log.Warn($"零件测量范围[{range.Min:F2},{range.Max:F2}]，无法生成有效的点激光测量范围！尝试向前扩展PreferInterval={LaserParam.PreferInterval:F2}正向查找{result}。");
            }
            if (rangeList.Count < 1)
            {
                rangeEx.Max += LaserParam.PreferInterval;
                rangeList = await GetPartMeasurementRange0(rangeEx, true);
                string result = rangeList.Count > 0 ? "成功" : "失败";
                log.Warn($"零件测量范围[{range.Min:F2},{range.Max:F2}]，无法生成有效的点激光测量范围！尝试向后扩展PreferInterval={LaserParam.PreferInterval:F2}反向查找{result}。");
            }

            if (rangeList.Count < 1)
            {
                rangeEx = range.EnsureMinLength(LaserParam.MaxGroupInterval);
                log.Warn($"零件测量范围[{range.Min:F2},{range.Max:F2}]，正反向查找都无法生成有效的点激光测量范围！扩大范围到[{rangeEx.Min:F2},{rangeEx.Max:F2}]");
                rangeList = await GetPartMeasurementRange0(rangeEx);
                if (rangeList.Count < 1)
                    rangeList = await GetPartMeasurementRange0(rangeEx, true);
                string result = rangeList.Count > 0 ? "成功" : "失败";
                log.Warn($"零件测量范围[{range.Min:F2},{range.Max:F2}]，正反向查找都无法生成有效的点激光测量范围！扩大范围到[{rangeEx.Min:F2},{rangeEx.Max:F2}]查找{result}");
            }
            if (rangeList.Count < 1)
            {
                log.Error($"零件测量范围[{range.Min:F2},{range.Max:F2}]，正反向查找,扩大范围查找，都无法生成有效的点激光测量范围！");
            }
            return rangeList;
        }

        /// <summary>
        /// 获取特点区间的点激光测量范围
        /// </summary>
        /// <returns></returns>
        public virtual async Task<List<Robim.Data.Common.Range>> GetPartMeasurementRange0(Robim.Data.Common.Range range, bool reverse = false)
        {
            List<Robim.Data.Common.Range> rangeList = new List<Data.Common.Range>();

            // 将工件坐标转换为轴坐标
            //float partMinAsixX = (float) GetPrintAxisValueFromTech(measureRange.Min, LaserParam.ZeroOffsetX);
            //float partMaxAsixX = (float) GetPrintAxisValueFromTech(measureRange.Max, LaserParam.ZeroOffsetX);
            //float partMinAsixX = (float)(measureRange.Min - LaserParam.ZeroOffsetX);
            //float partMaxAsixX = (float)(measureRange.Max - LaserParam.ZeroOffsetX);
            //if (partMaxAsixX < partMinAsixX)
            //{
            //    float t = partMinAsixX;
            //    partMinAsixX = partMaxAsixX;
            //    partMaxAsixX = t;
            //}

            // 测量范围不能超过型材
            double profileStart = -LaserParam.ZeroOffsetX + LaserParam.ColumnRangeExpansion;

            // 减去测量偏差
            Robim.Data.Common.Range? mRange = range - LaserParam.ZeroOffsetX;
            mRange = mRange.Intersection(Math.Max(profileStart, LaserParam.MinAxisX), LaserParam.MaxAxisX);
            if( mRange == null)
            {
                log.Warn($"零件测量范围[{range.Min:F2},{range.Max:F2}]减去偏差X={LaserParam.ZeroOffsetX:F2}后，超出机器人测量范围[{LaserParam.MinAxisX:F2},{LaserParam.MaxAxisX:F2}]，无法测量！");
                return rangeList;
            }
            // 确保测量范围至少可以放下一个推荐间距
            mRange = mRange.EnsureMinLength(LaserParam.PreferInterval, new Data.Common.Range(LaserParam.MinAxisX, LaserParam.MaxAxisX));


            // 每个立柱膨胀之后的之间才是可以测量的区域
            List<Robim.Data.Common.Range> totalSpaceRangeList = GetTotalMeasueSpaceRange();

            // 我希望可以在partMinAsixX和partMaxAsixX之间形成多个组的Robim.Data.Common.Range
            // 每组Range的Min和Max相差preferInterval，范围可以在minInterval和maxInterval之间浮动调整
            // 每组Range之间的间距相差preferGroupInterval，范围可以在minGroupInterval和maxGroupInterval之间浮动调整
            // 每个Range的Min和Max的值都在spaceRangeList里的范围之内
            // 最终生成的Range组放在rangeList

            // 在每个有效工作区内生成测量组 (Measurement Ranges)
            double? mStart = null;   // 第一测量点
            double? mEnd = null;  // 第二测量点（一共开始结束两个测量点)
            Robim.Data.Common.Range? lastMeasureRange = null;

            // 在一个测量空间内生成测量组
            // 如果一个测量点都没有合适的，则返回失败
            bool GetMeasureGroup(Robim.Data.Common.Range r)
            {
                bool bFind = false;
                // 需要先查找第一个测量点
                if (null == mStart)
                {
                    // 如果之前有结束的测量组，那么根据结束点计算
                    if (null != mEnd)
                    {
                        double mMinStart = reverse? mEnd.Value - LaserParam.MaxGroupInterval: mEnd.Value + LaserParam.MinGroupInterval;
                        double mMaxStart = reverse? mEnd.Value - LaserParam.MinGroupInterval : mEnd.Value + LaserParam.MaxGroupInterval;
                        double mPreferStart = reverse ? mEnd.Value - LaserParam.PreferGroupInterval : mEnd.Value + LaserParam.PreferGroupInterval;

                        // 如果组范围的最远点也小于本段开始点，那么就从本段开始点测量（作为第一个测量点）
                        if((!reverse) && mMaxStart < r.Min)
                        {
                            mStart = r.Min;
                            mEnd = null;    // 需要查找第二个测量点
                            bFind = true;
                        }
                        else if( reverse && mMinStart > r.Max)
                        {
                            mStart = r.Max;
                            mEnd = null;    // 需要查找第二个测量点
                            bFind = true;
                        }
                        // 如果在本区域找到可用测量点
                        else if (r.TryGetClosestInIntersection(mMinStart, mMaxStart, mPreferStart, out double mActrualStart))
                        {
                            mStart = mActrualStart;
                            mEnd = null;    // 需要查找第二个测量点
                            bFind = true;
                        }
                    }
                    // 如果是从头开始
                    else
                    {
                        // 查找在当前可用区间中距离测量开头（mRange.Min）最近的点
                        if (r.TryGetClosestInIntersection(mRange, mRange.Min, out var startResult))
                        {
                            mStart = startResult;
                            bFind = true;
                        }
                    }
                }

                // 需要查找第二个测量点
                if (null != mStart && null == mEnd)
                {
                    double mMinEnd = reverse ? mStart.Value - LaserParam.MaxInterval : mStart.Value + LaserParam.MinInterval;
                    double mMaxEnd = reverse ? mStart.Value - LaserParam.MinInterval : mStart.Value + LaserParam.MaxInterval;
                    double mPreferEnd = reverse ? mStart.Value - LaserParam.PreferInterval : mStart.Value + LaserParam.PreferInterval;

                    // 第二个测量点的最大要求小于本组范围的最小值，那么就放弃本段测量点
                    if (!reverse && mMaxEnd < r.Min)
                    {
                        mEnd = mStart;
                        mStart = null;
                        bFind = true;
                    }
                    else if( reverse && mMinEnd > r.Max)
                    {
                        mEnd = mStart;
                        mStart = null;
                        bFind = true;
                    }
                    // 如果在本区域找到可用测量点
                    else if (r.TryGetClosestInIntersection(mMinEnd, mMaxEnd, mPreferEnd, out double mActrualEnd))
                    {
                        mEnd = mActrualEnd;
                        lastMeasureRange = reverse ? new Data.Common.Range(mEnd.Value, mStart.Value) : new Data.Common.Range(mStart.Value, mEnd.Value);
                        rangeList.Add(lastMeasureRange);
                        mStart = null;  // 需要查找第一个测量点
                        bFind = true;
                    }
                }

                return bFind;
            };


            Robim.Data.Common.Range maxRange = mRange.Clone();
            maxRange.Min -= LaserParam.MaxInterval;
            maxRange.Max += LaserParam.MaxInterval;


            void CalculateRange(int spaceRnageIndex)
            {
                var spaceRange = totalSpaceRangeList[spaceRnageIndex];
                Robim.Data.Common.Range r = spaceRange.Clone();

                if (r.Max < maxRange.Min) // 不在测量范围内
                    return;
                if (r.Min > maxRange.Max)
                    return;

                if (r.Min < maxRange.Min)
                    r.Min = maxRange.Min;
                if (r.Max > maxRange.Max)
                    r.Max = maxRange.Max;

                while (GetMeasureGroup(r))
                {

                }
            }

            if (!reverse)
            {
                for (int i = 0; i < totalSpaceRangeList.Count; i++)
                {
                    CalculateRange(i);
                }
            }
            else
            {
                for (int i = totalSpaceRangeList.Count - 1; i >= 0; i--)
                {
                    CalculateRange(i);
                }
            }

            // 最终排序，保证输出的测量路径是单向的
            rangeList = rangeList.OrderBy(r => r.Min).ToList();

            return await Task.FromResult(rangeList);
        }


        #endregion 点激光测量



        /// <summary>
        /// 对整个型材进行画线
        /// </summary>
        /// <param name="startPartIndex"></param>
        /// <param name="startMacroIndex"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> NestPrintLine(int startPartIndex = -1, int startMacroIndex = -1)
        {
            ActivityResult ar = ActivityResult.Completed;

            if (startPartIndex < 0)
                startPartIndex = Nest.Parts.Count - 1;

            var part = Nest?.GetPart(startPartIndex);
            if(part == null)
            {
                log.Error($"没有找到索引[{startPartIndex}]对应的零件了！");
                return ActivityResult.Failed;
            }
            int macroCount = GetLineCount(part);
            if (-1 == startMacroIndex)
                startMacroIndex = macroCount - 1;
            log.Info($"从零件[{startPartIndex + 1}/{Nest.Parts.Count}]宏[{startMacroIndex + 1}/{macroCount}]开始进行所有画线。（倒序）");

            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

            for (int i = startPartIndex; i >= 0; i --)
            {
                part = Nest?.GetPart(i);
                if (part == null)
                {
                    log.Error($"没有找到索引[{i}]对应的零件了！");
                    ar = ActivityResult.Failed;
                    continue;
                }

                macroCount = GetLineCount(part);
                if (-1 == startMacroIndex)
                    startMacroIndex = macroCount - 1;
                for (int j = startMacroIndex; j >= 0; j--)
                {
                    bool ret = await plc.WriteValueAsync<Int16>(Robim.Device.PLC.ProfilePLC.WGQ_NodeID_画线宏索引, (Int16)(j+1), true);
                    ret = await plc.WriteValueAsync<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_喷码工位零件索引, (Int16)(i+1), true);
                    if (!ret)
                    {
                        log.Error($"写入PLC画线状态失败：喷码工位零件索引[{i + 1}]，画线宏索引[{j + 1}]，停止后续操作！");
                        return ActivityResult.Failed;
                    }
                    log.Info($"写入PLC画线状态，喷码工位零件索引[{i + 1}]，画线宏索引[{j + 1}]。");


                    ar = await PrintLine(i, j);
                    if (!ar.IsCompleted)
                    {
                        log.Error($"零件[{i}]宏[{j}]画线失败，停止后续操作！");
                        return ar;
                    }
                }
                startMacroIndex = -1;
            }

            log.Info($"从零件[{startPartIndex + 1}/{Nest.Parts.Count}]宏[{startMacroIndex + 1}/{macroCount}]开始所有画线完成。（倒序）");

            return ar;
        }

        /// <summary>
        /// 对整个型材进行喷码
        /// </summary>
        /// <param name="startPartIndex"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> NestPrintQRCode(int startPartIndex = -1)
        {
            ActivityResult ar = ActivityResult.Completed;

            if (startPartIndex < 0)
                startPartIndex = 0;

            var part = Nest?.GetPart(startPartIndex);
            if (part == null)
            {
                log.Error($"没有找到索引[{startPartIndex}]对应的零件了！");
                return ActivityResult.Failed;
            }
            log.Info($"从零件[{startPartIndex + 1}/{Nest?.Parts.Count}]开始进行所有喷码。（正序）");

            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();

            for (int i = startPartIndex; i < Nest!.Parts.Count; i++)
            {
                part = Nest?.GetPart(i);
                if (part == null)
                {
                    log.Error($"没有找到索引[{i}]对应的零件了！");
                    ar = ActivityResult.Failed;
                    continue;
                }

                bool ret = await plc.WriteValueAsync<Int16>(Robim.Device.PLC.ProfilePLC.NodeID_喷码工位零件索引, (Int16)(i + 1), true);
                if (!ret)
                {
                    log.Error($"写入PLC喷码工位零件索引[{i + 1}]失败，停止后续操作！");
                    return ActivityResult.Failed;
                }
                log.Info($"写入PLC喷码工位零件索引[{i + 1}]。");


                ar = await PrintQRCode(i);
                if (!ar.IsCompleted)
                {
                    log.Error($"零件[{i}]喷码失败，停止后续操作！");
                    return ar;
                }
            }

            log.Info($"从零件[{startPartIndex + 1}/{Nest.Parts.Count}]开始进行所有喷码完成。（正序）");

            return ar;
        }

    #endregion ExecuteMethod

}
}
