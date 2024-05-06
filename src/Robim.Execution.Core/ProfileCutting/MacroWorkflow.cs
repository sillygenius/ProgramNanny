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

       
        public MacroWorkflow()
            : base()
        {
            Config = new WorkflowConfig();
        }



        /// <summary>
        /// 推料
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns>执行结果</returns>
        public async Task<ActivityResult> PushToCuttingPosition(ActivityContext<Robim.Data.Process.Cutting.Macro> activityContext)
        {
            



            return ActivityResult.Completed;
        }







        public async Task<ActivityResult> FeedToRollBed(ActivityContext<Robim.Data.Process.Cutting.Macro> activityContext)
        {
            //activityContext.Data

            return null;
        }




        public async Task<ActivityResult> LaserMeasure(ActivityContext<Robim.Data.Process.Cutting.Macro> activityContext)
        {
            //var client = new Robim.Service.CommonClient(Config.ProcessServer.Address, Config.ProcessServer.Port);
            //MeasurementWayPointList? measurementWayPointList =
            //    await client.DoCmdAsync<BinaryParam, MeasurementWayPointList>(
            //        "get_measurement_way_pointList_old", 
            //        new BinaryParam() { Value = activityContext.Data.ExtraData }
            //        );

            MeasurementWayPointList? measurementWayPointList = activityContext.Data.LaserWayPoint;

            //activityContext.Data.


            return null;
        }


  

        public void test()
        {
            Task.Run(() => { });
        }


    }
}
