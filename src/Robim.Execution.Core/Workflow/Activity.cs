using Google.Protobuf;
using Microsoft.Extensions.Logging;
using RP.Log;
//using ILogger = Microsoft.Extensions.Logging.ILogger;
//using Robim.Logging;

using ILogger = RP.Log.ILogger;

namespace Robim.Execution.Workflow
{
    /// <summary>
    /// Activity的状态
    /// </summary>
    [Flags]
    public enum ActivityState
    {
        // 表示动作状态未知
        Unknown = 0x00,
        // 表示动作尚未开始
        NotStarted = 0x01,
        // 表示动作正在进行中
        InProgress = 0x02,
        // 表示动作已经暂停
        Paused = 0x03,
        // 表示动作已完成
        Completed = 0x04,
        // 表示所有动作都已完成（包含所有子活动)
        AllCompleted = 0x05,
        // 表示执行中被停止
        Stoped = 0x06,
        // 表示动作失败
        Failed = 0x80,
        // 未实现
        NotImplement = 0x81
    }

    /// <summary>
    /// Activity变化事件
    /// </summary>
    [Flags]
    public enum ActivityEvent
    {
        // 表示未知事件
        Unknown = 0x00,
        // 初始化完成
        Initialized = 0x01,
        // 表示动作已经开始
        Started = 0x02,
        // 表示动作已经停止
        Stoped = 0x03,
        // 表示动作已经暂停
        Paused = 0x04,
        // 表示动作已经从暂停恢复执行
        Resumed = 0x05,
        // 表示动作已完成
        Completed = 0x06,
        // 表示所有动作都已完成（包含所有子活动)
        AllCompleted = 0x07,
        // 表示动作失败
        Failed = 0x80,
    }


    /// <summary>
    /// Activity执行结果
    /// </summary>
    public class ActivityResult : ICloneable
    {
        public ActivityState State;
        public int ErrorCode;
        public string Message;
        //public object Data;

        #region Constructor
        public ActivityResult()
            : this(ActivityState.Unknown, 0, "")
        {
        }

        public ActivityResult(ActivityState state)
        : this(state, 0, "")
        {
        }

        public ActivityResult(ActivityState state, string message)
            : this(state, 0, message)
        {
        }

        public ActivityResult(string message)
            : this(ActivityState.Failed, 0, message)
        {
        }

        public ActivityResult(ActivityState state, int errorCode, string message)
        {
            State = state; ErrorCode = errorCode; Message = message;
        }
        #endregion  Constructor

        #region Properties
        /// <summary>
        /// 是否是已经完成的状态
        /// </summary>
        public bool IsCompleted => (this.State == ActivityState.AllCompleted || this.State == ActivityState.Completed);

        /// <summary>
        /// 获取一个完成状态的ActivityResult对象
        /// </summary>
        public static ActivityResult Completed => new ActivityResult { State = ActivityState.Completed, ErrorCode = 0 };

        /// <summary>
        /// 获取一个失败状态的ActivityResult对象
        /// </summary>
        public static ActivityResult Failed => new ActivityResult { State = ActivityState.Failed, ErrorCode = -1 };

        /// <summary>
        /// 状态支持Tag标签
        /// </summary>
        public HashSet<string> Tags => _tags;
        private readonly HashSet<string> _tags = new HashSet<string>();

        #endregion Properties

        #region Methods
        /// <summary>Returns a string that represents the current object.</summary>
        /// <returns>A string that represents the current object.</returns>
        public override string ToString()
        {
            string str = $"{State}, ErrorCode={ErrorCode}";
            if(!string.IsNullOrEmpty(Message))
            {
                str += $", Message={Message}";
            }
            if(Tags.Count>0)
            {
                str += $", Tags=[{string.Join(",", Tags)}]";
            }
            return str;
        }

        /// <summary>
        /// Clone接口实现
        /// </summary>
        /// <returns>复制一份对象</returns>

        object ICloneable.Clone()
        {
            return Clone();
        }

        /// <summary>
        /// 复制一份对象
        /// </summary>
        /// <returns>复制一份对象</returns>
        public ActivityResult Clone()
        {
            return new ActivityResult(State, ErrorCode, Message);
        }
        #endregion Methods
    }


    /// <summary>
    /// Activity为所以执行单位的基类
    /// </summary>
    public class Activity : ILoggerHost
    {
        #region Properties
        /// <summary>
        /// ILogger接口的实现
        /// </summary>
        public virtual ILogger Logger
        {
            get
            {
                return _logger;
            }
            set
            {
                _logger = value;
            }
        }
        protected ILogger _logger = RP.Log.LogManager.GetLogger<Activity>();

        /// <summary>
        /// 状态改变事件
        /// </summary>
        public event EventHandler? StateChanged;

        /// <summary>
        /// 获取相关CancellationToken结构对象
        /// </summary>
        protected CancellationToken CancellationToken
        {
            get
            {
                if(this.Parent == null)
                    return CancellationTokenSource.Token;
                return this.Parent.CancellationToken;
            }
        }
        protected CancellationTokenSource CancellationTokenSource = new CancellationTokenSource();

