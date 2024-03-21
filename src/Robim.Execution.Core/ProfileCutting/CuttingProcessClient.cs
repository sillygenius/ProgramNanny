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
    public class CuttingProcessClient : Robim.Service.InterfaceClient<Process.Cutting.ICuttingService>, Process.Cutting.ICuttingService
    {
        public CuttingProcessClient(string ip, int port)
            :base(ip, port)
        {
        }

        public Project DisposeProject(Project project)
        {
            MethodBase methodInfo = (MethodBase)MethodBase.GetCurrentMethod();
            return DoCmd<Project>(methodInfo, project);
        }

        public Data.Process.Process GenerateCuttingPath(CuttingProcessSequence cuttingProcessSequence, NestParam nestParam, List<CutParamListItem> cutParamList)
        {
            //return DoCmd<Data.Process.Process>()MethodBase.GetCurrentMethod(), project);
            throw new NotImplementedException();
        }

        public Nest GenerateCuttingProcess(Nest nest)
        {
            return DoCmd<Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public Data.Process.Process GenerateProcess(Nest nest)
        {
            return DoCmd<Data.Process.Process>(MethodBase.GetCurrentMethod(), nest);
        }

        public Nest GetNestGeomery(Nest nest)
        {
            return DoCmd<Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public (Mesh workpiece, Mesh workblank) GetNestMesh(Nest nest)
        {
            throw new NotImplementedException();
        }

        public Mesh GetProfileBlank(Nest nest)
        {
            //throw new NotImplementedException();
            var mesh = DoCmd<Nest, Mesh>("ICuttingService.GetProfileBlank", nest);
            return mesh;
        }

        public Nest GetProfileBlank2(Nest nest)
        {
            return nest;
        }
        public Nest GetProfileBlank3(Nest nest)
        {
            return null;
        }

        public void GetProfileBlank4(Nest nest)
        {
        }
    }

}
