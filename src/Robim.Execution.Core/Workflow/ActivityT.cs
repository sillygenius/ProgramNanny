
using Microsoft.Extensions.Logging;
using Serilog.Core;
using System;

namespace Robim.Execution.Workflow
{
    public class Activity<TContext> : Activity where TContext : ActivityContext
    {
        //TContext activityContext_;
        //public virtual new TContext Context
        //{
        //    get { return activityContext_; }
        //    set { activityContext_ = value; }
        //}

        //public override ActivityContext Context { get => base.Context; set => base.Context = value; }


        public Activity() : base()
        {
        }

        //public Activity(Action action) : base(action)
        //{
        //}
        public Activity(Func<ActivityContext, Task<ActivityResult>> func)
            :base(func)
        {
        }

        //public TAction ActionType { get; protected set; }

        protected override async Task<bool> OnBeforeExecute(ActivityContext activityContext)
        {
            return await base.OnBeforeExecute((TContext)activityContext);
        }
        
        protected override async Task<bool> OnAfterExecute(ActivityContext activityContext)
        {
            return await base.OnAfterExecute((TContext)activityContext);
        }


        protected virtual bool OnBeforeExecute(TContext activityContext)
        {
            return true;
        }

        protected virtual bool OnAfterExecute(TContext activityContext)
        {
            return true;
        }

    }
}
