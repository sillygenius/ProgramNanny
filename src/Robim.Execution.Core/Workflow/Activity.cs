using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using System.IO;
using System.Runtime.CompilerServices;
using System.Diagnostics;
using Robim.Logging;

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


    public class ActivityResult : ICloneable
    {
        public ActivityState State;
        public int ErrorCode;
        public string Message;
        //public object Data;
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

        public bool IsCompleted => (this.State == ActivityState.AllCompleted || this.State == ActivityState.Completed);

        public override string ToString()
        {
            return $"{State}, ErrorCode={ErrorCode}, Message={Message}, Tags=[{string.Join(",", Tags)}]";
        }

        object ICloneable.Clone()
        {
            return Clone();
        }

        public ActivityResult Clone()
        {
            return new ActivityResult(State, ErrorCode, Message);
        }

        public static ActivityResult Completed => new ActivityResult { State = ActivityState.Completed, ErrorCode = 0 };

        public static ActivityResult Failed => new ActivityResult { State = ActivityState.Failed, ErrorCode = -1 };

        public HashSet<string> Tags => new HashSet<string>();
    }

    public class Activity : ILoggerHost
    {
        protected ILogger Logger_ = null;
        public virtual ILogger Logger
        {
            get
            {
                return Logger_;
            }
            set
            {
                Logger_ = value;
            }
        }

        /// <summary>
        /// 状态改变事件
        /// </summary>
        public event EventHandler StateChanged;

        protected CancellationTokenSource CancellationTokenSource = new CancellationTokenSource();

        protected CancellationToken CancellationToken
        {
            get
            {
                if(this.Parent == null)
                    return CancellationTokenSource.Token;
                return this.Parent.CancellationToken;
            }
        }

        ActivityContext activityContext_;
        public virtual ActivityContext Context
        {
            get { return activityContext_; }
            set { activityContext_ = value; }
        }



        //Action action_;
        Func<ActivityContext, Task<ActivityResult>> func_;
        //public Action Action
        //{
        //    get
        //    {
        //        return action_;
        //    }
        //    protected set
        //    {
        //        action_ = value;
        //    }
        //}

        public Func<ActivityContext, Task<ActivityResult>> Func
        {
            get
            {
                return func_;
            }
            protected set
            {
                func_ = value;
            }
        }

        /// <summary>
        /// 是否有效，如果为true，表示可以在序列里自动执行
        /// </summary>
        public bool Enable { get; set; } = true;

        /// <summary>
        /// 是否可以重复执行
        /// </summary>
        public bool IsRepeatable { get; set; } = true;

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

        public Activity Parent { get; set; } = null;

        private ActivityResult Result_ = null;
        public ActivityResult Result
        {
            get
            {
                if(null == Result_)
                    Result_ = new ActivityResult() { State = ActivityState.NotStarted };
                return Result_;
            }
            set
            {
                Result_ = value;
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        static string DumpDir = @"Dump\Activity";
        static string DumpErroDir = @"Dump\Activity\erro";
        static Activity()
        {
            string currentPath = AppDomain.CurrentDomain.BaseDirectory;
            DumpDir = Path.Combine(currentPath, DumpDir);
            DumpErroDir = Path.Combine(currentPath, DumpErroDir);
            if (!Directory.Exists(DumpDir))
            {
                Directory.CreateDirectory(DumpDir);
            }
            if (!Directory.Exists(DumpErroDir))
            {
                Directory.CreateDirectory(DumpErroDir);
            }
        }

        public static T Create<T>() where T : Activity, new()
        {
            T activity = new T();
            activity.Initialize();
            return activity;
        }

        internal Activity()
        {
            func_ = null;
        }

        //public Activity(Action<ActivityContext> action)
        //{
        //    func_ =  action;
        //}

        internal Activity(Func<ActivityContext, Task<ActivityResult>> func)
        {
            func_ = func;
        }

        public virtual void Initialize()
        {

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

        public static Robim.Data.Process.ActionResult ToActionResult(ActivityResult activityResult)
        {
            if (activityResult == null)
            {
                return new Data.Process.ActionResult { Ret = Data.Process.ErrorCode.Error };
            }

            return new Data.Process.ActionResult()
            {
                Ret = activityResult.IsCompleted? Data.Process.ErrorCode.Ok : Data.Process.ErrorCode.Error,
                Info = activityResult.Message
            };
        }

#if false
        protected void LogInfo(string message, params object[] args)
        {
            if (Logger != null)
            {
                StackTrace st = new StackTrace(true);
                StackFrame sf = st.GetFrame(1);
                string filePath = sf.GetFileName();
                filePath = Path.GetFileName(filePath);
                int lineNumber = sf.GetFileLineNumber();
                Logger.LogWarning($"[{filePath}:{lineNumber}]{message}", args);
            }
        }

        protected void LogWarn(string message, params object[] args)
        {
            if (Logger != null)
            {
                StackTrace st = new StackTrace(true);
                StackFrame sf = st.GetFrame(1);
                string filePath = sf.GetFileName();
                filePath = Path.GetFileName(filePath);
                int lineNumber = sf.GetFileLineNumber();
                Logger.LogWarning($"[{filePath}:{lineNumber}]{message}", args);
            }
        }

        protected void LogError(string message, params object[] args)
        {
            if (Logger != null)
            {
                StackTrace st = new StackTrace(true);
                StackFrame sf = st.GetFrame(1);
                string filePath = sf.GetFileName();
                filePath = Path.GetFileName(filePath);
                int lineNumber = sf.GetFileLineNumber();
                Logger.LogError($"[{filePath}:{lineNumber}]{message}", args);
            }
        }

        protected void LogDebug(string message, params object[] args)
        {
            if (Logger != null)
            {
                StackTrace st = new StackTrace(true);
                StackFrame sf = st.GetFrame(1);
                string filePath = sf.GetFileName();
                filePath = Path.GetFileName(filePath);
                int lineNumber = sf.GetFileLineNumber();
                Logger.LogWarning($"[{filePath}:{lineNumber}]{message}", args);
            }
        }
#endif

        public virtual async Task<ActivityResult> RunAsync()
        {
            return await RunAsync(Context);
        }

        public bool IsRunning
        {
            get
            {
                 lock (this)
                {
                    return (this.State == ActivityState.InProgress);
                }
            }
        }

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
                    //ActivityResult  activityResult = await Task.Run(() => func_(activityContext));
                    activityResult = await Task.Run(() => func_(activityContext), this.CancellationToken);
                    this.LogDebug($"执行完成{func_.Method.Name}。{activityResult}。");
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
                    this.LogError($"执行{func_}失败。{Result}。");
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
            return ActivityResult.Completed;
        }


        protected virtual async Task<bool> OnBeforeExecute(ActivityContext activityContext)
        {
            return true;
        }

        protected virtual async Task<bool> OnAfterExecute(ActivityContext activityContext)
        {
            return true;
        }

        protected virtual async Task<bool> OnStop(ActivityContext activityContext)
        {
            return true;
        }

        public virtual void Reset()
        {
            StopAsync().Wait();
            //CancellationTokenSource = new CancellationTokenSource();
            Result = null;
        }


        protected static string GetDumpFilePath(string fileName, bool addTimePostfix = false, string dumpDir = "")
        {
            if (string.IsNullOrEmpty(dumpDir))
                dumpDir = DumpDir;
            string currentPath = AppDomain.CurrentDomain.BaseDirectory;
            string prefix = "";
            string postfix = "";
            if (addTimePostfix)
            {
                postfix = "_" + DateTime.Now.ToString("yyMMdd_HHmmss");
            }
            string ext = Path.GetExtension(fileName);
            string name = Path.GetFileNameWithoutExtension(fileName);
            return Path.Combine(dumpDir, prefix + name + postfix + ext);
        }

        protected static void DumpMsg<T>(Google.Protobuf.IMessage<T> msg, string fileName, bool addTimePostfix = false) where T : class, IMessage<T>, new()
        {
            string filePathName = GetDumpFilePath(fileName, addTimePostfix);
            Robim.Data.Utility.ToJsonFile<T>(msg, filePathName, true);
        }

        protected static void DumpErrorMsg<T>(Google.Protobuf.IMessage<T> msg, string fileName, bool addTimePostfix = false) where T : class, IMessage<T>, new()
        {
            string filePathName = GetDumpFilePath(fileName, addTimePostfix, DumpErroDir);
            Robim.Data.Utility.ToJsonFile<T>(msg, filePathName, true);
        }
    }
}
