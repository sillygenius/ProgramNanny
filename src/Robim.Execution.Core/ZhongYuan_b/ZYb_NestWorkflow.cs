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
using System.Runtime.CompilerServices;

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


        void AddSetVar(RDP.Process prc, int regIndex, float value, string comment = "")
        {
            prc.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(regIndex, value));
            this.LogInfo($"R[{regIndex}]{comment}={value:F2}。");
        }

        public async Task<ActivityResult> MeasurePrintProfileSize()
        {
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
                    AddSetVar(scriptProcess, 52, (float)(nest.Profile.FlangeProjectionWidth + nest.Profile.WebProjectionWidth), "型材总投影");
                });

            if(!aRet.IsCompleted)
            {
                return aRet;
            }

            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            this.LogDebug($"开始读取R[100]");
            float measureResult = printRobot.RpRobotInterface.ReadVarFloat($"R[100]");
            this.LogDebug($"读取R[100]型材测量结果={measureResult:F2}");

            this.LogInfo("完成型材对比。MeasurePrintProfileSize。");

            return ActivityResult.Completed;
        }

        public async Task<ActivityResult> MeasurePrintProfileSize2()
        {
            this.LogInfo("开始型材对比。MeasurePrintProfileSize。");
            if(null == Nest)
            {
                this.LogError("没加载喷码Nest");
                this.LogInfo("完成型材对比。MeasurePrintProfileSize。");
                return ActivityResult.Failed;
            }
            var nest = Nest;
            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_MEASURE_PRINT_PROFILE";
            // R[50]:型材面板投影
            // R[51]:型材腹板投影
            // R[52]:型材总投影
            // 数据输出
            // R[100]:宽度测量结果
            AddSetVar(scriptProcess,50, (float)nest.Profile.FlangeProjectionWidth, "型材面板投影");
            AddSetVar(scriptProcess, 51, (float)nest.Profile.WebProjectionWidth, "型材腹板投影");
            AddSetVar(scriptProcess, 52, (float)(nest.Profile.FlangeProjectionWidth + nest.Profile.WebProjectionWidth), "型材总投影");

            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL A_HEIGHT_CALCULATION_AUTO" } });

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
            float measureResult = printRobot.RpRobotInterface.ReadVarFloat($"R[100]");
            this.LogDebug($"读取R[100]型材测量结果={measureResult:F2}");

            this.LogInfo("完成型材对比。MeasurePrintProfileSize。");

            return ActivityResult.Completed;
        }

        public async Task<ActivityResult> FindProfilePosition()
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

        public async Task<ActivityResult> FindProfilePosition2()
        {
            this.LogInfo("开始寻找端面。FindProfilePosition。");
            if (null == Nest)
            {
                this.LogError("没加载喷码Nest");
                this.LogInfo("完成寻找端面。FindProfilePosition。");
                return ActivityResult.Failed;
            }
            var nest = Nest;
            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_FIND_PROFILE_POS";
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL A_END_FACE_CALCULATION_AUTO" } });

            Robim.Data.Process.ActionResult ret = await Task.FromResult(Executor.DoProcess(scriptProcess, "spray_robot", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                this.LogError($"机械臂执行失败：{ret.Ret}");
                this.LogInfo("完成寻找端面。FindProfilePosition。");
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            this.LogInfo("等待点喷码寻找端面后处理执行完成 ...");
            var wr = await printRobot.WaitForScriptFinish(CancellationToken);
            if (Device.Robot.Robot.WaitResult.Ok != wr)
            {
                this.LogError($"等待机械臂执行失败：{wr}");
                this.LogInfo("完成寻找端面。FindProfilePosition。");
                return ActivityResult.Failed;
            }

            this.LogDebug($"开始读取R[101]");
            float measureResult = printRobot.RpRobotInterface.ReadVarFloat($"R[101]");
            this.LogDebug($"读取R[101]型材端面测量差={measureResult:F2}");

            this.LogInfo("完成寻找端面。FindProfilePosition。");

            return ActivityResult.Completed;
        }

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

            if(procAction is not null)
            {
                procAction(scriptProcess);
            }

            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL {postScriptName}" } });

            Robim.Data.Process.ActionResult ret = await Task.FromResult(Executor.DoProcess(scriptProcess, "spray_robot", CancellationToken));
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

        public async Task<ActivityResult> PiceWorkpiece(NestContext activityContext)
        {
            return await CallPostScript("小车抓取工件", "RP_PICK_WORKPIECE", "A_AUTO_PICK_WORKPIECE", null, "robot");
        }

        public async Task<ActivityResult> PushWorkpiece(NestContext activityContext)
        {
            return await CallPostScript("小车型材推料", "RP_PUSH_WORKPIECE", "A_AUTO_PUSH_WORK", null, "robot");
        }


        public async Task<ActivityResult> PrintQRCode(int partIndex = -1)
        {
            if (null == CurPart)
            {
                this.LogError("没加载喷码Nest");
                this.LogInfo($"完成零件[{partIndex + 1}]喷码。PrintQRCode。");
                return ActivityResult.Failed;
            }

            var nest = Nest;
            var part = CurPart;
            this.LogDebug($"当前零件索引={partIndex + 1}, serial_number={CurPart.SerialNumber}");
            string timeString = DateTime.Now.ToString("yyMMddHHmm");
            string sprayStr = $"@PrintData|1.zhl@TXT1/|{part.ProjectNumber}-{part.SegmentNumber}-{part.SerialNumber},QR1/|{part.ProjectNumber}-{part.SegmentNumber}-{part.SerialNumber},TXT2/|Dest:{part.WorkingLacation},TXT3/|Dev:QGJ01,TXT4/|Time:{timeString}";
            var printer = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            printer.ClearBuffer();
            printer.SendCmd(sprayStr);

            var aRet = await CallPostScript($"零件[{partIndex + 1}]喷码", "RP_PRINT_QRCODE", "A_INKJET_AUTO",
            (Robim.Data.Process.Process scriptProcess) =>
            {
                this.LogDebug($"开始读取R[101]");
                float measureResult = printRobot.RpRobotInterface.ReadVarFloat($"R[101]");
                this.LogDebug($"读取R[101]型材端面测量差={measureResult:F2}");


                //R[53]:喷码位喷码轴值=460+喷码位置-R[101]
                //R[50]:型材面板投影
                //R[51]:型材腹板投影
                //R[52]:型材总投影
                //R[54]:喷码X
                //R[55]:喷码Y(取负值）
                //R[56]:喷码Z
                //R[57]:型材角度
                float originPos = Config.InjetPrinterExtAxisOrigin;
                this.LogInfo($"喷码机器人外部轴原点为: {originPos:F2}");
                AddSetVar(scriptProcess, 53, (float)(originPos + part.TagPose.Position.X + measureResult), "喷码位喷码轴值=460+喷码位置-R[101]");
                AddSetVar(scriptProcess, 50, (float)nest.Profile.FlangeProjectionWidth, "型材面板投影");
                AddSetVar(scriptProcess, 51, (float)nest.Profile.WebProjectionWidth, "型材腹板投影");
                AddSetVar(scriptProcess, 52, (float)(nest.Profile.FlangeProjectionWidth + nest.Profile.WebProjectionWidth), "型材总投影");
                AddSetVar(scriptProcess, 54, (float)part.TagPose.Position.X, "喷码X");
                AddSetVar(scriptProcess, 55, (float)-part.TagPose.Position.Y, "喷码Y(取负值）");
                AddSetVar(scriptProcess, 56, (float)part.TagPose.Position.Z, "喷码Z");
                AddSetVar(scriptProcess, 57, (float)60, "型材角度");
            });

            if (!aRet.IsCompleted)
            {
                return aRet;
            }

            return ActivityResult.Completed;
        }

        public async Task<ActivityResult> PrintQRCode2(int partIndex = -1)
        {
            if(partIndex < 0)
            {
                partIndex = this.CurPartIndex;
            }
            this.LogInfo($"开始零件[{partIndex + 1}]喷码。PrintQRCode。");
            if (null == CurPart)
            {
                this.LogError("没加载喷码Nest");
                this.LogInfo($"完成零件[{partIndex + 1}]喷码。PrintQRCode。");
                return ActivityResult.Failed;
            }
            var nest = Nest;
            var part = CurPart;
            this.LogDebug($"当前零件索引={partIndex+1}, serial_number={CurPart.SerialNumber}");

            string timeString = DateTime.Now.ToString("yyMMddHHmm");
            string sprayStr = $"@PrintData|1.zhl@TXT1/|{part.ProjectNumber}-{part.SegmentNumber}-{part.SerialNumber},QR1/|{part.ProjectNumber}-{part.SegmentNumber}-{part.SerialNumber},TXT2/|Dest:{part.WorkingLacation},TXT3/|Dev:QGJ01,TXT4/|Time:{timeString}";
            var printer = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
            printer.ClearBuffer();
            printer.SendCmd(sprayStr);
            //printer.StartPrint();

            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_PRINT_QRCODE";
            
            this.LogDebug($"开始读取R[101]");
            float measureResult = printRobot.RpRobotInterface.ReadVarFloat($"R[101]");
            this.LogDebug($"读取R[101]型材端面测量差={measureResult:F2}");


            //R[53]:喷码位喷码轴值=460+喷码位置-R[101]
            //R[50]:型材面板投影
            //R[51]:型材腹板投影
            //R[52]:型材总投影
            //R[54]:喷码X
            //R[55]:喷码Y(取负值）
            //R[56]:喷码Z
            //R[57]:型材角度
            float originPos = Config.InjetPrinterExtAxisOrigin;
            this.LogInfo($"喷码机器人外部轴原点为: {originPos:F2}");
            AddSetVar(scriptProcess, 53, (float)(originPos + part.TagPose.Position.X + measureResult), "喷码位喷码轴值=460+喷码位置-R[101]");
            AddSetVar(scriptProcess,50, (float)nest.Profile.FlangeProjectionWidth, "型材面板投影");
            AddSetVar(scriptProcess,51, (float)nest.Profile.WebProjectionWidth, "型材腹板投影");
            AddSetVar(scriptProcess,52, (float)(nest.Profile.FlangeProjectionWidth + nest.Profile.WebProjectionWidth), "型材总投影");
            AddSetVar(scriptProcess,54, (float)part.TagPose.Position.X, "喷码X");
            AddSetVar(scriptProcess,55, (float)-part.TagPose.Position.Y, "喷码Y(取负值）");
            AddSetVar(scriptProcess,56, (float)part.TagPose.Position.Z, "喷码Z");
            AddSetVar(scriptProcess,57, (float)60, "型材角度");

            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL A_INKJET_AUTO" } });

            Robim.Data.Process.ActionResult ret = await Task.FromResult(Executor.DoProcess(scriptProcess, "spray_robot", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                this.LogError($"机械臂执行失败：{ret.Ret}");
                this.LogInfo($"完成零件[{partIndex + 1}]喷码。PrintQRCode。");
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            this.LogInfo($"等待点零件{partIndex}喷码后处理执行完成 ...");
            var wr = await printRobot.WaitForScriptFinish(CancellationToken);
            if (Device.Robot.Robot.WaitResult.Ok != wr)
            {
                this.LogError($"等待机械臂执行失败：{wr}");
                this.LogInfo($"完成零件[{partIndex + 1}]喷码。PrintQRCode。");
                return ActivityResult.Failed;
            }

            //printer.StopPrint();

            this.LogInfo($"完成零件[{partIndex + 1}]喷码。PrintQRCode。");

            return ActivityResult.Completed;
        }

        public async Task<ActivityResult> RobotGoHome()
        {
            return await CallPostScript("喷码回Home", "RP_ROBOT_GO_HOME", "A_HOME_ALL");
        }
        

        public async Task<ActivityResult> RobotGoHome2() 
        {
            var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_ROBOT_GO_HOME";
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL A_HOME_ALL" } });

            Robim.Data.Process.ActionResult ret = await Task.FromResult(Executor.DoProcess(scriptProcess, "spray_robot", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                this.LogError($"回Home失败：{ret.Ret}");
                return ActivityResult.Failed;
            }
            var wr = await printRobot.WaitForScriptFinish(CancellationToken);
            return ActivityResult.Completed;
        }
        #endregion EventHandler

    }
}
