using Robim.Data.Process;
using Robim.Device.Robot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Service.Planner
{
    internal class PlannerCacheTest
    {



        // 
        static void test()
        {
            IComputationCache computationCache = null;

            RobotPlanner robotPlanner = Robim.Device.Robot.OneTaskPlanner.Instance;

            //robotPlanner.LoadUrdfFile("robot.urdf");
            // robotPlanner.SetTool("tool1");

            Project projectIn = new();
            //robotPlanner.PlanAndGetResultAsync();

        }
    }
}
