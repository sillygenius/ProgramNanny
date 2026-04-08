using Google.Protobuf.WellKnownTypes;
using Robim.Data;
using Robim.Data.Process;
using Robim.Device.Core.Robot.ArmScript.Act.Fanuc;
using Robim.Device.Robot.ArmScript.Act.Fanuc;
using RP.Log;

namespace Robim.Execution.ProfileCutting
{
    public class ProfileCuttingExecutor: Robim.Execution.Executor
    {
        /// <summary>
        /// 是否启用等离子，false为走空路径
        /// </summary>
        public bool IsPlasmaEnabled { get; set; } = true;

        /// <summary>
        /// 切割机器人
        /// </summary>
        public Robim.Device.Robot.Robot CutRobot { get; protected set; }


        protected override void OnDeviceManagerChanged()
        {
            base.OnDeviceManagerChanged();
            //CutRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("CutRobot");
            CutRobot = Robot;
        }

        /// <summary>
        /// 从macro的process中提取出推料步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns>返回第一刀的推料</returns>
        public (Robim.Data.Process.Process process, double extVal) GetPushToCuttingPositionProcess(Robim.Data.Process.Process process)
        {
            DumpHelper.DumpMsg(process, "GetPushToCuttingPositionProcess_in.json", true);

            Robim.Data.Process.Process pushScriptProcess = new Data.Process.Process();
            pushScriptProcess.ProcessSequence = new ProcessSequence();
            Robim.Data.Process.Process macroProcess = process;
            double extVal = 0;
            for (int cutIdx = 0; cutIdx < macroProcess.ProcessSequence.ProcessList.Count; cutIdx++)
            {
                //每一刀
                var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[cutIdx];
                //第1段
                Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData = oneCutGroupProcess.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;
                //推料,第1段的第一个ptp
                ArmExecutionData pushArmExecutionData = armExecutionData[0];
                if (pushArmExecutionData.Type != ArmExecutionData.Types.Type.Ptp)
                {
                    throw new Exception($"未匹配到推料对应的规划数据，MacroId:{macroProcess.ProcessSequence.FabName}");
                }
                Robim.Data.Process.Process ontCutPushScriptProcess = new Robim.Data.Process.Process();
                ontCutPushScriptProcess.ProcessSequence = new ProcessSequence();
                //ontCutPushScriptProcess.ProcessSequence.Name = $"RP_PUSH";
                //提取最后一个外部轴
                //TODO 每一刀推料可能会不同，存在前后、后退的情况
                TargetPoint lastPushPoint = pushArmExecutionData.TargetPoint.Last();
                //TODO 可能有多个外部轴
                extVal = lastPushPoint.ExternalAxis[0];
                string extValStr = Math.Round(extVal, 3).ToString("F3");

                this.LogDebug($"推料外部轴位置：{extVal:F3}");
                //板链同步
                bool plateChainMove = false;
                //等待下料完成
                bool waitPartTrslateSignal = false;
                ontCutPushScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process()
                {
                    ExecuteSrc = new ProcExecuteSrc()
                    {
                        Src = new SrcFile()
                        {
                            Name = ontCutPushScriptProcess.ProcessSequence.Name,
                            Content = new ProfileCutPushScript()
                            {
                                ProgName = "RP_Push",
                                PushVal = extVal,
                                PlateChainMove = plateChainMove,
                                WaitPartTrslateSignal = waitPartTrslateSignal,
                            }.Print().ToString()
                        }
                    }
                });
                pushScriptProcess.ProcessSequence.ProcessList.Add(ontCutPushScriptProcess);
                break;
            }

            DumpHelper.DumpMsg(pushScriptProcess, "GetPushToCuttingPositionProcess_out.json", true);
            return (pushScriptProcess, extVal);
        }


