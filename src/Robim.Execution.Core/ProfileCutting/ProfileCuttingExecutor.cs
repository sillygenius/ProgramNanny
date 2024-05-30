using Google.Protobuf;
using Robim.Data.Process;
using Robim.Device.Robot;
using Robim.Device.Robot.ArmScript.Act.Fanuc;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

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
        /// <returns>返回多刀的推料</returns>
        public static Robim.Data.Process.Process GetPushToCuttingPositionProcess(Robim.Data.Process.Process process)
        {
            //// 第1段
            ////Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData =
            ////    process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;

            //Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData =
            //    process.ProcessSequence.ProcessList[0]
            //    .ProcessSequence.ProcessList[0].
            //    ArmExecutePlan.ArmExecutionData;

            //// 推料,第1段的第一个ptp
            //ArmExecutionData pushArmExecutionData = armExecutionData[0];
            //if (pushArmExecutionData.Type == ArmExecutionData.Types.Type.Ptp)
            //{
            //    //推料的规划数据
            //    Robim.Data.Process.Process pushDataProcess = new Robim.Data.Process.Process();
            //    pushDataProcess.ArmExecutePlan = new ProcArmExecutePlan();
            //    pushDataProcess.ArmExecutePlan.ArmExecutionData.Add(pushArmExecutionData);
            //    return pushDataProcess;
            //}

            //return null;

            Robim.Data.Process.Process pushScriptProcess = new Data.Process.Process();
            pushScriptProcess.ProcessSequence = new ProcessSequence();
            Robim.Data.Process.Process macroProcess = process;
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
                double extVal = lastPushPoint.ExternalAxis[0];
                string extValStr = Math.Round(extVal, 3).ToString("F3");
                ontCutPushScriptProcess.ProcessSequence.ProcessList.Add(new Robim.Data.Process.Process()
                {
                    ExecuteSrc = new ProcExecuteSrc()
                    {
                        Src = new SrcFile()
                        {
                            Name = ontCutPushScriptProcess.ProcessSequence.Name,
                            //直接使用写好的后处理模板
                            //Content = ProfileCutPushScript.TEMPLATE
                            //.Replace("<ProgName>", ontCutPushScriptProcess.ProcessSequence.Name)
                            //.Replace("<CreateDate>", DateTime.Now.ToString("yy-MM-dd"))
                            //.Replace("<CreateTime>", DateTime.Now.ToString("HH:mm:ss"))
                            //.Replace("<PushVal>", extValStr)
                            Content = new ProfileCutPushScript()
                            {
                                ProgName =  "RP_ApproachArm",
                                PushVal = extVal
                            }.Print().ToString()
                        }
                    }
                });
                pushScriptProcess.ProcessSequence.ProcessList.Add(ontCutPushScriptProcess);
            }
            return pushScriptProcess;
        }


        /// <summary>
        /// 从macro的process中提取出靠近步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public static Robim.Data.Process.Process GetApproachArmProcess(Robim.Data.Process.Process process)
        {
            //// 第1段
            //Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData =
            //    process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;

            ////靠近，第1段的第2个line
            //ArmExecutionData approchArmExecutionData = armExecutionData[1];
            //if (approchArmExecutionData.Type == ArmExecutionData.Types.Type.Line)
            //{
            //    //靠近的规划数据
            //    Robim.Data.Process.Process approchDataProcess = new Robim.Data.Process.Process();
            //    approchDataProcess.ArmExecutePlan = new ProcArmExecutePlan();
            //    approchDataProcess.ArmExecutePlan.ArmExecutionData.Add(approchArmExecutionData);
            //    return approchDataProcess;

            //}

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
                //靠近，第1段的第2个ArmExecutionData
                ArmExecutionData approchArmExecutionData = armExecutionData[1];
                if (approchArmExecutionData.Type == ArmExecutionData.Types.Type.Line)
                {
                    //靠近的规划数据
                    Robim.Data.Process.Process approchDataProcess = new Robim.Data.Process.Process();
                    approchDataProcess.ArmExecutePlan = new ProcArmExecutePlan();
                    if (pushArmExecutionData != null)
                    {
                        //把推料中机械臂运动延迟到靠近, 保证推料过程中机械臂不动
                        approchDataProcess.ArmExecutePlan.ArmExecutionData.Add(pushArmExecutionData);
                    }
                    approchDataProcess.ArmExecutePlan.ArmExecutionData.Add(approchArmExecutionData);
                    //靠近的后处理
                    Robim.Data.Process.Process approchScriptProcess = new Robim.Data.Process.Process();
                    approchScriptProcess.ProcessSequence = new ProcessSequence();
                    approchScriptProcess.ProcessSequence.Name = $"RP_APPROCH";
                    approchScriptProcess.ProcessSequence.ProcessList.Add(BuildResetStepCmdProces());
                    approchScriptProcess.ProcessSequence.ProcessList.Add(approchDataProcess);
                    approachScriptProcess.ProcessSequence.ProcessList.Add(approchScriptProcess);
                }
            }
            return approachScriptProcess;
        }

        /// <summary>
        /// 从macro的process中提取出切割步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public static Robim.Data.Process.Process GetCuttingProcess_old(Robim.Data.Process.Process process)
        {
            //// 从第二段开始
            //Robim.Data.Process.Process cuttingProcess = new Data.Process.Process
            //{
            //    ProcessSequence = new ProcessSequence()
            //};

            //for (int cutStartIdx = 1; cutStartIdx < process.ProcessSequence.ProcessList.Count; cutStartIdx++)
            //{
            //    Robim.Data.Process.Process atomincProcess = process.ProcessSequence.ProcessList[cutStartIdx];
            //    if (atomincProcess.ArmExecutePlan != null && atomincProcess.ArmExecutePlan.ArmPlanData != null)
            //    {
            //        atomincProcess.ArmExecutePlan.ArmPlanData.Clear();
            //    }
            //    cuttingProcess.ProcessSequence.ProcessList.Add(atomincProcess);
            //}

            //return cuttingProcess;
            
            Robim.Data.Process.Process macroScriptProcess = new Data.Process.Process();
            macroScriptProcess.ProcessSequence = new ProcessSequence();
            Robim.Data.Process.Process macroProcess = process;
            for (int cutIdx = 0; cutIdx < macroProcess.ProcessSequence.ProcessList.Count; cutIdx++)
            {
                //每一刀
                Robim.Data.Process.Process cutProcess = new Data.Process.Process() {ProcessSequence = new ProcessSequence() };

                var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[cutIdx];
                //第一段是推料、靠近，后面是开关弧、切割
                int cutStartIdx = 1;
                //重置单步指令
                cutProcess.ProcessSequence.ProcessList.Add(BuildResetStepCmdProces());
                for (; cutStartIdx < oneCutGroupProcess.ProcessSequence.ProcessList.Count; cutStartIdx++)
                {
                    Robim.Data.Process.Process atomincProcess = oneCutGroupProcess.ProcessSequence.ProcessList[cutStartIdx];
                    if (atomincProcess.ArmExecutePlan != null && atomincProcess.ArmExecutePlan.ArmPlanData != null)
                    {
                        atomincProcess.ArmExecutePlan.ArmPlanData.Clear();
                    }
                    cutProcess.ProcessSequence.ProcessList.Add(atomincProcess);
                }
                cutProcess.ProcessSequence.Name = "RP_CUT";
                macroScriptProcess.ProcessSequence.ProcessList.Add(cutProcess);
            }
            return macroScriptProcess;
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
                    //if (cutProcess.ArmExecutePlan != null && cutProcess.ArmExecutePlan.ArmPlanData != null)
                    //{
                    //    cutProcess.ArmExecutePlan.ArmPlanData.Clear();
                    //}
                    //macroScriptProcess.ProcessSequence.ProcessList.Add(fabProcess);
                    if (fabProcess.ProcessCase == Robim.Data.Process.Process.ProcessOneofCase.ArmExecutePlan)
                    {
                        //Process newFabProcess = fabProcess.Clone();
                        //newFabProcess.ArmExecutePlan.ArmExecutionData.Clear();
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
                            //newFabProcess.ArmExecutePlan.ArmExecutionData.Add(armExecutionData);
                            //macroScriptProcess.ProcessSequence.ProcessList.Add(newFabProcess);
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
            if (null == pushProcess)
            {
                return ResultError;
            }

            var processSeqence = new Robim.Data.Process.Process()
            {
                ProcessSequence = new ProcessSequence
                {
                    Name = "PushToCuttingPosition",
                    ProcessList =
                    {
                        pushProcess
                    }
                }
            };
            //.RpRobotInterface.Move(pushProcess);

            return DoProcess(processSeqence);
        }


        /// <summary>
        /// 机械臂靠近
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public ActionResult ApproachArm(Robim.Data.Process.Process process)
        {
            var ApproachProcess = GetPushToCuttingPositionProcess(process);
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

            return DoProcess(processSeqence);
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
        public ActionResult WritePlcNestInfo(Robim.Data.Process.Cutting.Nest nest)
        {
            Robim.Device.PLC.ProfilePLC plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
            try
            {
                if (!plc.WriteNestInfo(nest))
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
