using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Workflow
{

    public class ActivityContext
    {

    }

    public class ActivityContext<TData> : ActivityContext
    {
        public TData Data { get; set; }
        public ActivityContext(TData data)
        {
            Data = data;

        }
    }

}
