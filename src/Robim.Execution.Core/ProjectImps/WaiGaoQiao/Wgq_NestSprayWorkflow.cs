using NPOI.Util;
using Robim.Data.Geometry;
using Robim.Data.Math.Old;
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
    protected Robim.Device.PLC.PlcHostService InkjetControlService = new Robim.Device.PLC.PlcHostService();

    #endregion  Properties


    #region Constructor
    /// <summary>
    /// NestWorkflow 构造函数
    /// </summary>
    public NestSprayWorkflow(NestWorkflow nw)
        : base(nw)
    {

    }

    public override bool Init()
    {
        base.Init();

        Initialize();
        return true;
    }

    public override void Initialize()
    {
        base.Initialize();

        DeviceManager = NestWorkflow.DeviceManager;
        Executor = NestWorkflow.Executor;
        CuttingProcessClient = NestWorkflow.CuttingProcessClient;

        // 初始化plc服务
        var plc = DeviceManager.GetDevice<Robim.Device.PLC.ProfilePLC>();
        InkjetControlService.Init(NodeID_喷墨控制字节, NodeID_上位机喷墨状态字节, plc, OnInkjetControlCmd, OnBeforeInkjetControlAck);
    }
    #endregion  Constructor

    #region EventHandler


    //int unloadPartIdx = -1;
    byte _inkjetControlParam = 0;
    //string unloadNestId = "";
    protected async Task<int> OnBeforeInkjetControlAck(int cmd)
    {
        //unloadPartIdx = await UnloadService.ReadValueAsync<Int16>(ZYB_NodeID_出料工位零件索引);
        _inkjetControlParam = await InkjetControlService.ReadValueAsync<Byte>(NodeID_喷墨参数字节);
        //unloadNestId = await UnloadService.ReadValueAsync<string>(ZYB_NodeID_出料工位型材ID);
        //this.LogInfo($"读取到[出料工位零件索引]={unloadPartIdx},[出料参数字节]={unloadParam}, [出料工位型材ID]={unloadNestId}。");
        return 0;
    }

    /// <summary>
    /// 下料命令处理
    /// </summary>
    /// <param name="cmd"></param>
    /// <returns></returns>
    protected async Task<int> OnInkjetControlCmd(int cmd)
    {
        this.LogInfo($"OnInkjetControlCmd喷墨控制服务:开始");
        var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();

        // Step1 读取 下料参数
        //int partIdx = await UnloadService.ReadValueAsync<Int16>(ZYB_NodeID_出料工位零件索引);
        //byte param = await UnloadService.ReadValueAsync<Byte>(ZYB_NodeID_出料参数字节);
        //int partIdx = unloadPartIdx;
        byte param = _inkjetControlParam;

        上位机喷墨状态字节_Value status = 上位机喷墨状态字节_Value.状态正常;
        ActivityResult ret = ActivityResult.Completed;

        喷墨参数字节_Value inkjetParam = (喷墨参数字节_Value)param;
        if (喷墨参数字节_Value.开始喷墨 == inkjetParam)
        {
            this.LogInfo($"执行开始喷墨");
            // 写入后处理正在执行状态
            var bret = await InkjetControlService.WriteStatusByteAsync((byte)上位机喷墨状态字节_Value.正在执行后处理);
            if (!bret)
            {
                status = 上位机喷墨状态字节_Value.执行错误;
                return (int)status;
            }

            var printRet = printer.StartPrint();

            if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
            {
                log.Warn($"喷码软件开始失败，返回值={printRet}");
                status = 上位机喷墨状态字节_Value.开始喷墨失败;
            }
            else
            {
                log.Info($"开始喷墨成功。");
                status = 上位机喷墨状态字节_Value.执行完成;
            }
        }
        else if (喷墨参数字节_Value.停止喷墨 == inkjetParam)
        {
            this.LogInfo($"执行停止喷墨。");
            // 写入后处理正在执行状态
            var bret = await InkjetControlService.WriteStatusByteAsync((byte)上位机喷墨状态字节_Value.正在执行后处理);
            if (!bret)
            {
                status = 上位机喷墨状态字节_Value.执行错误;
                return (int)status;
            }

            var printRet = printer.StopPrint();

            if (printRet != Device.InkjetPrinter.XinShanLianPUV.RetValue.Success)
            {
                log.Warn($"喷码软件停止失败，返回值={printRet}");
                status = 上位机喷墨状态字节_Value.停止喷墨失败;
            }
            else
            {
                log.Info($"停止喷墨成功。");
                status = 上位机喷墨状态字节_Value.执行完成;
            }
        }
        else
        {
            this.LogWarn($"不支持的喷墨参数={param}, 无法执行。");
            status = 上位机喷墨状态字节_Value.参数不支持;
            return (int)status;
        }

        return (int)status;
    }


    #endregion EventHandler




    #region ExecuteMethod

    private RDP.Pose _robotTcpWorld = RDP.Pose.CreateWithEuler(320.699, 894.160, 878.800, -90.524, 0.5, 89.852, true);

    private System.Numerics.Matrix4x4 _matWorkpieceInWorld;
    private System.Numerics.Matrix4x4 _matWorldInWorkpiece;
    AdjustProcessParam _measurementData;
    RDP.Pose _printPoseInWorkpiece;

    RDP.Pose[] _laserPlanes;
    RDP.Pose ToolTcp => _measurementData.RefSystem;

    RDP.Pose GetRefSys(double x)
    {
        return _measurementData.MeasurementPoints[0].Pose;
    }

    /// <summary>
    /// 从工件坐标到打印坐标
    /// </summary>
    /// <param name="pose"></param>````
    /// <param name="selfModify"></param>
    /// <returns></returns>
    public RDP.TargetPoint WorkpieceToPrint(RDP.TargetPoint targetPoint)
    {
        var newTargetPoint = targetPoint.Clone();

        // 去掉外部轴
        // target.ext = _measurementData.ZeroOffsetX
        // targetPoint.X = 0
        // 这时候target.ext = _measurementData.ZeroOffsetX + targetPoint.X,
        // targetPoint.X换成_printPoseInWorkpiece.X,

        // 先把工件坐标转换到世界坐标
        //newTargetPoint.Pose = targetPoint.Pose.Multiply(_matWorkpieceInWorld);

        //newTargetPoint.Pose.Y = 

        newTargetPoint.ExternalAxis.Add(_measurementData.ZeroOffsetX + targetPoint.Pose.Position.X);
        newTargetPoint.Pose.Position.X = _printPoseInWorkpiece.Position.X;

        newTargetPoint.Pose = targetPoint.Pose.Multiply(_matWorkpieceInWorld);

        log.Debug($"喷码工件坐标:{targetPoint.Pose.ToStr()} ->世界坐标:{newTargetPoint.Pose.ToStr()}, 外部轴:{newTargetPoint.ExternalAxis:F2}");

        return newTargetPoint;
    }

    /// <summary>
    /// 工艺坐标转工件坐标
    /// </summary>
    /// <param name="targetPoint"></param>
    /// <returns></returns>
    public RDP.TargetPoint TechToWorkpiece(RDP.TargetPoint targetPoint)
    {
        var newTargetPoint = targetPoint.Clone();

        newTargetPoint.ExternalAxis.Add(_measurementData.ZeroOffsetX + targetPoint.Pose.Position.X);
        //newTargetPoint.Pose.Position.X = _printPoseInWorkpiece.Position.X;
        double y = newTargetPoint.Pose.Position.Y - Nest.Profile.WebProjectionWidth / 2;
        newTargetPoint.Pose = _printPoseInWorkpiece.Clone();
        newTargetPoint.Pose.Position.Y = y;

        log.Debug($"喷码工艺坐标:{targetPoint.Pose.ToStr()} ->工件坐标:{newTargetPoint.Pose.ToStr()}, 外部轴:{newTargetPoint.ExternalAxis:F2}");

        return newTargetPoint;
    }

    /// <summary>
    /// 工艺坐标转点激光打点坐标系
    /// </summary>
    /// <param name="targetPoint"></param>
    /// <returns></returns>
    public RDP.TargetPoint TechToLaserPoint(RDP.TargetPoint targetPoint)
    {
        // y方向的补偿偏移值
        double yCompOffset = 0;

        var newTargetPoint = targetPoint.Clone();
        //double remnentLen = Nest.Profile.RawLength - Nest.Profile.UsedLength;
        double extAxis = Nest.Profile.RawLength - targetPoint.Pose.Position.X + _measurementData.ZeroOffsetX;// - remnentLen;
        newTargetPoint.ExternalAxis.Add(extAxis);
        //newTargetPoint.ExternalAxis.Add(0);
        //newTargetPoint.Pose.Position.X = _printPoseInWorkpiece.Position.X;
        // Y坐标取反
        double y = -(newTargetPoint.Pose.Position.Y + Nest.Profile.WebProjectionWidth / 2);
        y += yCompOffset;
        double workpieceX = Nest.Profile.RawLength - targetPoint.Pose.Position.X;
        double yError = ErrorCompensator.Instance.GetError(workpieceX);
        log.Debug($"在工件X={workpieceX:F2}处：Y误差补偿值:{yError:F2}mm，RawLength={Nest.Profile.RawLength:F2}");
        y += yError;

        newTargetPoint.Pose = RDP.Pose.Create();
        newTargetPoint.Pose.Position.Y = y;

        log.Debug($"喷码工艺坐标:{targetPoint.Pose.ToStr()} ->点激光打点坐标系:{newTargetPoint.Pose.ToStr()}, 外部轴:{newTargetPoint.ExternalAxis:F2}");

        return newTargetPoint;
    }


    void InitParam(AdjustProcessParam param)
    {
        _measurementData = param;

        // 工件坐标系B到世界坐标系A
        //B的X + 为A的Y -
        //B的Y + 为A的Z +
        //B的Z + 为A的X -
        // ZYX = -90,0,90
        //System.Numerics.Matrix4x4 matWorkpieceInWorld = new System.Numerics.Matrix4x4(
        //    0, -1, 0, 0,
        //    0, 0, 1, 0,
        //    -1, 0, 0, 0,
        //    0, -_workpieceXOffset, 0, 1
        //    );

        var matWorkpieceInWorld = param.WorkpieceOriginPose.ToMatrix4x4();
        //var matWorkpieceInWorld = param.RefSystem.ToMatrix4x4();

        //// matWorkpieceInWorld只是把X坐标轴方向弄对了，Z要旋转个腹板对水平面的夹角
        //double webTiltAngle = 90 - Nest.Profile.FlangeTiltAngle;
        //var rotMat = System.Numerics.Matrix4x4.CreateFromAxisAngle(new System.Numerics.Vector3(0, 0, 1), (float)(webTiltAngle * Math.PI / 180));
        //matWorkpieceInWorld = rotMat * matWorkpieceInWorld;

        _matWorkpieceInWorld = matWorkpieceInWorld;

        System.Numerics.Matrix4x4.Invert(_matWorkpieceInWorld, out var matWorldInWorkpiece);
        _matWorldInWorkpiece = matWorldInWorkpiece;

        _printPoseInWorkpiece = (_matWorkpieceInWorld * _robotTcpWorld.ToMatrix4x4()).ToPose();
        DumpHelper.DumpMsg(_printPoseInWorkpiece, "printPoseInWorkpiece_test.json");

        _printPoseInWorkpiece = _robotTcpWorld * matWorldInWorkpiece;
        DumpHelper.DumpMsg(_printPoseInWorkpiece, "printPoseInWorkpiece.json");

        int laserPlaneCount = param.MeasurementPoints.Count / 3;
        _laserPlanes = new Pose[laserPlaneCount];
        for (int i = 0; i < laserPlaneCount; i ++)
        {
            _laserPlanes[i] = PlaneFrom3Point(param.MeasurementPoints[i].Pose, param.MeasurementPoints[i + 1].Pose, param.MeasurementPoints[i + 2].Pose);
        }

        // 目前只用第一个激光平面
        _printPoseInWorkpiece = _laserPlanes[0] * matWorldInWorkpiece;
    }

    public static RDP.Pose PlaneFrom3Point(RDP.Pose pose1, RDP.Pose pose2,RDP.Pose pose3)
    {
        RDP.Pose pose = RDP.Pose.Create(
            (pose1.Position.X + pose1.Position.X + pose1.Position.X) / 3,
            (pose1.Position.Y + pose1.Position.Y + pose1.Position.Y) / 3,
            (pose1.Position.Z + pose1.Position.Z + pose1.Position.Z) / 3);

        pose.Orientation = pose1.Orientation;

        return pose;
    }


    /// <summary>
    /// 根据点激光的测量数据分割线段
    /// </summary>
    /// <param name="process"></param>
    /// <returns></returns>
    RDP.Process SplitLineByLaserData(RDP.ArmExecutionData exeData)
    {
        var groupsDict = _measurementData.MeasurementPoints.ToDictionary(
            p => p.ExternalAixs,
            p => new RDP.ArmExecutionData()
            {
                RefSys = p.Pose,
                Type = ArmExecutionData.Types.Type.Line,
                Tools = ToolTcp
            }
            );

        foreach (var target in exeData.TargetPoint)
        {
            var ext = target.ExternalAxis[0];

            // 找到和 b 最近的轴值
            var closest = groupsDict
                .OrderBy(a => Math.Abs(a.Key - ext))
                .First();

            closest.Value.TargetPoint.Add(target);
        }

        RDP.Process proc = new RDP.Process
        {
            ArmExecutePlan = new Robim.Data.Process.ProcArmExecutePlan()
        };

        foreach (var item in groupsDict.OrderBy(x=>x.Key))
        {
            if (item.Value.TargetPoint.Count < 1)
                continue;
            proc.ArmExecutePlan.ArmExecutionData.Add(item.Value);
        }
        
        return proc;
    }


    /// <summary>
    /// 生成逆直线后处理
    /// </summary>
    /// <param name="part"></param>
    /// <returns></returns>
    public override List<RDP.Process> GenBendingScript(Part part, float measureResult)
    {
        float safeUpZ = 100f;
        var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");

        var adustParam = ReadAdjustProcessParam();
        InitParam(adustParam);

        // 生成逆直线后处理的需求聊天记录
        // https://applink.feishu.cn/client/message/link/open?token=AmbhLq28iAACZ%2F42FisFgAM%3D

        float nozzleHeight = printRobot.RpRobotInterface.ReadVarFloat($"R[197]");
        log.Debug($"读取喷码机器人R[197]画线高度补偿:{nozzleHeight:F2}");

        //part.BendingTableGroup.BendingTable

        List<RDP.Process> procList = new List<RDP.Process>();
        var sortedCurves = new List<Curve>();
        var curves = part.BendingTableGroup.ContourCurves;
        if (curves.Count()> 0)
        {
            sortedCurves = part.BendingTableGroup.ContourCurves
    .OrderByDescending(curve => curve.PolyLineCurve.Points.First().X)
    .ToList();
        }

        foreach (var curve in sortedCurves)
        {
            if (curve.PolyLineCurve is null)
                continue;

            var process = curve.PolyLineCurve.ToProcess();

            TargetPoint? firstTarget = null;
            TargetPoint? lastTarget = null;

            process.ForEach((Robim.Data.Process.ProcArmExecutePlan armExecutePlan) =>
            {
                foreach (var armExecutionData in armExecutePlan.ArmExecutionData)
                {
                    for (int i = 0; i < armExecutionData.TargetPoint.Count; i++)
                    {
                        var point = armExecutionData.TargetPoint[i];
                        //point.Pose.Orientation = 
                        //point.Pose = WorkpieceToPrint(point.Pose);
                        //point.Pose.ToMatrix4x4 = measureResult
                        //point.Pose.Position.Y /= 2; // 先把尺寸减半为了测试

                        point.Velocity = 100;
                        point.Cnt = 100;
                        // 定制生成的后处理
                        //point.ArmOffset = ArmOffset.Create(ArmOffsetRefType.Tool, ArmOffsetScopeType.SinglePoint, 58);

                        // 计算外部轴
                        // target.ext = _measurementData.ZeroOffsetX
                        // targetPoint.X = 0
                        // 这时候target.ext = _measurementData.ZeroOffsetX + targetPoint.X,
                        // targetPoint.X换成_printPoseInWorkpiece.X,
                        //point.ExternalAxis.Add(_measurementData.ZeroOffsetX + point.Pose.Position.X);
                        //point.Pose.Position.X = _printPoseInWorkpiece.Position.X;

                        //point = WorkpieceToPrint(point);
                        //point = TechToWorkpiece(point);
                        point = TechToLaserPoint(point);
                        // 喷头抬高
                        point.Pose = point.Pose.MoveZ(nozzleHeight);

                        armExecutionData.TargetPoint[i] = point;

                        firstTarget ??= point;
                        lastTarget = point;
                    }
                    // 倒顺序一下
                    var t = armExecutionData.TargetPoint.Clone().Reverse();
                    armExecutionData.TargetPoint.Clear();
                    armExecutionData.TargetPoint.AddRange(t);

                    //armExecutionData.RefSys = _measurementData.WorkpieceOriginPose;
                    armExecutionData.RefSys = GetRefSys(0);

                    armExecutionData.Tools = ToolTcp;
                    //armExecutionData.RefSys = RDP.Pose.Create();
                }
                return true;
            });

            process = SplitLineByLaserData(process.ArmExecutePlan.ArmExecutionData[0]);
            process.AddTag("coord");


            //foreach (var bendingTable in part.BendingTableGroup.BendingTable)
            //{
            //    Robim.Data.Process.ArmExecutionData armExecutionData = new Robim.Data.Process.ArmExecutionData();
            //    armExecutionData.Type = RDP.ArmExecutionData.Types.Type.Line;

            //    for (int i = 0; i < bendingTable.Points.Count; i++)
            //    {
            //        var point = bendingTable.Points[i];
            //        var targPoint = new RDP.TargetPoint
            //        {
            //            Pose = Pose.Create(point.U, point.V, 0)
            //        };
            //        armExecutionData.TargetPoint.Add(targPoint);
            //    }
            //}


            // 生成靠近的移动指令（第一个点靠近)
            //var procApproach = process.Clone();
            //(ProcArmExecutePlan approachExe, var approachSeq, var approachIndex) = procApproach.Find<ProcArmExecutePlan>();
            //var firstPoint = approachExe?.ArmExecutionData[0].TargetPoint[0];
            //approachExe?.ArmExecutionData[0].TargetPoint.Clear();
            //approachExe?.ArmExecutionData[0].TargetPoint.Add(firstPoint);

            var firstExeData = process.ArmExecutePlan.ArmExecutionData.First().Clone();
            var lastExeData = process.ArmExecutePlan.ArmExecutionData.Last().Clone();

            firstTarget = firstExeData.TargetPoint.First();
            lastTarget = lastExeData.TargetPoint.Last();

            if (null == firstTarget || null == lastTarget)
                return null;


            // 划线路径前后都需要增加100mm的距离进行加速
            var firstTargetRight100mm = firstTarget.Clone();
            firstTargetRight100mm.ExternalAxis[0] -= 100;
            var lastTargetLeft100mm = lastTarget.Clone();
            lastTargetLeft100mm.ExternalAxis[0] += 100;

            // 抬高到安全高度
            var firstTargetRightUp = firstTargetRight100mm.Clone();
            firstTargetRightUp.Pose.Position.Z  += safeUpZ;
            var lastTargetLeftUp = lastTargetLeft100mm.Clone();
            lastTargetLeftUp.Pose.Position.Z += safeUpZ;

            firstExeData.TargetPoint.Clear();
            lastExeData.TargetPoint.Clear();
            var firstExeData1 = firstExeData.Clone();
            var lastExeData1 = lastExeData.Clone();
            var firstExeData2 = firstExeData.Clone();
            var lastExeData2 = lastExeData.Clone();

            firstExeData1.TargetPoint.Add(firstTargetRightUp);
            firstExeData1.TargetPoint.Add(firstTargetRight100mm);
            firstExeData2.TargetPoint.Add(firstTargetRight100mm);
            firstExeData2.TargetPoint.Add(firstTarget);

            lastExeData1.TargetPoint.Add(lastTarget);
            lastExeData1.TargetPoint.Add(lastTargetLeft100mm);
            lastExeData2.TargetPoint.Add(lastTargetLeft100mm);
            lastExeData2.TargetPoint.Add(lastTargetLeftUp);


            var createProcess = (RDP.ArmExecutionData exeData, string name) =>
            {
                RDP.Process proc = new RDP.Process
                {
                    ArmExecutePlan = new ProcArmExecutePlan
                    {
                        ArmExecutionData =
                        {
                            exeData
                        }
                    },
                    Tags = { name, "coord" }
                };
                return proc;
            };

            RDP.Process procApproach1 = createProcess(firstExeData1, "Approach1");
            RDP.Process procApproach2 = createProcess(firstExeData2, "Approach2");
            RDP.Process procLeave1 = createProcess(lastExeData1, "Leave1");
            RDP.Process procLeave2 = createProcess(lastExeData2, "Leave2");

            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = $"RP_BENDING_CURVE";

            // 写型材和零件信息
            //AddScriptParam(scriptProcess, part, measureResult);

            // https://applink.feishu.cn/client/message/link/open?token=Ami6T100CYABaRqVCDXNABw%3D
            AddSetVar(scriptProcess, 224, (float)firstTarget.Pose.Position.X, "逆直线开始位置");
            AddSetVar(scriptProcess, 225, (float)lastTarget.Pose.Position.X, "逆直线结束位置");

            //scriptProcess.AddProc(RDP.ProcDeclareArmOffset.Create(ArmOffsetRefType.User, 58));
            scriptProcess.AddProc(procApproach1);               // 划线起点过渡段
            scriptProcess.AddCustomCommand("CALL A_UV_OPEN");   // 调用打开UV灯程序
            scriptProcess.AddProc(procApproach2);               // 加速段
            scriptProcess.AddCustomCommand("CALL A_LINKING_START");
            scriptProcess.AddProc(process);
            scriptProcess.AddCustomCommand("CALL A_LINKING_STOP");
            scriptProcess.AddProc(procLeave1);                  // 划线引出段
            scriptProcess.AddCustomCommand("CALL A_UV_CLOSE");  // 调用关闭UV灯程序
            scriptProcess.AddProc(procLeave2);                  // 结束过渡段


            scriptProcess.SetParam("group_mask", "1,1,*,*,*");
            procList.Add(scriptProcess);

            DumpHelper.DumpMsg(scriptProcess, "BendingScript.json", false);

        }

        return procList;

    }


    Robim.Data.Common.Range GetMeasurementRange(Part part)
    {
        Robim.Data.Common.Range range = new Robim.Data.Common.Range()
        {
            Max = double.MinValue,  
            Min = double.MaxValue  
        };

        var techXToLaserPointExtAxis = (double x) =>
        {
            return Nest.Profile.RawLength - x;
        };
        if (part.BendingTableGroup != null)
        {
            foreach (var curve in part.BendingTableGroup.ContourCurves)
            {
                if (curve.PolyLineCurve is null)
                    continue;

                foreach (var point in curve.PolyLineCurve.Points)
                {
                    double extAxis = techXToLaserPointExtAxis(point.X);
                    if (extAxis < range.Min)
                        range.Min = extAxis;
                    if (extAxis > range.Max)
                        range.Max = extAxis;
                }
            }
        }
        return range;
    }


    /// <summary>
    /// 点激光测量
    /// </summary>
    /// <returns></returns>
    public async Task<ActivityResult> LaserMeasurement()
    {
        if (null == Nest)
        {
            this.LogError("没加载喷码Nest");
            return ActivityResult.Failed;
        }
        var nest = Nest;

        var part = CurPart;
        if (null == part)
        {
            this.LogError("没加载喷码零件");
            return ActivityResult.Failed;
        }


        var range = GetMeasurementRange(part);


        var printer = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
        var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");

        var aRet = await CallPostScript($"画线点激光测量", "RP_LASER_MEASUREMENT", "A_LINKING_COLLECT_MAIN",
        (Robim.Data.Process.Process scriptProcess) =>
        {
            //AddSetVar(scriptProcess, 63, Nest.Profile.ActualLength, "型材理论长度");
            AddSetVar(scriptProcess, 224, (float)range.Min, "逆直线开始位置");
            AddSetVar(scriptProcess, 225, (float)range.Max, "逆直线结束位置");

        });

        if (!aRet.IsCompleted)
        {
            this.LogError($"画线点激光测量失败，返回结果：{aRet}。");
        }

        return aRet;
    }


    #endregion ExecuteMethod

    }
