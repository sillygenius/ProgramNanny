using Google.Protobuf.WellKnownTypes;
using Robim.Data.Geometry;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Data.Service;
using Robim.Execution.Workflow;
using Robim.Service;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.ProfileCutting
{
    public class CuttingProcessTestService : Process.Cutting.ICuttingService
    {
        public Project DisposeProject(Project project)
        {
            throw new NotImplementedException();
        }

        public Data.Process.Process GenerateCuttingPath(CuttingProcessSequence cuttingProcessSequence, NestParam nestParam, List<CutParamListItem> cutParamList)
        {
            throw new NotImplementedException();
        }

        public Nest GenerateCuttingProcess(Nest nest)
        {
            nest.SerialNumber = "遥遥领先";
            return nest;
        }

        public Data.Process.Process GenerateProcess(Nest nest)
        {
            throw new NotImplementedException();
        }

        public Nest GetNestGeomery(Nest nest)
        {
            throw new NotImplementedException();
        }

        public (Mesh workpiece, Mesh workblank) GetNestMesh(Nest nest)
        {
            throw new NotImplementedException();
        }

        public Mesh GetProfileBlank(Nest nest)
        {
            throw new NotImplementedException();
        }

        public static void Test()
        {

        }

        public Nest GenerateCuttingPath(Nest nest)
        {
            throw new NotImplementedException();
        }
    }
}
