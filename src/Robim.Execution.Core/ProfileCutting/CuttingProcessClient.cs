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

        public Nest GetNestGeomery(Nest nest)
        {
            return DoCmd<Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public async Task<Nest> GetNestGeomeryAsync(Nest nest)
        {
            return await DoCmdAsync<Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public Nest GenerateCuttingPath(Nest nest)
        {
            return DoCmd<Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public async Task<Nest> GenerateCuttingPathAsync(Nest nest)
        {
            return await DoCmdAsync<Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public Nest GenerateCuttingProcess(Nest nest)
        {
            return DoCmd<Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public async Task<Nest> GenerateCuttingProcessAsync(Nest nest)
        {
            return await DoCmdAsync<Nest>(MethodBase.GetCurrentMethod(), nest);
        }
    }

}
