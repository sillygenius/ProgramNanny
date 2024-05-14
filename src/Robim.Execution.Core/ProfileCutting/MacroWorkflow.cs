using Google.Protobuf.WellKnownTypes;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Data.Service;
using Robim.Execution.Workflow;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.ProfileCutting
{

    public class MacroContext : ActivityContext<Robim.Data.Process.Cutting.Macro>
    {
        public MacroContext(Macro data) : base(data)
        {
        }
        public ProfileCuttingExecutor Executor { get; set; }
    }


    public class MacroWorkflow : Robim.Execution.Workflow.Sequence<MacroContext, Actions, MacroContext>
    {
        public Robim.Data.Process.Cutting.WorkflowConfig Config {  get; protected set; }

        public event EventHandler MacroChanged;

        /// <summary>
        /// 当前加工的Macro
        /// </summary>
        public Macro Macro
        {
            get
            {
                return ((MacroContext)Context).Data;
            }
            set
            {
                ((MacroContext)Context).Data = value;
                ((MacroContext)ChildContext).Data = value;
                MacroChanged?.Invoke(this, EventArgs.Empty);
                Reset();
            }
        }

        public MacroWorkflow()
            : this(new MacroContext(null))
        {

        }


        public MacroWorkflow(MacroContext macroContext)
            : base()
        {
            Config = new WorkflowConfig();

            Context = macroContext;
            ChildContext = macroContext;

            //AddChildActivity()
            AddChildActivity(Actions.PushToCuttingPosition, PushToCuttingPosition);
            AddChildActivity(Actions.ApproachArm, ApproachArm);
            AddChildActivity(Actions.MeasureLaserPoint, MeasureLaserPoint);
            AddChildActivity(Actions.Cut, Cut);
        }

        void Sleep()
        {
            Thread.Sleep(1000 * 1);
        }

        /// <summary>
        /// 推料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        protected async Task<ActivityResult> PushToCuttingPosition(MacroContext activityContext)
        {
            LogDebug("Start PushToCuttingPosition.");

            Robim.Data.Process.ActionResult ret = activityContext.Executor.PushToCuttingPosition(activityContext.Data.PlannedProcess);
            if (ret.Ret != ErrorCode.Ok)
            {

            }

            Sleep();
            LogDebug("End PushToCuttingPosition.");
            return ActivityResult.Completed;
        }


        /// <summary>
        /// 机械臂靠近
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> ApproachArm(MacroContext activityContext)
        {
            LogDebug("Start ApproachArm.");
            Robim.Data.Process.ActionResult ret = activityContext.Executor.ApproachArm(activityContext.Data.PlannedProcess);
            //activityContext.Data
            Sleep();
            LogDebug("End ApproachArm.");
            return ActivityResult.Completed;
        }


        /// <summary>
        /// 起弧切割
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> Cut(MacroContext activityContext)
        {
            LogDebug("Start Cut.");
            Robim.Data.Process.ActionResult ret = activityContext.Executor.Cut(activityContext.Data.PlannedProcess);

            //activityContext.Data
            Sleep();
            LogDebug("End Cut.");
            return ActivityResult.Completed;
        }



        /// <summary>
        /// 点激光测量
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> MeasureLaserPoint(MacroContext activityContext)
        {
            LogDebug("Start MeasureLaserPoint.");
            //var client = new Robim.Service.CommonClient(Config.ProcessServer.Address, Config.ProcessServer.Port);
            //MeasurementWayPointList? measurementWayPointList =
            //    await client.DoCmdAsync<BinaryParam, MeasurementWayPointList>(
            //        "get_measurement_way_pointList_old", 
            //        new BinaryParam() { Value = activityContext.Data.ExtraData }
            //        );

            //MeasurementWayPointList? measurementWayPointList = activityContext.Data.LaserWayPoint;

            //activityContext.Data.

            Sleep();
            LogDebug("End MeasureLaserPoint.");
            return ActivityResult.Completed;
        }


        /// <summary>
        /// 取消
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        public async Task<ActivityResult> CancelAction(MacroContext activityContext)
        {
            //activityContext.Data

            return null;
        }


        /// <summary>
        /// 重新执行
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected async Task<ActivityResult> RedoAction(MacroContext activityContext)
        {
            //activityContext.Data

            return ActivityResult.Completed;
        }


        public void test()
        {
            Task.Run(() => { });
        }


    }
}
