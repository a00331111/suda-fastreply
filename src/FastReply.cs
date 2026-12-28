using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Xml;

namespace FastReply
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                try
                {
                    File.AppendAllText(Path.Combine(Path.GetTempPath(), "FastReply_err.log"),
                        "[" + DateTime.Now.ToString("HH:mm:ss") + "] [UNHANDLED] " + e.ExceptionObject + "\r\n");
                }
                catch { }
            };
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) =>
            {
                try
                {
                    File.AppendAllText(Path.Combine(Path.GetTempPath(), "FastReply_err.log"),
                        "[" + DateTime.Now.ToString("HH:mm:ss") + "] [UI] " + e.Exception + "\r\n");
                }
                catch { }
                MessageBox.Show(e.Exception.Message, "话术");
            };
            bool createdNew = false;
            using (System.Threading.Mutex mutex = new System.Threading.Mutex(true, InstanceKey, out createdNew))
            {
                if (!createdNew)
                {
                    ActivateExistingInstance();
                    return;
                }
                Application.Run(new MainForm());
                GC.KeepAlive(mutex);
            }
        }

        internal const string InstanceKey = "Local\\FastReply.SingleInstance.v1";
        internal const string ShowMessageName = "FastReply.ActivateWindow.7C1D";

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        internal static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int dwProcessId);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr processId);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr SetActiveWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_SHOWWINDOW = 0x0040;

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);


        private static void ActivateExistingInstance()
        {
            try
            {
                AllowSetForegroundWindow(-1);
                uint msg = RegisterWindowMessage(ShowMessageName);
                if (msg != 0) PostMessage(new IntPtr(0xFFFF), msg, IntPtr.Zero, IntPtr.Zero);

                IntPtr h = FindExistingWindow();
                if (h != IntPtr.Zero) ForceForeground(h);
                System.Threading.Thread.Sleep(250);
                if (h != IntPtr.Zero) ForceForeground(h);
            }
            catch { }
        }

        private static IntPtr FindExistingWindow()
        {
            int self = System.Diagnostics.Process.GetCurrentProcess().Id;
            IntPtr found = IntPtr.Zero;
            IntPtr hidden = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == 0 || (int)pid == self) return true;
                try
                {
                    System.Diagnostics.Process pr = System.Diagnostics.Process.GetProcessById((int)pid);
                    if (pr == null) return true;
                    if (!string.Equals(pr.ProcessName, "FastReply", StringComparison.OrdinalIgnoreCase)) return true;
                }
                catch { return true; }

                RECT r;
                if (!GetWindowRect(h, out r)) return true;
                int w = r.Right - r.Left;
                int ht = r.Bottom - r.Top;
                if (w < 200 || ht < 200) return true;

                if (IsWindowVisible(h)) found = h;
                else if (hidden == IntPtr.Zero) hidden = h;
                return true;
            }, IntPtr.Zero);
            return found != IntPtr.Zero ? found : hidden;
        }

        internal static void ForceForeground(IntPtr h)
        {
            try
            {
                if (h == IntPtr.Zero) return;
                ShowWindow(h, 5);
                ShowWindow(h, 9);
                if (IsIconic(h)) ShowWindow(h, 9);

                IntPtr fg = GetForegroundWindow();
                uint fgThread = fg == IntPtr.Zero ? 0 : GetWindowThreadProcessId(fg, IntPtr.Zero);
                uint myThread = GetCurrentThreadId();
                bool attachedA = false;
                bool attachedB = false;
                if (fgThread != 0 && fgThread != myThread)
                {
                    attachedA = AttachThreadInput(myThread, fgThread, true);
                }
                uint targetThread = GetWindowThreadProcessId(h, IntPtr.Zero);
                if (targetThread != 0 && targetThread != myThread && targetThread != fgThread)
                {
                    attachedB = AttachThreadInput(myThread, targetThread, true);
                }

                BringWindowToTop(h);
                SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                SetForegroundWindow(h);
                SetActiveWindow(h);

                if (attachedB) AttachThreadInput(myThread, targetThread, false);
                if (attachedA) AttachThreadInput(myThread, fgThread, false);
            }
            catch { }
        }
    }

    internal sealed class PhraseItem
    {
        private string _question = "";
        private string _answer = "";
        private string _initialsQuestion;
        private string _initialsAnswer;

        public string Question
        {
            get { return _question; }
            set
            {
                string v = value ?? "";
                if (string.Equals(_question, v, StringComparison.Ordinal)) return;
                _question = v;
                _initialsQuestion = null;      // 内容变化：首字母缓存置脏
                MeasWidth = -1;                // 内容变化：卡片测量缓存置脏
            }
        }

        public string Answer
        {
            get { return _answer; }
            set
            {
                string v = value ?? "";
                if (string.Equals(_answer, v, StringComparison.Ordinal)) return;
                _answer = v;
                _initialsAnswer = null;        // 内容变化：首字母缓存置脏
                MeasWidth = -1;                // 内容变化：卡片测量缓存置脏
            }
        }

        // 惰性拼音首字母缓存：首次检索时计算并驻留，条目内容被编辑后自动失效
        internal string QuestionInitials
        {
            get
            {
                string v = _initialsQuestion;
                if (v == null) { v = Pinyin.ToInitials(_question); _initialsQuestion = v; }
                return v;
            }
        }

        internal string AnswerInitials
        {
            get
            {
                string v = _initialsAnswer;
                if (v == null) { v = Pinyin.ToInitials(_answer); _initialsAnswer = v; }
                return v;
            }
        }

        // 收藏标记：对应 XML 的 Item/@Favorite="true"，未收藏时不写该属性
        public bool Favorite = false;

        // 卡片排版缓存：宽度或文本变化才重测，跨过滤复用，避免每次按键全量 MeasureText
        internal int MeasWidth = -1;
        internal string MeasQ;
        internal string MeasA;
        internal int MeasQH;
        internal int MeasAH;
        internal int MeasH;
        internal int MeasImgCount = -1;

        // 分类：对应 XML 的 Item/@Category，读入后原样写回
        public string Category = "";

        // 图片：容器内相对路径（如 Images/img_0001.png），仅 .fkb 单文件库承载
        public List<string> Images = new List<string>();

        // 图片清单快照：与加载时对比，判断该来源库是否需要回写
        internal List<string> SnapImages = new List<string>();

        // 来源库绝对路径（话术合集中用于区分条目归属，单库模式为空）
        public string SourcePath = "";

        // 加载时的数据快照，用于合集模式下判断哪些来源库需要回写
        internal string SnapQuestion = "";
        internal string SnapAnswer = "";
        internal bool SnapFavorite = false;
        internal string SnapCategory = "";
        internal bool HasSnapshot = false;
    }

    internal sealed class MainForm : Form
    {
        private const string ConfigFileName = "FastReply.config.xml";

        private const int DefWinWidth = 360;
        private const int DefWinHeight = 620;
        private const int MinWinWidth = 320;
        private const int MinWinHeight = 420;
        private const int ResizeBorder = 6;
        private const int CornerGrip = 20;
        private const int BottomBarHeight = 70;
        private const int TopHeight = 60;
        internal const int CardPad = 12;
        internal const int CardHeight = 62;
        internal const int CardMinHeight = 62;
        internal const int CardGap = 5;
        internal const int ItemHeight = CardHeight + CardGap * 2;
        private const int CornerRadius = 16;
        internal const int CardRadius = 12;

        internal static readonly Color PageBg = Color.FromArgb(246, 247, 250);
        internal static readonly Color CardBg = Color.White;
        internal static readonly Color CardHover = Color.FromArgb(252, 253, 255);
        internal static readonly Color CardBorder = Color.FromArgb(232, 234, 239);
        internal static readonly Color CardBorderHover = Color.FromArgb(196, 203, 214);
        internal static readonly Color TitleColor = Color.FromArgb(24, 27, 33);
        internal static readonly Color SubColor = Color.FromArgb(140, 147, 159);
        private static readonly Color DividerColor = Color.FromArgb(228, 231, 236);
        internal static readonly Color Accent = Color.FromArgb(43, 108, 246);
        internal static readonly Color AccentHover = Color.FromArgb(30, 94, 232);
        internal static readonly Color AccentDown = Color.FromArgb(20, 78, 204);

        private readonly string _appDir;
        private readonly string _configPath;
        private readonly List<PhraseItem> _all = new List<PhraseItem>();
        private readonly List<PhraseItem> _view = new List<PhraseItem>();

        private readonly Font _fontTitle = new Font("Microsoft YaHei UI", 9.75f, FontStyle.Bold);
        private readonly Font _fontSub = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular);
        private readonly Font _fontPill = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular);
        private readonly Font _fontSearch = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);

        private Panel _topPanel;
        private PillButton _libPill;
        private SearchBox _searchBox;
        private PinButton _pinBtn;
        private CloseButton _closeBtn;
        private Panel _bottomPanel;
        private AddButton _addBtn;
        private CardList _list;
        private ToastLabel _toast;
        private Timer _toastTimer;

        private ContextMenuStrip _itemMenu;
        private ContextMenuStrip _libMenu;
        private NotifyIcon _tray;

        private int _hoverIndex = -1;
        private int _menuIndex = -1;      // 右键落下瞬间锁定的目标条目（菜单弹出后鼠标离开列表不会丢）
        private bool _syncingTop;         // 置顶状态同步中，抑制菜单勾选事件重入
        private Timer _menuTimer;         // 菜单关闭后延迟执行动作的常驻计时器（避免局部 Timer 被回收）
        private readonly List<Action> _menuPending = new List<Action>();

        // ---- 检索去抖与内容版本（同结果集不重复排版）----
        private const int FilterDebounceMs = 180;
        private Timer _filterTimer;
        private int _contentVersion;
        private string _lastFilterQuery = "\u0000";
        private int _lastFilterVersion = -1;

        // 过滤用的分组缓冲：复用，避免每次按键新建 List
        private readonly List<PhraseItem> _favBuf = new List<PhraseItem>();
        private readonly List<PhraseItem> _otherBuf = new List<PhraseItem>();

        // ---- 拖动排序状态 ----
        private const int DragThreshold = 5;      // 超过该像素判定为拖动而非单击
        private const int DragEdgeMargin = 26;    // 拖动时靠近上下边缘自动滚动
        private const int DragEdgeStep = 12;
        private bool _pressOnItem;
        private bool _dragStarted;
        private Point _pressPoint = Point.Empty;
        private int _pressIndex = -1;
        private int _dropIndex = -1;

        // ---- 星标点击状态 ----
        private bool _pressOnStar;
        private int _pressStarIndex = -1;

        private bool _topMost = true;
        private bool _exiting;
        private bool _firstHide = true;
        private int _winX = -1;
        private int _winY = -1;
        private int _winW = DefWinWidth;
        private int _winH = DefWinHeight;
        private bool _hotkeyOk = true;
        private string _currentLib = "";

        // ---- 话术合集（跨库统一检索）----
        private const string CollectionName = "话术合集";
        private bool _collectionMode = false;
        private readonly List<string> _collectionPaths = new List<string>();
        private readonly Dictionary<string, int> _collectionCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS { public int Left, Right, Top, Bottom; }

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        private const int WM_NCHITTEST = 0x0084;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

        private const int WM_HOTKEY = 0x0312;
        private static readonly int _showMsgId = (int)Program.RegisterWindowMessage(Program.ShowMessageName);
        private const int HOTKEY_ID = 0x4A21;
        private const uint MOD_ALT = 0x0001;
        private const uint VK_X = 0x58;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        public MainForm()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            try
            {
                Icon appIcon = AppIcon.Get();
                if (appIcon != null) Icon = appIcon;
            }
            catch { }
            _appDir = Application.StartupPath;
            _configPath = Path.Combine(_appDir, ConfigFileName);

            LoadConfig();
            EnsureLibraries();

            BuildUi();
            BuildTray();
            SwitchLibrary(ResolveInitialLibrary(), false);
        }

        // ================= 窗口基础 =================

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00000000; // shadow via DWM
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int pref = DWMWCP_ROUND;
                DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            }
            catch { }
            ApplyRoundRegion();

            try
            {
                if (!RegisterHotKey(Handle, HOTKEY_ID, MOD_ALT, VK_X)) _hotkeyOk = false;
            }
            catch { _hotkeyOk = false; }
        }

        private readonly SolidBrush _pageBgBrush = new SolidBrush(PageBg);

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            SuspendLayout();
            try
            {
                LayoutChildren();
            }
            finally
            {
                ResumeLayout(false);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // 只用缓存画刷整块填充，避免默认擦除产生的白帧闪烁
            if (e == null || e.Graphics == null) { base.OnPaintBackground(e); return; }
            e.Graphics.FillRectangle(_pageBgBrush, ClientRectangle);
        }

        private void ApplyRoundRegion()
        {
            // 圆角交给 DWM（Win11 原生圆角），不再用 SetWindowRgn 裁窗口
            // 这样缩放时窗口不会被区域裁剪，新露出的区域能正常绘制，也不会整窗透明/黑边
            if (!IsHandleCreated) return;
            try
            {
                int pref = DWMWCP_ROUND;
                DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            }
            catch { }
        }

        private void DragWindow()
        {
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }

        private void LayoutChildren()
        {
            if (_topPanel == null || _list == null) return;

            int w = ClientSize.Width - ResizeBorder * 2;
            int h = ClientSize.Height - ResizeBorder * 2;
            if (w < 80 || h < 100) return;

            _topPanel.SetBounds(ResizeBorder, ResizeBorder, w, TopHeight);

            int barH = BottomBarHeight;
            int listH = h - TopHeight - barH;
            if (listH < 40) listH = 40;

            _list.SetBounds(ResizeBorder, ResizeBorder + TopHeight, w, listH);

            if (_bottomPanel != null)
            {
                _bottomPanel.SetBounds(ResizeBorder, ResizeBorder + TopHeight + listH, w, Math.Max(30, h - TopHeight - listH));
                if (_addBtn != null)
                    _addBtn.SetBounds(CardPad, Math.Max(4, (_bottomPanel.Height - 44) / 2), Math.Max(40, w - CardPad * 2), 44);
            }

            int closeX = w - 12 - 26;
            if (_closeBtn != null) _closeBtn.SetBounds(closeX, 17, 26, 26);
            if (_pinBtn != null) _pinBtn.SetBounds(closeX - 6 - 26, 17, 26, 26);

            if (_libPill != null) _libPill.SetBounds(12, 16, 100, 28);

            int searchX = 120;
            int searchRight = (_pinBtn != null ? _pinBtn.Left : closeX) - 8;
            int searchW = searchRight - searchX;
            if (searchW < 60) searchW = 60;
            if (_searchBox != null) _searchBox.SetBounds(searchX, 16, searchW, 28);
        }

        private void FocusSearch()
        {
            if (_searchBox == null) return;
            try
            {
                if (!_searchBox.Visible) return;
                _searchBox.FocusInput();
                _searchBox.SelectAllText();
            }
            catch { }
            try
            {
                BeginInvoke(new Action(delegate
                {
                    try
                    {
                        if (_searchBox == null || !_searchBox.Visible) return;
                        _searchBox.FocusInput();
                        _searchBox.SelectAllText();
                    }
                    catch { }
                }));
            }
            catch { }
        }

        private void HotkeyShow()
        {
            try
            {
                if (!Visible) Show();
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                TopMost = _topMost;
                SetForegroundWindow(Handle);
                Activate();
            }
            catch { }
            FocusSearch();
        }

        private void TogglePin()
        {
            _topMost = !_topMost;
            ApplyTopMost();
        }

        /// <summary>置顶状态统一落地：窗口属性、顶部钉子、右键菜单勾选、配置与提示走同一条路径。</summary>
        private void ApplyTopMost()
        {
            try { TopMost = _topMost; } catch { }
            if (_pinBtn != null) _pinBtn.Pinned = _topMost;
            SyncTopMenu();
            try { SaveConfig(); } catch { }
            ShowToast(_topMost ? "已置顶" : "已取消置顶");
        }

        // ================= UI =================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "话术";
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = PageBg;
            DoubleBuffered = true;
            MinimumSize = new Size(MinWinWidth, MinWinHeight);
            ClientSize = new Size(_winW, _winH);
            TopMost = _topMost;
            KeyPreview = true;

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (_winX < 0 || _winY < 0 || _winX > wa.Right - 60 || _winY > wa.Bottom - 60)
            {
                _winX = wa.Right - _winW - 24;
                _winY = wa.Top + 70;
            }
            Location = new Point(_winX, _winY);

            // ---- 顶部 ----
            _topPanel = new BufferedPanel();
            _topPanel.Location = new Point(ResizeBorder, ResizeBorder);
            _topPanel.Size = new Size(_winW - ResizeBorder * 2, TopHeight);
            _topPanel.BackColor = PageBg;
            _topPanel.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) DragWindow(); };
            _topPanel.Paint += (s, e) =>
            {
                using (Pen pen = new Pen(DividerColor))
                    e.Graphics.DrawLine(pen, 14, _topPanel.Height - 1, _topPanel.Width - 14, _topPanel.Height - 1);
            };
            Controls.Add(_topPanel);

            _libPill = new PillButton();
            _libPill.SetBounds(12, 16, 100, 28);
            _libPill.Font = _fontPill;
            _libPill.Click += (s, e) => ShowLibraryMenu();
            _topPanel.Controls.Add(_libPill);

            int topW = _winW - ResizeBorder * 2;

            _pinBtn = new PinButton();
            _pinBtn.Pinned = _topMost;
            _pinBtn.SetBounds(topW - 12 - 26 - 6 - 26, 17, 26, 26);
            _pinBtn.Click += (s, e) => TogglePin();
            _topPanel.Controls.Add(_pinBtn);

            _searchBox = new SearchBox();
            _searchBox.SetBounds(120, 16, 130, 28);
            _searchBox.Font = _fontSearch;
            _searchBox.TextChangedCustom += (s, e) => ScheduleFilter();
            _searchBox.InputKeyDown += SearchKeyDown;
            _topPanel.Controls.Add(_searchBox);

            // 输入去抖定时器：连续输入只在停顿后过滤一次
            _filterTimer = new Timer();
            _filterTimer.Interval = FilterDebounceMs;
            _filterTimer.Tick += (s, e) => { _filterTimer.Stop(); ApplyFilter(); };

            _closeBtn = new CloseButton();
            _closeBtn.SetBounds(topW - 12 - 26, 17, 26, 26);
            _closeBtn.Click += (s, e) => HideToTray();
            _topPanel.Controls.Add(_closeBtn);

            // ---- 列表 ----
            _list = new CardList();
            _list.Host = this;
            _list.FontTitle = _fontTitle;
            _list.FontSub = _fontSub;
            _list.Data = _view;
            _list.Location = new Point(ResizeBorder, ResizeBorder + TopHeight);
            _list.Size = new Size(_winW - ResizeBorder * 2, _winH - ResizeBorder * 2 - TopHeight - BottomBarHeight);
            _list.MouseMove += ListMouseMove;
            _list.MouseLeave += ListMouseLeave;
            _list.MouseDown += ListMouseDown;
            _list.MouseUp += ListMouseUp;
            _list.MouseCaptureChanged += ListCaptureChanged;
            _list.DoubleClick += ListDoubleClick;
            Controls.Add(_list);

            // ---- 底部悬浮新增 ----
            _bottomPanel = new BufferedPanel();
            _bottomPanel.BackColor = PageBg;
            _bottomPanel.Location = new Point(ResizeBorder, ResizeBorder + _list.Bottom);
            _bottomPanel.Size = new Size(_winW - ResizeBorder * 2, BottomBarHeight);
            _bottomPanel.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) DragWindow(); };
            _bottomPanel.Paint += (s, e) =>
            {
                using (Pen pen = new Pen(DividerColor))
                    e.Graphics.DrawLine(pen, 14, 0, _bottomPanel.Width - 14, 0);
            };
            Controls.Add(_bottomPanel);

            _addBtn = new AddButton();
            _addBtn.Text = "+  新增问答";
            _addBtn.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _addBtn.SetBounds(CardPad, 13, _winW - ResizeBorder * 2 - CardPad * 2, 44);
            _addBtn.Click += (s, e) => AddItem();
            _bottomPanel.Controls.Add(_addBtn);

            // ---- Toast ----
            _toast = new ToastLabel();
            _toast.Visible = false;
            _toast.Font = new Font("Microsoft YaHei UI", 9f);
            Controls.Add(_toast);
            _toast.BringToFront();

            _toastTimer = new Timer();
            _toastTimer.Interval = 1100;
            _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); _toast.Visible = false; };

            // ---- 菜单 ----
            _itemMenu = BuildItemMenu();
            _list.ContextMenuStrip = _itemMenu;
            _searchBox.ContextMenuStrip = BuildItemMenu();

            LayoutChildren();
            Shown += (s, e) =>
            {
                FocusSearch();
                if (!_hotkeyOk) ShowToast("Alt+X 已被占用，快捷键暂不可用");
            };
            Activated += (s, e) =>
            {
                try
                {
                    if (ActiveControl == null || !(ActiveControl is TextBox)) FocusSearch();
                }
                catch { }
            };
            FormClosing += OnFormClosing;
            ResumeLayout(false);
        }

        private ContextMenuStrip BuildItemMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Font = new Font("Microsoft YaHei UI", 9.5f);
            menu.ShowImageMargin = false;

            var miAdd = menu.Items.Add("新增问答");
            var miEdit = menu.Items.Add("编辑当前问答");
            var miDel = menu.Items.Add("删除当前问答");
            menu.Items.Add(new ToolStripSeparator());
            var miLibs = menu.Items.Add("切换知识库");
            var miImport = menu.Items.Add("导入 XML 知识库…");
            menu.Items.Add(new ToolStripSeparator());
            var miTop = (ToolStripMenuItem)menu.Items.Add("窗口置顶");
            miTop.CheckOnClick = false;
            miTop.Checked = _topMost;
            var miFile = menu.Items.Add("打开数据文件");
            var miFolder = menu.Items.Add("打开所在文件夹");
            menu.Items.Add(new ToolStripSeparator());
            var miExit = menu.Items.Add("退出");

            miAdd.Click += (s, e) => RunAfterMenuClosed(AddItem);
            miEdit.Click += (s, e) => { int idx = MenuTargetIndex(); if (idx < 0) return; RunAfterMenuClosed(() => EditItem(idx)); };
            miDel.Click += (s, e) => { int idx = MenuTargetIndex(); if (idx < 0) return; RunAfterMenuClosed(() => DeleteItem(idx)); };
            miLibs.Click += (s, e) => RunAfterMenuClosed(ShowLibraryMenu);
            miImport.Click += (s, e) => RunAfterMenuClosed(ImportLibrary);
            miTop.Click += (s, e) => { _topMost = !_topMost; ApplyTopMost(); };
            miFile.Click += (s, e) => RunAfterMenuClosed(OpenDataFile);
            miFolder.Click += (s, e) => RunAfterMenuClosed(OpenFolder);
            miExit.Click += (s, e) => RunAfterMenuClosed(ExitApp);

            menu.Opening += (s, e) =>
            {
                int idx = MenuTargetIndex();
                bool has = idx >= 0;
                miEdit.Enabled = has;
                miDel.Enabled = has;
                miEdit.Text = has ? "编辑：" + Shorten(_view[idx].Question, 10) : "编辑当前问答";
                _syncingTop = true;
                miTop.Checked = _topMost;
                _syncingTop = false;
            };
            menu.Closed += (s, e) => { _menuIndex = -1; };
            return menu;
        }

        /// <summary>右键菜单当前作用的条目：右键落下时锁定的索引优先，其次按光标实时命中，最后退回当前悬停项。</summary>
        private int MenuTargetIndex()
        {
            if (_menuIndex >= 0 && _menuIndex < _view.Count) return _menuIndex;
            try
            {
                if (_list != null && _list.IsHandleCreated)
                {
                    int hit = _list.IndexFromPoint(_list.PointToClient(Cursor.Position));
                    if (hit >= 0 && hit < _view.Count) return hit;
                }
            }
            catch { }
            if (_hoverIndex >= 0 && _hoverIndex < _view.Count) return _hoverIndex;
            return -1;
        }

        private void SyncTopMenu()
        {
            bool prev = _syncingTop;
            _syncingTop = true;
            try
            {
                if (_itemMenu != null)
                {
                    foreach (ToolStripItem it in _itemMenu.Items)
                    {
                        var mi = it as ToolStripMenuItem;
                        if (mi != null && mi.Text == "窗口置顶") mi.Checked = _topMost;
                    }
                }
                if (_tray != null && _tray.ContextMenuStrip != null)
                {
                    foreach (ToolStripItem it in _tray.ContextMenuStrip.Items)
                    {
                        var mi = it as ToolStripMenuItem;
                        if (mi != null && mi.Text == "窗口置顶") mi.Checked = _topMost;
                    }
                }
            }
            finally { _syncingTop = prev; }
        }

        private void RunAfterMenuClosed(Action action)
        {
            if (action == null) return;
            if (_menuTimer == null)
            {
                _menuTimer = new Timer();
                _menuTimer.Interval = 120;
                _menuTimer.Tick += (s, e) =>
                {
                    _menuTimer.Stop();
                    if (_menuPending.Count == 0) return;
                    Action act = _menuPending[0];
                    _menuPending.RemoveAt(0);
                    try { act(); }
                    catch (Exception ex)
                    {
                        try
                        {
                            File.AppendAllText(Path.Combine(Path.GetTempPath(), "FastReply_err.log"),
                                "[" + DateTime.Now.ToString("HH:mm:ss") + "] [MENU] " + ex + "\r\n");
                        }
                        catch { }
                    }
                    if (_menuPending.Count > 0) _menuTimer.Start();
                };
            }
            _menuPending.Add(action);
            if (!_menuTimer.Enabled) _menuTimer.Start();
        }

        // ================= 列表绘制 =================


        private void ListMouseMove(object sender, MouseEventArgs e)
        {
            // 按住左键并超过阈值 -> 进入拖动排序
            if (_pressOnItem && !_dragStarted && e.Button == MouseButtons.Left)
            {
                int dx = Math.Abs(e.X - _pressPoint.X);
                int dy = Math.Abs(e.Y - _pressPoint.Y);
                if (dx > DragThreshold || dy > DragThreshold) BeginDrag(_pressIndex, e.Location);
            }

            if (_dragStarted)
            {
                AutoScrollWhileDrag(e.Location);
                UpdateDropIndex(e.Location);
                return;
            }

            int starIdx = _list.StarFromPoint(e.Location);
            if (starIdx != _list.HoverStarIndex)
            {
                _list.HoverStarIndex = starIdx;
                _list.Invalidate();
            }
            if (starIdx >= 0)
            {
                if (_list.Cursor != Cursors.Hand) _list.Cursor = Cursors.Hand;
                return;
            }

            int idx = _list.IndexFromPoint(e.Location);
            if (idx >= _view.Count) idx = -1;

            if (idx == _hoverIndex) return; // 未变化不重绘，避免闪烁

            int old = _hoverIndex;
            _hoverIndex = idx;

            Cursor target = idx >= 0 ? Cursors.Hand : Cursors.Default;
            if (_list.Cursor != target) _list.Cursor = target;

            InvalidateItem(old);
            InvalidateItem(idx);
        }

        private void ListMouseLeave(object sender, EventArgs e)
        {
            if (_dragStarted) return; // 拖动中不改变悬停，避免指示错乱
            if (_list.HoverStarIndex != -1) { _list.HoverStarIndex = -1; _list.Invalidate(); }
            if (_hoverIndex < 0) return;
            int old = _hoverIndex;
            _hoverIndex = -1;
            _list.Cursor = Cursors.Default;
            InvalidateItem(old);
        }

        // ---- 拖动排序 ----

        private void BeginDrag(int index, Point p)
        {
            if (_collectionMode)
            {
                ShowToast("合集内不支持排序，请切换到具体话术库");
                return;
            }

            if (index < 0 || index >= _view.Count)
            {
                _pressOnItem = false;
                return;
            }

            _dragStarted = true;
            _hoverIndex = index;
            _dropIndex = index;
            _list.DragSourceIndex = index;
            _list.DropIndex = index;
            _list.Cursor = Cursors.SizeNS;
            try { _list.Capture = true; } catch { }
            UpdateDropIndex(p);
            _list.Invalidate();
        }

        private void UpdateDropIndex(Point p)
        {
            int d = _list.DropIndexFromPoint(p);
            if (d < 0) return;
            if (d == _dropIndex) return;
            _dropIndex = d;
            _list.DropIndex = d;
            _list.Invalidate();
        }

        private void AutoScrollWhileDrag(Point p)
        {
            if (p.Y < DragEdgeMargin) _list.ScrollPixels(-DragEdgeStep);
            else if (p.Y > _list.ClientSize.Height - DragEdgeMargin) _list.ScrollPixels(DragEdgeStep);
        }

        private void ResetStarPress()
        {
            _pressOnStar = false;
            _pressStarIndex = -1;
        }

        private void ResetDragState()
        {
            ResetStarPress();
            _pressOnItem = false;
            _dragStarted = false;
            _pressIndex = -1;
            _dropIndex = -1;
            _pressPoint = Point.Empty;

            if (_list != null)
            {
                _list.DragSourceIndex = -1;
                _list.DropIndex = -1;
                try { if (_list.Capture) _list.Capture = false; } catch { }
                _list.Cursor = _hoverIndex >= 0 ? Cursors.Hand : Cursors.Default;
                _list.Invalidate();
            }
        }

        private void ListCaptureChanged(object sender, EventArgs e)
        {
            // 拖动过程中意外丢失鼠标捕获（如切换窗口）：放弃本次调整，不修改顺序
            if (_dragStarted && _list != null && !_list.Capture) ResetDragState();
        }

        private void ListMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            if (_pressOnStar)
            {
                int si = _list.StarFromPoint(e.Location);
                int pressedStar = _pressStarIndex;
                ResetStarPress();
                if (si >= 0 && si == pressedStar) ToggleFavorite(si);
                return;
            }

            bool wasDragging = _dragStarted;
            bool pressed = _pressOnItem;
            int from = _pressIndex;
            int drop = _dropIndex;

            ResetDragState();

            if (!pressed) return;

            if (wasDragging)
            {
                CommitReorder(from, drop);
                return;
            }

            // 未拖动 -> 视为单击：命中缩略图复制图片，否则复制文字
            if (from >= 0 && from < _view.Count)
            {
                PhraseItem item = _view[from];
                PhraseItem hitItem;
                int imgIdx = _list.ImageFromPoint(e.Location, out hitItem);
                if (imgIdx >= 0 && hitItem != null)
                {
                    CopyImageToClipboard(hitItem, imgIdx);
                    return;
                }
                bool hasImg = item.Images != null && item.Images.Count > 0;
                if (string.IsNullOrEmpty(item.Answer))
                {
                    ShowToast(hasImg ? "这条只有图片，点图片可复制" : "这条没有回答可复制");
                    return;
                }
                CopyToClipboard(item.Answer);
            }
        }

        private void CommitReorder(int fromView, int dropView)
        {
            if (_collectionMode)
            {
                ShowToast("合集内不支持排序，请切换到具体话术库");
                return;
            }
            if (fromView < 0 || fromView >= _view.Count) return;
            if (dropView < 0) return;

            PhraseItem moving = _view[fromView];
            bool wantFav = FavoriteAtDrop(dropView, fromView);

            int insert = dropView;
            if (insert > fromView) insert--;              // 源项移除后目标位置前移
            if (insert < 0) insert = 0;
            if (insert >= _view.Count) insert = _view.Count - 1;

            bool favChanged = moving.Favorite != wantFav;
            if (insert == fromView && !favChanged) return; // 位置与收藏状态都未变化

            _view.RemoveAt(fromView);
            _view.Insert(insert, moving);

            // 跨收藏分界拖动：落点区域决定收藏状态
            moving.Favorite = wantFav;

            // 视图恢复「收藏在前、未收藏在后」
            RebuildViewGrouping();

            SyncLibraryOrder(moving);

            SaveLibrary();

            _contentVersion++;
            _list.ReloadView();
            int ni = _view.IndexOf(moving);
            if (ni < 0) ni = 0;
            _hoverIndex = ni;
            _list.EnsureVisibleIndex(ni);
            _list.Invalidate();
            _list.HoverStarIndex = -1;
            ShowToast(favChanged ? (moving.Favorite ? "已收藏并保存顺序" : "已取消收藏并保存顺序") : "顺序已保存");
        }

        // 按当前视图顺序，把被拖动条目在完整库中移动到对应位置
        private void SyncLibraryOrder(PhraseItem moved)
        {
            if (moved == null || _all.Count == 0) return;

            if (_view.Count == _all.Count)
            {
                _all.Clear();
                _all.AddRange(_view);
                return;
            }

            int vi = _view.IndexOf(moved);
            _all.Remove(moved);

            // 优先锚定视图中「收藏状态相同」的相邻条目，保证下次分组排序结果与当前一致
            for (int k = vi + 1; k >= 0 && k < _view.Count; k++)
            {
                if (ReferenceEquals(_view[k], moved)) continue;
                if (_view[k].Favorite != moved.Favorite) continue;
                int ai = _all.IndexOf(_view[k]);
                if (ai >= 0) { _all.Insert(ai, moved); return; }
            }
            for (int k = vi - 1; k >= 0; k--)
            {
                if (_view[k].Favorite != moved.Favorite) continue;
                int ai = _all.IndexOf(_view[k]);
                if (ai >= 0) { _all.Insert(ai + 1, moved); return; }
            }

            // 没有同状态邻居：按分组语义落位
            if (moved.Favorite)
            {
                int firstFav = -1;
                for (int i = 0; i < _all.Count; i++)
                {
                    if (_all[i].Favorite) { firstFav = i; break; }
                }
                if (firstFav >= 0) _all.Insert(firstFav, moved);
                else _all.Insert(0, moved);
            }
            else
            {
                _all.Add(moved);
            }
        }

        private void InvalidateItem(int index)
        {
            _list.InvalidateItem(index);
        }

        private void ListMouseDown(object sender, MouseEventArgs e)
        {
            // 星标优先命中：命中星标时不进入复制 / 编辑 / 拖动排序流程
            if (e.Button == MouseButtons.Left)
            {
                int si = _list.StarFromPoint(e.Location);
                if (si >= 0)
                {
                    _pressOnStar = true;
                    _pressStarIndex = si;
                    _pressOnItem = false;
                    _dragStarted = false;
                    _pressIndex = -1;
                    _dropIndex = -1;
                    _hoverIndex = si;
                    InvalidateItem(si);
                    return;
                }
            }
            ResetStarPress();

            int idx = _list.IndexFromPoint(e.Location);
            if (idx < 0 || idx >= _view.Count)
            {
                _hoverIndex = -1;
                if (e.Button == MouseButtons.Right) _menuIndex = -1;
                _list.Invalidate();
                if (e.Button == MouseButtons.Left) DragWindow();
                return;
            }

            _hoverIndex = idx;
            if (e.Button == MouseButtons.Right) _menuIndex = idx; // 锁定右键目标，菜单里点编辑/删除不再依赖悬停状态
            InvalidateItem(idx);

            if (e.Button == MouseButtons.Left)
            {
                // 先记录按下位置，松手时再根据是否发生拖动决定「复制」还是「排序」
                _pressOnItem = true;
                _dragStarted = false;
                _pressPoint = e.Location;
                _pressIndex = idx;
                _dropIndex = idx;
            }
        }

        private void ListDoubleClick(object sender, EventArgs e)
        {
            Point mp = _list.PointToClient(Cursor.Position);
            if (_list.StarFromPoint(mp) >= 0) return; // 星标区域双击不进入编辑
            int idx = _list.IndexFromPoint(mp);
            if (idx < 0) idx = _hoverIndex;
            if (idx >= 0 && idx < _view.Count) EditItem(idx);
        }

        private void SearchKeyDown(object sender, KeyEventArgs e)
        {
            // 有挂起的去抖过滤先落地，保证方向键 / 回车基于最新结果
            if (_filterTimer != null && _filterTimer.Enabled) ApplyFilterNow();

            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            {
                if (_view.Count == 0) return;
                int old = _hoverIndex;
                if (e.KeyCode == Keys.Down) _hoverIndex = Math.Min(_hoverIndex + 1, _view.Count - 1);
                else _hoverIndex = _hoverIndex <= 0 ? 0 : _hoverIndex - 1;
                if (old >= 0) InvalidateItem(old);
                InvalidateItem(_hoverIndex);
                EnsureVisible(_hoverIndex);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                if (_hoverIndex >= 0 && _hoverIndex < _view.Count)
                {
                    PhraseItem it = _view[_hoverIndex];
                    if (!string.IsNullOrEmpty(it.Answer)) CopyToClipboard(it.Answer);
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                if (_searchBox.Text.Length > 0) { _searchBox.Text = ""; ApplyFilterNow(); }
                else HideToTray();
                e.Handled = true;
            }
        }

        private void EnsureVisible(int index)
        {
            if (index < 0) return;
            _list.EnsureVisibleIndex(index);
        }

        internal int HoverIndex { get { return _hoverIndex; } }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == _showMsgId && _showMsgId != 0)
            {
                ShowWindow();
                m.Result = IntPtr.Zero;
                return;
            }

            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if (m.Result.ToInt32() == 1)
                {
                    int lp = m.LParam.ToInt32();
                    int sx = (short)(lp & 0xFFFF);
                    int sy = (short)((lp >> 16) & 0xFFFF);
                    Point p = PointToClient(new Point(sx, sy));

                    int b = ResizeBorder;
                    int g = CornerGrip;
                    int cw = ClientSize.Width;
                    int ch = ClientSize.Height;
                    bool left = p.X < b;
                    bool right = p.X >= cw - b;
                    bool top = p.Y < b;
                    bool bottom = p.Y >= ch - b;
                    bool nearLeft = p.X < g;
                    bool nearRight = p.X >= cw - g;
                    bool nearTop = p.Y < g;
                    bool nearBottom = p.Y >= ch - g;

                    if (nearTop && nearLeft) m.Result = (IntPtr)HTTOPLEFT;
                    else if (nearTop && nearRight) m.Result = (IntPtr)HTTOPRIGHT;
                    else if (nearBottom && nearLeft) m.Result = (IntPtr)HTBOTTOMLEFT;
                    else if (nearBottom && nearRight) m.Result = (IntPtr)HTBOTTOMRIGHT;
                    else if (left) m.Result = (IntPtr)HTLEFT;
                    else if (right) m.Result = (IntPtr)HTRIGHT;
                    else if (top) m.Result = (IntPtr)HTTOP;
                    else if (bottom) m.Result = (IntPtr)HTBOTTOM;
                }
                return;
            }

            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                HotkeyShow();
                return;
            }

            const int WM_MOUSEWHEEL = 0x020A;
            if (m.Msg == WM_MOUSEWHEEL && _list != null && _view.Count > 0)
            {
                Point pos = _list.PointToClient(Cursor.Position);
                if (_list.ClientRectangle.Contains(pos))
                {
                    int delta = (short)((long)m.WParam >> 16);
                    _list.ScrollBy(delta > 0 ? -2 : 2);
                    if (!_dragStarted) _hoverIndex = _list.IndexFromPoint(pos);
                    _list.Invalidate();
                    return;
                }
            }
            base.WndProc(ref m);
        }

        // ================= 复制 =================

        private void CopyToClipboard(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    Clipboard.SetText(text);
                    ShowToast("已复制回答");
                    return;
                }
                catch
                {
                    System.Threading.Thread.Sleep(40);
                }
            }
            ShowToast("复制失败，剪贴板被占用");
        }

        private static Bitmap _clipImageAlive;

        // 点击缩略图复制图片：位图 + PNG 流双格式，微信/QQ/钉钉都能直接粘贴
        private void CopyImageToClipboard(PhraseItem item, int index)
        {
            if (item == null || item.Images == null || index < 0 || index >= item.Images.Count) return;
            byte[] data = Fkb.GetBytes(item.SourcePath, item.Images[index]);
            if (data == null || data.Length == 0) { ShowToast("图片读取失败"); return; }

            Bitmap bmp = null;
            try
            {
                using (var ms = new MemoryStream(data)) bmp = new Bitmap(ms);
            }
            catch { bmp = null; }
            if (bmp == null) { ShowToast("图片读取失败"); return; }

            for (int i = 0; i < 6; i++)
            {
                try
                {
                    var dp = new DataObject();
                    dp.SetImage(bmp);
                    dp.SetData("PNG", false, data);
                    Clipboard.SetDataObject(dp, true);
                    _clipImageAlive = bmp;
                    ShowToast(item.Images.Count > 1 ? "已复制第 " + (index + 1) + " 张图片" : "已复制图片");
                    return;
                }
                catch
                {
                    System.Threading.Thread.Sleep(40);
                }
            }
            bmp.Dispose();
            ShowToast("复制失败，剪贴板被占用");
        }

        private void ShowToast(string message)
        {
            _toastTimer.Stop();
            _toast.Text = message;
            Size sz = TextRenderer.MeasureText(message, _toast.Font);
            int w = sz.Width + 26;
            int h = sz.Height + 16;
            _toast.Size = new Size(w, h);
            _toast.Location = new Point((ClientSize.Width - w) / 2, ClientSize.Height - h - BottomBarHeight - 2);
            _toast.Visible = true;
            _toast.BringToFront();
            _toast.Invalidate();
            _toastTimer.Start();
        }

        // ================= 增删改 =================

        // ---------- 图片与单文件容器 ----------

        // 把编辑窗里的图片清单落到待写入区，返回该条目的图片名列表
        private List<string> ApplyDialogImages(EditDialog dlg, string libPath)
        {
            var names = new List<string>();
            if (dlg == null || dlg.ResultImages == null) return names;
            foreach (EditImage img in dlg.ResultImages)
            {
                if (img == null) continue;
                if (img.IsNew && img.Data != null && img.Data.Length > 0)
                {
                    string nm = Fkb.NewImageName();
                    Fkb.AddPending(libPath, nm, img.Data);
                    names.Add(nm);
                }
                else if (!string.IsNullOrEmpty(img.Name))
                {
                    names.Add(img.Name);
                }
            }
            return names;
        }

        private bool AskUpgradeLibrary(string libPath)
        {
            if (string.IsNullOrEmpty(libPath) || Fkb.IsFkb(libPath)) return false;
            string baseName = Path.GetFileNameWithoutExtension(libPath);
            string msg = "图片需要单文件容器保存。\r\n\r\n是否把「" + baseName + "」升级为 " + baseName + Fkb.Ext + " ？\r\n\r\n"
                + "· 全部话术文字原样保留\r\n"
                + "· 图片打包进同一个文件，不产生任何外部引用\r\n"
                + "· 原 " + Path.GetFileName(libPath) + " 会被自动移除";
            return MessageBox.Show(this, msg, "速答", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        // 把一个 XML 库整体转成 .fkb：先写新容器成功，再移除旧文件
        private string ConvertLibraryToFkb(string libPath)
        {
            if (string.IsNullOrEmpty(libPath) || Fkb.IsFkb(libPath)) return libPath;
            string dir = Path.GetDirectoryName(libPath);
            string baseName = Path.GetFileNameWithoutExtension(libPath);
            string target = Path.Combine(dir, baseName + Fkb.Ext);
            int n = 2;
            while (File.Exists(target))
            {
                target = Path.Combine(dir, baseName + " (" + n + ")" + Fkb.Ext);
                n++;
            }

            var items = new List<PhraseItem>();
            foreach (PhraseItem it in _all)
                if (it != null && string.Equals(it.SourcePath ?? "", libPath, StringComparison.OrdinalIgnoreCase))
                    items.Add(it);

            Fkb.RebindPending(libPath, target);
            // 直接落盘容器，不走 WriteLibrary：此处尚未把新图写进条目，不能清空待写图片
            try { File.WriteAllBytes(target, Fkb.BuildArchive(target, BuildBookXml(items), items)); }
            catch { }
            if (!File.Exists(target))
            {
                Fkb.RebindPending(target, libPath);
                ShowToast("升级单文件容器失败");
                return libPath;
            }

            foreach (PhraseItem it in items) it.SourcePath = target;
            int pos = _collectionPaths.IndexOf(libPath);
            if (pos >= 0) _collectionPaths[pos] = target;
            if (string.Equals(_currentLib ?? "", Path.GetFileName(libPath), StringComparison.OrdinalIgnoreCase))
            {
                _currentLib = Path.GetFileName(target);
                _libPill.Text = baseName;
                _libPill.Invalidate();
            }
            try { if (File.Exists(libPath)) File.Delete(libPath); } catch { }
            return target;
        }

        private void AddItem()
        {
            if (_collectionMode)
            {
                ShowToast("话术合集不支持新增，请先选择具体话术库");
                return;
            }
            if (string.IsNullOrEmpty(_currentLib))
            {
                ShowToast("没有可写入的话术库");
                return;
            }

            string libPath = Path.Combine(_appDir, _currentLib);
            var draft = new PhraseItem { SourcePath = libPath };
            using (var dlg = new EditDialog("新增问答", draft, libPath))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string q = (dlg.Question ?? "").Trim();
                string a = (dlg.Answer ?? "").Trim();

                // 新图片先登记到待写入区，再决定是否把库升级为单文件容器
                List<string> imgNames = ApplyDialogImages(dlg, libPath);
                string targetLib = libPath;
                if (imgNames.Count > 0 && !Fkb.IsFkb(libPath))
                {
                    if (AskUpgradeLibrary(libPath)) targetLib = ConvertLibraryToFkb(libPath);
                    else
                    {
                        imgNames.Clear();
                        Fkb.ClearPending(libPath);
                        ShowToast("未升级单文件容器，图片未保存");
                    }
                }

                if (q.Length == 0 && a.Length == 0 && imgNames.Count == 0) return;

                if (!string.Equals(_currentLib ?? "", Path.GetFileName(targetLib), StringComparison.OrdinalIgnoreCase))
                {
                    _currentLib = Path.GetFileName(targetLib);
                    _libPill.Text = Path.GetFileNameWithoutExtension(_currentLib);
                    _libPill.Invalidate();
                }

                // 新增条目插入到库最前面（索引 0），默认未收藏
                var fresh = new PhraseItem { Question = q, Answer = a, Favorite = false, SourcePath = targetLib, Images = imgNames };
                _all.Insert(0, fresh);
                SaveLibrary();
                if (_searchBox.Text.Length > 0) _searchBox.Text = "";
                _contentVersion++;
                ApplyFilter();
                int ni = _view.IndexOf(fresh);
                _hoverIndex = ni >= 0 ? ni : (_view.Count > 0 ? 0 : -1);
                if (ni > 0) _list.EnsureVisibleIndex(ni);
                _list.Invalidate();
                ShowToast("已新增到最前面（未收藏）");
            }
        }

        private void EditItem(int index)
        {
            if (index < 0 || index >= _view.Count) return;
            PhraseItem item = _view[index];

            string libPath = item.SourcePath;
            if (string.IsNullOrEmpty(libPath) && !string.IsNullOrEmpty(_currentLib))
                libPath = Path.Combine(_appDir, _currentLib);

            var draft = new PhraseItem
            {
                Question = item.Question,
                Answer = item.Answer,
                Favorite = item.Favorite,
                SourcePath = libPath,
                Images = new List<string>(item.Images ?? new List<string>())
            };

            using (var dlg = new EditDialog("编辑问答", draft, libPath))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string q = (dlg.Question ?? "").Trim();
                string a = (dlg.Answer ?? "").Trim();

                List<string> imgNames = ApplyDialogImages(dlg, libPath);
                string targetLib = libPath;
                if (dlg.HasNewImages && !Fkb.IsFkb(libPath) && !string.IsNullOrEmpty(libPath))
                {
                    if (AskUpgradeLibrary(libPath)) targetLib = ConvertLibraryToFkb(libPath);
                    else
                    {
                        // 拒绝升级：只保留原有图片，新增图片丢弃
                        imgNames = new List<string>(item.Images ?? new List<string>());
                        Fkb.ClearPending(libPath);
                        ShowToast("未升级单文件容器，新增图片未保存");
                    }
                }

                if (q.Length == 0 && a.Length == 0 && imgNames.Count == 0)
                {
                    if (MessageBox.Show("问题和回答都为空，是否删除这条？", "话术", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        _all.Remove(item);
                }
                else
                {
                    item.Question = q;
                    item.Answer = a;
                    item.Images = imgNames;
                    if (!string.IsNullOrEmpty(targetLib)) item.SourcePath = targetLib;
                }
                item.MeasWidth = -1;
                SaveLibrary();
                _contentVersion++;
                ApplyFilter();
                _list.Invalidate();
                ShowToast("已保存");
            }
        }

        private void DeleteItem(int index)
        {
            if (index < 0 || index >= _view.Count) return;
            PhraseItem item = _view[index];
            string tip = Shorten(item.Question, 20);
            if (MessageBox.Show("删除这条问答？\r\n\r\n" + tip, "话术", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            _all.Remove(item);
            SaveLibrary();
            _contentVersion++;
            ApplyFilter();
            _hoverIndex = -1;
            _list.Invalidate();
        }

        // ================= 检索 =================

        // 输入去抖：用户连续输入时延迟 180ms 再过滤，停顿后只过滤一次
        private void ScheduleFilter()
        {
            // 清空（Esc / 清除按钮 / 程序内清空）走立即刷新，不延迟
            if ((_searchBox.Text ?? "").Length == 0) { ApplyFilterNow(); return; }
            if (_filterTimer == null) { ApplyFilter(); return; }
            _filterTimer.Stop();
            _filterTimer.Start();
        }

        // 立即刷新，并丢弃挂起的去抖任务
        private void ApplyFilterNow()
        {
            if (_filterTimer != null) _filterTimer.Stop();
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string q = (_searchBox.Text ?? "").Trim().ToLowerInvariant();

            _list.HoverStarIndex = -1;

            // 查询串与库内容都没变：视图与排版完全一致，只回顶部，不重排也不重测
            if (string.Equals(q, _lastFilterQuery, StringComparison.Ordinal) && _contentVersion == _lastFilterVersion)
            {
                _list.ResetScrollOnly();
                _hoverIndex = _view.Count > 0 ? 0 : -1;
                _list.Invalidate();
                return;
            }
            _lastFilterQuery = q;
            _lastFilterVersion = _contentVersion;

            _view.Clear();

            // 视图固定「收藏在前、未收藏在后」，两组内部各自保持库内既有顺序（稳定排序）
            _favBuf.Clear();
            _otherBuf.Clear();
            foreach (PhraseItem it in _all)
            {
                if (q.Length > 0 && !Matches(it, q)) continue;
                if (it.Favorite) _favBuf.Add(it);
                else _otherBuf.Add(it);
            }
            _view.AddRange(_favBuf);
            _view.AddRange(_otherBuf);

            // 结果集变化：置排版脏标记并回到顶部，实际测量推迟到绘制时一次完成
            _list.ReloadViewAtTop();

            _hoverIndex = _view.Count > 0 ? 0 : -1;
            _list.Invalidate();
        }

        // 后台预热拼音首字母缓存，避免首次输入才付出全量编码代价
        private void WarmInitialsAsync()
        {
            try
            {
                List<PhraseItem> snapshot = new List<PhraseItem>(_all);
                System.Threading.ThreadPool.QueueUserWorkItem(delegate(object state)
                {
                    try
                    {
                        foreach (PhraseItem it in snapshot)
                        {
                            if (it == null) continue;
                            string a = it.QuestionInitials;
                            string b = it.AnswerInitials;
                            if (a == null || b == null) break;
                        }
                    }
                    catch { }
                });
            }
            catch { }
        }

        // 按「收藏在前、未收藏在后」稳定重排当前视图（组内相对顺序不变）
        private void RebuildViewGrouping()
        {
            if (_view.Count <= 1) return;
            _favBuf.Clear();
            _otherBuf.Clear();
            foreach (PhraseItem it in _view)
            {
                if (it.Favorite) _favBuf.Add(it);
                else _otherBuf.Add(it);
            }
            _view.Clear();
            _view.AddRange(_favBuf);
            _view.AddRange(_otherBuf);
        }

        // 点击卡片右上角五角星：切换收藏状态并立即写回 XML
        private void ToggleFavorite(int viewIndex)
        {
            if (viewIndex < 0 || viewIndex >= _view.Count) return;
            PhraseItem item = _view[viewIndex];
            item.Favorite = !item.Favorite;

            RebuildViewGrouping();
            // 无搜索筛选时同步库内顺序，保证下次启动分组结果与当前视图一致（合集模式保持原库顺序）
            if (!_collectionMode && _view.Count == _all.Count)
            {
                _all.Clear();
                _all.AddRange(_view);
            }
            SaveLibrary();

            _contentVersion++;
            _list.ReloadView();

            int ni = _view.IndexOf(item);
            _hoverIndex = ni;
            if (ni >= 0) _list.EnsureVisibleIndex(ni);
            _list.Invalidate();
            _list.HoverStarIndex = ni;
            ShowToast(item.Favorite ? "已收藏，置顶显示" : "已取消收藏");
        }

        // 拖动落点所在区域决定拖动后的收藏状态
        private bool FavoriteAtDrop(int dropView, int fromView)
        {
            if (fromView < 0 || fromView >= _view.Count) return false;
            bool current = _view[fromView].Favorite;
            if (dropView < 0) return current;
            if (dropView == fromView || dropView == fromView + 1) return current; // 原地松手不改变收藏状态
            if (_view.Count == 0) return current;
            if (dropView >= _view.Count) return _view[_view.Count - 1].Favorite;  // 落在末尾：跟随最后一项
            return _view[dropView].Favorite;                                      // 落在某张卡片上：跟随该卡片所在区域
        }

        private static bool Matches(PhraseItem it, string query)
        {
            string q = it.Question ?? "";
            string a = it.Answer ?? "";

            if (q.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (a.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;

            // 拼音首字母走条目级缓存，不再每次按键整串重算
            if (it.QuestionInitials.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (it.AnswerInitials.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        internal static string OneLine(string s)
        {
            return (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        }

        private static string Shorten(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= max ? s : s.Substring(0, max) + "…";
        }

        // ================= 知识库 =================

        private List<string> GetLibraryFiles()
        {
            var result = new List<string>();
            try
            {
                foreach (string pattern in new string[] { "*.xml", "*.fkb" })
                {
                    foreach (string f in Directory.GetFiles(_appDir, pattern))
                    {
                        if (string.Equals(Path.GetFileName(f), ConfigFileName, StringComparison.OrdinalIgnoreCase)) continue;
                        string name = Path.GetFileName(f);
                        if (result.Contains(name)) continue;
                        result.Add(name);
                    }
                }
            }
            catch { }
            result.Sort(StringComparer.CurrentCultureIgnoreCase);
            return result;
        }

        private void EnsureLibraries()
        {
            if (GetLibraryFiles().Count > 0) return;

            string path = Path.Combine(_appDir, "话术.xml");
            if (File.Exists(path)) return;

            var demo = new List<PhraseItem>();
            demo.Add(new PhraseItem { Question = "问候开场", Answer = "你好，请问有什么可以帮您？" });
            demo.Add(new PhraseItem { Question = "查询等待", Answer = "稍等，我马上帮您查询。" });
            demo.Add(new PhraseItem { Question = "处理完成", Answer = "感谢您的耐心等待，我已经为您处理好了。" });
            demo.Add(new PhraseItem { Question = "致歉安抚", Answer = "非常抱歉给您带来不便，我们会尽快改进。" });
            demo.Add(new PhraseItem { Question = "结束语", Answer = "请问还有其他可以帮您的吗？" });
            demo.Add(new PhraseItem { Question = "订单时效", Answer = "订单已经为您提交，预计1-3个工作日送达。" });
            demo.Add(new PhraseItem { Question = "反馈跟进", Answer = "您的反馈我已经记录，会尽快跟进处理。" });

            WriteLibrary(path, demo);
            _currentLib = "话术.xml";
        }

        private string ResolveInitialLibrary()
        {
            List<string> libs = GetLibraryFiles();
            if (libs.Count == 0) return "";

            if (!string.IsNullOrEmpty(_currentLib))
            {
                foreach (string l in libs)
                {
                    if (string.Equals(l, _currentLib, StringComparison.OrdinalIgnoreCase)) return l;
                }
            }
            return libs[0];
        }

        private void SwitchLibrary(string fileName, bool notify)
        {
            if (string.IsNullOrEmpty(fileName)) return;

            // 话术合集：不写入配置，CurrentLibrary 始终保留具体库
            if (string.Equals(fileName, CollectionName, StringComparison.OrdinalIgnoreCase))
            {
                LoadCollection();
                if (notify) ShowToast("已切换到" + CollectionName + "（共 " + _all.Count + " 条）");
                return;
            }

            string path = Path.Combine(_appDir, fileName);
            if (!File.Exists(path)) return;

            _collectionMode = false;
            _collectionPaths.Clear();
            _collectionCounts.Clear();

            _all.Clear();
            List<PhraseItem> loaded = ReadLibrary(path);
            foreach (PhraseItem it in loaded) it.SourcePath = path;
            _all.AddRange(loaded);

            _currentLib = fileName;
            _libPill.Text = Path.GetFileNameWithoutExtension(fileName);
            _libPill.Invalidate();

            _searchBox.Text = "";
            _contentVersion++;
            ApplyFilterNow();
            WarmInitialsAsync();
            _hoverIndex = _view.Count > 0 ? 0 : -1;
            _list.Invalidate();

            SaveConfig();
            if (notify) ShowToast("已切换到 " + Path.GetFileNameWithoutExtension(fileName));
        }

        private void ShowLibraryMenu()
        {
            if (_libMenu == null)
            {
                _libMenu = new ContextMenuStrip();
                _libMenu.Font = new Font("Microsoft YaHei UI", 9.5f);
                _libMenu.ShowImageMargin = false;
                _libMenu.MinimumSize = new Size(180, 0);
            }

            ContextMenuStrip menu = _libMenu;
            menu.Items.Clear();

            List<string> libs = GetLibraryFiles();
            if (libs.Count == 0)
            {
                ToolStripItem empty = menu.Items.Add("（暂无知识库）");
                empty.Enabled = false;
            }
            else
            {
                // 固定首项：话术合集（跨库统一检索）
                string colTitle = (_collectionMode ? "✓  ☆  " : "☆  ") + CollectionName + "（" + libs.Count + " 个库）";
                var colItem = (ToolStripMenuItem)menu.Items.Add(colTitle);
                colItem.Tag = CollectionName;
                if (_collectionMode) colItem.Font = new Font(menu.Font, FontStyle.Bold);
                colItem.ForeColor = _collectionMode ? Color.FromArgb(0, 120, 215) : Color.FromArgb(30, 30, 30);
                colItem.Click += (s, e) => RunAfterMenuClosed(() => SwitchLibrary(CollectionName, true));
                menu.Items.Add(new ToolStripSeparator());

                foreach (string lib in libs)
                {
                    bool isCur = !_collectionMode && string.Equals(lib, _currentLib, StringComparison.OrdinalIgnoreCase);
                    var item = (ToolStripMenuItem)menu.Items.Add((isCur ? "✓  " : "     ") + Path.GetFileNameWithoutExtension(lib));
                    item.Tag = lib;
                    if (isCur) item.Font = new Font(menu.Font, FontStyle.Bold);
                    item.ForeColor = isCur ? Color.FromArgb(0, 120, 215) : Color.FromArgb(30, 30, 30);
                    string libPath = lib;
                    item.Click += (s, e) => RunAfterMenuClosed(() => SwitchLibrary(libPath, true));
                }
            }

            menu.Items.Add(new ToolStripSeparator());
            ToolStripItem import = menu.Items.Add("导入 XML 知识库…");
            import.Click += (s, e) => RunAfterMenuClosed(ImportLibrary);

            menu.Show(this, PointToClient(Cursor.Position));
        }

        private void ImportLibrary()
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "选择 XML 知识库文件";
                ofd.Filter = "XML 文件 (*.xml)|*.xml";
                ofd.InitialDirectory = _appDir;
                ofd.Multiselect = false;

                if (ofd.ShowDialog(this) != DialogResult.OK) return;

                string src = ofd.FileName;
                if (string.Equals(Path.GetFileName(src), ConfigFileName, StringComparison.OrdinalIgnoreCase))
                {
                    ShowToast("这是配置文件，不能作为知识库");
                    return;
                }

                List<PhraseItem> items = ReadLibrary(src);
                if (items.Count == 0)
                {
                    ShowToast("该文件里没有解析到话术");
                    return;
                }

                string target = src;
                if (!string.Equals(Path.GetDirectoryName(src), _appDir, StringComparison.OrdinalIgnoreCase))
                {
                    string name = Path.GetFileNameWithoutExtension(src);
                    target = Path.Combine(_appDir, name + ".xml");
                    int n = 2;
                    while (File.Exists(target))
                    {
                        target = Path.Combine(_appDir, name + "(" + n + ").xml");
                        n++;
                    }
                    try { File.Copy(src, target, false); }
                    catch (Exception ex)
                    {
                        ShowToast("导入失败：" + ex.Message);
                        return;
                    }
                }

                SwitchLibrary(Path.GetFileName(target), false);
                ShowToast("已导入 " + items.Count + " 条问答");
            }
        }

        private void OpenDataFile()
        {
            string path = Path.Combine(_appDir, _currentLib);
            if (!File.Exists(path)) return;
            try { System.Diagnostics.Process.Start("notepad.exe", "\"" + path + "\""); }
            catch { ShowToast("无法打开数据文件"); }
        }

        private void OpenFolder()
        {
            try { System.Diagnostics.Process.Start("explorer.exe", "\"" + _appDir + "\""); }
            catch { }
        }

        // ================= 数据读写 =================

        private static List<PhraseItem> ReadLibrary(string path)
        {
            var list = new List<PhraseItem>();
            XmlDocument doc = null;

            try
            {
                if (Fkb.IsFkb(path))
                {
                    doc = Fkb.LoadXml(path);
                }
                else
                {
                    doc = new XmlDocument();
                    doc.PreserveWhitespace = false;
                    doc.Load(path);
                }
            }
            catch
            {
                try
                {
                    string raw = File.ReadAllText(path, new UTF8Encoding(false));
                    int idx = raw.IndexOf("?>", StringComparison.Ordinal);
                    if (idx >= 0) raw = raw.Substring(idx + 2);
                    doc = new XmlDocument();
                    doc.PreserveWhitespace = false;
                    doc.LoadXml(raw.Trim());
                }
                catch { doc = null; }
            }

            if (doc == null)
            {
                // 兜底：按行读取纯文本
                try
                {
                    foreach (string line in File.ReadAllLines(path))
                    {
                        string t = line.Trim();
                        if (t.Length > 0) list.Add(new PhraseItem { Question = "", Answer = t });
                    }
                }
                catch { }
                return list;
            }

            try
            {
                XmlNodeList items = doc.SelectNodes("//Item");
                if (items != null && items.Count > 0)
                {
                    foreach (XmlNode it in items)
                    {
                        XmlNode q = it.SelectSingleNode("Question");
                        XmlNode a = it.SelectSingleNode("Answer");
                        string qs = q != null ? q.InnerText : "";
                        string asr = a != null ? a.InnerText : "";
                        if (qs.Length == 0 && asr.Length == 0) continue;
                        bool fav = false;
                        string cat = "";
                        if (it.Attributes != null)
                        {
                            XmlAttribute af = it.Attributes["Favorite"];
                            if (af != null && string.Equals((af.Value ?? "").Trim(), "true", StringComparison.OrdinalIgnoreCase))
                                fav = true;
                            XmlAttribute ac = it.Attributes["Category"];
                            if (ac != null) cat = ac.Value ?? "";
                        }
                        var imgs = new List<string>();
                        XmlNode imNode = it.SelectSingleNode("Images");
                        if (imNode != null)
                        {
                            foreach (XmlNode ic in imNode.ChildNodes)
                            {
                                if (ic.Attributes == null) continue;
                                XmlAttribute an = ic.Attributes["Name"];
                                if (an == null || string.IsNullOrEmpty(an.Value)) continue;
                                if (!imgs.Contains(an.Value)) imgs.Add(an.Value);
                            }
                        }
                        list.Add(new PhraseItem { Question = qs, Answer = asr, Favorite = fav, Category = cat, Images = imgs });
                    }
                    return list;
                }

                // 兼容旧格式 <Phrase>
                XmlNodeList phrases = doc.SelectNodes("//Phrase");
                if (phrases != null && phrases.Count > 0)
                {
                    foreach (XmlNode p in phrases)
                    {
                        string t = p.InnerText;
                        if (string.IsNullOrEmpty(t)) continue;
                        bool pf = false;
                        string pc = "";
                        if (p.Attributes != null)
                        {
                            XmlAttribute af2 = p.Attributes["Favorite"];
                            if (af2 != null && string.Equals((af2.Value ?? "").Trim(), "true", StringComparison.OrdinalIgnoreCase))
                                pf = true;
                            XmlAttribute ac2 = p.Attributes["Category"];
                            if (ac2 != null) pc = ac2.Value ?? "";
                        }
                        list.Add(new PhraseItem { Question = "", Answer = t, Favorite = pf, Category = pc });
                    }
                    return list;
                }

                // 兜底：任意叶子节点
                XmlNodeList leaves = doc.SelectNodes("//*[not(*)]");
                if (leaves != null)
                {
                    foreach (XmlNode leaf in leaves)
                    {
                        if (leaf.Name == "Question" || leaf.Name == "Answer") continue;
                        string t = leaf.InnerText;
                        if (string.IsNullOrWhiteSpace(t)) continue;
                        list.Add(new PhraseItem { Question = Shorten(OneLine(t), 12), Answer = t });
                    }
                }
            }
            catch { }

            return list;
        }

        // 生成 book.xml 字节（UTF-8 无 BOM）：文字与图片清单都在这里，图片本体交给容器
        private static byte[] BuildBookXml(List<PhraseItem> items)
        {
            var xws = new XmlWriterSettings();
            xws.Indent = true;
            xws.IndentChars = "  ";
            xws.Encoding = new UTF8Encoding(false);

            using (var ms = new MemoryStream())
            {
                using (var w = XmlWriter.Create(ms, xws))
                {
                    w.WriteStartDocument();
                    w.WriteStartElement("PhraseBook");
                    w.WriteAttributeString("Version", "3");
                    w.WriteStartElement("Phrases");
                    foreach (PhraseItem it in items)
                    {
                        w.WriteStartElement("Item");
                        if (!string.IsNullOrEmpty(it.Category)) w.WriteAttributeString("Category", it.Category);
                        if (it.Favorite) w.WriteAttributeString("Favorite", "true");
                        w.WriteStartElement("Question");
                        w.WriteString(it.Question ?? "");
                        w.WriteEndElement();
                        w.WriteStartElement("Answer");
                        w.WriteCData(it.Answer ?? "");
                        w.WriteEndElement();
                        if (it.Images != null && it.Images.Count > 0)
                        {
                            w.WriteStartElement("Images");
                            foreach (string n in it.Images)
                            {
                                if (string.IsNullOrEmpty(n)) continue;
                                w.WriteStartElement("Image");
                                w.WriteAttributeString("Name", n);
                                w.WriteEndElement();
                            }
                            w.WriteEndElement();
                        }
                        w.WriteEndElement();
                    }
                    w.WriteEndElement();
                    w.WriteEndElement();
                    w.WriteEndDocument();
                }
                return ms.ToArray();
            }
        }

        private static void WriteLibrary(string path, List<PhraseItem> items)
        {
            string tmp = path + ".tmpwrite";
            try
            {
                byte[] bookXml = BuildBookXml(items);
                // .fkb 走 ZIP 容器：文字与图片同处一个文件，不产生任何外部引用
                byte[] payload = Fkb.IsFkb(path) ? Fkb.BuildArchive(path, bookXml, items) : bookXml;

                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                    fs.Write(payload, 0, payload.Length);

                // 临时文件原子替换：写成功后再替换正式文件，避免中途异常损坏原库
                bool moved = false;
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, null); moved = true; }
                    catch { }
                }
                if (!moved)
                {
                    try { File.Copy(tmp, path, true); moved = true; }
                    catch { }
                }
                if (!moved)
                {
                    try { File.Move(tmp, path); moved = true; }
                    catch { }
                }
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                if (moved && Fkb.IsFkb(path)) Fkb.ClearPending(path);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        private void SaveLibrary()
        {
            // 合集模式：只回写发生变化的来源库，其它库文件保持原样
            if (_collectionMode) { SaveCollectionChanges(); return; }

            if (string.IsNullOrEmpty(_currentLib)) return;
            WriteLibrary(Path.Combine(_appDir, _currentLib), _all);
        }

        // 记录条目当前状态作为快照
        private static void Snapshot(PhraseItem it)
        {
            if (it == null) return;
            it.SnapQuestion = it.Question ?? "";
            it.SnapAnswer = it.Answer ?? "";
            it.SnapFavorite = it.Favorite;
            it.SnapCategory = it.Category ?? "";
            it.SnapImages = new List<string>(it.Images ?? new List<string>());
            it.HasSnapshot = true;
        }

        private static bool ChangedSinceSnapshot(PhraseItem it)
        {
            if (it == null) return false;
            if (!it.HasSnapshot) return true;
            if (!string.Equals(it.Question ?? "", it.SnapQuestion ?? "", StringComparison.Ordinal)) return true;
            if (!string.Equals(it.Answer ?? "", it.SnapAnswer ?? "", StringComparison.Ordinal)) return true;
            if (it.Favorite != it.SnapFavorite) return true;
            if (!string.Equals(it.Category ?? "", it.SnapCategory ?? "", StringComparison.Ordinal)) return true;
            List<string> now = it.Images ?? new List<string>();
            List<string> was = it.SnapImages ?? new List<string>();
            if (now.Count != was.Count) return true;
            for (int i = 0; i < now.Count; i++)
            {
                if (!string.Equals(now[i] ?? "", was[i] ?? "", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        // 加载话术合集：合并当前目录全部 XML（库间按文件名排序，库内保持原序）
        private void LoadCollection()
        {
            _collectionMode = true;
            _collectionPaths.Clear();
            _collectionCounts.Clear();
            _all.Clear();

            foreach (string lib in GetLibraryFiles())
            {
                string full = Path.Combine(_appDir, lib);
                List<PhraseItem> items = ReadLibrary(full);
                foreach (PhraseItem it in items)
                {
                    it.SourcePath = full;
                    Snapshot(it);
                }
                _all.AddRange(items);
                if (!_collectionPaths.Contains(full)) _collectionPaths.Add(full);
                _collectionCounts[full] = items.Count;
            }

            _libPill.Text = CollectionName;
            _libPill.Invalidate();

            // 清空搜索框不再触发一次 ApplyFilter：quiet 赋值后只过滤一次
            _searchBox.Text = "";
            _contentVersion++;
            ApplyFilterNow();
            WarmInitialsAsync();
            _hoverIndex = _view.Count > 0 ? 0 : -1;
            _list.Invalidate();
        }

        // 合集模式保存：按来源库分组，仅当该库内容变化时才写入
        private void SaveCollectionChanges()
        {
            var groups = new Dictionary<string, List<PhraseItem>>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (PhraseItem it in _all)
            {
                string p = it.SourcePath;
                if (string.IsNullOrEmpty(p)) continue;
                List<PhraseItem> g;
                if (!groups.TryGetValue(p, out g)) { g = new List<PhraseItem>(); groups[p] = g; order.Add(p); }
                g.Add(it);
            }

            var allPaths = new List<string>(_collectionPaths);
            foreach (string p in order) if (!allPaths.Contains(p)) allPaths.Add(p);

            foreach (string p in allPaths)
            {
                List<PhraseItem> g;
                if (!groups.TryGetValue(p, out g)) g = new List<PhraseItem>();

                int origCount;
                if (!_collectionCounts.TryGetValue(p, out origCount)) origCount = -1;

                bool changed = (origCount != g.Count);
                if (!changed)
                {
                    foreach (PhraseItem it in g)
                    {
                        if (ChangedSinceSnapshot(it)) { changed = true; break; }
                    }
                }
                if (!changed) continue;

                WriteLibrary(p, g);
                foreach (PhraseItem it in g) Snapshot(it);
                _collectionCounts[p] = g.Count;
            }
        }

        // 单条回写：合集模式写其来源库，单库模式写当前库
        private void SaveLibraryItem(PhraseItem item)
        {
            if (_collectionMode)
            {
                SaveCollectionChanges();
                return;
            }
            SaveLibrary();
        }

        private void LoadConfig()
        {
            bool needWrite = false;

            if (!File.Exists(_configPath))
            {
                needWrite = true;
            }
            else
            {
                try
                {
                    var doc = new XmlDocument();
                    doc.Load(_configPath);

                    if (doc.DocumentElement == null || doc.DocumentElement.Name != "Config")
                    {
                        needWrite = true;
                    }
                    else
                    {
                        XmlNode n = doc.SelectSingleNode("/Config/CurrentLibrary");
                        if (n != null) _currentLib = n.InnerText.Trim();

                        n = doc.SelectSingleNode("/Config/TopMost");
                        bool b;
                        if (n != null && bool.TryParse(n.InnerText.Trim(), out b)) _topMost = b;

                        int v;
                        n = doc.SelectSingleNode("/Config/X");
                        if (n != null && int.TryParse(n.InnerText.Trim(), out v)) _winX = v;
                        n = doc.SelectSingleNode("/Config/Y");
                        if (n != null && int.TryParse(n.InnerText.Trim(), out v)) _winY = v;

                        n = doc.SelectSingleNode("/Config/Width");
                        if (n != null && int.TryParse(n.InnerText.Trim(), out v) && v >= MinWinWidth) _winW = v;

                        n = doc.SelectSingleNode("/Config/Height");
                        if (n != null && int.TryParse(n.InnerText.Trim(), out v) && v >= MinWinHeight) _winH = v;
                    }
                }
                catch
                {
                    _winW = DefWinWidth;
                    _winH = DefWinHeight;
                    needWrite = true;
                }
            }

            if (_winW < MinWinWidth) { _winW = DefWinWidth; needWrite = true; }
            if (_winH < MinWinHeight) { _winH = DefWinHeight; needWrite = true; }

            if (needWrite) WriteDefaultConfig();
        }

        private void WriteDefaultConfig()
        {
            try
            {
                var xws = new XmlWriterSettings();
                xws.Indent = true;
                xws.IndentChars = "  ";
                xws.Encoding = new UTF8Encoding(false);

                using (var fs = new FileStream(_configPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var w = XmlWriter.Create(fs, xws))
                {
                    w.WriteStartDocument();
                    w.WriteStartElement("Config");
                    w.WriteElementString("CurrentLibrary", _currentLib ?? "");
                    w.WriteElementString("TopMost", _topMost ? "true" : "false");
                    w.WriteElementString("Width", _winW.ToString());
                    w.WriteElementString("Height", _winH.ToString());
                    w.WriteEndElement();
                }
            }
            catch { }
        }

        private void SaveConfig()
        {
            if (IsHandleCreated)
            {
                Size cs = ClientSize;
                if (cs.Width >= MinWinWidth) _winW = cs.Width;
                if (cs.Height >= MinWinHeight) _winH = cs.Height;
                if (WindowState == FormWindowState.Normal)
                {
                    _winX = Location.X;
                    _winY = Location.Y;
                }
            }

            try
            {
                var xws = new XmlWriterSettings();
                xws.Indent = true;
                xws.IndentChars = "  ";
                xws.Encoding = new UTF8Encoding(false);

                using (var fs = new FileStream(_configPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var w = XmlWriter.Create(fs, xws))
                {
                    w.WriteStartDocument();
                    w.WriteStartElement("Config");
                    w.WriteElementString("CurrentLibrary", _currentLib ?? "");
                    w.WriteElementString("TopMost", _topMost ? "true" : "false");
                    w.WriteElementString("X", (_winX >= 0 ? _winX : (WindowState == FormWindowState.Normal ? Location.X : _winX)).ToString());
                    w.WriteElementString("Y", (_winY >= 0 ? _winY : (WindowState == FormWindowState.Normal ? Location.Y : _winY)).ToString());
                    w.WriteElementString("Width", _winW.ToString());
                    w.WriteElementString("Height", _winH.ToString());
                    w.WriteEndElement();
                }
            }
            catch { }
        }

        // ================= 托盘 =================

        private void BuildTray()
        {
            _tray = new NotifyIcon();
            _tray.Icon = TrayIconFactory.Create();
            _tray.Text = "话术";
            _tray.Visible = true;

            var menu = new ContextMenuStrip();
            menu.Font = new Font("Microsoft YaHei UI", 9.5f);
            menu.ShowImageMargin = false;

            var miShow = menu.Items.Add("显示窗口");
            var miLibs = menu.Items.Add("切换知识库");
            var miImport = menu.Items.Add("导入 XML 知识库…");
            menu.Items.Add(new ToolStripSeparator());
            var miTop = (ToolStripMenuItem)menu.Items.Add("窗口置顶");
            miTop.CheckOnClick = false;
            miTop.Checked = _topMost;
            menu.Items.Add(new ToolStripSeparator());
            var miExit = menu.Items.Add("关闭 / 退出");

            miShow.Click += (s, e) => RunAfterMenuClosed(ShowWindow);
            miLibs.Click += (s, e) => RunAfterMenuClosed(() => { ShowWindow(); ShowLibraryMenu(); });
            miImport.Click += (s, e) => RunAfterMenuClosed(() => { ShowWindow(); ImportLibrary(); });
            miTop.Click += (s, e) => { _topMost = !_topMost; ApplyTopMost(); };
            miExit.Click += (s, e) => RunAfterMenuClosed(ExitApp);

            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += (s, e) => ToggleWindow();
        }

        private void ToggleWindow()
        {
            if (Visible) HideToTray();
            else ShowWindow();
        }

        private void ShowWindow()
        {
            Show();
            TopMost = _topMost;
            try { SetForegroundWindow(Handle); } catch { }
            Activate();
            FocusSearch();
        }

        private void HideToTray()
        {
            SaveConfig();
            Hide();
            if (_firstHide && _tray != null)
            {
                _firstHide = false;
                _tray.BalloonTipTitle = "话术";
                _tray.BalloonTipText = "已收进任务栏右下角图标区（^），右键图标可切换知识库或退出";
                _tray.ShowBalloonTip(1600);
            }
        }

        private void ExitApp()
        {
            _exiting = true;
            try { UnregisterHotKey(Handle, HOTKEY_ID); } catch { }
            SaveConfig();
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }
            Close();
            Application.Exit();
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            SaveConfig();
            if (!_exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
            }
        }

        // ================= 绘图工具 =================

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;

            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static GraphicsPath RoundedPublic(Rectangle r, int radius)
        {
            return Rounded(r, radius);
        }
    }

    /// <summary>开启双缓冲的 ListBox，消除自绘闪烁。</summary>
    /// <summary>自绘卡片列表：整帧离屏双缓冲，悬停只重绘受影响项，彻底消除闪烁。</summary>
    internal sealed class BufferedPanel : Panel
{
    public BufferedPanel()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        DoubleBuffered = true;
        ResizeRedraw = true;
    }
}

    internal sealed class CardList : Control
    {
        public List<PhraseItem> Data;
        public Font FontTitle;
        public Font FontSub;
        public MainForm Host;
        public string EmptyText;

        internal const int PadV = 10;
        internal const int QaGap = 6;
        internal const int ThumbSize = 52;
        internal const int ThumbGap = 6;
        internal const int ImgGap = 9;
        private const int ScrollStep = 58;
        private const int BarWidth = 26;

        private int _scrollY;
        private int[] _heights = new int[0];
        private int[] _tops = new int[0];
        private int _totalHeight;
        private int _measuredWidth = -1;
        private int _measuredCount = -1;
        private bool _measureDirty = true;

        // 测量结果复用：卡片文本与两段高度只测一次，绘制时直接读取
        private string[] _qTexts = new string[0];
        private string[] _aTexts = new string[0];
        private int[] _qh = new int[0];
        private int[] _ah = new int[0];

        // 拖动排序：源条目索引与目标插入位置（-1 表示未在拖动）
        internal int DragSourceIndex = -1;
        internal int DropIndex = -1;

        // 收藏星标：悬停中的星标所在卡片索引（-1 表示无）
        internal int HoverStarIndex = -1;

        // 问题文本右侧为星标预留的宽度
        internal const int StarReserve = 34;

        private Font Ft { get { return FontTitle != null ? FontTitle : Font; } }
        private Font Fs { get { return FontSub != null ? FontSub : Font; } }

        private static TextFormatFlags WrapFlags
        {
            get
            {
                return TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix
                    | TextFormatFlags.TextBoxControl | TextFormatFlags.Left
                    | TextFormatFlags.NoClipping;
            }
        }

        public CardList()
        {
            SetStyle(ControlStyles.UserPaint
                | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = MainForm.PageBg;
        }

        public int Count { get { return Data == null ? 0 : Data.Count; } }

        public int HoverIndex { get { return Host == null ? -1 : Host.HoverIndex; } }

        internal void ResetMeasure()
        {
            ReloadView();
        }

        // 内容集合变化：置排版脏标记，重测一次并保留滚动位置
        internal void ReloadView()
        {
            _measureDirty = true;
            _measuredWidth = -1;
            _measuredCount = -1;
            EnsureMeasure();
            Invalidate();
        }

        // 内容集合变化且需要回到顶部：先置脏再归零，只做一次全量测量
        internal void ReloadViewAtTop()
        {
            _measureDirty = true;
            _measuredWidth = -1;
            _measuredCount = -1;
            EnsureMeasure();
            _scrollY = 0;
            Invalidate();
        }

        // 结果集与顺序都没变：只回顶部，不重排不重测
        internal void ResetScrollOnly()
        {
            if (_scrollY == 0) return;
            _scrollY = 0;
            Invalidate();
        }

        private int TextWidth
        {
            get
            {
                int w = ClientSize.Width - MainForm.CardPad * 2 - BarWidth - 2;
                return w < 60 ? 60 : w;
            }
        }

        private void EnsureMeasure()
        {
            int n = Count;
            if (!_measureDirty && _measuredWidth == ClientSize.Width && _measuredCount == n && _heights.Length == n) return;
            _measureDirty = false;
            _measuredWidth = ClientSize.Width;
            _measuredCount = n;
            _heights = new int[n];
            _tops = new int[n];
            _qTexts = new string[n];
            _aTexts = new string[n];
            _qh = new int[n];
            _ah = new int[n];
            int y = 0;
            int tw = TextWidth;
            for (int i = 0; i < n; i++)
            {
                PhraseItem item = Data[i];
                _tops[i] = y;
                string q, a;
                CardTexts(item, out q, out a);
                _qTexts[i] = q;
                _aTexts[i] = a;
                int qh, ah, h;
                // 条目自身的排版缓存命中时直接复用，宽屏/过滤切换都不再重测
                int imgCount = item == null || item.Images == null ? 0 : item.Images.Count;
                if (item != null && item.MeasWidth == tw && item.MeasImgCount == imgCount
                    && string.Equals(item.MeasQ, q, StringComparison.Ordinal)
                    && string.Equals(item.MeasA, a, StringComparison.Ordinal))
                {
                    qh = item.MeasQH;
                    ah = item.MeasAH;
                    h = item.MeasH;
                }
                else
                {
                    h = MeasureCard(item, q, a, tw, i);
                    qh = _qh[i];
                    ah = _ah[i];
                    if (item != null)
                    {
                        item.MeasWidth = tw;
                        item.MeasQ = q;
                        item.MeasA = a;
                        item.MeasQH = qh;
                        item.MeasAH = ah;
                        item.MeasH = h;
                        item.MeasImgCount = imgCount;
                    }
                }
                _qh[i] = qh;
                _ah[i] = ah;
                _heights[i] = h;
                y += h + MainForm.CardGap * 2;
            }
            _totalHeight = y;
            ClampScroll();
        }

        // 卡片文本归一：只做一次 Trim，空回答统一占位文案
        private static void CardTexts(PhraseItem item, out string q, out string a)
        {
            q = item == null || item.Question == null ? "" : item.Question.Trim();
            a = item == null || item.Answer == null ? "" : item.Answer.Trim();
            if (a.Length == 0) a = "（还没有填写回答）";
        }

        internal static int ThumbsPerRow(int cardWidth)
        {
            int inner = cardWidth - 26;
            if (inner < ThumbSize) return 1;
            int n = (inner + ThumbGap) / (ThumbSize + ThumbGap);
            return n < 1 ? 1 : n;
        }

        internal static int ThumbRows(int cardWidth, int count)
        {
            if (count <= 0) return 0;
            int per = ThumbsPerRow(cardWidth);
            return (count + per - 1) / per;
        }

        // 图片区总高（含与文字之间的间距）
        internal static int ThumbBlockHeight(int cardWidth, int count)
        {
            int rows = ThumbRows(cardWidth, count);
            if (rows <= 0) return 0;
            return ImgGap + rows * ThumbSize + (rows - 1) * ThumbGap;
        }

        // 逐张缩略图矩形（绝对坐标），绘制与点击命中共用同一套排版
        internal static Rectangle[] ThumbRects(Rectangle card, int count, int topY)
        {
            if (count <= 0) return new Rectangle[0];
            int per = ThumbsPerRow(card.Width);
            var arr = new Rectangle[count];
            int left = card.X + 13;
            for (int i = 0; i < count; i++)
            {
                int row = i / per;
                int col = i % per;
                arr[i] = new Rectangle(left + col * (ThumbSize + ThumbGap),
                    topY + ImgGap + row * (ThumbSize + ThumbGap), ThumbSize, ThumbSize);
            }
            return arr;
        }

        private int MeasureCard(PhraseItem item, string q, string a, int tw, int index)
        {
            int h = PadV * 2 + 2;
            int qh = 0;
            if (q.Length > 0)
            {
                int twQ = tw - StarReserve;   // 右上角星标占位，问题文本不与其重叠
                if (twQ < 40) twQ = 40;
                qh = TextRenderer.MeasureText(q, Ft, new Size(twQ, int.MaxValue), WrapFlags).Height;
                h += qh;
                h += QaGap;
            }
            int ah = TextRenderer.MeasureText(a, Fs, new Size(tw, int.MaxValue), WrapFlags).Height;
            h += ah;
            int ic = item == null || item.Images == null ? 0 : item.Images.Count;
            if (ic > 0) h += ThumbBlockHeight(tw + 26, ic);
            if (index >= 0 && index < _qh.Length) { _qh[index] = qh; _ah[index] = ah; }
            if (h < MainForm.CardMinHeight) h = MainForm.CardMinHeight;
            return h;
        }

        private void ClampScroll()
        {
            int max = Math.Max(0, _totalHeight - ClientSize.Height);
            if (_scrollY > max) _scrollY = max;
            if (_scrollY < 0) _scrollY = 0;
        }

        public int VisibleCount
        {
            get { return Math.Max(1, ClientSize.Height / (MainForm.CardMinHeight + MainForm.CardGap * 2)); }
        }

        public int TopIndex
        {
            get
            {
                EnsureMeasure();
                if (Count == 0) return 0;
                // 半开区间二分：_tops[i]+_heights[i] 随 i 单调递增，避免从 0 开始空转
                int lo = 0, hi = Count - 1, idx = Count - 1;
                while (lo <= hi)
                {
                    int mid = (lo + hi) / 2;
                    if (_tops[mid] + _heights[mid] + MainForm.CardGap * 2 > _scrollY) { idx = mid; hi = mid - 1; }
                    else lo = mid + 1;
                }
                return idx;
            }
            set
            {
                EnsureMeasure();
                if (Count == 0) { _scrollY = 0; Invalidate(); return; }
                int v = value < 0 ? 0 : (value >= Count ? Count - 1 : value);
                int target = _tops[v];
                if (target == _scrollY) return;
                _scrollY = target;
                ClampScroll();
                Invalidate();
            }
        }

        public int IndexFromPoint(Point p)
        {
            EnsureMeasure();
            if (Count == 0) return -1;
            if (p.X < 0 || p.Y < 0 || p.X >= ClientSize.Width || p.Y >= ClientSize.Height) return -1;
            int y = p.Y + _scrollY;
            int lo = 0, hi = Count - 1, found = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (_tops[mid] <= y) { found = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            if (found < 0) return -1;
            if (y - _tops[found] >= _heights[found]) return -1;
            return found;
        }

        public void ScrollBy(int items)
        {
            if (items == 0) return;
            EnsureMeasure();
            _scrollY += items * ScrollStep;
            ClampScroll();
            Invalidate();
        }

        internal void ScrollPixels(int dy)
        {
            if (dy == 0) return;
            EnsureMeasure();
            int before = _scrollY;
            _scrollY += dy;
            ClampScroll();
            if (_scrollY != before) Invalidate();
        }

        // 拖动时计算插入位置：0..Count（按每张卡片的中线判定）
        public int DropIndexFromPoint(Point p)
        {
            EnsureMeasure();
            if (Count == 0) return -1;
            int y = p.Y + _scrollY;
            for (int i = 0; i < Count; i++)
            {
                int mid = _tops[i] + _heights[i] / 2;
                if (y < mid) return i;
            }
            return Count;
        }

        internal void EnsureVisibleIndex(int index)
        {
            EnsureMeasure();
            if (index < 0 || index >= Count) return;
            int top = _tops[index];
            int bottom = top + _heights[index] + MainForm.CardGap * 2;
            if (top < _scrollY) _scrollY = top;
            else if (bottom > _scrollY + ClientSize.Height) _scrollY = bottom - ClientSize.Height;
            ClampScroll();
            Invalidate();
        }

        public void InvalidateItem(int index)
        {
            if (index < 0 || index >= Count) return;
            EnsureMeasure();
            int y = _tops[index] - _scrollY;
            int h = _heights[index] + MainForm.CardGap * 2;
            if (y + h <= 0 || y >= ClientSize.Height) return;
            Invalidate(new Rectangle(0, y, ClientSize.Width, h));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            EnsureMeasure();
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (SolidBrush bg = new SolidBrush(MainForm.PageBg))
                g.FillRectangle(bg, ClientRectangle);

            for (int i = 0; i < Count; i++)
            {
                int y = _tops[i] - _scrollY + MainForm.CardGap;
                if (y + _heights[i] < 0) continue;
                if (y > ClientSize.Height) break;
                Rectangle card = new Rectangle(MainForm.CardPad, y,
                    ClientSize.Width - MainForm.CardPad * 2, _heights[i]);
                DrawCard(g, card, Data[i], i, i == HoverIndex, i == HoverStarIndex);
            }

            if (Count == 0)
            {
                string tip = EmptyText ?? "没有匹配的话术";
                Font f = Ft;
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(158, 164, 176)))
                        g.DrawString(tip, f, br, new RectangleF(0, 0, ClientSize.Width, ClientSize.Height - 40), sf);
                }
            }

            if (DropIndex >= 0) DrawDropIndicator(g);

            DrawScrollBar(g);
        }

        // 拖动排序时的插入位置提示（蓝线 + 两端圆点 + 淡色条）
        private void DrawDropIndicator(Graphics g)
        {
            int i = DropIndex;
            if (Count == 0) return;
            int y;
            if (i <= 0) y = _tops[0] - _scrollY + 2;
            else if (i >= Count) y = _tops[Count - 1] - _scrollY + _heights[Count - 1] + MainForm.CardGap + 3;
            else y = _tops[i] - _scrollY;

            if (y < 2) y = 2;
            if (y > ClientSize.Height - 3) y = ClientSize.Height - 3;

            int left = MainForm.CardPad;
            int width = ClientSize.Width - MainForm.CardPad * 2 - 2;
            if (width < 24) return;

            using (SolidBrush band = new SolidBrush(Color.FromArgb(38, MainForm.Accent)))
                g.FillRectangle(band, left, y - 2, width, 5);

            using (Pen pen = new Pen(MainForm.Accent, 2f))
                g.DrawLine(pen, left + 2, y, left + width - 2, y);

            using (SolidBrush dot = new SolidBrush(MainForm.Accent))
            {
                g.FillEllipse(dot, left - 4, y - 4, 8, 8);
                g.FillEllipse(dot, left + width - 4, y - 4, 8, 8);
            }
        }

        private void DrawCard(Graphics g, Rectangle card, PhraseItem item, int index, bool hover, bool starHot)
        {
            int radius = MainForm.CardRadius;

            using (GraphicsPath sh = MainForm.RoundedPublic(new Rectangle(card.X - 1, card.Y + 3, card.Width + 2, card.Height), radius + 1))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(hover ? 15 : 8, 22, 32, 50)))
                g.FillPath(b, sh);

            using (GraphicsPath sh = MainForm.RoundedPublic(new Rectangle(card.X, card.Y + 1, card.Width, card.Height), radius))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(hover ? 10 : 6, 22, 32, 50)))
                g.FillPath(b, sh);

            using (GraphicsPath path = MainForm.RoundedPublic(card, radius))
            {
                using (SolidBrush bg = new SolidBrush(hover ? MainForm.CardHover : MainForm.CardBg))
                    g.FillPath(bg, path);
                using (Pen pen = new Pen(hover ? MainForm.CardBorderHover : MainForm.CardBorder, 1f))
                    g.DrawPath(pen, path);
            }

            // 文本与两段高度复用测量缓存：绘制阶段不再 Trim、不再二次 MeasureText
            string q;
            string aShow;
            int qh = 0;
            int ah;
            if (index >= 0 && index < _qTexts.Length && _qTexts[index] != null)
            {
                q = _qTexts[index];
                aShow = _aTexts[index];
                qh = _qh[index];
                ah = _ah[index];
            }
            else
            {
                CardTexts(item, out q, out aShow);
                int tq = Math.Max(40, card.Width - 26 - StarReserve);
                int ta = Math.Max(40, card.Width - 26);
                if (q.Length > 0) qh = TextRenderer.MeasureText(q, Ft, new Size(tq, int.MaxValue), WrapFlags).Height;
                ah = TextRenderer.MeasureText(aShow, Fs, new Size(ta, int.MaxValue), WrapFlags).Height;
            }
            int left = card.X + 13;
            int tw = card.Width - 26;
            if (tw < 40) tw = 40;

            // 右上角收藏星标：已收藏金色实心，未收藏浅灰空心
            DrawStar(g, StarBox(card), item != null && item.Favorite, starHot);

            int y = card.Y + PadV;
            if (q.Length > 0)
            {
                int twQ = tw - StarReserve;   // 为星标留出右侧空间
                if (twQ < 40) twQ = 40;
                TextRenderer.DrawText(g, q, Ft, new Rectangle(left, y, twQ, qh), MainForm.TitleColor, WrapFlags);
                y += qh + QaGap;
            }
            Color ac = q.Length > 0 ? MainForm.SubColor : Color.FromArgb(74, 82, 96);
            TextRenderer.DrawText(g, aShow, Fs, new Rectangle(left, y, tw, ah), ac, WrapFlags);

            if (item != null && item.Images != null && item.Images.Count > 0)
                DrawThumbs(g, card, item, y + ah);
        }

        // 缩略图：圆角裁剪 + 居中铺满，只在卡片可见区域内绘制
        private void DrawThumbs(Graphics g, Rectangle card, PhraseItem item, int topY)
        {
            Rectangle[] rects = ThumbRects(card, item.Images.Count, topY);
            for (int i = 0; i < rects.Length; i++)
            {
                Rectangle r = rects[i];
                using (GraphicsPath path = MainForm.RoundedPublic(r, 8))
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(242, 244, 249)))
                        g.FillPath(b, path);

                    Bitmap th = Fkb.GetThumb(item.SourcePath, item.Images[i], ThumbSize);
                    if (th != null)
                    {
                        Region old = g.Clip;
                        g.SetClip(path, CombineMode.Replace);
                        int dx = r.X + (r.Width - th.Width) / 2;
                        int dy = r.Y + (r.Height - th.Height) / 2;
                        g.DrawImage(th, dx, dy, th.Width, th.Height);
                        g.Clip = old;
                        if (old != null) old.Dispose();
                    }

                    using (Pen pen = new Pen(MainForm.CardBorder, 1f)) g.DrawPath(pen, path);
                }
            }
        }

        // 卡片在列表客户区内的矩形
        internal Rectangle CardRectAt(int index)
        {
            if (index < 0 || index >= _tops.Length) return Rectangle.Empty;
            return new Rectangle(MainForm.CardPad, _tops[index] - _scrollY + MainForm.CardGap,
                ClientSize.Width - MainForm.CardPad * 2, _heights[index]);
        }

        // 命中的缩略图序号，未命中返回 -1
        public int ImageFromPoint(Point p, out PhraseItem item)
        {
            item = null;
            EnsureMeasure();
            int idx = IndexFromPoint(p);
            if (idx < 0) return -1;
            item = Data[idx];
            if (item == null || item.Images == null || item.Images.Count == 0) return -1;
            Rectangle card = CardRectAt(idx);
            string qText = idx < _qTexts.Length ? (_qTexts[idx] ?? "") : "";
            int topY = card.Y + PadV + (qText.Length > 0 ? _qh[idx] + QaGap : 0) + _ah[idx];
            Rectangle[] rects = ThumbRects(card, item.Images.Count, topY);
            for (int i = 0; i < rects.Length; i++)
                if (rects[i].Contains(p)) return i;
            return -1;
        }

        // 星标命中区域（卡片右上角）
        internal static Rectangle StarBox(Rectangle card)
        {
            const int size = 20;
            return new Rectangle(card.Right - 6 - size, card.Y + 4, size, size);
        }

        // 返回鼠标所在位置命中的星标卡片索引，未命中返回 -1
        public int StarFromPoint(Point p)
        {
            EnsureMeasure();
            int n = Count;
            for (int i = 0; i < n; i++)
            {
                int y = _tops[i] - _scrollY + MainForm.CardGap;
                if (y + _heights[i] < 0) continue;
                if (y > ClientSize.Height) break;
                Rectangle card = new Rectangle(MainForm.CardPad, y,
                    ClientSize.Width - MainForm.CardPad * 2, _heights[i]);
                if (StarBox(card).Contains(p)) return i;
            }
            return -1;
        }

        // 五角星路径点（外接矩形内）
        private static PointF[] StarPoints(Rectangle box)
        {
            float cx = box.X + box.Width / 2f;
            float cy = box.Y + box.Height / 2f;
            float rOut = Math.Min(box.Width, box.Height) / 2f - 1f;
            if (rOut < 3f) rOut = 3f;
            float rIn = rOut * 0.42f;
            PointF[] pts = new PointF[10];
            double start = -Math.PI / 2;
            for (int i = 0; i < 10; i++)
            {
                double ang = start + i * Math.PI / 5;
                float r = (i % 2 == 0) ? rOut : rIn;
                pts[i] = new PointF(cx + (float)(Math.Cos(ang) * r), cy + (float)(Math.Sin(ang) * r));
            }
            return pts;
        }

        private static void DrawStar(Graphics g, Rectangle box, bool filled, bool hot)
        {
            PointF[] pts = StarPoints(box);
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddPolygon(pts);
                p.CloseFigure();
                if (filled)
                {
                    using (SolidBrush b = new SolidBrush(hot ? Color.FromArgb(255, 190, 56) : Color.FromArgb(250, 178, 32)))
                        g.FillPath(b, p);
                    using (Pen pen = new Pen(Color.FromArgb(226, 148, 12), 1f))
                        g.DrawPath(pen, p);
                }
                else
                {
                    using (Pen pen = new Pen(hot ? Color.FromArgb(150, 158, 172) : Color.FromArgb(198, 204, 214), 1.5f))
                        g.DrawPath(pen, p);
                }
            }
        }

        private void DrawScrollBar(Graphics g)
        {
            int total = _totalHeight;
            if (total <= ClientSize.Height) return;
            int trackTop = 8;
            int trackH = ClientSize.Height - 16;
            if (trackH < 24) return;
            int thumbH = Math.Max(26, (int)((long)trackH * ClientSize.Height / total));
            int maxScroll = Math.Max(1, total - ClientSize.Height);
            int scroll = _scrollY;
            if (scroll > maxScroll) scroll = maxScroll;
            int y = trackTop + (trackH - thumbH) * scroll / maxScroll;
            using (GraphicsPath p = MainForm.RoundedPublic(new Rectangle(ClientSize.Width - 7, y, 4, thumbH), 2))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(60, 120, 132, 150)))
                g.FillPath(b, p);
        }
    }

    internal sealed class PillButton : Control
    {
        private bool _hover;

        public PillButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Text = "知识库";
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = MainForm.RoundedPublic(r, Height / 2))
            {
                using (SolidBrush bg = new SolidBrush(_hover ? Color.FromArgb(233, 236, 241) : Color.FromArgb(240, 242, 246)))
                    g.FillPath(bg, path);
                using (Pen p = new Pen(Color.FromArgb(228, 231, 237), 1f))
                    g.DrawPath(p, path);
            }

            string txt = Text ?? "";
            using (StringFormat sf = new StringFormat())
            {
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                using (SolidBrush br = new SolidBrush(Color.FromArgb(72, 78, 90)))
                    g.DrawString(txt, Font, br, new RectangleF(9, 0, Width - 18, Height), sf);
            }

            // 右侧小三角
            using (SolidBrush br = new SolidBrush(Color.FromArgb(150, 156, 166)))
            {
                int cx = Width - 10;
                int cy = Height / 2;
                g.FillPolygon(br, new[]
                {
                    new Point(cx - 3, cy - 2),
                    new Point(cx + 3, cy - 2),
                    new Point(cx, cy + 2)
                });
            }
        }
    }

    /// <summary>置顶图钉按钮。</summary>
    internal sealed class PinButton : Control
    {
        private bool _hover;
        private bool _down;
        private bool _pinned = true;

        public bool Pinned
        {
            get { return _pinned; }
            set { _pinned = value; Invalidate(); }
        }

        public PinButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _down = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_hover || _down)
            {
                Color bg = _down ? Color.FromArgb(224, 228, 236) : Color.FromArgb(236, 239, 244);
                using (SolidBrush b = new SolidBrush(bg))
                    g.FillEllipse(b, new Rectangle(0, 0, Width - 1, Height - 1));
            }

            Color fg = _pinned ? MainForm.Accent : Color.FromArgb(150, 156, 166);
            if (_hover && !_pinned) fg = Color.FromArgb(104, 112, 126);

            float cx = Width / 2f;
            float cy = Height / 2f;

            PointF[] head = new PointF[]
            {
                new PointF(cx - 5f, cy - 6f),
                new PointF(cx + 5f, cy - 6f),
                new PointF(cx + 2.2f, cy + 1.5f),
                new PointF(cx - 2.2f, cy + 1.5f)
            };

            if (_pinned)
            {
                using (SolidBrush b = new SolidBrush(fg))
                    g.FillPolygon(b, head);
            }
            else
            {
                using (Pen p = new Pen(fg, 1.3f))
                {
                    p.LineJoin = LineJoin.Round;
                    g.DrawPolygon(p, head);
                }
            }

            using (Pen p = new Pen(fg, _pinned ? 1.9f : 1.3f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, cx, cy + 2f, cx, cy + 7.5f);
            }

            base.OnPaint(e);
        }
    }

    /// <summary>底部悬浮新增按钮。</summary>
    internal sealed class AddButton : Control
    {
        private bool _hover;
        private bool _down;

        public AddButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _down = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color c = _down ? MainForm.AccentDown : (_hover ? MainForm.AccentHover : MainForm.Accent);

            using (GraphicsPath path = MainForm.RoundedPublic(r, 12))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, path);

            if (!string.IsNullOrEmpty(Text))
            {
                TextRenderer.DrawText(g, Text, Font, r, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            base.OnPaint(e);
        }
    }

    /// <summary>圆角搜索框（右侧内置清除按钮）。</summary>
    internal sealed class SearchBox : Panel
    {
        private readonly TextBox _input;
        private bool _focused;
        private bool _empty = true;
        private bool _clearHover;
        private bool _clearDown;
        private bool _suppressCustom;

        public event EventHandler TextChangedCustom;
        public event KeyEventHandler InputKeyDown;

        public new string Text
        {
            get { return _input.Text; }
            set
            {
                // 程序内赋值不触发过滤事件，避免与调用方的 ApplyFilter 重复过滤
                _suppressCustom = true;
                try { _input.Text = value ?? ""; }
                finally { _suppressCustom = false; }
            }
        }

        public SearchBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;

            _input = new TextBox();
            _input.BorderStyle = BorderStyle.None;
            _input.BackColor = Color.FromArgb(240, 242, 246);
            _input.ForeColor = Color.FromArgb(30, 33, 38);
            _input.Location = new Point(10, 6);
            _input.Width = 100;
            _input.GotFocus += (s, e) => { _focused = true; Invalidate(); };
            _input.LostFocus += (s, e) => { _focused = false; Invalidate(); };
            _input.TextChanged += (s, e) =>
            {
                bool nowEmpty = _input.Text.Length == 0;
                if (nowEmpty != _empty) { _empty = nowEmpty; }
                LayoutInput();
                Invalidate();
                if (!_suppressCustom && TextChangedCustom != null) TextChangedCustom(this, EventArgs.Empty);
            };
            _input.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && _input.Text.Length > 0)
                {
                    ClearText();
                    e.SuppressKeyPress = true;
                    return;
                }
                if (InputKeyDown != null) InputKeyDown(this, e);
            };
            Controls.Add(_input);
        }

        public void FocusInput()
        {
            try
            {
                if (!Focused) Focus();
                _input.Focus();
                if (!_input.Focused) _input.Select();
            }
            catch { }
        }

        public void SelectAllText()
        {
            try { _input.SelectAll(); } catch { }
        }

        public void ClearText()
        {
            // 先静默清空，再统一触发一次刷新，避免重复过滤
            if (_input.Text.Length > 0)
            {
                _suppressCustom = true;
                try { _input.Text = ""; }
                finally { _suppressCustom = false; }
            }
            if (TextChangedCustom != null) TextChangedCustom(this, EventArgs.Empty);
            try { _input.Focus(); } catch { }
        }

        private bool HasClear()
        {
            return !_empty;
        }

        private Rectangle ClearRect()
        {
            int s = 16;
            return new Rectangle(Width - s - 7, (Height - s) / 2, s, s);
        }

        private void LayoutInput()
        {
            int right = HasClear() ? 28 : 10;
            _input.Width = Math.Max(20, Width - 10 - right);
            _input.Top = (Height - _input.PreferredHeight) / 2;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInput();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool h = HasClear() && ClearRect().Contains(e.Location);
            if (h != _clearHover)
            {
                _clearHover = h;
                Cursor = h ? Cursors.Hand : Cursors.IBeam;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_clearHover || _clearDown)
            {
                _clearHover = false;
                _clearDown = false;
                Cursor = Cursors.IBeam;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (HasClear() && ClearRect().Contains(e.Location))
            {
                _clearDown = true;
                Invalidate();
                return;
            }
            FocusInput();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_clearDown) return;
            _clearDown = false;
            Invalidate();
            if (HasClear() && ClearRect().Contains(e.Location)) ClearText();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = MainForm.RoundedPublic(r, Height / 2))
            {
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(240, 242, 246)))
                    g.FillPath(bg, path);
                using (Pen p = new Pen(_focused ? Color.FromArgb(180, 190, 205) : Color.FromArgb(232, 235, 240), 1f))
                    g.DrawPath(p, path);
            }

            if (_empty)
            {
                using (StringFormat sf = new StringFormat())
                {
                    sf.LineAlignment = StringAlignment.Center;
                    sf.FormatFlags = StringFormatFlags.NoWrap;
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(163, 169, 179)))
                    using (Font f = new Font("Microsoft YaHei UI", 9f))
                        g.DrawString("搜索问题 / 回答", f, br, new RectangleF(12, 0, Width - 20, Height), sf);
                }
            }
            else
            {
                Rectangle cr = ClearRect();
                Color c = _clearDown ? Color.FromArgb(146, 152, 164) : (_clearHover ? Color.FromArgb(176, 182, 194) : Color.FromArgb(200, 205, 215));
                using (SolidBrush b = new SolidBrush(c))
                    g.FillEllipse(b, cr);

                int cx = cr.Left + cr.Width / 2;
                int cy = cr.Top + cr.Height / 2;
                using (Pen p = new Pen(Color.White, 1.6f))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    g.DrawLine(p, cx - 3, cy - 3, cx + 3, cy + 3);
                    g.DrawLine(p, cx + 3, cy - 3, cx - 3, cy + 3);
                }
            }

            base.OnPaint(e);
        }
    }

    /// <summary>圆形关闭按钮。</summary>
    internal sealed class CloseButton : Control
    {
        private bool _hover;

        public CloseButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (SolidBrush bg = new SolidBrush(_hover ? Color.FromArgb(255, 95, 86) : Color.FromArgb(240, 242, 246)))
                g.FillEllipse(bg, r);
            using (Pen p = new Pen(_hover ? Color.FromArgb(255, 95, 86) : Color.FromArgb(228, 231, 237), 1f))
                g.DrawEllipse(p, r);

            using (Pen xp = new Pen(_hover ? Color.White : Color.FromArgb(110, 116, 128), 1.6f))
            {
                xp.StartCap = LineCap.Round;
                xp.EndCap = LineCap.Round;
                int m = 8;
                g.DrawLine(xp, m, m, Width - m - 1, Height - m - 1);
                g.DrawLine(xp, Width - m - 1, m, m, Height - m - 1);
            }
        }
    }

    /// <summary>深色圆角提示条。</summary>
    internal sealed class ToastLabel : Control
    {
        public ToastLabel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = MainForm.RoundedPublic(r, 8))
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(235, 38, 42, 49)))
                g.FillPath(bg, path);

            using (StringFormat sf = new StringFormat())
            {
                sf.LineAlignment = StringAlignment.Center;
                sf.Alignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                using (SolidBrush br = new SolidBrush(Color.White))
                    g.DrawString(Text ?? "", Font, br, new RectangleF(0, 0, Width, Height), sf);
            }
        }
    }

    /// <summary>问答编辑对话框。</summary>
    // ================= .fkb 单文件话术库（ZIP 容器：book.xml + Images/*）=================
    internal static class Fkb
    {
        internal const string Ext = ".fkb";
        internal const string BookEntry = "book.xml";

        // 编辑中待落盘的新图片：key = 库路径|容器内名称
        private static readonly Dictionary<string, byte[]> _pending = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        // 缩略图缓存：key = 库路径|名称|边长
        private static readonly Dictionary<string, Bitmap> _thumbs = new Dictionary<string, Bitmap>(StringComparer.Ordinal);

        internal static bool IsFkb(string path)
        {
            return !string.IsNullOrEmpty(path) && string.Equals(Path.GetExtension(path), Ext, StringComparison.OrdinalIgnoreCase);
        }

        internal static string Key(string lib, string name)
        {
            return (lib ?? "") + "|" + (name ?? "");
        }

        // 图片统一以 PNG 存入容器，避免不同客户端对 JPEG/GIF 的兼容差异
        internal static string NewImageName()
        {
            return "Images/img_" + Guid.NewGuid().ToString("N").Substring(0, 14) + ".png";
        }

        internal static byte[] ReadAll(Stream s)
        {
            using (var ms = new MemoryStream())
            {
                byte[] buf = new byte[81920];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                return ms.ToArray();
            }
        }

        // 任意格式图片字节 → 统一 PNG（超长边 > 2400 等比缩小，控制库体积）
        internal static byte[] ToPng(byte[] data)
        {
            if (data == null || data.Length == 0) return null;
            try
            {
                using (var ms = new MemoryStream(data))
                using (Image img = Image.FromStream(ms, true, true))
                {
                    int w = img.Width, h = img.Height;
                    int max = 2400;
                    double scale = (w > max || h > max) ? Math.Min((double)max / w, (double)max / h) : 1.0;
                    Bitmap src = null;
                    try
                    {
                        if (scale < 1.0)
                        {
                            int nw = Math.Max(1, (int)Math.Round(w * scale));
                            int nh = Math.Max(1, (int)Math.Round(h * scale));
                            src = new Bitmap(nw, nh);
                            using (Graphics g = Graphics.FromImage(src))
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                g.SmoothingMode = SmoothingMode.HighQuality;
                                g.DrawImage(img, new Rectangle(0, 0, nw, nh));
                            }
                        }
                        Image use = src ?? img;
                        using (var outMs = new MemoryStream())
                        {
                            use.Save(outMs, System.Drawing.Imaging.ImageFormat.Png);
                            return outMs.ToArray();
                        }
                    }
                    finally { if (src != null) src.Dispose(); }
                }
            }
            catch { return null; }
        }

        internal static void AddPending(string lib, string name, byte[] data)
        {
            if (string.IsNullOrEmpty(lib) || string.IsNullOrEmpty(name) || data == null || data.Length == 0) return;
            _pending[Key(lib, name)] = data;
            DropThumbs(lib, name);
        }

        private static void DropThumbs(string lib, string name)
        {
            string prefix = Key(lib, name) + "|";
            var dead = new List<string>();
            foreach (string k in _thumbs.Keys) if (k.StartsWith(prefix, StringComparison.Ordinal)) dead.Add(k);
            foreach (string k in dead)
            {
                Bitmap b;
                if (_thumbs.TryGetValue(k, out b)) { try { b.Dispose(); } catch { } }
                _thumbs.Remove(k);
            }
        }

        // 保存成功后清空该库的待写入图片
        internal static void ClearPending(string lib)
        {
            string prefix = (lib ?? "") + "|";
            var dead = new List<string>();
            foreach (string k in _pending.Keys) if (k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) dead.Add(k);
            foreach (string k in dead) _pending.Remove(k);
        }

        // 库文件改名（xml 升级为 fkb）时把待写图片迁移到新归属
        internal static void RebindPending(string oldLib, string newLib)
        {
            string prefix = (oldLib ?? "") + "|";
            var moved = new List<KeyValuePair<string, byte[]>>();
            var dead = new List<string>();
            foreach (KeyValuePair<string, byte[]> kv in _pending)
            {
                if (!kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                string nm = kv.Key.Substring(prefix.Length);
                moved.Add(new KeyValuePair<string, byte[]>(Key(newLib, nm), kv.Value));
                dead.Add(kv.Key);
            }
            foreach (string k in dead) _pending.Remove(k);
            foreach (KeyValuePair<string, byte[]> kv in moved) _pending[kv.Key] = kv.Value;
        }

        internal static byte[] GetBytes(string lib, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            byte[] hit;
            if (_pending.TryGetValue(Key(lib, name), out hit)) return hit;
            if (!IsFkb(lib) || !File.Exists(lib)) return null;
            try
            {
                using (var fs = File.OpenRead(lib))
                using (var za = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    ZipArchiveEntry e = za.GetEntry(name);
                    if (e == null) return null;
                    using (Stream es = e.Open()) return ReadAll(es);
                }
            }
            catch { return null; }
        }

        // 缩略图：按长边限制缓存，卡片绘制反复调用只解码一次
        internal static Bitmap GetThumb(string lib, string name, int size)
        {
            if (string.IsNullOrEmpty(name) || size <= 0) return null;
            string ck = Key(lib, name) + "|" + size.ToString();
            Bitmap cached;
            if (_thumbs.TryGetValue(ck, out cached)) return cached;
            Bitmap result = null;
            byte[] data = GetBytes(lib, name);
            if (data != null)
            {
                try
                {
                    using (var ms = new MemoryStream(data))
                    using (Image img = Image.FromStream(ms, true, true))
                    {
                        int w = img.Width, h = img.Height;
                        double scale = Math.Min((double)size / w, (double)size / h);
                        int nw = Math.Max(1, (int)Math.Round(w * scale));
                        int nh = Math.Max(1, (int)Math.Round(h * scale));
                        if (scale >= 1.0) { nw = w; nh = h; }
                        result = new Bitmap(nw, nh);
                        using (Graphics g = Graphics.FromImage(result))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.SmoothingMode = SmoothingMode.HighQuality;
                            g.DrawImage(img, new Rectangle(0, 0, nw, nh));
                        }
                    }
                }
                catch { result = null; }
            }
            _thumbs[ck] = result;
            return result;
        }

        // 读取容器内的 book.xml
        internal static XmlDocument LoadXml(string path)
        {
            try
            {
                using (var fs = File.OpenRead(path))
                using (var za = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    ZipArchiveEntry e = za.GetEntry(BookEntry);
                    if (e == null) return null;
                    using (Stream es = e.Open())
                    {
                        byte[] data = ReadAll(es);
                        var doc = new XmlDocument();
                        doc.PreserveWhitespace = false;
                        doc.LoadXml(new UTF8Encoding(false).GetString(data));
                        return doc;
                    }
                }
            }
            catch { return null; }
        }

        // 组装 .fkb 字节：book.xml + 仍被引用的老图 + 本次新增图片
        internal static byte[] BuildArchive(string path, byte[] bookXml, List<PhraseItem> items)
        {
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PhraseItem it in items)
            {
                if (it == null || it.Images == null) continue;
                foreach (string n in it.Images) if (!string.IsNullOrEmpty(n)) keep.Add(n);
            }

            var buffers = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(path) && IsFkb(path))
            {
                try
                {
                    using (var fs = File.OpenRead(path))
                    using (var za = new ZipArchive(fs, ZipArchiveMode.Read))
                    {
                        foreach (ZipArchiveEntry e in za.Entries)
                        {
                            if (string.Equals(e.FullName, BookEntry, StringComparison.OrdinalIgnoreCase)) continue;
                            if (!keep.Contains(e.FullName)) continue;
                            using (Stream es = e.Open()) buffers[e.FullName] = ReadAll(es);
                        }
                    }
                }
                catch { }
            }

            string prefix = (path ?? "") + "|";
            foreach (KeyValuePair<string, byte[]> kv in _pending)
            {
                if (!kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                string nm = kv.Key.Substring(prefix.Length);
                if (!keep.Contains(nm)) continue;
                buffers[nm] = kv.Value;
            }

            using (var outMs = new MemoryStream())
            {
                using (var za = new ZipArchive(outMs, ZipArchiveMode.Create, true))
                {
                    ZipArchiveEntry book = za.CreateEntry(BookEntry, CompressionLevel.Optimal);
                    using (Stream s = book.Open()) { s.Write(bookXml, 0, bookXml.Length); }
                    foreach (KeyValuePair<string, byte[]> kv in buffers)
                    {
                        ZipArchiveEntry e = za.CreateEntry(kv.Key, CompressionLevel.Optimal);
                        using (Stream s = e.Open()) { s.Write(kv.Value, 0, kv.Value.Length); }
                    }
                }
                return outMs.ToArray();
            }
        }
    }

    // 编辑窗里的一张图片：已有图片只有 Name，新加的带 Data（尚未落盘）
    internal sealed class EditImage
    {
        internal string Name;
        internal byte[] Data;
        internal bool IsNew;
        internal Bitmap Preview;

        internal void ReleasePreview()
        {
            if (Preview != null)
            {
                try { Preview.Dispose(); } catch { }
                Preview = null;
            }
        }
    }

    // 扁平圆角按钮（主按钮 / 次按钮两种皮肤）
    internal sealed class EditorBtn : Control
    {
        internal bool Primary;
        private bool _hover;
        private bool _down;

        internal EditorBtn(string text, bool primary)
        {
            Primary = primary;
            Text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            BackColor = Color.White;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _down = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_down && e.Button == MouseButtons.Left)
            {
                _down = false;
                Invalidate();
                OnClick(EventArgs.Empty);
            }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill;
            Color fore;
            if (Primary)
            {
                fill = _down ? MainForm.AccentDown : (_hover ? MainForm.AccentHover : MainForm.Accent);
                fore = Color.White;
            }
            else
            {
                fill = _down ? Color.FromArgb(234, 237, 243) : (_hover ? Color.FromArgb(245, 247, 251) : Color.FromArgb(250, 251, 253));
                fore = MainForm.TitleColor;
            }
            using (GraphicsPath path = MainForm.RoundedPublic(r, 8))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
                if (!Primary)
                {
                    using (Pen pen = new Pen(MainForm.CardBorder, 1f)) g.DrawPath(pen, path);
                }
            }
            int dy = _down ? 1 : 0;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(r.X, r.Y + dy, r.Width, r.Height), fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    // 圆角边框输入框容器：外框自绘，内部 TextBox 无边框
    internal sealed class FieldBox : Panel
    {
        internal readonly TextBox Input;
        private bool _focus;

        internal FieldBox(bool multiline, int height)
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            Height = height;
            Padding = new Padding(12, multiline ? 9 : 8, 12, 8);

            Input = new TextBox();
            Input.BorderStyle = BorderStyle.None;
            Input.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            Input.Multiline = multiline;
            Input.AcceptsReturn = multiline;
            Input.ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None;
            Input.BackColor = Color.White;
            Input.ForeColor = MainForm.TitleColor;
            Input.Dock = DockStyle.Fill;
            Input.GotFocus += delegate { _focus = true; Invalidate(); };
            Input.LostFocus += delegate { _focus = false; Invalidate(); };
            Controls.Add(Input);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = MainForm.RoundedPublic(r, 10))
            {
                using (SolidBrush b = new SolidBrush(Color.White)) g.FillPath(b, path);
                using (Pen pen = new Pen(_focus ? MainForm.Accent : MainForm.CardBorder, _focus ? 1.6f : 1f))
                    g.DrawPath(pen, path);
            }
        }
    }

    // 图片区：缩略图网格 + 删除角标 + 拖放 / 双击看大图
    internal sealed class ImageStrip : Control
    {
        internal const int Cell = 84;
        private const int Gap = 10;
        private const int DelSize = 20;

        internal readonly List<EditImage> Items = new List<EditImage>();
        internal event EventHandler Changed;
        internal event EventHandler AddRequested;   // 点中末尾「+」格或空态区时触发

        private int _hoverIndex = -1;
        private bool _hoverDel;
        private bool _overAdd;
        private int _lastAddTick;

        internal ImageStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            AllowDrop = true;
            BackColor = Color.White;
        }

        // 缩略图：等比放进方框
        internal static Bitmap Decode(byte[] data, int box)
        {
            if (data == null || data.Length == 0) return null;
            try
            {
                using (var ms = new MemoryStream(data))
                using (Image img = Image.FromStream(ms, true, true))
                {
                    double scale = Math.Min((double)box / img.Width, (double)box / img.Height);
                    if (scale > 1.0) scale = 1.0;
                    int w = Math.Max(1, (int)Math.Round(img.Width * scale));
                    int h = Math.Max(1, (int)Math.Round(img.Height * scale));
                    var bmp = new Bitmap(w, h);
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.DrawImage(img, new Rectangle(0, 0, w, h));
                    }
                    return bmp;
                }
            }
            catch { return null; }
        }

        private int PerRow()
        {
            int inner = Width - 2;
            int n = (inner + Gap) / (Cell + Gap);
            return n < 1 ? 1 : n;
        }

        private Rectangle CellRect(int index)
        {
            int per = PerRow();
            int row = index / per;
            int col = index % per;
            return new Rectangle(col * (Cell + Gap), row * (Cell + Gap), Cell, Cell);
        }

        // 末尾虚线「+」格的矩形，绘制与点击命中共用同一套计算
        private Rectangle AddCellRect()
        {
            if (Items.Count == 0 || Items.Count >= 40) return Rectangle.Empty;
            Rectangle last = CellRect(Items.Count - 1);
            Rectangle add = new Rectangle(last.Right + Gap, last.Y, Cell, Cell);
            if (add.Right > Width || add.Bottom > Height) return Rectangle.Empty;
            return add;
        }

        // 点中「+」格或空态区时触发添加（带 400ms 防抖，避免双击打开两个对话框）
        private void RaiseAddRequested()
        {
            int now = Environment.TickCount;
            if (unchecked(now - _lastAddTick) < 400) return;
            _lastAddTick = now;
            if (AddRequested != null) AddRequested(this, EventArgs.Empty);
        }

        internal static bool IsImageExt(string path)
        {
            string ext = Path.GetExtension(path ?? "").ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp"
                || ext == ".gif" || ext == ".webp";
        }

        // 剪贴板里是否存在可直接粘贴的图片（位图 / PNG / 图片文件）
        internal static bool ClipboardHasImage()
        {
            try
            {
                if (Clipboard.ContainsImage()) return true;
                if (Clipboard.ContainsFileDropList())
                {
                    foreach (string f in Clipboard.GetFileDropList())
                        if (IsImageExt(f)) return true;
                }
                IDataObject od = Clipboard.GetDataObject();
                if (od != null && od.GetDataPresent("PNG")) return true;
            }
            catch { }
            return false;
        }

        internal static byte[] EncodePng(Image img)
        {
            if (img == null) return null;
            try
            {
                using (var ms = new MemoryStream())
                {
                    img.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                    return ms.ToArray();
                }
            }
            catch { return null; }
        }

        // 从剪贴板位图取 PNG 字节：CF_BITMAP / CF_DIB 走 GetImage，PNG 自定义格式直接读流
        internal static byte[] ReadClipboardImageBytes()
        {
            try
            {
                IDataObject od = Clipboard.GetDataObject();
                if (od == null) return null;

                if (od.GetDataPresent(DataFormats.Bitmap))
                {
                    Image bmp = od.GetData(DataFormats.Bitmap) as Image;
                    if (bmp != null)
                    {
                        using (bmp)
                        {
                            byte[] png = EncodePng(bmp);
                            if (png != null && png.Length > 0) return png;
                        }
                    }
                }

                if (od.GetDataPresent("PNG"))
                {
                    using (Stream s = od.GetData("PNG") as Stream)
                    {
                        if (s != null)
                        {
                            using (var ms = new MemoryStream())
                            {
                                s.Position = 0;
                                s.CopyTo(ms);
                                byte[] converted = Fkb.ToPng(ms.ToArray());
                                if (converted != null && converted.Length > 0) return converted;
                            }
                        }
                    }
                }

                if (Clipboard.ContainsImage())
                {
                    using (Image clip = Clipboard.GetImage())
                    {
                        if (clip != null) return EncodePng(clip);
                    }
                }
            }
            catch { }
            return null;
        }

        // 添加一张本地图片文件，失败返回 false
        internal bool AddFile(string path)
        {
            byte[] data = null;
            try { data = Fkb.ToPng(File.ReadAllBytes(path)); } catch { data = null; }
            if (data == null || data.Length == 0) return false;
            var img = new EditImage { IsNew = true, Data = data };
            img.Preview = Decode(data, Cell);
            Items.Add(img);
            return true;
        }

        // 从剪贴板取图片或图片文件
        internal int AddFromClipboard()
        {
            int added = 0;
            try
            {
                if (Clipboard.ContainsFileDropList())
                {
                    foreach (string f in Clipboard.GetFileDropList())
                    {
                        if (!IsImageExt(f)) continue;
                        if (AddFile(f)) added++;
                    }
                }
                if (added == 0)
                {
                    byte[] png = ReadClipboardImageBytes();
                    if (png != null && png.Length > 0)
                    {
                        var img = new EditImage { IsNew = true, Data = png };
                        img.Preview = Decode(png, Cell);
                        Items.Add(img);
                        added++;
                    }
                }
            }
            catch { }
            if (added > 0) Notify();
            return added;
        }

        internal void Notify()
        {
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        internal void RemoveAt(int index)
        {
            if (index < 0 || index >= Items.Count) return;
            EditImage img = Items[index];
            Items.RemoveAt(index);
            img.ReleasePreview();
            if (_hoverIndex >= Items.Count) _hoverIndex = -1;
            Notify();
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            else e.Effect = DragDropEffects.None;
            base.OnDragEnter(e);
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            try
            {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null)
                {
                    int ok = 0;
                    foreach (string f in files) if (AddFile(f)) ok++;
                    if (ok > 0) Notify();
                }
            }
            catch { }
            base.OnDragDrop(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = IndexAt(e.Location);
            bool del = false;
            if (idx >= 0)
            {
                Rectangle cell = CellRect(idx);
                Rectangle delRect = new Rectangle(cell.Right - DelSize + 2, cell.Y - 2, DelSize, DelSize);
                del = delRect.Contains(e.Location);
            }
            bool overAdd = AddCellRect().Contains(e.Location) || (Items.Count == 0 && ClientRectangle.Contains(e.Location));
            Cursor want = (del || overAdd) ? Cursors.Hand : Cursors.Default;
            if (idx != _hoverIndex || del != _hoverDel || overAdd != _overAdd || Cursor != want)
            {
                _hoverIndex = idx;
                _hoverDel = del;
                _overAdd = overAdd;
                Cursor = want;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverIndex != -1 || _hoverDel || _overAdd)
            {
                _hoverIndex = -1;
                _hoverDel = false;
                _overAdd = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        private int IndexAt(Point p)
        {
            for (int i = 0; i < Items.Count; i++)
                if (CellRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _hoverIndex >= 0 && _hoverDel)
            {
                RemoveAt(_hoverIndex);
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                // 末尾「+」格、以及空态整块区域都可点击添加
                if (AddCellRect().Contains(e.Location) || (Items.Count == 0 && ClientRectangle.Contains(e.Location)))
                {
                    RaiseAddRequested();
                    return;
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            int idx = IndexAt(e.Location);
            if (idx >= 0 && e.Button == MouseButtons.Left)
            {
                EditImage img = Items[idx];
                byte[] data = img.Data;
                if (data == null && !string.IsNullOrEmpty(img.Name)) data = Fkb.GetBytes(DialogLib, img.Name);
                if (data != null)
                {
                    using (var pv = new ImagePreviewForm(data))
                    {
                        pv.ShowDialog(this);
                    }
                }
            }
            base.OnMouseDoubleClick(e);
        }

        // 当前图片所属库，供已有图片取原图预览
        internal string DialogLib;

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (Items.Count == 0)
            {
                Rectangle box = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath path = MainForm.RoundedPublic(box, 12))
                {
                    if (_overAdd)
                    {
                        using (SolidBrush b = new SolidBrush(Color.FromArgb(238, 243, 251))) g.FillPath(b, path);
                    }
                    using (Pen pen = new Pen(_overAdd ? MainForm.CardBorderHover : Color.FromArgb(214, 219, 228), 1.3f))
                    {
                        pen.DashStyle = DashStyle.Dash;
                        pen.DashPattern = new float[] { 4f, 3f };
                        g.DrawPath(pen, path);
                    }
                }
                TextRenderer.DrawText(g, "点这里添加图片，也可以把图片拖进来 / Ctrl+V 粘贴截图",
                    new Font("Microsoft YaHei UI", 9f, FontStyle.Regular), box,
                    _overAdd ? MainForm.TitleColor : MainForm.SubColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }

            for (int i = 0; i < Items.Count; i++)
            {
                Rectangle cell = CellRect(i);
                EditImage img = Items[i];
                using (GraphicsPath path = MainForm.RoundedPublic(cell, 10))
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(243, 245, 249))) g.FillPath(b, path);

                    if (img.Preview != null)
                    {
                        Region old = g.Clip;
                        g.SetClip(path, CombineMode.Replace);
                        int dx = cell.X + (cell.Width - img.Preview.Width) / 2;
                        int dy = cell.Y + (cell.Height - img.Preview.Height) / 2;
                        g.DrawImage(img.Preview, dx, dy, img.Preview.Width, img.Preview.Height);
                        g.Clip = old;
                        if (old != null) old.Dispose();
                    }

                    using (Pen pen = new Pen(i == _hoverIndex ? MainForm.CardBorderHover : MainForm.CardBorder, 1f))
                        g.DrawPath(pen, path);
                }

                if (i == _hoverIndex)
                {
                    Rectangle delRect = new Rectangle(cell.Right - DelSize + 2, cell.Y - 2, DelSize, DelSize);
                    using (SolidBrush b = new SolidBrush(_hoverDel ? Color.FromArgb(216, 60, 60) : Color.FromArgb(120, 128, 140)))
                        g.FillEllipse(b, delRect);
                    using (Pen pen = new Pen(Color.White, 1.7f))
                    {
                        int cx = delRect.X + delRect.Width / 2;
                        int cy = delRect.Y + delRect.Height / 2;
                        g.DrawLine(pen, cx - 4, cy - 4, cx + 4, cy + 4);
                        g.DrawLine(pen, cx - 4, cy + 4, cx + 4, cy - 4);
                    }
                }

                if (i == Items.Count - 1 && Items.Count < 40)
                {
                    // 末尾追加格：绘制区域与点击命中区域共用 AddCellRect
                    Rectangle add = AddCellRect();
                    if (!add.IsEmpty)
                    {
                        using (GraphicsPath path = MainForm.RoundedPublic(add, 10))
                        {
                            if (_overAdd)
                            {
                                using (SolidBrush b = new SolidBrush(Color.FromArgb(238, 243, 251))) g.FillPath(b, path);
                            }
                            using (Pen pen = new Pen(_overAdd ? MainForm.CardBorderHover : Color.FromArgb(214, 219, 228), 1.2f))
                            {
                                pen.DashStyle = DashStyle.Dash;
                                pen.DashPattern = new float[] { 4f, 3f };
                                g.DrawPath(pen, path);
                            }
                        }
                        using (Pen pen = new Pen(_overAdd ? MainForm.TitleColor : Color.FromArgb(170, 178, 190), 2f))
                        {
                            int cx = add.X + add.Width / 2;
                            int cy = add.Y + add.Height / 2;
                            g.DrawLine(pen, cx - 9, cy, cx + 9, cy);
                            g.DrawLine(pen, cx, cy - 9, cx, cy + 9);
                        }
                    }
                }
            }
        }
    }

    // 大图预览：点一下或 Esc 关闭
    internal sealed class ImagePreviewForm : Form
    {
        private readonly Bitmap _image;

        internal ImagePreviewForm(byte[] data)
        {
            _image = ImageStrip.Decode(data, 4096);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(24, 26, 30);
            KeyPreview = true;
            DoubleBuffered = true;

            int maxW = (int)(Screen.PrimaryScreen.WorkingArea.Width * 0.8);
            int maxH = (int)(Screen.PrimaryScreen.WorkingArea.Height * 0.8);
            int w = _image == null ? 320 : Math.Max(160, Math.Min(maxW, _image.Width + 2));
            int h = _image == null ? 200 : Math.Max(120, Math.Min(maxH, _image.Height + 2));
            ClientSize = new Size(w, h);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Close();
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_image != null)
            {
                int x = (ClientSize.Width - _image.Width) / 2;
                int y = (ClientSize.Height - _image.Height) / 2;
                e.Graphics.DrawImage(_image, x, y, _image.Width, _image.Height);
            }
            base.OnPaint(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_image != null) _image.Dispose();
            base.OnFormClosed(e);
        }
    }

    // 编辑问答：文字 + 图片一体化，外观沿用速答的圆角浅色风格
    internal sealed class EditDialog : Form
    {
        private const int HeadH = 48;
        private const int Pad = 20;

        internal string Question { get; private set; }
        internal string Answer { get; private set; }
        internal List<EditImage> ResultImages { get; private set; }
        internal bool HasNewImages { get; private set; }

        private readonly string _libPath;
        private TextBox _qInput;
        private TextBox _aInput;
        private ImageStrip _strip;
        private EditorBtn _saveBtn;
        private EditorBtn _cancelBtn;
        private bool _picking;
        private readonly Font _headFont = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);

        [DllImport("user32.dll", EntryPoint = "ReleaseCapture")]
        private static extern bool EdReleaseCapture();

        [DllImport("user32.dll", EntryPoint = "SendMessage")]
        private static extern IntPtr EdSendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")]
        private static extern int EdDwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        internal EditDialog(string title, PhraseItem item, string libPath)
        {
            _libPath = libPath ?? "";
            Question = item == null ? "" : (item.Question ?? "");
            Answer = item == null ? "" : (item.Answer ?? "");

            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Color.White;
            DoubleBuffered = true;
            KeyPreview = true;
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            ClientSize = new Size(680, 610);

            BuildUi();
            LoadExistingImages(item);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int CS_DROPSHADOW = 0x20000;
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= CS_DROPSHADOW;
                return cp;
            }
        }

        private void BuildUi()
        {
            int w = ClientSize.Width;
            int contentW = w - Pad * 2;

            Label lbQ = MakeLabel("问题");
            lbQ.Location = new Point(Pad, HeadH + 14);

            var qBox = new FieldBox(false, 36);
            qBox.Location = new Point(Pad, HeadH + 36);
            qBox.Width = contentW;
            _qInput = qBox.Input;
            _qInput.Text = Question ?? "";
            Controls.Add(qBox);

            Label lbA = MakeLabel("回答");
            lbA.Location = new Point(Pad, HeadH + 84);

            var aBox = new FieldBox(true, 132);
            aBox.Location = new Point(Pad, HeadH + 106);
            aBox.Width = contentW;
            _aInput = aBox.Input;
            _aInput.Text = Answer ?? "";
            Controls.Add(aBox);

            int yPic = HeadH + 250;
            Label lbImg = MakeLabel("图片");
            lbImg.Location = new Point(Pad, yPic + 6);

            EditorBtn addBtn = new EditorBtn("添加图片", false);
            addBtn.Size = new Size(96, 30);
            addBtn.Location = new Point(w - Pad - 96 * 2 - 10, yPic);
            addBtn.Click += delegate { PickImages(); };
            Controls.Add(addBtn);

            EditorBtn pasteBtn = new EditorBtn("粘贴图片", false);
            pasteBtn.Size = new Size(96, 30);
            pasteBtn.Location = new Point(w - Pad - 96, yPic);
            pasteBtn.Click += delegate { PasteImage(); };
            Controls.Add(pasteBtn);

            int yStrip = yPic + 38;
            _strip = new ImageStrip();
            _strip.Location = new Point(Pad, yStrip);
            _strip.Size = new Size(contentW, ClientSize.Height - yStrip - 76);
            _strip.DialogLib = _libPath;
            _strip.AddRequested += delegate { PickImages(); };
            _strip.Changed += delegate { Invalidate(); };
            Controls.Add(_strip);

            int yBtn = ClientSize.Height - Pad - 38;
            _saveBtn = new EditorBtn("保存", true);
            _saveBtn.Size = new Size(100, 38);
            _saveBtn.Location = new Point(w - Pad - 100, yBtn);
            _saveBtn.Click += delegate { Accept(); };
            Controls.Add(_saveBtn);

            _cancelBtn = new EditorBtn("取消", false);
            _cancelBtn.Size = new Size(88, 38);
            _cancelBtn.Location = new Point(w - Pad - 100 - 12 - 88, yBtn);
            _cancelBtn.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(_cancelBtn);
        }

        private Label MakeLabel(string text)
        {
            var lb = new Label();
            lb.AutoSize = true;
            lb.Text = text;
            lb.ForeColor = MainForm.SubColor;
            lb.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            lb.BackColor = Color.White;
            Controls.Add(lb);
            return lb;
        }

        private void LoadExistingImages(PhraseItem item)
        {
            if (item == null || item.Images == null || item.Images.Count == 0) return;
            foreach (string name in item.Images)
            {
                if (string.IsNullOrEmpty(name)) continue;
                var img = new EditImage { Name = name, IsNew = false };
                byte[] data = string.IsNullOrEmpty(_libPath) ? null : Fkb.GetBytes(_libPath, name);
                if (data != null) img.Preview = ImageStrip.Decode(data, ImageStrip.Cell);
                _strip.Items.Add(img);
            }
            _strip.Notify();
        }

        private void PickImages()
        {
            if (_picking) return;
            _picking = true;
            try
            {
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Title = "选择图片";
                    dlg.Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|所有文件|*.*";
                    dlg.Multiselect = true;
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    int ok = 0;
                    int fail = 0;
                    foreach (string f in dlg.FileNames)
                    {
                        if (_strip.AddFile(f)) ok++;
                        else fail++;
                    }
                    if (ok > 0) _strip.Notify();
                    if (fail > 0) ShowTip(fail + " 个文件无法作为图片读取");
                }
            }
            finally { _picking = false; }
        }

        // 表单级拦截 Ctrl+V / Shift+Insert：剪贴板里有图片就贴进图片区，
        // 否则交回文本框走普通文本粘贴（此前只重写了 OnKeyDown，焦点在 TextBox 时
        // 按键被 TextBox 的 WM_PASTE 吞掉，表单层永远收不到，所以截图贴不进来）
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.V) || keyData == (Keys.Shift | Keys.Insert))
            {
                if (ImageStrip.ClipboardHasImage())
                {
                    PasteImage();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void PasteImage()
        {
            int n = _strip.AddFromClipboard();
            if (n <= 0) ShowTip("剪贴板里没有图片");
        }

        private void ShowTip(string text)
        {
            MessageBox.Show(this, text, "速答", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void Accept()
        {
            Question = (_qInput.Text ?? "").Trim();
            Answer = (_aInput.Text ?? "").Trim();
            ResultImages = new List<EditImage>(_strip.Items);
            HasNewImages = false;
            foreach (EditImage im in ResultImages)
            {
                if (im.IsNew) { HasNewImages = true; break; }
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                int v = 2;
                EdDwmSetWindowAttribute(Handle, 33, ref v, sizeof(int));
            }
            catch { }

            if (!string.IsNullOrEmpty(Answer)) { _aInput.Focus(); _aInput.SelectionStart = _aInput.TextLength; }
            else _qInput.Focus();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            // 顶部标题区可拖动窗口
            if (e.Button == MouseButtons.Left && e.Y < HeadH)
            {
                try
                {
                    EdReleaseCapture();
                    EdSendMessage(Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero);
                }
                catch { }
            }
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }
            if (e.KeyCode == Keys.Enter && (e.Control || e.Alt))
            {
                Accept();
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Color.White)) g.FillRectangle(b, ClientRectangle);

            TextRenderer.DrawText(g, Text, _headFont, new Rectangle(Pad, 0, ClientSize.Width - Pad * 2 - 44, HeadH),
                MainForm.TitleColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            using (Pen pen = new Pen(Color.FromArgb(236, 238, 243), 1f))
                g.DrawLine(pen, Pad, HeadH, ClientSize.Width - Pad, HeadH);

            int imgCount = _strip == null ? 0 : _strip.Items.Count;
            string tip = "Ctrl+Enter 保存 · Esc 取消 · 双击缩略图看大图";
            if (imgCount > 0) tip = "共 " + imgCount + " 张图片 · " + tip;
            using (Font tipFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular))
            {
                TextRenderer.DrawText(g, tip, tipFont,
                    new Rectangle(Pad, ClientSize.Height - Pad - 34, ClientSize.Width - Pad * 2 - 240, 30),
                    MainForm.SubColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (DialogResult != DialogResult.OK && _strip != null)
            {
                foreach (EditImage im in _strip.Items) im.ReleasePreview();
            }
            base.OnFormClosed(e);
        }
    }

    internal static class AppIcon
    {
        internal const string ResourceName = "app_f.ico";

        private static Icon _cached;
        private static MemoryStream _buffer;
        private static bool _tried;

        public static Icon Get()
        {
            if (_tried) return _cached;
            _tried = true;
            try
            {
                using (Stream s = typeof(AppIcon).Assembly.GetManifestResourceStream(ResourceName))
                {
                    if (s != null)
                    {
                        byte[] data = new byte[s.Length];
                        int read = 0, n;
                        while (read < data.Length && (n = s.Read(data, read, data.Length - read)) > 0) read += n;
                        _buffer = new MemoryStream(data, 0, read, false, true);
                        _cached = new Icon(_buffer);
                    }
                }
            }
            catch
            {
                _cached = null;
            }
            return _cached;
        }
    }

    internal static class TrayIconFactory
    {
        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Icon Create()
        {
            Icon embedded = AppIcon.Get();
            if (embedded != null)
            {
                try { return (Icon)embedded.Clone(); }
                catch { }
            }

            using (var bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.Clear(Color.Transparent);

                using (SolidBrush bg = new SolidBrush(Color.FromArgb(46, 51, 62)))
                    g.FillEllipse(bg, 0, 0, 32, 32);

                using (Font f = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    using (SolidBrush br = new SolidBrush(Color.White))
                        g.DrawString("话", f, br, new RectangleF(0, 1, 32, 32), sf);
                }

                IntPtr h = bmp.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(h))
                        return (Icon)tmp.Clone();
                }
                finally
                {
                    DestroyIcon(h);
                }
            }
        }
    }

    /// <summary>基于 GB2312 区位码的拼音首字母转换，覆盖常用汉字。</summary>
    internal static class Pinyin
    {
        private static readonly int[] CodeBounds =
        {
            -20319, -20284, -19776, -19219, -18711, -18527, -18240, -17923,
            -17418, -16475, -16213, -15641, -15166, -14923, -14915, -14631,
            -14150, -14091, -13319, -12839, -12557, -11848, -11056
        };

        private static readonly char[] Letters =
        {
            'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H',
            'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q',
            'R', 'S', 'T', 'W', 'X', 'Y', 'Z'
        };

        private static Encoding _enc;

        private static Encoding Gb
        {
            get
            {
                if (_enc == null)
                {
                    try { _enc = Encoding.GetEncoding(936); }
                    catch { _enc = Encoding.Default; }
                }
                return _enc;
            }
        }

        public static string ToInitials(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            // 整串一次成表：逐字符走查表，避免每字 ToString + 编码 + byte[] 分配
            char[] buf = new char[text.Length];
            int k = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= 0x4E00 && c <= 0x9FFF)
                {
                    buf[k++] = InitialOf(c);
                }
                else if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    buf[k++] = char.ToLowerInvariant(c);
                }
            }
            return k == 0 ? string.Empty : new string(buf, 0, k);
        }

        // 常用汉字 → 首字母的惰性查表（0x4E00..0x9FFF），'\0' 表示尚未计算
        private static readonly char[] Table = new char[0x9FFF - 0x4E00 + 1];

        private static char InitialOf(char ch)
        {
            int idx = ch - 0x4E00;
            char v = Table[idx];
            if (v != '\0') return v;
            v = GetInitial(ch);
            Table[idx] = v == '\0' ? ' ' : v;
            return Table[idx];
        }

        private static char GetInitial(char ch)
        {
            byte[] bytes = Gb.GetBytes(ch.ToString());
            if (bytes.Length < 2) return ' ';

            int code = (short)(bytes[0] * 256 + bytes[1] - 65536);

            if (code >= -20319 && code <= -10247)
            {
                for (int i = CodeBounds.Length - 1; i >= 0; i--)
                {
                    if (code >= CodeBounds[i]) return Letters[i];
                }
            }
            return ' ';
        }
    }
}

