using log4net;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using Robim.Data;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.ProfileCutting;
using Robim.Execution.Workflow;
using Robim.Logging;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using System.Windows.Interop;
using Button = System.Windows.Controls.Button;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using RDP = Robim.Data.Process;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using TextBox = System.Windows.Controls.TextBox;


namespace Robim.Execution.Test
{
    /// <summary>
    /// Interaction logic for DebugWindow.xaml
    /// </summary>
    public partial class DebugWindow : Window
    {
        [DllImport("kernel32.dll")]
        private static extern bool AllocConsole();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetConsoleWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool EnumWindows(EnumWindowsProc enumFunc, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int processId);

        // 定义GetConsoleTitle函数
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern uint GetConsoleTitle(StringBuilder lpConsoleTitle, uint nSize);

        // 定义SetConsoleTitle函数
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SetConsoleTitle(string lpConsoleTitle);

        [DllImport("user32.dll")]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
        
        [DllImport("kernel32.dll")]
        public static extern uint GetLastError();

        // Delegate to define the callback function for EnumWindows
        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        // ShowWindow function declaration
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        // SetForegroundWindow函数
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr hWnd);


        // PostMessage函数
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        // 定义WM_SETFOREGROUND消息
        private const uint WM_SETFOREGROUND = 0x0030;

        // Constants for ShowWindow
        public const int SW_HIDE = 0;
        public const int SW_SHOWNORMAL = 1;
        public const int SW_SHOWMINIMIZED = 2;
        public const int SW_SHOWMAXIMIZED = 3;
        public const int SW_SHOWNOACTIVATE = 4;
        public const int SW_RESTORE = 9;
        public const int SW_SHOWDEFAULT = 10;


        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_WINDOWEDGE = 0x00000100;
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_THICKFRAME = 0x00040000;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOREDRAW = 0x0008;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;


        static IntPtr FindConsoleWnd(int targetProcessId)
        {
            // 要查询的进程ID
            //int targetProcessId = System.Diagnostics.Process.GetCurrentProcess().Id;

            // 存储找到的Windows Terminal窗口
            List<IntPtr> terminalWindows = new List<IntPtr>();

            // 枚举所有顶层窗口
            EnumWindows((hWnd, _) =>
            {
                // 获取窗口的进程ID
                GetWindowThreadProcessId(hWnd, out int processId);

                // 检查进程ID是否匹配
                if (processId == (uint)targetProcessId)
                {
                    // 检查窗口是否是Windows Terminal
                    if (IsTerminalWindow(hWnd))
                    {
                        terminalWindows.Add(hWnd);
                    }
                }
                return true; // 继续枚举
            }, IntPtr.Zero);

            // 输出找到的Windows Terminal窗口
            foreach (var windowHandle in terminalWindows)
            {
                Console.WriteLine($"找到Windows Terminal窗口的句柄: {windowHandle}");
            }

            if (terminalWindows.Count > 0)
                return terminalWindows[0];

            return 0;
        }


        // 辅助函数，用于检查窗口是否是Windows Terminal
        static bool IsTerminalWindow(IntPtr hWnd)
        {
            // 获取窗口的类名
            const int classNameSize = 256;
            StringBuilder className = new StringBuilder(classNameSize);

            // P/Invoke declaration for GetClassName function
            [DllImport("user32.dll", SetLastError = true)]
            static extern int GetClassName(IntPtr hWnd, StringBuilder className, int classNameSize);

            GetClassName(hWnd, className, classNameSize);

            Console.WriteLine($"className= {className}");
            // 检查类名是否匹配"WindowsTerminal"
            return className.ToString().Equals("PseudoConsoleWindow", StringComparison.OrdinalIgnoreCase);
        }

        IntPtr ConsoleHWnd = IntPtr.Zero;

        public string ConsoleTitle { get; set; } = @"Robim Debug Toooools";
        const string FindMagicTitle = @"<Guid(""F6FC188E-FEC2-4A88-861C-3708DE745241"")>";
        IntPtr GetConsoleHWnd()
        {
            var consoleHWnd = GetConsoleWindow();
            this.LogDebug($"GetConsoleWindow()={consoleHWnd}");
            uint errorCode = 0;
            bool bret = ShowWindow(consoleHWnd, SW_SHOWNORMAL);
            //if (!bret)
            {
                errorCode = GetLastError();
                //Console.WriteLine($"ShowWindow ErrorCode = {errorCode}");


                StringBuilder buffer = new StringBuilder(256);
                GetConsoleTitle(buffer, 256);
                //string consoleTitle = ConsoleTitle;
                string consoleTitle = FindMagicTitle;
                SetConsoleTitle(consoleTitle);
                IntPtr consoleHandle2 = FindWindow(null, consoleTitle);
                SetConsoleTitle(buffer.ToString());
                if (consoleHandle2 != IntPtr.Zero)
                    consoleHWnd = consoleHandle2;
            }

            IntPtr consoleParentHandle = GetParent(consoleHWnd);
            this.LogDebug($"GetParent()={consoleParentHandle}");
            if(consoleParentHandle != IntPtr.Zero)
                return consoleHWnd = consoleParentHandle;

            return consoleHWnd;
        }

