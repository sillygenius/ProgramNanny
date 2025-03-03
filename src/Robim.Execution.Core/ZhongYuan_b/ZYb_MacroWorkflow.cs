using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device.Robot.ArmScript.Act.Fanuc;
using Robim.Execution.Workflow;
using RP.Log;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.ZhongYuan_b
{
    public class MacroWorkflow : Robim.Execution.ProfileCutting.MacroWorkflow
    {
        /// <summary>
        /// 脱手宏推料阈值
        /// </summary>
        public override double RELEASE_HAND_PUSH_VAL => 300;

        /// <summary>
        /// 出料水平阈值
        /// </summary>
        public override double[] OUT_ROLLER_HORIZONTAL_DIS_ARR => new double[] { 1201, 1201 + 80 };
        /// <summary>
        /// 出料垂直阈值 
        /// </summary>
        public override double[] OUT_ROLLER_VERTICAL_DIS_ARR => new double[] { 1277.345, 1277.345+80 };

        /// <summary>
        /// 小车超过进料压辊阈值
        /// </summary>
        public double CAR_OVER_IN_ROLLER_THRESHOD = 300;

        /// <summary>
        /// 小车和宏的安全距离阈值
        /// </summary>
        public double CAR_MACRO_SAFE_DISTANCE_THRESHOD = 500;


        public MacroWorkflow(MacroContext macroContext, PartWorkflow partWorkflow) : base(macroContext, partWorkflow)
        {
        }

        /// <summary>
        /// 小车是否超过进料垂直压辊
        /// </summary>
        /// <returns></returns>
        protected override bool? CarOverInVerticalRoller(Macro macro)
        {
            //可能会联动，取最大推料值
            var maxPushVaule = ExtractMacroMaxPushVal(GetWorkProcess(macro), 0);
            bool b = maxPushVaule >= CAR_OVER_IN_ROLLER_THRESHOD;
            if (b)
            {
                this.LogInfo($"小车{maxPushVaule}超进料压辊({CAR_OVER_IN_ROLLER_THRESHOD})");
            }
            return b;
        }

        /// <summary>
        /// 小车夹爪和宏的距离是否安全
        /// </summary>
        /// <returns></returns>
        protected override bool? CarCutEdgeDistanceSafe(Macro macro)
        {
            //计算宏轮廓的X范围
            float[]? countorRange = MacroCountorRange(macro, true);
            if (countorRange == null)
            {
                this.LogInfo("提取的宏轮廓为空，默认小车和宏的距离安全");
                return true;
            }
            if (countorRange[0] <= CAR_MACRO_SAFE_DISTANCE_THRESHOD)
            {
                this.LogInfo($"小车和宏的距离不安全,宏范围：{countorRange[0]},{countorRange[1]},宏:{Macro.SerialNumber},宏id:{Macro.Id}");
                return false;
            }
            return true;
        }

        protected override ProfileCutPushScript GeneratePushScriptProcess(MacroContext activityContext)
        {
            Macro preMacro = PartWorkflow.GetMacro(PartWorkflow.CurMacroIndex - 1);
            ProfileCutPushScript profileCutPushScript = base.GeneratePushScriptProcess(activityContext);
            //等待零件出料完成信号
            profileCutPushScript.WaitPartTrslateSignalDiCondition = profileCutPushScript.WaitPartTrslateSignal;
            //小车是否超进料压辊
            bool? carOverInVerticalRoller = CarOverInVerticalRoller(Macro);
            //小车夹爪和宏的距离是否安全
            bool? carSafe = CarCutEdgeDistanceSafe(Macro);
            profileCutPushScript.CarSafe = carSafe;
            //上一个宏的切割方式
            CutType preCutType = CutType.CarClamp;
            //存在上一个宏 & 当前宏的小车不安全
            if (preMacro != null)
            {
                //上一个宏小车是否超压辊
                bool? preCarOverInVerticalRoller = CarOverInVerticalRoller(preMacro);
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

        /// <summary>
        /// 是否联动
        /// </summary>
        /// <param name="macro"></param>
        /// <param name="extIdx"></param>
        /// <returns></returns>
        protected override bool? IsCoordCut(Macro macro, int extIdx)
        {
            //当前宏的推料值
            double[] curtMacroExtRange = MacroCutExtRange(macro, 0);
            //推料值变了就认为是联动
            bool coordCut = Math.Abs(curtMacroExtRange[0] - curtMacroExtRange[1]) > 0.01;
            return coordCut;
        }

        /// <summary>
        /// 靠近
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        //protected override async Task<ActivityResult> ApproachArm(MacroContext activityContext)
        //{
        //    this.LogInfo($"Start ApproachArm..MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");

        //    var ApproachProcess = GetApproachArmProcess(activityContext.Data.PlannedProcess);
        //    Robim.Data.Process.ActionResult ret = activityContext.Executor.DoProcess(ApproachProcess, "", CancellationToken);
        //    if (ret.Ret != RDP.ErrorCode.Ok)
        //    {
        //        return ActivityResult.Failed;
        //    }
        //    if (ret.Ret == ErrorCode.Ok)
        //    {
        //        // 一边靠近一边上传切割后处理
        //        RDP.Process cutProcess = CuttingProcess;
        //        var cutSrc = NestWorkflow.Executor.CutRobot.GenerateRobotProgram(cutProcess);
        //        this.LogInfo($"生成切割后处理{cutSrc.Name},开始上传...");
        //        var bret = NestWorkflow.Executor.CutRobot.UploadScript(cutSrc);
        //        if (!bret)
        //        {
        //            this.LogError($"切割后处理{cutSrc.Name}上传失败！停止切割。");
        //            ret.Ret = ErrorCode.Error;
        //        }
        //        else
        //        {
        //            this.LogInfo($"切割后处理{cutSrc.Name},上传成功。");
        //        }
        //    }

        //    this.LogInfo($"End ApproachArm. {ret}");
        //    return ToActivityResult(ret);
        //}

        //public Robim.Data.Process.Process GetApproachArmProcess(Robim.Data.Process.Process process)
        //{
        //    Robim.Data.Process.Process approachScriptProcess = new Data.Process.Process();
        //    approachScriptProcess.ProcessSequence = new ProcessSequence();
        //    approachScriptProcess.ProcessSequence.Name = $"RP_ApproachArm";
        //    Robim.Data.Process.Process macroProcess = process;
        //    for (int cutIdx = 0; cutIdx < macroProcess.ProcessSequence.ProcessList.Count; cutIdx++)
        //    {
        //        //每一刀
        //        var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[cutIdx];
        //        //第1段
        //        Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData = oneCutGroupProcess.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;
        //        //第二个索引是靠近
        //        if (armExecutionData.Count < 2)
        //        {
        //            throw new Exception($"未匹配到靠近对应的规划数据，MacroId:{macroProcess.ProcessSequence.FabName}");
        //        }
        //        //推料,第1段的第一个ptp
        //        ArmExecutionData pushArmExecutionData = armExecutionData[0];
        //        //靠近，第1段的第2个line
        //        ArmExecutionData approchArmExecutionData = armExecutionData[1];
        //        if (approchArmExecutionData.Type == ArmExecutionData.Types.Type.Line)
        //        {
        //            //靠近的规划数据
        //            Robim.Data.Process.Process approchDataProcess = new Robim.Data.Process.Process();
        //            approchDataProcess.ArmExecutePlan = new ProcArmExecutePlan();
        //            if (pushArmExecutionData != null)
        //            {
        //                //把推料中机械臂运动延迟到靠近
        //                approchDataProcess.ArmExecutePlan.ArmExecutionData.Add(pushArmExecutionData);
        //            }
        //            approchDataProcess.ArmExecutePlan.ArmExecutionData.Add(approchArmExecutionData);
        //            //使用推料的外部轴
        //            //提取最后一个外部轴
        //            TargetPoint lastPushPoint = pushArmExecutionData.TargetPoint.Last();
        //            //TODO 可能有多个外部轴
        //            double curtExtVal = lastPushPoint.ExternalAxis[0];
        //            foreach (ArmExecutionData approchData in approchDataProcess.ArmExecutePlan.ArmExecutionData)
        //            {
        //                if (approchData.Type == ArmExecutionData.Types.Type.Ptp)
        //                {
        //                    foreach (var tp in approchData.TargetPoint)
        //                    {
        //                        tp.ExternalAxis[0] = curtExtVal;
        //                    }
        //                }
        //            }
        //            //靠近的后处理
        //            Robim.Data.Process.Process approchScriptProcess = new Robim.Data.Process.Process();
        //            approchScriptProcess.ProcessSequence = new ProcessSequence();
        //            approchScriptProcess.ProcessSequence.Name = $"RP_ApproachArm";
        //            approchScriptProcess.ProcessSequence.ProcessList.Add(ProfileCuttingExecutor.BuildResetStepCmdProces());
        //            //小车松夹爪
        //            approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " IF(R[113]=1 AND R[143]=1) THEN " } });
        //            approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " CALL A_CAR_RELEASE " } });
        //            //小车回零位
        //            //approchScriptProcess.ProcessSequence.ProcessList.Add(new Process() { CustomCommand = new ProcCustomCommand(){CustomCommand = " --ch:RUN A_E3_GOHOME " } });
        //            approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " RUN A_E3_GOHOME " } });
        //            approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " ENDIF " } });
        //            //板链拖动型材到切割位
        //            approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " IF(R[113]=1) THEN" } });
        //            approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " CALL  D_PLATE_CHAIN_TRANSMISSION" } });
        //            approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " ENDIF " } });
        //            approchScriptProcess.ProcessSequence.ProcessList.Add(approchDataProcess);
        //            //approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " WAIT (DI[25]=OFF)" } });
        //            approachScriptProcess.ProcessSequence.ProcessList.Add(approchScriptProcess);
        //        }
        //        break;
        //    }

        //    return approachScriptProcess;
        //}



    }
}