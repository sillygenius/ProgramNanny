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

    public enum NestWorkflowEventType
    {
        Unknown = 0,
        Nest = 1,
        Part = 2,
        Macro = 3,
    }

    /// <summary>
    /// Nest加工流程事件消息
    /// </summary>
    public class NestWorkflowEventArgs : EventArgs
    {
        public NestWorkflowEventType EventType { get; set; }
        public ActivityEvent Event { get; set; }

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

            CurrentAction = NestWorkflow.CurrentActivity?.ActionType ?? Actions.Unknown;
            NextAction = NestWorkflow.PartWorkflow.MacroWorkflow.NextAction;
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
                CurrentAction = {CurrentAction}, NextAction = {NextAction}
                """;
            return "{\n" + s + "\n}";
        }

    }
}