        void SetConsole()
        {
            //ConsoleHWnd = GetConsoleHWnd();
            // 注册 GB2312 编码提供程序
            //Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            // 将控制台输出重定向到文本框
            //Console.SetOut(new ControlWriter(ConsoleTextBox));
            //AllocConsole();
            //Console.SetOut(TextWriter.Synchronized(new StreamWriter(Console.OpenStandardOutput(), Encoding.UTF8) { AutoFlush = true }));
            //Console.SetError(TextWriter.Synchronized(new StreamWriter(Console.OpenStandardError(), Encoding.UTF8) { AutoFlush = true }));
            // 获取当前控制台窗口句柄
            //ConsoleHWnd = GetConsoleWindow();
            uint errorCode = 0;
            //bool bret = ShowWindow(ConsoleHWnd, SW_SHOWNORMAL);
            ////if (!bret)
            //{
            //    errorCode = GetLastError();
            //    Console.WriteLine($"ShowWindow ErrorCode = {errorCode}");


            //    StringBuilder buffer = new StringBuilder(256);
            //    GetConsoleTitle(buffer, 256);
            //    string consoleTitle = @"Robim Debug Toooools";
            //    SetConsoleTitle(consoleTitle);

            //    IntPtr consoleHandle2 = FindWindow(null, consoleTitle);
            //    if (consoleHandle2 != IntPtr.Zero)
            //        ConsoleHWnd = consoleHandle2;
            //}

            //IntPtr consoleParentHandle = GetParent(ConsoleHWnd);

                //GetWindowThreadProcessId(ConsoleHWnd, out int processId);
                //int targetProcessId = System.Diagnostics.Process.GetCurrentProcess().Id;
                //targetProcessId = processId;
                //consoleParentHandle = FindConsoleWnd(targetProcessId);
                //if(consoleParentHandle != null)
                //    ConsoleHWnd = consoleParentHandle;
            if (ConsoleHWnd != IntPtr.Zero)
            {
                System.Windows.Forms.Panel panel = (System.Windows.Forms.Panel)consoleForm.Child;
                if (panel  == null)
                {
                    // 创建一个Panel作为容器
                    panel = new System.Windows.Forms.Panel
                    {
                        Dock = System.Windows.Forms.DockStyle.Fill
                    };
                    consoleForm.Child = panel;
                }

                // 将控制台窗口嵌入到Panel中
                IntPtr panelHandle = panel.Handle;
                nint nrer = SetParent(ConsoleHWnd, panelHandle);
                errorCode = GetLastError();
                Console.WriteLine($"SetParent ErrorCode = {errorCode}"); 

                // 调整控制台窗口的大小和位置
                bool brer = MoveWindow(ConsoleHWnd, 0, 0, panel.Width, panel.Height, false);

                // 如果Panel大小改变，同步调整控制台窗口的大小和位置
                panel.SizeChanged += (s, args) =>
                {
                    MoveWindow(ConsoleHWnd, 0, 0, panel.Width, panel.Height, false);
                };

                // 获取当前窗口的扩展样式
                int exStyle = GetWindowLong(ConsoleHWnd, GWL_EXSTYLE);

                // 移除WS_EX_WINDOWEDGE样式，使窗口不可移动
                exStyle &= ~(WS_EX_WINDOWEDGE | WS_CAPTION | WS_THICKFRAME);

                // 设置新的扩展样式
                //SetWindowLong(ConsoleHWnd, GWL_EXSTYLE, exStyle);

                // 刷新窗口以应用新的样式（可选）
                //SetWindowPos(ConsoleHWnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOREDRAW | SWP_NOACTIVATE | SWP_FRAMECHANGED);


            }
            else
            {
                MessageBox.Show("控制台窗口句柄未找到。");
            }

        }


