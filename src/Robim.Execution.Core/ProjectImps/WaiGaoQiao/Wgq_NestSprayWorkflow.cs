using NPOI.Util;
using Robim.Data;
using Robim.Data.Common;
using Robim.Data.Geometry;
using Robim.Data.Math.Old;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using RP.Log;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using static Robim.Device.PLC.ProfilePLC;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.WaiGaoQiao;

/// <summary>
/// 喷码Nest加工流程
/// </summary>
public class NestSprayWorkflow : Robim.Execution.ProfileCutting.ZhongYuan_b.NestSprayWorkflow
{
    #region Properties
    protected Robim.Device.PLC.PlcHostService InkjetControlService = new Robim.Device.PLC.PlcHostService();

    readonly string NodeID_分料上位机状态字节 = "\"PLC-PC\".\"分料上位机状态字节\"";
    readonly string NodeID_分料参数字节 = "\"PLC-PC\".\"分料参数字节\"";
    readonly string NodeID_分料控制字节 = "\"PLC-PC\".\"分料控制字节\"";
    readonly string NodeID_分料位置 = "\"PLC-PC\".\"分料位置\"";     // INT (整型)0:未设置,1:A线,2:B线
    readonly string NodeID_分料型材ID = "\"PLC-PC\".\"分料型材ID\"";

    public enum 分料控制字节_Value
    {
        无请求 = 0,
        请求执行 = 1,
    };
    public enum 分料参数字节_Value
    {
        设置分料 = 1,
    };
    public enum 分料位置_Value
    {
        未设置 = 0,
        A线 = 1,
        B线 = 2,
    };
    public enum 分料上位机状态字_Value
    {
        // 复用通用状态
        状态正常 = 通用状态字节_Value.状态正常,
        执行完成 = 通用状态字节_Value.执行完成,
        正在执行后处理 = 通用状态字节_Value.正在执行后处理,
        正在执行服务 = 通用状态字节_Value.正在执行服务,
        收到控制字节 = 通用状态字节_Value.收到控制字节,
        执行错误 = 通用状态字节_Value.执行错误,
        参数不支持 = 通用状态字节_Value.参数不支持,
        // 专用状态
        设置分料失败 = 200 + 分料参数字节_Value.设置分料,
    };

    protected Robim.Device.PLC.PlcHostService DeliverCuttingLineService = new Robim.Device.PLC.PlcHostService();

    #endregion  Properties


    #region Constructor
    /// <summary>
    /// NestWorkflow 构造函数
    /// </summary>
    public NestSprayWorkflow(NestWorkflow nw)
        : base(nw)
    {

    }

    public override bool Init()
    {
        // 喷码支持
        if (NestWorkflow.Config?.LineCapability?.Marking == true)
        {
            base.Init();
            Initialize();

            NestChanged += OnNestChanged;
            NestChanging += OnNestChanging;
        }
        return true;
    }

    public override void Initialize()
    {
        base.Initialize();

        DeviceManager = NestWorkflow.DeviceManager;
        Executor = NestWorkflow.Executor;
        CuttingProcessClient = NestWorkflow.CuttingProcessClient;

        // 初始化plc服务
        var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
        InkjetControlService.Init(NodeID_喷墨控制字节, NodeID_上位机喷墨状态字节, plc, OnInkjetControlCmd, OnBeforeInkjetControlAck);

        DeliverCuttingLineService.Init(NodeID_分料控制字节, NodeID_分料上位机状态字节, plc, OnDeliverCuttingLineCmd);
    }
    #endregion  Constructor

    #region EventHandler
    private void OnNestChanging(object? sender, EventArgs e)
    {
        if (NestWorkflow.Config.Parameters.GetParam<bool>("trigger_state_change_when_nest_changing", false) == true)
        {
            // 保护性进行喷码完成状态推送
            if (Nest != null)
            {
                NestWorkflow.State = ActivityState.AllCompleted;
                NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
            }
        }
    }

    private void OnNestChanged(object? sender, EventArgs e)
    {
        log.Info($"按每条曲线的最大 X 值对装配线从小到大排序");
        Nest?.ForEachPart((part, index) =>
        {
            var curves = part?.GeneraMarkingDataGroup?.ContourCurves;
            if (curves == null || curves.Count == 0)
            {
                return;
            }

            var ordered = curves
                .Where(c => c != null && c.PolyLineCurve != null && c.PolyLineCurve.Points != null && c.PolyLineCurve.Points.Count > 0)
                .OrderByDescending(c => c.PolyLineCurve.Points.Max(p => p.X))
                //.OrderBy(c => c.PolyLineCurve.Points.Max(p => p.X))
                .ToList();

            if (ordered.Count > 0)
            {
                curves.Clear();
                curves.AddRange(ordered);
            }
        });
    }

    //int unloadPartIdx = -1;
    byte _inkjetControlParam = 0;
    //string unloadNestId = "";
    protected async Task<int> OnBeforeInkjetControlAck(int cmd)
    {
        //unloadPartIdx = await UnloadService.ReadValueAsync<Int16>(ZYB_NodeID_出料工位零件索引);
        _inkjetControlParam = await InkjetControlService.ReadValueAsync<Byte>(NodeID_喷墨参数字节);
        //unloadNestId = await UnloadService.ReadValueAsync<string>(ZYB_NodeID_出料工位型材ID);
        //this.LogInfo($"读取到[出料工位零件索引]={unloadPartIdx},[出料参数字节]={unloadParam}, [出料工位型材ID]={unloadNestId}。");
        return 0;
    }

    /// <summary>
    /// 计算喷码坐标原点
    /// 外高桥需要从工艺坐标转成喷码坐标
    /// </summary>
    /// <param name="part"></param>
    /// <returns></returns>
    protected override Robim.Data.Geometry.Point GetTagPoint(Part part)
    {
        double webWidth = Nest.Profile.ParamB;   // 腹板宽度
        double flangeWidth = Nest.Profile.ParamA; // 面板宽度
        double hypotenuse = Math.Sqrt(webWidth * webWidth + flangeWidth * flangeWidth);
        double profileHeight = (webWidth * flangeWidth) / hypotenuse;

        // 工艺给的x坐标是中间， 喷码需要给到x为喷码的最前端x=x-tagLen/2
        float tagLen = GetTagLength(part);
        Robim.Data.Geometry.Point tagPoint = new Data.Geometry.Point(
            -(part.TagPose.Position.X - Nest.Profile.RawLength) - tagLen / 2,
            -(part.TagPose.Position.Y + Nest.Profile.ParamB),
            part.TagPose.Position.Z + profileHeight
            );

        return tagPoint;
    }

