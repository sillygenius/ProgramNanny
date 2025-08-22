using Robim.Device.Robot;
using Robim.Execution.Service.Planner;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using static Robim.Robot.RobotSystem;
using RDP = Robim.Data.Process;
using RDPC = Robim.Data.Process.Cutting;

namespace Robim.Execution.Planner;

/// <summary>
/// Nest规划
/// </summary>
public class NestPlanner: INestPlanner
{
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
        for (int partIndex = 0; partIndex < nest.Parts.Count; partIndex ++)
        {
            RDPC.Part part = nest.GetPart(partIndex);
            for(int macroIndex = 0; macroIndex < part.MacroCount; macroIndex ++)
            {
                await PlanMacroAsync(nest, partIndex, macroIndex);
            }
        }
        return await Task.FromResult<RDPC.Nest>(null);
    }


    /// <summary>
    /// 生成一个唯一的计划标记。
    /// </summary>
    /// <param name="keyObj"></param>
    /// <returns></returns>
    private string GeneratePlanTag(object keyObj)
    {
        var json = JsonSerializer.Serialize(keyObj);
        using var sha = SHA256.Create();
        var hash = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(json)));
        return hash;
    }

    /// <summary>
    /// 把工艺数据每个宏x方向重定位到0
    /// </summary>
    /// <param name="macro"></param>
    /// <returns></returns>
    RDPC.Macro NormalizeProcessToOriginX(RDPC.Macro macro)
    {
        return macro;
    }

    /// <summary>
    /// 把规划结果x方向定位回宏在Nest中的位置。（外部轴修改）
    /// </summary>
    /// <param name="macro"></param>
    /// <returns></returns>
    RDPC.Macro RestorePlannedProcessOriginalX(RDPC.Macro macro)
    {
        return macro;
    }

    /// <summary>
    /// 规划一个宏的工艺数据。
    /// </summary>
    /// <param name="nest"></param>
    /// <param name="partIndex"></param>
    /// <param name="macroIndex"></param>
    /// <returns></returns>
    public async Task PlanMacroAsync(RDPC.Nest nest, int partIndex, int macroIndex)
    {
        string tag = GeneratePlanTag(new PlanFactors {
        });

        RDPC.Macro macro = nest.GetPart(partIndex).GetMacro(macroIndex);

        macro = NormalizeProcessToOriginX(macro);

        var projectIn = new RDP.Project
        {
            Workpiece = nest.Workpiece,
            Process = macro.Process
        };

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

        // 这里还有过渡段的规划

        macro.PlannedProcess = planResult.Value.Process;

        RestorePlannedProcessOriginalX(macro);
    }


}