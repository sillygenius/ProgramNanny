using Assimp;
using Opc.Ua;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device.Core.Robot.ArmScript.Act.Fanuc;
using Robim.Device.Robot.ArmScript.Act.Fanuc;
using Robim.Execution.Workflow;
using RP.Log;
using static Robim.Device.PLC.ProfilePLC;
using RDP = Robim.Data.Process;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Robim.Execution.ProfileCutting.ZhongYuan_b
{
    public class MacroWorkflow : Robim.Execution.ProfileCutting.MacroWorkflow
    {
        /// <summary>
        /// 脱手宏推料阈值
        /// </summary>
        //public override double RELEASE_HAND_PUSH_VAL => 300;

        /// <summary>
        /// 出料水平阈值
        /// </summary>
        //public override double[] OUT_ROLLER_HORIZONTAL_DIS_ARR => new double[] { 1201, 1201 + 80 };
        /// <summary>
        /// 出料垂直阈值 
        /// </summary>
        //public override double[] OUT_ROLLER_VERTICAL_DIS_ARR => new double[] { 1277.345, 1277.345+80 };

        /// <summary>
        /// 小车超过进料压辊阈值
        /// </summary>
        //public double CAR_OVER_IN_ROLLER_THRESHOD = 300;

        /// <summary>
        /// 小车和宏的安全距离阈值
        /// </summary>
        //public double CAR_MACRO_SAFE_DISTANCE_THRESHOD = 500;


        /// <summary>
        /// 当robot执行出错的时候，上位机是否报告给plc上位机执行出错。
        /// 目前是新能要求：不要报告
        /// 中远B的要求是：要报告
        /// </summary>
        public override bool EnableReportErrorToPlcWhenRobotFails { get; set; } = true;

        public MacroWorkflow(MacroContext macroContext, PartWorkflow partWorkflow) : base(macroContext, partWorkflow)
        {
        }

        /// <summary>
        /// 是否是脱手宏，判断小车是否超过进料垂直压辊
        /// </summary>
        /// <returns></returns>
        public override bool IsUnclamped()
        {
            //bool carOverInVerticalRoller = CarOverInVerticalRoller(Macro, null) ?? false;
            //this.LogInfo($"是否是脱手宏zyb:{carOverInVerticalRoller}");
            //return carOverInVerticalRoller;
            return IsUnclamped(Macro);
        }

        public override bool IsUnclamped(Macro macro)
        {
            if (macro == null) return false;
            bool carOverInVerticalRoller = CarOverInVerticalRoller(macro, null) ?? false;
            this.LogInfo($"是否是脱手宏zyb:{carOverInVerticalRoller},macroNo:{macro.SerialNumber}, macroId:{macro.Id}");
            return carOverInVerticalRoller;
        }

        /// <summary>
        /// 小车是否超过进料垂直压辊
        /// </summary>
        /// <returns></returns>
        protected override bool? CarOverInVerticalRoller(Macro macro, int? cutIndex)
        {
            //最大推料值
            double maxPushVaule;
            if (cutIndex == null)
            {
                maxPushVaule = ExtractMacroMaxPushVal(GetWorkProcess(macro), 0);
            }
            else
            {
                maxPushVaule = MacroCutExtRange(macro, (int)cutIndex, 0)[1];
            }
            bool b = maxPushVaule >= NestWorkflow.LocalConfig.CarOverInRollerThreshod;
            if (maxPushVaule >= NestWorkflow.LocalConfig.CarOverInRollerThreshod)
            {
                this.LogInfo($"第{cutIndex + 1}刀，小车{maxPushVaule}超进料压辊({NestWorkflow.LocalConfig.CarOverInRollerThreshod})");
            }
            return b;
        }

        /// <summary>
        /// 小车夹爪和宏的距离是否安全
        /// </summary>
        /// <returns></returns>
        public override bool? CarCutEdgeDistanceSafe(Macro macro)
        {
            if (null == macro)
                return null;

            //计算宏轮廓的X范围
            float[]? countorRange = MacroCountorRange(macro, true);
            if (countorRange == null)
            {
                this.LogInfo("提取的宏轮廓为空，默认小车和宏的距离安全");
                return true;
            }
            if (countorRange[0] <= NestWorkflow.LocalConfig.CarMacroSafeDistanceThreshod)
            {
                this.LogInfo($"小车和宏的距离不安全,宏范围：{countorRange[0]},{countorRange[1]},阈值：{NestWorkflow.LocalConfig.CarMacroSafeDistanceThreshod}, 宏:{Macro.SerialNumber},宏id:{Macro.Id}");
                return false;
            }
            return true;
        }

        public override bool? CarCutEdgeDistanceSafe(Macro macro, int cutIndex)
        {
            if (null == macro)
                return null;

            //计算宏轮廓的X范围
            float[]? countorRange = MacroCountorRange(macro, true, cutIndex);
            if (countorRange == null)
            {
                this.LogInfo("提取的宏轮廓为空2，默认小车和宏的距离安全");
                return true;
            }
            if (countorRange[0] <= NestWorkflow.LocalConfig.CarMacroSafeDistanceThreshod)
            {
                this.LogInfo($"小车和宏的距离不安全2,第{cutIndex}刀，宏范围：{countorRange[0]},{countorRange[1]},阈值：{NestWorkflow.LocalConfig.CarMacroSafeDistanceThreshod}, 宏:{Macro.SerialNumber},宏id:{Macro.Id}");
                return false;
            }
            return true;
        }

        protected override ProfileCutPushScript GeneratePushScript(MacroContext activityContext, int? cutIndex)
        {
            Macro preMacro = PartWorkflow.GetMacro(PartWorkflow.CurMacroIndex - 1);
            ProfileCutPushScript profileCutPushScript = base.GeneratePushScript(activityContext, cutIndex);
            //等待零件出料完成信号
            profileCutPushScript.WaitPartTrslateSignalDiCondition = profileCutPushScript.WaitPartTrslateSignal;
            //小车是否超进料压辊
            bool? carOverInVerticalRoller = CarOverInVerticalRoller(Macro, cutIndex);
            //小车夹爪和宏的距离是否安全
            bool? carSafe = CarCutEdgeDistanceSafe(Macro);
            profileCutPushScript.CarSafe = carSafe;
            //上一个宏的切割方式
            CutType preCutType = CutType.CarClamp;
            //存在上一个宏 & 当前宏的小车不安全
            if (preMacro != null)
            {
                //上一个宏小车是否超压辊
                bool? preCarOverInVerticalRoller = CarOverInVerticalRoller(preMacro, null);
                if (preCarOverInVerticalRoller == true)
                {
                    //上一个宏小车超压辊
                    //上一个宏和小车的距离是否安全
                    bool? preCarSafe = CarCutEdgeDistanceSafe(preMacro);
                    if (preCarSafe == true)
                    {
                        preCutType = CutType.CarClamp;
                    }
                    else
                    {
                        preCutType = CutType.CarUnClamp;
                    }
                }
                else
                {
                    //上一个宏小车不超压辊
                    preCutType = CutType.CarClamp;
                }
                profileCutPushScript.PreCutType = preCutType;
            }
            profileCutPushScript.PreCutType = preCutType;
            //当前推料轴值
            float pushAxisVal = ExtractMacroPreparePushVal(GetWorkProcess(Macro), 0);
            //上一个宏的推料轴值
            float? prePushAxisVal;
            if (preMacro != null)
            {
                prePushAxisVal = ExtractMacroPreparePushVal(GetWorkProcess(preMacro), 0);
                profileCutPushScript.PrePushVal = prePushAxisVal;
            }

            return profileCutPushScript;
        }

        protected override RDP.Process CreatePostPushRollerControlScript(MacroContext activityContext, int? cutIndex)
        {
            this.LogInfo($"Start 生成推料后压辊控制处理..MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            int inVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
            int inHorizontalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
            int outVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
            int outHorizontalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
            //零件左端头的最近点X
            float profileRestLen = CalcPartLeftProfileDis(NestWorkflow.Nest, activityContext.Data, true);
            //初始推料值
            float pushVal = ExtractMacroPreparePushVal(WorkProcess, 0);
            //零件左端值
            float partLeftOriginDis = pushVal + profileRestLen;
            //零件左端超出料压辊值
            float partOverRollerVal = partLeftOriginDis - NestWorkflow.LocalConfig.OutVerticalRollerPosUpper;
            this.LogInfo($"推料后压辊控制，零件左端超出料压辊值：{partOverRollerVal}, 阈值：{NestWorkflow.LocalConfig.CloseOutVerticalRollerThreshod}, 零件左端最近点X(相对小车零点):{partLeftOriginDis:F3}, 零件左端最近点X：{profileRestLen:F3}, 初始推料值：{pushVal:F3}, " +
                $"水平压辊位置：{NestWorkflow.LocalConfig.OutHorizontalRollerPosLower},{NestWorkflow.LocalConfig.OutHorizontalRollerPosUppper}，垂直压辊位置：{NestWorkflow.LocalConfig.OutVerticalRollerPosLower},{NestWorkflow.LocalConfig.OutVerticalRollerPosUpper}");
            //零件左端是否超过出料水平压辊
            if (partOverRollerVal >= NestWorkflow.LocalConfig.CloseOutVerticalRollerThreshod)
            {
                //水平压辊是否干涉
                outHorizontalSignal = RollerIntersectMacro(activityContext.Data, new double[] { NestWorkflow.LocalConfig.OutHorizontalRollerPosLower, NestWorkflow.LocalConfig.OutHorizontalRollerPosUppper }) ?
                    ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
            }
            else
            {
                outHorizontalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
            }
            //零件左端是否超过出料垂直压辊
            if (partLeftOriginDis > NestWorkflow.LocalConfig.OutVerticalRollerPosUpper)
            {
                //outVerticalSignal = ProfilePostPushRollerControlScript.CloseSignalVal;
                //垂直压辊是否干涉
                outVerticalSignal = RollerIntersectMacro(activityContext.Data, new double[] { NestWorkflow.LocalConfig.OutVerticalRollerPosLower, NestWorkflow.LocalConfig.OutVerticalRollerPosUpper }) ?
                    ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
            }
            else
            {
                outVerticalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
            }
            //是否是脱手宏
            //bool isReleaseHandMacro = IsUnclamped();
            //if (isReleaseHandMacro)
            //{
            //    //脱手宏，开进料垂直、水平压辊
            //    inVerticalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
            //    inHorizontalSignal = ProfilePostPushRollerControlScript.OpenSignalVal;
            //}

            //小车是否超进料压辊
            bool? carOverInRoller = CarOverInVerticalRoller(Macro, cutIndex);
            if (carOverInRoller != null)
            {
                inVerticalSignal = carOverInRoller == true ? ProfilePostPushRollerControlScript.OpenSignalVal : ProfilePostPushRollerControlScript.CloseSignalVal;
                inHorizontalSignal = inVerticalSignal;
                this.LogInfo($"推料后压辊控制，小车超进料压辊：{carOverInRoller}, MacroId:{activityContext.Data.Id}");
            }
            //是否联动
            bool? isCoordCut = IsCoordCut(Macro, 0, 0);
            var ret = CreatePostPushRollerControlScript(activityContext, inVerticalSignal, inHorizontalSignal, outVerticalSignal, outHorizontalSignal, isCoordCut);
            this.LogInfo($"End 生成推料后压辊控制处理. {ret}");
            return ret;
        }

        /// <summary>
        /// 是否联动切割
        /// </summary>
        /// <param name="macro"></param>
        /// <param name="extIdx">推料轴值索引</param>
        /// <param name="cutIndex">第几刀，否则任意一刀联动就返回true</param>
        /// <returns></returns>
        protected override bool? IsCoordCut(Macro macro, int extIdx, int? cutIndex)
        {
            bool isCoordCut = false;
            RDP.Process macroProcess = GetWorkProcess(macro);
            //
            if (cutIndex == null || cutIndex < 0 || cutIndex > macroProcess.ProcessSequence.ProcessList.Count - 1)
            {
                for (int i = 0; i < macroProcess.ProcessSequence.ProcessList.Count; i++)
                {
                    var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[i];
                    if (oneCutGroupProcess.ProcessSequence.Name.Contains("RP_GO_HOME"))
                    {
                        continue;
                    }
                    //每一刀的推料范围
                    double[] extRange = MacroCutExtRange(macro, i, 0);
                    isCoordCut = Math.Abs(extRange[0] - extRange[1]) > 0.01;
                    if (isCoordCut)
                    {
                        this.LogInfo($"联动切割推料轴范围:({extRange[0]}，{extRange[1]})，第{i + 1}刀，宏编号：{macro.SerialNumber},宏Id:{macro.Id}");
                        break;
                    }
                }
                return isCoordCut;
            }
            int currentCutIndex = (int)cutIndex;
            var currentCutGroupProcess = macroProcess.ProcessSequence.ProcessList[currentCutIndex];
            if (currentCutGroupProcess.ProcessSequence.Name.Contains("RP_GO_HOME"))
            {
                return false;
            }
            double[] currentExtRange = MacroCutExtRange(macro, currentCutIndex, 0);
            isCoordCut = Math.Abs(currentExtRange[0] - currentExtRange[1]) > 0.01;
            if (isCoordCut)
            {
                this.LogInfo($"联动切割推料轴范围2:({currentExtRange[0]}，{currentExtRange[1]})，第{currentCutIndex + 1}刀，宏编号：{macro.SerialNumber},宏Id:{macro.Id}");
            }
            return isCoordCut;
        }

        /// <summary>
        /// 添加开弧检测指令
        /// </summary>
        /// <param name="scriptProcess"></param>
        protected override void OpenCutMonitor(RDP.Process scriptProcess)
        {
            //开弧指令
            List<RDP.Process> removeProcess = new List<RDP.Process> ();
            RDP.Process? openCutProcess = null;
            for (int i = 0; i < scriptProcess.ProcessSequence.ProcessList.Count; i++)
            {
                var process = scriptProcess.ProcessSequence.ProcessList[i];
                if (process.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
                {
                    foreach (var armExecutionData in process.ArmExecutePlan.ArmExecutionData)
                    {
                        if (openCutProcess != null &&
                        (armExecutionData.Type == ArmExecutionData.Types.Type.Ptp
                        || armExecutionData.Type == ArmExecutionData.Types.Type.Line
                        || armExecutionData.Type == ArmExecutionData.Types.Type.Circle))
                        {
                            //拆分第一个切割点
                            ArmExecutionData firstCutPointArmExecutionData = armExecutionData.Clone();
                            armExecutionData.TargetPoint.RemoveAt(0);
                            TargetPoint firstPoint = firstCutPointArmExecutionData.TargetPoint[0];
                            firstCutPointArmExecutionData.TargetPoint.Clear();
                            firstCutPointArmExecutionData.TargetPoint.Add(firstPoint);
                            var firstCutPointProcess = new RDP.Process()
                            {
                                ArmExecutePlan = new RDP.ProcArmExecutePlan()
                                {
                                    ArmExecutionData = { firstCutPointArmExecutionData },
                                },
                            };
                            if (process.HasTag("coord"))
                            {
                                firstCutPointProcess.AddTag("coord");
                            }
                            //先走到第一个点
                            scriptProcess.ProcessSequence.ProcessList.Insert(i, firstCutPointProcess);
                            //开弧
                            removeProcess.Add(openCutProcess);
                            RDP.Process movedOpenCutProcess = openCutProcess.Clone();
                            movedOpenCutProcess.AddTag("move_open_cut");
                            scriptProcess.ProcessSequence.ProcessList.Insert(i + 1, movedOpenCutProcess);
                            //开弧检测
                            scriptProcess.ProcessSequence.ProcessList.Insert(i + 2, new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = "IF (R[129]=1) THEN" } });
                            scriptProcess.ProcessSequence.ProcessList.Insert(i + 3, new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = "  R[160]=10" } });
                            scriptProcess.ProcessSequence.ProcessList.Insert(i + 4, new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = "  JMP LBL[1]" } });
                            scriptProcess.ProcessSequence.ProcessList.Insert(i + 5, new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = "ENDIF" } });
                            openCutProcess = null;
                            break;
                        }
                    }
                }
                //搜寻开弧指令
                if (process.ProcessCase == RDP.Process.ProcessOneofCase.ToolOperation 
                    && process.ToolOperation.Value == 1
                    && process.ToolOperation.Name == "Open_Cutting"
                    && !process.Tags.Contains("move_open_cut"))
                {
                    openCutProcess = process;
                }
                else if (process.ProcessCase == RDP.Process.ProcessOneofCase.ToolOperation && process.ToolOperation.Value == 0)
                {
                    //关弧，清空上一次的开弧检测标记
                    openCutProcess = null;
                }
            }
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = " LBL[1]" } });
            if (removeProcess.Count > 0)
            {
                foreach (var process in removeProcess)
                {
                    scriptProcess.ProcessSequence.ProcessList.Remove(process);
                }
            }
        }

        /// <summary>
        /// 执行Cut前触发的逻辑
        /// </summary>
        /// <param name="activityContext"></param>
        /// <exception cref="NotImplementedException"></exception>
        protected override async Task BeforeDoCutAsync(MacroContext activityContext)
        {
            if (activityContext.Data.Position != Macro.Types.Position.Left)
            {
                return;
            }
            //零件左端相对小车0点的距离
            float partLeftCarDis = CalcPartLeftCarDis(Nest, activityContext.Data, true, 0);
            //超垂直压辊长度
            float overVerticalRollerVal = (float)(partLeftCarDis - NestWorkflow.LocalConfig.OutVerticalRollerPosUpper);
            bool manualConfirm = overVerticalRollerVal <= NestWorkflow.LocalConfig.UnloadPartOverRollerThreshod;
            //Part part = NestWorkflow.Nest.Parts[NestWorkflow.CurPartIndex];
            Part part = NestWorkflow.CurPart;
            part.UnloadPartManualConfirm = manualConfirm;
            this.LogInfo($"零件下料人工确认标志：{manualConfirm}，超出料垂直压辊:{overVerticalRollerVal:F3},零件左端最近点X(相对小车零点):{partLeftCarDis:F3},垂直压辊阈值：{NestWorkflow.LocalConfig.OutVerticalRollerPosLower},{NestWorkflow.LocalConfig.OutVerticalRollerPosUpper}");

            //写到PLC
            var plc = NestWorkflow.Executor.PLC;
            Robim.Device.PLC.ProfilePLC? profilePLC = plc as Robim.Device.PLC.ProfilePLC;

            bool WriteUnloadPartManualConfirmToPlc(string nodeName)
            {
                string nodeId = profilePLC!.GetNodeId(nodeName);
                nodeId = Robim.Device.PLC.PLC.ArrayChildNodeId(nodeId, NestWorkflow.CurPartIndex + 1);
                string subNodeId = plc.FullNodeId(nodeId, $"\"超短零件人工确认标志\"", false);
                bool ret = plc.WriteValue(subNodeId, (Int16)(manualConfirm ? 1 : 0), true);
                return ret;
            }

            bool ret = WriteUnloadPartManualConfirmToPlc(NodeID_切割零件信息);
            ////(Int16)(part.LengthType),   // 1:长料 2:短料, 0:废料
            //if (part.LengthType == WorkpieceLengthType.WorkpieceLengthStandard)
            //    ret = WriteUnloadPartManualConfirmToPlc(NodeID_长零件下料);
            //else
            //    ret = WriteUnloadPartManualConfirmToPlc(NodeID_短零件下料);

            //var ret = await WriteUnloadPartToPlc(activityContext);
            this.LogInfo($"写零件下料人工确认标志返回：{ret}, 人工确认标志:{manualConfirm}，PartId:{part.Id}");
        }


        /// <summary>
        /// 根据流向代码获取短料框编号
        /// 1：1号短料框；2：2号短料框；3：3号短料框
        /// </summary>
        /// <returns></returns>
        public int GetShortPartBinNum()
        {
            return GetShortPartBinNumAsync(PartWorkflow.Part).Result;
        }
        public async Task<int> GetShortPartBinNumAsync()
        {
            return await GetShortPartBinNumAsync(PartWorkflow.Part);
        }
        public override async Task<int> GetShortPartBinNumAsync(Part? part)
        {
            string frameNumStr = await Robim.Execution.ProfileCutting.NestWorkflow.HttpPostRequest<string>($"http://localhost:{GetWebCamPort()}/web-cam/api/materialFrame/matchFrame", new { WorkingLocation = part?.WorkingLacation });
            log.Info($"web_cam匹配料框返回值：{frameNumStr}");
            int frameNum = int.Parse(frameNumStr);
            if (frameNum > 0)
            {
                return frameNum;
            }
            log.Info($"web_cam匹配料框失败：{frameNum}, 执行默认匹配规则");
            switch (part?.WorkingLacation)
            {
                //1.小组 1号框 （C、S开头）                                                               
                case "SU":
                case "SW":
                case "SS":
                case "S1M":

                case "CS":
                case "CW":
                case "CE":

                case "S3U":
                case "S2U":
                case "S1U":
                    return 1;
                //2.中组 2号框 （M开头）
                case "MU":
                case "M1U":
                case "WU":
                case "WM":
                case "WW":

                case "U3U":
                case "U4":

                case "LW":
                    return 2;
                //3.大组 3号框 （U开头）\E开头：散件
                case "U":
                case "U2":
                case "U3":

                case "LU":

                case "E":
                    return 3;
                default:
                    return 1;
            }
            return 1;
        }


        /// <summary>
        /// 零件下料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override async Task<ActivityResult> UnloadPart(MacroContext activityContext)
        {
            log.Warn($"通过MacroWorkflow执行零件下料！（正常应该走UnloadService)");

            this.LogInfo($"start -----------------零件下料..MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");

            if (PartWorkflow.IsLastMacro)
            {
                // 触发零件线体节拍切割完成消息
                NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ProductionLineEvent.EndCutting);

                // WebCam消息
                if (PartWorkflow.State != ActivityState.AllCompleted)
                {
                    PartWorkflow.State = ActivityState.AllCompleted;
                }
                NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ActivityEvent.AllCompleted);

                // 触发零件开始下料消息
                NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Part, ProductionLineEvent.StartUnloading);


            }

            Macro macro = activityContext.Data;
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_PART_UNLOAD";
            Robim.Data.Process.Process macroProcess = WorkProcess;
            //零件
            int partIdx = CalcPartIndex(NestWorkflow.Nest, macro);
            Part part = NestWorkflow.Nest.Parts[partIdx];
            //宏的索引
            int macroIdx = 0;
            List<Macro> partMacros = CollectPartMacros(part);
            for (; macroIdx < partMacros.Count; macroIdx++)
            {
                if (partMacros[macroIdx].Id == macro.Id)
                {
                    break;
                }
            }
            //余料长度
            //float profileRestLen = CalcProfileRestLen(NestWorkflow.Nest, partIdx);
            //推料值
            //float pushVal = ExtractMacroMaxPushVal(macroProcess, 0);
            //零件左端值
            //float partLeftOriginDis = pushVal + profileRestLen;
            //同步执行零件出料
            //bool unloadPart = false;

            ActivityResult aret = ActivityResult.Completed;
            if (macroIdx >= partMacros.Count - 1)
            {
                float partlen = NestWorkflow.Nest.Parts[partIdx].Length;
                //bool partTranslate = partLeftOriginDis - OUT_ROLLER_HORIZONTAL_DIS_ARR[0] >= partlen * 0.5;
                bool partTranslate = true;
                int frameNum = await GetShortPartBinNumAsync();
                // 余料长度
                //float restLen = NestWorkflow.MacroWorkflow.GetRemnantLength(NestWorkflow.Nest);
                aret = await NestWorkflow.CallPostScript($"零件[{partIdx + 1}]出料", "RP_PART_UNLOAD", "",
                    (Robim.Data.Process.Process scriptProcess) =>
                    {
                        var nest = Nest;
                        AddSetVar(scriptProcess, 120, 0, "");
                        //AddSetVar(scriptProcess, 125, NestWorkflow.IsLastPart ? 1 : 0, "是否最后一个零件");
                        AddSetVar(scriptProcess, 141, partlen, "零件长度");
                        //AddSetVar(scriptProcess, 142, restLen, "余料长度");
                        AddSetVar(scriptProcess, 109, NestWorkflow.IsLastMacro ? 1 : 0, "是否是最后一个宏");
                        AddCustomCommand(scriptProcess, "  WAIT((R[164]=0) AND (R[167]=0))");
                        AddSetVar(scriptProcess, 167, 1, "");
                        AddSetVar(scriptProcess, 147, frameNum, $"流向[{PartWorkflow.Part?.BlockCode}]短料框编号");
                        AddCustomCommand(scriptProcess, "  RUN A_Job_Transfer");
                    }, "robot");


            }
            Sleep();
            if (PartWorkflow.IsLastMacro)
            {
                //当前Nest是否是工单最后一个Nest
                var isLastNestAndPart = this.NestWorkflow.Nest.IsLastNest && NestWorkflow.IsLastPart;

                //Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
                if (!aret.IsCompleted)
                {
                    return aret;
                }
                // TODO: 这里给PLC写零件下料信息
                // ！！！不写余料信息，只在切割倒数第二个零件前写！！！
                //aret = await WriteUnloadPartToPlc(activityContext);

                // 如果是最后一个零件
                if (NestWorkflow.IsLastPart)
                {
                    // 中远B余料废料不走出料逻辑，所以最后一个零件出料后直接设置状态为型材全部完成
                    if (NestWorkflow.Config.ProjectNamespace == "ZhongYuan_b")
                    {
                        // 余料长度
                        float restLen = GetRemnantLength(NestWorkflow.Nest);
                        if (restLen < 500)  // 废料
                        {
                            this.LogInfo($"余料为废料不需要下料，余料长度:{restLen:F2}.整根型材加工完成。");
                            NestWorkflow.State = ActivityState.AllCompleted;
                            NestWorkflow.TriggerNestWorkflowStateChanged(NestWorkflowEventType.Nest, ActivityEvent.AllCompleted);
                        }
                    }
                }
                this.LogInfo($"End 零件下料--------------. {aret}");
                return aret;
            }


            this.LogInfo($"End 零件下料-不需要下料--------------");
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 型材下料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override async Task<ActivityResult> UnloadProfile(MacroContext activityContext)
        {
            this.LogInfo($"Start -----------------------型材下料zyb..MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            log.Warn($"通过MacroWorkflow执行型材下料！UnloadProfile");

            // 等待零件出料中再下发型材出料后处理
            // 是拿这个来卡零件和型材出料的先后
            // https://applink.feishu.cn/client/message/link/open?token=AmbhLq28iAACaFE6v2cBQAI%3D
            await WaitRobotUnload();
            Macro macro = activityContext.Data;
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_PROFILE_UNLOAD";
            Robim.Data.Process.Process macroProcess = WorkProcess;
            //零件
            int partIdx = CalcPartIndex(NestWorkflow.Nest, macro);
            Part part = NestWorkflow.Nest.Parts[partIdx];
            //宏的索引
            int macroIdx = 0;
            List<Macro> partMacros = CollectPartMacros(part);
            for (; macroIdx < partMacros.Count; macroIdx++)
            {
                if (partMacros[macroIdx].Id == macro.Id)
                {
                    break;
                }
            }
            //余料长度
            //float profileRestLen = CalcProfileRestLen(NestWorkflow.Nest, partIdx);
            //推料值
            float pushVal = ExtractMacroMaxPushVal(macroProcess, 0);
            //同步执行零件出料
            bool unloadProfile = false;
            if (macroIdx >= partMacros.Count - 1)
            {
                float partlen = NestWorkflow.Nest.Parts[partIdx].Length;
                bool partTranslate = true;
                //型材下料
                if (partIdx >= NestWorkflow.Nest.Parts.Count - 1)
                {
                    //余料长度
                    float restLen = GetRemnantLength(NestWorkflow.Nest);
                    //小车是否已经脱手
                    unloadProfile = CarCutEdgeDistanceSafe(macro) ?? false;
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
                }
            }
            Robim.Data.Process.ActionResult ret;
            ActivityResult ar = ActivityResult.Completed;
            if (unloadProfile)
            {
                ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
                if (ret.Ret != ErrorCode.Ok)
                {
                    return ToActivityResult(ret);
                }
                //等待型材下料后处理执行完成
                NestWorkflow.Executor.CutRobot.WaitForScriptFinish(CancellationToken);
                // TODO: 这里给PLC写余料(废料)下料信息
                //var aret = await WriteUnloadProfileToPlc(activityContext);
                // ！！！不写余料信息，只在切割倒数第二个零件前写！！！
                //var aret = await ((ZhongYuan_b.NestWorkflow)NestWorkflow).UnloadWorkflow.WriteUnloadProfileToPlc(Nest);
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

            return ar;
        }

        protected Robim.Device.PLC.PlcHostService UnloadService = new Robim.Device.PLC.PlcHostService();
        private async Task<bool> WaitRobotUnload()
        {
            int r146 = 0;
            int r160 = 0;
            var robot = NestWorkflow.Executor.CutRobot;
            Logger.Info("等待r146 >= 1 && r160 == 0");
            if (NestWorkflow.IsSimulationMode)
            {
                int delayMs = 2000;
                log.Warn($"仿真模式，等待{delayMs}ms后直接等待成功。");
                await Task.Delay(delayMs);
            }
            else
            {
                while (true)
                {
                    r146 = robot.RpRobotInterface.ReadVarInt("R[146]");
                    r160 = robot.RpRobotInterface.ReadVarInt("R[160]");
                    if (1 <= r146 && r160 == 0)
                    {
                        break;
                    }
                    if(CancellationToken.IsCancellationRequested)
                    {
                        log.Error($"用户主动等待取消！");
                        return false;
                    }
                }
            }
            Logger.Info("r146 >= 1 && r160 == 0");
            //var waitRet = await UnloadService.WaitForConditionAsync(
            //    async () =>
            //    {
            //        while (true)
            //        {
            //            Logger.Info("等待r146 >= 1 && r160 == 0");
            //            r146 = robot.RpRobotInterface.ReadVarInt("R[146]");
            //            r160 = robot.RpRobotInterface.ReadVarInt("R[160]");
            //            if (1 <= r146 && r160 == 0)
            //            {
            //                break;
            //            }
            //        }
            //        return await Task.FromResult(r146);
            //    },
            //    async (int x) => await Task.FromResult((r146 >= 1) && (r160 == 0)),
            //    cancellationToken: CancellationToken
            //);

            return true;
        }

        /// <summary>
        /// 型材长度补偿
        /// </summary>
        /// <param name="context"></param>
        /// <returns></returns>
        protected override async Task<ActivityResult> ProfileLenOffset(MacroContext context)
        {
            var aret = await base.ProfileLenOffset(context);
            if(!aret.IsCompleted)
            {
                return aret;
            }

            // 倒数第二个宏型材长度补偿后，更新余料信息到PLC
            if (NestWorkflow.IsLastPart && (PartWorkflow.CurMacroIndex+2== PartWorkflow.MacroCount))
            {
                log.Info($"倒数第二个宏型材长度补偿后，更新余料信息到PLC，这样PLC才可以判断是否执行余料下料。");
                Stopwatch swWritePlc = Stopwatch.StartNew();
                aret = await ((NestWorkflow)NestWorkflow).UnloadWorkflow.WriteUnloadProfileToPlc(Nest);
                swWritePlc.Stop();
                log.Info($"写余料信息完成，耗时{swWritePlc}");
            }
            return aret;
        }


#if false
        /// <summary>
        /// 这里给PLC写余料(废料)下料信息
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override async Task<ActivityResult> WriteUnloadProfileToPlc(MacroContext activityContext)
        {
            ActionResult ret = new ActionResult { Ret = ErrorCode.Ok };

            var plc = activityContext.Executor.DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            if (plc != null)
            {
                bool retTemp = false;
                this.LogInfo($"型材下料完成，准备把型材下料信息写入PLC");
                // ---------- 中远B 余料信息生成到 Nest中 ------------------
                var plcNest = NestWorkflow.GetNestInfoToPlc(Nest);
                retTemp = plc.WriteBlankProfileDataToPlc(plcNest);
                if (retTemp == true)
                {
                    this.LogInfo($"型材下料完成，型材下料信息写入PLC完成");
                }
                else
                {
                    ret = new ActionResult { Ret = ErrorCode.Error, Info = $"型材下料完成，型材下料信息写入PLC失败" };
                }
            }
            else
            {
                ret = new ActionResult { Ret = ErrorCode.Error, Info = $"型材下料，plc设备为null" };
            }

            return ToActivityResult(ret);
        }
#endif
    }
}