    /// <summary>
    /// 寻找端面
    /// </summary>
    /// <returns></returns>
    public override async Task<ActivityResult> FindProfilePosition()
    {
        log.Info($"[节拍优化] 寻找端面前先并行在后台把喷码模式切换到分页，为后续二维码提前准备。");
        var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
        _ = printer.PrintMethodPagingAsync();

        return await base.FindProfilePosition();
    }


    string PrintQRCodeScriptName(int partIndex)
    {
        return $"RP_PRINT_QRCODE{partIndex + 1}";
    }

    /// <summary>
    /// 上传喷码脚本
    /// </summary>
    /// <param name="partIndex"></param>
    /// <returns></returns>
    protected async Task<ActivityResult> UploadPrintQRCodeScript(int partIndex)
    {
        var part = Nest?.GetPart(partIndex);
        if (part == null)
        {
            log.Error($"UploadPrintQRCodeScript({partIndex}),索引超范围，零件数量为：{Nest?.Parts.Count}");
            return ActivityResult.Failed;
        }

        ActivityResult aRet = ActivityResult.Completed;
        var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");

        aRet = await UploadPostScript(printRobot, PrintQRCodeScriptName(partIndex), "A_INKJET_AUTO",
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
            double webWidth = Nest.Profile.ParamB;   // 腹板宽度
            double flangeWidth = Nest.Profile.ParamA; // 面板宽度
            double profileHeight = webWidth * Math.Sin(angleWeb / 180 * Math.PI);  // 型材高度
            log.Info($"腹板宽度{webWidth:F2},面板宽度{flangeWidth:F2},型材高度为:{profileHeight:F2},面板夹角{angleFlange:F2},腹板夹角{angleWeb:F2}");
            log.Info($"喷码工艺坐标:{part.TagPose.ToStr()}");
            Robim.Data.Geometry.Point tagPoint = GetTagPoint(part);
            log.Info($"喷码坐标:{tagPoint.ToStr()}");

            AddSetVar(scriptProcess, 54, (float)tagPoint.X, "喷码X");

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
            AddSetVar(scriptProcess, 55, (float)tagPoint.Y, "喷码Y");
            AddSetVar(scriptProcess, 56, (float)tagPoint.Z, "喷码Z");
            AddSetVar(scriptProcess, 65, (float)part.Length, "零件长度");
            AddSetVar(scriptProcess, 66, (float)(IsShortPart(part) ? 1 : 2), "喷码模板");

            AddSetVar(scriptProcess, 68, Nest.Parts.Count(), "喷码总数");
            AddSetVar(scriptProcess, 69, CurPartIndex + 1, "喷码当前数");

            float nextExtAxis = 0;
            // 下一个零件是倒叙
            var nextPart = Nest.GetPart(partIndex - 1);
            if (nextPart != null)
            {
                nextExtAxis = GetExtAxisValue(nextPart, measureResult);
            }
            AddSetVar(scriptProcess, 74, (float)nextExtAxis, "喷码的下一个外部轴值");
        });

        if (aRet.IsCompleted)
        {
            // 标记该零件喷码后处理已上传,其他零件移除该标记
            Nest?.ForEachPart((p, i) =>
            {
                if (i == partIndex)
                {
                    p.SetParam("Uploaded_RP_PRINT_QRCODE", true);
                }
                else
                {
                    p.RemoveParam("Uploaded_RP_PRINT_QRCODE");
                }
            });
        }

        return aRet;
    }

    /// <summary>
    /// 执行喷码脚本
    /// </summary>
    /// <param name="partIndex"></param>
    /// <returns></returns>
    protected async Task<ActivityResult> RunPrintQRCodeScript(int partIndex)
    {
        var part = Nest?.Parts.ElementAtOrDefault(partIndex);
        if (part == null)
        {
            log.Error($"RunPrintQRCodeScript({partIndex}),索引超范围，零件数量为：{Nest?.Parts.Count}");
            return ActivityResult.Failed;
        }

        ActivityResult aRet = ActivityResult.Completed;
        var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");


        if (part.GetParam<bool>("Uploaded_RP_PRINT_QRCODE") != true)
        {
            log.Warn($"零件[{partIndex + 1}]喷码后处理还未上传，先上传 ...");
            aRet = await UploadPrintQRCodeScript(partIndex);
            if (!aRet.IsCompleted)
            {
                log.Error($"零件[{partIndex + 1}]喷码后处理上传失败！");
                return aRet;
            }
        }

        if (partIndex > 0)
        {
            log.Info($"喷零件[{partIndex + 1}]的同时先把零件[{partIndex}]后处理上传 ...");
            _ = UploadPrintQRCodeScript(partIndex - 1);
        }

        log.Info($"执行零件[{partIndex + 1}]喷码后处理 ...");
        aRet = await RunPostScript(printRobot, PrintQRCodeScriptName(partIndex), true, $"零件[{partIndex + 1}]喷码");

        return aRet;
    }


    /// <summary>
    /// 进行二维码喷码
    /// </summary>
    /// <param name="partIndex">索引从0开始，-1表示使用NestWorkflow当前零件索引</param>
    /// <returns>返回执行结果</returns>
    public override async Task<ActivityResult> PrintQRCode(int partIndex = -1)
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

        // 零件开始报工
        SyncNestWF();
        NestWorkflow.PartWorkflow.State = ActivityState.InProgress;
        NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ActivityEvent.Started);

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
        //var printRet = printer.PrintMethodPaging();
        var printRet = await printer.PrintMethodPagingAsync();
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
        //int delaySeconds = 10;
        //if (delaySeconds > 0)
        //{
        //    log.Warn($"临时延时{delaySeconds}秒，用于喷码时序问题测试！");
        //    Task.Delay(1000 * delaySeconds).Wait();
        //    log.Info($"临时延时{delaySeconds}秒，完成。");
        //}
        // ------------- 临时延时 -------------

        var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");

#if false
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
            double webWidth = Nest.Profile.ParamB;   // 腹板宽度
            double flangeWidth = Nest.Profile.ParamA; // 面板宽度
            double profileHeight = webWidth * Math.Sin(angleWeb / 180 * Math.PI);  // 型材高度
            log.Info($"腹板宽度{webWidth:F2},面板宽度{flangeWidth:F2},型材高度为:{profileHeight:F2},面板夹角{angleFlange:F2},腹板夹角{angleWeb:F2}");
            log.Info($"喷码工艺坐标:{part.TagPose.ToStr()}");
            Robim.Data.Geometry.Point tagPoint = GetTagPoint(part);
            log.Info($"喷码坐标:{tagPoint.ToStr()}");

            AddSetVar(scriptProcess, 54, (float)tagPoint.X, "喷码X");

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
            AddSetVar(scriptProcess, 55, (float)tagPoint.Y, "喷码Y");
            AddSetVar(scriptProcess, 56, (float)tagPoint.Z, "喷码Z");
            AddSetVar(scriptProcess, 65, (float)part.Length, "零件长度");
            AddSetVar(scriptProcess, 66, (float)(IsShortPart(part) ? 1 : 2), "喷码模板");

            AddSetVar(scriptProcess, 68, Nest.Parts.Count(), "喷码总数");
            AddSetVar(scriptProcess, 69, CurPartIndex + 1, "喷码当前数");

            float nextExtAxis = 0;
            // 下一个零件是倒叙
            var nextPart = Nest.GetPart(partIndex - 1);
            if (nextPart != null)
            {
                nextExtAxis = GetExtAxisValue(nextPart, measureResult);
            }
            AddSetVar(scriptProcess, 74, (float)nextExtAxis, "喷码的下一个外部轴值");
        });
