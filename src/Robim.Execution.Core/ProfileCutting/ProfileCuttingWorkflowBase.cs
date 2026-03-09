using Robim.Execution.Workflow;
using RP.Log;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using RDP = Robim.Data.Process;

namespace Robim.Execution.ProfileCutting
{
    /// <summary>
    /// 型钢切割工作流基类
    /// </summary>
    /// <typeparam name="TContext"></typeparam>
    /// <typeparam name="TChildAction"></typeparam>
    /// <typeparam name="TChildContext"></typeparam>
    public class ProfileCuttingWorkflowBase<TContext, TChildAction, TChildContext> 
        : Sequence<TContext, TChildAction, TChildContext> 
        where TContext : ActivityContext
        where TChildContext : ActivityContext
    {

        /// <summary>
        /// RP.Log
        /// </summary>
        protected static RP.Log.ILogger log = RP.Log.LogManager.GetLogger(typeof(ProfileCuttingWorkflowBase<TContext, TChildAction, TChildContext>));


        public ProfileCuttingWorkflowBase()
            : base()
        {
        }


        #region ExecuteMethod

        /// <summary>
        /// 添加设置机器人寄存器指令到Process
        /// </summary>
        /// <param name="prc">需要添加的Process</param>
        /// <param name="regIndex">寄存器地址</param>
        /// <param name="value">寄存器值</param>
        /// <param name="comment">输出日志的名称</param>
        protected void AddSetVar(RDP.Process prc, int regIndex, float value, string comment = "")
        {
            prc.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(regIndex, value));
            log.Info($"R[{regIndex}]{comment}={value:F2}。");
        }

        protected void AddSetVar(RDP.Process prc, int regIndex, int value, string comment = "")
        {
            prc.ProcessSequence.ProcessList.Add(RDP.ProcessExtension.CreateProcSetVar(regIndex, value));
            log.Info($"R[{regIndex}]{comment}={value}。");
        }


        protected void AddCustomCommand(RDP.Process prc, string cmd, string comment = "")
        {
            if (prc.ProcessSequence == null)
            {
                prc.ProcessSequence = new RDP.ProcessSequence();
            }
            AddCustomCommand(prc.ProcessSequence, cmd, comment);
        }

        protected void AddCustomCommand(RDP.ProcessSequence prcSeq, string cmd, string comment = "")
        {
            prcSeq.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = cmd } });
            log.Info($"CustomCommand={cmd}。{comment}");

        }

        /// <summary>
        /// 生成后处理脚本
        /// </summary>
        /// <param name="processName">生成的后处理名称</param>
        /// <param name="postScriptName">调用的内置后处理名称</param>
        /// <param name="procAction"></param>
        /// <returns></returns>
        public RDP.Process GenPostScript(
            string processName, string postScriptName, Action<RDP.Process>? procAction = null
        )
        {
            log.Info($"生成后处理[{processName}]");

            RDP.Process scriptProcess = new Data.Process.Process();
            scriptProcess.ProcessSequence = new Robim.Data.Process.ProcessSequence();
            scriptProcess.ProcessSequence.Name = processName;

            if (procAction is not null)
            {
                procAction(scriptProcess);
            }

            scriptProcess.ProcessSequence.ProcessList.Add(new RDP.Process() { CustomCommand = new RDP.ProcCustomCommand() { CustomCommand = $" CALL {postScriptName}" } });

            return scriptProcess;
        }

        /// <summary>
        /// 生成并上传后处理脚本
        /// </summary>
        /// <param name="robot"></param>
        /// <param name="processName"></param>
        /// <param name="postScriptName"></param>
        /// <param name="procAction"></param>
        /// <returns></returns>
        public async Task<ActivityResult> UploadPostScript(Robim.Device.Robot.Robot robot,
                        string processName, string postScriptName, Action<RDP.Process>? procAction = null
            )
        {
            RDP.Process scriptProcess = GenPostScript(processName, postScriptName, procAction);

            ActivityResult aRet = ActivityResult.Completed;
            var procSrc = robot.GenerateRobotProgram(scriptProcess);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            log.Info($"生成后处理{procSrc.Name},开始上传...");
            var bret = robot.UploadScript(procSrc);
            if (!bret)
            {
                log.Error($"后处理{procSrc.Name}上传失败！");
                aRet = new ActivityResult(ActivityState.Failed, $"切割后处理{procSrc.Name}上传失败！");
            }
            else
            {
                log.Info($"后处理{procSrc.Name},上传成功。耗时：{sw.Elapsed.ToString("g")}");
                aRet = ActivityResult.Completed;
            }
            return await Task.FromResult(aRet);
        }

        /// <summary>
        /// 执行后处理脚本
        /// </summary>
        /// <param name="robot"></param>
        /// <param name="processName"></param>
        /// <param name="waitForComplete"></param>
        /// <param name="taskName"></param>
        /// <param name="memberName"></param>
        /// <returns></returns>
        public async Task<ActivityResult> RunPostScript(Robim.Device.Robot.Robot robot, string processName, bool waitForComplete = true,
            string taskName = "", [CallerMemberName] string memberName = "")
        {
            log.Info($"开始[{taskName}].{memberName}后处理[{processName}]。");

            var ret = robot.RunScript(processName, CancellationToken);

            if (!ret)
            {
                log.Error($"后处理[{processName}]运行失败！");
                return await Task.FromResult(new ActivityResult(ActivityState.Failed, $"后处理[{processName}]运行失败！"));
            }

            if(waitForComplete)
            {
                var aret = await WaitForPostScriptFinish(robot);
                if(!aret.IsCompleted)
                {
                    log.Error($"等待后处理[{processName}]执行完成失败！");
                    return await Task.FromResult(new ActivityResult(ActivityState.Failed, $"等待后处理[{processName}]执行完成失败！"));
                }
            }

            log.Info($"[{taskName}].{memberName},后处理[{processName}]运行成功。");

            return await Task.FromResult(ActivityResult.Completed);
        }

        /// <summary>
        /// 等待后处理脚本执行完成 
        /// </summary>
        /// <param name="robot"></param>
        /// <returns></returns>
        public async Task<ActivityResult> WaitForPostScriptFinish(Robim.Device.Robot.Robot robot)
        {
            var wr = await robot.WaitForScriptFinish(CancellationToken);
            if (Device.Robot.Robot.WaitResult.Ok != wr)
            {
                log.Error($"等待机械臂[{robot.Name}]执行失败：{wr}");
                return ActivityResult.Failed;
            }
            log.Info($"等待机械臂[{robot.Name}]执行成功。");
            return ActivityResult.Completed;
        }

        #endregion ExecuteMethod
    }
}
