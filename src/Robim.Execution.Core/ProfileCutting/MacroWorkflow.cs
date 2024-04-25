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

        /// <summary>
        /// 从macro的process中提取出推料步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public static Robim.Data.Process.Process GetPushToCuttingPositionProcess(Robim.Data.Process.Process process)
        {
            // 第1段
            Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData =
                process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;

            // 推料,第1段的第一个ptp
            ArmExecutionData pushArmExecutionData = armExecutionData[0];
            if (pushArmExecutionData.Type == ArmExecutionData.Types.Type.Ptp)
            {
                //推料的规划数据
                Robim.Data.Process.Process pushDataProcess = new Robim.Data.Process.Process();
                pushDataProcess.ArmExecutePlan = new ProcArmExecutePlan();
                pushDataProcess.ArmExecutePlan.ArmExecutionData.Add(pushArmExecutionData);
                return pushDataProcess;
            }

            return null;
        }

        /// <summary>
        /// 从macro的process中提取出靠近步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public static Robim.Data.Process.Process GetApproachArmProcess(Robim.Data.Process.Process process)
        {
            // 第1段
            Google.Protobuf.Collections.RepeatedField<ArmExecutionData> armExecutionData =
                process.ProcessSequence.ProcessList[0].ArmExecutePlan.ArmExecutionData;

            //靠近，第1段的第2个line
            ArmExecutionData approchArmExecutionData = armExecutionData[1];
            if (approchArmExecutionData.Type == ArmExecutionData.Types.Type.Line)
            {
                //靠近的规划数据
                Robim.Data.Process.Process approchDataProcess = new Robim.Data.Process.Process();
                approchDataProcess.ArmExecutePlan = new ProcArmExecutePlan();
                approchDataProcess.ArmExecutePlan.ArmExecutionData.Add(approchArmExecutionData);
                return approchDataProcess;

            }

            return null;
        }

        /// <summary>
        /// 从macro的process中提取出切割步骤的Process
        /// </summary>
        /// <param name="process"></param>
        /// <returns></returns>
        public static Robim.Data.Process.Process GetCuttingProcess(Robim.Data.Process.Process process)
        {
            // 从第二段开始
            Robim.Data.Process.Process cuttingProcess = new Data.Process.Process
            {
                ProcessSequence = new ProcessSequence()
            };

            for (int cutStartIdx = 1; cutStartIdx < process.ProcessSequence.ProcessList.Count; cutStartIdx++)
            {
                Robim.Data.Process.Process atomincProcess = process.ProcessSequence.ProcessList[cutStartIdx];
                if (atomincProcess.ArmExecutePlan != null && atomincProcess.ArmExecutePlan.ArmPlanData != null)
                {
                    atomincProcess.ArmExecutePlan.ArmPlanData.Clear();
                }
                cuttingProcess.ProcessSequence.ProcessList.Add(atomincProcess);
            }

            return cuttingProcess;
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
