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

    public class MacroWorkflow : Robim.Execution.Workflow.Sequence<Robim.Data.Process.Cutting.Macro, Actions, Robim.Data.Process.Cutting.Macro>
    {
        public Robim.Data.Process.Cutting.WorkflowConfig Config {  get; protected set; }

       
        public MacroWorkflow()
            : base()
        {
            Config = new WorkflowConfig();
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
