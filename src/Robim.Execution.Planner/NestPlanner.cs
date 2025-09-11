using Google.Protobuf.Collections;
using Newtonsoft.Json;
using Robim.Data;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device.Robot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using static NPOI.SS.Formula.Functions.Countif;
using static Robim.Robot.RobotSystem;
using RDP = Robim.Data.Process;
using RDPC = Robim.Data.Process.Cutting;

namespace Robim.Execution.Planner;

/// <summary>
/// Nest规划
/// </summary>
public class NestPlanner : INestPlanner
{
    public static Robim.Data.DumpHelper DumpHelper => _dumpHelper;
    static Robim.Data.DumpHelper _dumpHelper = new Data.DumpHelper(@"Dump\NestPlanner");

    /// <summary>
    /// 影响规划结果的因素集合。
    /// </summary>
    record class PlanFactors
    {
        public RDP.JointState StartJoint;
        public RDP.Tool ToolData;
        public PlanParam PlanParam;
    }

    /// <summary>
    /// 影响宏规划结果的因素集合。
    /// </summary>
    record class MacroPlanFactors : PlanFactors
    {
        public RDPC.Profile Profile;
        public RDPC.Macro Macro;
    }

    /// <summary>
    /// 宏的规划结果。
    /// </summary>
    record class MacroPlanResult
    {
        public RDP.Process? Process;
        public MacroPlanFactors PlanFactors;
    }


    IComputationCache _computationCache;
    IRobotPlanner _robotPlanner;

    /// <summary>
    /// 构造函数。
    /// </summary>
    /// <param name="robotPlanner"></param>
    /// <param name="computationCache"></param>
    public NestPlanner(IRobotPlanner robotPlanner, IComputationCache computationCache = null)
    {
        _robotPlanner = robotPlanner;
        _computationCache = computationCache;

    }

    /// <summary>
    /// 对给定的Nest进行规划
    /// </summary>
    /// <param name="nest">包含工艺数据的Nest（每个Macro里有Process)</param>
    /// <returns>返回规划后的Nest（每个Macro里有PlannedProcess)</returns>
    public async Task<RDPC.Nest> PlanAsync(RDPC.Nest nest)
    {


        for (int partIndex = 0; partIndex < nest.Parts.Count; partIndex++)
        {
            RDPC.Part part = nest.GetPart(partIndex);

            for (int macroIndex = 0; macroIndex < part.MacroCount; macroIndex++)
            {
                await PlanMacroAsync(nest, partIndex, macroIndex);
            }
        }
        //return await Task.FromResult<RDPC.Nest>(null);

        //// 整合所有规划结果到最终的nest
        //return CombineAllPlanResults(nest);

        return nest;
    }


    //private RDPC.Nest CombineAllPlanResults(RDPC.Nest originalNest)
    //{
    //    // 创建深拷贝nest对象
    //    var finalNest = originalNest.Clone();

    //    // 记录是否是最后一个零件的最后一个宏
    //    bool isLastPartLastMacro = false;

    //    for (int partIndex = 0; partIndex < finalNest.Parts.Count; partIndex++)
    //    {
    //        var part = finalNest.GetPart(partIndex);

    //        for (int macroIndex = 0; macroIndex < part.MacroCount; macroIndex++)
    //        {
    //            var macro = part.GetMacro(macroIndex);

    //            // 判断是否是最后一个零件的最后一个宏
    //            isLastPartLastMacro = (partIndex == finalNest.Parts.Count - 1) && (macroIndex == part.MacroCount - 1);

    //            // 设置宏的规划结果
    //            string macroKey = $"part{partIndex}_macro{macroIndex}";
    //            if (_macroPlanResults.TryGetValue(macroKey, out var macroProcess))
    //            {
    //                if (macro.PlannedProcess == null)
    //                {
    //                    macro.PlannedProcess = macroProcess;
    //                }

    //            }

    //            // 设置过渡段
    //            string transitionKey = $"part{partIndex}_macro{macroIndex}_transition_{macroIndex - 1}_to_{macroIndex}";
    //            if (_transitionPlanResults.TryGetValue(transitionKey, out var transitionProcess))
    //            {

    //                var transitionExecutePlan = transitionProcess.ProcessSequence.ProcessList
    //                    .FirstOrDefault(p => p.ArmExecutePlan != null);

