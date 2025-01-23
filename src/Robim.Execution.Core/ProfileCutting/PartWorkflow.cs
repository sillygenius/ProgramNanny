using Google.Protobuf.WellKnownTypes;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using System.IO;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Robim.Logging;

namespace Robim.Execution.ProfileCutting
{
    /// <summary>
    /// NestNestWorkflow 上下文
    /// </summary>
    public class PartContext : ActivityContext<Robim.Data.Process.Cutting.Part>
    {
        //Robim.Data.Process 
        public PartContext(Robim.Data.Process.Cutting.Part data) : base(data)
        {
        }

        public ProfileCuttingExecutor Executor { get; set; }

        public Robim.Process.Cutting.ICuttingService ICuttingService { get; set; }
        public Robim.Process.Cutting.IPointLaserAdjustment IPointLaserAdjustment { get; set; }

        //public Nest Nest { get; set; }
    }

    /// <summary>
    /// Nest加工流程
    /// </summary>
    public class PartWorkflow : Robim.Execution.Workflow.Sequence<PartContext, Actions, MacroContext>
    {
        #region Properties

        /// <summary>
        /// Nest工作流配置文件
        /// </summary>
        public Robim.Data.Process.Cutting.WorkflowConfig Config { get; protected set; }

        /// <summary>
        /// 宏处理子流程
        /// </summary>
        public MacroWorkflow MacroWorkflow { get; protected set; }
        public NestWorkflow NestWorkflow { get; protected set; }

        /// <summary>
        /// 零件改变事件
        /// </summary>
        public event EventHandler PartChanged;
        /// <summary>
        /// 宏改变事件
        /// </summary>
        public event EventHandler CurMacroChanged;
        /// <summary>
        /// 工作流状态改变事件
        /// </summary>
        public event NestWorkflowEventHandler PartWorkflowStateChanged;


        /// <summary>
        /// 重载Logger，统一和MacroWorkflow用同一个Logger
        /// </summary>
        public override ILogger Logger
        {
            get
            {
                return _logger;
            }
            set
            {
                _logger = value;
                if(MacroWorkflow != null)
                    MacroWorkflow.Logger = value;
            }
        }

        /// <summary>
        /// 当前加工的Nest
        /// </summary>
        public Part Part
        {
            get
            {
                return ((PartContext)Context).Data;
            }
            set
            {
                var newPart = value;

                ((PartContext)Context).Data = newPart;

                PartChanged?.Invoke(this, EventArgs.Empty);
                CurMacroIndex = 0;
                State = ActivityState.NotStarted;
                //MacroWorkflow.Macro = FirstMacro;
                //((MacroContext)MacroWorkflow.Context).Nest = newNest;
                //((MacroContext)MacroWorkflow.Context).Part = newPart;
                this.LogDebug($"New Part[{NestWorkflow.CurPartIndex}](id={Part?.Id}) data has been set.");
                // 触发NestWorkflowStateChanged事件
                //PartWorkflowStateChanged?.Invoke(this, new NestWorkflowEventArgs(this));
            }
        }

