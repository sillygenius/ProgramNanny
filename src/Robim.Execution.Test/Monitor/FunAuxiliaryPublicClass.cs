using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ILogger = RP.Log.ILogger;

namespace Robim.Execution.Test.Monitor
{
    public class FunAuxiliaryPublicClass : RP.Log.ILoggerHost
    {
        public ILogger Logger { get; set; }
    }
}