    //                if (transitionExecutePlan != null && transitionExecutePlan.ArmExecutePlan != null)
    //                {
    //                    // 获取过渡段的arm_plan_data和arm_execution_data
    //                    var armPlanData = transitionExecutePlan.ArmExecutePlan.ArmPlanData;
    //                    var armExecutionData = transitionExecutePlan.ArmExecutePlan.ArmExecutionData;
    //                    var macroExecutePlan = macroProcess.ProcessSequence.ProcessList
    //                        .SelectMany(p => p.ProcessSequence?.ProcessList ?? Enumerable.Empty<RDP.Process>())
    //                        .FirstOrDefault(p => p.ArmExecutePlan != null);
    //                    if (macroExecutePlan != null && macroExecutePlan.ArmExecutePlan != null)
    //                    {
    //                        //将过渡段的ArmPlanData合并到宏中
    //                        //if (armPlanData != null && armPlanData.Count > 0)
    //                        //{
    //                        //    var macroArmPlanData = macroExecutePlan.ArmExecutePlan.ArmPlanData;
    //                        //    macroArmPlanData.AddRange(armPlanData);
    //                        //}
    //                        var macroArmPlanData = macroExecutePlan.ArmExecutePlan.ArmPlanData;
    //                        for (int i = armPlanData.Count - 1; i >= 0; i--)
    //                        {
    //                            macroArmPlanData.Insert(0, armPlanData[i]);
    //                        }

    //                        //将过渡段的ArmExecutionData合并到宏中
    //                        //if (armExecutionData != null && armExecutionData.Count > 0)
    //                        //{
    //                        //    var macroArmExecutionData = macroExecutePlan.ArmExecutePlan.ArmExecutionData;
    //                        //    macroArmExecutionData.AddRange(armExecutionData);
    //                        //}
    //                        var macroArmExecutionData = macroExecutePlan.ArmExecutePlan.ArmExecutionData;
    //                        // 反向遍历插入，保证顺序正确
    //                        for (int i = armExecutionData.Count - 1; i >= 0; i--)
    //                        {
    //                            macroArmExecutionData.Insert(0, armExecutionData[i]);
    //                        }

    //                    }

    //                }

    //            }



    //            // 设置回Home段
    //            if (isLastPartLastMacro)
    //            {
    //                string goHomeKey = $"part{partIndex}_{macro.Position}_macro{macroIndex}_goHome";
    //                if (_goHomePlanResults.TryGetValue(goHomeKey, out var goHomeProcess))
    //                {
    //                    goHomeProcess.ProcessSequence.Name = "RP_GO_HOME";
    //                    macro.PlannedProcess.ProcessSequence.Add(goHomeProcess);
    //                }
    //            }
    //        }

    //    }




