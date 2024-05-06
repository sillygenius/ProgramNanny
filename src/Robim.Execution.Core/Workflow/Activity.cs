using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static Grpc.Core.ChannelOption;

namespace Robim.Execution.Workflow
{
    public enum ActivityState
    {
        // 表示动作状态未知
        Unknown,
        // 表示动作尚未开始
        NotStarted,
        // 表示动作正在进行中
        InProgress,
        // 表示动作已经暂停
        Paused,
        // 表示动作已完成
        Completed,
        // 表示动作失败
        Failed
    }

    public class ActivityResult
    {
        public ActivityState State;
        public int ErrorCode;
        public string Message;
        //public object Data;

       public static readonly ActivityResult Completed = new ActivityResult { State = ActivityState.Completed, ErrorCode = 0 };
    }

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

    public class Activity<TContext> where TContext : ActivityContext
    {
        //public TAction ActionType { get; protected set; }
        Action action_;
        public Action Action
        {
            get
            {
                return action_;
            }
            protected set
            {
                action_ = value;
            }
        }

        public bool Enable { get; set; } = true;

        public ActivityState State
        {
            get
            {
                return Result.State;
            }
            protected set
            {
                Result.State = value;
            }
        }

        public ActivityResult Result { get; protected set; } = new ActivityResult() { State = ActivityState.NotStarted };

        //public Activity(TAction actionType, Action action)
        //{
        //    ActionType = actionType;
        //    Action = action;
        //}

        public Activity(Action action)
        {
            Action = action;
        }

        public async Task<bool> Execute(TContext activityContext)
        {
            State = ActivityState.InProgress;
            try
            {
                await Task.Run(Action);
                State = ActivityState.Completed;
            }
           catch (Exception ex)
            {
                State = ActivityState.Failed;
                return false;
            }
            return true;
        }
    }

}
