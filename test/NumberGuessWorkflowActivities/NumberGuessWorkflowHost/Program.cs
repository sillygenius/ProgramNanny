using System;
using System.Activities;
using System.Activities.Statements;
using System.Linq;

using NumberGuessWorkflowActivities;
using System.Threading;
using System.Collections.Generic;

namespace NumberGuessWorkflowHost
{
    internal class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("NumberGuessWorkflowHost");
            //Activity workflow1 = new Workflow1();
            //WorkflowInvoker.Invoke(workflow1);

            test2();
        }

        static void test()
        {
            AutoResetEvent syncEvent = new AutoResetEvent(false);

            WorkflowApplication wfApp =
                new WorkflowApplication(new FlowchartNumberGuessWorkflow());

            wfApp.Completed = delegate (WorkflowApplicationCompletedEventArgs e)
            {
                syncEvent.Set();
            };

            wfApp.Aborted = delegate (WorkflowApplicationAbortedEventArgs e)
            {
                Console.WriteLine(e.Reason);
                syncEvent.Set();
            };

            wfApp.OnUnhandledException = delegate (WorkflowApplicationUnhandledExceptionEventArgs e)
            {
                Console.WriteLine(e.UnhandledException.ToString());
                return UnhandledExceptionAction.Terminate;
            };

            wfApp.Run();

            syncEvent.WaitOne();
        }

        static void test2()
        {
            AutoResetEvent syncEvent = new AutoResetEvent(false);
            AutoResetEvent idleEvent = new AutoResetEvent(false);

            var inputs = new Dictionary<string, object>() { { "MaxNumber", 100 } };

            WorkflowApplication wfApp =
                new WorkflowApplication(new FlowchartNumberGuessWorkflow(), inputs);

            wfApp.Completed = delegate (WorkflowApplicationCompletedEventArgs e)
            {
                int Turns = Convert.ToInt32(e.Outputs["Turns"]);
                Console.WriteLine("Congratulations, you guessed the number in {0} turns.", Turns);

                syncEvent.Set();
            };

            wfApp.Aborted = delegate (WorkflowApplicationAbortedEventArgs e)
            {
                Console.WriteLine(e.Reason);
                syncEvent.Set();
            };

            wfApp.OnUnhandledException = delegate (WorkflowApplicationUnhandledExceptionEventArgs e)
            {
                Console.WriteLine(e.UnhandledException.ToString());
                return UnhandledExceptionAction.Terminate;
            };

            wfApp.Idle = delegate (WorkflowApplicationIdleEventArgs e)
            {
                idleEvent.Set();
            };

            wfApp.Run();

            // Loop until the workflow completes.
            WaitHandle[] handles = new WaitHandle[] { syncEvent, idleEvent };
            while (WaitHandle.WaitAny(handles) != 0)
            {
                // Gather the user input and resume the bookmark.
                bool validEntry = false;
                while (!validEntry)
                {
                    int Guess;
                    if (!Int32.TryParse(Console.ReadLine(), out Guess))
                    {
                        Console.WriteLine("Please enter an integer.");
                    }
                    else
                    {
                        validEntry = true;
                        wfApp.ResumeBookmark("EnterGuess", Guess);
                    }
                }
            }
        }

        void test3()
        {
            System.Activities.Statements.Sequence sequence = new System.Activities.Statements.Sequence();
            //sequence.Activities.Add()

            System.Activities.Statements.StateMachine stateMachine = new System.Activities.Statements.StateMachine();

            System.Activities.Statements.Flowchart flowchart = new Flowchart();

            //stateMachine.States
            System.Activities.Statements.Transition transition = new System.Activities.Statements.Transition();
            //transition.
        }
    }

}