#else
        aRet = await RunPrintQRCodeScript(partIndex);
#endif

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

        // 零件完成报工
        SyncNestWF();
        // WebCam消息
        if (NestWorkflow.PartWorkflow.State != ActivityState.AllCompleted)
        {
            NestWorkflow.PartWorkflow.State = ActivityState.AllCompleted;
        }
        NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ActivityEvent.AllCompleted);

        return ActivityResult.Completed;
    }

    /// <summary>
    /// 喷墨命令处理
    /// </summary>
    /// <param name="cmd"></param>
    /// <returns></returns>
    protected async Task<int> OnInkjetControlCmd(int cmd)
    {
        this.LogInfo($"OnInkjetControlCmd喷墨控制服务:开始");
        var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();

        // Step1 读取 下料参数
        //int partIdx = await UnloadService.ReadValueAsync<Int16>(ZYB_NodeID_出料工位零件索引);
        //byte param = await UnloadService.ReadValueAsync<Byte>(ZYB_NodeID_出料参数字节);
        //int partIdx = unloadPartIdx;
        byte param = _inkjetControlParam;

        上位机喷墨状态字节_Value status = 上位机喷墨状态字节_Value.状态正常;
        ActivityResult ret = ActivityResult.Completed;

        喷墨参数字节_Value inkjetParam = (喷墨参数字节_Value)param;
        if (喷墨参数字节_Value.开始喷墨 == inkjetParam)
        {
            this.LogInfo($"执行开始喷墨");
            // 写入后处理正在执行状态
            var bret = await InkjetControlService.WriteStatusByteAsync((byte)上位机喷墨状态字节_Value.正在执行后处理);
            if (!bret)
            {
                status = 上位机喷墨状态字节_Value.执行错误;
                return (int)status;
            }

            var printRet = printer.StartPrint();

            if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
            {
                log.Warn($"喷码软件开始失败，返回值={printRet}");
                status = 上位机喷墨状态字节_Value.开始喷墨失败;
            }
            else
            {
                log.Info($"开始喷墨成功。");
                status = 上位机喷墨状态字节_Value.执行完成;
            }
        }
        else if (喷墨参数字节_Value.停止喷墨 == inkjetParam)
        {
            this.LogInfo($"执行停止喷墨。");
            // 写入后处理正在执行状态
            var bret = await InkjetControlService.WriteStatusByteAsync((byte)上位机喷墨状态字节_Value.正在执行后处理);
            if (!bret)
            {
                status = 上位机喷墨状态字节_Value.执行错误;
                return (int)status;
            }

            var printRet = printer.StopPrint();

            if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
            {
                log.Warn($"喷码软件停止失败，返回值={printRet}");
                status = 上位机喷墨状态字节_Value.停止喷墨失败;
            }
            else
            {
                log.Info($"停止喷墨成功。");
                status = 上位机喷墨状态字节_Value.执行完成;
            }
        }
        else
        {
            this.LogWarn($"不支持的喷墨参数={param}, 无法执行。");
            status = 上位机喷墨状态字节_Value.参数不支持;
            return (int)status;
        }

        return (int)status;
    }


    #endregion EventHandler




    #region ExecuteMethod

    /// <summary>
    /// 工艺坐标转点激光打点坐标系
    /// </summary>
    /// <param name="targetPoint"></param>
    /// <returns></returns>
    public RDP.TargetPoint TechToLaserPoint(RDP.TargetPoint targetPoint, PrintLineType lineType)
    {
        // y方向的补偿偏移值
        double yCompOffset = 0;

        var newTargetPoint = targetPoint.Clone();
        //double remnentLen = Nest.Profile.RawLength - Nest.Profile.UsedLength;
        double extAxis = Nest.Profile.RawLength - targetPoint.Pose.Position.X - LaserParam.ZeroOffsetX;// - remnentLen;
        newTargetPoint.ExternalAxis.Add(extAxis);
        //newTargetPoint.ExternalAxis.Add(0);
        //newTargetPoint.Pose.Position.X = _printPoseInWorkpiece.Position.X;
        // Y原点是腹板的中心点，方向朝向腹板边沿
        double edgeY = Nest.Profile.WebProjectionWidth / 2;
        double y = -(newTargetPoint.Pose.Position.Y + edgeY);

        if (lineType == PrintLineType.装配线)
        {
            // 装配线安全距离为54mm, Y的0点坐标在腹板的中心
            const double safeAssemblyLineDistance = 54;
            double maxY = edgeY - safeAssemblyLineDistance;
            if (y > maxY)
            {
                log.Warn($"装配线到腹板边沿距离为{y:F2}小于安全距离（{safeAssemblyLineDistance:F2}mm),强制使用安全距离。");
                y = maxY;
            }
        }

        y += yCompOffset;
        double workpieceX = Nest.Profile.RawLength - targetPoint.Pose.Position.X;
        double yError = ErrorCompensator.Instance.GetError(workpieceX);
        log.Debug($"在工件X={workpieceX:F2}处：Y误差补偿值:{yError:F2}mm，RawLength={Nest.Profile.RawLength:F2}");
        y += yError;

        newTargetPoint.Pose = RDP.Pose.Create();
        newTargetPoint.Pose.Position.Y = y;

        if (lineType == PrintLineType.装配线)
        {
            // 装配线Z旋转-90度
            newTargetPoint.Pose.Orientation = new Data.Math.Quaternion(0, 0, -0.7071, 0.7071);
        }

        log.Debug($"喷码工艺坐标:{targetPoint.Pose.ToStr()} ->点激光打点坐标系:{newTargetPoint.Pose.ToStr()}, 外部轴:{newTargetPoint.ExternalAxis:F2}");

        return newTargetPoint;
    }

    #region 旧版读取测量参数


    /// <summary>
    /// 从工件坐标到打印坐标
    /// </summary>
    /// <param name="pose"></param>````
    /// <param name="selfModify"></param>
    /// <returns></returns>
    //public RDP.TargetPoint WorkpieceToPrint(RDP.TargetPoint targetPoint)
    //{
    //    var newTargetPoint = targetPoint.Clone();

    //    // 去掉外部轴
    //    // target.ext = _measurementData.ZeroOffsetX
    //    // targetPoint.X = 0
    //    // 这时候target.ext = _measurementData.ZeroOffsetX + targetPoint.X,
    //    // targetPoint.X换成_printPoseInWorkpiece.X,

    //    // 先把工件坐标转换到世界坐标
    //    //newTargetPoint.Pose = targetPoint.Pose.Multiply(_matWorkpieceInWorld);

    //    //newTargetPoint.Pose.Y = 

    //    newTargetPoint.ExternalAxis.Add(_measurementData.ZeroOffsetX + targetPoint.Pose.Position.X);
    //    newTargetPoint.Pose.Position.X = _printPoseInWorkpiece.Position.X;

    //    newTargetPoint.Pose = targetPoint.Pose.Multiply(_matWorkpieceInWorld);

    //    log.Debug($"喷码工件坐标:{targetPoint.Pose.ToStr()} ->世界坐标:{newTargetPoint.Pose.ToStr()}, 外部轴:{newTargetPoint.ExternalAxis:F2}");

    //    return newTargetPoint;
    //}

    /// <summary>
    /// 工艺坐标转工件坐标
    /// </summary>
    /// <param name="targetPoint"></param>
    /// <returns></returns>
    //public RDP.TargetPoint TechToWorkpiece(RDP.TargetPoint targetPoint)
    //{
    //    var newTargetPoint = targetPoint.Clone();

    //    newTargetPoint.ExternalAxis.Add(_measurementData.ZeroOffsetX + targetPoint.Pose.Position.X);
    //    //newTargetPoint.Pose.Position.X = _printPoseInWorkpiece.Position.X;
    //    double y = newTargetPoint.Pose.Position.Y - Nest.Profile.WebProjectionWidth / 2;
    //    newTargetPoint.Pose = _printPoseInWorkpiece.Clone();
    //    newTargetPoint.Pose.Position.Y = y;

    //    log.Debug($"喷码工艺坐标:{targetPoint.Pose.ToStr()} ->工件坐标:{newTargetPoint.Pose.ToStr()}, 外部轴:{newTargetPoint.ExternalAxis:F2}");

    //    return newTargetPoint;
    //}


    RDP.Pose ToolTcp => _laserMeasurementParam.ToolTcp;

