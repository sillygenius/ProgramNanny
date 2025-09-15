using NPOI.Util;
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

    #endregion  Properties


    #region Constructor
    /// <summary>
    /// NestWorkflow 构造函数
    /// </summary>
    public NestSprayWorkflow(NestWorkflow nw)
        : base(nw)
    {

    }
    #endregion  Constructor


    #region EventHandler


    #endregion EventHandler



    #region ExecuteMethod

    private float _workpieceXOffset = 0;
    private RDP.Pose _robotTcp = RDP.Pose.CreateWithEuler(320.699, 894.160, 878.800, -90.524, 0.5, 89.852, true);



    /// <summary>
    /// 从工件坐标到打印坐标
    /// </summary>
    /// <param name="pose"></param>
    /// <param name="selfModify"></param>
    /// <returns></returns>
    public RDP.TargetPoint WorkpieceToPrint(RDP.TargetPoint targetPoint)
    {
        // 工件坐标系B到世界坐标系A
        //B的X + 为A的Y -
        //B的Y + 为A的Z +
        //B的Z + 为A的X -
        var newTargetPoint = targetPoint.Clone();
        // ZYX = -90,0,90
        System.Numerics.Matrix4x4 matWorkpieceInWorld = new System.Numerics.Matrix4x4(
            0, -1, 0, 0,
            0, 0, 1, 0,
            -1, 0, 0, 0,
            0, -_workpieceXOffset, 0, 1
            );

        // matWorkpieceInWorld只是把X坐标轴方向弄对了，Z要旋转个腹板对水平面的夹角
        double webTiltAngle = 90 - Nest.Profile.FlangeTiltAngle;
        var rotMat = System.Numerics.Matrix4x4.CreateFromAxisAngle(new System.Numerics.Vector3(0, 0, 1), (float)(webTiltAngle * Math.PI / 180));
        matWorkpieceInWorld = rotMat * matWorkpieceInWorld;

        // 先把工件坐标转换到世界坐标
        newTargetPoint.Pose = targetPoint.Pose.Multiply(matWorkpieceInWorld);

        //newTargetPoint.Pose.Y = 

        log.Debug($"喷码工件坐标:{targetPoint.Pose.ToStr()} ->世界坐标:{newTargetPoint.Pose.ToStr()}, 外部轴:{newTargetPoint.ExternalAxis:F2}");

        return newTargetPoint;
    }


    /// <summary>
    /// 生成逆直线后处理
    /// </summary>
    /// <param name="part"></param>
    /// <returns></returns>
    public override List<RDP.Process> GenBendingScript(Part part, float measureResult)
    {

        var printRobot = DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
        //this.LogDebug($"开始读取R[101]");
        //float measureResult = printRobot.RpRobotInterface.ReadVarFloat($"R[101]");
        //this.LogDebug($"读取R[101]型材端面测量差={measureResult:F2}");

        const int meausePointCount = 3;
        float[] axisValues = new float[meausePointCount];
        RDP.Pose[] poses = new RDP.Pose[meausePointCount];
        RDP.Pose[] laserPlane = new RDP.Pose[meausePointCount / 3];

        for (int i = 0; i < meausePointCount; i ++)
        {
            axisValues[i] = printRobot.RpRobotInterface.ReadVarFloat($"R[{250 + i}]");
            poses[i] = printRobot.RpRobotInterface.ReadVarPose($"PR[{230 + i}]");
            log.Debug($"读取喷码点激光测量数据[{i}]:{poses[i].ToStr}, exAxis={axisValues[i]:F2}");

            if (i > 0 && i % 3 == 0)
            {
                int planeIndex = i / 3;

                //laserPlane[planeIndex] = 
            }
        }


        // 生成逆直线后处理的需求聊天记录
        // https://applink.feishu.cn/client/message/link/open?token=AmbhLq28iAACZ%2F42FisFgAM%3D



        //part.BendingTableGroup.BendingTable

        List<RDP.Process> procList = new List<RDP.Process>();

        foreach (var curve in part.BendingTableGroup.ContourCurves)
        {
            if (curve.PolyLineCurve is null)
                continue;

            var process = curve.PolyLineCurve.ToProcess();

            process.ForEach((Robim.Data.Process.ProcArmExecutePlan armExecutePlan) =>
            {
                foreach (var armExecutionData in armExecutePlan.ArmExecutionData)
                {
                    for (int i = 0; i < armExecutionData.TargetPoint.Count; i++)
                    {
                        var point = armExecutionData.TargetPoint[i];
                        //point.Pose.Orientation = 
                        point.Pose = WorkpieceToPrint(point.Pose);
                        //point.Pose.ToMatrix4x4 = measureResult
                        //point.Pose.Position.Y /= 2; // 先把尺寸减半为了测试

                        // 定制生成的后处理
                        //point.ArmOffset = ArmOffset.Create(ArmOffsetRefType.Tool, ArmOffsetScopeType.SinglePoint, 58);
                    }
                    var t = armExecutionData.TargetPoint.Clone().Reverse();
                    armExecutionData.TargetPoint.Clear();
                    armExecutionData.TargetPoint.AddRange(t);

                }
                return true;
            });

            foreach (var bendingTable in part.BendingTableGroup.BendingTable)
            {
                Robim.Data.Process.ArmExecutionData armExecutionData = new Robim.Data.Process.ArmExecutionData();
                armExecutionData.Type = RDP.ArmExecutionData.Types.Type.Line;

                for (int i = 0; i < bendingTable.Points.Count; i++)
                {
                    var point = bendingTable.Points[i];
                    var targPoint = new RDP.TargetPoint
                    {
                        Pose = Pose.Create(point.U, point.V, 0)
                    };
                    armExecutionData.TargetPoint.Add(targPoint);
                }
            }


            // 生成靠近的移动指令（第一个点靠近)
            var procApproach = process.Clone();
            (ProcArmExecutePlan approachExe, var approachSeq, var approachIndex) = procApproach.Find<ProcArmExecutePlan>();
            var firstPoint = approachExe?.ArmExecutionData[0].TargetPoint[0];
            approachExe?.ArmExecutionData[0].TargetPoint.Clear();
            approachExe?.ArmExecutionData[0].TargetPoint.Add(firstPoint);


            Robim.Data.Process.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = $"RP_BENDING_CURVE";

            // 写型材和零件信息
            AddScriptParam(scriptProcess, part, measureResult);


            scriptProcess.AddProc(RDP.ProcDeclareArmOffset.Create(ArmOffsetRefType.User, 58));
            scriptProcess.AddProc(procApproach);
            scriptProcess.AddCustomCommand("CALL A_INKJET_START");
            scriptProcess.AddProc(process);
            scriptProcess.AddCustomCommand("CALL A_INKJET_STOP");

            procList.Add(scriptProcess);
        }

        return procList;

    }

    #endregion ExecuteMethod

    }
