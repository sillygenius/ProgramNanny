using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Workflow
{
    /// <summary>
    /// 状态机工作流
    /// </summary>
    /// <typeparam name="TContext"></typeparam>
    /// <typeparam name="TChildAction"></typeparam>
    /// <typeparam name="TChildContext"></typeparam>
    public class StateMachine<TContext, TChildAction, TChildContext> : Activity<TContext> where TContext : ActivityContext where TChildContext : ActivityContext
    {
        public StateMachine() : base()
        {
        }

        public void test()
        {
            Task.Run(() => { });
        }
    }
}
