using Google.Protobuf.Collections;
using MathNet.Numerics;
using Robim.Data;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device.Robot;
using Robim.Robot;
using RP.Log;
using System;
using System.Drawing;
using System.Security.Cryptography;
using System.Text;
using static Robim.Robot.RobotSystem;
using RDP = Robim.Data.Process;
using RDPC = Robim.Data.Process.Cutting;

namespace Robim.Execution.Planner;


/// <summary>
/// 规划逻辑委托
/// </summary>
public delegate Task<Project?> PlanLogicDelegate(PlanRequest planRequest);



/// <summary>
/// 规划的输入参数
/// </summary>
public class PlanRequest
{

    public required Project Project { get; set; }

    //public RobotSystem.PlanParam? PlanParam { get; set; }

    public JointState? StartJointState { get; set; }

    //public RDP.Tool? toolData { get; set; } = null;

    //public Robim.Robot.RobotSystem.PlanParam? planParam { get; set; } = null;

    //public bool wholeMacro { get; set; } = false;

}


/// <summary>
/// Nest规划
/// </summary>
public class NestPlanner
{
    public static Robim.Data.DumpHelper DumpHelper => _dumpHelper;
    static Robim.Data.DumpHelper _dumpHelper = new Data.DumpHelper(@"Dump\NestPlanner");

    private static readonly RP.Log.ILogger log = LogManager.GetLogger(typeof(FileComputationCache));

    //零件重定位后的偏移
    private static readonly float MacroOffset = 4000;

    /// <summary>
    /// 影响规划结果的因素集合。
    /// </summary>
    public record class PlanFactors
    {
        public RDP.JointState StartJoint;
        public RDP.Tool ToolData;
        public PlanParam PlanParam;
    }

    /// <summary>
    /// 影响宏规划结果的因素集合。
    /// </summary>
    public record class MacroPlanFactors : PlanFactors
    {
        //public RDPC.Profile. Profile;
        //public RDPC.Macro Macro;
        //型材相关参数
        public double ProfileParamA { get; init; }
        public double ProfileParamB { get; init; }
        public double ProfileParamC { get; init; }
        public double ProfileParamD { get; init; }
        public double ProfileParamE { get; init; }

        //宏相关参数
        public float MacroParamA { get; init; }
        public float MacroParamB { get; init; }
        public float MacroParamC { get; init; }
        public float MacroParamV1 { get; init; }
        public float MacroParamV2 { get; init; }
        public float MacroParamV3 { get; init; }
        public float MacroParamR1 { get; init; }
        public float MacroParamR2 { get; init; }
        public float MacroExcess { get; init; }
        public float MacroAlpha { get; init; }

        // 原始高精度坐标,20250923
        public List<WaypointPose> WaypointPoses { get; init; } = new();

        public record WaypointPose
        {
            public double X { get; init; }
            public double Y { get; init; }
            public double Z { get; init; }
            public double QX { get; init; }
            public double QY { get; init; }
            public double QZ { get; init; }
            public double QW { get; init; }

            public static WaypointPose FromProto(RDP.Pose pose) => new()
            {
                X = pose.Position.X,
                Y = pose.Position.Y,
                Z = pose.Position.Z,
                QX = pose.Orientation.X,
                QY = pose.Orientation.Y,
                QZ = pose.Orientation.Z,
                QW = pose.Orientation.W
            };
        }

        // 容差比较方法
        private const double PositionTolerance = 1e-5;
        private const double RotationTolerance = 0.001;

        //考虑工件影响
        public Robim.Data.Process.Workpiece? Workpiece { get; set; }