    //    return finalNest;
    //}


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
    private string GeneratePlanTag(object keyObj)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(keyObj);
        using var sha = SHA256.Create();
        var hash = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(json)));
        return hash;
    }

    /// <summary>
    /// 把工艺数据每个宏x方向重定位，并通过out参数返回所有被修改的X值及其位置
    /// </summary>
    /// <param name="macro">输入的宏</param>
    /// <param name="modifications">输出参数，存储所有被修改的X值和位置</param>
    /// <returns>修改后的宏</returns>
    RDPC.Macro NormalizeProcessToOriginX(RDPC.Nest nest, int partIndex, int macroIndex, RDPC.Macro macro, out List<(double OriginalX, string Path)> modifications, out float totalDistance)
    {
        
        modifications = new List<(double OriginalX, string Path)>();
        totalDistance = 0;

        if (macro?.Process?.ProcessSequence?.ProcessList == null)
            return macro;

        //获取零件相对于套料的位置，以及宏相对于零件的位置
        var distanceInProfile = nest.GetPart(partIndex).DistanceInProfile;
        var originDistance = macro.OriginDistance;
        totalDistance = originDistance + distanceInProfile;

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
                    if (armMoveLine?.WaypointList != null)
                    {
                        // 处理所有Waypoint
                        for (int k = 0; k < armMoveLine.WaypointList.Count; k++)
                        {
                            var waypoint = armMoveLine.WaypointList[k];
                            if (waypoint?.Pose?.Position != null)
                            {
                                // 重定位x
                                waypoint.Pose.Position.X -= totalDistance;

                                // 记录修改值和位置路径
                                modifications.Add((
                                    waypoint.Pose.Position.X,
                                    $"ProcessSequence.ProcessList[{i}].ProcessSequence.ProcessList[{j}].ArmMoveLine.WaypointList[{k}].Pose.Position.X"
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
    RDP.Process RestorePlannedProcessOriginalX(RDP.Process process, List<(double OriginalX, string Path)> modifications, double totalDistance, out int replacementCount)
    {

        // 初始化计数器
        replacementCount = 0;

        // 创建深拷贝
        var restoredProcess = process.Clone();

        // 构建路径到修改值的映射字典（提高查找效率）
        var modDict = modifications.ToDictionary(
            m => m.Path,
            m => m.OriginalX,
            StringComparer.OrdinalIgnoreCase);

        // 遍历Process中的ProcessList
        for (int i = 0; i < restoredProcess.ProcessSequence.ProcessList.Count; i++)
        {
            var cutProcess = restoredProcess.ProcessSequence.ProcessList[i];
            if (cutProcess?.ProcessSequence?.ProcessList == null)
                continue;

            // 遍历每个cutProcess下的Process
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
                            if (execData.Type == ArmExecutionData.Types.Type.Line && execData.TargetPoint.Count > 0)
                            {
                                for (int k = 0; k < execData.TargetPoint.Count; k++)
                                {
                                    string pathKey = $"ProcessSequence.ProcessList[{i}].ProcessSequence.ProcessList[{j}].ArmMoveLine.WaypointList[{k}].Pose.Position.X";

                                    if (modDict.TryGetValue(pathKey, out var originalX))
                                    {
                                        //不用修改x，只修改refsys
                                        var externalAxis = execData.TargetPoint[k].ExternalAxis[0] - totalDistance;
                                        execData.TargetPoint[k].ExternalAxis.Clear();                                    
                                        execData.TargetPoint[k].ExternalAxis.Add(externalAxis);

                                        replacementCount++;

                                    }
                                }
                            }                           
                        }
                    }
                    //修改仿真数据的外部轴
                    if(armExecutePlan?.ArmPlanData != null)
                    {
                        foreach(var armPlanData in armExecutePlan.ArmPlanData)
                        {
                            foreach(var point in armPlanData.PlanData.JointTrajectory.Points)
                            {
                                if (point?.Positions != null && point.Positions.Count > 0)
                                {
                                    int lastIndex = point.Positions.Count - 1;
                                    point.Positions[lastIndex] -= totalDistance / 1000;
                                }

                            }
                        }
                    }
                }



            }
        }

        return restoredProcess;
    }


    //// 存储所有宏的规划结果
    //private readonly Dictionary<string, RDP.Process> _macroPlanResults = new Dictionary<string, RDP.Process>();

    //// 存储过渡段的规划结果
    //private readonly Dictionary<string, RDP.Process> _transitionPlanResults = new Dictionary<string, RDP.Process>();

    //// 存储回Home点的规划结果
    //private readonly Dictionary<string, RDP.Process> _goHomePlanResults = new Dictionary<string, RDP.Process>();


    /// <summary>
    /// 规划一个宏的工艺数据。
    /// </summary>
    /// <param name="nest"></param>
    /// <param name="partIndex"></param>
    /// <param name="macroIndex"></param>
    /// <returns></returns>
    public async Task PlanMacroAsync(RDPC.Nest nest, int partIndex, int macroIndex)
    {

        string tag = GeneratePlanTag(new PlanFactors
        {
        });

        //获取当前宏
        RDPC.Macro macro = nest.GetPart(partIndex).GetMacro(macroIndex);

        RDP.Process markedProcess = macro.Process.Clone();
        

        //RDP.Process markedProcessTest = macro.Process.Clone();

        // 判断是否是最后一个零件
        bool isLastPart = (partIndex == nest.Parts.Count - 1);

        // 判断是否是最后一个零件的第二个及之后的宏
        bool isSecondOrLaterMacroInLastPart = isLastPart && (macroIndex >= 1);

        //添加脱手宏标记
        //if (isSecondOrLaterMacroInLastPart)
        //{
        //    TagReleaseHandMacros(markedProcess);
        //}

        //重定位宏的工艺坐标
        List<(double OriginalX, string Path)> modifications;
        float totalDistance;
        Macro adjustedMacro = NormalizeProcessToOriginX(nest, partIndex, macroIndex, macro, out modifications, out totalDistance);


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


        if (_computationCache != null)
        {
            var planResult = await _computationCache.GetOrComputeAsync<MacroPlanResult>(tag, async () =>
            {
                // 这里可以调用 _robotPlanner.PlanAndGetResultAsync() 来执行实际的规划逻辑
                // 例如：
                var result = await _robotPlanner.PlanAndGetResultAsync(projectIn);
                return new MacroPlanResult
                {
                    Process = result?.Process
                };
            });

            //过渡段的规划
            //macro.PlannedProcess = planResult.Value.Process;
        }
        else
        {       
            ////规划当前宏，startJoint为默认值，并保存宏规划后的json
            //var projectResult = await _robotPlanner.PlanAndGetResultAsync(projectIn);
            //var processResult = projectResult?.Process;
            //DumpHelper.DumpMsg(processResult, $"part{partIndex}_{macro.Position}_macro{macroIndex}_ProcessResult.json", true);
           

            ////删除宏规划结果的第一个P2P，并保存
            //bool ptpRemoved4 = RemoveFirstPtpPoint(ref processResult);
            //DumpHelper.DumpMsg(processResult, $"part{partIndex}_{macro.Position}_macro{macroIndex}_ProcessResult_noP2P.json", true);


            //// 保存规划结果
            //string macroKey = $"part{partIndex}_macro{macroIndex}";
            //_macroPlanResults[macroKey] = processResult;

            //规划重定位后的宏
            var adjustProjectResult = await _robotPlanner.PlanAndGetResultAsync(adjustedMacroProject);
            var adjustProcessResult = adjustProjectResult?.Process;
            DumpHelper.DumpMsg(adjustProcessResult, $"part{partIndex}_{macro.Position}_macro{macroIndex}_adjustProcessResult.json", true);


            //删除重定位的宏规划结果的第一个P2P，并保存
            bool ptpRemoved3 = RemoveFirstPtpPoint(ref adjustProcessResult);
            DumpHelper.DumpMsg(adjustProcessResult, $"part{partIndex}_{macro.Position}_macro{macroIndex}_adjustProcessResult_noP2P.json", true);


            //替换工艺坐标
            int replacementsMade;
            var adjustedMacroProcess = RestorePlannedProcessOriginalX(adjustProcessResult, modifications, totalDistance, out replacementsMade);
            DumpHelper.DumpMsg(adjustedMacroProcess, $"part{partIndex}_{macro.Position}_macro{macroIndex}_replaceProcessResult_noP2P.json", true);
            macro.PlannedProcess = adjustedMacroProcess;

            //// 保存规划结果
            //string macroKey = $"part{partIndex}_macro{macroIndex}";
            //_macroPlanResults[macroKey] = adjustedMacroProcess;

            //从规划好的宏的仿真数据planData中，获取起始轴值点，终点，单位是弧度和米
            var curMacroFirstJointState = adjustProcessResult.GetSimulationFirstJointState();
            var curMacroLastJointState = adjustProcessResult.GetSimulationLastJointState();
            //起始轴值点和终点的单位转换，弧度转角度，米转毫米
            var convertedFirstPositions = new List<double>();
            var convertedLastPositions = new List<double>();
            for (int i = 0; i < curMacroFirstJointState.Position.Count; i++)
            {
                var jointName = curMacroFirstJointState.Name[i];
                var originalValue = curMacroFirstJointState.Position[i];

                if (jointName.Contains("mover_joint"))
                {
                    // 外部轴：米转毫米
                    convertedFirstPositions.Add(originalValue * 1000);
                }
                else if (jointName.Contains("cutter_joint"))
                {
                    // 旋转关节：弧度转角度
                    convertedFirstPositions.Add(originalValue * (180 / Math.PI));
                }
            }

            ////删除第一个P2P
            //bool ptpRemoved1 = RemoveFirstPtpPoint(ref processResult);

            //// 保存规划结果
            //string macroKey = $"part{partIndex}_macro{macroIndex}";
            //_macroPlanResults[macroKey] = adjustedMacroProcess;    
            

            #region 创建当前宏的上一个过渡段的project
            // 上一个宏的最后一个点位
            RDP.Process previousMacroLastWaypointProcess = null;
            JointState previousMacroLastJointState = null;
            //构建当前宏的上一个过渡段
            if (macroIndex > 0)
            {
                //同一零件内的上一个宏，在字典中获取上一个宏
                //string macroKey1 = $"part{partIndex}_macro{macroIndex - 1}";
                //if (_macroPlanResults.TryGetValue(macroKey1, out var previousProcessResult))
                //{
                //    if (previousProcessResult != null)
                //    {
                //        //获取上一个宏的最后一个轴值
                //        previousMacroLastJointState = previousProcessResult.GetSimulationLastJointState();
                //    }
                //}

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
                //int prevPartMacroCount = nest.GetPart(prevPartIndex).MacroCount;
                //string prevMacroKey = $"part{prevPartIndex}_macro{prevPartMacroCount - 1}";
                //if (_macroPlanResults.TryGetValue(prevMacroKey, out var prevProcessResult))
                //{
                //    if (prevProcessResult != null)
                //    {
                //        previousMacroLastJointState = prevProcessResult.GetSimulationLastJointState();
                //    }
                //}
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
                // 单位转换，弧度转角度，米转毫米
                for (int i = 0; i < previousMacroLastJointState.Position.Count; i++)
                {
                    var jointName = previousMacroLastJointState.Name[i];
                    if (jointName.Contains("mover_joint"))
                    {
                        // 米转毫米
                        previousMacroLastJointState.Position[i] *= 1000;
                    }
                    else if (jointName.Contains("cutter_joint"))
                    {
                        // 弧度转角度
                        previousMacroLastJointState.Position[i] *= (180 / Math.PI);
                    }
                }
            }

            // 创建当前宏的上一个过渡段的ArmP2P，目标点为当前宏的起始轴值点
            var previousProcArmP2P = new ProcArmP2P
            {
                Positions = { convertedFirstPositions },
            };

            ////20250910测试，稍微修改起始点，并作为终点
            //RDP.JointState homeJoints = new JointState();
            //homeJoints.Position.AddRange(Robim.Device.Robot.RobotPlannerCfg.StartJointState.Position);
            //homeJoints.Position[2] += 10;
            //var previousProcArmP2P = new ProcArmP2P
            //{
            //    Positions = { homeJoints.Position },
            //};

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
            #endregion

            #region 规划当前宏的上一个过渡段并保存，startJoint为上一个宏的终点
            var continuousStartProjectResult = await _robotPlanner.PlanAndGetResultAsync(continuousProjectIn, previousMacroLastJointState);
            var continuousStartProcessResult = continuousStartProjectResult.Process;
            DumpHelper.DumpMsg(continuousStartProcessResult, $"part{partIndex}_{macro.Position}_macro{macroIndex}_continiousProcessResult.json", true);


            //// 保存过渡段规划结果
            //string transitionKey = $"part{partIndex}_macro{macroIndex}_transition_{macroIndex - 1}_to_{macroIndex}";
            //_transitionPlanResults[transitionKey] = continuousStartProcessResult;

            //找到过渡段的 ArmExecutePlan
            var transitionExecutePlan = continuousStartProcessResult.ProcessSequence.ProcessList
            .FirstOrDefault(p => p.ArmExecutePlan != null)?.ArmExecutePlan;

            // 找到当前宏的 ArmExecutePlan
            var macroExecutePlan = macro.PlannedProcess.ProcessSequence.ProcessList
                .SelectMany(p => p.ProcessSequence?.ProcessList ?? Enumerable.Empty<RDP.Process>())
                .FirstOrDefault(p => p.ArmExecutePlan != null)?.ArmExecutePlan;

            if (transitionExecutePlan != null && macroExecutePlan != null)
            {
                // 将过渡段的 ArmPlanData 插入到宏的 ArmPlanData 之前
                if (transitionExecutePlan.ArmPlanData != null && transitionExecutePlan.ArmPlanData.Count > 0)
                {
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

            #endregion

            #region 构建最后回home点的process，并规划
            RDP.Process specialProcessForLastMacro = null;

            // 判断是否是最后一个零件的最后一个宏
            bool isLastPartLastMacro = (partIndex == nest.Parts.Count - 1) &&
                                      (macroIndex == nest.GetPart(partIndex).MacroCount - 1);

            if (isLastPartLastMacro)
            {
                //string curMacroKey = $"part{partIndex}_macro{macroIndex}";
                //if (_macroPlanResults.TryGetValue(curMacroKey, out var curProcessResult))
                //{
                //    curMacroLastJointState = curProcessResult.GetSimulationLastJointState();
                //    if (curMacroLastJointState != null)
                //    {
                //        // 单位转换，弧度转角度，米转毫米
                //        for (int i = 0; i < curMacroLastJointState.Position.Count; i++)
                //        {
                //            var jointName = curMacroLastJointState.Name[i];
                //            if (jointName.Contains("slider_joint"))
                //            {
                //                // 米转毫米
                //                curMacroLastJointState.Position[i] *= 1000;
                //            }
                //            else if (jointName.Contains("joint_"))
                //            {
                //                // 弧度转角度
                //                curMacroLastJointState.Position[i] *= (180 / Math.PI);
                //            }
                //        }
                //    }
                //}
                curMacroLastJointState = adjustedMacroProcess.GetSimulationLastJointState();
                if (curMacroLastJointState != null)
                {
                    // 单位转换，弧度转角度，米转毫米
                    for (int i = 0; i < curMacroLastJointState.Position.Count; i++)
                    {
                        var jointName = curMacroLastJointState.Name[i];
                        if (jointName.Contains("mover_joint"))
                        {
                            // 米转毫米
                            curMacroLastJointState.Position[i] *= 1000;
                        }
                        else if (jointName.Contains("cutter_joint"))
                        {
                            // 弧度转角度
                            curMacroLastJointState.Position[i] *= (180 / Math.PI);
                        }
                    }
                }

                //目标点应该是默认的起始点，不需要单位转换了
                var safePositionProcArmP2P = new ProcArmP2P
                {
                    Positions = { _robotPlanner.StartJointState.Position }
                };

                //外部轴位置给0
                safePositionProcArmP2P.Positions[safePositionProcArmP2P.Positions.Count - 1] = 0;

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


                //规划最后回home的过渡段
                var goHomeProjectResult = await _robotPlanner.PlanAndGetResultAsync(safePositionProjectIn, curMacroLastJointState);
                var goHomeProcessResult = goHomeProjectResult?.Process;
                goHomeProcessResult.ProcessSequence.Name = "RP_GO_HOME";

                //// 保存回Home规划结果
                //string goHomeKey = $"part{partIndex}_{macro.Position}_macro{macroIndex}_goHome";
                //_goHomePlanResults[goHomeKey] = goHomeProcessResult;

                // 将回Home段添加到当前宏的PlannedProcess的末尾
                macro.PlannedProcess.ProcessSequence.Add(goHomeProcessResult);



            }
            #endregion

            //添加脱手宏标记
            if (isSecondOrLaterMacroInLastPart)
            {
                TagReleaseHandMacros(macro.PlannedProcess);
            }
        }


        // 这里还有过渡段的规划
        //macro.PlannedProcess = planResult.Value.Process;


    }


    //#region 20250911测试
    //var protobufnest = await _nestRepository.ToProtobufNest(nest.Id);
    //var originalWorkpiece = protobufnest.Workpiece.Clone();
    //protobufnest.Workpiece = project.Workpiece;
    //            var protobufnestResult = await _nestPlanner.PlanAsync(protobufnest);
    //protobufnestResult.Workpiece = originalWorkpiece;

    //            var protobufnestJson = Utility.ToJson(protobufnestResult);
    //var batchTime = DateTime.Now.ToString("yyyyMMddHHmmssfff");
    //var fileName = $"testnest_{nest?.No}_{nest?.Id}_project_out_{batchTime}.json";
    //var protobufnestResource = await _resourceProxyDomainService.SaveProtobufNestAsync(protobufnestJson, GlobalConst.Nest2ProtobufNestWithPlanSucceedDirectory, fileName, "Nest2ProtobufNestWithPlanSucceedFiles");
    //nest.NestData.ProtobufNestDataId = protobufnestResource.Id;
    //            #endregion
}