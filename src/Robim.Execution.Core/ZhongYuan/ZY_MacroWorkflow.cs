using MathNet.Numerics.LinearAlgebra;
using Newtonsoft.Json;
using PointLaser;
using Robim.Data;
using Robim.Data.Math;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using RP.Common.Json;
using RP.Log;
using System.Text;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.ZhongYuan
{
    public class MacroWorkflow : Robim.Execution.ProfileCutting.MacroWorkflow
    {
        //进料压辊距离阈值
        private static float[] IN_ROLLER_DIS_ARR = [-3940 + 2000, -3940 + 2000 + 20];
        //出料压辊距离阈值
        private static float[] OUT_ROLLER_DIS_ARR = [-3940 + 2000 + 1520, -3940 + 2000 + 1520 + 20];

        public MacroWorkflow(MacroContext macroContext, PartWorkflow partWorkflow) : base(macroContext, partWorkflow)
        {

        }

        public override void Initialize()
        {
            //AddChildActivity()
            AddChildActivity(Actions.FeedToRollBed, PushToCuttingPosition);
            AddChildActivity(Actions.MeasureLaserPoint, MeasureLaserPointV2, false);
            AddChildActivity(Actions.LaserPointCompensation, LaserPointCompensationV2, false);
            AddChildActivity(Actions.Cut, Cut);
            AddChildActivity(Actions.MoveToHomePosition, ArmHome, false);
            AddChildActivity(Actions.CartMoveToHomePosition, CartHome, false);
            AddChildActivity(Actions.PushToCuttingPosition, PushCoarsePositioning, false);
            AddChildActivity(Actions.DownPressureRoller, PushFinePositioning, false);
            AddChildActivity(Actions.UnloadProfile, Blanking, false);
        }

        protected async Task<ActivityResult> ArmHome(MacroContext activityContext)
        {
            var homeJointState = new JointState();
            homeJointState.Position.AddRange(Robim.Device.Robot.RobotPlannerCfg.StartJointState.Position);

            var homeJoint = new ProcArmP2P();
            homeJoint.Positions.AddRange(homeJointState.Position);


            // 取当前机械臂位置
            var cut_robot = NestWorkflow.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var cutJointState = cut_robot.RpRobotInterface.GetJointState();
            var curJointState = new JointState();
            curJointState.Position.AddRange(cutJointState.Position.Where((x, i) => i > 0));
            curJointState.Position.Add(cutJointState.Position.FirstOrDefault());

            var startJoint = new ProcArmP2P();
            startJoint.Positions.AddRange(curJointState.Position);

            var proc = new RDP.Process
            {
                ProcessSequence = new ProcessSequence
                {
                    Name = "RP_GO_HOME",
                    ProcessList =
                    {
                        new RDP.Process()
                        {
                            ArmP2P = startJoint,
                        },
                        new RDP.Process()
                        {
                            ArmP2P = homeJoint,
                        }
                    }
                }
            };

            if (NestWorkflow.Nest == null)
                throw new Exception("没有当前任务!");

            var workpiece = NestWorkflow.Nest?.Workpiece.Clone();
            var workpiecePose = workpiece?.OriginPose.Clone();
            //调整工件位置
            if (workpiecePose?.Orientation.W == -1)
            {
                workpiecePose.Position.Y = -workpiecePose.Position.Y;
                workpiecePose.Position.Z = -workpiecePose.Position.Z;
                workpiecePose.Orientation.W = 1;
            }
            workpiece.OriginPose = workpiecePose;
            RDP.Project project = new()
            {
                Workpiece = workpiece,
                Process = proc,
            };


            var proc_planned = await cut_robot.Planner.PlanAndGetResultAsync(project);

            if (null == proc_planned)
            {
                this.LogError($"回Home规划失败！");
                return ActivityResult.Failed;
            }

            var ar = NestWorkflow.Executor.DoProcess(proc_planned.Process, "", CancellationToken);
            return Activity.ToActivityResult(ar);

        }


        /// <summary>
        /// 推料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override async Task<ActivityResult> PushToCuttingPosition(MacroContext activityContext)
        {
            this.LogInfo($"Start PushToCuttingPosition----------------------------------MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            Robim.Data.Process.Process pushScriptProcess = new Data.Process.Process();
            pushScriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            pushScriptProcess.ProcessSequence.Name = "RP_PUSH";
            Robim.Data.Process.Process macroProcess = GetWorkProcess(Macro);
            //
            RDP.Process pushPlanProcess = new Robim.Data.Process.Process()
            {
                ArmExecutePlan = new ProcArmExecutePlan()
            };
            var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[0];
            Google.Protobuf.Collections.RepeatedField<RDP.ArmExecutionData> armExecutionData = oneCutGroupProcess.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;
            RDP.ArmExecutionData firstArmExecutionData = armExecutionData[0];
            if (firstArmExecutionData.Type != RDP.ArmExecutionData.Types.Type.Ptp)
            {
                throw new Exception($"未匹配到推料对应的规划数据，MacroId:{macroProcess.ProcessSequence.FabName}");
            }
            RDP.TargetPoint fistPushPoint = firstArmExecutionData.TargetPoint.First();
            //取最后一个带你的外部轴值
            RDP.TargetPoint lastPushPoint = firstArmExecutionData.TargetPoint.Last();
            double extVal = lastPushPoint.ExternalAxis[1];
            string extValStr = Math.Round(extVal, 3).ToString("F3");
            this.LogDebug($"推料外部轴位置：{extVal:F3}");
            //先动外部轴
            //pushPlanProcess.ArmExecutePlan.ArmExecutionData.Add(new ArmExecutionData()
            //{
            //    Type = ArmExecutionData.Types.Type.Ptp,
            //    TargetPoint = {
            //        new TargetPoint()
            //        {
            //            ExternalAxis = { fistPushPoint.ExternalAxis[0], extVal },
            //            Positions = { fistPushPoint.Positions }
            //        }
            //    }
            //});
            //再动本体
            //foreach (TargetPoint targetPoint in firstArmExecutionData.TargetPoint)
            //{
            //    pushPlanProcess.ArmExecutePlan.ArmExecutionData.Add(new ArmExecutionData()
            //    {
            //        Type = ArmExecutionData.Types.Type.Ptp,
            //        TargetPoint = {
            //            new TargetPoint()
            //            {
            //                ExternalAxis = {targetPoint.ExternalAxis[0], extVal },
            //                Positions = { targetPoint.Positions}
            //            }
            //        }
            //    });
            //}
            //TODO 添加偏移字段
            pushScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " !PR[30]=LPOS - LPOS" } });
            pushScriptProcess.ProcessSequence.ProcessList.Add(pushPlanProcess);
            //推料轴值
            pushScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[200]={extValStr}" } });
            //型材长度
            string rawLenStr = Math.Round(NestWorkflow.Nest.Profile.RawLength, 3).ToString("F3");
            pushScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[202]={rawLenStr}" } });
            //宏位置 1:左 2：中 3：右
            RDP.Cutting.Macro macro = activityContext.Data;
            int macroPosition;
            if (macro.Position == RDP.Cutting.Macro.Types.Position.Left)
            {
                macroPosition = 3;
            }
            else if (macro.Position == RDP.Cutting.Macro.Types.Position.Mid)
            {
                macroPosition = 2;
            }
            else
            {
                macroPosition = 1;
            }
            pushScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[201]={macroPosition}" } });
            pushScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[17]=800" } });
            //推料时间
            //double pushSeconds = (extVal + NestWorkflow.Nest.Profile.RawLength) / 160;
            pushScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[243]=120" } });
            //pushScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[204]={Math.Round(pushSeconds, 3).ToString("F3")}" } });
            //if (macro.Position == RDP.Cutting.Macro.Types.Position.Right)
            //{
            //    pushScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_PUSH_V2" } });
            //}
            //else
            //{
            pushScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_PUSH_V2" } });
            //}

            Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(pushScriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }
            this.LogInfo($"End PushToCuttingPosition.----------------------------------MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");

            // 等待后处理执行完成
            var robot = NestWorkflow.Executor.CutRobot;
            var waitResp = await robot.WaitForScriptFinish(CancellationToken);
            this.LogInfo($"End PushToCuttingPosition.----------------------------------MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");

            if (waitResp != Device.Robot.Robot.WaitResult.Ok)
            {
                return ActivityResult.Failed;
            }
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 粗定位
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> PushCoarsePositioning(MacroContext activityContext)
        {
            var m = activityContext.Data as Macro;
            var cutIndex = activityContext.HasParam("cutIndex") ? activityContext.GetParam<int>("cutIndex") : 0;
            var pos200 = m.PlannedProcess.ProcessSequence.ProcessList[cutIndex].ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[0].TargetPoint.Last().ExternalAxis[1];
            var scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_PUSH_MACRO";
            this.LogWarn($"宏粗定位...");

            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[200]={pos200} " } });
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[201]= {(m.Position == Macro.Types.Position.Right ? "1" : "2")}" } });
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[202]= {NestWorkflow.Nest.Profile.RawLength}" } });
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_PUSH_V2_MACRO" } });
            var ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            var robot = NestWorkflow.Executor.CutRobot;
            var waitResp = await robot.WaitForScriptFinish(CancellationToken);
            if (waitResp != Device.Robot.Robot.WaitResult.Ok)
            {
                return ActivityResult.Failed;
            }
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 精定位
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> PushFinePositioning(MacroContext activityContext)
        {
            var m = activityContext.Data as Macro;
            var cutIndex = activityContext.HasParam("cutIndex") ? activityContext.GetParam<int>("cutIndex") : 0;
            var pos200 = 0d;
            if (m.PlannedProcess.ProcessSequence.ProcessList.Count > cutIndex + 1)
                pos200 = m.PlannedProcess.ProcessSequence.ProcessList[cutIndex].ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[0].TargetPoint.Last().ExternalAxis[1];
            else
                pos200 = m.PlannedProcess.ProcessSequence.ProcessList[cutIndex].ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[0].TargetPoint.First().ExternalAxis[1];

            //检查当前推料是否和上一刀推料数据一致
            if (cutIndex > 0)
            {
                var lastCutPos200 = m.PlannedProcess.ProcessSequence.ProcessList[cutIndex - 1].ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[0].TargetPoint.Last().ExternalAxis[1];
                if (pos200 == lastCutPos200)
                    return ActivityResult.Completed;
            }

            var scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_PUSH_ADJUST";
            this.LogWarn($"宏精定位...");

            //scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[243]=160" } });
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[200]={pos200} " } });
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[201]= {(m.Position == Macro.Types.Position.Right ? "1" : "2")}" } });
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[202]= {NestWorkflow.Nest.Profile.RawLength}" } });
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_PUSH_V2_ADJUST" } });
            var ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            var robot = NestWorkflow.Executor.CutRobot;
            var waitResp = await robot.WaitForScriptFinish(CancellationToken);
            if (waitResp != Device.Robot.Robot.WaitResult.Ok)
            {
                return ActivityResult.Failed;
            }
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 下料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> Blanking(MacroContext activityContext)
        {
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_BLANKING";
            this.LogWarn($"下料...");

            var m = activityContext.Data as Macro;
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_PUSH_V2_BLANKING" } });
            Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            var robot = NestWorkflow.Executor.CutRobot;
            var waitResp = await robot.WaitForScriptFinish(CancellationToken);
            if (waitResp != Device.Robot.Robot.WaitResult.Ok)
            {
                return ActivityResult.Failed;
            }
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 小车回Home点
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> CartHome(MacroContext activityContext)
        {
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_CartHome";
            this.LogWarn($"下料。");

            var m = activityContext.Data as Macro;
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_PUSH_V2_CART_HOME" } });
            Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            var robot = NestWorkflow.Executor.CutRobot;
            var waitResp = await robot.WaitForScriptFinish(CancellationToken);
            if (waitResp != Device.Robot.Robot.WaitResult.Ok)
            {
                return ActivityResult.Failed;
            }
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 点激光补偿
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> LaserPointCompensationV2(MacroContext activityContext)
        {
            var robot = activityContext.Executor.CutRobot;

            //机器人坐标系下，外部轴实际方向
            double[] translation = { -0.00916534, 0.99991653, -0.00910613 };

            // 将数组转换为 Vector<double>
            var axis = Vector<double>.Build.DenseOfArray(translation);

            // 实例化 Compensate 类
            var compensate = new Compensate(axis, 90.6);

            var laserProcess = activityContext.Data.LaserMeasurementProcess;
            var macroProcess = activityContext.Data.PlannedProcess;

            var leftPlane = new Compensate.PlaneData();
            var middlePlane = new Compensate.PlaneData();
            var rightPlane = new Compensate.PlaneData();
            if (laserProcess.ProcessSequence.ProcessList.Count == 4)
            {
                foreach (var process in laserProcess.ProcessSequence.ProcessList)
                {
                    switch (process.ProcessSequence.Name)
                    {
                        case "ProfileHLeft":
                            leftPlane = BuildPlane(robot, process, process.ProcessSequence.Name);
                            break;
                        case "ProfileHMid":
                            middlePlane = BuildPlane(robot, process, process.ProcessSequence.Name);
                            //middlePlane.PlanePoints.ForEach(x => x[2] -= 1.2);
                            break;
                        case "ProfileHRight":
                            rightPlane = BuildPlane(robot, process, process.ProcessSequence.Name);
                            break;
                        default:
                            break;
                    }
                }

            }
            else
            {
                throw new Exception("三面的点激光数据不正确!");
            }

            Pose leftPose, rightPose;
            var midQueue = new Queue<Pose>();

            {
                var refSys = macroProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.HasTag("ProfileLeft"))?.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].RefSys;
                //var refSys = laserProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.ProcessSequence.Name =="ProfileHLeft")?.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].RefSys;
                var (leftTransform, _, _) = GetTransform(compensate, leftPlane, middlePlane, rightPlane, refSys);

                leftPose = GetPose(leftTransform);
            }

            {
                var refSys = macroProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.HasTag("ProfileRight"))?.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].RefSys;
                //var refSys = laserProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.ProcessSequence.Name =="ProfileHRight")?.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].RefSys;
                var (_, _, rightTransform) = GetTransform(compensate, leftPlane, middlePlane, rightPlane, refSys);

                rightPose = GetPose(rightTransform);
            }
            {
                foreach (var process in macroProcess.ProcessSequence.ProcessList.Where(x => x.HasTag("ProfileMid")))
                {
                    var refSys = process?.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].RefSys;
                    //var refSys = laserProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.ProcessSequence.Name =="ProfileHMid")?.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].RefSys;
                    var (_, middleTransform, _) = GetTransform(compensate, leftPlane, middlePlane, rightPlane, refSys);
                    var midPose = GetPose(middleTransform);
                    midQueue.Enqueue(midPose);
                }
            }

            //path = Path.Combine(directory, $"{name}_out.json");
            //System.IO.File.WriteAllLines(path, [leftPlane.ToJson(),
            //    rightPlane.ToJson(),
            //    middlePlane.ToJson(),
            //    refFrame.ToJson(),
            //    leftPose.ToJson(),
            //    rightPose.ToJson(),
            //    midPose.ToJson(),
            //    height.ToString(), width.ToString()]);

            //Console.WriteLine($"IdealHeight:{this.Nest.Profile.IdealHeight}({height})");
            //Console.WriteLine($"IdealWidth:{this.Nest.Profile.IdealWidth}({width})");

            var workeProcess = activityContext.Data.PlannedProcess.Clone();

            foreach (var process in workeProcess.ProcessSequence.ProcessList)
            {
                var newPose = new Pose();
                if (process.HasTag("ProfileLeft"))
                {
                    newPose = leftPose;
                }
                else if (process.HasTag("ProfileMid"))
                {
                    newPose = midQueue.Dequeue();
                }
                else if (process.HasTag("ProfileRight"))
                {
                    newPose = rightPose;
                }

                //var workProcessBeforeJosn = Utility.ToJson<RDP.Process>(WorkProcess);
                if (process.ProcessSequence != null)
                    foreach (var p in process.ProcessSequence.ProcessList)
                    {
                        switch (p.ProcessCase)
                        {
                            case RDP.Process.ProcessOneofCase.ArmExecutePlan:
                                foreach (var data in p.ArmExecutePlan.ArmExecutionData)
                                {
                                    switch (data.Type)
                                    {
                                        case ArmExecutionData.Types.Type.Line:
                                            //path = Path.Combine(directory, $"{name}_axis.json");
                                            //System.IO.File.AppendAllLines(path, [data.RefSys.ToJson(), newPose.ToJson()]);
                                            data.RefSys = newPose;
                                            break;
                                        default:
                                            break;
                                    }
                                }
                                break;
                        }
                    }
            }

            //对点激光补偿进行二次补偿
            SinglePointCompensation(workeProcess, this.Macro.Position);
            CheckPointCompensation(workeProcess);

            WorkProcess = workeProcess;

            return await Task.FromResult(ActivityResult.Completed);
        }

        private void CheckPointCompensation(RDP.Process process)
        {
            var points = new List<PlaneFitting.Vector3>
            {
                new(-192.352, -305.877, 688.685),
                new(-192.352, -504.929, 689.997),
                new(156.162, -503.403, 691.734),
                new(156.162, -300.502, 690.219)
            };
            PlaneFitting.FitPlaneToPoints(points, out var normal, out var distance);
        }

        private static Pose GetPose(Matrix<double> middleTransform)
        {
            Pose midPose;
            {
                var m4x4 = new System.Numerics.Matrix4x4();
                for (int i = 0; i < 4; i++)
                {
                    for (int j = 0; j < 4; j++)
                    {
                        m4x4[i, j] = (float)middleTransform[j, i];
                    }
                }
                midPose = m4x4.ToPose();
            }

            return midPose;
        }

        private (Matrix<double> leftTransform, Matrix<double> middleTransform, Matrix<double> rightTransform) GetTransform(Compensate compensate, Compensate.PlaneData leftPlane, Compensate.PlaneData middlePlane, Compensate.PlaneData rightPlane, Pose? refSys)
        {
            var matrix4x4 = refSys.ToMatrix4x4();

            //理想坐标系
            var refFrame = Matrix<double>.Build.Dense(4, 4, 0);

            // 遍历矩阵元素
            for (int i = 0; i < 4; i++)
            {
                for (int j = 0; j < 4; j++)
                {
                    refFrame[i, j] = matrix4x4[j, i];
                }
            }

            var name = DateTime.Now.ToString("yyyy-MM-ddHHmmssfff");
            var directory = Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, $"LaserLogs/{name}");
            if (!System.IO.Directory.Exists(directory))
                Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, $"{name}_in.json");
            (bool isValid, Matrix<double> leftTransform, Matrix<double> rightTransform, Matrix<double> middleTransform, double height, double width) =
                compensate.CalculateAll(leftPlane, rightPlane, middlePlane, refFrame, (double)this.Nest.Profile.IdealHeight, (double)this.Nest.Profile.IdealWidth,
                this.Nest.Profile.IdealHeight / 2 + this.Nest.Profile.ParamD / 2);
            return (leftTransform, middleTransform, rightTransform);
        }

        public void SinglePointCompensation(RDP.Process process, Robim.Data.Process.Cutting.Macro.Types.Position position)
        {
            switch (process.ProcessCase)
            {
                case RDP.Process.ProcessOneofCase.None:
                    break;
                case RDP.Process.ProcessOneofCase.ProcessSequence:
                    foreach (var p in process.ProcessSequence.ProcessList)
                    {
                        SinglePointCompensation(p, position);
                    }
                    break;
                case RDP.Process.ProcessOneofCase.ArmExecutePlan:
                    {
                        var dataList = process.ArmExecutePlan.ArmExecutionData;
                        foreach (var data in dataList)
                        {
                            switch (data.Type)
                            {
                                case ArmExecutionData.Types.Type.Line:
                                    {
                                        FaceType loc;

                                        if (data.TargetPoint[1].Pose.Position.Y < this.Nest.Profile.IdealWidth &&
                                            data.TargetPoint[1].Pose.Position.Y > 0)
                                            loc = FaceType.ProfileHMid;
                                        else if (data.TargetPoint[1].Pose.Position.Y < 0)
                                            loc = FaceType.ProfileHRight;
                                        else
                                            loc = FaceType.ProfileHLeft;

                                        foreach (var targetPoint in data.TargetPoint)
                                        {
                                            if (targetPoint.Pose != null)
                                            {
                                                switch (position)
                                                {
                                                    case Macro.Types.Position.Left:
                                                        switch (loc)
                                                        {
                                                            case FaceType.ProfileHRight:
                                                                targetPoint.Pose.Position.X += 2;
                                                                targetPoint.Pose.Position.Z -= 2;
                                                                break;
                                                            case FaceType.ProfileHLeft:
                                                                targetPoint.Pose.Position.Z -= 2;
                                                                break;
                                                            case FaceType.ProfileHMid:
                                                                targetPoint.Pose.Position.X -= 2;
                                                                break;
                                                            default:
                                                                break;
                                                        }
                                                        break;
                                                    case Macro.Types.Position.Mid:
                                                        break;
                                                    case Macro.Types.Position.Right:
                                                        switch (loc)
                                                        {
                                                            case FaceType.ProfileHRight:
                                                                targetPoint.Pose.Position.X += 2;
                                                                targetPoint.Pose.Position.Z -= 2;
                                                                break;
                                                            case FaceType.ProfileHLeft:
                                                                break;
                                                            case FaceType.ProfileHMid:
                                                                targetPoint.Pose.Position.X += 5;
                                                                break;
                                                            default:
                                                                break;
                                                        }
                                                        break;
                                                    default:
                                                        break;
                                                }

                                                targetPoint.Pose.Position.Y += 1;
                                            }
                                        }
                                    }
                                    break;
                                default:
                                    break;
                            }
                        }
                    }

                    break;
            }
        }


        private Compensate.PlaneData BuildPlane(Device.Robot.Robot robot, RDP.Process process, string faceType)
        {
            var originExternalAxis = process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].TargetPoint[0].Paramters.FirstOrDefault(x => x.Name == "ExternalAxis")?.Value;
            var originExt = JsonConvert.DeserializeObject<double[]>(originExternalAxis);
            var plane = new Compensate.PlaneData
            {
                laserExt = process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].TargetPoint[0].ExternalAxis[0],
                cutExt = originExt[0],
                PlanePoints = new List<Vector<double>>(),
            };
            foreach (var data in process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData)
            {
                switch (data.Type)
                {
                    case ArmExecutionData.Types.Type.Line:
                        {
                            var topPoint = data.TargetPoint.Where(x =>
                                                x.Paramters.Any(x => x.Name == "FaceType" && x.Value == faceType)
                                                && x.Paramters.Any(x => x.Name == "ClosePosition" && x.Value == "Top")
                                                && x.Paramters.Any(x => x.Name == "IsMeasurementPoint" && x.Value == "True")).FirstOrDefault();
                            if (topPoint != null)
                            {
                                float.TryParse(topPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceMaxValue")?.Value, out float maxVlaue);
                                float.TryParse(topPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceMinValue")?.Value, out float minVlaue);
                                var topDistanceNumber1 = topPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceRNumber")?.Value.Split(',')[0];
                                var topDistance1 = robot.RpRobotInterface.ReadVarFloat($"R[{topDistanceNumber1}]");
                                if (topDistance1 < minVlaue || topDistance1 > maxVlaue)
                                    throw new Exception($"点激光测量距离异常{topDistance1}({minVlaue}-{maxVlaue})");

                                var topPositionNumber1 = topPoint?.Paramters.FirstOrDefault(x => x.Name == "PositionPRNumber")?.Value.Split(',')[0];
                                var topPosition1 = robot.RpRobotInterface.ReadVarPose($"PR[{topPositionNumber1}]");
                                var topPose1 = topPosition1.MoveZ(topDistance1);
                                plane.UpperEdge = Vector<double>.Build.DenseOfArray([topPose1.Position.X, topPose1.Position.Y, topPose1.Position.Z]);

                                var topDistanceNumber2 = topPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceRNumber")?.Value.Split(',')[1];
                                var topDistance2 = robot.RpRobotInterface.ReadVarFloat($"R[{topDistanceNumber2}]");

                                if (topDistance2 < minVlaue || topDistance2 > maxVlaue)
                                    throw new Exception($"{faceType}点激光测量距离异常{topDistance2}({minVlaue}-{maxVlaue})");

                                var topPositionNumber2 = topPoint?.Paramters.FirstOrDefault(x => x.Name == "PositionPRNumber")?.Value.Split(',')[1];
                                var topPosition2 = robot.RpRobotInterface.ReadVarPose($"PR[{topPositionNumber2}]");
                                var topPose2 = topPosition2.MoveZ(topDistance2);
                                plane.PlanePoints.Add(Vector<double>.Build.DenseOfArray([topPose2.Position.X, topPose2.Position.Y, topPose2.Position.Z]));
                            }
                        }
                        {
                            var middlePointList = data.TargetPoint.Where(x =>
                                                x.Paramters.Any(x => x.Name == "FaceType" && x.Value == faceType)
                                                && x.Paramters.Any(x => x.Name == "ClosePosition" && x.Value == "Middle")
                                                && x.Paramters.Any(x => x.Name == "IsMeasurementPoint" && x.Value == "True"));
                            foreach (var middlePoint in middlePointList)
                            {
                                if (middlePoint != null)
                                {
                                    float.TryParse(middlePoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceMaxValue")?.Value, out float maxVlaue);
                                    float.TryParse(middlePoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceMinValue")?.Value, out float minVlaue);

                                    var middleDistanceNumber = middlePoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceRNumber")?.Value.Split(',')[0];
                                    var middleDistance = robot.RpRobotInterface.ReadVarFloat($"R[{middleDistanceNumber}]");
                                    //if (middleDistance < minVlaue || middleDistance > maxVlaue)
                                    //    throw new Exception($"{faceType}点激光测量距离异常{middleDistance}({minVlaue}-{maxVlaue})");

                                    var middlePositionNumber = middlePoint?.Paramters.FirstOrDefault(x => x.Name == "PositionPRNumber")?.Value.Split(',')[0];
                                    var middlePosition = robot.RpRobotInterface.ReadVarPose($"PR[{middlePositionNumber}]");
                                    var middlePose = middlePosition.MoveZ(middleDistance);
                                    plane.PlanePoints.Add(Vector<double>.Build.DenseOfArray([middlePose.Position.X, middlePose.Position.Y, middlePose.Position.Z]));
                                }
                            }
                        }
                        {
                            var bottomPoint = data.TargetPoint.Where(x =>
                                                x.Paramters.Any(x => x.Name == "FaceType" && x.Value == faceType)
                                                && x.Paramters.Any(x => x.Name == "ClosePosition" && x.Value == "Bottom")
                                                && x.Paramters.Any(x => x.Name == "IsMeasurementPoint" && x.Value == "True")).FirstOrDefault();
                            if (bottomPoint != null)
                            {
                                float.TryParse(bottomPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceMaxValue")?.Value, out float maxVlaue);
                                float.TryParse(bottomPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceMinValue")?.Value, out float minVlaue);

                                var bottomDistanceNumber1 = bottomPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceRNumber")?.Value.Split(',')[0];
                                var bottomDistance1 = robot.RpRobotInterface.ReadVarFloat($"R[{bottomDistanceNumber1}]");

                                if (bottomDistance1 < minVlaue || bottomDistance1 > maxVlaue)
                                    throw new Exception($"{faceType}点激光测量距离异常{bottomDistance1}({minVlaue}-{maxVlaue})");

                                var bottomPositionNumber1 = bottomPoint?.Paramters.FirstOrDefault(x => x.Name == "PositionPRNumber")?.Value.Split(',')[0];
                                var bottomPosition1 = robot.RpRobotInterface.ReadVarPose($"PR[{bottomPositionNumber1}]");
                                var bottomPose1 = bottomPosition1.MoveZ(bottomDistance1);
                                plane.LowerEdge = Vector<double>.Build.DenseOfArray([bottomPose1.Position.X, bottomPose1.Position.Y, bottomPose1.Position.Z]);

                                var bottomDistanceNumber2 = bottomPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceRNumber")?.Value.Split(',')[1];
                                var bottomDistance2 = robot.RpRobotInterface.ReadVarFloat($"R[{bottomDistanceNumber2}]");
                                if (bottomDistance2 < minVlaue || bottomDistance2 > maxVlaue)
                                    throw new Exception($"点激光测量距离异常{bottomDistance2}({minVlaue}-{maxVlaue})");

                                var bottomPositionNumber2 = bottomPoint?.Paramters.FirstOrDefault(x => x.Name == "PositionPRNumber")?.Value.Split(',')[1];
                                var bottomPosition2 = robot.RpRobotInterface.ReadVarPose($"PR[{bottomPositionNumber2}]");
                                var bottomPose2 = bottomPosition2.MoveZ(bottomDistance2);
                                plane.PlanePoints.Add(Vector<double>.Build.DenseOfArray([bottomPose2.Position.X, bottomPose2.Position.Y, bottomPose2.Position.Z]));
                            }
                        }

                        break;
                    default:
                        break;
                }
            }
            return plane;
        }

        /// <summary>
        /// 点激光测量
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override async Task<ActivityResult> MeasureLaserPoint(MacroContext activityContext)
        {
            this.LogInfo($"Start MeasureLaserPoint.MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            if (activityContext.GetParam<bool>("laser_no_arm_action") == true)
            {
                this.LogWarn($"不实际执行点激光测量.");
                var r = await PositionCompensaionByLaser(activityContext);
                this.LogInfo("End MeasureLaserPoint.");
                return r;
            }

            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_LASER_MEASURE";
            RDP.Cutting.Macro macro = activityContext.Data;
            int laserHeightRegisterAddr = 60;
            int laserPoseRegisterAddr = 230;
            if (!activityContext.GetParam<bool>("use_laser_script") == true)
            {
                this.LogDebug($"使用规划路径进行点激光测量。");
                //初始化
                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_LASER_INIT" } });
                foreach (var onePointProcess in macro.AdjustedProcess.ProcessSequence.ProcessList)
                {
                    //移动
                    scriptProcess.ProcessSequence.ProcessList.Add(onePointProcess);
                    if (onePointProcess.ProcessSequence.Name.StartsWith("measurePoint"))
                    {
                        //设置坐标系
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" UFRAME_NUM=0" } });
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" UTOOL_NUM=10" } });
                        //采集数据
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" WAIT   2.00(sec)" } });
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{laserPoseRegisterAddr++}]=R[112] " } });
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" PR[{laserHeightRegisterAddr++}]=LPOS  " } });
                        //恢复坐标系
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" UFRAME_NUM=1" } });
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" UTOOL_NUM=1" } });
                    }
                    else
                    {
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" --ch:transition" } });
                    }
                }
                ;
            }
            else
            {
                if (activityContext.GetParam<bool>("use_AdjustProcess") == true)
                {
                    this.LogWarn($"使用示教程序进行点激光测量。");
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_LASER_CAL" } });
                }
                else
                {

                    this.LogWarn($"使用示教程序进行点激光测量2。");
                    #region 使用示教程序进行点激光测量2
                    Robim.Data.Process.Process macroProcess = activityContext.Data.PlannedProcess;

                    double? xLeft = null, xRight = null; var isOpenCutting = false;

                    for (int cutIdx = 0; cutIdx < macroProcess.ProcessSequence.ProcessList.Count; cutIdx++)
                    {
                        //每一刀
                        var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[cutIdx];
                        //第一段是推料、靠近，后面是开关弧、切割
                        int cutStartIdx = 1;
                        if (cutIdx > 0)
                        {
                            //第二刀不区分推料、靠近
                            cutStartIdx = 0;
                        }
                        for (; cutStartIdx < oneCutGroupProcess.ProcessSequence.ProcessList.Count; cutStartIdx++)
                        {
                            var process = oneCutGroupProcess.ProcessSequence.ProcessList[cutStartIdx];
                            switch (process.ProcessCase)
                            {
                                case RDP.Process.ProcessOneofCase.ToolOperation:
                                    if (process.ToolOperation.Name == "Open_Cutting")
                                        isOpenCutting = true;
                                    break;
                                case RDP.Process.ProcessOneofCase.ArmExecutePlan:
                                    if (process.ArmExecutePlan.ArmExecutionData[0].TargetPoint[0].Pose != null)
                                        if (isOpenCutting && process.ArmExecutePlan.ArmExecutionData[0].TargetPoint[0].Pose.Position.Y > NestWorkflow.Nest.Profile.IdealWidth)
                                        {
                                            xLeft = process.ArmExecutePlan.ArmExecutionData[0].TargetPoint[0].Pose.Position.X;
                                            isOpenCutting = false;
                                        }
                                        else if (isOpenCutting && process.ArmExecutePlan.ArmExecutionData[0].TargetPoint[0].Pose.Position.Y < 0)
                                        {
                                            xRight = process.ArmExecutePlan.ArmExecutionData[0].TargetPoint[0].Pose.Position.X;
                                            isOpenCutting = false;
                                        }
                                    break;
                                default:
                                    break;
                            }
                            if (xLeft.HasValue && xRight.HasValue)
                                break;
                        }
                    }

                    var m = activityContext.Data as Macro;
                    var refSys = m.PlannedProcess.ProcessSequence.ProcessList[0].ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].RefSys;
                    refSys.Euler = refSys.Orientation.ToEuler();

                    var pos200 = m.PlannedProcess.ProcessSequence.ProcessList[0].ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[0].TargetPoint.Last().ExternalAxis[1];
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[200]={pos200} " } });
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[201]= {(m.Position == Macro.Types.Position.Right ? "1" : "2")}" } });
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[202]= {NestWorkflow.Nest.Profile.RawLength}" } });


                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" PR[51]=LPOS" } });
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" PR[51,1]={Math.Round(refSys.Position.X, 3)}" } });
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" PR[51,2]={Math.Round(refSys.Position.Y, 3)}" } });
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" PR[51,3]={Math.Round(refSys.Position.Z, 3)}" } });
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" PR[51,4]={Math.Round(refSys.Euler.C, 3)}" } });
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" PR[51,5]={Math.Round(refSys.Euler.B, 3)}" } });
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" PR[51,6]={Math.Round(refSys.Euler.A, 3)}" } });
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" UFRAME[1]=PR[51]" } });//用户坐标系

                    var random = new Random();
                    var v = random.Next(-10, 10);
                    switch (macro.Position)
                    {
                        case Macro.Types.Position.Left:
                            xLeft += v;
                            xRight += v;
                            break;
                        case Macro.Types.Position.Mid:
                            break;
                        case Macro.Types.Position.Right:
                            xLeft -= v;
                            xRight -= v;
                            break;
                        default:
                            break;
                    }

                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[248]={Math.Round((decimal)xLeft, 3)} " } });//左翼板X
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[249]={Math.Round((decimal)xRight, 3)} " } });//右翼板X
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[222]={NestWorkflow.Nest.Profile.IdealWidth} " } });//型材宽度
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[223]={NestWorkflow.Nest.Profile.IdealHeight}" } });//型材高度
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_LASER_BORDER" } });

                    #endregion
                }
            }
            Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            var robot = NestWorkflow.Executor.CutRobot;
            var waitResp = await robot.WaitForScriptFinish(CancellationToken);

            if (waitResp != Device.Robot.Robot.WaitResult.Ok)
            {
                return ActivityResult.Failed;
            }
            try
            {
                // 调用补偿计算
                var ar = await PositionCompensaionByLaser(activityContext);
            }
            catch (Exception ex)
            {
                return ActivityResult.Failed;
            }

            this.LogInfo("End MeasureLaserPoint.");
            return ActivityResult.Completed;

        }

        protected async Task<ActivityResult> MeasureLaserPointV2(MacroContext activityContext)
        {
            this.LogInfo($"Start MeasureLaserPoint.MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = "RP_LASER_MEASURE";
            RDP.Cutting.Macro macro = activityContext.Data;
            RDP.Process laserPlanedProces = macro.LaserMeasurementProcess.Clone();
            //每一面
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" DO[27]=ON" } });
            for (int planeIdx = 0; planeIdx < laserPlanedProces.ProcessSequence.ProcessList.Count; planeIdx++)
            {
                var oneSideProcess = laserPlanedProces.ProcessSequence.ProcessList[planeIdx];
                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" !plane_{planeIdx + 1}" } });
                string sideName = oneSideProcess.ProcessSequence.Name;
                Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData = oneSideProcess.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;

                ArmExecutionData? collectExecutionData = null;
                if (armExecutionData.Count > 1)
                {
                    //采集点
                    collectExecutionData = armExecutionData[1];
                    //清除之前的数据
                    foreach (var targetPoint in collectExecutionData.TargetPoint)
                    {
                        string isMeasurementPoint = targetPoint.Paramters.First(x => x.Name == "IsMeasurementPoint").Value;
                        if (isMeasurementPoint == "False")
                        {
                            continue;
                        }
                        Pose pose = targetPoint.Pose;
                        string[] distanceRNumber = targetPoint.Paramters.First(x => x.Name == "DistanceRNumber").Value.Split(",");
                        string[] positionPRNumber = targetPoint.Paramters.First(x => x.Name == "PositionPRNumber").Value.Split(",");
                        foreach (var addr in distanceRNumber)
                        {
                            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{addr}]=0" } });
                        }
                        foreach (var addr in positionPRNumber)
                        {
                            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" PR[{addr}]=LPOS-LPOS" } });
                        }
                        //

                    }
                }
                //过度点
                ArmExecutionData ptpExecutionData = armExecutionData[0];
                //走过度点
                for (int idx = 0; idx < ptpExecutionData.TargetPoint.Count; idx++)
                {
                    TargetPoint ptpPoint = ptpExecutionData.TargetPoint[idx];
                    if (idx >= ptpExecutionData.TargetPoint.Count - 1)
                    {
                        ptpPoint.Cnt = 0;
                    }
                    else
                    {
                        ptpPoint.Cnt = 100;
                    }
                }

                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { ArmExecutePlan = new ProcArmExecutePlan() { ArmExecutionData = { ptpExecutionData } } });
                if (planeIdx == 0)
                {
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" DO[27]=OFF" } });
                    scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" DO[29]=ON" } });
                }

                if (collectExecutionData?.TargetPoint?.Count > 1)
                    foreach (var targetPoint in collectExecutionData.TargetPoint)
                    {
                        targetPoint.Cnt = 0;
                        Pose pose = targetPoint.Pose;
                        string isMeasurementPoint = targetPoint.Paramters.First(x => x.Name == "IsMeasurementPoint").Value;
                        string faceType = targetPoint.Paramters.First(x => x.Name == "FaceType").Value;
                        //走到准备点
                        ArmExecutionData singlePointArmexecutionData = collectExecutionData.Clone();
                        singlePointArmexecutionData.TargetPoint.Clear();
                        singlePointArmexecutionData.TargetPoint.Add(targetPoint);
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { ArmExecutePlan = new ProcArmExecutePlan() { ArmExecutionData = { singlePointArmexecutionData } } });
                        if (isMeasurementPoint == "False")
                        {
                            continue;
                        }
                        //
                        string[] distanceRNumber = targetPoint.Paramters.First(x => x.Name == "DistanceRNumber").Value.Split(",");
                        string[] positionPRNumber = targetPoint.Paramters.First(x => x.Name == "PositionPRNumber").Value.Split(",");
                        //设置数据寄存器地址
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{390}]={distanceRNumber[0]}" } });
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{391}]={positionPRNumber[0]}" } });
                        //设置扫描范围
                        string distanceMinValue = targetPoint.Paramters.First(x => x.Name == "DistanceMinValue").Value;
                        string distanceMaxValue = targetPoint.Paramters.First(x => x.Name == "DistanceMaxValue").Value;
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{393}]={distanceMinValue}" } });
                        scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{394}]={distanceMaxValue}" } });
                        if (faceType == "ProfileHMid")
                        {
                            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_LASER_COLLECT3" } });
                        }
                        else
                        {
                            string closePosition = targetPoint.Paramters.First(x => x.Name == "ClosePosition").Value;
                            //快速寻偏移量
                            int fastSearchOffset = 0;
                            if (closePosition == "Top")
                            {
                                fastSearchOffset = 30;
                            }
                            else if (closePosition == "Bottom")
                            {
                                fastSearchOffset = -30;
                            }
                            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{398}]={fastSearchOffset}" } });
                            if (closePosition == "Top")
                            {
                                //采集边沿点
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{397}]=-50" } });
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_LASER_COLLECT" } });
                                //采集边沿偏移点
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{390}]={distanceRNumber[1]}" } });
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{391}]={positionPRNumber[1]}" } });
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{396}]=-5" } });
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_LASER_COLLECT2" } });
                            }
                            else if (closePosition == "Bottom")
                            {
                                //采集边沿点
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{397}]=50" } });
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_LASER_COLLECT" } });
                                //采集边沿偏移点
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{390}]={distanceRNumber[1]}" } });
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{391}]={positionPRNumber[1]}" } });
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[{396}]=5" } });
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_LASER_COLLECT2" } });
                            }
                            else
                            {
                                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL RP_LASER_COLLECT3" } });
                            }
                        }

                    }

            }

            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" DO[29]=OFF" } });
            Robim.Data.Process.ActionResult ret = await Task.FromResult(activityContext.Executor.DoProcess(scriptProcess, "", CancellationToken));
            if (ret.Ret != RDP.ErrorCode.Ok)
            {
                return ActivityResult.Failed;
            }

            // 等待后处理执行完成
            var robot = NestWorkflow.Executor.CutRobot;
            var waitResp = await robot.WaitForScriptFinish(CancellationToken);

            if (waitResp != Device.Robot.Robot.WaitResult.Ok)
            {
                return ActivityResult.Failed;
            }
            // try
            // {
            //     // 调用补偿计算
            //     var ar = await PositionCompensaionByLaserV2(activityContext);
            // }
            // catch (Exception ex)
            // {
            //     return ActivityResult.Failed;
            // }

            this.LogInfo("End MeasureLaserPoint.");
            return ActivityResult.Completed;

        }

        /// <summary>
        /// 点激光修正工件位置
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> PositionCompensaionByLaser(MacroContext activityContext)
        {
            var robot = activityContext.Executor.CutRobot;
            //string p1 = robot.RpRobotInterface.ReadVar("PR[53]", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_CART);

            // 激光测量点是PR[60]-PR[68],一共9个点
            // 测量值是R[230]-R[238],一共9个值
            RDP.Cutting.AdjustProcessParam adjustProcessParam = new RDP.Cutting.AdjustProcessParam()
            {
                MacroExtraData = Macro.ExtraData,
                Process = Macro.PlannedProcess,
                Profile = this.NestWorkflow.Nest.Profile,
            };
            if (activityContext.GetParam<bool>("use_test_data") == true)
            {
                string paramFileName = @"D:\Downloads\LaserAdjustProcessParam.json";
                adjustProcessParam = Robim.Data.Utility.FromJsonFile<RDP.Cutting.AdjustProcessParam>(paramFileName);
                this.LogDebug($"使用{paramFileName}文件进行点激光补偿。");
                adjustProcessParam.MacroExtraData = Macro.ExtraData;
                adjustProcessParam.Process = Macro.PlannedProcess;
            }
            else
            {
                if (activityContext.GetParam<bool>("use_AdjustProcess") == true)
                {
                    this.LogDebug($"从机械臂R[230-241],RP[60-71]读取激光测量数据");
                    for (int i = 0; i < 13; i++)
                    {
                        float mData = robot.RpRobotInterface.ReadVarFloat($"R[{230 + i}]");
                        adjustProcessParam.MeasurementData.Add(mData);
                        RDP.Pose mPose = robot.RpRobotInterface.ReadVarPose($"PR[{60 + i}]");
                        adjustProcessParam.LaserMeasurementPose.Add(mPose);
                    }
                    // 边沿数值寄存在228和229
                    // 外翼上沿
                    adjustProcessParam.MeasurementData[9] = robot.RpRobotInterface.ReadVarFloat($"R[227]");
                    // 外翼下沿
                    adjustProcessParam.MeasurementData[10] = robot.RpRobotInterface.ReadVarFloat($"R[228]");
                    // 内翼上沿
                    adjustProcessParam.MeasurementData[11] = robot.RpRobotInterface.ReadVarFloat($"R[229]");
                    // 内翼下沿
                    adjustProcessParam.MeasurementData[12] = robot.RpRobotInterface.ReadVarFloat($"R[239]");
                }
                else
                {
                    this.LogDebug($"六楞定位补偿方法：GetCompensationTransform");
                    MeasurePointList1(robot, adjustProcessParam);
                    MeasurePointList2(robot, adjustProcessParam);
                }
            }

            adjustProcessParam.NestParam = NestWorkflow.Nest.NestParam.Clone();
            adjustProcessParam.CutParamList.AddRange(NestWorkflow.Nest.CutParamList);
            if (activityContext.GetParam<bool>("use_AdjustProcess") == true)
            {
                this.LogDebug($"点激光补偿方法：AdjustProcess");
                var identityPose = new RDP.Pose { Position = new Data.Geometry.Point { X = 0, Y = 0, Z = 0 }, Orientation = new Quaternion { X = 0, Y = 0, Z = 0, W = 1 } };
                var originPose = NestWorkflow.Nest.Workpiece.OriginPose.Clone();
                DumpPose("工件位置为:", originPose);
                // 得到推料外部轴的位置
                var exVaule = ExtractMacroMaxPushVal(activityContext.Data.PlannedProcess, 1);
                this.LogDebug($"推料位置为:{exVaule}");

                var worldOriginPoseList = NestWorkflow.Executor.CutRobot.Planner.GetLaserCapPose(
                    new List<RDP.Pose> { identityPose.Clone() },   // cap pose就是张艺工件坐标系下的pose,
                    originPose.Clone(), // workpose就是之前说的 那个oriGin pose,
                                        // tcp pose就是如果你想返回是法兰的POSE， 就给TCP pose, 想获取工具头末端的就给个单位阵
                    identityPose.Clone(),
                    exVaule, // ex就是外部轴值
                    true // 如果你想最后获得的是机器人坐标系下的，就给TRUE
                    );
                worldOriginPoseList[0].Euler = worldOriginPoseList[0].Orientation.ToEuler();
                DumpPose("工件原点世界坐标为:", worldOriginPoseList[0]);
                adjustProcessParam.WorkpieceOriginPose = worldOriginPoseList[0];

                DumpMsg(adjustProcessParam, "LaserAdjustProcessParam.json", true);
                DumpMsg(Macro.PlannedProcess, "BeforeLaserAdjustProcess.json", true);
                //Macro.PlannedProcess = await NestWorkflow.CuttingProcessClient.AdjustProcessAsync(adjustProcessParam);
                WorkProcess = await NestWorkflow.CuttingProcessClient.AdjustProcessAsync(adjustProcessParam);
            }
            else
            {
                this.LogDebug($"六楞定位补偿方法：GetCompensationTransform");
                adjustProcessParam.Position = Macro.Position;
                //Macro.PlannedProcess = await NestWorkflow.CuttingProcessClient.GetCompensationTransformAsync(adjustProcessParam);
                WorkProcess = await NestWorkflow.CuttingProcessClient.GetCompensationTransformAsync(adjustProcessParam);
            }

            //DumpMsg(Macro.PlannedProcess, "AfterLaserAdjustProcess.json", true);
            DumpMsg(WorkProcess, "AfterLaserAdjustProcess.json", true);

            return ActivityResult.Completed;
        }

        private static void MeasurePointList1(Device.Robot.Robot robot, AdjustProcessParam adjustProcessParam)
        {
            //左上楞
            var leftUpData = robot.RpRobotInterface.ReadVarFloat($"R[{250}]");
            adjustProcessParam.MeasurementDataSix.Add(leftUpData);
            var leftUpPose = robot.RpRobotInterface.ReadVarPose($"PR[{73}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftUpPose);

            //左上楞2
            var leftUpData2 = robot.RpRobotInterface.ReadVarFloat($"R[{254}]");
            adjustProcessParam.MeasurementDataSix.Add(leftUpData2);
            var leftUpPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{78}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftUpPose2);

            //左下楞
            var leftDownData = robot.RpRobotInterface.ReadVarFloat($"R[{251}]");
            adjustProcessParam.MeasurementDataSix.Add(leftDownData);
            var leftDownPose = robot.RpRobotInterface.ReadVarPose($"PR[{74}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftDownPose);

            //左下楞2
            var leftDownData2 = robot.RpRobotInterface.ReadVarFloat($"R[{255}]");
            adjustProcessParam.MeasurementDataSix.Add(leftDownData2);
            var leftDownPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{79}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftDownPose2);

            //右上楞
            var rightUpData = robot.RpRobotInterface.ReadVarFloat($"R[{252}]");
            adjustProcessParam.MeasurementDataSix.Add(rightUpData);
            var rightUpPose = robot.RpRobotInterface.ReadVarPose($"PR[{75}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightUpPose);

            //右上楞2
            var rightUpData2 = robot.RpRobotInterface.ReadVarFloat($"R[{256}]");
            adjustProcessParam.MeasurementDataSix.Add(rightUpData2);
            var rightUpPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{80}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightUpPose2);

            //右下楞
            var rightDownData = robot.RpRobotInterface.ReadVarFloat($"R[{253}]");
            adjustProcessParam.MeasurementDataSix.Add(rightDownData);
            var rightDownPose = robot.RpRobotInterface.ReadVarPose($"PR[{76}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightDownPose);

            //右下楞2
            var rightDownData2 = robot.RpRobotInterface.ReadVarFloat($"R[{257}]");
            adjustProcessParam.MeasurementDataSix.Add(rightDownData2);
            var rightDownPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{81}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightDownPose2);

            //腹板中间点
            var middleData = robot.RpRobotInterface.ReadVarFloat($"R[{266}]");
            adjustProcessParam.MeasurementDataSix.Add(middleData);
            var middlePose = robot.RpRobotInterface.ReadVarPose($"PR[{59}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(middlePose);

            //左翼板中间点
            var leftMidData = robot.RpRobotInterface.ReadVarFloat($"R[{267}]");
            adjustProcessParam.MeasurementDataSix.Add(leftMidData);
            var leftMidPose = robot.RpRobotInterface.ReadVarPose($"PR[{57}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftMidPose);

            //右翼板中间点
            var rightMidData = robot.RpRobotInterface.ReadVarFloat($"R[{268}]");
            adjustProcessParam.MeasurementDataSix.Add(rightMidData);
            var rightMidPose = robot.RpRobotInterface.ReadVarPose($"PR[{58}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightMidPose);

            //左翼板中间点2
            var leftMidData2 = robot.RpRobotInterface.ReadVarFloat($"R[{269}]");
            adjustProcessParam.MeasurementDataSix.Add(leftMidData2);
            var leftMidPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{56}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftMidPose2);

            //右翼板中间点2
            var rightMidData2 = robot.RpRobotInterface.ReadVarFloat($"R[{270}]");
            adjustProcessParam.MeasurementDataSix.Add(rightMidData2);
            var rightMidPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{55}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightMidPose2);

            //腹板板中间点2
            var midData2 = robot.RpRobotInterface.ReadVarFloat($"R[{271}]");
            adjustProcessParam.MeasurementDataSix.Add(midData2);
            var midPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{54}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(midPose2);

            //腹板板中间点3
            var midData3 = robot.RpRobotInterface.ReadVarFloat($"R[{272}]");
            adjustProcessParam.MeasurementDataSix.Add(midData3);
            var midPose3 = robot.RpRobotInterface.ReadVarPose($"PR[{48}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(midPose3);

            //腹板板中间点4
            var midData4 = robot.RpRobotInterface.ReadVarFloat($"R[{273}]");
            adjustProcessParam.MeasurementDataSix.Add(midData4);
            var midPose4 = robot.RpRobotInterface.ReadVarPose($"PR[{49}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(midPose4);

            //左翼板点激光采样点
            var leftLaserPointX = robot.RpRobotInterface.ReadVarFloat($"R[{248}]");
            adjustProcessParam.MeasurementDataSix.Add(leftLaserPointX);

            //左翼板点激光采样点(用于占位)
            adjustProcessParam.LaserMeasurementPoseSix.Add(midPose4);

            //右翼板点激光采样点
            var rightLaserPointX = robot.RpRobotInterface.ReadVarFloat($"R[{249}]");
            adjustProcessParam.MeasurementDataSix.Add(rightLaserPointX);

            //右翼板点激光采样点(用于占位)
            adjustProcessParam.LaserMeasurementPoseSix.Add(midPose4);
        }
        private static void MeasurePointList2(Device.Robot.Robot robot, AdjustProcessParam adjustProcessParam)
        {
            //左上楞
            var leftUpData = robot.RpRobotInterface.ReadVarFloat($"R[{260}]");
            adjustProcessParam.MeasurementDataSix.Add(leftUpData);
            var leftUpPose = robot.RpRobotInterface.ReadVarPose($"PR[{84}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftUpPose);

            //左上楞2
            var leftUpData2 = robot.RpRobotInterface.ReadVarFloat($"R[{261}]");
            adjustProcessParam.MeasurementDataSix.Add(leftUpData2);
            var leftUpPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{85}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftUpPose2);

            //左下楞
            var leftDownData = robot.RpRobotInterface.ReadVarFloat($"R[{258}]");
            adjustProcessParam.MeasurementDataSix.Add(leftDownData);
            var leftDownPose = robot.RpRobotInterface.ReadVarPose($"PR[{82}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftDownPose);

            //左下楞2
            var leftDownData2 = robot.RpRobotInterface.ReadVarFloat($"R[{259}]");
            adjustProcessParam.MeasurementDataSix.Add(leftDownData2);
            var leftDownPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{83}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftDownPose2);

            //右上楞
            var rightUpData = robot.RpRobotInterface.ReadVarFloat($"R[{264}]");
            adjustProcessParam.MeasurementDataSix.Add(rightUpData);
            var rightUpPose = robot.RpRobotInterface.ReadVarPose($"PR[{88}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightUpPose);

            //右上楞2
            var rightUpData2 = robot.RpRobotInterface.ReadVarFloat($"R[{265}]");
            adjustProcessParam.MeasurementDataSix.Add(rightUpData2);
            var rightUpPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{89}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightUpPose2);

            //右下楞
            var rightDownData = robot.RpRobotInterface.ReadVarFloat($"R[{262}]");
            adjustProcessParam.MeasurementDataSix.Add(rightDownData);
            var rightDownPose = robot.RpRobotInterface.ReadVarPose($"PR[{86}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightDownPose);

            //右下楞2
            var rightDownData2 = robot.RpRobotInterface.ReadVarFloat($"R[{263}]");
            adjustProcessParam.MeasurementDataSix.Add(rightDownData2);
            var rightDownPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{87}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightDownPose2);

            //中间点
            var middleData = robot.RpRobotInterface.ReadVarFloat($"R[{266}]");
            adjustProcessParam.MeasurementDataSix.Add(middleData);
            var middlePose = robot.RpRobotInterface.ReadVarPose($"PR[{59}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(middlePose);

            //左翼板中间点
            var leftMidData = robot.RpRobotInterface.ReadVarFloat($"R[{267}]");
            adjustProcessParam.MeasurementDataSix.Add(leftMidData);
            var leftMidPose = robot.RpRobotInterface.ReadVarPose($"PR[{57}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftMidPose);

            //右翼板中间点
            var rightMidData = robot.RpRobotInterface.ReadVarFloat($"R[{268}]");
            adjustProcessParam.MeasurementDataSix.Add(rightMidData);
            var rightMidPose = robot.RpRobotInterface.ReadVarPose($"PR[{58}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightMidPose);

            //左翼板中间点2
            var leftMidData2 = robot.RpRobotInterface.ReadVarFloat($"R[{269}]");
            adjustProcessParam.MeasurementDataSix.Add(leftMidData2);
            var leftMidPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{56}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(leftMidPose2);

            //右翼板中间点2
            var rightMidData2 = robot.RpRobotInterface.ReadVarFloat($"R[{270}]");
            adjustProcessParam.MeasurementDataSix.Add(rightMidData2);
            var rightMidPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{55}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(rightMidPose2);

            //腹板板中间点2
            var midData2 = robot.RpRobotInterface.ReadVarFloat($"R[{271}]");
            adjustProcessParam.MeasurementDataSix.Add(midData2);
            var midPose2 = robot.RpRobotInterface.ReadVarPose($"PR[{54}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(midPose2);

            //腹板板中间点3
            var midData3 = robot.RpRobotInterface.ReadVarFloat($"R[{272}]");
            adjustProcessParam.MeasurementDataSix.Add(midData3);
            var midPose3 = robot.RpRobotInterface.ReadVarPose($"PR[{48}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(midPose3);

            //腹板板中间点4
            var midData4 = robot.RpRobotInterface.ReadVarFloat($"R[{273}]");
            adjustProcessParam.MeasurementDataSix.Add(midData4);
            var midPose4 = robot.RpRobotInterface.ReadVarPose($"PR[{49}]");
            adjustProcessParam.LaserMeasurementPoseSix.Add(midPose4);

            //左翼板点激光采样点
            var leftLaserPointX = robot.RpRobotInterface.ReadVarFloat($"R[{248}]");
            adjustProcessParam.MeasurementDataSix.Add(leftLaserPointX);

            //左翼板点激光采样点(用于占位)
            adjustProcessParam.LaserMeasurementPoseSix.Add(midPose4);

            //右翼板点激光采样点
            var rightLaserPointX = robot.RpRobotInterface.ReadVarFloat($"R[{249}]");
            adjustProcessParam.MeasurementDataSix.Add(rightLaserPointX);

            //右翼板点激光采样点(用于占位)
            adjustProcessParam.LaserMeasurementPoseSix.Add(midPose4);
        }

        /// <summary>
        /// 切割
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected override async Task<ActivityResult> Cut(MacroContext activityContext)
        {
            this.LogInfo($"Start Cut----------------------------------MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            //int startCutIndex = activityContext.GetParam("start_cut_index", 0);
            //int endCutIndex = activityContext.GetParam("end_cut_index", -1);

            //Robim.Data.Process.Process macroProcess = activityContext.Data.PlannedProcess;

            var workProcessJosn = Utility.ToJson<RDP.Process>(WorkProcess);
            Robim.Data.Process.Process macroProcess = WorkProcess;
            //if (-1 == endCutIndex) endCutIndex = macroProcess.ProcessSequence.ProcessList.Count - 1;
            //this.LogInfo($"startCutIndex={startCutIndex}, endCutIndex={endCutIndex}, 一共有{macroProcess.ProcessSequence.ProcessList.Count}刀。");
            //if (endCutIndex < startCutIndex || endCutIndex < 0 || startCutIndex + 1 > macroProcess.ProcessSequence.ProcessList.Count)
            //{
            //    this.LogWarn($"切割起始索引可能设置不正确！");
            //}

            List<RDP.Process> allScriptProcess = BuildScriptProcess(macroProcess);

            //执行每一刀
            Task<ActionResult>? curtExecTask = null;
            var robot = NestWorkflow.Executor.CutRobot;
            bool uploadOk = false;


            var startIndex = activityContext.HasParam("startIndex") ? activityContext.GetParam<int>("startIndex") : allScriptProcess.Count;
            var endIndex = activityContext.HasParam("endIndex") ? activityContext.GetParam<int>("endIndex") : allScriptProcess.Count;

            for (int cutIdx = startIndex; cutIdx < endIndex; cutIdx++)
            {
                RDP.Process curtProcess = allScriptProcess[cutIdx];
                RDP.Process? nextProcess = null;
                if (cutIdx + 1 < allScriptProcess.Count)
                {
                    nextProcess = allScriptProcess[cutIdx + 1];
                }
                //下发当前刀
                if (cutIdx == 0)
                {
                    curtExecTask = Task.Run(() => activityContext.Executor.DoProcess(curtProcess, "", CancellationToken));
                }
                else
                {
                    if (uploadOk)
                    {
                        //TODO 这里会等几秒，因为会再次上传RP_Run_Agent
                        Robim.Data.Process.Process cutWrapScriptProcess = new Data.Process.Process();
                        cutWrapScriptProcess.ProcessSequence = new Data.Process.ProcessSequence();
                        cutWrapScriptProcess.ProcessSequence.Name = $"RP_CUT_WRAP";
                        cutWrapScriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" CALL {curtProcess.ProcessSequence.Name}" } });
                        curtExecTask = Task.Run(() => activityContext.Executor.DoProcess(cutWrapScriptProcess, "", CancellationToken));
                    }
                    else
                    {
                        //上一次没成功，重新下发
                        curtExecTask = Task.Run(() => activityContext.Executor.DoProcess(curtProcess, "", CancellationToken));
                    }
                }
                //等待当前刀下发完成
                ActionResult actionResult = await curtExecTask;
                if (actionResult.Ret != RDP.ErrorCode.Ok)
                {
                    return ActivityResult.Failed;
                }
                //上传下一刀
                if (nextProcess != null)
                {
                    this.LogInfo($"上传下一刀开始{nextProcess.ProcessSequence.Name}.");
                    SrcFile srcFile = robot.GenerateRobotProgram(nextProcess);
                    uploadOk = robot.UploadScript(srcFile);
                    this.LogInfo($"上传下一刀结束{nextProcess.ProcessSequence.Name} {uploadOk}.");
                }
                //等待切割完成
                //var waitResp = await robot.WaitForScriptFinish(CancellationToken);
                //if (waitResp != Device.Robot.Robot.WaitResult.Ok)
                //{
                //    return ActivityResult.Failed;
                //}
            }
            this.LogInfo($"End Cut.----------------------------------MacroType:{activityContext.Data.Type} MacroId:{activityContext.Data.Id}");
            return ActivityResult.Completed;
        }

        private static List<RDP.Process> BuildScriptProcess(RDP.Process macroProcess)
        {
            //生成每一刀的后处理
            List<Robim.Data.Process.Process> allScriptProces = new List<Robim.Data.Process.Process>();
            for (int cutIdx = 0; cutIdx < macroProcess.ProcessSequence.ProcessList.Count; cutIdx++)
            {
                //RP_GO_HOME
                var oneCutGroupProcess = macroProcess.ProcessSequence.ProcessList[cutIdx];
                if (cutIdx >= macroProcess.ProcessSequence.ProcessList.Count - 1 && macroProcess.ProcessSequence.ProcessList.Count > 1
                    && oneCutGroupProcess.ProcessSequence.Name == "RP_GO_HOME")
                {
                    Robim.Data.Process.Process homeProcess = new Data.Process.Process();
                    homeProcess.ProcessSequence = new Data.Process.ProcessSequence();
                    homeProcess.ProcessSequence.Name = $"RP_HOME{cutIdx}";
                    homeProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " DO[22]=ON" } });
                    homeProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " R[170]=0" } });
                    //等待靠近信号

                    homeProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " WAIT (R[170]=1 OR R[170]=2 OR R[170]=3)" } });
                    homeProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " IF (R[170]=3) THEN" } });
                    homeProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " JMP LBL[1]" } });
                    homeProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " ENDIF" } });

                    homeProcess.ProcessSequence.ProcessList.AddRange(oneCutGroupProcess.ProcessSequence.ProcessList);
                    foreach (var process in oneCutGroupProcess.ProcessSequence.ProcessList)
                    {
                        foreach (var executigData in process.ArmExecutePlan.ArmExecutionData)
                        {
                            if (executigData.Type == ArmExecutionData.Types.Type.Ptp)
                            {
                                foreach (var targetPoint in executigData.TargetPoint)
                                {
                                    targetPoint.Cnt = 100;
                                }
                            }
                        }
                    }
                    homeProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = "  LBL[1]" } });
                    allScriptProces.Add(homeProcess);
                }
                else
                {
                    {
                        {
                            var approchProcess = new RDP.Process();
                            approchProcess.ProcessSequence = new Data.Process.ProcessSequence();
                            approchProcess.ProcessSequence.Name = $"RP_APPROCH{cutIdx}";
                            approchProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " DO[22]=ON" } });
                            //第一刀，复位信号
                            approchProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " R[170]=0" } });
                            //等待靠近信号
                            approchProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " WAIT (R[170]=1 OR R[170]=2 OR R[170]=3)" } });
                            approchProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " IF (R[170]=3) THEN" } });
                            approchProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " JMP LBL[1]" } });
                            approchProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " ENDIF" } });

                            //靠近
                            Google.Protobuf.Collections.RepeatedField<ArmExecutionData> firstArmExecutionData = oneCutGroupProcess.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;
                            RDP.ArmExecutionData pushArmExecutionData = firstArmExecutionData[0];
                            double pushExtVal = pushArmExecutionData.TargetPoint.Last().ExternalAxis[1];
                            RDP.Process actionProcess = new RDP.Process() { ArmExecutePlan = new ProcArmExecutePlan() };
                            for (int i = 0; i < pushArmExecutionData.TargetPoint.Count; i++)
                            {
                                TargetPoint targetPoint = pushArmExecutionData.TargetPoint[i];
                                int cnt = 100;
                                actionProcess.ArmExecutePlan.ArmExecutionData.Add(new ArmExecutionData()
                                {
                                    Type = ArmExecutionData.Types.Type.Ptp,
                                    TargetPoint = {
                                                new TargetPoint()
                                                {
                                                    //使用推料的轴值
                                                    ExternalAxis = { targetPoint.ExternalAxis[0], pushExtVal },
                                                    Positions = { targetPoint.Positions},
                                                    Cnt = cnt
                                                }
                                            }
                                });
                            }

                            ArmExecutionData lineArmExecutionData = firstArmExecutionData[1];
                            actionProcess.ArmExecutePlan.ArmExecutionData.Add(lineArmExecutionData);

                            approchProcess.ProcessSequence.ProcessList.Add(actionProcess);
                            approchProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = "  LBL[1]" } });
                            allScriptProces.Add(approchProcess);
                        }
                    }
                    {

                        Robim.Data.Process.Process cutProcess = new Data.Process.Process();
                        cutProcess.ProcessSequence = new Data.Process.ProcessSequence();
                        cutProcess.ProcessSequence.Name = $"RP_CUT{cutIdx}";
                        cutProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " DO[22]=ON" } });
                        cutProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " R[170]=0" } });
                        //等待切割信号
                        cutProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " WAIT (R[170]=1 OR R[170]=2 OR R[170]=3)" } });
                        cutProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " IF (R[170]=3) THEN" } });
                        cutProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " JMP LBL[1]" } });
                        cutProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = " ENDIF" } });

                        //切割
                        int cutStartIdx = 1;
                        for (; cutStartIdx < oneCutGroupProcess.ProcessSequence.ProcessList.Count; cutStartIdx++)
                        {
                            Robim.Data.Process.Process fabProcess = oneCutGroupProcess.ProcessSequence.ProcessList[cutStartIdx];
                            cutProcess.ProcessSequence.ProcessList.Add(fabProcess);
                        }

                        cutProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = "  LBL[1]" } });
                        allScriptProces.Add(cutProcess);
                    }
                }
            }

            return allScriptProces;
        }
    }
    public class PlaneFitting
    {
        public static void FitPlaneToPoints(List<Vector3> points, out Vector3 normal, out double distance)
        {
            if (points == null || points.Count < 3)
                throw new ArgumentException("至少需要三个点来拟合平面");

            // 计算所有点的平均值（质心）
            Vector3 centroid = new Vector3(
                points.Average(p => p.X),
                points.Average(p => p.Y),
                points.Average(p => p.Z)
            );

            // 构建协方差矩阵
            double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;

            foreach (var p in points)
            {
                Vector3 diff = p - centroid;
                xx += diff.X * diff.X;
                xy += diff.X * diff.Y;
                xz += diff.X * diff.Z;
                yy += diff.Y * diff.Y;
                yz += diff.Y * diff.Z;
                zz += diff.Z * diff.Z;
            }

            // 计算协方差矩阵的行列式
            double detX = yy * zz - yz * yz;
            double detY = xx * zz - xz * xz;
            double detZ = xx * yy - xy * xy;

            // 找出最大行列式对应的轴
            double maxDet = Math.Max(detX, Math.Max(detY, detZ));

            if (maxDet <= 0)
            {
                // 所有点共线，无法确定唯一平面
                throw new ArgumentException("点共线，无法确定唯一平面");
            }

            // 计算法向量
            if (maxDet == detX)
            {
                normal = new Vector3(
                    detX,
                    xz * yz - xy * zz,
                    xy * yz - xz * yy
                );
            }
            else if (maxDet == detY)
            {
                normal = new Vector3(
                    xz * yz - xy * zz,
                    detY,
                    xy * xz - yz * xx
                );
            }
            else
            {
                normal = new Vector3(
                    xy * yz - xz * yy,
                    xy * xz - yz * xx,
                    detZ
                );
            }

            // 归一化法向量
            normal = normal.Normalized();

            // 计算平面到原点的距离
            distance = -Vector3.Dot(normal, centroid);
        }

        public struct Vector3
        {
            public double X { get; set; }
            public double Y { get; set; }
            public double Z { get; set; }

            public Vector3(double x, double y, double z)
            {
                X = x;
                Y = y;
                Z = z;
            }

            public static Vector3 operator -(Vector3 a, Vector3 b)
            {
                return new Vector3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
            }

            public static double Dot(Vector3 a, Vector3 b)
            {
                return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
            }

            public Vector3 Normalized()
            {
                double length = Math.Sqrt(X * X + Y * Y + Z * Z);
                if (length == 0) return this;
                return new Vector3(X / length, Y / length, Z / length);
            }

            public override string ToString()
            {
                return $"({X}, {Y}, {Z})";
            }
        }
    }
}