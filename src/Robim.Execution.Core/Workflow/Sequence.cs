using Google.Protobuf;
using Microsoft.AspNetCore.Builder;
using System;
using System.Collections.Generic;
using System.Data.SqlTypes;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Workflow
{
    /// <summary>
    /// 按顺序执行的工作流
    /// </summary>
    /// <typeparam name="TContext">工作流自身的上下文数据类型</typeparam>
    /// <typeparam name="TChildAction">子Action的类型</typeparam>
    /// <typeparam name="TChildContext">子Action的上下文数据</typeparam>
    public class Sequence<TContext, TChildAction, TChildContext> : Activity<TContext> where TContext : ActivityContext where TChildContext : ActivityContext
    {
        TChildContext childActivityContext_;

        protected virtual TChildContext ChildContext
        {
            get { return childActivityContext_; }
            set
            {
                childActivityContext_ = value; 
                foreach(var child in activities_)
                {
                    child.Context = childActivityContext_;
                }    
            }
        }


        public TChildAction? CurrentActivityT
        {
            get
            {
                if (null == CurrentActivity)
                    return default;

                return CurrentActivity.ActionType;
            }
        }

        public ChildActivity<TChildAction, TChildContext>? CurrentActivity
        {
            get
            {
                if (CurrentActivityIndex < 0 || CurrentActivityIndex >= activities_.Count)
                    return null;
                return activities_[CurrentActivityIndex];
            }
        }

        public ActivityState ActivityState
        {
            get
            {
                if (null == CurrentActivity)
                    return ActivityState.Unknown;
                return CurrentActivity.State;
            }
        }

        public int CurrentActivityIndex { get; protected set; } = 0;

        //TState 
        //Action Action { get; set; }

        protected List<ChildActivity<TChildAction, TChildContext>> activities_ = new List<ChildActivity<TChildAction, TChildContext>>();
        protected Dictionary<TChildAction, ChildActivity<TChildAction, TChildContext>> activitesDict_ = new Dictionary<TChildAction, ChildActivity<TChildAction, TChildContext>>();

        //public Sequence(TChildContext data)
        //    :base(null)
        //{
        //    //activityContext_ = new TChildContext(data);
        //}

        //public Sequence(bool allowActivityDuplicates = false)
        //    : base(null)
        //{
        //}


        public Sequence()
            : base()
        {
        }


        public int GetActivityIndex(TChildAction actionType)
        {
            for(int i = 0;i < activities_.Count; i++)
            {
                if (activities_[i].ActionType.Equals(actionType))
                    return i;
            }

            return -1;
        }


        public bool AddChildActivity(ChildActivity<TChildAction, TChildContext> childActivity)
        {
            if (activitesDict_.ContainsKey(childActivity.ActionType))
                return false;
            childActivity.Context = this.ChildContext;
            childActivity.Parent = this;
            activitesDict_.Add(childActivity.ActionType, childActivity);
            activities_.Add(childActivity);
            return true;
        }

        public bool AddChildActivity(TChildAction childAction, Func<TChildContext, Task<ActivityResult>> childFun)
        {
            Func<ActivityContext, Task<ActivityResult>> fun = delegate (ActivityContext context)
            {
                return childFun(context as TChildContext);
            };
            
            ChildActivity<TChildAction, TChildContext> childActivity = new ChildActivity<TChildAction, TChildContext>(childAction, fun);

            return AddChildActivity(childActivity);
        }


        public virtual async Task<ActivityResult> RunAsync(TChildAction actionType)
        {
            var actIndex = GetActivityIndex(actionType);
            if (actIndex == -1)
                return ActivityResult.Failed;

            // 如果正在执行则不能继续执行
            lock (this)
            {
                if (this.ActivityState == ActivityState.InProgress)
                    return ActivityResult.Failed;
            }

            CurrentActivityIndex = actIndex;
            if (CurrentActivity == null)
                return ActivityResult.Failed;

            return await CurrentActivity.Execute(childActivityContext_);
        }

        /// <summary>
        /// 下一个有效Action的索引
        /// </summary>
        public virtual int NextActionIndex
        {
            get
            {
                if(State == ActivityState.NotStarted && CurrentActivityIndex == 0)
                {
                    return CurrentActivityIndex;
                }

                int nextIndex = CurrentActivityIndex + 1;
                while (nextIndex < activities_.Count)
                {
                    if (activities_[nextIndex].Enable)
                        return nextIndex;

                    nextIndex++;
                }

                return -1;
            }
        }

        public virtual TChildAction? NextAction
        {
            get
            {
                if (NextActionIndex == -1)
                    return default;

                return activities_[NextActionIndex].ActionType;
            }
        }

        public virtual async Task<ActivityResult> NextAsync()
        {
            // 如果正在执行则不能继续执行
            lock(this)
            {
                if (this.ActivityState == ActivityState.InProgress)
                    return new ActivityResult(this.ActivityState);
            }

            if (State == ActivityState.NotStarted)
            {
                // 先执行当前Activity

            }
            else if(NextActionIndex != -1)
            {
                CurrentActivityIndex++;
            }
            else
            {
                Result = new ActivityResult(ActivityState.AllCompleted);
                return Result;
            }

            if(null ==  CurrentActivity)
            {
                Result = new ActivityResult(ActivityState.Failed, "CurrentActivity == null");
                return Result;
            }

            var r = await CurrentActivity.Execute(childActivityContext_);
            Result = r;
            return r;
        }

        public void Reset()
        {
            CurrentActivityIndex = 0;
            Result = new ActivityResult(ActivityState.NotStarted);
        }



        public async Task Pause()
        {

        }

        public async Task Resume()
        {

        }

        public async Task Stop()
        {

        }



        public void test()
        {
            Task.Run(() => { });
        }
    }
}
