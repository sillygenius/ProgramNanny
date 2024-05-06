using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Workflow
{
    /// <summary>
    /// 子Action,包含了一个TAction对应的标识，通常是枚举
    /// </summary>
    /// <typeparam name="TAction"></typeparam>
    /// <typeparam name="TContext"></typeparam>
    public class ChildActivity<TAction, TContext> : Activity<TContext> where TContext : ActivityContext
    {
        public TAction ActionType { get; protected set; }
        public ChildActivity(TAction actionType, Func<ActivityContext, Task<ActivityResult>> func)
            :base(func)
        {
            ActionType = actionType;
        }
    }

}
