using Robim.Data.Process.Cutting;
using Robim.Execution.Service;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Client
{
    /// <summary>
    /// 执行客户端
    /// </summary>
    public class ExecutionClient : IProfileCutting
    {
        public ExecutionReturn Cut(CuttingExecutionInfo cutParam)
        {
            throw new NotImplementedException();
        }

        public CuttingExecutionInfo GetExecutionInfo()
        {
            throw new NotImplementedException();
        }

        public ExecutionReturn SetNest(Nest nest)
        {
            throw new NotImplementedException();
        }

        public ExecutionReturn Stop(CuttingExecutionInfo cutParam)
        {
            throw new NotImplementedException();
        }
    }
}
