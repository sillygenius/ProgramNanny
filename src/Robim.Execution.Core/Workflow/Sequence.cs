using System;
using System.Collections.Generic;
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
        TContext activityContext_;
        TChildContext childActivityContext_;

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

        public List<ChildActivity<TChildAction, TChildContext>> activities_ = new List<ChildActivity<TChildAction, TChildContext>>();

        public Sequence(TChildContext data)
            :base(null)
        {
            //activityContext_ = new TChildContext(data);
        }

        public Sequence(bool allowActivityDuplicates = false)
            : base(null)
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

        public async Task RunAsync()
        {

        }

        public async Task<bool> RunAsync(TChildAction actionType)
        {
            var actIndex = GetActivityIndex(actionType);
            if (actIndex == -1)
                return false;

            // 如果正在执行则不能继续执行
            lock (this)
            {
                if (this.ActivityState == ActivityState.InProgress)
                    return false;
            }

            CurrentActivityIndex = actIndex;
            if (CurrentActivity == null)
                return false;

            return await CurrentActivity.Execute(childActivityContext_);
        }


        public async Task<bool> NextAsync()
        {
            // 如果正在执行则不能继续执行
            lock(this)
            {
                if (this.ActivityState == ActivityState.InProgress)
                    return false;
            }

            while (CurrentActivity != null && !CurrentActivity.Enable)
            {
                if (CurrentActivityIndex + 1 >= activities_.Count)
                {
                    return false;
                }
                CurrentActivityIndex++;
            }
            if (CurrentActivity == null)
                return false;

            await CurrentActivity.Execute(childActivityContext_);

            return true;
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
