using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Workflow
{
  
    public class ChildActivity<TAction, TContext> : Activity<TContext> where TContext : ActivityContext
    {
        public TAction ActionType { get; protected set; }
        public ChildActivity(TAction actionType, Action action)
            :base(action)
        {
            ActionType = actionType;
        }
    }

}