        int macroIndex_ = 0;
        /// <summary>
        /// 当前加工宏索引
        /// </summary>
        public int CurMacroIndex
        {
            get
            {
                return macroIndex_;
            }
            set
            {
                if (value >= 0 && value < MacroCount)
                {
                    macroIndex_ = value;
                    MacroWorkflow.Macro = CurMacro;
                    CurMacroChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }


        /// <summary>
        /// 当前零件的宏数量
        /// </summary>
        public int MacroCount
        {
            get
            {
                if(null == Part)
                    return 0;
                return Part.MidMacros.Count + 2;
            }
        }

        /// <summary>
        /// 当前切割宏
        /// </summary>
        public Macro CurMacro
        {
            get
            {
                if (null == Part)
                    return null;

                return GetMacro(CurMacroIndex);
            }
        }


        /// <summary>
        /// 当前是否为零件中的最后一个宏
        /// </summary>
        public bool IsLastMacro
        {
            get
            {
                return CurMacroIndex + 1 >= MacroCount;
            }
        }

        /// <summary>
        /// 当前是否为零件中的第一个宏
        /// </summary>
        public bool IsFirstMacro
        {
            get
            {
                return CurMacroIndex == 0;
            }
        }

        /// <summary>
        /// 第一个宏
        /// </summary>
        public Macro FirstMacro
        {
            get
            {
                return GetMacro(0);
            }
        }



        /// <summary>
        /// 获取第index个宏，base 0
        /// </summary>
        /// <param name="index">宏索引 base 0 </param>
        /// <param name="rightToLeft">true为从右到左，false为从左到右</param>
        /// <returns></returns>
        public Macro GetMacro(int index, bool rightToLeft = true)
        {
            if (index < 0 || index >= MacroCount)
                return null;

            if (rightToLeft)
            {
                if (0 == index)
                    return Part.RightMacro;
                else if (MacroCount == index + 1)
                    return Part.LeftMacro;
                else
                    return Part.MidMacros.OrderByDescending(x => x.OriginDistance).ElementAt(index - 1);
            }
            else
            {
                if (0 == index)
                    return Part.LeftMacro;
                else if (MacroCount == index + 1)
                    return Part.RightMacro;
                else
                    return Part.MidMacros.OrderBy(x => x.OriginDistance).ElementAt(index - 1);
            }
        }

        /// <summary>
        /// 在Part范围内的上一个宏，没有上一个则返回null
        /// </summary>
        public Macro PreMacro
        {
            get
            {
                if (IsFirstMacro)
                    return null;
                return GetMacro(CurMacroIndex - 1);
            }
        }

        /// <summary>
        /// 在Part范围内的下一个宏，没有则返回null
        /// </summary>
        public Macro NextMacro
        {
            get
            {
                if (IsLastMacro)
                    return null;
                return GetMacro(CurMacroIndex + 1);
            }
        }

        #endregion  Properties


        #region Constructor

        /// <summary>
        /// PartWorkflow 构造函数
        /// </summary>
        //internal PartWorkflow()
        //    : this(new PartContext(null), null)
        //{

        //}
        internal PartWorkflow(PartContext partContext, NestWorkflow nestWorkflow)
            : base()
        {
            this.NestWorkflow = nestWorkflow;
            Config = new WorkflowConfig();

            Context = partContext;
            var macroContext = new MacroContext((Macro)null)
            {
                Executor = partContext.Executor,
                ICuttingService = partContext.ICuttingService,
                IPointLaserAdjustment = partContext.IPointLaserAdjustment,
                //Nest = partContext.Nest,
            };
            ChildContext = macroContext;
        }




        public void Init()
        {
            //string nsRoot = "Robim.Execution.ProfileCutting.";
            //nsRoot += NestWorkflow.Config.ProjectNamespace + ".";
            //string macroWfTypeName = nsRoot + "MacroWorkflow";
            //System.Type typeMacroWf = System.Type.GetType(macroWfTypeName);
            //if (null == typeMacroWf)
            //{
            //    this.LogError($"G了找不到{macroWfTypeName}， 无法继续。");
            //}
            //object[] args = { ChildContext, this };
            //var macroWorkflow = (MacroWorkflow)Activator.CreateInstance(typeMacroWf, args);
            var macroWorkflow = NestWorkflow.CreateObjByProjectNamespace<MacroWorkflow>(true, ChildContext, this);
            if(null == macroWorkflow)
            {
                this.LogError($"创建{NestWorkflow.Config.ProjectNamespace}.{typeof(MacroWorkflow)}失败， 无法继续。");
                return;
            }
            macroWorkflow.Initialize();
            this.MacroWorkflow = macroWorkflow; //new MacroWorkflow(macroContext, this);
            //this.LogInfo($"创建{macroWfTypeName}完成。");

            MacroWorkflow.Logger = Logger;
            MacroWorkflow.StateChanged += MacroWorkflow_StateChanged;
        }
        #endregion  Constructor

        #region EventHandler
        private void MacroWorkflow_StateChanged(object sender, EventArgs e)
        {


        }
        #endregion EventHandler

        #region Execution
        /// <summary>
        /// 执行下一个任务
        /// </summary>
        /// <returns></returns>
        public override async Task<ActivityResult> NextAsync()
        {
            ActivityResult ar = null;

            try
            {


                //if (!OnBeforeExecute(Context))
                //{
                //    Result = new ActivityResult(ActivityState.Failed, $"OnBeforeExecute Failed.");
                //    return Result;
                //}

                // 先执行当前的宏加工
                // 如果这个宏都完成了则切到下一个
                if (MacroWorkflow.Macro == null)
                {
                    MacroWorkflow.Macro = CurMacro;
                }
                State = ActivityState.InProgress;


                // 如果当前宏还没有加工完成，则继续加工当前宏
                if (MacroWorkflow.State != ActivityState.AllCompleted)// || MacroWorkflow.State == ActivityState.NotStarted)
                {
                    ar = await MacroWorkflow.NextAsync();
                    SubResult = ar;
                    if (MacroWorkflow.State == ActivityState.AllCompleted && IsLastMacro)
                    {
                        State = ActivityState.AllCompleted;
                        return ar;
                    }
                    else
                    {
                        State = ActivityState.Paused;
                        return ar;
                    }
                }


                // 切下一个
                bool hasNext = false;
                if (CurMacroIndex + 1 < MacroCount)
                {
                    CurMacroIndex++;
                    hasNext = true;
                }
                // 如果所有的part和macro都执行完了，则返回AllCompleted
                else
                {
                    Result = new ActivityResult(ActivityState.AllCompleted);
                    return Result;
                }

                if (hasNext)
                {
                    //MacroWorkflow.Macro = CurMacro;
                    ar = await MacroWorkflow.NextAsync();
                    SubResult = ar;
                    if (MacroWorkflow.State == ActivityState.AllCompleted && IsLastMacro)
                    {
                        State = ActivityState.AllCompleted;
                    }
                    else
                    {
                        State = ActivityState.Paused;
                    }
                    return ar;
                }

            }
            catch (Exception ex)
            {
                this.LogError($"Exception:{ex.Message}");
            }
            finally
            {
                if(State == ActivityState.AllCompleted)
                {
                    if (!await OnAfterExecute(Context))
                    {
                        Result = new ActivityResult(ActivityState.Failed, $"OnBeforeExecute Failed.");
                    }
                }
            }
            return new ActivityResult(ActivityState.Failed);
            //return await base.NextAsync();
        }

        public override void Reset()
        {
            base.Reset();
            MacroWorkflow.Reset();
            CurMacroIndex = 0;
        }
        #endregion  Execution

    }
}