#if false
    private RDP.Pose _robotTcpWorld = RDP.Pose.CreateWithEuler(320.699, 894.160, 878.800, -90.524, 0.5, 89.852, true);

    private System.Numerics.Matrix4x4 _matWorkpieceInWorld;
    private System.Numerics.Matrix4x4 _matWorldInWorkpiece;
    AdjustProcessParam _measurementData;
    RDP.Pose _printPoseInWorkpiece;

    RDP.Pose[] _laserPlanes;
    RDP.Pose ToolTcp => _measurementData.RefSystem;

    RDP.Pose GetRefSys(double x)
    {
        return _measurementData.MeasurementPoints[0].Pose;
    }


    void InitParam(AdjustProcessParam param)
    {
        _measurementData = param;

        // 工件坐标系B到世界坐标系A
        //B的X + 为A的Y -
        //B的Y + 为A的Z +
        //B的Z + 为A的X -
        // ZYX = -90,0,90
        //System.Numerics.Matrix4x4 matWorkpieceInWorld = new System.Numerics.Matrix4x4(
        //    0, -1, 0, 0,
        //    0, 0, 1, 0,
        //    -1, 0, 0, 0,
        //    0, -_workpieceXOffset, 0, 1
        //    );

        var matWorkpieceInWorld = param.WorkpieceOriginPose.ToMatrix4x4();
        //var matWorkpieceInWorld = param.RefSystem.ToMatrix4x4();

        //// matWorkpieceInWorld只是把X坐标轴方向弄对了，Z要旋转个腹板对水平面的夹角
        //double webTiltAngle = 90 - Nest.Profile.FlangeTiltAngle;
        //var rotMat = System.Numerics.Matrix4x4.CreateFromAxisAngle(new System.Numerics.Vector3(0, 0, 1), (float)(webTiltAngle * Math.PI / 180));
        //matWorkpieceInWorld = rotMat * matWorkpieceInWorld;

        _matWorkpieceInWorld = matWorkpieceInWorld;

        System.Numerics.Matrix4x4.Invert(_matWorkpieceInWorld, out var matWorldInWorkpiece);
        _matWorldInWorkpiece = matWorldInWorkpiece;

        _printPoseInWorkpiece = (_matWorkpieceInWorld * _robotTcpWorld.ToMatrix4x4()).ToPose();
        DumpHelper.DumpMsg(_printPoseInWorkpiece, "printPoseInWorkpiece_test.json");

        _printPoseInWorkpiece = _robotTcpWorld * matWorldInWorkpiece;
        DumpHelper.DumpMsg(_printPoseInWorkpiece, "printPoseInWorkpiece.json");

        int laserPlaneCount = param.MeasurementPoints.Count / 3;
        _laserPlanes = new Pose[laserPlaneCount];
        for (int i = 0; i < laserPlaneCount; i ++)
        {
            _laserPlanes[i] = PlaneFrom3Point(param.MeasurementPoints[i].Pose, param.MeasurementPoints[i + 1].Pose, param.MeasurementPoints[i + 2].Pose);
        }

        // 目前只用第一个激光平面
        // 现在不用自己算平面了
        //_printPoseInWorkpiece = _laserPlanes[0] * matWorldInWorkpiece;
    }

    public static RDP.Pose PlaneFrom3Point(RDP.Pose pose1, RDP.Pose pose2,RDP.Pose pose3)
    {
        RDP.Pose pose = RDP.Pose.Create(
            (pose1.Position.X + pose1.Position.X + pose1.Position.X) / 3,
            (pose1.Position.Y + pose1.Position.Y + pose1.Position.Y) / 3,
            (pose1.Position.Z + pose1.Position.Z + pose1.Position.Z) / 3);

        pose.Orientation = pose1.Orientation;

        return pose;
    }



