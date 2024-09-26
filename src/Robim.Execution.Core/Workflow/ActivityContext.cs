using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Workflow
{

    public class ActivityContext
    {
        public Dictionary<string, object> Paramters { get; } = new Dictionary<string, object>();

        public T GetParam<T>(string paramName)
        {
            if (Paramters.ContainsKey(paramName))
                return (T)Paramters[paramName];

            return default(T);
        }

        public void SetParam<T>(string paramName, T data)
        {
            Paramters[paramName] = data;
        }

        public bool RemoveParam(string paramName)
        {
            return Paramters.Remove(paramName);
        }

        public bool HasParam(string paramName)
        {
            return Paramters.ContainsKey(paramName);
        }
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
