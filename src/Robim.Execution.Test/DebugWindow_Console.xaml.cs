using Microsoft.Extensions.Logging;
using RP.Log;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using MessageBox = System.Windows.MessageBox;


namespace Robim.Execution.Test;

/// <summary>
/// Interaction logic for DebugWindow.xaml
/// </summary>
public partial class DebugWindow : Window
{
    [DllImport("kernel32.dll")]
    private static extern bool AllocConsole()
        ;
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeConsole();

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
        CheckConsole();

        var t = gridMain.ColumnDefinitions[2].Width;

        double winWidth = gridMain.ColumnDefinitions[0].Width.Value + gridMain.ColumnDefinitions[1].Width.Value + 20;

        if (!isDock)
        {
            gridMain.ColumnDefinitions[2].Width = new GridLength(0);
            this.Width = Math.Max(this.Width, winWidth);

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
            //throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            return new Rectangle();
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

        SaveWindow();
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

        SaveWindow();
    }

    IntPtr hWnd = IntPtr.Zero;
    bool _processExitSubscribed = false;
    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        hWnd = new WindowInteropHelper(this).Handle;
        ConsoleHWnd = GetConsoleHWnd();

        if (!_processExitSubscribed)
        {
            AppDomain.CurrentDomain.ProcessExit += CurrentDomain_ProcessExit;
            _processExitSubscribed = true;
        }

        //SetConsole();
        DockConsole(false);

        Console.Title = $"[{txtConfigName.Text}] " + Console.Title;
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