#endif
    #endregion 旧版读取测量参数

    /// <summary>
    /// 根据点激光的测量数据分割线段
    /// </summary>
    /// <param name="process"></param>
    /// <returns></returns>
    RDP.Process SplitLineByLaserData(RDP.ArmExecutionData exeData)
    {
        RDP.Process proc = new RDP.Process
        {
            ArmExecutePlan = new Robim.Data.Process.ProcArmExecutePlan()
        };
        var groupsDict = new Dictionary<double, ArmExecutionData>();
        for (int i = 0; i < LaserPlanes.Count; i++)
        {
            var plane = LaserPlanes[i];
            if (!groupsDict.ContainsKey(plane.ExternalAixs))
            {
                groupsDict.Add(plane.ExternalAixs, new RDP.ArmExecutionData()
                {
                    RefSys = plane.Pose,
                    Type = ArmExecutionData.Types.Type.Line,
                    Tools = ToolTcp
                });
            }
            else
            {
                log.Warn($"激光平面[{i}]外部轴值{plane.ExternalAixs:F2}重复了！");
            }
        }
        //groupsDict = LaserPlanes.ToDictionary(
        //    p => p.ExternalAixs,
        //    p => new RDP.ArmExecutionData()
        //    {
        //        RefSys = p.Pose,
        //        Type = ArmExecutionData.Types.Type.Line,
        //        Tools = ToolTcp
        //    }
        //);

        if (groupsDict.Count < 1)
        {
            proc.ArmExecutePlan.ArmExecutionData.Add(exeData);
            return proc;
        }

        foreach (var target in exeData.TargetPoint)
        {
            var ext = target.ExternalAxis[0];

            // 找到和 b 最近的轴值
            var closest = groupsDict
                .OrderBy(a => Math.Abs(a.Key - ext))
                .FirstOrDefault();

            closest.Value.TargetPoint.Add(target);
        }
        foreach (var item in groupsDict.OrderBy(x => x.Key))
        {
            if (item.Value.TargetPoint.Count < 1)
                continue;
            proc.ArmExecutePlan.ArmExecutionData.Add(item.Value);
        }

        return proc;
    }


    /// <summary>
    /// 生成逆直线后处理
    /// </summary>
    /// <param name="part"></param>
    /// <returns></returns>
    public override List<RDP.Process> GenBendingScript(Part part, float measureResult)
    {
        return GenLineScript(PrintLineType.逆直线, part, measureResult);
    }

    /// <summary>
    /// 生成逆直线后处理
    /// </summary>
    /// <param name="part"></param>
    /// <returns></returns>
    public override List<RDP.Process> GenLineScript(PrintLineType lineType, Part part, float measureResult)
    {
        float safeUpZ = 100f;
        var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");

        //var adustParam = ReadAdjustProcessParam();
        //InitParam(adustParam);

        // 生成逆直线后处理的需求聊天记录
        // https://applink.feishu.cn/client/message/link/open?token=AmbhLq28iAACZ%2F42FisFgAM%3D

        float nozzleHeight = printRobot.RpRobotInterface.ReadVarFloat($"R[370]");
        log.Debug($"读取喷码机器人R[370]画线高度补偿:{nozzleHeight:F2}");

        //part.BendingTableGroup.BendingTable

        List<RDP.Process> procList = new List<RDP.Process>();
        var sortedCurves = new List<Curve>();
        IList<Robim.Data.Geometry.Curve> curves;
        if (lineType == PrintLineType.逆直线)
        {
            curves = part.BendingTableGroup.ContourCurves;
            // 逆直线需要倒序
            curves = curves.OrderByDescending(curve => curve.PolyLineCurve.Points.First().X).ToList();
        }
        else  // 装配线
        {
            curves = part.GeneraMarkingDataGroup.ContourCurves;
        }
        if (curves.Count() > 0)
        {
            //sortedCurves = curves.OrderByDescending(curve => curve.PolyLineCurve.Points.First().X).ToList();
            sortedCurves.AddRange(curves);
        }

        foreach (var curve in sortedCurves)
        {
            if (curve.PolyLineCurve is null)
                continue;

            var process = curve.PolyLineCurve.ToProcess();

            TargetPoint? firstTarget = null;
            TargetPoint? lastTarget = null;

            process.ForEach((Robim.Data.Process.ProcArmExecutePlan armExecutePlan) =>
            {
                foreach (var armExecutionData in armExecutePlan.ArmExecutionData)
                {
                    if (lineType == PrintLineType.装配线)
                    {
                        if (armExecutionData.TargetPoint.Count != 2)
                        {
                            log.Warn($"装配线只支持两个点的直线，当前点数={armExecutionData.TargetPoint.Count}");
                            continue;
                            //return false;
                        }
                        else
                        {
                            // 修正Y从大到小的点顺序
                            if (armExecutionData.TargetPoint[0].Pose.Position.Y < armExecutionData.TargetPoint[1].Pose.Position.Y)
                            {
                                log.Debug($"装配线修正Y从小到大的点顺序");
                                // 点顺序不对，倒一下
                                var tTarget = armExecutionData.TargetPoint.Clone().Reverse();
                                armExecutionData.TargetPoint.Clear();
                                armExecutionData.TargetPoint.AddRange(tTarget);
                            }
                        }
                    }
                    for (int i = 0; i < armExecutionData.TargetPoint.Count; i++)
                    {
                        var point = armExecutionData.TargetPoint[i];
                        //point.Pose.Orientation = 
                        //point.Pose = WorkpieceToPrint(point.Pose);
                        //point.Pose.ToMatrix4x4 = measureResult
                        //point.Pose.Position.Y /= 2; // 先把尺寸减半为了测试

                        point.Velocity = 100;
                        //point.Cnt = -1; // FINE
                        point.Cnt = 100;
                        // 定制生成的后处理
                        //point.ArmOffset = ArmOffset.Create(ArmOffsetRefType.Tool, ArmOffsetScopeType.SinglePoint, 58);

                        // 计算外部轴
                        // target.ext = _measurementData.ZeroOffsetX
                        // targetPoint.X = 0
                        // 这时候target.ext = _measurementData.ZeroOffsetX + targetPoint.X,
                        // targetPoint.X换成_printPoseInWorkpiece.X,
                        //point.ExternalAxis.Add(_measurementData.ZeroOffsetX + point.Pose.Position.X);
                        //point.Pose.Position.X = _printPoseInWorkpiece.Position.X;

                        //point = WorkpieceToPrint(point);
                        //point = TechToWorkpiece(point);
                        point = TechToLaserPoint(point, lineType);
                        // 喷头抬高
                        point.Pose = point.Pose.MoveZ(nozzleHeight);

                        armExecutionData.TargetPoint[i] = point;

                        firstTarget ??= point;
                        lastTarget = point;
                    }
                    // 倒顺序一下
                    var t = armExecutionData.TargetPoint.Clone().Reverse();
                    armExecutionData.TargetPoint.Clear();
                    armExecutionData.TargetPoint.AddRange(t);

                    //armExecutionData.RefSys = _measurementData.WorkpieceOriginPose;
                    //armExecutionData.RefSys = GetRefSys(0);
                    armExecutionData.Tools = ToolTcp;
                    //armExecutionData.RefSys = RDP.Pose.Create();
                }
                return true;
            });

            process = SplitLineByLaserData(process.ArmExecutePlan.ArmExecutionData[0]);
            process.AddTag("coord");


            //foreach (var bendingTable in part.BendingTableGroup.BendingTable)
            //{
            //    Robim.Data.Process.ArmExecutionData armExecutionData = new Robim.Data.Process.ArmExecutionData();
            //    armExecutionData.Type = RDP.ArmExecutionData.Types.Type.Line;

            //    for (int i = 0; i < bendingTable.Points.Count; i++)
            //    {
            //        var point = bendingTable.Points[i];
            //        var targPoint = new RDP.TargetPoint
            //        {
            //            Pose = Pose.Create(point.U, point.V, 0)
            //        };
            //        armExecutionData.TargetPoint.Add(targPoint);
            //    }
            //}

            // 生成靠近的移动指令（第一个点靠近)
            //var procApproach = process.Clone();
            //(ProcArmExecutePlan approachExe, var approachSeq, var approachIndex) = procApproach.Find<ProcArmExecutePlan>();
            //var firstPoint = approachExe?.ArmExecutionData[0].TargetPoint[0];
            //approachExe?.ArmExecutionData[0].TargetPoint.Clear();
            //approachExe?.ArmExecutionData[0].TargetPoint.Add(firstPoint);

            var firstExeData = process.ArmExecutePlan.ArmExecutionData.First().Clone();
            var lastExeData = process.ArmExecutePlan.ArmExecutionData.Last().Clone();

            firstTarget = firstExeData.TargetPoint.First();
            lastTarget = lastExeData.TargetPoint.Last();
            firstTarget.Cnt = -1; // FINE
            lastTarget.Cnt = -1; // FINE

            //firstTarget.Pose.Position.Z += safeUpZ;

            if (null == firstTarget || null == lastTarget)
                return null;


            // 划线路径前后都需要增加100mm的距离进行加速
            var firstTargetRight100mm = firstTarget.Clone();
            var lastTargetLeft100mm = lastTarget.Clone();
            if (lineType == PrintLineType.逆直线)
            {
                firstTargetRight100mm.ExternalAxis[0] -= 100;
                lastTargetLeft100mm.ExternalAxis[0] += 100;
            }
            else
            {
                // 装配线最后的点Y方向减少 100mm，开始点不变
                lastTargetLeft100mm.Pose.Position.Y -= 100;
            }

            // 抬高到安全高度
            var firstTargetRightUp = firstTargetRight100mm.Clone();
            firstTargetRightUp.Pose.Position.Z += safeUpZ;
            var lastTargetLeftUp = lastTargetLeft100mm.Clone();
            lastTargetLeftUp.Pose.Position.Z += safeUpZ;

            firstExeData.TargetPoint.Clear();
            lastExeData.TargetPoint.Clear();
            var firstExeData1 = firstExeData.Clone();
            var lastExeData1 = lastExeData.Clone();
            var firstExeData2 = firstExeData.Clone();
            var lastExeData2 = lastExeData.Clone();

            var pt1 = firstTargetRightUp.Clone();
            pt1.Velocity = 500;
            firstExeData1.TargetPoint.Add(pt1);
            var pt2 = firstTargetRight100mm.Clone();
            pt2.Velocity = 200;
            firstExeData1.TargetPoint.Add(pt2);

            firstExeData2.TargetPoint.Add(firstTargetRight100mm);
            firstExeData2.TargetPoint.Add(firstTarget);

            lastExeData1.TargetPoint.Add(lastTarget);
            lastExeData1.TargetPoint.Add(lastTargetLeft100mm);
            lastExeData2.TargetPoint.Add(lastTargetLeft100mm);
            lastExeData2.TargetPoint.Add(lastTargetLeftUp);


            var createProcess = (RDP.ArmExecutionData exeData, string name) =>
            {
                RDP.Process proc = new RDP.Process
                {
                    ArmExecutePlan = new ProcArmExecutePlan
                    {
                        ArmExecutionData =
                        {
                            exeData
                        }
                    },
                    Tags = { name, "coord" }
                };
                return proc;
            };

            RDP.Process procApproach1 = createProcess(firstExeData1, "Approach1");
            RDP.Process procApproach2 = createProcess(firstExeData2, "Approach2");
            RDP.Process procLeave1 = createProcess(lastExeData1, "Leave1");
            RDP.Process procLeave2 = createProcess(lastExeData2, "Leave2");

            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = lineType == PrintLineType.逆直线 ? $"RP_BENDING_CURVE" : $"RP_ASSEMBLY_CURVE";

            // 写型材和零件信息
            //AddScriptParam(scriptProcess, part, measureResult);

            // https://applink.feishu.cn/client/message/link/open?token=Ami6T100CYABaRqVCDXNABw%3D
            //AddSetVar(scriptProcess, 224, (float)firstTarget.Pose.Position.X, $"{lineType}开始位置");
            //AddSetVar(scriptProcess, 225, (float)lastTarget.Pose.Position.X, $"{lineType}结束位置");

            AddSetVar(scriptProcess, 219, (int)(lineType == PrintLineType.逆直线 ? 1 : 2), "画线类型标志（1:逆直线;2:装配线）");

            //scriptProcess.AddProc(RDP.ProcDeclareArmOffset.Create(ArmOffsetRefType.User, 58));
            scriptProcess.AddProc(procApproach1);               // 划线起点过渡段
            scriptProcess.AddCustomCommand("CALL A_UV_OPEN");   // 调用打开UV灯程序
            if (lineType == PrintLineType.逆直线)  // 只有逆直线才有加速段
            {
                scriptProcess.AddProc(procApproach2);               // 加速段
            }
            scriptProcess.AddCustomCommand("CALL A_LINKING_START");
            scriptProcess.AddProc(process);
            scriptProcess.AddCustomCommand("CALL A_LINKING_STOP");
            scriptProcess.AddProc(procLeave1);                  // 划线引出段
            scriptProcess.AddCustomCommand("CALL A_UV_CLOSE");  // 调用关闭UV灯程序
            scriptProcess.AddProc(procLeave2);                  // 结束过渡段


            scriptProcess.SetParam("group_mask", "1,1,*,*,*");
            procList.Add(scriptProcess);

            DumpHelper.DumpMsg(scriptProcess, $"{lineType}Script.json", false);

        }

        return procList;

    }



    /// <summary>
    /// 点激光测量
    /// </summary>
    /// <returns></returns>
    public override async Task<ActivityResult> LaserMeasurement(int macroIdx = -1)
    {
        log.Info($"[节拍优化] 激光测量前先并行在后台把喷码模式切换到连续模式，为后续画线提前准备。");
        var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
        _ = printer.PrintMethodContinuousAsync();

        if (-1 == macroIdx)
        {
            log.Warn("忽略掉全部统一测量。");
            return ActivityResult.Completed;
            //macroIdx = 0;
        }

        if (null == Nest)
        {
            this.LogError("没加载喷码Nest");
            return ActivityResult.Failed;
        }
        var nest = Nest;

        var part = CurPart;
        if (null == part)
        {
            this.LogError("没加载喷码零件");
            return ActivityResult.Failed;
        }

        ReadMeasuementParam();

        //var range = GetRange(part);

        var rangeList = await GetPartMeasurementRange(part, macroIdx);
        for (int i = 0; i < rangeList?.Count; i++)
        {
            var r = rangeList[i];
            log.Debug($"零件[{part.SerialNumber}]测量范围[{i + 1}/{rangeList.Count}]: {r.Min:F2} - {r.Max:F2}, Length={r.Length:F2}");
        }
        var columnRange = GetSupportColumnXRange();
        var totalSpaceRange = GetTotalMeasueSpaceRange();
        for (int i = 0; i < columnRange?.Count; i++)
        {
            var r = columnRange[i];
            //log.Debug($"立柱[{i + 1}/{columnRange.Count}]: {r.Min:F2} - {r.Max:F2}, Length={r.Length:F2}");
        }

        var curveRanges = GetRanges(part, macroIdx);

        var partRange = GetTotalRange(part);
        var partRealRange = partRange - LaserParam.ZeroOffsetX;

        var groups = new List<List<Robim.Data.Common.Range>>
        {
            columnRange,
            totalSpaceRange,
            rangeList,
            curveRanges,
            new List<Robim.Data.Common.Range>{partRealRange}
        };
        var names = new List<string>
        { "Column", "Space", $"Laser", $"Curve", $"Part[{CurPartIndex+1}]" };

        //for(int i = 0; i < Nest.Parts.Count; i ++)
        //{
        //    var partRangeList = await GetPartMeasurementRange(Nest.GetPart(i));
        //    groups.Add(partRangeList);
        //    names.Add($"Part[{i + 1}]");
        //}

        //string text = RangeDebugVisualizer.Draw(groups, names, width: 100);
        string text = VerticalRangeDebugVisualizer.Draw(groups, names, height: 50,
            //showRangeTicks: true,
            stepOverride: 20,
            showRangeIndex: true,
            reverseAxis: true   // 👈 反向
            );
        //Console.WriteLine("");
        //Console.WriteLine(text);
        string dumpFilePath = DumpHelper.GetDumpFilePath("LaserMeasurementRange.txt", false);
        string dumpInfo = "";
        dumpInfo += $"R[369]型材端面测量差={LaserParam.ZeroOffsetX:F2}\r\n";
        dumpInfo += $"测量间隔[最小{LaserParam.MinInterval:F2}, 最佳{LaserParam.PreferInterval:F2}, 最大{LaserParam.MaxInterval:F2}]\r\n";
        dumpInfo += $"测量组间隔[最小{LaserParam.MinGroupInterval:F2}, 最佳{LaserParam.PreferGroupInterval:F2}, 最大{LaserParam.MaxGroupInterval:F2}]\r\n";
        dumpInfo += $"Part理论[{partRange.Min:F2}, {partRange.Max:F2}], 实际[{partRealRange.Min:F2}, {partRealRange.Max:F2}]\r\n";
        dumpInfo += "实际测量范围: ";
        for (int i = 0; i < curveRanges.Count; i++)
        {
            var r = curveRanges[i] - LaserParam.ZeroOffsetX;
            dumpInfo += $"R{i + 1}[{r.Min:F2}-{r.Max:F2}], ";
        }
        dumpInfo += "\r\n";
        System.IO.File.WriteAllText(dumpFilePath, dumpInfo + text);
        log.Info($"测量分布图保存到文件:{dumpFilePath}");


        if (rangeList.Count < 1)
        {
            log.Error($"测量点数量计算小于1，无法测量,请见{dumpFilePath}。");
            return ActivityResult.Failed;
        }


        //log.Warn("不执行，先测试计算结果 。。。。");
        //return ActivityResult.Completed;

        //var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
        var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");

        LaserPlanes.Clear();
        for (int i = 0; i < rangeList.Count; i++)
        {
            log.Info($"画线点激光测量{i + 1}/{rangeList.Count}");
            var range = rangeList[i];

            //var aRet = await CallPostScript($"画线点激光测量", "RP_LASER_MEASUREMENT", "A_LINKING_COLLECT_MAIN",
            var aRet = await CallPostScript($"画线点激光测量", "RP_LASER_MEASUREMENT", "A_LINKING_COLLECT_NEW",
            (Robim.Data.Process.Process scriptProcess) =>
            {
                //AddSetVar(scriptProcess, 63, Nest.Profile.ActualLength, "型材理论长度");
                //AddSetVar(scriptProcess, 224, (float)range.Min, "逆直线开始位置");
                //AddSetVar(scriptProcess, 225, (float)range.Max, "逆直线结束位置");

                AddSetVar(scriptProcess, 373, (float)range.Min, "打点外部轴输入");
                AddSetVar(scriptProcess, 374, (float)range.Length, "打点间距");
                AddSetVar(scriptProcess, 70, GetLineOrder(), "画线总数");
                AddSetVar(scriptProcess, 71, GetLineOrder(CurPartIndex, CurMacroIndex), "画线当前数");
            });

            if (!aRet.IsCompleted)
            {
                this.LogError($"画线点激光测量失败，返回结果：{aRet}。");
                return aRet;
            }
            var laserPose = printRobot.RpRobotInterface.ReadVarPose("PR[375]");
            log.Debug($"点激光平面={laserPose.ToStr()}");
            var laeerExtAxis = ReadRobotFloat("R[375]", "当前点激光打点外部轴值");

            LaserPlanes.Add(new MeasurementWayPoint
            {
                Pose = laserPose,
                ExternalAixs = laeerExtAxis,
                FaceType = FaceType.Web
            });

        }
        return ActivityResult.Completed;
    }

    #endregion ExecuteMethod



    #region 分料
    public enum CuttingLine
    {
        LINE_A,
        LINE_B
    };
    public async Task<ActivityResult> SetCuttingOrder(string orderNestId, 分料位置_Value cuttingLine)
    {
        string? targetIp = "";
        string urlParamName = "";
        if (分料位置_Value.A线 == cuttingLine)
        {
            urlParamName = "ip_cutting_a";
        }
        else if (分料位置_Value.B线 == cuttingLine)
        {
            urlParamName = "ip_cutting_b";
        }
        targetIp = NestWorkflow.Config.Parameters.GetParam<string>(urlParamName);
        if (targetIp == null)
        {
            log.Error($"参数[{urlParamName}]未设置！");
            return ActivityResult.Failed;
        }

        //string wepApiUrl = $"http://localhost:{GetWebCamPort()}/web-cam/api/order/deliverOrderFromTargetServer";
        string wepApiUrl = $"http://localhost:{GetWebCamPort()}/web-cam/api/nestLib/deliverRemoteOrder";
        //var param = new { orderNestId = Nest.Id, ip = $"{targetIp}", port = 8091 };
        wepApiUrl = $"{wepApiUrl}?orderNestId={orderNestId}&ip={targetIp}&port=8091";
        log.Info($"执行分料{wepApiUrl}");
        var r = await HttpPostRequest<string>(wepApiUrl);

        return ActivityResult.Completed;
    }

    /// <summary>
    /// 分料命令处理
    /// </summary>
    /// <param name="cmd"></param>
    /// <returns></returns>
    protected async Task<int> OnDeliverCuttingLineCmd(int cmd)
    {
        this.LogInfo($"OnDeliverCuttingLineCmd分料控制服务:开始");

        分料参数字节_Value param = (分料参数字节_Value)await DeliverCuttingLineService.ReadValueAsync<byte>(NodeID_分料参数字节); ;
        分料位置_Value deliverPos = (分料位置_Value)await DeliverCuttingLineService.ReadValueAsync<Int16>(NodeID_分料位置);
        string orderId = await DeliverCuttingLineService.ReadValueAsync<string>(NodeID_分料型材ID);
        分料上位机状态字_Value status = 分料上位机状态字_Value.状态正常;
        ActivityResult ret = ActivityResult.Completed;

        if (分料参数字节_Value.设置分料 == param)
        {
            log.Info($"执行设置分料:{deliverPos}, orderId={orderId}");
            //log.Info($"开始设置分料。");

            ret = await SetCuttingOrder(orderId, deliverPos);
            if (!ret.IsCompleted)
            {
                status = 分料上位机状态字_Value.设置分料失败;
                log.Error($"执行设置分料:{deliverPos}, orderId={orderId}, 失败！");
            }
            else
            {
                status = 分料上位机状态字_Value.执行完成;
            }
        }
        else
        {
            log.Warn($"不支持的分料参数={param}, 无法执行。");
            status = 分料上位机状态字_Value.参数不支持;
            return (int)status;
        }
        return (int)status;
    }
    #endregion 分料


    public override string GetSprayStr(int partIndex = -1)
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

            // ------------------------------------------------
            // 2026-03-12 外高桥客户数据错误了，临时修改
            txtLine1 = txtLine1.Replace("1610", "1613");
            txtLine1 = txtLine1.Replace("1403", "1405");
            // ------------------------------------------------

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

        // ------------------------------------------------
        // 2026-03-12 外高桥客户数据错误了，临时修改
        projectNumber = projectNumber.Replace("1610", "1613");
        projectNumber = projectNumber.Replace("1403", "1405");
        // ------------------------------------------------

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
        //string txt2 = $"{workingLacation}-{certificate}/{part.Quality}";
        string txt2 = $"{part.Quality}";

        //string txt3 = $"{Nest?.Profile.ParamB}x{Nest?.Profile.ParamA}x{Nest?.Profile.ParamC}x{Nest?.Profile.ParamD}x{part.MLength}";
        if (part.ActualLength > 0)
            part.Length = part.ActualLength;
        string txt3 = $"{Nest?.Profile.Dimension}x{part.Length}";
        string txt4 = $"{Nest?.SteelNumber}";
        txt4 = txt4 == "" ? "000" : $"{Nest?.SteelNumber}";
        //string txt5 = IsShortPart(part) ? "1.zhl" : "2.zhl";
        sprayStr = $"@PrintData|{template}@TXT1/|{txt1},QR1/|{txt1},TXT2/|{txt2},TXT3/|{txt3},TXT4/|{txt4}";
        return sprayStr;
    }


    /// <summary>
    /// 把喷码位的Nest信息同步到NestWorkflow，主要是为了让NestWorkflow可以报工
    /// </summary>
    protected void SyncNestWF()
    {
        if(NestWorkflow.Nest?.Id != Nest?.Id)
        {
            log.Info($"把喷码位Nest信息同步到NestWorkflow");
            NestWorkflow.Nest = Nest;
        }
        NestWorkflow.CurPartIndex = CurPartIndex;
        NestWorkflow.CurMacroIndex = CurMacroIndex;
    }

    /// <summary>
    /// 型材对比
    /// </summary>
    /// <returns></returns>
    public override async Task<ActivityResult> MeasurePrintProfileSize()
    {
        var ar = await base.MeasurePrintProfileSize();
        if(ar.IsCompleted)
        {
            SyncNestWF();
            NestWorkflow.State = ActivityState.InProgress;
            NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.Started);
        }
        return ar;
    }

    /// <summary>
    /// 先左装配线，再逆直线，最后右装配线
    /// </summary>
    /// <param name="partIndex"></param>
    /// <param name="macroIndex"></param>
    /// <returns></returns>
    public override async Task<ActivityResult> PrintLine(int partIndex = -1, int macroIndex = -1)
    {
        var ar = await base.PrintLine(partIndex, macroIndex);


        //if(ar.IsCompleted)
        //{
        //    // 零件完成报工
        //    SyncNestWF();
        //    // WebCam消息
        //    if (NestWorkflow.PartWorkflow.State != ActivityState.AllCompleted)
        //    {
        //        NestWorkflow.PartWorkflow.State = ActivityState.AllCompleted;
        //    }
        //    NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ActivityEvent.AllCompleted);
        //    // 型材完成报工
        //    if (IsLastPart)
        //    {
        //        this.LogInfo($"零件[{partIndex + 1}]为最后一个零件，整根型材喷码完成。");
        //        NestWorkflow.State = ActivityState.AllCompleted;
        //        NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
        //    }
        //}

        return ar;
    }


    /// <summary>
    /// 处理喷码命令字节
    /// </summary>
    /// <param name="param"></param>
    /// <param name="partIdx"></param>
    /// <returns></returns>
    //protected override async Task<上位机喷码状态字节_Value> DisposePlcSprayCmd(Robim.Device.PLC.ProfilePLC.喷码参数字节_Value param, int partIdx)
    //{
    //    上位机喷码状态字节_Value status = await base.DisposePlcSprayCmd(param, partIdx);
    //    return status;
    //}
}
