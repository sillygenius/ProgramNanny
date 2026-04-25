using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Device.Core.Robot.ArmScript.Act.Fanuc;
using Robim.Execution.Workflow;
using RP.Log;
using static Robim.Device.PLC.ProfilePLC;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.ZhongYuan_b
{
    /// <summary>
    /// Nest加工流程
    /// </summary>
    public class NestUnloadWorkflow : NestWorklowBase
    {
        #region Properties
        protected Robim.Device.PLC.PlcHostService UnloadService = new Robim.Device.PLC.PlcHostService();

        public NestWorkflow NestWorkflow { get; set; }
        #endregion  Properties


        #region Constructor
        /// <summary>
        /// NestUnloadWorkflow 构造函数
        /// </summary>
        public NestUnloadWorkflow(NestWorkflow nestWorklow)
            : base()
        {
            NestWorkflow = nestWorklow;
        }

        public override void Initialize()
        {
            base.Initialize();

            DeviceManager = NestWorkflow.DeviceManager;
            Executor = NestWorkflow.Executor;
            CuttingProcessClient = NestWorkflow.CuttingProcessClient;

            // 初始化下料服务
            var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            UnloadService.Init(ZYB_NodeID_出料控制字节, ZYB_NodeID_出料上位机状态字节, plc, OnUnloadCmd, OnBeforeUnloadCmdAck);
        }

        //public override bool Init(Robim.Data.Device.ProductionLineInfo productionLineInfo = null)
        //{
        //    var ret = base.Init(productionLineInfo);

        //    // 初始化下料服务
        //    var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
        //    UnloadService.Init(ZYB_NodeID_出料控制字节, ZYB_NodeID_出料上位机状态字节, plc, OnUnloadCmd);

        //    return ret;
        //}

        #endregion  Constructor


        /// <summary>
        /// 切换零件
        /// </summary>
        /// <param name="partIndex"></param>
        /// <returns></returns>
        public async Task<ActivityResult> SwitchPart(int partIndex)
        {
            try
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
            }
            catch (Exception ex)
            {
                this.LogError($"切换零件{partIndex + 1}失败。{ex.Message}");
                return ActivityResult.Failed;
            }
            finally
            {
            }

            return ActivityResult.Completed;
        }

        /// <summary>
        /// 写零件下料信息到plc
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> WriteUnloadPartToPlc(int partIndex)
        {
            ActionResult ret = new ActionResult { Ret = ErrorCode.Ok };
            //当前Nest是否是工单最后一个Nest
            var isLastNestAndPart = Nest.IsLastNest && IsLastPart;
            var plc = Executor.DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            if (plc != null)
            {
                bool retTemp = false;
                this.LogInfo($"零件切割完成，准备把零件信息写入PLC");
                var plcNest = NestWorkflow.GetNestInfoToPlc(Nest);
                retTemp = plc.WriteBlankPartDataToPlc(plcNest, partIndex, isLastNestAndPart);
                if (retTemp == true)
                {
                    this.LogInfo($"零件切割完成，零件信息写入PLC完成");
                }
                else
                {
                    ret = new ActionResult { Ret = ErrorCode.Error, Info = $"零件信息写入PLC失败" };
                }
            }
            else
            {
                ret = new ActionResult { Ret = ErrorCode.Error, Info = $"零件下料，plc设备为null" };
            }
            return ToActivityResult(ret);
        }

        /// <summary>
        /// 这里给PLC写余料(废料)下料信息
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        public async Task<ActivityResult> WriteUnloadProfileToPlc(Nest? nest = null)
        {
            nest ??= Nest;
            ActionResult ret = new ActionResult { Ret = ErrorCode.Ok };

            var plc = Executor.DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            if (plc != null)
            {
                bool retTemp = false;
                this.LogInfo($"开始把型材下料信息写入PLC");
                var plcNest = NestWorkflow.GetNestInfoToPlc(nest);
                retTemp = plc.WriteBlankProfileDataToPlc(plcNest);
                if (retTemp == true)
                {
                    this.LogInfo($"型材下料信息写入PLC完成");
                }
                else
                {
                    ret = new ActionResult { Ret = ErrorCode.Error, Info = $"型材下料信息写入PLC失败！" };
                }
            }
            else
            {
                ret = new ActionResult { Ret = ErrorCode.Error, Info = $"型材下料，plc设备为null" };
            }

            return await Task.FromResult(ToActivityResult(ret));
        }

        /// <summary>
        /// 零件下料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> UnloadPart(Part part, int partIndex)
        {
            log.Info($"start -----------------零件[{partIndex + 1}]下料. PartId:{part.Id},");
            // 不脱手的，最后一个宏，机器人回home，小车再回home，再下料

            // 触发零件线体节拍切割完成消息
            NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ProductionLineEvent.EndCutting);

            // WebCam消息
            NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ActivityEvent.AllCompleted);

            // 触发零件开始下料消息
            NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ProductionLineEvent.StartUnloading);


            //Macro macro = activityContext.Data;
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_PART_UNLOAD";
            //Robim.Data.Process.Process macroProcess = WorkProcess;
            Robim.Data.Process.Process macroProcess = MacroWorkflow.GetWorkProcess(part.LeftMacro);
            //推料值
            float pushVal = MacroWorkflow.ExtractMacroMaxPushVal(macroProcess, 0);
            //零件左端值
            //float partLeftOriginDis = pushVal + profileRestLen;
            //同步执行零件出料
            //bool unloadPart = false;

            ActivityResult aret = ActivityResult.Completed;
            float partlen = part.Length;
            string partName = partIndex >= 0 ? $"{partIndex + 1}" : "";
            // 余料长度
            float restLen = NestWorkflow.MacroWorkflow.GetRemnantLength(NestWorkflow.Nest);
            aret = await NestWorkflow.CallPostScript($"零件[{partName}]出料", "RP_PART_UNLOAD", "",
                    (Robim.Data.Process.Process scriptProcess) =>
                    {
                        var nest = Nest;
                        AddSetVar(scriptProcess, 120, 0, "");
                        //AddSetVar(scriptProcess, 125, IsLastPart ? 1 : 0, "是否最后一个零件");
                        AddSetVar(scriptProcess, 141, partlen, "零件长度");
                        //AddSetVar(scriptProcess, 142, restLen, "余料长度");
                        AddSetVar(scriptProcess, 109, NestWorkflow.IsLastMacro ? 1 : 0, "是否是最后一个宏");
                        AddCustomCommand(scriptProcess, "  WAIT((R[164]=0) AND (R[167]=0))");
                        AddSetVar(scriptProcess, 167, 1, "");
                        AddSetVar(scriptProcess, 147, this.NestWorkflow.MacroWorkflow.GetShortPartBinNumAsync(part).Result, $"流向[{part.BlockCode}]短料框编号");
                        AddCustomCommand(scriptProcess, "  RUN A_Job_Transfer");
                    }, "robot");

            //Sleep();

            //当前Nest是否是工单最后一个Nest
            var isLastNestAndPart = this.NestWorkflow.Nest.IsLastNest && NestWorkflow.IsLastPart;

            //Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            if (!aret.IsCompleted)
            {
                return aret;
            }
            // TODO: 这里给PLC写零件下料信息
            // ！！！不写余料信息，只在切割倒数第二个零件前写！！！
            //aret = await WriteUnloadPartToPlc(partIndex);
            var cutNestId = NestWorkflow.Nest?.Id;
            if(unloadNestId != cutNestId)
            {
                log.Warn($"下料型材为{Nest.No},id={Nest.Id},切割型材为{NestWorkflow.Nest?.No},id={NestWorkflow.Nest?.Id}，为了节拍优化出料没完成，下一根型材就上来了👍。");
            }

            // 如果是最后一个零件
            if (IsLastPart)
            {
                var lenType = NestWorkflow.GetWorkpieceLengthType(restLen, true);
                if (lenType == WorkpieceLengthType.WorkpieceLengthScrap)  // 废料
                {
                    this.LogInfo($"余料为废料不需要下料，余料长度:{restLen:F2}.整根型材加工完成。");
                    NestWorkflow.State = ActivityState.AllCompleted;
                    // TODO: 这里如果切割Nest和下料Nest不是同一个，会有bug，日后要独立一个切割Workflow
                    NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
                }
            }
            this.LogInfo($"End 零件下料--------------. {aret}");
            return aret;

        }


        /// <summary>
        /// 型材下料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> UnloadProfile()
        {
            this.LogInfo($"Start -----------------------型材下料NestId:{Nest.Id}");
            //零件
            Part part = Nest.Parts.Last();
            Macro macro = part.LeftMacro;
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_PROFILE_UNLOAD";
            Robim.Data.Process.Process macroProcess = MacroWorkflow.GetWorkProcess(macro);

            //余料长度
            //float profileRestLen = CalcProfileRestLen(NestWorkflow.Nest, partIdx);
            //推料值
            float pushVal = MacroWorkflow.ExtractMacroMaxPushVal(macroProcess, 0);
            //同步执行零件出料
            bool unloadProfile = false;

            float partlen = part.Length;
            bool partTranslate = true;
            //型材下料

            float restLen = NestWorkflow.ProfileRestLength;
            //角钢工艺的边距、零件间隔和套料不一致，这里通过宏路径的计算余料长度
            //计算宏轮廓的X范围
            float[]? countorRange = MacroWorkflow.MacroCountorRange(macro, true);
            if (countorRange != null)
            {
                restLen = countorRange[0];
                this.LogInfo($"型材下料zyb,根据宏路径计算余料，宏路径X范围:({countorRange[0]},{countorRange[1]})");
            }
            unloadProfile = NestWorkflow.MacroWorkflow.CarCutEdgeDistanceSafe(macro) ?? false;
            this.LogInfo($"型材下料zyb,余料长度:{restLen},是否下料：{unloadProfile}");
            if (unloadProfile)
            {
                //保证后处理中和PLC中的余料长度一致
                NestWorkflow.Nest.Profile.UsedLength = NestWorkflow.Nest.Profile.ActualLength - restLen;
                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process()
                {
                    ExecuteSrc = new RDP.ProcExecuteSrc()
                    {
                        Src = new RDP.SrcFile()
                        {
                            Name = scriptProcess.ProcessSequence.Name,
                            Content = new ProfileCutNestDischargeScript()
                            {
                                ProgName = scriptProcess.ProcessSequence.Name,
                                ProfileRestLen = restLen,
                                //等零件下料完成
                                //WaitPartDischarge = partTranslate
                            }.Print().ToString()
                        }
                    }
                });
                unloadProfile = true;
            }


            Robim.Data.Process.ActionResult ret;
            ActivityResult ar = ActivityResult.Completed;
            if (unloadProfile)
            {
                ret = await Task.FromResult(Executor.DoProcess(scriptProcess, "", CancellationToken));
                if (ret.Ret != ErrorCode.Ok)
                {
                    return ToActivityResult(ret);
                }
                //等待型材下料后处理执行完成
                //await NestWorkflow.Executor.CutRobot.WaitForScriptFinish(CancellationToken);
                await Task.Delay(500);
                // 等待余料（型材）下料完成
                if(!await WaitForUnloadCompleted(false))
                {
                    log.Error($"等待下料结束出错。");
                    ar = ActivityResult.Failed;
                    return ar;
                }

                // TODO: 这里给PLC写余料(废料)下料信息
                // ！！！不写余料信息，只在切割倒数第二个零件前写！！！
                //var aret = await WriteUnloadProfileToPlc();
                //if (!aret.IsCompleted)
                //{
                //    ret = ToActionResult(aret);
                //}

                this.LogInfo($"End 型材下料zyb-----------------------. {ret}");
                ar = ToActivityResult(ret);
            }
            else
            {
                this.LogInfo($"End 型材下料zyb-不需要下料-----------------------");
            }

            // 型材加工结束
            NestWorkflow.State = ActivityState.AllCompleted;
            NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
            ar.Tags.Add("no_wait");
            return ar;
        }


        #region EventHandler


        int unloadPartIdx = -1;
        byte unloadParam = 0;
        string unloadNestId = "";
        protected async Task<int> OnBeforeUnloadCmdAck(int cmd)
        {
            unloadPartIdx = await UnloadService.ReadValueAsync<Int16>(ZYB_NodeID_出料工位零件索引);
            unloadParam = await UnloadService.ReadValueAsync<Byte>(ZYB_NodeID_出料参数字节);
            unloadNestId = await UnloadService.ReadValueAsync<string>(ZYB_NodeID_出料工位型材ID);
            this.LogInfo($"读取到[出料工位零件索引]={unloadPartIdx},[出料参数字节]={unloadParam}, [出料工位型材ID]={unloadNestId}。");
            return 0;
        }

        /// <summary>
        /// 检查并获取Nest
        /// </summary>
        /// <returns></returns>
        bool CheckNest(string nestId)
        {
            if (Nest?.Id == nestId)
                return true;

            if(NestWorkflow.Nest?.Id == nestId)
            {
                Nest = NestWorkflow.Nest;
                log.Info($"使用NestWorkflow.Nest");
                return true;
            }
            else
            {
                var newNest = GetNestAsync(nestId).GetAwaiter().GetResult();
                if (newNest == null)
                {
                    log.Error($"获取Nest.Id= {nestId} 失败。");
                    return false;
                }
                else
                {
                    Nest = newNest;
                    log.Info($"使用GetNestAsync获取的Nest.Id= {nestId}。");
                    return true;
                }
            }

            return false;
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
                ret = await SwitchPart(partIdx - 1);
                if (!IsSimulationMode)
                {
                    if(!CheckNest(unloadNestId))
                    {
                        this.LogError($"Nest.Id={unloadNestId} 不存在，无法执行零件出料。");
                        status = 上位机切割状态字节_Value.零件出料失败;
                        return (int)status;
                    }
                    //ret = await MacroWorkflow.RunAsync(Actions.UnloadPart);
                    ret = await UnloadPart(CurPart, CurPartIndex);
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
                this.LogInfo($"执行型材余料出料。");
                ret = await SwitchPart(partIdx - 1);
                if (!IsSimulationMode)
                {
                    if (!CheckNest(unloadNestId))
                    {
                        this.LogError($"Nest.Id={unloadNestId} 不存在，无法执行型材余料出料。");
                        status = 上位机切割状态字节_Value.型材出料失败;
                        return (int)status;
                    }
                    //ret = await MacroWorkflow.RunAsync(Actions.UnloadProfile);
                    ret = await UnloadProfile();
                    //await WaitForRobotFinish(ret, false);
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

            // 写入后处理正在执行状态
            var bret = await UnloadService.WriteStatusByteAsync((byte)上位机切割状态字节_Value.正在执行后处理);
            if(!bret)
            {
                status = 上位机切割状态字节_Value.执行错误;
                return (int)status;
            }

            if (ret.Tags.Contains("no_wait"))
            {
                log.Info($"下料命令执行完成，但不需要等待出料完成，直接返回状态。");
                return (int)status;
            }
            else
            {
                log.Info($"下料命令执行完成，等待机械臂出料完成。");
            }

            // 1   零件出料
            // 2   余料出料
            // 等待出料完成
            var waitRet = await WaitForUnloadCompleted(1 == param);

            if (!waitRet)
            {
                this.LogError($"等待机械臂出料完成失败。");
                status = (1 == param) ?  上位机切割状态字节_Value.零件出料失败 : 上位机切割状态字节_Value.型材出料失败;
                return (int)status;
            }
            log.Info($"等待机械臂出料完成。");

            //return (int)Device.PLC.PlcHostService.状态字节_Value.执行完成;
            return (int)status;
        }

        /// <summary>
        /// 等待机械臂出料完成
        /// </summary>
        /// <param name="isPartUnload">true表示零件下料， false表示余料(型材)下料</param>
        /// <returns></returns>
        /// <exception cref="Exception"></exception>
        public async Task<bool> WaitForUnloadCompleted(bool isPartUnload)
        {
            // 等待机械臂执行完成
            // R130=1 AND R146=3 表示出料完成
            // R130=0 表示出料未完成
            // R161=10 表示出料异常,上位机写入20表示状态确认

            // ------- 2025-06-17 修改 ------ //
            // https://applink.feishu.cn/client/message/link/open?token=AmbhLq28iAACaFEtAxRAgAE%3D
            // 为了对应之前沟通的逻辑这样来区分
            // 1、零件出料（异常：R161 = 10）、（完成：R130 = 1 AND R146 = 3）
            // 2、型材出料(异常：R160 = 10）、（完成：R131 = 1 AND R154 = 3）
            // 4、其他（异常：R160 = 10）、（完成：R160 = 100 - 0）

            var robot = Executor.CutRobot;

            string statusVar = isPartUnload ? "R[161]" : "R[160]";
            string waitVar1 = isPartUnload ? "R[130]" : "R[131]";
            string waitVar2 = isPartUnload ? "R[146]" : "R[154]";
            string actionName = isPartUnload ? "零件出料" : "型材出料";

            //int r130 = 0;
            //int r146 = 0;
            //int r161 = 0;
            int statusValue = 0;
            int waitValue1 = 0;
            int waitValue2 = 0;

            //执行之前先清0
            //robot.RpRobotInterface.WriteVar("R[161]", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            robot.RpRobotInterface.WriteVar(statusVar, "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);

            var waitRet = await UnloadService.WaitForConditionAsync(
                async () =>
                {
                    while (true)
                    {
                        //r130 = robot.RpRobotInterface.ReadVarInt("R[130]");
                        //r146 = robot.RpRobotInterface.ReadVarInt("R[146]");
                        //r161 = robot.RpRobotInterface.ReadVarInt("R[161]");
                        statusValue = robot.RpRobotInterface.ReadVarInt(statusVar);
                        waitValue1 = robot.RpRobotInterface.ReadVarInt(waitVar1);
                        waitValue2 = robot.RpRobotInterface.ReadVarInt(waitVar2);
                        if (10 == statusValue)
                        {
                            this.LogError($"机械臂{actionName}异常，{statusVar}={statusValue},{waitVar1}={waitValue1},{waitVar2}={waitValue2},写入{statusVar}=20表示收到10的反馈。");
                            var ret2 = robot.RpRobotInterface.WriteVar(statusVar, "20", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
                            throw new Exception($"机械臂{actionName}异常，{statusVar}={statusValue},{waitVar1}={waitValue1},{waitVar2}={waitValue2}。");
                        }
                        //Logger.Info($"等待R[146] = 3;当前值：{r146},R[130] = 1, 当前值：{r130}");
                        if (waitValue1 == 1 && waitValue2 == 3)
                        {
                            break;
                        }
                        await Task.Delay(300);
                    }
                    return await Task.FromResult(statusValue);
                },
                async (int x) => await Task.FromResult((waitValue1 == 1) && (waitValue2 == 3)),
                cancellationToken: CancellationToken
            );

            if(waitRet)
            {
                log.Info($"机械臂{actionName}成功。{statusVar}={statusValue},{waitVar1}={waitValue1},{waitVar2}={waitValue2}。");
            }
            else
            {
                log.Error($"机械臂{actionName}失败！{statusVar}={statusValue},{waitVar1}={waitValue1},{waitVar2}={waitValue2}。");
            }

            return waitRet;
        }

        #endregion EventHandler

    }
}