        public virtual bool Equals(MacroPlanFactors other)
        {
            if (other == null) return false;

            // 比较基本参数
            if (Math.Abs(ProfileParamA - other.ProfileParamA) > 1e-6 ||
                Math.Abs(ProfileParamB - other.ProfileParamB) > 1e-6 ||
                Math.Abs(ProfileParamC - other.ProfileParamC) > 1e-6 ||
                Math.Abs(ProfileParamD - other.ProfileParamD) > 1e-6 ||
                Math.Abs(ProfileParamE - other.ProfileParamE) > 1e-6 ||
                Math.Abs(MacroParamA - other.MacroParamA) > 1e-6 ||
                Math.Abs(MacroParamB - other.MacroParamB) > 1e-6 ||
                Math.Abs(MacroParamC - other.MacroParamC) > 1e-6 ||
                Math.Abs(MacroParamV1 - other.MacroParamV1) > 1e-6 ||
                Math.Abs(MacroParamV2 - other.MacroParamV2) > 1e-6 ||
                Math.Abs(MacroParamV3 - other.MacroParamV3) > 1e-6 ||
                Math.Abs(MacroParamR1 - other.MacroParamR1) > 1e-6 ||
                Math.Abs(MacroParamR2 - other.MacroParamR2) > 1e-6 ||
                Math.Abs(MacroExcess - other.MacroExcess) > 1e-6 ||
                Math.Abs(MacroAlpha - other.MacroAlpha) > 1e-6)
            {
                return false;
            }

            // 比较位姿数量
            if (WaypointPoses.Count != other.WaypointPoses.Count)
                return false;

            // 逐个比较位姿（使用容差）
            for (int i = 0; i < WaypointPoses.Count; i++)
            {
                var p1 = WaypointPoses[i];
                var p2 = other.WaypointPoses[i];

                // 比较位置
                if (Math.Abs(p1.X - p2.X) > PositionTolerance ||
                    Math.Abs(p1.Y - p2.Y) > PositionTolerance ||
                    Math.Abs(p1.Z - p2.Z) > PositionTolerance)
                {
                    return false;
                }

                // 比较旋转（使用四元数点积）
                double dot = p1.QX * p2.QX + p1.QY * p2.QY + p1.QZ * p2.QZ + p1.QW * p2.QW;
                double angle = 2 * Math.Acos(Math.Min(Math.Abs(dot), 1.0));
                if (angle > RotationTolerance)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// 提取宏的工艺坐标
    /// </summary>
    /// <param name="macro"></param>
    /// <returns></returns>
    public static List<MacroPlanFactors.WaypointPose> ExtractAllWaypointPoses(RDPC.Macro macro)
    {
        var poses = new List<MacroPlanFactors.WaypointPose>();

        foreach (var cutProcess in macro.Process.ProcessSequence.ProcessList)
        {
            foreach (var subProcess in cutProcess.ProcessSequence?.ProcessList ?? [])
            {
                if (subProcess.ProcessCase == RDP.Process.ProcessOneofCase.ArmMoveLine)
                {
                    poses.AddRange(subProcess.ArmMoveLine.WaypointList
                        .Select(w => MacroPlanFactors.WaypointPose.FromProto(w.Pose)));
                }
            }
        }

        return poses;
    }

    /// <summary>
    /// 保留工艺坐标中的位姿数据的小数位
    /// </summary>
    /// <param name="poses"></param>
    /// <returns></returns>
    private List<MacroPlanFactors.WaypointPose> SimplifyPoses(List<MacroPlanFactors.WaypointPose> poses)
    {
        return poses.Select(p => new MacroPlanFactors.WaypointPose
        {
            X = Math.Round(p.X, 3),  // 保留3位小数
            Y = Math.Round(p.Y, 3),
            Z = Math.Round(p.Z, 3),
            QX = Math.Round(p.QX, 4), // 四元数保留4位
            QY = Math.Round(p.QY, 4),
            QZ = Math.Round(p.QZ, 4),
            QW = Math.Round(p.QW, 4)
        }).ToList();
    }

    /// <summary>
    /// 宏的规划结果。
    /// </summary>
    public record class MacroPlanResult
    {
        public RDP.Process? Process;
        public MacroPlanFactors PlanFactors;
    }


    IComputationCache _computationCache;
    //IRobotPlanner _robotPlanner;

    /// <summary>
    /// 构造函数。
    /// </summary>
    /// <param name="robotPlanner"></param>
    /// <param name="computationCache"></param>
    public NestPlanner(IComputationCache computationCache = null)
    {
        //_robotPlanner = robotPlanner;
        //_computationCache = computationCache ?? new MemoryComputationCache();
        //_computationCache = computationCache ?? new SqliteComputationCache();
        _computationCache = computationCache ?? new FileComputationCache();

    }

    /// <summary>
    /// 对给定的Nest进行规划
    /// </summary>
    /// <param name="nest">包含工艺数据的Nest（每个Macro里有Process)</param>
    /// <returns>返回规划后的Nest（每个Macro里有PlannedProcess)</returns>
    public async Task<RDPC.Nest> PlanAsync(RDPC.Nest nest, bool isForceCompute, PlanLogicDelegate planLogic)
    {
        try
        {
            if (nest == null)
            {
                log.Error("传入的 nest 参数为 null");
                throw new ArgumentNullException(nameof(nest));
            }

            if (nest.Parts == null || nest.Parts.Count == 0)
            {
                log.Warn("nest 中没有零件数据");
                return nest;
            }

            for (int partIndex = 0; partIndex < nest.Parts.Count; partIndex++)
            {
                RDPC.Part part = nest.GetPart(partIndex);

                for (int macroIndex = 0; macroIndex < part.MacroCount; macroIndex++)
                {
                    await PlanMacroAsync(nest, partIndex, macroIndex, planLogic, isForceCompute);
                }
            }
            //return await Task.FromResult<RDPC.Nest>(null);

            //// 整合所有规划结果到最终的nest
            //return CombineAllPlanResults(nest);

            return nest;
        }
        catch (Exception ex)
        {
            //Console.WriteLine($"Nest 规划失败，回退到备用方案: {ex.Message}");
            log.Error("套料规划过程中发生异常");
            return null; // 返回 null，让外层调用 `GenerateArmPlanDataAsync` 回退到备用方案
        }
    }

    /// <summary>
    /// 添加脱手宏标记
    /// </summary>
    /// <param name="process">工艺数据</param>
    private void TagReleaseHandMacros(Robim.Data.Process.Process process)
    {
        // 定义脱手阈值(mm)
        const int RELEASE_HAND_THRESHOLD = 1000;

        // 检查宏的X轴工作范围
        double xLower = double.MaxValue;
        double xUpper = double.MinValue;

        foreach (var cutProcess in process.ProcessSequence.ProcessList)
        {
            cutProcess.Tags.Add("release_hand");
            foreach (var action in cutProcess.ProcessSequence.ProcessList)
            {
                if (action.ProcessCase == Robim.Data.Process.Process.ProcessOneofCase.ArmMoveLine)
                {
                    foreach (var waypoint in action.ArmMoveLine.WaypointList)
                    {
                        double x = waypoint.Pose.Position.X;
                        xLower = Math.Min(xLower, x);
                        xUpper = Math.Max(xUpper, x);
                    }
                }
            }
        }

        // 如果X轴下限超过阈值，标记为脱手宏
        if (xLower <= RELEASE_HAND_THRESHOLD)
        {
            process.Tags.Add("release_hand");
            foreach (var cutProcess in process.ProcessSequence.ProcessList)
            {
                cutProcess.Tags.Add("release_hand");
            }
        }


    }


    /// <summary>
    /// 生成一个唯一的计划标记。
    /// </summary>
    /// <param name="keyObj"></param>
    /// <returns></returns>
    private string GeneratePlanTag(MacroPlanFactors factors, RDPC.Macro macro)
    {
        try
        {
            //20250923
            var tagFactors = new MacroPlanFactors
            {
                StartJoint = factors.StartJoint,
                PlanParam = factors.PlanParam,
                ProfileParamA = factors.ProfileParamA,
                ProfileParamB = factors.ProfileParamB,
                ProfileParamC = factors.ProfileParamC,
                ProfileParamD = factors.ProfileParamD,
                ProfileParamE = factors.ProfileParamE,
                MacroParamA = factors.MacroParamA,
                MacroParamB = factors.MacroParamB,
                MacroParamC = factors.MacroParamC,
                MacroParamV1 = factors.MacroParamV1,
                MacroParamV2 = factors.MacroParamV2,
                MacroParamV3 = factors.MacroParamV3,
                MacroParamR1 = factors.MacroParamR1,
                MacroParamR2 = factors.MacroParamR2,
                MacroExcess = factors.MacroExcess,
                MacroAlpha = factors.MacroAlpha,

                // 对坐标进行截取处理
                WaypointPoses = SimplifyPoses(factors.WaypointPoses),

                //工件
                Workpiece = factors.Workpiece,
            };

            var json = System.Text.Json.JsonSerializer.Serialize(tagFactors);
            using var sha = SHA256.Create();
            var hash = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(json)));
            return $"Macro_{macro.SerialNumber}_{macro.Position}_{hash}";
        }
        catch (Exception e) when (e.Message.Contains("positive and negative infinity", StringComparison.OrdinalIgnoreCase))
        {
            log.Error("错误：keyObj 包含 NaN、Infinity等特殊浮点值，无法序列化！");
            return "Invalid_Macro_Tag";
        }
    }

