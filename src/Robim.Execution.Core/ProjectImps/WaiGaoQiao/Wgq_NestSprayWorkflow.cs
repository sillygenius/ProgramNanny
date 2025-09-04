using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using RP.Log;
using System.Runtime.CompilerServices;
using static Robim.Device.PLC.ProfilePLC;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.WaiGaoQiao;

/// <summary>
/// 喷码Nest加工流程
/// </summary>
public class NestSprayWorkflow : Robim.Execution.ProfileCutting.ZhongYuan_b.NestSprayWorkflow
{
    #region Properties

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


    #region EventHandler


    private async void Plc_SprayControlByteChanged(object? sender, int e)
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
                NestWorkflow.TriggerNestWorkflowStateChanged(newNest, NestWorkflowEventType.Nest, ProductionLineEvent.StartLoading);

                ret = await WritePlcNestInfoAsync((NestContext)Context);
                bret = plc.WriteValue(NodeID_上位机喷码状态字节, (Byte)上位机喷码状态字节_Value.执行完成, true);
                this.LogInfo($"写上位机喷码状态字节={(Byte)上位机喷码状态字节_Value.执行完成},信息发送完成");

                // 启动喷码
                this.LogInfo($"型材初始后先启动喷码。");
                var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
                var res = printer.GetStatus();
                if(res != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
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
    

    #endregion ExecuteMethod

}