        /// <summary>
        /// 从macro的process中提取出靠近步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns>返回第一刀的靠近</returns>
        public static Robim.Data.Process.Process GetApproachArmProcess_old(Robim.Data.Process.Process process)
        {
            Robim.Data.Process.Process approachScriptProcess = new Data.Process.Process();
            approachScriptProcess.ProcessSequence = new ProcessSequence();
            Robim.Data.Process.Process macroProcess = process;
            for (int cutIdx = 0; cutIdx < macroProcess.ProcessSequence.ProcessList.Count; cutIdx++)
            {
                //每一刀
                var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[cutIdx];
                //第1段
                Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData = oneCutGroupProcess.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;
                //第二个索引是靠近
                if (armExecutionData.Count < 2) 
                {
                    throw new Exception($"未匹配到靠近对应的规划数据，MacroId:{macroProcess.ProcessSequence.FabName}");
                }
                //推料,第1段的第一个ptp
                ArmExecutionData pushArmExecutionData = armExecutionData[0];
                //靠近，第1段的第2个line
                ArmExecutionData approchArmExecutionData = armExecutionData[1];
                if (approchArmExecutionData.Type == ArmExecutionData.Types.Type.Line)
                {
                    //靠近的规划数据
                    Robim.Data.Process.Process approchDataProcess = new Robim.Data.Process.Process();
                    approchDataProcess.ArmExecutePlan = new ProcArmExecutePlan();
                    if (pushArmExecutionData != null)
                    {
                        //把推料中机械臂运动延迟到靠近
                        approchDataProcess.ArmExecutePlan.ArmExecutionData.Add(pushArmExecutionData);
                    }
                    approchDataProcess.ArmExecutePlan.ArmExecutionData.Add(approchArmExecutionData);
                    //使用推料的外部轴
                    //提取最后一个外部轴
                    TargetPoint lastPushPoint = pushArmExecutionData.TargetPoint.Last();
                    //TODO 可能有多个外部轴
                    double curtExtVal = lastPushPoint.ExternalAxis[0];
                    //最后一个PTP
                    TargetPoint lastPtpPoint = null;
                    foreach(ArmExecutionData approchData in approchDataProcess.ArmExecutePlan.ArmExecutionData)
                    {
                        if (approchData.Type == ArmExecutionData.Types.Type.Ptp)
                        {
                            foreach (var tp in approchData.TargetPoint)
                            {
                                tp.ExternalAxis[0] = curtExtVal;
                                //默认给100
                                if (tp.Cnt <= 0)
                                {
                                    tp.Cnt = 100;
                                }
                                lastPtpPoint = tp;
                            }
                        }
                    }
                    //最后一个PTP精确到达
                    if (lastPtpPoint != null)
                    {
                        lastPtpPoint.Cnt = 0;
                    }
                    //靠近的后处理
                    Robim.Data.Process.Process approchScriptProcess = new Robim.Data.Process.Process();
                    approchScriptProcess.ProcessSequence = new ProcessSequence();
                    approchScriptProcess.ProcessSequence.Name = $"RP_ApproachArm";
                    approchScriptProcess.ProcessSequence.ProcessList.Add(BuildResetStepCmdProces());
                    //小车松夹爪
                    //approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " IF(R[113]=1 AND R[143]=1) THEN " } });
                    //approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " CALL A_CAR_RELEASE " } });
                    ////小车回零位
                    ////approchScriptProcess.ProcessSequence.ProcessList.Add(new Process() { CustomCommand = new ProcCustomCommand(){CustomCommand = " --ch:RUN A_E3_GOHOME " } });
                    //approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = "     RUN A_E3_GOHOME " } });
                    //approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " ENDIF " } });
                    ////板链拖动型材到切割位
                    //approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " IF(R[113]=1) THEN" } });
                    //approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " CALL  D_PLATE_CHAIN_TRANSMISSION" } });
                    //approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " ENDIF " } });
                    approchScriptProcess.ProcessSequence.ProcessList.Add(approchDataProcess);
                    approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " WAIT (DI[25]=OFF)" } });
                    approachScriptProcess.ProcessSequence.ProcessList.Add(approchScriptProcess);
                }
                break;
            }
            return approachScriptProcess;
        }

        /// <summary>
        /// 从macro的process中提取出靠近步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns>返回第一刀的靠近</returns>
        public static Robim.Data.Process.Process GetApproachArmProcess(Robim.Data.Process.Process process, bool enableFlyingStart = false)
        {
            Robim.Data.Process.Process approachScriptProcess = new Data.Process.Process();
            approachScriptProcess.ProcessSequence = new ProcessSequence();
            Robim.Data.Process.Process macroProcess = process;
            if (macroProcess.ProcessSequence.ProcessList.Count == 0)
            {
                return approachScriptProcess;
            }

            //只取第一刀
            var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[0];

            // 是否使用飞行起弧，取决与配置和工艺标志共同作用
            enableFlyingStart = enableFlyingStart && (oneCutGroupProcess.GetParam<bool>("IsFlyArc") == true);

            //第1段
            Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData = oneCutGroupProcess.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;
            //第二个索引是靠近
            if (armExecutionData.Count < 2)
            {
                throw new Exception($"未匹配到靠近对应的规划数据，MacroId:{macroProcess.ProcessSequence.FabName}");
            }
            //推料,第1段的第一个ptp
            ArmExecutionData pushArmExecutionData = armExecutionData[0];
            //靠近，第1段的第2个line 
            ArmExecutionData approchArmExecutionData = armExecutionData[1];

            void setExtAxisVal(IList<ArmExecutionData> exeDataList, double extVal)
            {
                //最后一个PTP
                TargetPoint lastPtpPoint = null;
                foreach (ArmExecutionData approchData in exeDataList)
                {
                    if (approchData.Type == ArmExecutionData.Types.Type.Ptp)
                    {
                        foreach (var tp in approchData.TargetPoint)
                        {
                            tp.ExternalAxis[0] = extVal;
                            //默认给100
                            if (tp.Cnt <= 0)
                            {
                                tp.Cnt = 100;
                            }
                            lastPtpPoint = tp;
                        }
                    }
                }
                //最后一个PTP精确到达
                if (lastPtpPoint != null)
                {
                    lastPtpPoint.Cnt = 0;
                }
            }

            if (approchArmExecutionData.Type != ArmExecutionData.Types.Type.Line)
            {
                return approachScriptProcess;
            }

            //靠近的规划数据
            Robim.Data.Process.Process approchDataProcess = new Robim.Data.Process.Process();
            approchDataProcess.ArmExecutePlan = new ProcArmExecutePlan();
            if (pushArmExecutionData != null)
            {
                //把推料中机械臂运动延迟到靠近
                approchDataProcess.ArmExecutePlan.ArmExecutionData.Add(pushArmExecutionData);
            }
            approchDataProcess.ArmExecutePlan.ArmExecutionData.Add(approchArmExecutionData);
            //使用推料的外部轴
            //提取最后一个外部轴
            TargetPoint lastPushPoint = pushArmExecutionData.TargetPoint.Last();
            //TODO 可能有多个外部轴
            double curtExtVal = lastPushPoint.ExternalAxis[0];

            //靠近的后处理
            Robim.Data.Process.Process approchScriptProcess = new Robim.Data.Process.Process();
            approchScriptProcess.ProcessSequence = new ProcessSequence();
            approchScriptProcess.ProcessSequence.Name = $"RP_ApproachArm";
            approchScriptProcess.ProcessSequence.ProcessList.Add(BuildResetStepCmdProces());


            //1 Safe			安全引线 ptp+line
            //2 ToolOp_Lead 飞弧开启点 tool_operation / FlyArc / 1
            //3 Lead_On 飞弧到起弧段 line
            //4 ToolOp_On       起弧点 tool_operation/ Open_Cutting / 1
            //5 On_Near 密集点 line
            //6 Cut             切割段 line
            //7 ToolOp_Close 关弧点 tool_operation / Open_Cutting / 0
            //8 Close 关弧引线 line
            //9 Safe            安全引线 line

            setExtAxisVal(approchDataProcess.ArmExecutePlan.ArmExecutionData, curtExtVal);
            approchScriptProcess.ProcessSequence.ProcessList.Add(approchDataProcess);

            // 飞行起弧靠近到2 ToolOp_Lead
            // 不是飞行起弧靠近到 4 ToolOp_On 
            if (enableFlyingStart && oneCutGroupProcess.ProcessSequence.ProcessList.Count > 3)
            {
                var proc3 = oneCutGroupProcess.ProcessSequence.ProcessList[2];
                if(proc3.ArmExecutePlan != null && proc3.HasTag("Lead_On"))
                {
                    var proc3Clone = proc3.Clone();
                    setExtAxisVal(proc3Clone.ArmExecutePlan.ArmExecutionData, curtExtVal);
                    approchScriptProcess.ProcessSequence.ProcessList.Add(proc3Clone);
                }
            }

            approchScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " WAIT (DI[25]=OFF)" } });
            approachScriptProcess.ProcessSequence.ProcessList.Add(approchScriptProcess);

            return approachScriptProcess;
        }


        /// <summary>
        /// 从macro的process中提取出切割步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public static Robim.Data.Process.Process GetCuttingProcess(Robim.Data.Process.Process process)
        {
            Robim.Data.Process.Process macroScriptProcess = new Data.Process.Process();
            macroScriptProcess.ProcessSequence = new ProcessSequence();
            Robim.Data.Process.Process macroProcess = process;
            for (int cutIdx = 0; cutIdx < macroProcess.ProcessSequence.ProcessList.Count; cutIdx++)
            {
                //每一刀
                Robim.Data.Process.Process cutProcess = new Data.Process.Process() { ProcessSequence = new ProcessSequence() };

                var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[cutIdx];
                //第一段是推料、靠近，后面是开关弧、切割
                int cutStartIdx = 1;
                //重置单步指令
                cutProcess.ProcessSequence.ProcessList.Add(BuildResetStepCmdProces());
                for (; cutStartIdx < oneCutGroupProcess.ProcessSequence.ProcessList.Count; cutStartIdx++)
                {
                    Robim.Data.Process.Process fabProcess = oneCutGroupProcess.ProcessSequence.ProcessList[cutStartIdx];
                    if (fabProcess.ProcessCase == Robim.Data.Process.Process.ProcessOneofCase.ArmExecutePlan)
                    {
                        foreach (var armExecutionData in fabProcess.ArmExecutePlan.ArmExecutionData)
                        {
                            //外部轴是否有变化
                            //TODO 目前只有PTP会动外部轴
                            if (armExecutionData.Type == Robim.Data.Process.ArmExecutionData.Types.Type.Ptp)
                            {
                                double firstExtAxisVal = armExecutionData.TargetPoint.First().ExternalAxis[0];
                                double lastExtAxisVal = armExecutionData.TargetPoint.Last().ExternalAxis[0];
                                if (Math.Abs(firstExtAxisVal - lastExtAxisVal) > 0.001)
                                {
                                    //使用最后一个ptp的外部轴， 外部轴到位后再执行这一段
                                    foreach (var targetPoint in armExecutionData.TargetPoint)
                                    {
                                        targetPoint.ExternalAxis[0] = lastExtAxisVal;
                                    }
                                    //插入一个子程序, 执行G2，G3同步
                                    macroScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process()
                                    {
                                        ExecuteSrc = new ProcExecuteSrc()
                                        {
                                            Operation = ProcExecuteSrc.Types.Operation.Run,
                                            Src = new SrcFile()
                                            {
                                                Name = $"RP_PUSH_IN_CUT(({Math.Round(lastExtAxisVal - firstExtAxisVal, 3).ToString("F3")}))",
                                            }
                                        }
                                    });
                                }
                            }
                        }
                    }
                    macroScriptProcess.ProcessSequence.ProcessList.Add(fabProcess);
                }
                cutProcess.ProcessSequence.Name = "RP_CUT";
                macroScriptProcess.ProcessSequence.ProcessList.Add(cutProcess);
            }
            return macroScriptProcess;
        }

        /// <summary>
        /// 推料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        public ActionResult PushToCuttingPosition(Robim.Data.Process.Process process)
        {
            var pushProcess = GetPushToCuttingPositionProcess(process);
            if (null == pushProcess.process)
            {
                return ResultError;
            }

            var processSeqence = new Robim.Data.Process.Process()
            {
                ProcessSequence = new ProcessSequence
                {
                    Name = "RP_Push",
                    ProcessList =
                    {
                        pushProcess.process
                    }
                }
            };
            //.RpRobotInterface.Move(pushProcess);

            var ret = DoProcess(processSeqence);
            ret.Data = Any.Pack(new FloatValue { Value = (float)pushProcess.extVal });

            return ret;
        }


        /// <summary>
        /// 机械臂靠近
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public ActionResult ApproachArm(Robim.Data.Process.Process process, CancellationToken token, bool enableFlyingStart = false)
        {
            var ApproachProcess = GetApproachArmProcess(process, enableFlyingStart);
            if (null == ApproachProcess)
            {
                return ResultError;
            }

            Robim.Data.Process.Process processSeqence = null;
            if (process.ProcessCase == Data.Process.Process.ProcessOneofCase.ProcessSequence)
            {
                processSeqence = ApproachProcess;
                processSeqence.ProcessSequence.Name = "RP_ApproachArm";
            }
            else
            {
                processSeqence = new Robim.Data.Process.Process()
                {
                    ProcessSequence = new ProcessSequence
                    {
                        Name = "RP_ApproachArm",
                        ProcessList =
                    {
                        ApproachProcess
                    }
                    }
                };
            }
            //CutRobot.RpRobotInterface.Move(ApproachProcess);

            return DoProcess(processSeqence, "", token);
        }

        /// <summary>
        /// 起弧切割
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public ActionResult Cut(Robim.Data.Process.Process process)
        {
            var cuttingProcess = GetCuttingProcess(process);
            if (null == cuttingProcess)
            {
                return ResultError;
            }

            var processSeqence = new Robim.Data.Process.Process()
            {
                ProcessSequence = new ProcessSequence
                {
                    Name = "RP_Cut",
                    ProcessList =
                    {
                        cuttingProcess
                    }
                }
            };

            //CutRobot.RpRobotInterface.Move(cuttingProcess);

            return DoProcess(processSeqence);
        }





        /// <summary>
        /// 开弧
        /// </summary>
        /// <returns>ResultOk或其他错误信息</returns>
        public ActionResult OpenCutting()
        {

            return ResultOk;
        }

        /// <summary>
        /// 关弧
        /// </summary>
        /// <returns>ResultOk或其他错误信息</returns>
        public ActionResult CloseCutting()
        {

            return ResultOk;
        }

        /// <summary>
        /// 读取点激光测量值
        /// </summary>
        /// <param name="value"></param>
        /// <returns>ResultOk或其他错误信息</returns>
        public ActionResult ReadPointLaser(out float value)
        {
            value = 0;
            return ResultOk;
        }


        /// <summary>
        /// 写型材&套料信息至plc
        /// </summary>
        /// <param name="nest"></param>
        /// <returns></returns>
        public ActionResult WritePlcNestInfo(Robim.Data.Process.Cutting.Nest nest, Robim.Data.Process.Cutting.ProcessType? processType = null)
        {
            Robim.Device.PLC.ProfilePLC plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            try
            {
                if (!plc.WriteNestInfo(nest, processType))
                    return ResultError;
            }
            catch (Exception e)
            {
                return ResultError;
            }

            return ResultOk;
        }


        public ActionResult CanFeed(out bool canFeed)
        {
            canFeed = false;
            return ResultOk;
        }


        /// <summary>
        /// 重置单步指令码, R[120] = 0
        /// </summary>
        /// <returns></returns>
        public static Robim.Data.Process.Process BuildResetStepCmdProces()
        {
            ProcSetVar restStepCmdNum = new ProcSetVar()
            {
                VarPack = new VariablePack()
                {
                    VarType = VariableType.R,
                    Address = 120,
                }
            };
            restStepCmdNum.VarPack.Vars.Add(new Variable()
            {
                Type = Variable.Types.DataType.Int,
                IntValue = 0,
            });
            return new Robim.Data.Process.Process() { SetVar = restStepCmdNum };
        }


        /// <summary>
        /// 型材下料
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public ActionResult ProfileDischarge(float profileRestLen)
        {
            Robim.Data.Process.Process scriptProcess =  new Robim.Data.Process.Process()
            {
                ProcessSequence = new ProcessSequence
                {
                    Name = "RP_PROFILE_DISCHARGE",
                }
            };
            scriptProcess.ProcessSequence.ProcessList.Add(new Data.Process.Process() { ExecuteSrc = new ProcExecuteSrc()
            {
                Operation = ProcExecuteSrc.Types.Operation.Upload,
                Src = new SrcFile()
                {
                    Name = "RP_PROFILE_DISCHARGE",
                    Content = new ProfileCutNestDischargeScript()
                    {
                        ProfileRestLen = profileRestLen
                    }.Print().ToString()
                }
            }});
            return DoProcess(scriptProcess);
        }



        // --------- 单步模式 ----------
        // 1上料至辊道
        // DoProcess
        // 2夹持进料
        // DoProcess
        // 3推料
        // DoProcess
        // 4压辊测量
        // ....
        // 5激光测量
        // ..
        // 6机械臂靠近
        // 7起弧切割
        // 8出料
        // 移位切割
        // 重新切割
        // 取消
        // 重新执行宏
        // 回Home点
        // --------- 手动控制 ----------
        // --------- 进料 ---------
        // 夹持器向前
        // 夹持器向后
        // 开启/关闭夹持器
        // 夹持器回零
        // 夹持器啮合/夹持器取消啮合
        // --------- 切割 ---------
        // 切割室进料
        // 切割室出料
        // 开启/关闭垂直压辊
        // 开启/关闭水平压辊
        // 机械臂回原位
        // 机械臂回检修位
        // 关闭/打开等离子电源
        // 开启除尘
        // --------- 切割 ---------
        // 出料板链前进
        // 出料板链后退
        // 板链啮合/取消啮合
    }
}