    /// <summary>
    /// 把工艺数据每个宏x方向重定位，并通过out参数返回所有被修改的X值及其位置
    /// </summary>
    /// <param name="macro">输入的宏</param>
    /// <param name="modifications">输出参数，存储所有被修改的X值和位置</param>
    /// <returns>修改后的宏</returns>
    RDPC.Macro NormalizeProcessToOriginX(RDPC.Nest nest, int partIndex, int macroIndex, RDPC.Macro macro, out List<(double OriginalX, string Path, string OriginalName)> modifications, out float totalDistance)
    {

        modifications = new List<(double OriginalX, string Path, string OriginalName)>();
        totalDistance = 0;
        //// 获取零件总数
        //int totalPartsCount = nest.Parts.Count;
        //零件长度
        float partLength = nest.GetPart(partIndex).Length;
        ////套料的使用长度
        //double usedLength = nest.Profile.UsedLength;
        ////所有零件的长度
        //float sumLengthParts = nest.Parts.Sum(part => part.Length);
        ////板材边距
        //double edgeDistance = nest.NestParam.EdgeDistance;
        ////零件间距
        //double partClearance = nest.NestParam.PartClearance;

        //double test1 = nest.NestParam.PartClearance;
        ////零件总间距
        //partClearance *= (nest.Parts.Count - 1);
        //TODO:坡口零件间距???,怎么放在公式中
        //double bevelPartClearance = nest.NestParam.BevelPartClearance;
        ////型材的实际长度
        float rawLength = nest.Profile.RawLength;
        ////微小间隔
        //double distance = 0;
        //if (totalPartsCount > 1)
        //{
        //    distance = (usedLength - sumLengthParts - edgeDistance - partClearance* (totalPartsCount - 1)) / (totalPartsCount - 1);
        //    if (distance < 0)
        //    {
        //        _logger.LogWarning("计算出的零件间距补偿值为负数: {Distance}，可能因参数设置不当", distance);
        //    }
        //}
        //if (totalPartsCount == 1)
        //{
        //    distance = 0;
        //}


        if (macro?.Process?.ProcessSequence?.ProcessList == null)
            return macro;

        //获取零件相对于套料的位置，以及宏相对于零件的位置
        var distanceInProfile = nest.GetPart(partIndex).DistanceInProfile;
        var originDistance = macro.OriginDistance;
     
        //从机械臂往零件方向看时，宏相对于零件的位置
        //var relativeDistance = partLength - originDistance;

        //0409,传入的宏的originalDistance不再是之前的0或者是型材长度，所以要修改
        float relativeDistance = 0;
        if (macro.Position == Macro.Types.Position.Left)
        {
            relativeDistance = partLength;
        }
        else if(macro.Position == Macro.Types.Position.Right)
        {
            relativeDistance = 0;
        }
        else if(macro.Position == Macro.Types.Position.Mid)
        {
            relativeDistance = partLength - originDistance;
        }

        //// 计算当前零件之前的所有零件长度之和
        //float sumPreviousPartsLength = nest.Parts.Take(partIndex).Sum(part => part.Length);
        //// 计算当前零件之前的所有零件间距之和（不包括工艺补偿的间距）
        //double sumPreviousPartClearances = partIndex * partClearance;

        //// 计算当前零件之前的所有零件间距之和（包括工艺补偿的间距）
        //double sumPreviousClearances = partIndex * (partClearance+ distance);


        //totalDistance = (float)(relativeDistance + distanceInProfile + partIndex * distance - rawLength);
        //20250924重定位新修正
        //totalDistance = (float)(relativeDistance + edgeDistance + sumPreviousPartsLength + sumPreviousPartClearances - rawLength);

        //totalDistance = (float)(relativeDistance + edgeDistance + sumPreviousPartsLength + sumPreviousClearances- rawLength);

        //20251010，工艺回填字段后，重新确定坐标偏移距离
        //totalDistance = (float)(-originDistance-distanceInProfile);

        //20251016,工艺回填字段后，重新确定坐标偏移距离
        //totalDistance = (float)(rawLength - relativeDistance - distanceInProfile);

        //totalDistance = (float)(relativeDistance + distanceInProfile - rawLength);

        //test20251205
        //totalDistance = (float)(relativeDistance + distanceInProfile - rawLength + 500);

        //totalDistance = (float)(relativeDistance + distanceInProfile - rawLength+5000);

        //20251217,按原有的重定位计算公式，宏在重定位后，坐标可能超出小车允许的推料范围，规划失败，所以修改宏的工艺坐标重定位方式，添加一个偏移4000
        totalDistance = (float)(relativeDistance + distanceInProfile - rawLength + MacroOffset);

        // 深拷贝原始对象
        var normalizedMacro = macro.Clone();

        // 遍历所有ProcessList中的cutProcess
        for (int i = 0; i < normalizedMacro.Process.ProcessSequence.ProcessList.Count; i++)
        {
            var cutProcess = normalizedMacro.Process.ProcessSequence.ProcessList[i];
            if (cutProcess?.ProcessSequence?.ProcessList == null)
                continue;

            // 遍历每个cutProcess下的ArmMoveLine
            for (int j = 0; j < cutProcess.ProcessSequence.ProcessList.Count; j++)
            {
                var subProcess = cutProcess.ProcessSequence.ProcessList[j];

                if (subProcess.ProcessCase == RDP.Process.ProcessOneofCase.ArmMoveLine)
                {
                    var armMoveLine = subProcess.ArmMoveLine;
                    string moveLineName = armMoveLine.Name ?? $"ArmMoveLine_{i}_{j}";

                    if (armMoveLine?.WaypointList != null)
                    {
                        // 处理所有Waypoint
                        for (int k = 0; k < armMoveLine.WaypointList.Count; k++)
                        {
                            var waypoint = armMoveLine.WaypointList[k];
                            if (waypoint?.Pose?.Position != null)
                            {
                                //20250915 重定位修正
                                //var test = waypoint.Pose.Position.X + totalDistance + partIndex * distance;

                                // 重定位x
                                //waypoint.Pose.Position.X -= totalDistance;
                                var test = waypoint.Pose.Position.X;
                                //waypoint.Pose.Position.X += totalDistance;

                                //20251016,重定位修正
                                //waypoint.Pose.Position.X = waypoint.Pose.Position.X - totalDistance;
                                waypoint.Pose.Position.X += totalDistance;

                                // 记录修改值和位置路径
                                modifications.Add((
                                    waypoint.Pose.Position.X,
                                    $"ProcessSequence.ProcessList[{i}].ProcessSequence.ProcessList[{j}].ArmMoveLine.WaypointList[{k}].Pose.Position.X", moveLineName
                                ));

                            }
                        }
                    }
                }
            }
        }

        return normalizedMacro;
    }