    private void DebugWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        SaveWindow();
    }


    bool _isLoaded = false;
    void SaveWindow()
    {
        if (!_isLoaded)
            return;

        // 1. 保存当前状态
        Properties.Settings.Default.WindowState = this.WindowState;

        // 2. 如果窗口是最大化或最小化，我们只保存 Normal 状态下的位置和大小
        // 因为最大化时的位置和大小通常没有意义。
        if (this.WindowState == WindowState.Normal)
        {
            Properties.Settings.Default.WindowLocation = new System.Windows.Point(this.Left, this.Top);
            Properties.Settings.Default.WindowSize = new System.Windows.Size(this.Width, this.Height);

            var consoleRect = GetWindowRectangle(ConsoleHWnd);
            Properties.Settings.Default.ConsoleSize = new System.Windows.Size(consoleRect.Width, consoleRect.Height);
            //this.LogDebug($"Save Properties.Settings.Default.ConsoleSize={Properties.Settings.Default.ConsoleSize}");
        }

        // 3. 立即保存设置到文件
        Properties.Settings.Default.Save();
    }

    void CheckConsole()
    {
        // 1. 尝试获取现有句柄
        ConsoleHWnd = GetConsoleHWnd();

        // 2. 如果句柄无效，尝试 FreeConsole 并重新分配
        if (ConsoleHWnd == IntPtr.Zero)
        {
            this.LogWarn("未找到 Console 句柄，尝试释放并重新分配 Console.");

            // 确保没有 Console 附着在当前进程上
            FreeConsole();

            // 尝试分配一个新的 Console
            if (AllocConsole())
            {
                // 重新获取新分配的 Console 句柄
                ConsoleHWnd = GetConsoleHWnd();

                if (ConsoleHWnd != IntPtr.Zero)
                {
                    this.LogDebug($"成功重新分配 Console. New Handle: {ConsoleHWnd}");
                }
                else
                {
                    // 如果AllocConsole成功但GetConsoleHWnd失败，表示环境存在严重问题
                    this.LogError("AllocConsole 成功但 GetConsoleHWnd 失败!");
                }
            }
            else
            {
                this.LogError("AllocConsole 失败!");
            }

        }
        else
        {
            // 找到了句柄，确保它是可见且未被 SetParent 关联到旧的父级
            SetParent(ConsoleHWnd, 0);
            ShowWindow(ConsoleHWnd, SW_SHOWNORMAL);
            SetWindowPos(ConsoleHWnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
    }

    void RestoreWindowsSizePos()
    {
        // 获取保存的设置值，如果未保存，它们就是 Settings.settings 中的默认值
        double savedWidth = Properties.Settings.Default.WindowSize.Width;
        double savedHeight = Properties.Settings.Default.WindowSize.Height;
        double savedLeft = Properties.Settings.Default.WindowLocation.X;
        double savedTop = Properties.Settings.Default.WindowLocation.Y;

        // ------------------------------------------------------------------
        // 步骤 A: 确定目标屏幕 (优先找到保存位置的屏幕，否则使用主屏幕)
        // ------------------------------------------------------------------

        Screen targetScreen = null;
        bool isFirstRun = (savedWidth <= 0 || savedHeight <= 0); // 判断是否为第一次有效加载

        // 尝试寻找保存位置所在的屏幕
        if (!isFirstRun)
        {
            System.Drawing.Rectangle savedRect = new System.Drawing.Rectangle(
                (int)savedLeft, (int)savedTop, (int)savedWidth, (int)savedHeight
            );

            foreach (Screen screen in Screen.AllScreens)
            {
                if (screen.WorkingArea.IntersectsWith(savedRect))
                {
                    targetScreen = screen;
                    break;
                }
            }
        }

        // 如果是第一次运行，或窗口不在任何屏幕上，则使用主屏幕
        if (targetScreen == null)
        {
            targetScreen = Screen.PrimaryScreen;
        }

        // ------------------------------------------------------------------
        // 步骤 B: 矫正窗口的位置和尺寸
        // ------------------------------------------------------------------

        System.Drawing.Rectangle workArea = targetScreen.WorkingArea;

        double newWidth = savedWidth;
        double newHeight = savedHeight;
        double newLeft = savedLeft;
        double newTop = savedTop;

        // 1. 矫正尺寸 (如果保存的尺寸大于屏幕工作区域)
        if (newWidth > workArea.Width || isFirstRun)
        {
            // 如果大于屏幕宽度，或第一次运行使用默认值，则应用默认宽度或屏幕宽度
            // 假设您希望默认窗口宽度最大不超过工作区域
            newWidth = Math.Min(newWidth > 0 ? newWidth : 1100, workArea.Width);
        }
        if (newHeight > workArea.Height || isFirstRun)
        {
            newHeight = Math.Min(newHeight > 0 ? newHeight : 880, workArea.Height);
        }

        this.Width = newWidth;
        this.Height = newHeight;

        // 2. 矫正位置 (如果窗口位于屏幕之外，或第一次运行使用 (0,0) 默认值)
        if (isFirstRun || newLeft < workArea.Left || newTop < workArea.Top ||
            newLeft + newWidth > workArea.Right || newTop + newHeight > workArea.Bottom)
        {
            // 如果是首次运行，或者窗口被发现超出屏幕范围，则居中处理

            // **使用居中逻辑：**
            newLeft = workArea.Left + (workArea.Width - newWidth) / 2;
            newTop = workArea.Top + (workArea.Height - newHeight) / 2;
        }

        // 如果不是首次运行，且位置合法，则使用保存的 Left/Top (在步骤 A 已经确定目标屏幕的情况下)

        // 3. 应用最终的位置
        this.Left = newLeft;
        this.Top = newTop;

        // 4. 恢复窗口状态 (无论是否第一次运行都恢复)
        this.WindowState = Properties.Settings.Default.WindowState;

        // 确保 WindowStartupLocation 设置为 Manual
        this.WindowStartupLocation = WindowStartupLocation.Manual;

        var consoleSize = Properties.Settings.Default.ConsoleSize;
        this.LogDebug($"Load Properties.Settings.Default.ConsoleSize={consoleSize}");
        if (!consoleSize.IsEmpty && consoleSize.Width > 0 && consoleSize.Height > 0)
        {
            SetConsoleSize(
                (int)consoleSize.Width,
                (int)consoleSize.Height
            );
        }
    }

    private void DebugWindow_SourceInitialized(object? sender, EventArgs e)
    {
        //this.LogDebug($"start DebugWindow_SourceInitialized,_isLoaded={_isLoaded}");
        RestoreWindowsSizePos();
        _isLoaded = true;
        //this.LogDebug($"end DebugWindow_SourceInitialized,_isLoaded={_isLoaded}");
    }

    //private void DebugWindow_Loaded(object sender, RoutedEventArgs e)
    //{
    //    //this.LogDebug($"start DebugWindow_Loaded,_isLoaded={_isLoaded}");
    //    CheckConsole();

    //    AppDomain.CurrentDomain.ProcessExit += CurrentDomain_ProcessExit;

    //    // 设置 Console (Dock/Undock 逻辑)
    //    DockConsole(false);

    //    //this.LogDebug($"end DebugWindow_Loaded,_isLoaded={_isLoaded}");

    //}


    /// <summary>
    /// 获取控制台窗口的当前位置和尺寸 (以屏幕坐标为准).
    /// </summary>
    /// <returns>包含控制台窗口矩形信息的 System.Drawing.Rectangle.</returns>
    public System.Drawing.Rectangle GetConsoleSize()
    {
        // 使用已有的 GetWindowRectangle 函数来获取控制台窗口的 RECT 信息
        if (ConsoleHWnd == IntPtr.Zero)
        {
            // 尝试获取句柄
            ConsoleHWnd = GetConsoleHWnd();
            if (ConsoleHWnd == IntPtr.Zero)
            {
                this.LogError("无法获取控制台窗口句柄。");
                // 返回一个空的或默认的矩形
                return new System.Drawing.Rectangle(0, 0, 0, 0);
            }
        }

        try
        {
            return GetWindowRectangle(ConsoleHWnd);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            this.LogError($"获取控制台尺寸失败: {ex.Message}");
            return new System.Drawing.Rectangle(0, 0, 0, 0);
        }
    }

    /// <summary>
    /// 设置控制台窗口的位置和尺寸。
    /// </summary>
    /// <param name="x">新的 X 坐标.</param>
    /// <param name="y">新的 Y 坐标.</param>
    /// <param name="width">新的宽度.</param>
    /// <param name="height">新的高度.</param>
    /// <param name="repaint">是否在移动后立即重绘窗口.</param>
    /// <returns>如果操作成功返回 true; 否则返回 false.</returns>
    public bool SetConsoleSize(int x, int y, int width, int height, bool repaint = true)
    {
        if (ConsoleHWnd == IntPtr.Zero)
        {
            // 尝试获取句柄
            ConsoleHWnd = GetConsoleHWnd();
            if (ConsoleHWnd == IntPtr.Zero)
            {
                this.LogError("无法获取控制台窗口句柄，无法设置尺寸。");
                return false;
            }
        }

        // MoveWindow 是设置窗口位置和大小的 WinAPI 函数
        // 它使用屏幕坐标 (X, Y) 和窗口尺寸 (nWidth, nHeight)
        bool success = MoveWindow(ConsoleHWnd, x, y, width, height, repaint);

        if (!success)
        {
            uint errorCode = GetLastError();
            this.LogError($"设置控制台尺寸失败 (ErrorCode: {errorCode})");
        }

        return success;
    }

    /// <summary>
    /// 设置控制台窗口的尺寸，保持其当前位置不变。
    /// </summary>
    /// <param name="width">新的宽度.</param>
    /// <param name="height">新的高度.</param>
    /// <param name="repaint">是否在移动后立即重绘窗口.</param>
    /// <returns>如果操作成功返回 true; 否则返回 false.</returns>
    public bool SetConsoleSize(int width, int height, bool repaint = true)
    {
        if (ConsoleHWnd == IntPtr.Zero)
        {
            ConsoleHWnd = GetConsoleHWnd();
            if (ConsoleHWnd == IntPtr.Zero)
            {
                this.LogError("无法获取控制台窗口句柄，无法设置尺寸。");
                return false;
            }
        }

        // 1. 获取当前的位置 (X, Y)
        System.Drawing.Rectangle currentRect = GetConsoleSize();
        this.LogDebug($"当前Console位置={currentRect}");
        // 如果获取位置失败，返回失败
        if (currentRect.Width == 0 && currentRect.Height == 0)
        {
            this.LogError("无法获取控制台当前位置。");
            return false;
        }

        int currentX = currentRect.Left;
        int currentY = currentRect.Top;

        // 2. 使用 MoveWindow 来设置新的尺寸，保持旧的位置
        // MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint)
        this.LogDebug($"MoveWindow(ConsoleHWnd, {currentX:F2}, {currentY:F2}, {width:F2}, {height:F2}");
        bool success = MoveWindow(ConsoleHWnd, currentX, currentY, width, height, repaint);
        if (!success)
        {
            uint errorCode = GetLastError();
            this.LogError($"设置控制台尺寸失败 (ErrorCode: {errorCode})");
        }

        return success;
    }


    private void CurrentDomain_ProcessExit(object? sender, EventArgs e)
    {
        // 这个方法将在进程退出前（包括被强制停止调试）被调用。

        // 1. 尝试解除 Console 窗口的父级关系
        if (ConsoleHWnd != IntPtr.Zero)
        {
            // 尝试分离 Console 窗口 (SetParent(..., 0))
            // 确保 Console 窗口是可见的
            SetParent(ConsoleHWnd, 0);
            ShowWindow(ConsoleHWnd, SW_SHOWNORMAL);

            // 移除 SetWindowPos 的 Z 序控制，使其行为正常
            SetWindowPos(ConsoleHWnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        // 2. 避免在进程退出时再次调用 DockConsole(false)，因为它可能尝试修改UI或Grid，而这时可能已经太晚。
        // 如果您需要保存窗口位置，应该在 ProcessExit 中调用 SaveWindow()。
        // SaveWindow(); // 建议在这里调用，确保位置被保存
    }
}