        /// <summary>
        /// Activity内置默认上下文
        /// </summary>
        public virtual ActivityContext Context
        {
            get
            {
                if (null == _activityContext)
                    _activityContext = new ActivityContext();
                return _activityContext; 
            }
            set { _activityContext = value; }
        }
        ActivityContext? _activityContext;


        /// <summary>
        /// Activity执行体，参数是ActivityContext，结果是ActivityResult
        /// </summary>
        public Func<ActivityContext, Task<ActivityResult>> Func
        {
            get
            {
                return _func;
            }
            protected set
            {
                _func = value;
            }
        }
        Func<ActivityContext, Task<ActivityResult>>? _func;

        /// <summary>
        /// 是否有效，如果为true，表示可以在序列里自动执行
        /// </summary>
        public bool Enable { get; set; } = true;

        /// <summary>
        /// 是否可以重复执行
        /// </summary>
        public bool IsRepeatable { get; set; } = true;

        /// <summary>
        /// Activity当前状态
        /// </summary>
        public ActivityState State
        {
            get
            {
                return Result.State;
            }
            set
            {
                bool isChanged = (Result.State == value);
                Result.State = value;
                if (isChanged)
                {
                    StateChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// 父Activity
        /// </summary>
        public Activity Parent { get; set; } = null;

        /// <summary>
        /// Activity执行结果
        /// </summary>
        public ActivityResult Result
        {
            get
            {
                if(null == _result)
                    _result = new ActivityResult() { State = ActivityState.NotStarted };
                return _result;
            }
            set
            {
                _result = value;
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        private ActivityResult? _result = null;

        /// <summary>
        /// DumpHelper对象，用于统一的Dump输出
        /// </summary>
        public static Robim.Data.DumpHelper DumpHelper => _dumpHelper;
        static Robim.Data.DumpHelper _dumpHelper = new Data.DumpHelper(@"Dump\Activity");

        /// <summary>
        /// 返回是否正在运行
        /// </summary>
        public virtual bool IsRunning
        {
            get
            {
                lock (this)
                {
                    return (this.State == ActivityState.InProgress);
                }
            }
        }

        #endregion Properties

        #region Constructor
        static Activity()
        {
        }

        /// <summary>
        /// 使用Create而不是new来创建Activity，可以在创建后执行Initialize
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <returns></returns>
        public static T Create<T>() where T : Activity, new()
        {
            T activity = new T();
            activity.Initialize();
            return activity;
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        internal Activity()
        {
            _func = null;
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="func"></param>
        internal Activity(Func<ActivityContext, Task<ActivityResult>> func)
        {
            _func = func;
        }

        /// <summary>
        /// 初始化函数，由Create后自动调用
        /// </summary>
        public virtual void Initialize()
        {
        }

        /// <summary>
        /// 创建Activity并设置执行函数
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="func"></param>
        /// <returns></returns>
        public static T Create<T>(Func<ActivityContext, Task<ActivityResult>> func) where T : Activity, new()
        {
            T activity = new T();
            activity.Func = func;
            activity.Initialize();
            return activity;
        }

        #endregion Constructor

        #region 异步方法
        /// <summary>
        /// 使用默认上下文异步执行
        /// </summary>
        /// <returns></returns>
        public virtual async Task<ActivityResult> RunAsync()
        {
            return await RunAsync(Context);
        }

        /// <summary>
        /// 异步执行，使用自定义上下文异步执行
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        public virtual async Task<ActivityResult> RunAsync(ActivityContext activityContext)
        {
            this.LogDebug("Start RunAsync");
            //ActivityResult activityResult;
            try
            {
                // 检查是否正在执行，如果执行则返回错误
                lock (this)
                {
                    if (this.State == ActivityState.InProgress)
                    {
                        this.LogWarn($"RunAsync Faild. The Activity is in progress.");
                        return new ActivityResult(ActivityState.Failed, "");
                    }
                    State = ActivityState.InProgress;
                }

                if ((CancellationToken.IsCancellationRequested))
                {
                    CancellationTokenSource = new CancellationTokenSource();
                }

                // 开始执行


                if (!await OnBeforeExecute(activityContext))
                {
                    State = ActivityState.Failed;
                    Result =  new ActivityResult(State, "OnBeforeExecute Error.");
                    return Result;
                }

                ActivityResult activityResult = null;
                try
                {
                    //ActivityResult  activityResult = await Task.Run(() => _func(activityContext));
                    activityResult = await Task.Run(() => _func(activityContext), this.CancellationToken);
                    this.LogDebug($"执行完成{_func.Method.Name}。{activityResult}。");
                } catch (Exception ex)
                {
                    this.LogError($"Execute Error., {ex.Message + ex.InnerException?.Message}.{ex.StackTrace}");
                    activityResult = new ActivityResult(ActivityState.Failed, $"{ex.Message + ex.InnerException?.Message}");
                }

                //State = ActivityState.Completed;
                if (null == activityResult)
                    activityResult = new ActivityResult(ActivityState.Failed, "Return null.");

                Result = activityResult.Clone();

                // 执行失败,不进行OnAfterExecute
                if (Result.State != ActivityState.Completed)
                {
                    this.LogError($"执行{_func}失败。{Result}。");
                }
                else
                {
                    if (!await OnAfterExecute(activityContext))
                    {
                        State = ActivityState.Failed;
                        Result = new ActivityResult(State, "OnAfterExecute Error.");
                    }
                }
            }
            catch (Exception ex)
            {
                State = ActivityState.Failed;
                Result = new ActivityResult(State, ex.Message);
                return Result;
            }
            finally
            {
                // 结束执行
                await OnStop(activityContext);
            }

            //activityResult = new ActivityResult(State);
            this.LogDebug("End RunAsync");
            return Result;
        }

        /// <summary>
        /// 停止执行
        /// </summary>
        /// <returns></returns>
        public virtual async Task<ActivityResult> StopAsync()
        {
            //this.LogDebug($"[{GetType().Name}]Activity.StopAsync()");
            CancellationTokenSource.Cancel();
            return await Task.FromResult(ActivityResult.Completed);
        }

        /// <summary>
        /// 执行前调用，返回失败则阻止继续执行
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<bool> OnBeforeExecute(ActivityContext activityContext)
        {
            return await Task.FromResult(true);
        }

        /// <summary>
        /// 执行后调用，返回失败会导致Activy执行结果返回错误
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<bool> OnAfterExecute(ActivityContext activityContext)
        {
            return await Task.FromResult(true);
        }

        /// <summary>
        /// 调用Stop后执行
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        protected virtual async Task<bool> OnStop(ActivityContext activityContext)
        {
            return await Task.FromResult(true);
        }

        /// <summary>
        /// 异步复位，如果运行则会先停止
        /// </summary>
        public virtual async Task ResetAsync()
        {
            await StopAsync();
            //CancellationTokenSource = new CancellationTokenSource();
            Result = null;
        }

        #endregion 异步方法


        #region 同步方法

        /// <summary>
        /// 同步执行，使用自定义上下步执行
        /// </summary>
        /// <param name="activityContext"></param>
        /// <returns></returns>
        public virtual ActivityResult Run(ActivityContext activityContext)
        {
            return RunAsync(activityContext).Result;
        }

        /// <summary>
        /// 使用默认参数同步执行
        /// </summary>
        /// <returns>执行结果</returns>
        public virtual ActivityResult Run()
        {
            return RunAsync().Result;
        }

        /// <summary>
        /// 停止执行
        /// </summary>
        /// <returns></returns>
        public virtual ActivityResult Stop()
        {
            return StopAsync().Result;
        }

        /// <summary>
        /// 复位，如果运行则会先停止
        /// </summary>
        public virtual void Reset()
        {
            ResetAsync().Wait();
        }

        #endregion 同步方法

        #region Methods
        /// <summary>
        /// DumpMsg到文件
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="msg"></param>
        /// <param name="fileName"></param>
        /// <param name="addTimePostfix"></param>
        protected static void DumpMsg<T>(Google.Protobuf.IMessage<T> msg, string fileName, bool addTimePostfix = false) where T : class, IMessage<T>, new()
        {
            DumpHelper.DumpMsg(msg, fileName, addTimePostfix);
        }

        /// <summary>
        /// Dump Erro Msg 到文件
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="msg"></param>
        /// <param name="fileName"></param>
        /// <param name="addTimePostfix"></param>
        protected static void DumpErrorMsg<T>(Google.Protobuf.IMessage<T> msg, string fileName, bool addTimePostfix = false) where T : class, IMessage<T>, new()
        {
            DumpHelper.DumpErrorMsg(msg, fileName, addTimePostfix);
        }

        /// <summary>
        /// 把Process的执行结果转成ActivityResult
        /// </summary>
        /// <param name="actionResult"></param>
        /// <returns></returns>
        public static ActivityResult ToActivityResult(Robim.Data.Process.ActionResult actionResult)
        {
            if (actionResult == null)
            {
                return ActivityResult.Failed;
            }

            return new ActivityResult()
            {
                State = actionResult.Ret == Data.Process.ErrorCode.Ok ? ActivityState.Completed : ActivityState.Failed,
                ErrorCode = (int)actionResult.Ret,
                Message = actionResult.Info,
            };
        }

        /// <summary>
        /// 把ActivityResult结果转成Robim.Data.Process.ActionResult
        /// </summary>
        /// <param name="activityResult"></param>
        /// <returns></returns>
        public static Robim.Data.Process.ActionResult ToActionResult(ActivityResult activityResult)
        {
            if (activityResult == null)
            {
                return new Data.Process.ActionResult { Ret = Data.Process.ErrorCode.Error };
            }

            return new Data.Process.ActionResult()
            {
                Ret = activityResult.IsCompleted ? Data.Process.ErrorCode.Ok : Data.Process.ErrorCode.Error,
                Info = activityResult.Message
            };
        }
        #endregion Methods
    }
}