    /// <summary>
    /// 从工艺数据中删除第一个P2P点（保留切割路径间的P2P）
    /// </summary>
    /// <param name="process">工艺数据</param>
    /// <returns>是否成功删除</returns>
    private bool RemoveFirstPtpPoint(ref RDP.Process process)
    {
        if (process?.ProcessCase != RDP.Process.ProcessOneofCase.ProcessSequence)
            return false;

        bool ptpRemoved = false;

        // 遍历所有ProcessList
        for (int i = 0; i < process.ProcessSequence.ProcessList.Count && !ptpRemoved; i++)
        {
            var cutProcess = process.ProcessSequence.ProcessList[i];
            if (cutProcess?.ProcessSequence?.ProcessList == null)
                continue;

            // 遍历每个cutProcess下的Process
            for (int j = 0; j < cutProcess.ProcessSequence.ProcessList.Count && !ptpRemoved; j++)
            {
                var subProcess = cutProcess.ProcessSequence.ProcessList[j];

                // 处理ArmExecutePlan类型的Process
                if (subProcess.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
                {
                    var armExecutePlan = subProcess.ArmExecutePlan;
                    if (armExecutePlan?.ArmExecutionData != null && armExecutePlan.ArmPlanData != null)
                    {
                        // 查找第一个P2P并删除
                        for (int k = 0; k < armExecutePlan.ArmExecutionData.Count && !ptpRemoved; k++)
                        {
                            if (armExecutePlan.ArmExecutionData[k].Type == ArmExecutionData.Types.Type.Ptp)
                            {
                                armExecutePlan.ArmExecutionData.RemoveAt(k);
                                armExecutePlan.ArmPlanData.RemoveAt(k);
                                ptpRemoved = true;
                            }
                        }
                    }
                }
            }
        }

        return ptpRemoved;
    }


    /// <summary>
    /// 把规划结果x方向定位回宏在Nest中的位置。（外部轴修改）
    /// </summary>
    /// <param name="macro"></param>
    /// <returns></returns>
    RDP.Process RestorePlannedProcessOriginalX(RDP.Process process, List<(double OriginalX, string Path, string MoveLineName)> modifications, double totalDistance, out int replacementCount)
    {

        // 初始化计数器
        replacementCount = 0;

        // 创建深拷贝
        if(process == null)
        {
            log.Error("坐标恢复过程中传入的process为空");
            throw new InvalidOperationException("坐标恢复过程中传入的process为空");
        }
        
        var restoredProcess = process.Clone();

        var modDict = modifications.ToDictionary(
            m => m.Path,
            m => (m.OriginalX, m.MoveLineName),
            StringComparer.OrdinalIgnoreCase);

        // 遍历Process中的ProcessList
        for (int i = 0; i < restoredProcess.ProcessSequence.ProcessList.Count; i++)
        {
            var cutProcess = restoredProcess.ProcessSequence.ProcessList[i];
            if (cutProcess?.ProcessSequence?.ProcessList == null)
                continue;
            if (cutProcess.ProcessSequence.Name != "RP_GO_HOME" && cutProcess.ProcessSequence.FabName != "RP_GO_HOME")
            {
                for (int j = 0; j < cutProcess.ProcessSequence.ProcessList.Count; j++)
                {
                    var subProcess = cutProcess.ProcessSequence.ProcessList[j];

                    // 处理ArmExecutePlan类型的Process
                    if (subProcess.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
                    {
                        var armExecutePlan = subProcess.ArmExecutePlan;
                        if (armExecutePlan?.ArmExecutionData != null)
                        {
                            foreach (var execData in armExecutePlan.ArmExecutionData)
                            {
                                if ((execData.Type == ArmExecutionData.Types.Type.Line) && execData.TargetPoint.Count > 0)
                                {
                                    for (int k = 0; k < execData.TargetPoint.Count; k++)
                                    {
                                        string pathKey = $"ProcessSequence.ProcessList[{i}].ProcessSequence.ProcessList[{j}].ArmMoveLine.WaypointList[{k}].Pose.Position.X";

                                        if (modDict.TryGetValue(pathKey, out var mod))
                                        {
                                            //不用修改x，只修改外部轴，因为参考坐标系也变化了
                                            //var externalAxis = execData.TargetPoint[k].ExternalAxis[0] - totalDistance;
                                            //20250915

                                            //外高桥
                                            if (execData.TargetPoint[k].ExternalAxis.Count == 1)
                                            {
                                                var externalAxis = execData.TargetPoint[k].ExternalAxis[0] + totalDistance;
                                                execData.TargetPoint[k].ExternalAxis.Clear();
                                                execData.TargetPoint[k].ExternalAxis.Add(externalAxis);
                                                // 设置原始名称
                                                if (armExecutePlan.ArmPlanData != null &&
                                                    k < armExecutePlan.ArmPlanData.Count)
                                                {
                                                    armExecutePlan.ArmPlanData[k].FabName = mod.MoveLineName;
                                                }

                                                replacementCount++;
                                            }

                                            //中远H
                                            if (execData.TargetPoint[k].ExternalAxis.Count == 2)
                                            {
                                                var externalAxis = execData.TargetPoint[k].ExternalAxis[1] + totalDistance;
                                                execData.TargetPoint[k].ExternalAxis.RemoveAt(1);
                                                execData.TargetPoint[k].ExternalAxis.Add(externalAxis);
                                                // 设置原始名称
                                                if (armExecutePlan.ArmPlanData != null &&
                                                    k < armExecutePlan.ArmPlanData.Count)
                                                {
                                                    armExecutePlan.ArmPlanData[k].FabName = mod.MoveLineName;
                                                }

                                                replacementCount++;
                                            }


                                        }
                                    }
                                }

                                //修改多刀时，过渡段p2p的外部轴
                                else if ((execData.Type == ArmExecutionData.Types.Type.Ptp) && execData.TargetPoint.Count > 0)
                                {
                                    for (int k = 0; k < execData.TargetPoint.Count; k++)
                                    {
                                        //外高桥
                                        if (execData.TargetPoint[k].ExternalAxis.Count == 1)
                                        {
                                            var externalAxis = execData.TargetPoint[k].ExternalAxis[0] + totalDistance;
                                            execData.TargetPoint[k].ExternalAxis.Clear();
                                            execData.TargetPoint[k].ExternalAxis.Add(externalAxis);


                                            replacementCount++;
                                        }

                                        //中远H
                                        if (execData.TargetPoint[k].ExternalAxis.Count == 2)
                                        {
                                            var externalAxis = execData.TargetPoint[k].ExternalAxis[1] + totalDistance;
                                            execData.TargetPoint[k].ExternalAxis.RemoveAt(1);
                                            execData.TargetPoint[k].ExternalAxis.Add(externalAxis);


                                            replacementCount++;
                                        }
                                    }
                                }

                            }
                        }
                        //修改仿真数据的外部轴
                        if (armExecutePlan?.ArmPlanData != null)
                        {
                            foreach (var armPlanData in armExecutePlan.ArmPlanData)
                            {
                                foreach (var point in armPlanData.PlanData.JointTrajectory.Points)
                                {
                                    if (point?.Positions != null && point.Positions.Count > 0)
                                    {
                                        int lastIndex = point.Positions.Count - 1;
                                        //point.Positions[lastIndex] -= totalDistance / 1000;
                                        //20250915
                                        point.Positions[lastIndex] += totalDistance / 1000;
                                    }

                                }
                            }
                        }
                    }
                }
            }
            // 中远H的每个宏最后一刀，修改仿真的小车推料
            if (cutProcess.ProcessSequence.Name == "RP_GO_HOME" && cutProcess.ProcessSequence.FabName == "RP_GO_HOME")
            {
                foreach (var subProcess in cutProcess.ProcessSequence.ProcessList)
                {
                    if (subProcess.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
                    {
                        var armExecutePlan = subProcess.ArmExecutePlan;
                        //修改仿真数据的外部轴
                        if (armExecutePlan?.ArmPlanData != null)
                        {
                            foreach (var armPlanData in armExecutePlan.ArmPlanData)
                            {
                                foreach (var point in armPlanData.PlanData.JointTrajectory.Points)
                                {
                                    if (point?.Positions != null && point.Positions.Count > 0)
                                    {
                                        int lastIndex = point.Positions.Count - 1;
                                        //point.Positions[lastIndex] -= totalDistance / 1000;
                                        //20250915
                                        point.Positions[lastIndex] += totalDistance / 1000;
                                    }
                                }
                            }
                        }
                        //修改规划数据的外部轴
                        if (armExecutePlan?.ArmExecutionData != null)
                        {
                            foreach (var execData in armExecutePlan.ArmExecutionData)
                            {
                                if ((execData.Type == ArmExecutionData.Types.Type.Ptp) && execData.TargetPoint.Count > 0)
                                {
                                    for (int k = 0; k < execData.TargetPoint.Count; k++)
                                    {
                                        //中远H
                                        if (execData.TargetPoint[k].ExternalAxis.Count == 2)
                                        {
                                            var externalAxis = execData.TargetPoint[k].ExternalAxis[1] + totalDistance;
                                            execData.TargetPoint[k].ExternalAxis.RemoveAt(1);
                                            execData.TargetPoint[k].ExternalAxis.Add(externalAxis);

                                        }
                                    }
                                }

                            }
                        }
                    }
                }
            }
        }

        return restoredProcess;
    }

    /// <summary>
    /// 复合标签对象
    /// </summary>
    public class MacroCacheTag
    {
        //哈希标签
        public string Tag { get; }
        // 原始精坐标
        public List<MacroPlanFactors.WaypointPose> Waypoints { get; }
        //原始宏
        public RDPC.Macro OriginalMacro { get; }
        //影响因素
        public MacroPlanFactors Factors { get; }

        public MacroCacheTag(string tag, List<MacroPlanFactors.WaypointPose> waypoints, Macro originalMacro, MacroPlanFactors factors)
        {
            Tag = tag;
            Waypoints = waypoints;
            OriginalMacro = originalMacro;
            Factors = factors;
        }
    }



    /// <summary>
    /// 规划每个宏
    /// </summary>
    /// <param name="nest"></param>
    /// <param name="partIndex"></param>
    /// <param name="macroIndex"></param>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException"></exception>
    /// <exception cref="Exception"></exception>
    public async Task PlanMacroAsync(RDPC.Nest nest, int partIndex, int macroIndex, PlanLogicDelegate planLogic, bool isForceCompute)
    {

        //获取当前宏
        RDPC.Macro macro = nest.GetPart(partIndex).GetMacro(macroIndex);

        if (macro?.Process == null)
        {
            log.Warn($"{nest.SerialNumber}_part{partIndex}_macro{macroIndex}_{macro.SerialNumber}_{macro.Position}宏缺少process数据");
            return;
        }

        var curPart = nest.GetPart(partIndex);
        //20250910保存原始宏
        DumpHelper.DumpMsg(macro.Process, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_originalMacro_0.json", true);


        RDP.Process markedProcess = macro.Process.Clone();


        // 判断是否是最后一个零件
        bool isLastPart = (partIndex == nest.Parts.Count - 1);

        // 判断是否是最后一个零件的第二个及之后的宏
        bool isSecondOrLaterMacroInLastPart = isLastPart && (macroIndex >= 1);

        //重定位宏的工艺坐标
        //List<(double OriginalX, string Path)> modifications;
        List<(double OriginalX, string Path, string OriginalName)> modifications;
        float totalDistance;
        RDPC.Macro adjustedMacro;

        try
        {
            adjustedMacro = NormalizeProcessToOriginX(nest, partIndex, macroIndex, macro, out modifications, out totalDistance);
            log.Info($"{nest.SerialNumber}_part{partIndex}_macro{macroIndex}_{macro.SerialNumber}_{macro.Position}宏的工艺坐标重定位完成,偏移距离：{totalDistance}");
        }
        catch (Exception ex)
        {
            log.Error($"{nest.SerialNumber}_part{partIndex}_macro{macroIndex}_{macro.SerialNumber}_{macro.Position}宏工艺坐标重定位过程中发生异常");
            throw new InvalidOperationException($"{nest.SerialNumber}_part{partIndex}_macro{macroIndex}_{macro.SerialNumber}_{macro.Position}宏工艺坐标重定位处理失败", ex);
        }

        //acro adjustedMacro = NormalizeProcessToOriginX(nest, partIndex, macroIndex, macro, out modifications, out totalDistance);


        //用重定位值后的工艺坐标，提取宏的工艺坐标，并保留小数点后3或4位
        var macroWaypoints = ExtractAllWaypointPoses(adjustedMacro);
        var simplifiedPoses = SimplifyPoses(macroWaypoints);

        //构造影响规划结果的因素
        var factors = new MacroPlanFactors
        {
            StartJoint = Robim.Device.Robot.RobotPlannerCfg.StartJointState,
            PlanParam = Robim.Device.Robot.RobotPlannerCfg.PlanParam,
            //ToolData = Robim.Device.Robot.RobotPlanner._curToolData,
            ProfileParamA = nest.Profile.ParamA,
            ProfileParamB = nest.Profile.ParamB,
            ProfileParamC = nest.Profile.ParamC,
            ProfileParamD = nest.Profile.ParamD,
            ProfileParamE = nest.Profile.ParamE,
            MacroParamA = macro.A,
            MacroParamB = macro.B,
            MacroParamC = macro.C,
            MacroParamV1 = macro.V1,
            MacroParamV2 = macro.V2,
            MacroParamV3 = macro.V3,
            MacroParamR1 = macro.R1,
            MacroParamR2 = macro.R2,
            MacroExcess = macro.Excess,
            MacroAlpha = macro.Alpha,

            //WaypointPoses = simplifiedPoses
            WaypointPoses = macroWaypoints,

            //工件影响
            Workpiece = nest.Workpiece

        };

        //DumpHelper.DumpMsg(factors, $"part{partIndex}_{macro.Position}_macro{macroIndex}_factors.json", true);

        //生成标签
        string tag = GeneratePlanTag(factors, macro);


        // 检查标签是否有效
        if (tag == "Invalid_Macro_Tag")
        {
            log.Error($"当前宏标签生成失败：{nest.SerialNumber}_part:{partIndex}_macro:{macroIndex}__{macro.SerialNumber}_{macro.Position}");
            //Console.WriteLine($"当前宏规划失败：{nest.SerialNumber}_part:{partIndex}_macro:{macroIndex}_{macro.Position}");
            throw new Exception("宏规划失败，回退到备用方案");
        }

        //20250923
        var tagObj = new MacroCacheTag(tag, macroWaypoints, adjustedMacro, factors);


        //保存重定位后的宏
        DumpHelper.DumpMsg(adjustedMacro.Process, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_adjustMacro_1.json", true);

        //重定位宏的project，包含过渡段
        var adjustedMacroProject = new RDP.Project
        {
            Workpiece = nest.Workpiece,
            Process = adjustedMacro.Process
        };


        //当前宏的project，包含过渡段
        var projectIn = new RDP.Project
        {
            Workpiece = nest.Workpiece,
            Process = markedProcess
        };

        //DumpHelper.DumpMsg(nest.Workpiece, $"nest{nest.No}_{nest.Id}_workpiece.json", true);


        if (_computationCache != null)
        {
            //var planResult = await _computationCache.GetOrComputeAsync<MacroPlanResult>(tagObj, async () =>
            //{
            //    // 这里可以调用 _robotPlanner.PlanAndGetResultAsync() 来执行实际的规划逻辑
            //    // 例如：
            //    var result = await _robotPlanner.PlanAndGetResultAsync(adjustedMacroProject);
            //    return new MacroPlanResult
            //    {
            //        Process = result?.Process,
            //        PlanFactors = factors
            //    };
            //});
            //if (planResult.Value.Process == null)
            //{
            //    log.Error($"{nest.SerialNumber}_part:{partIndex}_macro:{macroIndex}_{macro.SerialNumber}_{macro.Position}宏规划返回空结果");
            //    throw new InvalidOperationException($"当前宏规划失败:{nest.SerialNumber}_part:{partIndex}_macro:{macroIndex}_{macro.SerialNumber}_{macro.Position}");
            //}

            var planResult = await _computationCache.GetOrComputeAsync<MacroPlanResult>(tagObj, async () =>
            {
                var planRequest = new PlanRequest
                {
                    Project = adjustedMacroProject,
                    StartJointState = Robim.Device.Robot.RobotPlannerCfg.StartJointState,
                };

                //外高桥，外部轴位置给0
                if (planRequest.StartJointState.Position.Count == 7)
                {
                    planRequest.StartJointState.Position[6] = 0;
                }



                // 调用委托执行规划
                var result = await planLogic(planRequest);

                // 保留原有返回格式
                return new MacroPlanResult
                {
                    Process = result?.Process,
                    PlanFactors = factors
                };
            }, isForceCompute);


            //替换缓存结果的坐标X值和name
            int replacementsMade;
            RDP.Process adjustedMacroProcess;
            try
            {
                adjustedMacroProcess = RestorePlannedProcessOriginalX(planResult.Value.Process, modifications, totalDistance, out replacementsMade);
                //未反推外部轴之前的宏规划结果
                DumpHelper.DumpMsg(planResult.Value.Process, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_originalResultMacro_3.json", true);
                //反推外部轴之后的宏规划结果
                DumpHelper.DumpMsg(adjustedMacroProcess, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_resetMacroHasPTP_4.json", true);
                log.Info($"{nest.SerialNumber}_part:{partIndex}_macro:{macroIndex}_{macro.SerialNumber}_{macro.Position}坐标恢复完成");
            }
            catch (Exception ex)
            {
                log.Error("坐标恢复过程中发生未处理异常");
                throw new InvalidOperationException("坐标恢复过程失败", ex);
            }


            adjustedMacroProcess.ProcessSequence.Name = macro.Process.ProcessSequence.Name;
            adjustedMacroProcess.ProcessSequence.FabName = macro.Process.ProcessSequence.Name;

            foreach (var cutPorcess in adjustedMacroProcess.ProcessSequence.ProcessList)
            {
                cutPorcess.ProcessSequence.FabName = macro.Process.ProcessSequence.Name;
            }

            macro.PlannedProcess = adjustedMacroProcess;
            //替换了名称之后的宏规划结果
            DumpHelper.DumpMsg(macro.PlannedProcess, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_resetMacroHasP2P_adjustName_5.json", true);

            //删除重定位的宏规划结果的第一个P2P，并保存
            bool ptpRemoved = RemoveFirstPtpPoint(ref adjustedMacroProcess);
            if (ptpRemoved)
            {
                bool found = false;
                for (int i = 0; i < adjustedMacroProcess.ProcessSequence.ProcessList.Count && !found; i++)
                {
                    var cutProcess = adjustedMacroProcess.ProcessSequence.ProcessList[i];

                    for (int j = 0; j < cutProcess.ProcessSequence.ProcessList.Count && !found; j++)
                    {
                        var subProcess = cutProcess.ProcessSequence.ProcessList[j];
                        if (subProcess.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan)
                        {
                            var armExecutePlan = subProcess.ArmExecutePlan;
                            for (int k = 0; k < armExecutePlan.ArmExecutionData.Count && !found; k++)
                            {
                                if (armExecutePlan.ArmExecutionData[k].Type == ArmExecutionData.Types.Type.Ptp)
                                {
                                    if (k + 1 < armExecutePlan.ArmPlanData.Count)
                                    {
                                        armExecutePlan.ArmPlanData[k].FabName = armExecutePlan.ArmPlanData[k + 1].FabName + "_transition";
                                        found = true;
                                    }
                                }
                            }
                        }
                    }

                }
            }
            macro.PlannedProcess = adjustedMacroProcess;
            DumpHelper.DumpMsg(macro.PlannedProcess, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_resetMacroNoP2P_6.json", true);


            //从规划好的宏的仿真数据planData中，获取起始轴值点，终点，单位是弧度和米
            var curMacroFirstJointState = adjustedMacroProcess.GetSimulationFirstJointState();
            var curMacroLastJointState = adjustedMacroProcess.GetSimulationLastJointState();
            //起始轴值点和终点的单位转换，弧度转角度，米转毫米
            var convertedFirstPositions = new List<double>();
            var convertedLastPositions = new List<double>();
            for (int i = 0; i < curMacroFirstJointState.Position.Count; i++)
            {
                var jointName = curMacroFirstJointState.Name[i];
                var originalValue = curMacroFirstJointState.Position[i];

                if (jointName.Contains("mover_joint"))
                {
                    // 小车推料：米转毫米
                    convertedFirstPositions.Add(originalValue * 1000);
                }
                else if (jointName.Contains("slider_joint"))
                {
                    // 外部轴：米转毫米
                    convertedFirstPositions.Add(originalValue * 1000);
                }
                else
                {
                    // 旋转关节：弧度转角度
                    convertedFirstPositions.Add(originalValue * (180 / Math.PI));
                }
            }



            #region 创建当前宏的上一个过渡段的project
            // 上一个宏的最后一个点位
            RDP.Process previousMacroLastWaypointProcess = null;
            JointState previousMacroLastJointState = null;

            //构建当前宏的上一个过渡段
            if (macroIndex > 0)
            {
                var previousMacro = nest.GetPart(partIndex).GetMacro(macroIndex - 1);
                if (previousMacro.PlannedProcess != null)
                {
                    previousMacroLastJointState = previousMacro.PlannedProcess.GetSimulationLastJointState();

                }
            }
            else if (partIndex > 0)
            {
                //跨零件，获取上一个零件的最后一个宏
                int prevPartIndex = partIndex - 1;

                var prevPart = nest.GetPart(prevPartIndex);
                if (prevPart.MacroCount > 0)
                {
                    var prevMacro = prevPart.GetMacro(prevPart.MacroCount - 1);
                    if (prevMacro.PlannedProcess != null)
                    {
                        previousMacroLastJointState = prevMacro.PlannedProcess.GetSimulationLastJointState();
                    }
                }
            }

            if (previousMacroLastJointState != null)
            {
                //previousMacroLastJointState.RadiansToDegrees();
                //test
                //var test = previousMacroLastJointState.RadiansToDegrees();

                // 单位转换，弧度转角度，米转毫米
                for (int i = 0; i < previousMacroLastJointState.Position.Count; i++)
                {
                    var jointName = previousMacroLastJointState.Name[i];
                    if (jointName.Contains("mover_joint"))
                    {
                        // 小车推料，米转毫米
                        previousMacroLastJointState.Position[i] *= 1000;
                    }
                    else if (jointName.Contains("slider_joint"))
                    {
                        // 外部轴：米转毫米
                        previousMacroLastJointState.Position[i] *= 1000;
                    }
                    else
                    {
                        // 弧度转角度
                        previousMacroLastJointState.Position[i] *= (180 / Math.PI);
                    }
                }
            }




            // 创建当前宏的上一个过渡段的ArmP2P，目标点为当前宏的起始轴值点

            //ProcArmP2P previousProcArmP2P = new ProcArmP2P(curMacroFirstJointState, true);

            var previousProcArmP2P = new ProcArmP2P
            {
                Positions = { convertedFirstPositions },
            };

            previousMacroLastWaypointProcess = new RDP.Process
            {
                ProcessSequence = new ProcessSequence
                {
                    ProcessList =
                    {
                        new Robim.Data.Process.Process()
                        {
                            ArmP2P = previousProcArmP2P
                        }
                    }
                }

            };

            //创建当前宏的上一个过渡段的project
            var continuousProjectIn = new RDP.Project
            {
                Workpiece = nest.Workpiece,
                Process = previousMacroLastWaypointProcess
            };
            log.Info($"开始规划过渡段：{nest.SerialNumber}_part:{partIndex}_macro:{macroIndex}_{macro.SerialNumber}_{macro.Position}");
            DumpHelper.DumpMsg(previousMacroLastWaypointProcess, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_continuousPIn_7.json", true);

            #endregion

            #region 规划当前宏的上一个过渡段并保存，startJoint为上一个宏的终点
            //var continuousStartProjectResult = await _robotPlanner.PlanAndGetResultAsync(continuousProjectIn, previousMacroLastJointState);

            var continuousPlanRequest = new PlanRequest
            {
                Project = continuousProjectIn,
                StartJointState = previousMacroLastJointState ?? Robim.Device.Robot.RobotPlannerCfg.StartJointState
            };

            DumpHelper.DumpMsg(convertedFirstPositions, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_continuousPIn_TargetJoint_8.json", true);
            DumpHelper.DumpMsg(continuousPlanRequest.StartJointState, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_continuousPIn_startJoint_9.json", true);

            // 调用委托执行规划
            //var continuousStartProjectResult = await planLogic(continuousPlanRequest);


            //if (continuousStartProjectResult == null)
            //{
            //    log.Error($"{nest.SerialNumber}_part:{partIndex}_macro:{macroIndex}_{macro.SerialNumber}_{macro.Position}过渡段规划失败");
            //    throw new InvalidOperationException($"当前宏的过渡段规划失败:{nest.SerialNumber}_part:{partIndex}_macro:{macroIndex}_{macro.SerialNumber}_{macro.Position}");
            //}

            //var continuousStartProcessResult = continuousStartProjectResult.Process;
            //DumpHelper.DumpMsg(continuousStartProcessResult, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_continiousPOut_10.json", true);
            //if (continuousStartProcessResult != null)
            //{
            //    log.Info($"{nest.SerialNumber}_part:{partIndex}_macro:{macroIndex}_{macro.SerialNumber}_{macro.Position}的过渡段已规划完成");
            //}


            //0428,校验过渡段的仿真的起始点和终点，失败重试
            const int maxRetryCount = 2;
            int retryCount = 0;
            bool transitionValid = false;
            Project? continuousProjectResult = null;
            Process? continuousStartProcess = null;

            // 过渡段重试循环
            while (retryCount <= maxRetryCount && !transitionValid)
            {
                var continuousStartProject = await planLogic(continuousPlanRequest);

                if (continuousStartProject == null || continuousStartProject.Process == null)
                {
                    retryCount++;
                    log.Warn($"{nest.SerialNumber}_part:{partIndex}_macro:{macroIndex}_{macro.SerialNumber}_{macro.Position}的过渡段规划返回空，正在重试 {retryCount}/{maxRetryCount}");
                    continue;
                }

                var transitionProcess = continuousStartProject.Process;
                var actualTransitionStart = transitionProcess.GetSimulationFirstJointState();
                var actualTransitionEnd = transitionProcess.GetSimulationLastJointState();

                // 原本实际的轴值，单位统一
                //起始点
                var expectTransitionStart = continuousPlanRequest.StartJointState; 
                //终点
                var expectTransitionEnd = convertedFirstPositions;              

                bool isValid = true;

                if (actualTransitionStart != null && expectTransitionStart != null)
                {
                    for (int i = 0; i < actualTransitionStart.Position.Count; i++)
                    {
                        double actual = actualTransitionStart.Position[i];

                        // 角度/毫米 → 转回 弧度/米
                        double expect;
                        var jointName = actualTransitionStart.Name[i];
                        if (jointName.Contains("mover_joint") || jointName.Contains("slider_joint"))
                        {
                            expect = expectTransitionStart.Position[i] / 1000.0;
                        }
                        else
                        {
                            expect = expectTransitionStart.Position[i] * Math.PI / 180.0;
                        }

                        // 极小精度，等同于完全相等
                        if (Math.Abs(actual - expect) > 1e-9)
                        {
                            isValid = false;
                            log.Error($"过渡段起点轴[{i}]不匹配：实际({actual:F6}) vs 预期({expect:F6})");
                            break;
                        }
                    }
                }

                // 校验终点
                if (isValid && actualTransitionEnd != null && expectTransitionEnd != null)
                {
                    for (int i = 0; i < actualTransitionEnd.Position.Count; i++)
                    {
                        double actual = actualTransitionEnd.Position[i];

                        // 预期值转回 弧度/米
                        double expect;
                        var jointName = actualTransitionEnd.Name[i];
                        if (jointName.Contains("mover_joint") || jointName.Contains("slider_joint"))
                        {
                            expect = expectTransitionEnd[i] / 1000.0;
                        }
                        else
                        {
                            expect = expectTransitionEnd[i] * Math.PI / 180.0;
                        }

                        if (Math.Abs(actual - expect) > 1e-9)
                        {
                            isValid = false;
                            log.Error($"过渡段终点轴[{i}]不匹配：实际({actual:F6}) vs 预期({expect:F6})");
                            break;
                        }
                    }
                }

                if (isValid)
                {
                    transitionValid = true;
                    continuousStartProcess = continuousStartProject.Process;
                    log.Info($"过渡段校验成功：{nest.SerialNumber}_part{partIndex}_macro{macroIndex}");
                }
                else
                {
                    retryCount++;
                    log.Warn($"过渡段校验失败，重试 {retryCount}/{maxRetryCount}");
                }
            }

            if (!transitionValid)
            {
                string err = $"过渡段连续{maxRetryCount}次重试失败：{nest.SerialNumber}_part{partIndex}_macro{macroIndex}";
                log.Error(err);
                throw new InvalidOperationException(err);
            }

            DumpHelper.DumpMsg(continuousStartProcess, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_continiousPOut_10.json", true);
            if (continuousStartProcess != null)
            {
                log.Info($"{nest.SerialNumber}_part:{partIndex}_macro:{macroIndex}_{macro.SerialNumber}_{macro.Position}的过渡段已规划完成");
            }


            //找到过渡段的 ArmExecutePlan
            //var transitionExecutePlan = continuousStartProcessResult.ProcessSequence.ProcessList
            //.FirstOrDefault(p => p.ArmExecutePlan != null)?.ArmExecutePlan;

            ProcArmExecutePlan transitionExecutePlan = null;
            //外高桥
            if (continuousStartProcess != null && continuousStartProcess.ProcessSequence.ProcessList
                .FirstOrDefault(p => p.ProcessCase == RDP.Process.ProcessOneofCase.ArmExecutePlan) != null)
            {
                transitionExecutePlan = continuousStartProcess.ProcessSequence.ProcessList
                .FirstOrDefault(p => p.ArmExecutePlan != null)?.ArmExecutePlan;
            }

            //测试发现Robim.Robot的zhongyuanA分支，规划函数，如果传入的是arm_p2p，那么返回的processlist下是一个process_sequence,而不是外高桥merge_all_827的
            //ArmExecutePlan，并且该process_sequence的name是"RP_GO_HOME"
            if (continuousStartProcess != null && continuousStartProcess.ProcessSequence.ProcessList
                .FirstOrDefault(p => p.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence) != null)
            {
                var process = continuousStartProcess.ProcessSequence.ProcessList
                .FirstOrDefault(p => p.ProcessCase == RDP.Process.ProcessOneofCase.ProcessSequence);
                if (process.ProcessSequence.Name == "RP_GO_HOME")
                {
                    transitionExecutePlan = process.ProcessSequence.ProcessList.FirstOrDefault(p => p.ArmExecutePlan != null)?.ArmExecutePlan;
                }
            }

            // 找到当前宏的 ArmExecutePlan
            var macroExecutePlan = macro.PlannedProcess.ProcessSequence.ProcessList
                .SelectMany(p => p.ProcessSequence?.ProcessList ?? Enumerable.Empty<RDP.Process>())
                .FirstOrDefault(p => p.ArmExecutePlan != null)?.ArmExecutePlan;

            if (transitionExecutePlan != null && macroExecutePlan != null)
            {
                // 将过渡段的 ArmPlanData 插入到宏的 ArmPlanData 之前
                if (transitionExecutePlan.ArmPlanData != null && transitionExecutePlan.ArmPlanData.Count > 0)
                {
                    transitionExecutePlan.ArmPlanData[0].FabName = macroExecutePlan.ArmPlanData[0].FabName + "_transition";
                    var macroArmPlanData = macroExecutePlan.ArmPlanData;
                    // 反向遍历插入，保证顺序正确
                    for (int i = transitionExecutePlan.ArmPlanData.Count - 1; i >= 0; i--)
                    {
                        macroArmPlanData.Insert(0, transitionExecutePlan.ArmPlanData[i]);
                    }
                }

                // 将过渡段的 ArmExecutionData 插入到宏的 ArmExecutionData 之前
                if (transitionExecutePlan.ArmExecutionData != null && transitionExecutePlan.ArmExecutionData.Count > 0)
                {
                    var macroArmExecutionData = macroExecutePlan.ArmExecutionData;
                    // 反向遍历插入，保证顺序正确
                    for (int i = transitionExecutePlan.ArmExecutionData.Count - 1; i >= 0; i--)
                    {
                        macroArmExecutionData.Insert(0, transitionExecutePlan.ArmExecutionData[i]);
                    }
                }
            }

            DumpHelper.DumpMsg(macro.PlannedProcess, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_FinalMacroResult_11.json", true);

            #endregion

            #region 构建最后回home点的process，并规划
            RDP.Process specialProcessForLastMacro = null;

            // 判断是否是最后一个零件的最后一个宏
            bool isLastPartLastMacro = (partIndex == nest.Parts.Count - 1) &&
                                      (macroIndex == nest.GetPart(partIndex).MacroCount - 1);

            //如果是外高桥的最后一个零件，或者是中远H的每个宏，就添加回home段
            if (isLastPartLastMacro || adjustedMacroProcess.ProcessSequence.ProcessList.Any(x => x.ProcessSequence.Name == "RP_GO_HOME"))
            {
                //中远H在规划每个宏时，都会最后加一个回home点的P2P,并且这个P2P的目标点位的小车推料是当前宏的小车推料，并不是配置的0,所以对这里的gohome了，要删掉，并且构建时修改小车推料值
                if (adjustedMacroProcess.ProcessSequence.ProcessList.Any(x => x.ProcessSequence.Name == "RP_GO_HOME"))
                {
                    //return;

                    //删掉当前宏的最后回home段
                    var originalGoHomeProcess = adjustedMacroProcess.ProcessSequence.ProcessList.FirstOrDefault(x => x.ProcessSequence.Name == "RP_GO_HOME");
                    if (originalGoHomeProcess != null)
                    {
                        adjustedMacroProcess.ProcessSequence.ProcessList.Remove(originalGoHomeProcess);
                    }

                    ////获取当前宏的最后一刀的小车推料值
                    //var currentMacroLastCutpathMoverJoint = adjustedMacroProcess.GetSimulationLastJointState();
                    //if(currentMacroLastCutpathMoverJoint != null && currentMacroLastCutpathMoverJoint.Position.Count == 8)
                    //{
                    //    var currentMacroLastCutpathExternalAxis = currentMacroLastCutpathMoverJoint.Position[7];
                    //}

                    //构造回home的project
                    curMacroLastJointState = adjustedMacroProcess.GetSimulationLastJointState();

                    var convert = curMacroLastJointState.RadiansToDegrees();

                    if (curMacroLastJointState != null)
                    {
                        //curMacroLastJointState.RadiansToDegrees();
                        // 单位转换，弧度转角度，米转毫米
                        for (int i = 0; i < curMacroLastJointState.Position.Count; i++)
                        {
                            var jointName = curMacroLastJointState.Name[i];
                            if (jointName.Contains("mover_joint"))
                            {
                                // 小车推料，米转毫米
                                curMacroLastJointState.Position[i] *= 1000;
                            }
                            else if (jointName.Contains("slider_joint"))
                            {
                                // 外部周，米转毫米
                                curMacroLastJointState.Position[i] *= 1000;
                            }
                            else
                            {
                                // 弧度转角度
                                curMacroLastJointState.Position[i] *= (180 / Math.PI);
                            }
                        }
                    }

                    //目标点的小车推料值是当前宏的最后一刀的小车推料值，不需要单位转换了
                    var safePositionProcArmP2P = new ProcArmP2P
                    {
                        //Positions = { _robotPlanner.StartJointState.Position
                        Positions = { Robim.Device.Robot.RobotPlannerCfg.StartJointState.Position }
                    };

                    ////目标点应该是默认的起始点，不需要单位转换了
                    //var safePositionProcArmP2P = new ProcArmP2P
                    //{
                    //    //Positions = { _robotPlanner.StartJointState.Position
                    //    Positions = { Robim.Device.Robot.RobotPlannerCfg.StartJointState.Position }
                    //};

                    //中远H，外部轴位置给当前宏的最后一刀的小车推料值
                    if (safePositionProcArmP2P.Positions.Count == 8)
                    {
                        safePositionProcArmP2P.Positions[safePositionProcArmP2P.Positions.Count - 1] = curMacroLastJointState.Position[7];
                    }
                    specialProcessForLastMacro = new RDP.Process
                    {
                        ProcessSequence = new ProcessSequence
                        {

                            ProcessList =
                        {
                            new Robim.Data.Process.Process()
                            {
                                ArmP2P = safePositionProcArmP2P
                            }
                        }
                        }

                    };

                    //创建最后回home的project
                    var safePositionProjectIn = new RDP.Project
                    {
                        Workpiece = nest.Workpiece,
                        Process = specialProcessForLastMacro
                    };


                    var goHomePlanRequest = new PlanRequest
                    {
                        Project = safePositionProjectIn,
                        StartJointState = curMacroLastJointState
                    };
                    // 调用委托执行规划
                    var goHomeProjectResult = await planLogic(goHomePlanRequest);

                    var goHomeProcessResult = goHomeProjectResult?.Process;
                    goHomeProcessResult.ProcessSequence.Name = "RP_GO_HOME";

                    if (goHomeProcessResult != null)
                    {
                        log.Info($"回home段已规划完成");
                    }

                    DumpHelper.DumpMsg(goHomeProcessResult, $"part{partIndex}_{macro.Position}_macro{macroIndex}_gohome.json", true);

                    var gohomeProcess = goHomeProcessResult.ProcessSequence.ProcessList[0];

                    // 将回Home段添加到当前宏的PlannedProcess的末尾
                    //macro.PlannedProcess.ProcessSequence.Add(goHomeProcessResult);
                    macro.PlannedProcess.ProcessSequence.ProcessList.Add(gohomeProcess);
                    DumpHelper.DumpMsg(macro, $"{nest.SerialNumber}_part{partIndex}_{macro.Position}_macro{macroIndex}_finalRestoredMacro.json", true);
                }
                else
                {
                    curMacroLastJointState = adjustedMacroProcess.GetSimulationLastJointState();
                    if (curMacroLastJointState != null)
                    {
                        //curMacroLastJointState.RadiansToDegrees();
                        // 单位转换，弧度转角度，米转毫米
                        for (int i = 0; i < curMacroLastJointState.Position.Count; i++)
                        {
                            var jointName = curMacroLastJointState.Name[i];
                            if (jointName.Contains("mover_joint"))
                            {
                                // 小车推料，米转毫米
                                curMacroLastJointState.Position[i] *= 1000;
                            }
                            else if (jointName.Contains("slider_joint"))
                            {
                                // 外部周，米转毫米
                                curMacroLastJointState.Position[i] *= 1000;
                            }
                            else
                            {
                                // 弧度转角度
                                curMacroLastJointState.Position[i] *= (180 / Math.PI);
                            }
                        }
                    }

                    //目标点应该是默认的起始点，不需要单位转换了
                    var safePositionProcArmP2P = new ProcArmP2P
                    {
                        //Positions = { _robotPlanner.StartJointState.Position
                        Positions = { Robim.Device.Robot.RobotPlannerCfg.StartJointState.Position }
                    };

                    //外高桥，外部轴位置给0
                    if (safePositionProcArmP2P.Positions.Count == 7)
                    {
                        safePositionProcArmP2P.Positions[safePositionProcArmP2P.Positions.Count - 1] = 0;
                    }

                    specialProcessForLastMacro = new RDP.Process
                    {
                        ProcessSequence = new ProcessSequence
                        {

                            ProcessList =
                        {
                            new Robim.Data.Process.Process()
                            {
                                ArmP2P = safePositionProcArmP2P
                            }
                        }
                        }

                    };

                    //创建最后回home的project
                    var safePositionProjectIn = new RDP.Project
                    {
                        Workpiece = nest.Workpiece,
                        Process = specialProcessForLastMacro
                    };

                    //Console.WriteLine($"开始规划回home段 | 时间: {DateTime.Now:HH:mm:ss.fff}");

                    //规划最后回home的过渡段
                    log.Info($"开始规划回home段");

                    //var goHomeProjectResult = await _robotPlanner.PlanAndGetResultAsync(safePositionProjectIn, curMacroLastJointState);

                    var goHomePlanRequest = new PlanRequest
                    {
                        Project = safePositionProjectIn,
                        StartJointState = curMacroLastJointState
                    };
                    // 调用委托执行规划
                    var goHomeProjectResult = await planLogic(goHomePlanRequest);

                    //DumpHelper.DumpMsg(goHomeProjectResult.Process, $"part{partIndex}_{macro.Position}_macro{macroIndex}_gohomePOut_1.json", true);

                    var goHomeProcessResult = goHomeProjectResult?.Process;
                    goHomeProcessResult.ProcessSequence.Name = "RP_GO_HOME";

                    if (goHomeProcessResult != null)
                    {
                        log.Info($"回home段已规划完成");
                    }


                    // 将回Home段添加到当前宏的PlannedProcess的末尾
                    macro.PlannedProcess.ProcessSequence.Add(goHomeProcessResult);

                }
            }

            #endregion

            ////添加脱手宏标记
            //if (isSecondOrLaterMacroInLastPart)
            //{
            //    TagReleaseHandMacros(macro.PlannedProcess);
            //}

        }


    }

}