using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Workflow
{

    public class ActivityContext : ICloneable
    {
        public Dictionary<string, object> Paramters { get; } = new Dictionary<string, object>();

        public ActivityContext()
        {

        }
        public ActivityContext(ActivityContext activityContext)
        {
            foreach(var p in activityContext.Paramters)
            {
                Paramters.Add(p.Key, p.Value);
            }

        }


        public T? GetParam<T>(string paramName, T? defaultValue = default)
        {
            if (Paramters.ContainsKey(paramName))
                return (T)Paramters[paramName];

            return defaultValue;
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

        public virtual object Clone()
        {
            return new ActivityContext(this);
        }
    }

    public class ActivityContext<TData> : ActivityContext
    {
        public TData Data { get; set; }
        public ActivityContext(TData data)
        {
            Data = data;
        }

        public ActivityContext(ActivityContext<TData> activityContext)
            :base(activityContext)
        {
            Data = activityContext.Data;
        }

        public override object Clone()
        {
            return new ActivityContext<TData>(this);
        }
    }

}