        public bool IsConsoleDocking { get; protected set; } = true;
        void DockConsole(bool isDock)
        {
            var t = gridMain.ColumnDefinitions[2].Width;

            double winWidth = gridMain.ColumnDefinitions[0].Width.Value + gridMain.ColumnDefinitions[1].Width.Value + 20;

            if (!isDock)
            {
                gridMain.ColumnDefinitions[2].Width = new GridLength(0);
                this.Width = winWidth;

                if(ConsoleHWnd != IntPtr.Zero)
                {
                    //ConsoleHWnd = GetConsoleHWnd();
                    var ret = SetParent(ConsoleHWnd, 0);

                    //WindowMoverListener(ConsoleHWnd);

                    UpdateConsolePos(true);
                    IsConsoleDocking = false;
                }

                btnDockConsole.Content = "嵌入Console";
            }
            else
            {
                gridMain.ColumnDefinitions[2].Width = new GridLength(19, GridUnitType.Star);
                this.Width = winWidth + 800;

                SetConsole();
                //SetConsole();
                //UnhookWindowsHookEx(ConsoleHWnd);
                IsConsoleDocking = true;
                btnDockConsole.Content = "分离Console";
            }
        }


        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, int dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        // 定义钩子过程
        private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        private static HookProc hookProc;

        // 钩子ID，用于监听窗口移动事件
        private const int WH_CALLWNDPROC = 4;

        // 窗口移动事件的Windows消息
        private const int WM_MOVE = 0x0003;

        // 目标窗口的HWND
        private IntPtr targetHwnd;

        // 设置钩子
        public void WindowMoverListener(IntPtr targetHwnd)
        {
            this.targetHwnd = targetHwnd;
            hookProc = new HookProc(HookProcedure);
            IntPtr hook = SetWindowsHookEx(WH_CALLWNDPROC, hookProc, IntPtr.Zero, 0);
            // 确保钩子被正确设置
            if (hook == IntPtr.Zero)
            {
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        // 钩子过程
        private static IntPtr HookProcedure(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && WM_MOVE == (int)wParam)
            {
                // 这里可以处理窗口移动事件
                // 例如，你可以在这里更新你的WPF窗体的位置


                

            }
            return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }


        // WinAPI RECT 结构体
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        // WinAPI GetWindowRect 函数
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        public static Rectangle GetWindowRectangle(IntPtr hwnd)
        {
            RECT rect;
            if (GetWindowRect(hwnd, out rect))
            {
                // 将 RECT 结构体转换为 System.Drawing.Rectangle
                return new Rectangle(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
            }
            else
            {
                // 如果 GetWindowRect 失败，抛出异常
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        void AttachConsole()
        {
            return;
            Rectangle consoleRect = GetWindowRectangle(ConsoleHWnd);

            //this.Left = consoleRect.Left - this.Width;
            this.Left = consoleRect.Left;
            this.Top = consoleRect.Top;
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {


        }

        void UpdateConsolePos(bool bResize = false)
        {
            //ConsoleHWnd = GetConsoleHWnd();
            //Rectangle consoleRect = GetWindowRectangle(ConsoleHWnd);
            Rectangle mainRect = GetWindowRectangle(hWnd);

            // 调整控制台窗口的大小和位置
            //bool brer = MoveWindow(ConsoleHWnd, (int)(Left+Width)-10, (int)Top, 500, 500, false);
            if (bResize)
            {
                bool brer = SetWindowPos(ConsoleHWnd, hWnd, (int)(mainRect.Right) - 10, (int)mainRect.Top, (int)(mainRect.Width * 3.5), mainRect.Height, SWP_NOREDRAW | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            }
            else
            {
                bool brer = SetWindowPos(ConsoleHWnd, hWnd, (int)(mainRect.Right) - 10, (int)mainRect.Top, 1050, 900, SWP_NOSIZE | SWP_NOREDRAW | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            }

        }

        private void Window_LocationChanged(object sender, EventArgs e)
        {
            if (!IsConsoleDocking)
            {
                if(IsIconic(ConsoleHWnd))
                {
                    ShowWindow(ConsoleHWnd, SW_RESTORE);
                    Activate();
                }
                UpdateConsolePos();
            }
        }

        IntPtr hWnd = IntPtr.Zero;
        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            hWnd = new WindowInteropHelper(this).Handle;
            ConsoleHWnd = GetConsoleHWnd();

            //SetConsole();
            DockConsole(false);

        }

        private void Window_Activated(object sender, EventArgs e)
        {
            if (!IsConsoleDocking)
            {
                if (IsIconic(ConsoleHWnd))
                {
                    ShowWindow(ConsoleHWnd, SW_RESTORE);
                    this.Activate();
                }
                UpdateConsolePos();
            }

        }

        private void Window_Unloaded(object sender, RoutedEventArgs e)
        {

        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            DockConsole(false);
        }

        private void OnButtonFindConsole(object sender, RoutedEventArgs e)
        {
            this.LogDebug($"Old ConsoleHWnd = {ConsoleHWnd}");
            ConsoleHWnd = GetConsoleHWnd();
            this.LogDebug($"New ConsoleHWnd = {ConsoleHWnd}");
        }
    }
}    