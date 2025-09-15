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

    /// <summary>
    /// 从工件坐标到打印坐标
    /// </summary>
    /// <param name="pose"></param>
    /// <param name="selfModify"></param>
    /// <returns></returns>
    public override RDP.Pose WorkpieceToPrint(RDP.Pose pose, bool selfModify = false)
    {
        RDP.Pose newPose = selfModify ? pose : pose.Clone();

        float xOffset = 0;


        //RDP.Pose wpInWorld = RDP.Pose.CreateWithEuler()
        // ZYX = -90,0,90
        System.Numerics.Matrix4x4 matWorkpieceInWorld = new System.Numerics.Matrix4x4(
            0, -1, 0, 0,
            0, 0, 1, 0,
            -1, 0, 0, 0,
            0, -xOffset, 0, 1
            );




        log.Debug($"x={newPose.Position.X:F2} -> {Nest.Profile.UsedLength - newPose.Position.X:F2}");

        newPose.Position.X = Nest.Profile.UsedLength - newPose.Position.X;
        newPose.Position.Y = -newPose.Position.Y - Nest.Profile.ParamB / 2;
        return newPose;
    }


    /// <summary>
    /// 生成逆直线后处理
    /// </summary>
    /// <param name="part"></param>
    /// <returns></returns>
    public override List<RDP.Process> GenBendingScript(Part part, float measureResult)
    {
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
                        WorkpieceToPrint(point.Pose, true);
                        //point.Pose.ToMatrix4x4 = measureResult
                        point.Pose.Position.Y /= 2; // 先把尺寸减半为了测试

                        // 定制生成的后处理
                        point.ArmOffset = ArmOffset.Create(ArmOffsetRefType.Tool, ArmOffsetScopeType.SinglePoint, 58);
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
