using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.Workflow;
using RP.Log;


namespace Robim.Execution.ProfileCutting
{
    /// <summary>
    /// NestNestWorkflow 上下文
    /// </summary>
    public class NestContext : ActivityContext<Robim.Data.Process.Cutting.Nest>
    {
        //Robim.Data.Process 
        public NestContext(Nest data) : base(data)
        {
        }
    }
    public abstract class NestWorklowBase : ProfileCuttingWorkflowBase<NestContext, Actions, PartContext>
    {
        #region Properties
        
        Robim.Data.DumpHelper _dumpHelper = new Data.DumpHelper(@"Dump/NestWorklowBase");
        protected new Robim.Data.DumpHelper DumpHelper => _dumpHelper;

        /// <summary>
        /// 是否为模拟模式
        /// </summary>
        public bool IsSimulationMode { get; set; } = false;

        /// <summary>
        /// 设备管理器
        /// </summary>
        public virtual DeviceManager DeviceManager { get; protected set; }
        /// <summary>
        /// 执行器
        /// </summary>
        public virtual ProfileCuttingExecutor Executor { get; protected set; }

        /// <summary>
        /// 工艺客户端
        /// </summary>
        public virtual CuttingProcessClient CuttingProcessClient { get; protected set; }

        /// <summary>
        /// Nest改变事件
        /// </summary>
        public virtual event EventHandler NestChanged;

        /// <summary>
        /// 零件改变事件
        /// </summary>
        public virtual event EventHandler CurPartChanged;

        /// <summary>
        /// 宏改变事件
        /// </summary>
        public virtual event EventHandler CurMacroChanged;


        /// <summary>
        /// 请求Nest数据
        /// </summary>
        public virtual Func<string, bool, Task<Nest>> FeedNestRequest { get; set; }

        /// <summary>
        /// 当前加工的Nest
        /// </summary>
        public virtual Nest Nest { get; set; }

        /// <summary>
        /// 零件数量
        /// </summary>
        public virtual int PartCount
        {
            get
            {
                if (Nest == null)
                    return 0;
                return Nest.Parts.Count;
            }
        }


        protected int _curPartIndex = 0;
        /// <summary>
        /// 当前加工零件索引
        /// </summary>
        public virtual int CurPartIndex
        {
            get
            {
                return _curPartIndex;
            }
            set
            {
                if (value >= 0 && value < PartCount)
                {
                    //if (_curPartIndex != value)
                    {
                        _curPartIndex = value;
                        CurPartChanged?.Invoke(this, EventArgs.Empty);
                    }
                }
            }
        }

        /// <summary>
        /// 当前切割零件
        /// </summary>
        public virtual Part CurPart
        {
            get
            {
                if (Nest == null)
                    return null;
                if (PartCount <= CurPartIndex)
                    return null;
                // 加工顺序按零件顺序！ 不用倒序
                return Nest.Parts[CurPartIndex];
            }
        }

        /// <summary>
        /// 当前是否为最后一个零件
        /// </summary>
        public virtual bool IsLastPart
        {
            get
            {
                return CurPartIndex + 1 >= PartCount;
            }
        }

        /// <summary>
        /// 当前是否为第一个零件
        /// </summary>
        public virtual bool IsFirstPart
        {
            get
            {
                return CurPartIndex == 0;
            }
        }

        /// <summary>
        /// 返回需要加工的第一个零件
        /// </summary>
        public Part? FirstPart => GetFirstPart(Nest);

        /// <summary>
        /// 返回需要加工的最后一个零件
        /// </summary>
        public Part? LastPart => GetLastPart(Nest);


        /// <summary>
        /// 上一个零件
        /// </summary>
        public Part PrePart
        {
            get
            {
                if (Nest == null)
                    return null;
                if (IsFirstPart)
                    return null;
                return Nest.Parts[CurPartIndex - 1];
            }
        }

        /// <summary>
        /// 下一个零件
        /// </summary>
        public Part NextPart
        {
            get
            {
                if (Nest == null)
                    return null;
                if (IsLastPart)
                    return null;
                return Nest.Parts[CurPartIndex + 1];
            }
        }

        /// <summary>
        /// 返回需要加工的第一个宏
        /// </summary>
        public virtual Macro? FirstMacro => GetFirstMacro(Nest);

