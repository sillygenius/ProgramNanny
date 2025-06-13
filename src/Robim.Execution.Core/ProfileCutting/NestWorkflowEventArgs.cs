using Robim.Data.Process.Cutting;
using Robim.Execution.ProfileCutting;
using Robim.Execution.Workflow;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.ProfileCutting
{
    /// <summary>
    /// Represents the method that handles a NestWorkflow event.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    public delegate void NestWorkflowEventHandler(object? sender, NestWorkflowEventArgs e);

    [Flags]
    public enum NestWorkflowEventType
    {
        Unknown = 0,
        Nest = 1,               // Nest加工
        Part = 2,               // 零件加工
        Macro = 3,              // 宏加工
        ProductionLine = 0x80,  // 产线加工,如果带上这个标志，使用ProductionLineEvent，否则使用ActivityEvent
    }

    /// <summary>
    /// 产线加工时间，结合NestWorkflowEventType使用，表示Nest或者Part,Macro的加工节拍
    /// </summary>
    public enum ProductionLineEvent : int
    {
        Unknown = 0,

        StartLoadingGrabbing = 1, // 上料抓取开始
        EndLoadingGrabbing = 2,  // 上料抓取结束

        StartLoading = 3,      // 开始上料
        EndLoading = 4,        // 结束上料

        StartSpray = 5,        // 喷码开始
        EndSpray = 6,          // 喷码结束

        StartCutting = 7,      // 切割开始
        EndCutting = 8,        // 切割结束

        StartUnloading = 9,    // 下料开始
        EndUnloading = 10,     // 下料结束

        StartUnloadingGrabbing = 11,        // 下料抓取开始
        EndUnloadingGrabbing = 12           // 下料抓取结束
    }

    /// <summary>
    /// Nest加工流程事件消息
    /// </summary>
    public class NestWorkflowEventArgs : EventArgs
    {
        public NestWorkflowEventType EventType { get; set; }
        public ActivityEvent Event { get; set; }
        public ProductionLineEvent LineEvent { get; set; }

        public NestWorkflow NestWorkflow { get; protected set; }
        public Nest Nest { get; protected set; }
        public string NestId { get; set; }
        public string PartId { get; set; }
        
        public string MacroId { get; set; }

        public int PartIndex { get; set; }

        public int MacroIndex { get; set; }

        public ActivityResult NestResult { get; set; }

        public ActivityResult PartResult { get; set; }

        public ActivityResult MacroResult { get; set; }

        public ActivityResult MacroSubResult { get; set; }

        public Actions CurrentAction { get; set; }

        public Actions NextAction { get; set; }


        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="nestWorkflow"></param>
        public NestWorkflowEventArgs(NestWorkflow nestWorkflow, NestWorkflowEventType eventType, ActivityEvent activityEvent)
        {
            this.EventType = eventType;
            this.Event = activityEvent;

            NestWorkflow = nestWorkflow;
            Nest = nestWorkflow.Nest;

            NestId = NestWorkflow.Nest?.Id;
            PartId = NestWorkflow.CurPart?.Id;
//            MacroId = NestWorkflow.CurMacro?.Id;
            MacroId = NestWorkflow.PartWorkflow.CurMacro?.Id;

            PartIndex = NestWorkflow.CurPartIndex;
            MacroIndex = NestWorkflow.PartWorkflow.CurMacroIndex;

            NestResult = NestWorkflow.Result.Clone();
            PartResult = NestWorkflow.PartWorkflow.Result.Clone();
            MacroResult = NestWorkflow.PartWorkflow.MacroWorkflow.Result.Clone();
            MacroSubResult = NestWorkflow.PartWorkflow.MacroWorkflow.SubResult.Clone();

            // 对状态做一些校验修正
            ActivityState? expectState = null;
            switch (activityEvent)
            {
                case ActivityEvent.Started:
                    expectState = ActivityState.InProgress;
                    break;
                case ActivityEvent.AllCompleted:
                    expectState = ActivityState.AllCompleted;
                    break;
                default:
                    break;
            }
            switch (eventType)
            {
                case NestWorkflowEventType.Nest:
                    if (expectState != null) NestResult.State = expectState.Value;
                    break;
                case NestWorkflowEventType.Part:
                    if (expectState != null) PartResult.State = expectState.Value;
                    break;
                case NestWorkflowEventType.Macro:
                    if (expectState != null) MacroResult.State = expectState.Value;
                    break;
                default:
                    break;
            }

            CurrentAction = NestWorkflow.CurrentActivity?.ActionType ?? Actions.Unknown;
            NextAction = NestWorkflow.PartWorkflow.MacroWorkflow.NextAction;
        }

        public NestWorkflowEventArgs(NestWorkflow nestWorkflow, NestWorkflowEventType eventType, ProductionLineEvent lineEvent)
            : this(nestWorkflow, eventType, ActivityEvent.Unknown)
        {
            this.LineEvent = lineEvent;
        }

        public NestWorkflowEventArgs(Nest nest, NestWorkflowEventType eventType, ActivityEvent activityEvent)
        {
            this.EventType = eventType;
            this.Event = activityEvent;

            NestWorkflow = null;
            Nest = nest;

            NestId = nest?.Id;
        }
        public NestWorkflowEventArgs(Nest nest, NestWorkflowEventType eventType, ProductionLineEvent lineEvent)
            : this(nest, eventType, ActivityEvent.Unknown)
        {
            this.LineEvent = lineEvent;
        }


        public override string ToString()
        {
            string s = $"""
                EventType={EventType}, Event = {Event},
                NestId={NestId},
                PartId={PartId},
                MacroId={MacroId},
                [{PartIndex}, {MacroIndex}],
                NestResult={NestResult},
                PartResult={PartResult},
                MacroResult={MacroResult},
                LineEvent = {LineEvent},
                CurrentAction = {CurrentAction}, NextAction = {NextAction}
                """;
            return "{\n" + s + "\n}";
        }

    }
}
