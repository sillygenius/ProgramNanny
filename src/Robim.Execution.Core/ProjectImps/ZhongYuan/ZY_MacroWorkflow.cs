using MathNet.Numerics.LinearAlgebra;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using NPOI.SS.Formula.Functions;
using PointLaser;
using Robim.Data;
using Robim.Data.Geometry;
using Robim.Data.Math;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Device.Plasma;
using Robim.Execution.Workflow;
using RP.Common.Json;
using RP.Log;
using System.Text;
using System.Text.Json;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting.ZhongYuan
{
    public class MacroWorkflow : Robim.Execution.ProfileCutting.MacroWorkflow
    {
        public MacroWorkflow(MacroContext macroContext, PartWorkflow partWorkflow) : base(macroContext, partWorkflow)
        {

        }

        public override void Initialize()
        {
            //AddChildActivity()
            AddChildActivity(Actions.SetCuttingTorchParam, SetCuttingTorchParam);
            AddChildActivity(Actions.FeedToRollBed, PushToCuttingPosition);
            AddChildActivity(Actions.MeasureLaserPoint, MeasureLaserPointV2, false);
            AddChildActivity(Actions.LaserPointCompensation, LaserPointCompensationV3, false);
            AddChildActivity(Actions.Cut, Cut);
            //AddChildActivity(Actions.MoveToHomePosition, ArmHome, false);
            AddChildActivity(Actions.CartMoveToHomePosition, CartHome, false);
            AddChildActivity(Actions.PushToCuttingPosition, PushCoarsePositioning, false);
            AddChildActivity(Actions.DownPressureRoller, PushFinePositioning, false);
            AddChildActivity(Actions.UnloadProfile, Blanking, false);
        }

        public async Task<ActivityResult> SetCuttingTorchParam(MacroContext activityContext)
        {
            this.LogInfo("设置切割电源参数-开始");
            string responseBody = await Robim.Execution.ProfileCutting.NestWorkflow.HttpRequest<string>("http://localhost:8081/web-cam/api/zy/craftParameter/matchCuttingTorchParam", new { ProfileShape = NestWorkflow.Nest.Profile.Type });
            this.LogInfo($"设置切割电源参数，查询工艺参数，参数值：{responseBody}");
            using JsonDocument jsonDoc = JsonDocument.Parse(responseBody);
            int electricity = 0;
            if (jsonDoc.RootElement.TryGetProperty("code", out JsonElement codeElement))
            {
                int code = codeElement.GetInt32();
                if (code != 0)
                {
                    return ActivityResult.Failed;
                }
                if (jsonDoc.RootElement.TryGetProperty("data", out JsonElement dataElement))
                {
                    if (dataElement.TryGetProperty("subParameterList", out JsonElement subParameterListElement))
                    {
                        foreach (JsonElement param in subParameterListElement.EnumerateArray())
                        {
                            if (param.TryGetProperty("name", out JsonElement name) && name.GetString() == "切割电流")
                            {
                                if (param.TryGetProperty("value", out JsonElement value))
                                {
                                    electricity = (int)value.GetDouble();
                                }
                            }
                        }
                    }
                }
            }
            if (electricity == null || electricity <= 0)
            {
                this.LogInfo($"设置切割电源参数，查询工艺参数，解析电流参数失败");
                return ActivityResult.Failed;
            }
            this.LogInfo($"设置切割电源参数，写入参数-开始, 电流：{electricity}");
            HPR400XD deviceClient = NestWorkflow.DeviceManager.GetDevice<HPR400XD>();
            bool writeParamResp = deviceClient.SetCutParameter(electricity);
            this.LogInfo($"设置切割电源参数，写入参数-结束，结果：{writeParamResp}");
            if (writeParamResp)
            {
                return ActivityResult.Completed;
            }
            return ActivityResult.Failed;
        }

        public async Task<ActivityResult> GoArmHome(Project p)
        {
            if (null == p)
            {
                this.LogError($"回Home规划失败！");
                return ActivityResult.Failed;
            }
            List<TargetPoint> targetPoints = new List<TargetPoint>();
            CollectTargetPoint(p.Process, ArmExecutionData.Types.Type.Ptp, targetPoints);
            foreach (TargetPoint point in targetPoints)
            {
                point.Velocity = 10;
            }
            var ar = NestWorkflow.Executor.DoProcess(p.Process, "", CancellationToken);
            return await Task.FromResult(Activity.ToActivityResult(ar));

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

        protected async Task<ActivityResult> LaserPointCompensationV3(MacroContext activityContext)
        {
            var workeProcess = activityContext.Data.PlannedProcess.Clone();

            var enableLaserMeasurement = activityContext.HasParam("EnableLaserMeasurement") ? activityContext.GetParam<bool>("EnableLaserMeasurement") : true;
            if (enableLaserMeasurement)
                workeProcess = EnabledLaserCompensation(workeProcess, activityContext);
            else
                workeProcess = DisabledLaserCompensation(workeProcess, activityContext);
            WorkProcess = workeProcess;

            return await Task.FromResult(ActivityResult.Completed);

        }

        private RDP.Process DisabledLaserCompensation(RDP.Process workeProcess, MacroContext activityContext)
        {
            var macro = activityContext.Data;
            RhsSinglePointHardCompensation2(workeProcess, macro.Position);
            var originRefsys2 = SetRefsys2(ref workeProcess, macro.Position);
            return workeProcess;
        }

        private RDP.Process EnabledLaserCompensation(RDP.Process workeProcess, MacroContext activityContext)
        {
            var leftPlane = activityContext.HasParam("LeftPlaneData") ? activityContext.GetParam<Compensate.PlaneData>("LeftPlaneData") : null;
            var middlePlane = activityContext.HasParam("MidPlaneData") ? activityContext.GetParam<Compensate.PlaneData>("MidPlaneData") : null;
            var rightPlane = activityContext.HasParam("RightPlaneData") ? activityContext.GetParam<Compensate.PlaneData>("RightPlaneData") : null;
            var leftFirePose = activityContext.HasParam("LeftFirePose") ? activityContext.GetParam<Pose>("LeftFirePose") : null;
            var rightFirePose = activityContext.HasParam("RightFirePose") ? activityContext.GetParam<Pose>("RightFirePose") : null;
            var robot = activityContext.Executor.CutRobot;

            //机器人坐标系下，外部轴实际方向
            double[] translation = { -0.0098769, 0.999918, -0.00811689 };

            // 将数组转换为 Vector<double>
            var axis = Vector<double>.Build.DenseOfArray(translation);

            // 实例化 Compensate 类
            var compensate = new Compensate(axis, 90.6);

            var laserProcess = activityContext.Data.LaserMeasurementProcess;
            var macroProcess = activityContext.Data.PlannedProcess;
            var (leftPose, midPoseQueue, bottomPoseQueue, rightPose, _, _, _, _) = GetPose(compensate, macroProcess, leftPlane, middlePlane, rightPlane);

            //对点激光补偿进行二次补偿
            SecondaryCompensation(leftFirePose, rightFirePose, ref leftPose, ref midPoseQueue, ref bottomPoseQueue, ref rightPose, workeProcess);

            switch (this.Nest?.Profile.Type)
            {
                case Profile.Types.ShapeType.H:
                case Profile.Types.ShapeType.U:
                    break;
                case Profile.Types.ShapeType.Rhs:
                    HardFrameCompensation(activityContext.Data, ref leftPose, ref midPoseQueue, ref bottomPoseQueue, ref rightPose);
                    //RhsSinglePointHardCompensation(workeProcess, this.Macro.Position);
                    break;
            }

            var originRefsys = SetRefsys(workeProcess, leftPose, midPoseQueue, bottomPoseQueue, rightPose);
            return workeProcess;
        }

        /// <summary>
        /// 点激光二次补偿
        /// </summary>
        /// <param name="leftFirePose"></param>
        /// <param name="rightFirePose"></param>
        /// <param name="leftPose"></param>
        /// <param name="rightPose"></param>
        /// <param name="workeProcess"></param>
        /// <exception cref="Exception"></exception>
        private void SecondaryCompensation(Pose? leftFirePose, Pose? rightFirePose, ref Pose? leftPose, ref Queue<Pose> midPoseQueue, ref Queue<Pose> bottomPoseQueue, ref Pose? rightPose, RDP.Process workeProcess)
        {
            if (leftFirePose == null || rightFirePose == null)
                throw new Exception("找不到点激光采样的左右翼板的起弧点，不能进行动态硬补偿!");

            var poses = new[] { leftPose, rightPose };

            if (poses.Where(x => x!=null).Any(p => p.Position.X == 0 || p.Position.Y == 0 || p.Position.Z == 0 || p.Orientation.X == 0 || p.Orientation.Y == 0 || p.Orientation.Z == 0 || p.Orientation.W == 0))
                throw new Exception("用户坐标系为空！");
            if (leftPose!=null)
                leftFirePose = ChangeToUserFrame(leftFirePose, leftPose);
            if (rightPose!=null)
                rightFirePose = ChangeToUserFrame(rightFirePose, rightPose);
            {
                TargetPoint? lp = null;
                switch (this.Nest.Profile.Type)
                {
                    case Profile.Types.ShapeType.H:
                    case Profile.Types.ShapeType.U:
                        lp = workeProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.HasTag("ProfileLeft"))?.ProcessSequence.ProcessList[2].ArmExecutePlan.ArmExecutionData[0].TargetPoint[1];
                        break;
                    case Profile.Types.ShapeType.Rhs:
                        lp = workeProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.HasTag("ProfileLeft"))?.ProcessSequence.ProcessList[2].ArmExecutePlan.ArmExecutionData[0].TargetPoint[0];
                        break;
                    default:
                        break;
                }

                if (leftFirePose != null && lp!=null)
                {
                    var deltX = leftFirePose.Position.X - lp.Pose.MoveZ(10).Position.X;
                    var deltY = leftFirePose.Position.Y - lp.Pose.MoveZ(10).Position.Y;
                    var deltTopZ = leftFirePose.Position.Z - (lp.Pose.MoveZ(10).Position.Z + (this.Nest.Profile.IdealHeight - lp.Pose.Position.Z));
                    var deltBottomZ = leftFirePose.Position.Z - (lp.Pose.MoveZ(10).Position.Z - lp.Pose.Position.Z);

                    leftPose.Position.X += deltX;
                    leftPose.Position.Y -= deltY;
                    if (leftFirePose.HasTag("Top"))
                    {
                        leftPose.Position.Z -= deltTopZ;
                    }
                    else if (leftFirePose.HasTag("Bottom"))
                    {
                        leftPose.Position.Z -= deltBottomZ;
                    }

                    Logger.LogDebug($"左翼板用户坐标系二次补偿:X=>({deltX}mm),Y=>({deltY}mm),TopZ=>({deltTopZ}mm),BottomZ=>({deltBottomZ}mm)");
                    Logger.LogDebug($"左翼板用户坐标系:X=>({leftPose.Position.X}mm),Y=>({leftPose.Position.Y}mm),TopZ=>({leftPose.Position.Z}mm),BottomZ=>({leftPose.Position.Z}mm)");

                    CheckPoseDeltValue(leftFirePose, deltX, deltY, deltTopZ, deltBottomZ);

                    foreach (var midPose in midPoseQueue)
                    {
                        midPose.Position.X += deltX;
                        //midPose.Position.Y -= deltY;
                        if (leftFirePose.HasTag("Top"))
                        {
                            midPose.Position.Z -= deltTopZ;
                        }
                        else if (leftFirePose.HasTag("Bottom"))
                        {
                            midPose.Position.Z -= deltBottomZ;
                        }

                        Logger.LogDebug($"上腹部板用户坐标系:X=>({midPose.Position.X}mm),Y=>({midPose.Position.Y}mm),TopZ=>({midPose.Position.Z}mm),BottomZ=>({midPose.Position.Z}mm)");

                        CheckPoseDeltValue(midPose, deltX, deltY, deltTopZ, deltBottomZ);
                    }

                    foreach (var bottomPose in bottomPoseQueue)
                    {
                        bottomPose.Position.X += deltX;
                        //bottomPose.Position.Y -= deltY;
                        if (leftFirePose.HasTag("Top"))
                        {
                            bottomPose.Position.Z -= deltTopZ;
                        }
                        else if (leftFirePose.HasTag("Bottom"))
                        {
                            bottomPose.Position.Z -= deltBottomZ;
                        }

                        Logger.LogDebug($"下腹部板用户坐标系:X=>({bottomPose.Position.X}mm),Y=>({bottomPose.Position.Y}mm),TopZ=>({bottomPose.Position.Z}mm),BottomZ=>({bottomPose.Position.Z}mm)");

                        CheckPoseDeltValue(bottomPose, deltX, deltY, deltTopZ, deltBottomZ);
                    }
                }
            }

            {
                TargetPoint? rp = null;
                switch (this.Nest.Profile.Type)
                {
                    case Profile.Types.ShapeType.H:
                    case Profile.Types.ShapeType.U:
                        rp = workeProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.HasTag("ProfileRight"))?.ProcessSequence.ProcessList[2].ArmExecutePlan.ArmExecutionData[0].TargetPoint[1];
                        break;
                    case Profile.Types.ShapeType.Rhs:
                        rp = workeProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.HasTag("ProfileRight"))?.ProcessSequence.ProcessList[2].ArmExecutePlan.ArmExecutionData[0].TargetPoint[0];
                        break;
                    default:
                        break;
                }

                if (rightFirePose != null && rp!=null)
                {
                    var deltX = rightFirePose.Position.X - rp.Pose.MoveZ(10).Position.X;
                    var deltY = rightFirePose.Position.Y - rp.Pose.MoveZ(10).Position.Y;
                    var deltTopZ = rightFirePose.Position.Z - (rp.Pose.MoveZ(10).Position.Z + (this.Nest.Profile.IdealHeight - rp.Pose.Position.Z));
                    var deltBottomZ = rightFirePose.Position.Z - (rp.Pose.MoveZ(10).Position.Z - rp.Pose.Position.Z);

                    rightPose.Position.X += deltX;
                    rightPose.Position.Y -= deltY;

                    if (rightFirePose.HasTag("Top"))
                    {
                        rightPose.Position.Z -= deltTopZ;
                    }
                    else if (rightFirePose.HasTag("Bottom"))
                    {
                        rightPose.Position.Z -= deltBottomZ;
                    }

                    Logger.LogDebug($"右翼板用户坐标系二次补偿:X=>({deltX}mm),Y=>({deltY}mm),TopZ=>({deltTopZ}mm),BottomZ=>({deltBottomZ}mm)");
                    Logger.LogDebug($"右翼板用户坐标系:X=>({rightPose.Position.X}mm),Y=>({rightPose.Position.Y}mm),TopZ=>({rightPose.Position.Z}mm),BottomZ=>({leftPose.Position.Z}mm)");

                    CheckPoseDeltValue(rightFirePose, deltX, deltY, deltTopZ, deltBottomZ);

                    //只有右翼板起弧点
                    //if (leftFirePose == null)
                    //{
                    //int i = 0;
                    //foreach (var item in midQueue)
                    //{
                    //    if (i == 0)
                    //    {
                    //        item.Position.X += rightFirePose.Position.X - rp.Pose.MoveZ(10).Position.X;
                    //        item.Position.Y -= rightFirePose.Position.Y - rp.Pose.MoveZ(10).Position.Y;
                    //        //item.Position.Z -= rightFirePose.Position.Z - rp.Pose.MoveZ(10).Position.Z;
                    //    }
                    //    i++;
                    //}
                    //}

                }
            }
        }

        private void CheckPoseDeltValue(Pose leftFirePose, double deltX, double deltY, double deltTopZ, double deltBottomZ)
        {
            CheckDeltValue(deltX);
            CheckDeltValue(deltY);
            if (leftFirePose.HasTag("Top"))
            {
                CheckDeltValue(deltTopZ);
            }
            else if (leftFirePose.HasTag("Bottom"))
            {
                CheckDeltValue(deltBottomZ);
            }
        }

        private void HardFrameCompensation(Macro macro, ref Pose? leftPose, ref Queue<Pose> midPoseQueue, ref Queue<Pose> bottomPoseQueue, ref Pose? rightPose)
        {
            switch (macro.Position)
            {
                case Macro.Types.Position.Left:

                    break;
                case Macro.Types.Position.Mid:
                    break;
                case Macro.Types.Position.Right:
                    foreach (var bottomPose in bottomPoseQueue)
                    {
                        bottomPose.Position.Z += 4;
                    }

                    foreach (var midPose in midPoseQueue)
                    {
                        midPose.Position.X += 1;
                    }

                    rightPose!.Position.X += -1;
                    break;
                default:
                    break;
            }
        }

        public void CheckDeltValue(double deltValue)
        {
            if (deltValue < -10 || deltValue > 10)
                throw new Exception($"点激光二次补偿值过大({deltValue})!");
        }

        /// <summary>
        /// 将世界坐标系下的起弧点转成补偿后用户坐标系下的点
        /// </summary>
        /// <param name="leftFirePose"></param>
        /// <param name="leftPose"></param>
        private Pose? ChangeToUserFrame(Pose? leftFirePose, Pose leftPose)
        {
            Vector33 worldPoint = new Vector33(leftFirePose.Position.X, leftFirePose.Position.Y, leftFirePose.Position.Z);
            Vector33 userOrigin = new Vector33(leftPose.Position.X, leftPose.Position.Y, leftPose.Position.Z);
            var e = leftPose.Orientation.ToEuler();
            double wDeg = e.C;// 179.4061916;
            double pDeg = e.B; // 0.1787719;
            double rDeg = e.A;//0.991089;

            // 执行转换
            Vector33 userPoint = CoordinateConverter.ConvertToUserCoordinateSystem(
                worldPoint, userOrigin, wDeg, pDeg, rDeg);
            leftFirePose.Position.X = userPoint.X;
            leftFirePose.Position.Y = userPoint.Y;
            leftFirePose.Position.Z = userPoint.Z;
            leftFirePose.Euler = leftPose.Euler;
            leftFirePose.Orientation = leftPose.Orientation;
            return leftFirePose;
        }

        private Pose? SetRefsys(RDP.Process workeProcess, Pose? leftPose, Queue<Pose> midPoseQueue, Queue<Pose> bottomPoseQueue, Pose? rightPose)
        {
            Pose? originRefsys = null;
            foreach (var process in workeProcess.ProcessSequence.ProcessList)
            {
                var newPose = new Pose();
                if (process.HasTag("ProfileLeft"))
                {
                    newPose = leftPose;
                }
                else if (process.HasTag("ProfileMid"))
                {
                    newPose = midPoseQueue.Dequeue();
                }
                else if (process.HasTag("ProfileBottom"))
                {
                    newPose = bottomPoseQueue.Dequeue();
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

                                            originRefsys = originRefsys ?? data.RefSys;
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
            return originRefsys;
        }

        /// <summary>
        /// 修改理想坐标系
        /// </summary>
        /// <param name="workeProcess"></param>
        /// <returns></returns>
        private Pose? SetRefsys2(ref RDP.Process workeProcess, Robim.Data.Process.Cutting.Macro.Types.Position position)
        {
            Pose? originRefsys = null;
            foreach (var process in workeProcess.ProcessSequence.ProcessList)
            {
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
                                            var newPose = data.RefSys;
                                            newPose.Position.Z -= 1.5;
                                            newPose.Position.Y -= 0.5;
                                            switch (position)
                                            {
                                                case Macro.Types.Position.Left:
                                                    if (process.HasTag("ProfileLeft"))
                                                    {

                                                    }
                                                    else if (process.HasTag("ProfileMid"))
                                                    {
                                                        newPose.Position.Z -= 2.5;
                                                    }
                                                    else if (process.HasTag("ProfileBottom"))
                                                    {

                                                    }
                                                    else if (process.HasTag("ProfileRight"))
                                                    {
                                                        newPose.Position.Z += 5;
                                                    }
                                                    break;
                                                case Macro.Types.Position.Right:
                                                    if (process.HasTag("ProfileLeft"))
                                                    {

                                                    }
                                                    else if (process.HasTag("ProfileMid"))
                                                    {
                                                        newPose.Position.Z -= 2.5;
                                                    }
                                                    else if (process.HasTag("ProfileBottom"))
                                                    {

                                                    }
                                                    else if (process.HasTag("ProfileRight"))
                                                    {
                                                        newPose.Position.Z += 5;
                                                    }
                                                    break;
                                            }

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
            return originRefsys;
        }


        /// <summary>
        /// 获取补偿后的用户坐标系
        /// </summary>
        /// <param name="compensate"></param>
        /// <param name="macroProcess"></param>
        /// <param name="leftPlane"></param>
        /// <param name="middlePlane"></param>
        /// <param name="rightPlane"></param>
        /// <returns></returns>
        private (Pose? leftPose, Queue<Pose> midPoseQueue, Queue<Pose> bottomPoseQueue, Pose? rightPose, Pose? leftTopLaserPose, Pose? leftBottomLaserPose, Pose? rightTopLaserPose, Pose? rightBottomLaserPose) GetPose(Compensate compensate, RDP.Process macroProcess, Compensate.PlaneData? leftPlane, Compensate.PlaneData? middlePlane, Compensate.PlaneData? rightPlane)
        {
            Pose? leftPose = null, rightPose = null;
            Queue<Pose> midPoseQueue = new(), bottomPoseQueue = new();
            Pose? leftTopLaserPose = null, leftBottomLaserPose = null, rightTopLaserPose = null, rightBottomLaserPose = null;

            #region leftPose
            {
                var refSys = macroProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.HasTag("ProfileLeft"))?.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].RefSys;
                if (refSys!=null)
                {
                    var (leftTransform, _, _) = GetTransform(compensate, leftPlane, middlePlane, rightPlane, refSys);

                    leftPose = GetPose(leftTransform);
                    {
                        var topPose = new Pose() { Position = new Data.Geometry.Point(leftPlane.UpperEdge[0], leftPlane.PlanePoints[0][1], leftPlane.UpperEdge[2]), Orientation = leftPose.Orientation, Euler = leftPose.Euler };
                        var bottomPose = new Pose() { Position = new Data.Geometry.Point(leftPlane.LowerEdge[0], leftPlane.PlanePoints[leftPlane.PlanePoints.Count - 1][1], leftPlane.LowerEdge[2]), Orientation = leftPose.Orientation, Euler = leftPose.Euler };

                        Console.WriteLine($"左翼板用户坐标系：{Utility.ToJson(leftPose)}");
                        Console.WriteLine($"左翼板点激光上点：{Utility.ToJson(topPose * leftPose)}");
                        Console.WriteLine($"左翼板点激光下点：{Utility.ToJson(bottomPose * leftPose)}");

                        Vector33 topWorldPoint = new Vector33(topPose.Position.X, topPose.Position.Y, topPose.Position.Z);
                        Vector33 bottomWorldPoint = new Vector33(bottomPose.Position.X, bottomPose.Position.Y, bottomPose.Position.Z);
                        Vector33 userOrigin = new Vector33(leftPose.Position.X, leftPose.Position.Y, leftPose.Position.Z);
                        var e = leftPose.Orientation.ToEuler();
                        double wDeg = e.C;// 179.4061916;
                        double pDeg = e.B; // 0.1787719;
                        double rDeg = e.A;//0.991089;

                        // 执行转换
                        Vector33 topUserPoint = CoordinateConverter.ConvertToUserCoordinateSystem(
                            topWorldPoint, userOrigin, wDeg, pDeg, rDeg);
                        Vector33 bottomUserPoint = CoordinateConverter.ConvertToUserCoordinateSystem(
                            bottomWorldPoint, userOrigin, wDeg, pDeg, rDeg);


                        leftTopLaserPose = new Pose() { Position = new Data.Geometry.Point(topUserPoint.X, topUserPoint.Y, topUserPoint.Z), Orientation = leftPose.Orientation, Euler = leftPose.Euler };
                        leftBottomLaserPose = new Pose() { Position = new Data.Geometry.Point(bottomUserPoint.X, bottomUserPoint.Y, bottomUserPoint.Z), Orientation = leftPose.Orientation, Euler = leftPose.Euler };

                    }
                }
            }
            #endregion

            #region rightPose
            {
                var refSys = macroProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.HasTag("ProfileRight"))?.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].RefSys;

                if (refSys!=null)
                {
                    var (_, _, rightTransform) = GetTransform(compensate, leftPlane, middlePlane, rightPlane, refSys);

                    rightPose = GetPose(rightTransform);
                    {
                        var topPose = new Pose() { Position = new Data.Geometry.Point(rightPlane.UpperEdge[0], rightPlane.PlanePoints[0][1], rightPlane.UpperEdge[2]), Orientation = rightPose.Orientation, Euler = rightPose.Euler };
                        var bottomPose = new Pose() { Position = new Data.Geometry.Point(rightPlane.LowerEdge[0], rightPlane.PlanePoints[rightPlane.PlanePoints.Count - 1][1], rightPlane.LowerEdge[2]), Orientation = rightPose.Orientation, Euler = rightPose.Euler };

                        Console.WriteLine($"右翼板用户坐标系：{Utility.ToJson(rightPose)}");
                        Console.WriteLine($"右翼板点激光上点：{Utility.ToJson(topPose * rightPose)}");
                        Console.WriteLine($"右翼板点激光下点：{Utility.ToJson(bottomPose * rightPose)}");

                        Vector33 topWorldPoint = new Vector33(topPose.Position.X, topPose.Position.Y, topPose.Position.Z);
                        Vector33 bottomWorldPoint = new Vector33(bottomPose.Position.X, bottomPose.Position.Y, bottomPose.Position.Z);
                        Vector33 userOrigin = new Vector33(rightPose.Position.X, rightPose.Position.Y, rightPose.Position.Z);
                        var e = rightPose.Orientation.ToEuler();
                        double wDeg = e.C;// 179.4061916;
                        double pDeg = e.B; // 0.1787719;
                        double rDeg = e.A;//0.991089;

                        // 执行转换
                        Vector33 topUserPoint = CoordinateConverter.ConvertToUserCoordinateSystem(
                            topWorldPoint, userOrigin, wDeg, pDeg, rDeg);
                        Vector33 bottomUserPoint = CoordinateConverter.ConvertToUserCoordinateSystem(
                            bottomWorldPoint, userOrigin, wDeg, pDeg, rDeg);


                        rightTopLaserPose = new Pose() { Position = new Data.Geometry.Point(topUserPoint.X, topUserPoint.Y, topUserPoint.Z), Orientation = rightPose.Orientation, Euler = rightPose.Euler };
                        rightBottomLaserPose = new Pose() { Position = new Data.Geometry.Point(bottomUserPoint.X, bottomUserPoint.Y, bottomUserPoint.Z), Orientation = rightPose.Orientation, Euler = rightPose.Euler };

                    }
                }
            }
            #endregion

            #region midPoseQueue
            {
                foreach (var process in macroProcess.ProcessSequence.ProcessList.Where(x => x.HasTag("ProfileMid")))
                {
                    var refSys = process?.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].RefSys;
                    if (refSys!=null)
                    {
                        var (_, middleTransform, _) = GetTransform(compensate, leftPlane, middlePlane, rightPlane, refSys);
                        var midPose = GetPose(middleTransform);
                        midPoseQueue.Enqueue(midPose);
                    }
                }
            }
            #endregion

            #region bottomPoseQueue
            {
                foreach (var process in macroProcess.ProcessSequence.ProcessList.Where(x => x.HasTag("ProfileBottom")))
                {
                    var refSys = process?.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].RefSys;
                    if (refSys!=null)
                    {
                        var (_, middleTransform, _) = GetTransform(compensate, leftPlane, middlePlane, rightPlane, refSys);
                        var midPose = GetPose(middleTransform);
                        bottomPoseQueue.Enqueue(midPose);
                    }
                }
            }
            #endregion

            return (leftPose, midPoseQueue, bottomPoseQueue, rightPose, leftTopLaserPose, leftBottomLaserPose, rightTopLaserPose, rightBottomLaserPose);
        }

        private Pose GetPose(Matrix<double> middleTransform)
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
            var directory = Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, $"LaserLogs/");
            if (!System.IO.Directory.Exists(directory))
                Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, $"{name}_lastin.json");

            var h = 0d;
            switch (this.Nest.Profile.Type)
            {
                case Profile.Types.ShapeType.H:
                    h = this.Nest.Profile.IdealHeight / 2 + this.Nest.Profile.ParamD / 2;
                    break;
                case Profile.Types.ShapeType.U:
                case Profile.Types.ShapeType.Rhs:
                    h = this.Nest.Profile.IdealHeight;
                    break;
                default:
                    throw new Exception("不支持的型材类型");
            }

            System.IO.File.AppendAllLines(path, ["输入:"]);
            System.IO.File.AppendAllLines(path, [$"leftPlane.PlanePoints:{leftPlane.PlanePoints.Count}"]);
            System.IO.File.AppendAllLines(path, [$"rightPlane.PlanePoints:{rightPlane.PlanePoints.Count}"]);
            System.IO.File.AppendAllLines(path, [$"middlePlane.PlanePoints:{middlePlane.PlanePoints.Count}"]);
            System.IO.File.AppendAllLines(path, [leftPlane.ToJson(),
                rightPlane.ToJson(),
                middlePlane.ToJson(),
                refFrame.ToJson(),
                this.Nest.Profile.IdealHeight.ToString(),
                this.Nest.Profile.IdealWidth.ToString(),
                h.ToString()]);

            (bool isValid, Matrix<double> leftTransform, Matrix<double> rightTransform, Matrix<double> middleTransform, double height, double width) =
                compensate.CalculateAll(leftPlane, rightPlane, middlePlane, refFrame, (double)this.Nest.Profile.IdealHeight, (double)this.Nest.Profile.IdealWidth, h);

            System.IO.File.AppendAllLines(path, ["输出:"]);
            System.IO.File.AppendAllLines(path, [$"leftPlane.PlanePoints:{leftPlane.PlanePoints.Count}"]);
            System.IO.File.AppendAllLines(path, [$"rightPlane.PlanePoints:{rightPlane.PlanePoints.Count}"]);
            System.IO.File.AppendAllLines(path, [$"middlePlane.PlanePoints:{middlePlane.PlanePoints.Count}"]);

            System.IO.File.AppendAllLines(path, [leftPlane.ToJson(),
                rightPlane.ToJson(),
                middlePlane.ToJson(),
                refFrame.ToJson(),
                this.Nest.Profile.IdealHeight.ToString(),
                this.Nest.Profile.IdealWidth.ToString(),
                h.ToString()]);

            System.IO.File.AppendAllLines(path, [leftTransform.ToJson(), middleTransform.ToJson(), rightTransform.ToJson()]);
            return (leftTransform, middleTransform, rightTransform);
        }

        /// <summary>
        /// 单个点的硬补偿
        /// </summary>
        /// <param name="process"></param>
        /// <param name="position"></param>
        public void RhsSinglePointHardCompensation(RDP.Process process, Robim.Data.Process.Cutting.Macro.Types.Position position)
        {
            switch (process.ProcessCase)
            {
                case RDP.Process.ProcessOneofCase.None:
                    break;
                case RDP.Process.ProcessOneofCase.ProcessSequence:
                    foreach (var p in process.ProcessSequence.ProcessList)
                    {
                        RhsSinglePointHardCompensation(p, position);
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
                                        FaceType? loc = null;

                                        if (data.TargetPoint[0].Pose.Position.Y < this.Nest.Profile.IdealWidth && data.TargetPoint[0].Pose.Position.Z > this.Nest.Profile.IdealHeight)
                                            loc = FaceType.ProfileHMid;
                                        else if (data.TargetPoint[0].Pose.Position.Y < this.Nest.Profile.IdealWidth && data.TargetPoint[0].Pose.Position.Z < 0)
                                            loc = FaceType.ProfileHBottom;
                                        else if (data.TargetPoint[0].Pose.Position.Y < 0)
                                            loc = FaceType.ProfileHRight;
                                        else if (data.TargetPoint[0].Pose.Position.Y > this.Nest.Profile.IdealWidth)
                                            loc = FaceType.ProfileHLeft;

                                        foreach (var targetPoint in data.TargetPoint)
                                        {
                                            if (targetPoint.Pose != null)
                                            {
                                                switch (loc)
                                                {
                                                    case FaceType.ProfileHRight:
                                                        targetPoint.Pose = targetPoint.Pose.MoveZ(-2.5f);
                                                        break;
                                                    case FaceType.ProfileHLeft:
                                                        targetPoint.Pose = targetPoint.Pose.MoveZ(-1.5f);
                                                        break;
                                                    case FaceType.ProfileHMid:
                                                        targetPoint.Pose = targetPoint.Pose.MoveZ(-3.5f);
                                                        break;
                                                    case FaceType.ProfileHBottom:
                                                        targetPoint.Pose = targetPoint.Pose.MoveZ(-9f);
                                                        break;
                                                }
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

        public void RhsSinglePointHardCompensation2(RDP.Process process, Robim.Data.Process.Cutting.Macro.Types.Position position)
        {
            switch (process.ProcessCase)
            {
                case RDP.Process.ProcessOneofCase.None:
                    break;
                case RDP.Process.ProcessOneofCase.ProcessSequence:
                    foreach (var p in process.ProcessSequence.ProcessList)
                    {
                        RhsSinglePointHardCompensation2(p, position);
                    }
                    break;
                case RDP.Process.ProcessOneofCase.ArmExecutePlan:
                    {
                        var dataList = process.ArmExecutePlan.ArmExecutionData;
                        if (dataList[0].Type == ArmExecutionData.Types.Type.Line && dataList.Count == 1)
                            foreach (var data in dataList)
                            {
                                switch (data.Type)
                                {
                                    case ArmExecutionData.Types.Type.Line:
                                        {
                                            FaceType? loc = null;

                                            if (data.TargetPoint[0].Pose.Position.Y < this.Nest?.Profile.IdealWidth && data.TargetPoint[0].Pose.Position.Z > this.Nest.Profile.IdealHeight)
                                                loc = FaceType.ProfileHMid;
                                            else if (data.TargetPoint[0].Pose.Position.Y < this.Nest?.Profile.IdealWidth && data.TargetPoint[0].Pose.Position.Z < 0)
                                                loc = FaceType.ProfileHBottom;
                                            else if (data.TargetPoint[0].Pose.Position.Y < 0)
                                                loc = FaceType.ProfileHRight;
                                            else if (data.TargetPoint[0].Pose.Position.Y > this.Nest?.Profile.IdealWidth)
                                                loc = FaceType.ProfileHLeft;

                                            for (int i = 0; i < data.TargetPoint.Count; i++)
                                            {
                                                var targetPoint = data.TargetPoint[i];
                                                if (targetPoint.Pose != null)
                                                {
                                                    switch (loc)
                                                    {
                                                        case FaceType.ProfileHRight:

                                                            break;
                                                        case FaceType.ProfileHLeft:
                                                            {
                                                                var sign = Math.Sign(data.TargetPoint[data.TargetPoint.Count - 1].Pose.Position.Z - data.TargetPoint[0].Pose.Position.Z);
                                                                var deltXValue = 1.5d;
                                                                var deltRadian = Math.Atan(deltXValue/100);
                                                                var deltDegree = deltRadian * 180 / Math.PI;
                                                                var deltX = Math.Tan(deltRadian) * this.Nest?.Profile.IdealHeight;
                                                                var deltPerX = deltX! / (data.TargetPoint.Count - 1);
                                                                if (sign == -1)
                                                                {
                                                                    targetPoint.Pose.Position.X += deltPerX.Value * i;
                                                                }
                                                                else if (sign == 1)
                                                                {
                                                                    targetPoint.Pose.Position.X += deltPerX.Value * (data.TargetPoint.Count - 1 - i);
                                                                }
                                                            }
                                                            break;
                                                        case FaceType.ProfileHMid:
                                                        case FaceType.ProfileHBottom:
                                                            {
                                                                var sign = Math.Sign(data.TargetPoint[0].Pose.Position.Y - data.TargetPoint[data.TargetPoint.Count - 1].Pose.Position.Y);
                                                                var deltXValue = 1.5d;
                                                                var deltRadian = Math.Atan(deltXValue/100);
                                                                var deltDegree = deltRadian * 180 / Math.PI;
                                                                var deltX = Math.Tan(deltRadian) * this.Nest?.Profile.IdealWidth;
                                                                var deltPerX = deltX! / (data.TargetPoint.Count - 1);
                                                                if (sign == -1)
                                                                {
                                                                    targetPoint.Pose.Position.X += deltPerX.Value * i;
                                                                }
                                                                else if (sign == 1)
                                                                {
                                                                    targetPoint.Pose.Position.X += deltPerX.Value * (data.TargetPoint.Count - 1 - i);
                                                                }
                                                            }

                                                            if (loc == FaceType.ProfileHBottom)
                                                            {
                                                                targetPoint.Pose.Position.X += -2;
                                                            }
                                                            break;
                                                    }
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
        #region 不用了

        /// <summary>
        /// 点激光补偿
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> LaserPointCompensationV2(MacroContext activityContext)
        {
            var robot = activityContext.Executor.CutRobot;

            //机器人坐标系下，外部轴实际方向
            double[] translation = { -0.0098769, 0.999918, -0.00811689 };

            // 将数组转换为 Vector<double>
            var axis = Vector<double>.Build.DenseOfArray(translation);

            // 实例化 Compensate 类
            var compensate = new Compensate(axis, 90.6);

            var laserProcess = activityContext.Data.LaserMeasurementProcess;
            var macroProcess = activityContext.Data.PlannedProcess;

            var leftPlane = new Compensate.PlaneData();
            var middlePlane = new Compensate.PlaneData();
            var rightPlane = new Compensate.PlaneData();
            var taskList = new List<Task>();

            Pose? leftFirePose = null, rightFirePose = null;
            if (laserProcess.ProcessSequence.ProcessList.Count == 4)
            {
                foreach (var process in laserProcess.ProcessSequence.ProcessList)
                {
                    switch (process.ProcessSequence.Name)
                    {
                        case "ProfileHLeft":
                            {
                                var task = Task.Run(() =>
                                {
                                    (leftPlane, leftFirePose) = BuildPlane(robot, process, process.ProcessSequence.Name);
                                });
                                taskList.Add(task);
                            }
                            break;
                        case "ProfileHMid":
                            {
                                var task = Task.Run(() =>
                                {
                                    (middlePlane, _) = BuildPlane(robot, process, process.ProcessSequence.Name);

                                });
                                taskList.Add(task);
                            }
                            break;
                        case "ProfileHRight":
                            {
                                var task = Task.Run(() =>
                                {
                                    (rightPlane, rightFirePose) = BuildPlane(robot, process, process.ProcessSequence.Name);
                                });
                                taskList.Add(task);
                            }
                            break;
                        default:
                            break;
                    }
                }
                await Task.WhenAll(taskList);
            }
            else
            {
                throw new Exception("三面的点激光数据不正确!");
            }


            var path = Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "LaserLogs\\file_{DateTime.Now.ToString(\"yyyy-MM-ddHHmmssfff\")}.json");
            System.IO.File.WriteAllLines(path, [leftPlane.ToJson(), middlePlane.ToJson(), rightPlane.ToJson()]);

            var (leftPose, midPoseQueue, bottomPoseQueue, rightPose, _, _, _, _) =
                GetPose(compensate, macroProcess, leftPlane, middlePlane, rightPlane);

            var workeProcess = activityContext.Data.PlannedProcess.Clone();

            var originRefsys = SetRefsys(workeProcess, leftPose, midPoseQueue, bottomPoseQueue, rightPose);

            //对点激光补偿进行二次补偿
            RhsSinglePointHardCompensation(workeProcess, this.Macro.Position);


            if (leftFirePose == null || rightFirePose == null)
                throw new Exception("找不到点激光采样的左右翼板的起弧点，不能进行动态硬补偿!");

            var poses = new[] { leftPose, rightPose };

            if (poses.Any(p => p.Position.X == 0 || p.Position.Y == 0 || p.Position.Z == 0 || p.Orientation.X == 0 || p.Orientation.Y == 0 || p.Orientation.Z == 0 || p.Orientation.W == 0))
                throw new Exception("用户坐标系为空！");

            leftFirePose = ChangeToUserFrame(leftFirePose, leftPose);
            rightFirePose = ChangeToUserFrame(rightFirePose, rightPose);

            //SinglePointAutoCompensation(workeProcess,
            //                                this.Macro.Position,
            //                                leftFirePose,
            //                                rightFirePose);

            WorkProcess = workeProcess;

            return await Task.FromResult(ActivityResult.Completed);
        }

        /// <summary>
        /// 单个点的自动补偿
        /// </summary>
        /// <param name="process"></param>
        /// <param name="position"></param>
        /// <param name="leftTopLaserPose"></param>
        /// <param name="leftBottomLaserPose"></param>
        /// <param name="rightTopLaserPose"></param>
        /// <param name="rightBottomLaserPose"></param>
        public void SinglePointAutoCompensation(RDP.Process process,
            Robim.Data.Process.Cutting.Macro.Types.Position position,
            Pose? leftFirePose,
            Pose? rightFirePose)
        {
            switch (process.ProcessCase)
            {
                case RDP.Process.ProcessOneofCase.None:
                    break;
                case RDP.Process.ProcessOneofCase.ProcessSequence:
                    for (int i = 0; i < process.ProcessSequence.ProcessList.Count - 1; i++)
                    {
                        var p = process.ProcessSequence.ProcessList[i];
                        SinglePointAutoCompensation(p, position, leftFirePose, rightFirePose);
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
                                    if (dataList[0].Type == ArmExecutionData.Types.Type.Line)
                                    {
                                        FaceType? loc; double deltXHLeft = 0d, deltYHLeft = 0d, deltZHLeft = 0d, deltXHRight = 0d, deltYHRight = 0d, deltZHRight = 0d;
                                        var firstFirePoint = data.TargetPoint[0];

                                        if (data.TargetPoint[1].Pose.Position.Y < this.Nest.Profile.IdealWidth && data.TargetPoint[1].Pose.Position.Y > 0)
                                        {
                                            loc = FaceType.ProfileHMid;
                                        }
                                        else if (data.TargetPoint[1].Pose.Position.Y < 0)
                                        {
                                            loc = FaceType.ProfileHRight;
                                            {
                                                deltXHRight = rightFirePose.Position.X - data.TargetPoint[1].Pose.MoveZ(10).Position.X;
                                                deltYHRight = rightFirePose.Position.Y - data.TargetPoint[1].Pose.MoveZ(10).Position.Y;
                                                deltZHRight = rightFirePose.Position.Z - data.TargetPoint[1].Pose.MoveZ(10).Position.Z;
                                            }
                                        }
                                        else
                                        {
                                            loc = FaceType.ProfileHLeft;
                                            {
                                                deltXHLeft = leftFirePose.Position.X - data.TargetPoint[1].Pose.MoveZ(10).Position.X;
                                                deltYHLeft = leftFirePose.Position.Y - data.TargetPoint[1].Pose.MoveZ(10).Position.Y;
                                                deltZHLeft = leftFirePose.Position.Z - data.TargetPoint[1].Pose.MoveZ(10).Position.Z;
                                            }
                                        }
                                        deltZHRight -= 1;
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
                                                                //左端宏右翼板
                                                                targetPoint.Pose.Position.X += 2;
                                                                targetPoint.Pose.Position.X += deltXHRight;
                                                                targetPoint.Pose.Position.Y += deltYHRight;
                                                                targetPoint.Pose.Position.Z += deltZHRight;
                                                                break;
                                                            case FaceType.ProfileHLeft:
                                                                //左端宏左翼板
                                                                targetPoint.Pose.Position.X += deltXHLeft;
                                                                targetPoint.Pose.Position.Y += deltYHLeft;
                                                                targetPoint.Pose.Position.Z += deltZHLeft;
                                                                break;
                                                            case FaceType.ProfileHMid:
                                                                //左端宏腹板
                                                                targetPoint.Pose.Position.X -= 2;

                                                                targetPoint.Pose.Position.X += deltXHLeft;
                                                                targetPoint.Pose.Position.Y += deltYHLeft;
                                                                targetPoint.Pose.Position.Z += deltZHLeft;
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
                                                                //右端宏右翼板
                                                                targetPoint.Pose.Position.X += 2;
                                                                targetPoint.Pose.Position.X += deltXHRight;
                                                                targetPoint.Pose.Position.Y += deltYHRight;
                                                                targetPoint.Pose.Position.Z += deltZHRight;
                                                                break;
                                                            case FaceType.ProfileHLeft:
                                                                //右端宏左翼板
                                                                targetPoint.Pose.Position.X += deltXHLeft;
                                                                targetPoint.Pose.Position.Y += deltYHLeft;
                                                                targetPoint.Pose.Position.Z += deltZHLeft;
                                                                break;
                                                            case FaceType.ProfileHMid:
                                                                //右端宏腹板
                                                                targetPoint.Pose.Position.X += 5;

                                                                targetPoint.Pose.Position.X += deltXHLeft;
                                                                targetPoint.Pose.Position.Y += deltYHLeft;
                                                                targetPoint.Pose.Position.Z += deltZHLeft;

                                                                break;
                                                            default:
                                                                break;
                                                        }
                                                        break;
                                                    default:
                                                        break;
                                                }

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

        #endregion

        private (Compensate.PlaneData, Pose?) BuildPlane(Device.Robot.Robot robot, RDP.Process process, string faceType)
        {
            var originExternalAxis = process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].TargetPoint[0].Paramters.FirstOrDefault(x => x.Name == "ExternalAxis")?.Value;
            var originExt = JsonConvert.DeserializeObject<double[]>(originExternalAxis);
            var plane = new Compensate.PlaneData
            {
                laserExt = process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData[1].TargetPoint[0].ExternalAxis[0],
                cutExt = originExt[0],
                PlanePoints = new List<Vector<double>>(),
            };
            Pose? topFirePose = null, bottomFirePose = null;
            foreach (var data in process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData)
            {
                switch (data.Type)
                {
                    case ArmExecutionData.Types.Type.Line:
                        var topTask = Task.Run(() =>
                        {
                            GetTopPoint(robot, faceType, plane, data);
                            topFirePose = GetTopFirePose(robot, faceType, data);
                        });

                        var middleTask = Task.Run(() =>
                        {
                            GetMiddlePoint(robot, faceType, plane, data);
                        });

                        var bottomTask = Task.Run(() =>
                        {
                            GetBottomPoint(robot, faceType, plane, data);
                            bottomFirePose = GetBottomFirePose(robot, faceType, data);
                        });
                        Task.WaitAll([topTask, middleTask, bottomTask]);

                        break;
                    default:
                        break;
                }
            }
            return (plane, topFirePose ?? bottomFirePose);
        }

        #region GetMiddlePoint

        private void GetMiddlePoint(Device.Robot.Robot robot, string faceType, Compensate.PlaneData plane, ArmExecutionData data)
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

        private void GetBottomPoint(Device.Robot.Robot robot, string faceType, Compensate.PlaneData plane, ArmExecutionData data)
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

        private void GetTopPoint(Device.Robot.Robot robot, string faceType, Compensate.PlaneData plane, ArmExecutionData data)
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

        private Pose? GetTopFirePose(Device.Robot.Robot robot, string faceType, ArmExecutionData data)
        {
            Pose? topFirePose = null;
            var topTargetPoint = data.TargetPoint.Where(x =>
                                x.Paramters.Any(x => x.Name == "FaceType" && x.Value == faceType)
                                && x.Paramters.Any(x => x.Name == "ClosePosition" && x.Value == "Top")
                                && x.Paramters.Any(x => x.Name == "FireType" && x.Value == "Open")
                                && x.Paramters.Any(x => x.Name == "IsMeasurementPoint" && x.Value == "True")).FirstOrDefault();
            if (topTargetPoint != null)
            {
                float.TryParse(topTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceMaxValue")?.Value, out float maxVlaue);
                float.TryParse(topTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceMinValue")?.Value, out float minVlaue);
                var topDistanceNumber1 = topTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceRNumber")?.Value.Split(',')[0];
                var topDistance1 = robot.RpRobotInterface.ReadVarFloat($"R[{topDistanceNumber1}]");
                if (topDistance1 < minVlaue || topDistance1 > maxVlaue)
                    throw new Exception($"点激光测量距离异常{topDistance1}({minVlaue}-{maxVlaue})");

                var topPositionNumber1 = topTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "PositionPRNumber")?.Value.Split(',')[0];
                var topPosition1 = robot.RpRobotInterface.ReadVarPose($"PR[{topPositionNumber1}]");
                var topPose1 = topPosition1.MoveZ(topDistance1);

                var topDistanceNumber2 = topTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceRNumber")?.Value.Split(',')[1];
                var topDistance2 = robot.RpRobotInterface.ReadVarFloat($"R[{topDistanceNumber2}]");

                if (topDistance2 < minVlaue || topDistance2 > maxVlaue)
                    throw new Exception($"{faceType}点激光测量距离异常{topDistance2}({minVlaue}-{maxVlaue})");

                var topPositionNumber2 = topTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "PositionPRNumber")?.Value.Split(',')[1];
                var topPosition2 = robot.RpRobotInterface.ReadVarPose($"PR[{topPositionNumber2}]");
                var topPose2 = topPosition2.MoveZ(topDistance2);

                topFirePose = new Pose()
                {
                    Position = new Point(topPose1.Position.X, topPose2.Position.Y, topPose1.Position.Z)
                };

            }
            return topFirePose;
        }

        private Pose? GetBottomFirePose(Device.Robot.Robot robot, string faceType, ArmExecutionData data)
        {
            Pose? bottomFirePose = null;
            var bottomTargetPoint = data.TargetPoint.Where(x =>
                                x.Paramters.Any(x => x.Name == "FaceType" && x.Value == faceType)
                                && x.Paramters.Any(x => x.Name == "ClosePosition" && x.Value == "Bottom")
                                && x.Paramters.Any(x => x.Name == "FireType" && x.Value == "Open")
                                && x.Paramters.Any(x => x.Name == "IsMeasurementPoint" && x.Value == "True")).FirstOrDefault();
            if (bottomTargetPoint != null)
            {
                float.TryParse(bottomTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceMaxValue")?.Value, out float maxVlaue);
                float.TryParse(bottomTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceMinValue")?.Value, out float minVlaue);
                var topDistanceNumber1 = bottomTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceRNumber")?.Value.Split(',')[0];
                var topDistance1 = robot.RpRobotInterface.ReadVarFloat($"R[{topDistanceNumber1}]");
                if (topDistance1 < minVlaue || topDistance1 > maxVlaue)
                    throw new Exception($"点激光测量距离异常{topDistance1}({minVlaue}-{maxVlaue})");

                var topPositionNumber1 = bottomTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "PositionPRNumber")?.Value.Split(',')[0];
                var topPosition1 = robot.RpRobotInterface.ReadVarPose($"PR[{topPositionNumber1}]");
                var topPose1 = topPosition1.MoveZ(topDistance1);

                var topDistanceNumber2 = bottomTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "DistanceRNumber")?.Value.Split(',')[1];
                var topDistance2 = robot.RpRobotInterface.ReadVarFloat($"R[{topDistanceNumber2}]");

                if (topDistance2 < minVlaue || topDistance2 > maxVlaue)
                    throw new Exception($"{faceType}点激光测量距离异常{topDistance2}({minVlaue}-{maxVlaue})");

                var topPositionNumber2 = bottomTargetPoint?.Paramters.FirstOrDefault(x => x.Name == "PositionPRNumber")?.Value.Split(',')[1];
                var topPosition2 = robot.RpRobotInterface.ReadVarPose($"PR[{topPositionNumber2}]");
                var topPose2 = topPosition2.MoveZ(topDistance2);

                bottomFirePose = new Pose()
                {
                    Position = new Point(topPose1.Position.X, topPose2.Position.Y, topPose1.Position.Z)
                };

            }
            return bottomFirePose;
        }
        #endregion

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
            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[116]=0" } });
            for (int planeIdx = 0; planeIdx < laserPlanedProces.ProcessSequence.ProcessList.Count; planeIdx++)
            {
                var oneSideProcess = laserPlanedProces.ProcessSequence.ProcessList[planeIdx];
                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" !plane_{planeIdx + 1}" } });
                scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = $" R[116]={planeIdx + 1}" } });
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
                    ptpPoint.Velocity = 10;
                    ptpPoint.Acceleration = 10;
                    if (idx >= ptpExecutionData.TargetPoint.Count - 1)
                    {
                        ptpPoint.Cnt = 0;
                    }
                    else
                    {
                        ptpPoint.Cnt = 0;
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

        protected override async Task<ActivityResult> OnAfterExecuteChild(Workflow.ChildActivity<Actions, MacroContext> childActivity)
        {
            return await Task.FromResult(ActivityResult.Completed);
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
                                    targetPoint.Cnt = 0;
                                    targetPoint.Velocity = 10;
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
                                int cnt = 0;
                                if (i >= pushArmExecutionData.TargetPoint.Count - 1)
                                {
                                    cnt = -1;
                                }
                                actionProcess.ArmExecutePlan.ArmExecutionData.Add(new ArmExecutionData()
                                {
                                    Type = ArmExecutionData.Types.Type.Ptp,
                                    TargetPoint = {
                                                new TargetPoint()
                                                {
                                                    //使用推料的轴值
                                                    ExternalAxis = { targetPoint.ExternalAxis[0], pushExtVal },
                                                    Positions = { targetPoint.Positions},
                                                    Cnt = cnt,
                                                    Velocity = 10,
                                                    Acceleration = 10,
                                                }
                                            }
                                });
                            }

                            ArmExecutionData lineArmExecutionData = firstArmExecutionData[1];
                            actionProcess.ArmExecutePlan.ArmExecutionData.Add(lineArmExecutionData);
                            AddOffset(actionProcess);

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
                            AddOffset(fabProcess);
                            cutProcess.ProcessSequence.ProcessList.Add(fabProcess);
                        }

                        cutProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new ProcCustomCommand() { CustomCommand = "  LBL[1]" } });
                        allScriptProces.Add(cutProcess);
                    }
                }
            }

            return allScriptProces;
        }

        /// <summary>
        /// 为Line点添加偏移
        /// </summary>
        /// <param name="process"></param>
        private static void AddOffset(RDP.Process process)
        {
            List<TargetPoint> points = new List<TargetPoint>();
            CollectTargetPoint(process, ArmExecutionData.Types.Type.Line, points);
            if (points.Count <= 1)
            {
                return;
            }
            for (int i = 0; i < points.Count; i++)
            {
                points[i].ArmOffset = new ArmOffset()
                {
                    //基于用户坐标系
                    RefType = ArmOffsetRefType.User,
                    //范围偏移
                    ScopeType = ArmOffsetScopeType.Range,
                    //偏移变量
                    VarPack = new VariablePack()
                    {
                        //位置寄存器地址
                        Address = 53,
                    }
                };
            }
        }

        /// <summary>
        /// 提取点
        /// </summary>
        /// <param name="process"></param>
        /// <param name="points"></param>
        private static void CollectTargetPoint(RDP.Process process, ArmExecutionData.Types.Type type, List<TargetPoint> points)
        {
            if (process.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence)
            {
                foreach (var subProcess in process.ProcessSequence.ProcessList)
                {
                    CollectTargetPoint(subProcess, type, points);
                }
            }
            else if (process.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
            {
                foreach (var armExecutionData in process.ArmExecutePlan.ArmExecutionData)
                {
                    if (armExecutionData.Type == type)
                    {
                        points.AddRange(armExecutionData.TargetPoint);
                    }
                }
            }
        }
    }
    #region 类定义
    public struct Vector33
    {
        public double X;
        public double Y;
        public double Z;

        public Vector33(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    public class CoordinateConverter
    {
        public static Vector33 ConvertToUserCoordinateSystem(Vector33 worldPoint, Vector33 userOrigin, double wDeg, double pDeg, double rDeg)
        {
            // 1. 将欧拉角转换为弧度
            double wRad = Math.PI * wDeg / 180;
            double pRad = Math.PI * pDeg / 180;
            double rRad = Math.PI * rDeg / 180;

            // 2. 构建旋转矩阵（顺序：X-Y-Z）
            double[,] Rx = CreateRotationX(wRad);
            double[,] Ry = CreateRotationY(pRad);
            double[,] Rz = CreateRotationZ(rRad);

            // 3. 计算总旋转矩阵 R = Rz * Ry * Rx
            double[,] Rxy = MultiplyMatrices(Ry, Rx);
            double[,] R = MultiplyMatrices(Rz, Rxy);

            // 4. 转置旋转矩阵（R^T）
            double[,] RTransposed = TransposeMatrix(R);

            // 5. 计算向量差 (P_world - O_user)
            Vector33 vectorDifference = new Vector33(
                worldPoint.X - userOrigin.X,
                worldPoint.Y - userOrigin.Y,
                worldPoint.Z - userOrigin.Z
            );

            // 6. 应用旋转矩阵转置得到用户坐标系点
            Vector33 userPoint = MultiplyMatrixVector(RTransposed, vectorDifference);

            return userPoint;
        }

        // 辅助方法：创建绕X轴的旋转矩阵
        private static double[,] CreateRotationX(double angle)
        {
            double cos = Math.Cos(angle);
            double sin = Math.Sin(angle);
            return new double[,]
            {
            { 1, 0, 0 },
            { 0, cos, -sin },
            { 0, sin, cos }
            };
        }

        // 辅助方法：创建绕Y轴的旋转矩阵
        private static double[,] CreateRotationY(double angle)
        {
            double cos = Math.Cos(angle);
            double sin = Math.Sin(angle);
            return new double[,]
            {
            { cos, 0, sin },
            { 0, 1, 0 },
            { -sin, 0, cos }
            };
        }

        // 辅助方法：创建绕Z轴的旋转矩阵
        private static double[,] CreateRotationZ(double angle)
        {
            double cos = Math.Cos(angle);
            double sin = Math.Sin(angle);
            return new double[,]
            {
            { cos, -sin, 0 },
            { sin, cos, 0 },
            { 0, 0, 1 }
            };
        }

        // 矩阵相乘
        private static double[,] MultiplyMatrices(double[,] a, double[,] b)
        {
            int rowsA = a.GetLength(0);
            int colsA = a.GetLength(1);
            int rowsB = b.GetLength(0);
            int colsB = b.GetLength(1);

            if (colsA != rowsB)
                throw new ArgumentException("矩阵维度不匹配");

            double[,] result = new double[rowsA, colsB];
            for (int i = 0; i < rowsA; i++)
            {
                for (int j = 0; j < colsB; j++)
                {
                    result[i, j] = 0;
                    for (int k = 0; k < colsA; k++)
                    {
                        result[i, j] += a[i, k] * b[k, j];
                    }
                }
            }
            return result;
        }

        // 矩阵转置
        private static double[,] TransposeMatrix(double[,] matrix)
        {
            int rows = matrix.GetLength(0);
            int cols = matrix.GetLength(1);
            double[,] transposed = new double[cols, rows];
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    transposed[j, i] = matrix[i, j];
                }
            }
            return transposed;
        }

        // 矩阵与向量相乘
        private static Vector33 MultiplyMatrixVector(double[,] matrix, Vector33 vector)
        {
            return new Vector33(
                matrix[0, 0] * vector.X + matrix[0, 1] * vector.Y + matrix[0, 2] * vector.Z,
                matrix[1, 0] * vector.X + matrix[1, 1] * vector.Y + matrix[1, 2] * vector.Z,
                matrix[2, 0] * vector.X + matrix[2, 1] * vector.Y + matrix[2, 2] * vector.Z
            );
        }
    }
    #endregion
}