        /// <summary>
        /// 返回需要加工的最后一个宏
        /// </summary>
        public virtual Macro? LastMacro => GetLastMacro(Nest);


        protected int _curMacroIndex = 0;
        /// <summary>
        /// 当前加工零件索引
        /// </summary>
        public virtual int CurMacroIndex
        {
            get
            {
                return _curMacroIndex;
            }
            set
            {
                if (value >= 0 && value < CurPartMacroCount)
                {
                    //return;
                    if (_curMacroIndex != value)
                    {
                        _curMacroIndex = value;
                        CurMacroChanged?.Invoke(this, EventArgs.Empty);
                    }
                }
            }
        }

        /// <summary>
        /// 当前零件的宏数量
        /// </summary>
        public virtual int CurPartMacroCount
        {
            get
            {
                if (Nest == null)
                    return 0;

                return 0;
            }
        }

        /// <summary>
        /// 当前宏
        /// </summary>
        public virtual Macro? CurMacro
        {
            get
            {
                if (null == CurPart)
                    return null;
                return null;
            }
        }

        #endregion  Properties

        #region Constructor
        /// <summary>
        /// NestWorklowBase 构造函数
        /// </summary>
        public NestWorklowBase()
            : base()
        {
        }

        public virtual bool Init()
        {
            return true;
        }

        #endregion  Constructor

        public virtual void RaiseNestChanged()
        {
            if (NestChanged != null)
            {
                NestChanged(this, EventArgs.Empty);
            }
            RaiseCurPartChanged();
        }

        public virtual void RaiseCurPartChanged()
        {
            if (CurPartChanged != null)
            {
                CurPartChanged(this, EventArgs.Empty);
            }
            if(CurMacroChanged != null)
            {
                CurMacroChanged(this, EventArgs.Empty);
            }
        }


        /// <summary>
        /// 获取第一个零件
        /// </summary>
        /// <param name="nest"></param>
        /// <returns></returns>
        public virtual Part? GetFirstPart(Nest? nest)
        {
            if (nest == null || nest.Parts == null || nest.Parts.Count < 1)
            {
                return null;
            }

            // 返回第一个零件
            return nest.Parts[0];
        }


        /// <summary>
        /// 获取最后一个零件
        /// </summary>
        /// <param name="nest"></param>
        /// <returns></returns>
        public virtual Part? GetLastPart(Nest? nest)
        {
            if (nest == null || nest.Parts == null || nest.Parts.Count < 1)
            {
                return null;
            }

            // 返回最后一个零件
            return nest.Parts[nest.Parts.Count - 1];
        }

        /// <summary>
        /// 获取第一个宏
        /// </summary>
        /// <param name="nest"></param>
        /// <returns></returns>
        public virtual Macro? GetFirstMacro(Nest? nest)
        {
            // 返回第一个宏
            return GetFirstPart(nest)?.RightMacro;
        }

        /// <summary>
        /// 获取最后一个宏
        /// </summary>
        /// <param name="nest"></param>
        /// <returns></returns>
        public virtual Macro? GetLastMacro(Nest? nest)
        {
            // 返回最后一个宏
            return GetLastPart(nest)?.LeftMacro;
        }


        /// <summary>
        /// 根据型材ID获取型材信息
        /// </summary>
        /// <param name="nestId">如果id为空，则获取一个新的nest</param>
        /// <returns></returns>
        public virtual async Task<Nest?> GetNestAsync(string? nestId = null)
        {
            log.Info("喷码型材到位ProfileFeed 信号触发.");

            // 获取当前调用堆栈信息
            //var stackTrace = new System.Diagnostics.StackTrace(true);
            //this.LogDebug($"{stackTrace.ToString()}");

            if (FeedNestRequest == null)
            {
                log.Error("未设置FeedNestRequest！");
                return null;
            }
            try
            {
                var newNest = await FeedNestRequest.Invoke(nestId, true);
                if (null == newNest)
                {
                    log.Warn($"FeedNestRequest得到Nest为null！");
                }
                else
                {
                    log.Info($"FeedNestRequest得到newNest.ID={newNest.Id}");
                }
                return newNest;
            }
            catch (Exception ex)
            {
                log.Error($"获取型材信息异常:{ex.Message}，{ex.StackTrace},InnerException={ex.InnerException}");
            }

            return null;
        }
    }
}
