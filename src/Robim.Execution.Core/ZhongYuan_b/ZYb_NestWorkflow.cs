using Google.Protobuf.WellKnownTypes;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using System.IO;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Robim.Logging;
using RDP = Robim.Data.Process;
using System.Diagnostics;

namespace Robim.Execution.ProfileCutting.ZhongYuan_b
{
    /// <summary>
    /// Nest加工流程
    /// </summary>
    public class NestWorkflow : Robim.Execution.ProfileCutting.NestWorkflow
    {
        #region Properties

        #endregion  Properties


        #region Constructor
        /// <summary>
        /// NestWorkflow 构造函数
        /// </summary>
        public NestWorkflow(WorkflowConfig? config = null)
            : base(config)
        {

        }
        #endregion  Constructor

        #region EventHandler

        public async Task<ActivityResult> MeasurePrintProfileSize()
        {
            this.LogInfo("开始型材对比。MeasurePrintProfileSize。");
            if(null == Nest)
            {
                this.LogError("没加载喷码Nest");
                this.LogInfo("完成型材对比。MeasurePrintProfileSize。");
                return ActivityResult.Failed;
            }
            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_MEASURE_PRINT_PROFILE";
            // R[50]:型材面板投影
            // R[51]:型材腹板投影
            // R[52]:型材总投影
            // 数据输出
            // R[100]:宽度测量结果
            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(50, Nest.Profile.FlangeProjectionWidth));
            this.LogInfo($"R[50]型材面板投影={Nest.Profile.FlangeProjectionWidth}。");
            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(51, Nest.Profile.WebProjectionWidth));
            this.LogInfo($"R[51]型材腹板投影={Nest.Profile.FlangeProjectionWidth}。");
            scriptProcess.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(53, Nest.Profile.FlangeProjectionWidth + Nest.Profile.WebProjectionWidth));
            this.LogInfo($"R[50]型材总投影={Nest.Profile.FlangeProjectionWidth + Nest.Profile.WebProjectionWidth}。");
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL A_END_FACE_CALCULATION_AUTO" } });

            Robim.Data.Process.ActionResult ret = await Task.FromResult(Executor.DoProcess(scriptProcess, "spray_robot", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                this.LogError($"机械臂执行失败：{ret.Ret}");
                this.LogInfo("完成型材对比。MeasurePrintProfileSize。");
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            this.LogInfo("等待点喷码型材对比后处理执行完成 ...");
            var wr = await printRobot.WaitForScriptFinish(CancellationToken);
            if (Device.Robot.Robot.WaitResult.Ok != wr)
            {
                this.LogError($"等待机械臂执行失败：{wr}");
                this.LogInfo("完成型材对比。MeasurePrintProfileSize。");
                return ActivityResult.Failed;
            }

            this.LogDebug($"开始读取R[100]");
            int measureResult = printRobot.RpRobotInterface.ReadVarInt($"R[100]");
            this.LogDebug($"读取R[100]型材测量结果={measureResult}");

            this.LogInfo("完成型材对比。MeasurePrintProfileSize。");

            return ActivityResult.Completed;
        }

        public async Task<ActivityResult> PrintQRCode(int partIndex)
        {
            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("printRobot");
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_PRINT_QRCODE";



            return ActivityResult.Completed;
        }



        #endregion EventHandler

    }
}
