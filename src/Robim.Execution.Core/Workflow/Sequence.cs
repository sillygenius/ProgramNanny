using RP.Log;
using System.Diagnostics;
using ILogger = RP.Log.ILogger;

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

        /// <summary>
        /// 子任务状态改变事件
        /// </summary>
        public event EventHandler SubStateChanged;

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

        /// <summary>
        /// 子任务状态
        /// </summary>
        public virtual ActivityState SubState
        {
            get
            {
                if (null == CurrentActivity)
                    return ActivityState.Unknown;
                return CurrentActivity.State;
            }
            protected set
            {
                SubResult.State = value;
                SubStateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        ActivityResult SubResult_ = null;
        /// <summary>
        /// 子任务返回结果
        /// </summary>
        public virtual ActivityResult SubResult
        {
            get
            {
                if (null == CurrentActivity)
                {
                    if(SubResult_ == null)
                        SubResult_ = new ActivityResult(ActivityState.Failed);
                    else
                        SubResult_.State = ActivityState.Failed;
                    return SubResult_;
                }
                return CurrentActivity.Result;
            }
            protected set
            {
                if(null == CurrentActivity)
                {
                    SubResult_ = value;
                    SubStateChanged?.Invoke(this, EventArgs.Empty);
                }

            }

        }

        int currentActivityIndex_ = -1;
        public int CurrentActivityIndex
        {
            get
            {
                if (-1 == currentActivityIndex_)
                    currentActivityIndex_ = NextActionIndex;

                return currentActivityIndex_;
            }
            protected set
            {
                if (value != currentActivityIndex_ && value >= -1 && value < activities_.Count)
                {
                    currentActivityIndex_ = value;
                    if (-1 == currentActivityIndex_)
                        currentActivityIndex_ = NextActionIndex;
                    SubStateChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public int FirstActivityIndex
        {
            get
            {
                return GetNextActionIndex(-1);
            }
        }

        public int LastActivityIndex
        {
            get
            {
                return GetNextActionIndex(activities_.Count, true);
            }
        }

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


        public override ILogger Logger
        {
            get
            {
                return _logger;
            }
            set
            {
                _logger = value;
                foreach (var child in activities_)
                {
                    child.Logger = _logger;
                }
            }
        }

        public Sequence()
            : base()
        {
        }

        /// <summary>
        /// 根据TChildAction获取对应Activity的索引
        /// </summary>
        /// <param name="actionType"></param>
        /// <returns>对应Activity的索引，找不到返回-1</returns>

        public int GetActivityIndex(TChildAction actionType)
        {
            for(int i = 0;i < activities_.Count; i++)
            {
                if (activities_[i].ActionType.Equals(actionType))
                    return i;
            }

            return -1;
        }

        /// <summary>
        /// 根据TChildAction类型获取ChildActivity
        /// </summary>
        /// <param name="actionType"></param>
        /// <returns></returns>
        public ChildActivity<TChildAction, TChildContext> GetActivity(TChildAction actionType)
        {
            int idx = GetActivityIndex(actionType);
            if (idx < 0 || idx >= activities_.Count)
                return null;
            return activities_[idx];
        }

        /// <summary>
        /// 把一个ChildActivity加入到Sequence中
        /// </summary>
        /// <param name="childActivity"></param>
        /// <returns></returns>
        public bool AddChildActivity(ChildActivity<TChildAction, TChildContext> childActivity)
        {
            if (activitesDict_.ContainsKey(childActivity.ActionType))
                return false;
            childActivity.Context = this.ChildContext;
            childActivity.Parent = this;
            activitesDict_.Add(childActivity.ActionType, childActivity);
            activities_.Add(childActivity);
            childActivity.StateChanged += ChildActivity_StateChanged;
            return true;
        }

        private void ChildActivity_StateChanged(object sender, EventArgs e)
        {
            SubStateChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// 把一个函数当作ChildActivity加入到Sequence中
        /// </summary>
        /// <param name="childAction">对应的ChildAction</param>
        /// <param name="childFun">执行函数</param>
        /// <param name="enable">是否可以在Run自动执行</param>
        /// <returns></returns>
        public bool AddChildActivity(TChildAction childAction, Func<TChildContext, Task<ActivityResult>> childFun, bool enable = true, bool isRepeatable = true)
        {
            Func<ActivityContext, Task<ActivityResult>> fun = delegate (ActivityContext context)
            {
                return childFun(context as TChildContext);
            };
            
            ChildActivity<TChildAction, TChildContext> childActivity = new ChildActivity<TChildAction, TChildContext>(childAction, fun);
            childActivity.Enable = enable;
            childActivity.IsRepeatable = isRepeatable;

            return AddChildActivity(childActivity);
        }


        /// <summary>
        /// 异步执行Sequence中的每一个ChildActivity，并跳过enable为false的ChildActivity
        /// </summary>
        /// <returns></returns>
        public virtual async Task<ActivityResult> RunAsync()
        {
            //CancellationTokenSource = new CancellationTokenSource();
            if ((CancellationToken.IsCancellationRequested))
            {
                CancellationTokenSource = new CancellationTokenSource();
            }

            try
            {
                if (!await OnBeforeExecute(Context))
                {
                    State = ActivityState.Failed;
                    Result = new ActivityResult(State, "OnBeforeExecute Error.");
                    return Result;
                }
                while (State != ActivityState.AllCompleted)
                {
                    if (CancellationToken.IsCancellationRequested)
                    {
                        this.LogDebug($"CancellationToken.IsCancellationRequested 取消执行。");
                        return new ActivityResult(ActivityState.Stoped, "CancellationToken.IsCancellationRequested 取消执行。");
                    }
                    var ar = await NextAsync();
                    if (ar.State != ActivityState.Completed)
                    {
                        Result = ar;
                        Result.Message += $"Execute child activity CurrentActivityIndex={CurrentActivityIndex}[{(CurrentActivity==null?"null":CurrentActivity.ActionType)}] Faile. {ar}";
                        this.LogError($"NextAsync 失败。 {ar}");
                        return Result;
                    }
                }
                if (!await OnAfterExecute(Context))
                {
                    State = ActivityState.Failed;
                    Result = new ActivityResult(State, "OnAfterExecute Error.");
                    return Result;
                }
            }
            catch(Exception ex)
            {
                this.LogError($"{ex.Message}, {ex.StackTrace}");
                return Result;
            }
            finally
            {
                await OnStop(Context);
            }

            return Result;
        }

        /// <summary>
        /// 执行指定TChildAction类型的ChildActivity
        /// </summary>
        /// <param name="actionType"></param>
        /// <param name="activityContext">执行上下文，如果为null则使用childActivityContext_代替</param>
        /// <param name="isInternalCall">是否为内部调用(childActivity中调用，此时不会因为判断到正在执行而失败)</param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> RunAsync(TChildAction actionType, bool isInternalCall, ActivityContext activityContext = null)
        {
            this.LogDebug($"Start RunAsync({actionType}).");
            if ((CancellationToken.IsCancellationRequested))
            {
                CancellationTokenSource = new CancellationTokenSource();
            }

            var actIndex = GetActivityIndex(actionType);
            if (actIndex == -1)
            {
                this.LogError($"RunAsyncError. Can not find({actionType}).");
                return ActivityResult.Failed;
            }

            // 如果正在执行则不能继续执行
            lock (this)
            {
                if (isInternalCall)
                {

                }
                else
                {
                    if (this.SubState == ActivityState.InProgress)
                    {
                        this.LogWarn($"RunAsync Faild. ({actionType}) is in progress.");
                        return ActivityResult.Failed;
                    }
                }
                this.State = ActivityState.InProgress;
            }

            CurrentActivityIndex = actIndex;
            if (CurrentActivity == null)
            {
                this.LogError($"RunAsyncError. CurrentActivity == null.");
                return ActivityResult.Failed;
            }

            ActivityResult r = null;
            try
            {
                // 开始执行
                Result = await OnBeforeExecuteChild(CurrentActivity);
                if (!Result.IsCompleted)
                {
                    Result.Message += $"{CurrentActivity.ActionType} OnBeforeExecuteChild Failed.";
                    return Result;
                }

                if (null == activityContext)
                {
                    activityContext = childActivityContext_;
                }
                r = await CurrentActivity.RunAsync(activityContext);

                Result = await OnAfterExecuteChild(CurrentActivity);
                if (!Result.IsCompleted)
                {
                    Result.Message += $"{CurrentActivity.ActionType} OnAfterExecuteChild Failed.";
                    return Result;
                }
            }
            catch(Exception ex)
            {
                this.LogError($"{CurrentActivity.ActionType} Execute Error., {ex.Message + ex.InnerException?.Message}\n{ex.StackTrace}");
                r = new ActivityResult(ActivityState.Failed, $"{ex.Message + ex.InnerException?.Message}");
            }
            this.LogDebug($"End RunAsync({actionType}).");
            this.State = ActivityState.Completed;
            return r;

        }

        public virtual async Task<ActivityResult> RunAsync(TChildAction actionType, ActivityContext activityContext = null)
        {
            return await RunAsync(actionType, false, activityContext);
        }

        /// <summary>
        /// 执行子Activity前执行，如果返回fales则不继续执行
        /// </summary>
        /// <param name="childActivity"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> OnBeforeExecuteChild(ChildActivity<TChildAction, TChildContext> childActivity)
        {
            return ActivityResult.Completed;
        }


        /// <summary>
        /// 执行子Activity后执行，如果返回fales则不继续执行
        /// </summary>
        /// <param name="childActivity"></param>
        /// <returns></returns>
        protected virtual async Task<ActivityResult> OnAfterExecuteChild(ChildActivity<TChildAction, TChildContext> childActivity)
        {
            return ActivityResult.Completed;
        }


        int GetNextActionIndex(int startIndex, bool backward = false)
        {
            int step = backward ? -1 : 1;
            int nextIndex = startIndex + step;
            while (nextIndex < activities_.Count)
            {
                if (activities_[nextIndex].Enable)
                    return nextIndex;

                nextIndex += step;
            }

            return -1;

        }

        /// <summary>
        /// 下一个有效Action的索引
        /// </summary>
        public virtual int NextActionIndex
        {
            get
            {
                if (State == ActivityState.NotStarted && currentActivityIndex_ > -1 && currentActivityIndex_ < activities_.Count)
                {
                    return currentActivityIndex_;
                }

                return GetNextActionIndex(currentActivityIndex_);
            }
        }

        /// <summary>
        /// 下一个执行的TChildAction
        /// </summary>
        public virtual TChildAction? NextAction
        {
            get
            {
                if (NextActionIndex == -1)
                    return default;

                return activities_[NextActionIndex].ActionType;
            }
        }



        /// <summary>
        /// 执行下一个子程序
        /// </summary>
        /// <returns>返回子程序执行结果</returns>
        public virtual async Task<ActivityResult> NextAsync()
        {
            this.LogDebug(message: $"{this.GetType().Name}  Start NextAsync.");
            if ((CancellationToken.IsCancellationRequested))
            {
                CancellationTokenSource = new CancellationTokenSource();
            }

            Stopwatch sw = Stopwatch.StartNew();

            // 如果正在执行则不能继续执行
            lock (this)
            {
                if (this.SubState == ActivityState.InProgress)
                {
                    this.LogWarn($"Can't Start Next[{NextAction}]. [{CurrentActivity.ActionType}] is in progress.");
                    this.LogDebug($"{this.GetType().Name}  End NextAsync.");
                    return new ActivityResult(this.SubState);
                }
            }

            var findNextActivity = () =>
            {
                State = ActivityState.InProgress;
                this.LogDebug($"CurrentActivityIndex={CurrentActivityIndex}，Change to NextActionIndex={NextActionIndex}");
                CurrentActivityIndex = NextActionIndex;
                while (CurrentActivityIndex != -1 && CurrentActivity?.IsRepeatable == false && IsDone(CurrentActivity.ActionType))
                {
                    this.LogWarn($"[{CurrentActivity.ActionType}]已经执行过了，本次不执行！");
                    this.LogDebug($"CurrentActivityIndex={CurrentActivityIndex}，Change to NextActionIndex={NextActionIndex}");
                    CurrentActivityIndex = NextActionIndex;
                }
            };

            if (State == ActivityState.NotStarted)
            {
                // 先执行当前Activity
                this.LogDebug($"目前State=={State}， 开始执行。");
                State = ActivityState.InProgress;
                if (CurrentActivity?.IsRepeatable == false && IsDone(CurrentActivity.ActionType))
                {
                    this.LogWarn($"[{CurrentActivity.ActionType}]已经执行过了，本次不执行！");
                    findNextActivity();
                }
            }
            else if (NextActionIndex != -1)
            {
                findNextActivity();
            }
            else
            {
                Result = new ActivityResult(ActivityState.AllCompleted);
                this.LogWarn($"{this.GetType().Name} Can't Start. All activties in sequence are completed.");
                this.LogDebug($"{this.GetType().Name} End NextAsync.");
                return Result;
            }

            if (null == CurrentActivity)
            {
                this.LogWarn($"Can't Start. CurrentActivity=null.");
                Result = new ActivityResult(ActivityState.Failed, "CurrentActivity == null");
                return Result;
            }

            State = ActivityState.InProgress;
            this.LogDebug($"---------- Start Execute {CurrentActivity.ActionType}. -----------");
            Result = await OnBeforeExecuteChild(CurrentActivity);
            if (!Result.IsCompleted)
            {
                Result.Message += $"{CurrentActivity.ActionType} OnBeforeExecuteChild Failed.";
                return Result;
            }
            var r = await CurrentActivity.RunAsync(childActivityContext_);
            // 执行失败处理
            if (r.State != ActivityState.Completed)
            {
                this.LogError($"{CurrentActivity.ActionType}执行失败。{r}。执行终止。");
            }
            else
            {
                Result = await OnAfterExecuteChild(CurrentActivity);
                if (!Result.IsCompleted)
                {
                    Result.Message += $"{CurrentActivity.ActionType} OnAfterExecuteChild Failed.";
                    return Result;
                }

                this.LogDebug($"End Execute {CurrentActivity.ActionType} ...");

                if (NextActionIndex != -1)
                {
                    State = ActivityState.Paused;
                    Result.Message = r.Message;
                    this.LogDebug($"Set State={State}, NexAction={NextAction}");
                }
                else
                {
                    State = ActivityState.AllCompleted;
                }
                this.LogDebug($"Set State={State}, NexAction={NextAction}");
            }
            this.LogDebug($"{this.GetType().Name} End NextAsync {CurrentActivity.ActionType}. Used time = {sw}, threadId={Thread.CurrentThread.ManagedThreadId}. {r}");
            return r;
        }

        /// <summary>
        /// 复位执行序列，可以再次从头开始执行
        /// </summary>
        public override void Reset()
        {
            this.LogDebug($"Reset()");
            StopAsync().Wait();
            CurrentActivityIndex = -1;
            Result = new ActivityResult(ActivityState.NotStarted);
            foreach(var activity in activities_)
            {
                activity.Reset();
            }
            //CancellationTokenSource = new CancellationTokenSource();
        }

        /// <summary>
        /// 停止执行
        /// </summary>
        /// <returns></returns>
        public override async Task<ActivityResult> StopAsync()
        {
            this.LogDebug($"Stop()");
            //CancellationTokenSource.Cancel();
            await base.StopAsync();
            if(CurrentActivity!=null)
                await CurrentActivity.StopAsync();
            return ActivityResult.Completed;
        }

        /// <summary>
        /// 是否子activity已经完成
        /// </summary>
        /// <param name="childAction"></param>
        /// <returns></returns>
        public virtual bool IsDone(TChildAction childAction)
        {
            var activity = GetActivity(childAction);
            if (activity?.Result.State == ActivityState.Completed)
                return true;
            return false;
        }

        public async Task Pause()
        {

        }

        public async Task Resume()
        {

        }




        public void test()
        {
            Task.Run(() => { });
        }
    }
}
