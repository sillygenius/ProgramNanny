using Robim.Execution.Workflow;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using RDP = Robim.Data.Process;
using RP.Log;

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
        #endregion ExecuteMethod
    }
}
