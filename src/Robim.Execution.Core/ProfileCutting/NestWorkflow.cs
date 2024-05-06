using Google.Protobuf.WellKnownTypes;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Data.Service;
using Robim.Device;
using Robim.Execution.Workflow;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.ProfileCutting
{

    // --------- 单步模式 ----------
    // 1上料至辊道
    // DoProcess
    // 2夹持进料
    // DoProcess
    // 3推料
    // DoProcess
    // 4压辊测量
    // ....
    // 5激光测量
    // ..
    // 6机械臂靠近
    // 7起弧切割
    // 8出料
    // 移位切割
    // 重新切割
    // 取消
    // 重新执行宏
    // 回Home点
    public enum Actions
    {
        FeedToRollBed = 1,          // 1上料至辊道
        GripperFeed = 2,            // 2夹持进料
        PushToCuttingPosition = 3,  // 3推料
        DownPressureRoller = 4,     // 4压辊下压并测量
        MeasureLaserPoint = 5,      // 5点激光测量
        ApproachArm = 6,            // 6机械臂靠近
        Cut = 7,                    // 7起弧切割
        UnloadPart = 8,             // 8出料
        ShiftCutting = 9,           // 9移位切割
        CancelAction = 10,          // 10取消
        RedoAction = 11,            // 11重新执行
        MoveToHomePosition = 12,    // 12回Home点
    };

    public class NestContext : ActivityContext<Robim.Data.Process.Cutting.Nest>
    {
        //Robim.Data.Process 
        public NestContext(Nest data) : base(data)
        {
        }
    }



    public class NestWorkflow : Robim.Execution.Workflow.Sequence<NestContext, Actions, MacroContext>
    {
        public Robim.Data.Process.Cutting.WorkflowConfig Config {  get; protected set; }

        public DeviceManager DeviceManager { get; protected set; }
        public ProfileCuttingExecutor Executor { get; protected set; }


        public NestWorkflow()
            : base()
        {
            Config = new WorkflowConfig();
            DeviceManager = new DeviceManager();
            DeviceManager.LoadConfigFile("DeviceManager.json");
            Executor = new ProfileCuttingExecutor();
            Executor.DeviceManager = DeviceManager;
        }



        public async Task<ActivityResult> FeedToRollBed(ActivityContext<Robim.Data.Process.Cutting.Macro> activityContext)
        {
            //activityContext.

            //activityContext.Data

            return ActivityResult.Completed;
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


            return ActivityResult.Completed;
        }








        /// <summary>
        /// 构建点激光规划路径
        /// </summary>
        /// <param name="measurementWayPointList"></param>
        /// <param name="startPositions"></param>
        /// <param name="workpieceMesh"></param>
        /// <param name="workBlankMesh"></param>
        /// <returns></returns>
        public Project BuildLaserProject(MeasurementWayPointList? measurementWayPointList, JointPositions startPositions, Robim.Data.Geometry.Mesh workpieceMesh, Robim.Data.Geometry.Mesh workBlankMesh)
        {
            //构建点激光规划路径
            var laserProcess = new Robim.Data.Process.Process
            {
                ProcessSequence = new ProcessSequence
                {
                    Name = "laserProcess",
                    FabName = "laserProcess",
                },
            };
            // 使用measurementWayPoint构建测量路径                
            //measurementWayPointList.ToJsonFile(GetSaveFilePath("WayPtListBeforePlane"));
            var addProcessWithArmP2P = (ProcArmP2P procArmP2P) =>
            {
                string procName = procArmP2P.Name;
                Robim.Data.Process.Process procPnt = new Robim.Data.Process.Process
                {
                    ProcessSequence = new ProcessSequence
                    {
                        Name = procName,
                        FabName = procName,
                        ProcessList =
                            {
                                new Robim.Data.Process.Process { ArmP2P = procArmP2P },
                            }
                    },
                };
                laserProcess.ProcessSequence.ProcessList.Add(procPnt);
            };

            for (int i = 0; i < measurementWayPointList?.Items.Count; i++)
            {

                var measureWP = measurementWayPointList.Items[i];
                string procName = measureWP.IsMeasurementPoint ? $"measurePoint{i}" : $"passPoint{i}";
                var procArmP2P = new ProcArmP2P()
                {
                    Target = new Waypoint()
                    {
                        Pose = measureWP.Pose,
                    },
                    Name = procName,
                    ObstacleAvoidance = true,
                    //Options = p2pPlanOption,
                };
                addProcessWithArmP2P(procArmP2P);
            }

            // 测量完再回到起始位置
            {
                var procArmP2P = new ProcArmP2P()
                {
                    Name = $"passPoint{measurementWayPointList?.Items.Count}",
                    ObstacleAvoidance = true,
                };
                foreach (var position in startPositions.Positions)
                {
                    procArmP2P.Positions.Add(position);
                }
                addProcessWithArmP2P(procArmP2P);
            }

            var laserProject = new Project()
            {
                Name = DateTime.Now.ToString("yyyyMMddHHmmssfff"),
                Description = DateTime.Now.ToString("yyyyMMddHHmmssfff"),
                Workpiece = new Workpiece()
                {
                    Mesh = workpieceMesh,
                    WorkBlank = new WorkBlank()
                    {
                        ShapeData = Any.Pack(workBlankMesh)
                    }
                },
                Process = laserProcess
            };
            return laserProject;
        }


        public void test()
        {
            Task.Run(() => { });
        }


    }
}
