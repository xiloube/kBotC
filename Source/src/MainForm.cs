using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace kBot
{
    public class MainForm : Form
    {
        // hotkey ids
        private const int HK_F2 = 1;
        private const int HK_F3 = 2;
        private const int HK_F9 = 3;
        private const int HK_F10 = 4;
        private const int HK_F11 = 5;

        // ---- state ----
        private List<Step> steps = new List<Step>();
        private int sel;
        private bool recording;
        private bool playing;
        private bool picking;
        private bool boxPicking;
        private string currentFile = "";
        private string recentFile;
        private string appDir;
        private List<SideEntry> sideEntries = new List<SideEntry>();
        private bool suppressSel;
        private bool logDirty;
        private Point lastMove = new Point(-1, -1);
        private long lastTick;
        private long recordStart;
        private HashSet<string> keysDown = new HashSet<string>();
        private HashSet<string> mouseDown = new HashSet<string>();
        private int jitterPx;
        private int timeJitter;
        private string moveSpeedSpec = "1";
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly List<UndoState> undoStack = new List<UndoState>();
        private const int MaxUndo = 50;
        private GlobalHooks hooks;
        private Player player;
        private StepDialog stepDialog;

        // timers
        private Timer sampleTimer;
        private Timer tickTimer;
        private Timer pickTimer;
        private Timer loopTimerUi;
        private Timer pauseTimer;
        private int lastRepeatVersion;

        // ---- controls: header ----
        private PictureBox logoPic;
        private Label titleText;
        private Label tagline;
        private Label recLabel;
        private Button helpBtn;

        // ---- toolbar ----
        private Button recordBtn;
        private Button playBtn;
        private Button stopBtn;
        private Button pickBtn;
        private Button clearBtn;
        private Button loadBtn;
        private Button saveBtn;
        private Label loopsLabel;
        private TextBox loopsBox;
        private CheckBox infiniteCheck;

        // ---- lists ----
        private Label colHash;
        private Label colDelay;
        private Label colType;
        private Label colDetails;
        private Label sideLabel;
        private Button sideClearBtn;
        private Button sideRefreshBtn;
        private StepListBox stepList;
        private DarkListBox sideList;
        private Label loopLogLabel;
        private DarkListBox loopLog;

        // ---- editor ----
        private Label editPanelLabel;
        private DarkComboBox editType;
        private TextBox editDelay;
        private TextBox editX;
        private TextBox editY;
        private TextBox editX2;
        private TextBox editY2;
        private TextBox editKey;
        private Button captureBtn;
        private Button setBoxBtn;
        private CheckBox adjustClick;
        private DarkComboBox clickStyle;
        private Button addClickBtn;
        private Button addWaitBtn;
        private Button addKeyBtn;
        private Button addFindBtn;
        private Panel quickPanel;
        private Timer glowTimer;
        private double glowPhase;
        private Button addStepBtn;
        private Button applyStepBtn;
        private Button deleteStepBtn;
        private Button upStepBtn;
        private Button downStepBtn;
        private Button dupBtn;
        private Button startRepBtn;
        private Button endRepBtn;
        private Label moveSpeedLabel;
        private TextBox moveSpeedBox;
        private Label modelLabel;
        private DarkComboBox modelCombo;
        private bool suppressModelChange;
        private int lastModelIndex;
        private Label profileLabel;
        private DarkComboBox profileCombo;
        private Button motionLabBtn;
        private TrajectoryVisualizerForm motionLab;
        private Button windowedBtn;
        private WindowedInstanceForm windowedInstance;
        private CheckBox cursorTrailCheck;
        private CursorTrailOverlay cursorTrail;
        private Label scanLabel;
        private TextBox scanBox;
        private Label scanWarn;
        private ToolTip scanTip;
        private Label jitterLabel;
        private TextBox jitterBox;
        private Label timeJitterLabel;
        private TextBox timeJitterBox;

        // ---- bottom ----
        private Label loopTimer;
        private Label statusText;
        private NotifyIcon trayIcon;

        public MainForm()
        {
            appDir = Application.StartupPath;
            recentFile = Path.Combine(appDir, "kBot-recent.ini");
            hooks = new GlobalHooks();
            BuildUi();
            BuildTimers();
        }

        // ==========================================================
        //  UI construction
        // ==========================================================
        private static int S(int v)
        {
            return Theme.S(v);
        }

        private void BuildUi()
        {
            Text = "kBot";
            Theme.StyleForm(this);
            ClientSize = new Size(S(920), S(640));
            MinimumSize = new Size(S(920), S(640));
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            DoubleBuffered = true;
            Theme.ApplyAppIcon(this);

            // ---------------- header ----------------
            int titleX = S(28);
            string logoPath = Theme.FindAsset("transparentkbotlogo.png");
            if (logoPath != null)
            {
                logoPic = new PictureBox();
                logoPic.Image = Image.FromFile(logoPath);
                logoPic.SizeMode = PictureBoxSizeMode.Zoom;
                logoPic.BackColor = Theme.Bg;
                logoPic.SetBounds(S(10), S(2), S(130), S(130));
                Controls.Add(logoPic);
                titleX = S(152);
            }

            titleText = Theme.MakeLabel("kBot");
            titleText.Font = Theme.Ui(16f, FontStyle.Bold);
            titleText.ForeColor = Theme.White;
            titleText.SetBounds(titleX, S(36), S(150), S(30));
            Controls.Add(titleText);

            tagline = Theme.MakeLabel("Human-like precision. Effortless macroing.");
            tagline.Font = Theme.CodeFont(10f);
            tagline.ForeColor = Theme.Muted;
            tagline.SetBounds(titleX, S(66), S(420), S(18));
            Controls.Add(tagline);

            recLabel = Theme.MakeLabel("");
            recLabel.Font = Theme.Ui(9f, FontStyle.Bold);
            recLabel.ForeColor = Theme.Red;
            recLabel.SetBounds(S(320), S(42), S(90), S(20));
            Controls.Add(recLabel);

            helpBtn = Theme.MakeButton("kBot Guide", false);
            helpBtn.SetBounds(S(800), S(36), S(105), S(30));
            helpBtn.Click += delegate { ShowHelp(); };
            Controls.Add(helpBtn);

            motionLabBtn = Theme.MakeButton("kBot Motion Lab", true);
            motionLabBtn.SetBounds(S(685), S(36), S(105), S(30));
            motionLabBtn.Font = Theme.Ui(8.5f);
            motionLabBtn.Click += delegate { OpenMotionLab(); };
            Controls.Add(motionLabBtn);

            windowedBtn = Theme.MakeButton("kBot Windowed Instance", true);
            windowedBtn.SetBounds(S(530), S(36), S(145), S(30));
            windowedBtn.Font = Theme.Ui(8.5f);
            windowedBtn.Click += delegate { OpenWindowedInstance(); };
            Controls.Add(windowedBtn);

            cursorTrailCheck = new CheckBox();
            cursorTrailCheck.Text = "Cursor trail";
            cursorTrailCheck.ForeColor = Theme.Text;
            cursorTrailCheck.BackColor = Theme.Bg;
            cursorTrailCheck.FlatStyle = FlatStyle.Flat;
            cursorTrailCheck.Font = Theme.Ui(9f);
            cursorTrailCheck.SetBounds(S(152), S(92), S(110), S(20));
            cursorTrailCheck.CheckedChanged += delegate { ToggleCursorTrail(); };
            Controls.Add(cursorTrailCheck);

            // Pulsing glow: the flagship feature draws attention to itself.
            glowTimer = new Timer();
            glowTimer.Interval = 90;
            glowTimer.Tick += delegate { PulseGlow(); };
            glowTimer.Start();

            // ---------------- toolbar ----------------
            recordBtn = Theme.MakeButton("Record (F9)", true);
            recordBtn.SetBounds(S(15), S(138), S(108), S(30));
            recordBtn.Click += delegate { ToggleRecord(); };
            Controls.Add(recordBtn);

            playBtn = Theme.MakeButton("Play (F10)", false);
            playBtn.SetBounds(S(131), S(138), S(88), S(30));
            playBtn.Click += delegate { PlayMacro(); };
            Controls.Add(playBtn);

            stopBtn = Theme.MakeButton("Stop (F11)", false);
            stopBtn.SetBounds(S(227), S(138), S(88), S(30));
            stopBtn.Click += delegate { StopPlayback(); };
            Controls.Add(stopBtn);

            pickBtn = Theme.MakeButton("Pick Pixel", false);
            pickBtn.SetBounds(S(323), S(138), S(104), S(30));
            pickBtn.Click += delegate { PickPixel(); };
            Controls.Add(pickBtn);

            clearBtn = Theme.MakeButton("Clear", false);
            clearBtn.SetBounds(S(435), S(138), S(76), S(30));
            clearBtn.Click += delegate { ClearEvents(); };
            Controls.Add(clearBtn);

            loadBtn = Theme.MakeButton("Load", false);
            loadBtn.SetBounds(S(519), S(138), S(76), S(30));
            loadBtn.Click += delegate { LoadMacro(); };
            Controls.Add(loadBtn);

            saveBtn = Theme.MakeButton("Save", false);
            saveBtn.SetBounds(S(603), S(138), S(76), S(30));
            saveBtn.Click += delegate { SaveMacro(); };
            Controls.Add(saveBtn);

            loopsLabel = Theme.MakeLabel("Loops:");
            loopsLabel.ForeColor = Theme.Muted;
            loopsLabel.SetBounds(S(778), S(144), S(36), S(20));
            Controls.Add(loopsLabel);

            loopsBox = Theme.MakeTextBox();
            loopsBox.Text = "1";
            loopsBox.SetBounds(S(812), S(142), S(40), S(22));
            Controls.Add(loopsBox);

            infiniteCheck = new CheckBox();
            infiniteCheck.Text = "\u221E";
            infiniteCheck.Font = Theme.Ui(12f);
            infiniteCheck.ForeColor = Theme.Text;
            infiniteCheck.BackColor = Theme.Bg;
            infiniteCheck.FlatStyle = FlatStyle.Flat;
            infiniteCheck.SetBounds(S(856), S(140), S(44), S(24));
            infiniteCheck.CheckedChanged += delegate { loopsBox.Enabled = !infiniteCheck.Checked; };
            Controls.Add(infiniteCheck);

            // ---------------- column headers ----------------
            colHash = MakeColumnLabel("#", S(19));
            colDelay = MakeColumnLabel("DELAY", S(59));
            colType = MakeColumnLabel("TYPE", S(131));
            colDetails = MakeColumnLabel("DETAILS", S(231));

            sideLabel = MakeColumnLabel("SCRIPTS / MACROS", S(648));

            sideClearBtn = Theme.MakeButton("Clear", false);
            sideClearBtn.SetBounds(S(778), S(179), S(60), S(22));
            sideClearBtn.Font = Theme.Ui(8f);
            sideClearBtn.Click += delegate { SideClearRecent(); };
            Controls.Add(sideClearBtn);

            sideRefreshBtn = Theme.MakeButton("Refresh", false);
            sideRefreshBtn.SetBounds(S(845), S(179), S(60), S(22));
            sideRefreshBtn.Font = Theme.Ui(8f);
            sideRefreshBtn.Click += delegate { RefreshSidebar(); };
            Controls.Add(sideRefreshBtn);

            // ---------------- lists ----------------
            stepList = new StepListBox();
            stepList.SetBounds(S(15), S(204), S(615), S(246));
            stepList.SelectedIndexChanged += StepListSelectionChanged;
            stepList.MouseDoubleClick += delegate(object s, MouseEventArgs e) { OnStepDoubleClick(e); };
            stepList.MouseUp += delegate(object s, MouseEventArgs e) { OnStepMouseUp(e); };
            Controls.Add(stepList);

            sideList = new DarkListBox();
            sideList.SetBounds(S(645), S(204), S(260), S(246));
            sideList.DoubleClick += delegate { OnSideDoubleClick(); };
            Controls.Add(sideList);

            loopLogLabel = MakeColumnLabel("LOOP TIMES", S(645));
            loopLog = new DarkListBox();
            loopLog.Font = Theme.Mono(9f);
            loopLog.SetBounds(S(645), S(488), S(260), S(140));
            Controls.Add(loopLog);

            // ---------------- edit panel ----------------
            editPanelLabel = Theme.MakeLabel("EDIT STEP");
            editPanelLabel.Font = Theme.Ui(8f, FontStyle.Bold);
            editPanelLabel.ForeColor = Theme.Red;
            editPanelLabel.SetBounds(S(15), S(470), S(120), S(16));
            Controls.Add(editPanelLabel);

            editType = new DarkComboBox();
            editType.SetBounds(S(15), S(490), S(78), S(22));
            editType.Items.AddRange(StepUtil.EditorTypes);
            editType.Items.Add("repeat_start");
            editType.Items.Add("repeat_end");
            editType.Items.Add("else");
            editType.Items.Add("endif");
            Controls.Add(editType);

            editDelay = MakeEdit(S(101), S(490), S(58));
            editX = MakeEdit(S(167), S(490), S(48));
            editY = MakeEdit(S(223), S(490), S(48));
            editX2 = MakeEdit(S(279), S(490), S(48));
            editY2 = MakeEdit(S(335), S(490), S(48));
            editKey = MakeEdit(S(391), S(490), S(110));

            captureBtn = Theme.MakeButton("Capture", false);
            captureBtn.SetBounds(S(505), S(489), S(68), S(26));
            captureBtn.Font = Theme.Ui(8.5f);
            captureBtn.Click += delegate { CaptureImage(); };
            Controls.Add(captureBtn);

            setBoxBtn = Theme.MakeButton("Set Box", false);
            setBoxBtn.SetBounds(S(577), S(489), S(70), S(26));
            setBoxBtn.Click += delegate { SetBox(); };
            Controls.Add(setBoxBtn);

            adjustClick = new CheckBox();
            adjustClick.Text = "Adjust click";
            adjustClick.ForeColor = Theme.Text;
            adjustClick.BackColor = Theme.Bg;
            adjustClick.FlatStyle = FlatStyle.Flat;
            adjustClick.Font = Theme.Ui(9f);
            adjustClick.SetBounds(S(651), S(491), S(80), S(20));
            adjustClick.CheckedChanged += delegate { clickStyle.Enabled = adjustClick.Checked; };
            Controls.Add(adjustClick);

            clickStyle = new DarkComboBox();
            clickStyle.SetBounds(S(735), S(490), S(165), S(22));
            clickStyle.Items.AddRange(StepUtil.ClickStyles);
            clickStyle.SelectedIndex = 2;
            clickStyle.Enabled = false;
            Controls.Add(clickStyle);

            quickPanel = new Panel();
            quickPanel.BackColor = Theme.Red;
            quickPanel.SetBounds(S(15), S(521), S(232), S(26));
            Controls.Add(quickPanel);

            addClickBtn = MakeQuickButton("+ Click", S(3), delegate { AddClick(); });
            addWaitBtn = MakeQuickButton("+ Wait", S(60), delegate { AddWait(); });
            addKeyBtn = MakeQuickButton("+ Key", S(117), delegate { AddKey(); });
            addFindBtn = MakeQuickButton("+ Find", S(174), delegate { AddFind(); });
            addStepBtn = MakeActionButton("Add", S(253), S(521), S(54), delegate { AddStep(); });
            applyStepBtn = MakeActionButton("Save", S(311), S(521), S(54), delegate { ApplyStep(); });
            deleteStepBtn = MakeActionButton("Delete", S(369), S(521), S(54), delegate { DeleteStep(); });
            upStepBtn = MakeActionButton("Up", S(427), S(521), S(46), delegate { MoveStepUp(); });
            downStepBtn = MakeActionButton("Down", S(477), S(521), S(46), delegate { MoveStepDown(); });
            dupBtn = MakeActionButton("Duplicate", S(529), S(521), S(64), delegate { DuplicateSelected(); });

            startRepBtn = MakeActionButton("Start repeat", S(15), S(553), S(100), delegate { StartRepeat(); });
            endRepBtn = MakeActionButton("End repeat", S(121), S(553), S(100), delegate { EndRepeat(); });

            moveSpeedLabel = Theme.MakeLabel("Move speed:");
            moveSpeedLabel.SetBounds(S(235), S(557), S(64), S(20));
            Controls.Add(moveSpeedLabel);

            moveSpeedBox = MakeEdit(S(303), S(553), S(50));
            moveSpeedBox.Text = "1";

            modelLabel = Theme.MakeLabel("Model:");
            modelLabel.SetBounds(S(365), S(557), S(40), S(20));
            Controls.Add(modelLabel);

            modelCombo = new DarkComboBox();
            modelCombo.SetBounds(S(408), S(553), S(110), S(22));
            modelCombo.Items.AddRange(new string[] { "Combined", "Min-jerk", "Stochastic", "Bezier (legacy)", "Organic (legacy)", "AI Neural Engine" });
            modelCombo.SelectedIndex = 0;
            modelCombo.SelectedIndexChanged += delegate { ModelComboChanged(); };
            Controls.Add(modelCombo);

            profileLabel = Theme.MakeLabel("Profile:");
            profileLabel.SetBounds(S(528), S(557), S(45), S(20));
            Controls.Add(profileLabel);

            profileCombo = new DarkComboBox();
            profileCombo.SetBounds(S(575), S(553), S(105), S(22));
            profileCombo.Items.AddRange(new string[] { "Precise", "Relaxed", "Fast", "Careful" });
            profileCombo.SelectedIndex = 1;
            Controls.Add(profileCombo);

            scanLabel = Theme.MakeLabel("Pixel scan:");
            scanLabel.SetBounds(S(688), S(557), S(62), S(20));
            Controls.Add(scanLabel);

            scanBox = MakeEdit(S(752), S(553), S(40));
            scanBox.Text = "50";
            scanBox.TextChanged += delegate { UpdateScanWarning(); };

            scanWarn = Theme.MakeLabel("");
            scanWarn.Font = Theme.Ui(8f);
            scanWarn.ForeColor = Theme.Red;
            scanWarn.SetBounds(S(798), S(557), S(120), S(20));
            Controls.Add(scanWarn);

            scanTip = new ToolTip();
            scanTip.SetToolTip(scanBox, "How often pixel waits look at the screen, in milliseconds.\nLower reacts faster but uses more CPU, especially when searching a box.");
            scanTip.SetToolTip(scanWarn, "Scanning faster than every 25 ms strains the CPU.");

            jitterLabel = Theme.MakeLabel("Random value:");
            jitterLabel.SetBounds(S(605), S(525), S(64), S(20));
            Controls.Add(jitterLabel);

            jitterBox = MakeEdit(S(673), S(521), S(40));
            jitterBox.Text = "0";

            timeJitterLabel = Theme.MakeLabel("Timing +/-:");
            timeJitterLabel.SetBounds(S(721), S(525), S(56), S(20));
            Controls.Add(timeJitterLabel);

            timeJitterBox = MakeEdit(S(781), S(521), S(40));
            timeJitterBox.Text = "0";

            // ---------------- bottom ----------------
            loopTimer = Theme.MakeLabel("00:00:00:000");
            loopTimer.Font = Theme.Mono(9f, FontStyle.Bold);
            loopTimer.TextAlign = ContentAlignment.MiddleCenter;
            loopTimer.SetBounds(S(360), S(608), S(200), S(22));
            Controls.Add(loopTimer);

            statusText = Theme.MakeLabel("");
            statusText.AutoEllipsis = true;
            statusText.SetBounds(S(15), S(585), S(890), S(20));
            Controls.Add(statusText);

            // tray icon
            try
            {
                trayIcon = new NotifyIcon();
                trayIcon.Text = "kBot";
                trayIcon.Icon = Icon;
                ContextMenuStrip trayMenu = new ContextMenuStrip();
                trayMenu.Items.Add("Show kBot", null, delegate { Show(); Activate(); });
                trayMenu.Items.Add("Exit", null, delegate { Close(); });
                trayIcon.ContextMenuStrip = trayMenu;
                trayIcon.Visible = true;
            }
            catch
            {
                trayIcon = null;
            }
        }

        private Label MakeColumnLabel(string text, int x)
        {
            Label l = Theme.MakeLabel(text);
            l.Font = Theme.Ui(8f);
            l.ForeColor = Theme.Muted;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.SetBounds(x, S(186), S(120), S(18));
            Controls.Add(l);
            return l;
        }

        private TextBox MakeEdit(int x, int y, int w)
        {
            TextBox t = Theme.MakeTextBox();
            t.SetBounds(x, y, w, S(24));
            Controls.Add(t);
            return t;
        }

        private Button MakeActionButton(string text, int x, int y, int w, EventHandler onClick)
        {
            Button b = Theme.MakeButton(text, false);
            b.SetBounds(x, y, w, S(26));
            b.Font = Theme.Ui(8.5f);
            b.Click += onClick;
            Controls.Add(b);
            return b;
        }

        private Button MakeQuickButton(string text, int x, EventHandler onClick)
        {
            Button b = Theme.MakeButton(text, false);
            b.Font = Theme.Ui(8.5f);
            b.FlatAppearance.BorderSize = 0;
            b.SetBounds(x, S(2), S(54), S(22));
            b.Click += onClick;
            quickPanel.Controls.Add(b);
            return b;
        }

        private void BuildTimers()
        {
            sampleTimer = new Timer();
            sampleTimer.Interval = 15;
            sampleTimer.Tick += delegate { SampleMouse(); };

            tickTimer = new Timer();
            tickTimer.Interval = 500;
            tickTimer.Tick += delegate { RecordTick(); };

            pickTimer = new Timer();
            pickTimer.Interval = 40;
            pickTimer.Tick += delegate { PickTick(); };

            loopTimerUi = new Timer();
            loopTimerUi.Interval = 100;
            loopTimerUi.Tick += delegate { LoopTimerTick(); };

            // 1ms cadence for the live Pause ( x / x ) counter (timer resolution is
            // raised to 1ms by the player while it runs).
            pauseTimer = new Timer();
            pauseTimer.Interval = 1;
            pauseTimer.Tick += delegate { PauseTick(); };
        }

        // ==========================================================
        //  Lifecycle
        // ==========================================================
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            Theme.SetCue(editDelay, "delay / min-max");
            Theme.SetCue(editX, "x");
            Theme.SetCue(editY, "y");
            Theme.SetCue(editX2, "x2");
            Theme.SetCue(editY2, "y2");
            Theme.SetCue(editKey, "key / color / text");

            LayoutAll();
            RegisterHotkeys();
            RefreshSidebar();
            RefreshList();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(this);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated)
                LayoutAll();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            CloseCursorTrail();
            if (windowedInstance != null && !windowedInstance.IsDisposed)
                windowedInstance.Close();
            if (glowTimer != null)
                glowTimer.Stop();
            if (recording)
                StopRecording();
            if (picking)
                StopPicking();
            UnregisterHotkeys();
            if (player != null)
                player.Stop();
            if (hooks != null)
            {
                hooks.Stop();
                hooks.Dispose();
            }
            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
                trayIcon = null;
            }
            base.OnFormClosing(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.Z)
            {
                // Let text fields use their own undo.
                if (ActiveControl is TextBox || ActiveControl is ComboBox)
                {
                    base.OnKeyDown(e);
                    return;
                }
                if (recording || playing)
                    return;
                UndoLastAction();
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Escape)
            {
                if (boxPicking)
                {
                    e.Handled = true;
                    return;
                }
                if (picking)
                {
                    StopPicking();
                    e.Handled = true;
                    return;
                }
                if (playing)
                {
                    StopPlayback();
                    e.Handled = true;
                    return;
                }
                if (recording)
                {
                    e.Handled = true;
                    return;
                }
                Close();
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        // ==========================================================
        //  Hotkeys
        // ==========================================================
        private void RegisterHotkeys()
        {
            bool ok = true;
            ok &= Native.RegisterHotKey(Handle, HK_F2, 0, 0x71);
            ok &= Native.RegisterHotKey(Handle, HK_F3, 0, 0x72);
            ok &= Native.RegisterHotKey(Handle, HK_F9, 0, 0x78);
            ok &= Native.RegisterHotKey(Handle, HK_F10, 0, 0x79);
            ok &= Native.RegisterHotKey(Handle, HK_F11, 0, 0x7A);
            if (!ok)
                SetStatus("Warning: one or more global hotkeys could not be registered (another kBot instance?).");
        }

        private void UnregisterHotkeys()
        {
            if (!IsHandleCreated)
                return;
            Native.UnregisterHotKey(Handle, HK_F2);
            Native.UnregisterHotKey(Handle, HK_F3);
            Native.UnregisterHotKey(Handle, HK_F9);
            Native.UnregisterHotKey(Handle, HK_F10);
            Native.UnregisterHotKey(Handle, HK_F11);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312) // WM_HOTKEY
            {
                int id = m.WParam.ToInt32();
                switch (id)
                {
                    case HK_F2: CaptureClickPos(); break;
                    case HK_F3: LockColor(); break;
                    case HK_F9: ToggleRecord(); break;
                    case HK_F10: PlayMacro(); break;
                    case HK_F11: StopPlayback(); break;
                }
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        // ==========================================================
        //  Layout (mirrors the AHK MainGuiSize)
        // ==========================================================
        private void LayoutAll()
        {
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w < S(400) || h < S(300))
                return;

            int listW = w - S(305);
            int listH = h - S(204) - S(185);
            if (listH < S(100))
                listH = S(100);

            stepList.SetBounds(S(15), S(204), listW, listH);

            int sideX = w - S(275);
            sideLabel.SetBounds(sideX, S(186), S(120), S(16));
            sideClearBtn.SetBounds(sideX + S(133), S(179), S(60), S(22));
            sideRefreshBtn.SetBounds(sideX + S(200), S(179), S(60), S(22));

            int sideListH = listH - S(170);
            if (sideListH < S(60))
                sideListH = S(60);
            sideList.SetBounds(sideX, S(204), S(260), sideListH);
            loopLogLabel.SetBounds(sideX, S(204) + sideListH + S(6), S(120), S(16));
            loopLog.SetBounds(sideX, S(204) + sideListH + S(24), S(260), S(140));

            loopTimer.SetBounds(w / 2 - S(100), h - S(32), S(200), S(22));

            int panelY = h - S(170);
            editPanelLabel.SetBounds(S(15), panelY, S(120), S(16));
            int fy = panelY + S(20);

            editType.Location = new Point(editType.Left, fy);
            editDelay.Location = new Point(editDelay.Left, fy);
            editX.Location = new Point(editX.Left, fy);
            editY.Location = new Point(editY.Left, fy);
            editX2.Location = new Point(editX2.Left, fy);
            editY2.Location = new Point(editY2.Left, fy);
            editKey.Location = new Point(editKey.Left, fy);
            captureBtn.Location = new Point(captureBtn.Left, fy - S(1));
            setBoxBtn.Location = new Point(setBoxBtn.Left, fy - S(1));
            adjustClick.Location = new Point(adjustClick.Left, fy + S(1));
            clickStyle.Location = new Point(clickStyle.Left, fy);

            quickPanel.Location = new Point(quickPanel.Left, fy + S(31));
            addStepBtn.Location = new Point(addStepBtn.Left, fy + S(31));
            applyStepBtn.Location = new Point(applyStepBtn.Left, fy + S(31));
            deleteStepBtn.Location = new Point(deleteStepBtn.Left, fy + S(31));
            upStepBtn.Location = new Point(upStepBtn.Left, fy + S(31));
            downStepBtn.Location = new Point(downStepBtn.Left, fy + S(31));
            dupBtn.Location = new Point(dupBtn.Left, fy + S(31));

            startRepBtn.Location = new Point(startRepBtn.Left, fy + S(63));
            endRepBtn.Location = new Point(endRepBtn.Left, fy + S(63));
            AlignFieldLabel(moveSpeedLabel, fy + S(63));
            moveSpeedBox.Location = new Point(moveSpeedBox.Left, fy + S(63));
            AlignFieldLabel(modelLabel, fy + S(63));
            modelCombo.Location = new Point(modelCombo.Left, fy + S(63));
            AlignFieldLabel(profileLabel, fy + S(63));
            profileCombo.Location = new Point(profileCombo.Left, fy + S(63));
            AlignFieldLabel(scanLabel, fy + S(63));
            scanBox.Location = new Point(scanBox.Left, fy + S(63));
            AlignFieldLabel(scanWarn, fy + S(63));
            AlignFieldLabel(jitterLabel, fy + S(31));
            jitterBox.Location = new Point(jitterBox.Left, fy + S(31));
            AlignFieldLabel(timeJitterLabel, fy + S(31));
            timeJitterBox.Location = new Point(timeJitterBox.Left, fy + S(31));

            statusText.SetBounds(S(15), h - S(55), listW, S(20));

            helpBtn.Location = new Point(w - S(120), S(36));
            motionLabBtn.Location = new Point(w - S(235), S(36));
            windowedBtn.Location = new Point(w - S(390), S(36));
            AlignFieldLabel(loopsLabel, S(142));
            loopsBox.Location = new Point(w - S(108), S(142));
            infiniteCheck.Location = new Point(w - S(64), S(140));
        }

        /// <summary>Centres a label vertically against its field (same top, same height).</summary>
        private static void AlignFieldLabel(Label l, int y)
        {
            l.SetBounds(l.Left, y, l.Width, Theme.S(24));
            l.TextAlign = ContentAlignment.MiddleLeft;
        }

        // ==========================================================
        //  Status helpers
        // ==========================================================
        private void SetStatus(string msg)
        {
            statusText.Text = msg;
        }

        private static int ParseInt(string s)
        {
            int n;
            return int.TryParse((s ?? "").Trim(), out n) ? n : 0;
        }

        private static bool TryParseRange(string spec, out int lo, out int hi)
        {
            lo = 0;
            hi = 0;
            spec = (spec ?? "").Trim();
            int pos = spec.IndexOf('-');
            if (pos > 0)
            {
                if (!int.TryParse(spec.Substring(0, pos), out lo) || !int.TryParse(spec.Substring(pos + 1), out hi))
                    return false;
            }
            else
            {
                if (!int.TryParse(spec, out lo))
                    return false;
                hi = lo;
            }
            if (hi < lo)
            {
                int t = lo;
                lo = hi;
                hi = t;
            }
            return true;
        }

        private bool BusyEditing()
        {
            if (recording || playing || boxPicking)
            {
                SetStatus("Stop recording, playback or box selection before editing steps.");
                return true;
            }
            return false;
        }

        private bool MouseOverGui(int x, int y)
        {
            if (!IsHandleCreated)
                return false;
            Rectangle r = Bounds;
            return x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom;
        }

        // ==========================================================
        //  Recording
        // ==========================================================
        private void ToggleRecord()
        {
            if (recording)
                StopRecording();
            else
                StartRecording();
        }

        private void StartRecording()
        {
            if (playing)
            {
                SetStatus("Cannot record while playback is running.");
                return;
            }
            if (boxPicking)
                return;
            if (picking)
                StopPicking();

            steps.Clear();
            sel = 0;
            keysDown.Clear();
            mouseDown.Clear();
            logDirty = false;
            lastMove = new Point(-1, -1);
            lastTick = clock.ElapsedMilliseconds;
            recordStart = lastTick;
            recording = true;

            hooks.MouseDown += HookMouseDown;
            hooks.MouseUp += HookMouseUp;
            hooks.MouseWheel += HookWheel;
            hooks.KeyChanged += HookKey;
            hooks.Start();
            sampleTimer.Start();
            tickTimer.Start();

            recordBtn.Text = "Stop (F9)";
            recLabel.Text = "REC";
            RefreshList();
            SetStatus("Recording... press F9 to stop.");
        }

        private void StopRecording()
        {
            if (!recording)
                return;
            recording = false;
            hooks.MouseDown -= HookMouseDown;
            hooks.MouseUp -= HookMouseUp;
            hooks.MouseWheel -= HookWheel;
            hooks.KeyChanged -= HookKey;
            hooks.Stop();
            sampleTimer.Stop();
            tickTimer.Stop();
            FlushHeldInput();

            recordBtn.Text = "Record (F9)";
            recLabel.Text = "";
            RefreshList();
            SetStatus("Recorded " + steps.Count + " step(s). Select a step to edit it, or press F10 to play.");
        }

        private void HookMouseDown(string btn, int x, int y)
        {
            if (!recording || MouseOverGui(x, y))
                return;
            if (!mouseDown.Add(btn))
                return;
            AddEvent("mdown", x, y, btn);
        }

        private void HookMouseUp(string btn, int x, int y)
        {
            if (!recording)
                return;
            if (!mouseDown.Remove(btn))
                return;
            AddEvent("mup", x, y, btn);
        }

        private void HookWheel(int delta, int x, int y)
        {
            if (!recording || MouseOverGui(x, y))
                return;
            AddEvent(delta > 0 ? "wheelup" : "wheeldown", x, y, "");
        }

        private void HookKey(KeyDef def, bool down)
        {
            if (!recording || def == null)
                return;
            string name = def.Name;
            if (name == "F9" || name == "F10" || name == "F11")
                return;
            if (down)
            {
                if (!keysDown.Add(name))
                    return;
                AddEvent("keydown", 0, 0, name);
            }
            else
            {
                keysDown.Remove(name);
                AddEvent("keyup", 0, 0, name);
            }
        }

        private void FlushHeldInput()
        {
            List<string> held = new List<string>(keysDown);
            foreach (string key in held)
                AddEvent("keyup", 0, 0, key);
            keysDown.Clear();
            if (mouseDown.Count > 0)
            {
                Point p = Cursor.Position;
                List<string> btns = new List<string>(mouseDown);
                foreach (string btn in btns)
                    AddEvent("mup", p.X, p.Y, btn);
            }
            mouseDown.Clear();
        }

        private void AddEvent(string type, int x, int y, string key)
        {
            long now = clock.ElapsedMilliseconds;
            long delay = now - lastTick;
            lastTick = now;
            Step e = new Step();
            e.Type = type;
            e.X = x;
            e.Y = y;
            e.Key = key;
            e.Delay = delay.ToString();
            steps.Add(e);
            logDirty = true;
        }

        private void SampleMouse()
        {
            if (!recording)
                return;
            Point p = Cursor.Position;
            if (MouseOverGui(p.X, p.Y))
                return;
            if (p == lastMove)
                return;
            lastMove = p;
            AddEvent("move", p.X, p.Y, "");
        }

        private void RecordTick()
        {
            if (!recording)
                return;
            if (logDirty)
            {
                logDirty = false;
                RefreshList();
            }
            if (steps.Count == 0)
            {
                long elapsed = (clock.ElapsedMilliseconds - recordStart) / 1000;
                if (elapsed >= 3)
                    SetStatus("Recording... no input captured yet. Move or click OUTSIDE this window. If you act in the game and nothing appears, run the game and this recorder at the same privilege level (both normal or both as administrator).");
                else
                    SetStatus("Recording... press F9 to stop.");
            }
            else
            {
                SetStatus("Recording... " + steps.Count + " step(s). Press F9 to stop.");
            }
        }

        // ==========================================================
        //  Playback
        // ==========================================================
        private void PlayMacro()
        {
            if (recording)
            {
                SetStatus("Stop recording first (F9).");
                return;
            }
            if (picking)
                StopPicking();
            if (boxPicking)
                return;
            if (playing)
            {
                SetStatus("Playback is already running (F11 to stop).");
                return;
            }
            if (steps.Count < 1)
            {
                SetStatus("Nothing to play. Record or load a macro first.");
                return;
            }

            int loops;
            if (!int.TryParse(loopsBox.Text.Trim(), out loops) || loops < 1)
                loops = 1;
            jitterPx = ParseInt(jitterBox.Text);
            if (jitterPx < 0) jitterPx = 0;
            timeJitter = ParseInt(timeJitterBox.Text);
            if (timeJitter < 0) timeJitter = 0;
            moveSpeedSpec = moveSpeedBox.Text.Trim();
            if (moveSpeedSpec.Length == 0)
                moveSpeedSpec = "1";

            playing = true;
            playBtn.Text = "Playing...";
            SetStatus("Starting in 1 second... Press F11 to cancel.");
            loopLog.Items.Clear();
            loopTimer.Text = "00:00:00:000";

            player = new Player();
            player.StepStarted += PlayerStepStarted;
            player.LoopFinished += PlayerLoopFinished;
            player.Finished += PlayerFinished;

            PlayOptions o = new PlayOptions();
            o.Loops = loops;
            o.Infinite = infiniteCheck.Checked;
            o.JitterPx = jitterPx;
            o.TimeJitter = timeJitter;
            o.MoveSpeed = moveSpeedSpec;
            o.MotorModel = MotorModelFromUi();
            o.MotorProfile = MotorProfileFromUi();
            o.TargetWidth = 24;
            o.PixelScanMs = ParseInt(scanBox.Text);
            if (o.PixelScanMs < 5) o.PixelScanMs = 5;
            if (o.PixelScanMs > 2000) o.PixelScanMs = 2000;
            o.WarmupMs = 1000;
            foreach (Step s in steps)
            {
                s.LiveRepeatCurrent = 0;
                s.LiveRepeatTotal = 0;
            }
            lastRepeatVersion = 0;
            player.Start(steps, o);
            loopTimerUi.Start();
            stepList.PauseStepIndex = -1;
            pauseTimer.Start();
        }

        private void StopPlayback()
        {
            if (player != null)
                player.Stop();
        }

        private void PlayerStepStarted(int idx)
        {
            BeginInvokeUi(delegate
            {
                if (idx < 1 || idx > steps.Count)
                    return;
                suppressSel = true;
                stepList.SelectedIndex = idx - 1;
                suppressSel = false;
                LoadStepToEditor(idx);
                SetStatus("Playing step #" + idx + " of " + steps.Count + " (" + steps[idx - 1].Type + ")...");
            });
        }

        private void PlayerLoopFinished(int loopIndex, string text)
        {
            BeginInvokeUi(delegate
            {
                loopLog.Items.Add("Loop " + loopIndex + ": " + text);
                loopLog.TopIndex = Math.Max(0, loopLog.Items.Count - 1);
                loopTimer.Text = text;
            });
        }

        private void PlayerFinished(bool aborted)
        {
            BeginInvokeUi(delegate
            {
                playing = false;
                playBtn.Text = "Play (F10)";
                loopTimerUi.Stop();
                pauseTimer.Stop();
                stepList.PauseStepIndex = -1;
                foreach (Step s in steps)
                {
                    s.LiveRepeatCurrent = 0;
                    s.LiveRepeatTotal = 0;
                }
                stepList.Invalidate();
                SetStatus(aborted ? "Playback stopped." : "Playback finished.");
            });
        }

        /// <summary>Copies the player's live wait progress into the step list.</summary>
        private void PauseTick()
        {
            if (player == null)
                return;

            // Live repeat counters (actual count chosen / current iteration).
            if (player.RepeatVersion != lastRepeatVersion)
            {
                lastRepeatVersion = player.RepeatVersion;
                stepList.Invalidate();
            }

            int idx = player.ProgressStep;
            int elapsed = player.ProgressElapsed;
            int total = player.ProgressTotal;
            if (idx == stepList.PauseStepIndex && elapsed == stepList.PauseElapsed && total == stepList.PauseTotal)
                return;
            int old = stepList.PauseStepIndex;
            stepList.PauseStepIndex = idx;
            stepList.PauseElapsed = elapsed;
            stepList.PauseTotal = total;
            InvalidateStepRow(old);
            InvalidateStepRow(idx);
        }

        private void InvalidateStepRow(int oneBased)
        {
            if (oneBased < 1 || oneBased > stepList.Items.Count)
                return;
            stepList.Invalidate(stepList.GetItemRectangle(oneBased - 1));
        }

        private void LoopTimerTick()
        {
            if (player != null && player.Running)
                loopTimer.Text = StepUtil.FormatMs(player.ElapsedLoopMs);
        }

        private void BeginInvokeUi(Action action)
        {
            if (IsDisposed || !IsHandleCreated)
                return;
            try
            {
                BeginInvoke(action);
            }
            catch
            {
                // window went away
            }
        }

        // ==========================================================
        //  Motor engine selection
        // ==========================================================
        private string MotorModelFromUi()
        {
            if (modelCombo == null)
                return "combined";
            switch (modelCombo.SelectedIndex)
            {
                case 1: return "minjerk";
                case 2: return "stochastic";
                case 3: return "bezier";
                case 4: return "organic";
                default: return "combined";
            }
        }

        private const int AiNeuralEngineIndex = 5;

        private void ModelComboChanged()
        {
            if (suppressModelChange)
                return;
            if (modelCombo.SelectedIndex == AiNeuralEngineIndex)
            {
                InfoForm.ShowInfo(this, "AI Neural Engine",
                    "This feature is not yet implemented.\r\n\r\nThe AI Neural Engine will be added in a future version. Running it will require a CPU with an NPU (Neural Processing Unit).");
                suppressModelChange = true;
                modelCombo.SelectedIndex = lastModelIndex;
                suppressModelChange = false;
                return;
            }
            lastModelIndex = modelCombo.SelectedIndex;
        }

        private string MotorProfileFromUi()
        {
            if (profileCombo == null)
                return "relaxed";
            switch (profileCombo.SelectedIndex)
            {
                case 0: return "precise";
                case 2: return "fast";
                case 3: return "careful";
                default: return "relaxed";
            }
        }

        private void UpdateScanWarning()
        {
            int ms = ParseInt(scanBox.Text);
            if (ms > 0 && ms < 25)
            {
                scanWarn.Text = "! fast = CPU strain";
                scanBox.ForeColor = Theme.Red;
            }
            else
            {
                scanWarn.Text = "";
                scanBox.ForeColor = Theme.Text;
            }
        }

        private void OpenMotionLab()
        {
            if (motionLab != null && !motionLab.IsDisposed)
            {
                motionLab.Activate();
                return;
            }
            motionLab = new TrajectoryVisualizerForm();
            motionLab.Show(this);
        }

        private void OpenWindowedInstance()
        {
            if (windowedInstance != null && !windowedInstance.IsDisposed)
            {
                windowedInstance.Activate();
                return;
            }
            windowedInstance = new WindowedInstanceForm();
            // No owner: the box behaves like a normal window - it can go behind
            // kBot, be minimized to the taskbar and be restored independently.
            windowedInstance.Show();
        }

        private void ToggleCursorTrail()
        {
            if (cursorTrailCheck.Checked)
            {
                if (cursorTrail == null || cursorTrail.IsDisposed)
                {
                    cursorTrail = new CursorTrailOverlay();
                    cursorTrail.Show();
                }
            }
            else
            {
                CloseCursorTrail();
            }
        }

        private void CloseCursorTrail()
        {
            if (cursorTrail == null)
                return;
            CursorTrailOverlay trail = cursorTrail;
            cursorTrail = null;
            if (!trail.IsDisposed)
                trail.Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            DrawGlow(e.Graphics, motionLabBtn, Theme.Red, (Math.Sin(glowPhase) + 1.0) / 2.0);
            DrawGlow(e.Graphics, windowedBtn, Theme.Green, (Math.Sin(glowPhase + 2.1) + 1.0) / 2.0);
        }

        /// <summary>Soft halo around a glowing header button, pulsing with it.</summary>
        private void DrawGlow(Graphics g, Button btn, Color color, double k)
        {
            if (btn == null || btn.IsDisposed)
                return;
            Rectangle r = btn.Bounds;
            int spread = S(10);
            int maxAlpha = (int)Math.Round(70 + 90 * k);
            System.Drawing.Drawing2D.SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            for (int i = spread; i >= 1; i--)
            {
                int alpha = (int)Math.Round(maxAlpha * (spread - i + 1.0) / spread);
                if (alpha < 3)
                    continue;
                Rectangle layer = new Rectangle(r.Left - i, r.Top - i, r.Width + i * 2, r.Height + i * 2);
                using (Pen pen = new Pen(Color.FromArgb(alpha, color), 1.4f))
                    g.DrawRectangle(pen, layer);
            }
            g.SmoothingMode = old;
        }

        private void PulseGlow()
        {
            glowPhase += 0.22;
            PulseButton(motionLabBtn, Theme.RedDark, Theme.Red, (Math.Sin(glowPhase) + 1.0) / 2.0);
            PulseButton(windowedBtn, Theme.GreenDark, Theme.Green, (Math.Sin(glowPhase + 2.1) + 1.0) / 2.0);
        }

        private void PulseButton(Button btn, Color dark, Color bright, double k)
        {
            if (btn == null || btn.IsDisposed)
                return;
            Color c = BlendColor(dark, bright, 0.45 + 0.55 * k);
            btn.BackColor = c;
            btn.FlatAppearance.MouseOverBackColor = c;
            btn.FlatAppearance.BorderColor = c;

            // repaint just the halo + button area
            Rectangle r = btn.Bounds;
            int pad = S(14);
            Invalidate(new Rectangle(r.Left - pad, r.Top - pad, r.Width + pad * 2, r.Height + pad * 2));
        }

        private static Color BlendColor(Color a, Color b, double f)
        {
            if (f < 0) f = 0;
            if (f > 1) f = 1;
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * f),
                (int)Math.Round(a.G + (b.G - a.G) * f),
                (int)Math.Round(a.B + (b.B - a.B) * f));
        }

        // ==========================================================
        //  Pixel picking
        // ==========================================================
        private void PickPixel()
        {
            if (picking)
            {
                StopPicking();
                return;
            }
            if (recording || playing)
            {
                SetStatus("Stop recording or playback first.");
                return;
            }
            if (boxPicking)
                return;
            StartPicking();
        }

        private void StartPicking()
        {
            picking = true;
            // The trail dot sits right on the cursor - keep it off the screen
            // while the pixel under the cursor is being read.
            CursorTrailOverlay.Suppress();
            hooks.MouseDown += PickMouseDown;
            hooks.Start();
            pickTimer.Start();
            pickBtn.Text = "Cancel Pick";
        }

        private void StopPicking()
        {
            if (!picking)
                return;
            picking = false;
            pickTimer.Stop();
            hooks.MouseDown -= PickMouseDown;
            if (!recording)
                hooks.Stop();
            pickBtn.Text = "Pick Pixel";
            CursorTrailOverlay.Unsuppress();
            SetStatus("Pixel picking cancelled.");
        }

        private void PickTick()
        {
            if (!picking)
                return;
            Point p = Cursor.Position;
            string hex = ScreenSearch.GetHexAt(p.X, p.Y);
            SetStatus("Picking pixel: (" + p.X + ", " + p.Y + ")  #" + hex + "  - click to add a step, Esc to cancel");
            if ((Native.GetAsyncKeyState(0x1B) & 0x8000) != 0)
                StopPicking();
        }

        private void PickMouseDown(string btn, int x, int y)
        {
            if (!picking || btn != "left")
                return;
            if (MouseOverGui(x, y))
                return;
            string color = ScreenSearch.GetHexAt(x, y);
            editKey.Text = color;
            PushUndo("add pixel step");
            Step e = new Step();
            e.Type = "pixel";
            e.X = x;
            e.Y = y;
            e.Key = color;
            e.Delay = "5000";
            steps.Add(e);
            sel = steps.Count;
            RefreshList();
            StopPicking();
            SetStatus("Pixel step added: #" + color + " at (" + x + ", " + y + "). Edit the delay to change the wait timeout.");
        }

        // ==========================================================
        //  F2 / F3
        // ==========================================================
        private void CaptureClickPos()
        {
            if (recording || playing || boxPicking || picking)
            {
                SetStatus("Cannot capture a position right now.");
                return;
            }
            Point p = Cursor.Position;
            if (stepDialog != null && stepDialog.Visible)
            {
                stepDialog.SetPosition(p.X, p.Y);
                SetStatus("Captured mouse position: (" + p.X + ", " + p.Y + ") into the step editor.");
                return;
            }
            editX.Text = p.X.ToString();
            editY.Text = p.Y.ToString();
            SetStatus("Captured mouse position: (" + p.X + ", " + p.Y + "). Click Add or Save to store it.");
        }

        private void LockColor()
        {
            if (recording || playing)
            {
                SetStatus("Cannot capture a color right now.");
                return;
            }
            Point p = Cursor.Position;
            bool trailVisible = cursorTrail != null && cursorTrail.Visible;
            if (trailVisible)
            {
                CursorTrailOverlay.Suppress();
                Application.DoEvents();
                System.Threading.Thread.Sleep(20);
            }
            string color = ScreenSearch.GetHexAt(p.X, p.Y);
            if (trailVisible)
                CursorTrailOverlay.Unsuppress();
            editKey.Text = color;
            editX.Text = p.X.ToString();
            editY.Text = p.Y.ToString();
            if (picking)
                StopPicking();
            SetStatus("Locked color #" + color + " at (" + p.X + ", " + p.Y + ") into the key field.");
        }

        // ==========================================================
        //  Image capture
        // ==========================================================
        private void CaptureImage()
        {
            if (recording || playing || boxPicking)
            {
                SetStatus("Stop recording, playback or box selection first.");
                return;
            }
            if (picking)
                StopPicking();
            boxPicking = true;
            CursorTrailOverlay.Suppress();
            try
            {
                using (BoxOverlay overlay = new BoxOverlay())
                {
                    overlay.CaptureImage = true;
                    overlay.ShowDialog(this);
                    if (!overlay.HasResult || overlay.Captured == null)
                    {
                        SetStatus("Image capture cancelled.");
                        return;
                    }
                    using (Bitmap bmp = overlay.Captured)
                    {
                        Rectangle box = overlay.Box;
                        string type = (editType.Text ?? "").Trim().ToLowerInvariant();
                        if (type != "findimg" && type != "ifimg")
                            editType.SelectedItem = "findimg";
                        editKey.Text = ImageStep.Encode(bmp, 90);
                        editX.Text = box.X.ToString();
                        editY.Text = box.Y.ToString();
                        editX2.Text = box.Right.ToString();
                        editY2.Text = box.Bottom.ToString();
                        SetStatus("Captured a " + bmp.Width + "x" + bmp.Height + " image. Double-click the step to change the match % or the click offset.");
                    }
                }
            }
            finally
            {
                boxPicking = false;
                CursorTrailOverlay.Unsuppress();
            }
        }

        // ==========================================================
        //  Box selection
        // ==========================================================
        private void SetBox()
        {
            if (recording || playing)
            {
                SetStatus("Stop recording or playback first.");
                return;
            }
            if (picking)
                StopPicking();
            boxPicking = true;
            CursorTrailOverlay.Suppress();
            try
            {
                using (BoxOverlay overlay = new BoxOverlay())
                {
                    overlay.ShowDialog(this);
                    if (overlay.HasResult)
                    {
                        Rectangle r = overlay.Box;
                        editX.Text = r.X.ToString();
                        editY.Text = r.Y.ToString();
                        editX2.Text = r.Right.ToString();
                        editY2.Text = r.Bottom.ToString();
                        if (editType.SelectedItem == null)
                            editType.SelectedItem = "click";
                        SetStatus("Box captured: (" + r.X + ", " + r.Y + ") - (" + r.Right + ", " + r.Bottom + "). Playback clicks a random point inside it.");
                    }
                    else
                    {
                        SetStatus("Box selection cancelled.");
                    }
                }
            }
            finally
            {
                boxPicking = false;
                CursorTrailOverlay.Unsuppress();
            }
        }

        // ==========================================================
        //  Step list & editor
        // ==========================================================
        private void RefreshList()
        {
            suppressSel = true;
            stepList.BeginUpdate();
            stepList.Items.Clear();
            foreach (Step s in steps)
                stepList.Items.Add(s);
            stepList.EndUpdate();
            if (sel > steps.Count)
                sel = steps.Count;
            if (sel >= 1)
                stepList.SelectedIndex = sel - 1;
            suppressSel = false;
            if (sel >= 1)
                LoadStepToEditor(sel);
        }

        private void StepListSelectionChanged(object sender, EventArgs e)
        {
            if (suppressSel)
                return;
            if (stepList.SelectedIndex >= 0)
            {
                sel = stepList.SelectedIndex + 1;
                LoadStepToEditor(sel);
            }
        }

        private void LoadStepToEditor(int idx)
        {
            if (idx < 1 || idx > steps.Count)
                return;
            sel = idx;
            Step e = steps[idx - 1];
            editType.SelectedItem = e.Type;
            editDelay.Text = e.Delay;
            editX.Text = e.X.ToString();
            editY.Text = e.Y.ToString();
            editX2.Text = e.X2.ToString();
            editY2.Text = e.Y2.ToString();
            editKey.Text = e.Key;
            if (!string.IsNullOrEmpty(e.Hold))
            {
                adjustClick.Checked = true;
                int i = Array.IndexOf(StepUtil.ClickStyleRanges, e.Hold);
                if (i >= 0)
                    clickStyle.SelectedIndex = i;
            }
            else
            {
                adjustClick.Checked = false;
            }
            if (!playing)
                SetStatus("Editing step #" + idx + " (" + e.Type + ").");
        }

        private void OnStepDoubleClick(MouseEventArgs e)
        {
            int idx = stepList.IndexFromPoint(e.Location);
            if (idx < 0)
                return;
            sel = idx + 1;
            OpenStepDialog();
        }

        private void OnStepMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right)
                return;
            int idx = stepList.IndexFromPoint(e.Location);
            if (idx < 0)
                return;
            sel = idx + 1;
            suppressSel = true;
            stepList.SelectedIndex = idx;
            suppressSel = false;
            LoadStepToEditor(sel);
            ShowStepMenu(e.Location);
        }

        private void ShowStepMenu(Point location)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new DarkMenuRenderer();
            menu.BackColor = Theme.Panel;
            menu.ForeColor = Theme.Text;
            ToolStripMenuItem edit = new ToolStripMenuItem("Edit step...");
            edit.Click += delegate { OpenStepDialog(); };
            ToolStripMenuItem dup = new ToolStripMenuItem("Duplicate step");
            dup.Click += delegate { DuplicateSelected(); };
            ToolStripMenuItem del = new ToolStripMenuItem("Delete step");
            del.Click += delegate { DeleteStep(); };
            menu.Items.Add(edit);
            menu.Items.Add(dup);
            menu.Items.Add(del);
            menu.Show(stepList, location);
        }

        private void OpenStepDialog()
        {
            if (sel < 1 || sel > steps.Count)
                return;
            Step s = steps[sel - 1];
            using (StepDialog dlg = new StepDialog(s, sel))
            {
                stepDialog = dlg;
                DialogResult res = dlg.ShowDialog(this);
                stepDialog = null;
                if (res != DialogResult.OK)
                    return;
                PushUndo("edit step");
                Step e = steps[sel - 1];
                if (StepUtil.IsKnownType(dlg.StepType))
                    e.Type = dlg.StepType;
                e.Repeat = dlg.RepeatVal;
                e.RepeatMax = dlg.RepeatMaxVal;
                e.X = dlg.XVal;
                e.Y = dlg.YVal;
                e.X2 = dlg.X2Val;
                e.Y2 = dlg.Y2Val;
                e.Delay = dlg.DelaySpec;
                if (dlg.StepType == "findimg" || dlg.StepType == "ifimg")
                {
                    Bitmap oldBmp;
                    int oldThreshold;
                    if (ImageStep.TryDecode(e.Key, out oldBmp, out oldThreshold))
                    {
                        using (oldBmp)
                            e.Key = ImageStep.Encode(oldBmp, dlg.MatchVal);
                    }
                    e.Hold = dlg.OffsetSpec;
                }
                RefreshList();
                SetStatus("Step #" + sel + " updated.");
            }
        }

        private bool ParseStep(out Step step)
        {
            step = null;
            string typ = (editType.Text ?? "").Trim().ToLowerInvariant();
            if (!StepUtil.IsKnownType(typ))
            {
                SetStatus("Unknown type. Use: click, move, mdown, mup, wheelup, wheeldown, keydown, keyup, pixel, delay or text.");
                return false;
            }
            string d = editDelay.Text.Trim();
            if (d.Length == 0)
                d = "0";
            if (!StepUtil.IsValidDelay(d))
            {
                SetStatus("Delay must be a number or a range like 300-800 (ms).");
                return false;
            }
            int x = ParseInt(editX.Text);
            int y = ParseInt(editY.Text);
            int x2 = ParseInt(editX2.Text);
            int y2 = ParseInt(editY2.Text);
            if (x2 > 0 || y2 > 0)
            {
                if (x2 < x) { int t = x; x = x2; x2 = t; }
                if (y2 < y) { int t = y; y = y2; y2 = t; }
            }
            string key = editKey.Text.Trim();
            if (typ == "pixel" || typ == "find")
            {
                key = StepUtil.NormalizeColor(key);
                if (!StepUtil.IsHexColor(key))
                {
                    SetStatus("Pixel color must be 6 hex digits, e.g. E53935.");
                    return false;
                }
            }
            if (typ == "click")
            {
                if (key.Length == 0)
                    key = "left";
                key = key.ToLowerInvariant();
                if (key != "left" && key != "right" && key != "middle")
                {
                    SetStatus("Click button must be left, right or middle.");
                    return false;
                }
            }
            Step e = new Step();
            e.Type = typ;
            e.X = x;
            e.Y = y;
            e.Key = key;
            e.Delay = d;
            e.X2 = x2;
            e.Y2 = y2;
            e.Hold = typ == "click" ? ClickHoldFromUi() : "";
            step = e;
            return true;
        }

        private string ClickHoldFromUi()
        {
            if (!adjustClick.Checked)
                return "";
            int i = clickStyle.SelectedIndex;
            if (i < 0 || i >= StepUtil.ClickStyleRanges.Length)
                return "";
            return StepUtil.ClickStyleRanges[i];
        }

        private void AddStep()
        {
            if (BusyEditing())
                return;
            Step step;
            if (!ParseStep(out step))
                return;
            InsertStep(step);
        }

        private void ApplyStep()
        {
            if (BusyEditing())
                return;
            if (sel < 1 || sel > steps.Count)
            {
                SetStatus("Select a step first.");
                return;
            }
            Step step;
            if (!ParseStep(out step))
                return;
            step.Repeat = steps[sel - 1].Repeat;
            step.RepeatMax = steps[sel - 1].RepeatMax;
            PushUndo("edit step");
            steps[sel - 1] = step;
            RefreshList();
            SetStatus("Step #" + sel + " updated.");
        }

        private void AddClick()
        {
            if (BusyEditing())
                return;
            int x = ParseInt(editX.Text);
            int y = ParseInt(editY.Text);
            if (editX.Text.Trim().Length == 0 && editY.Text.Trim().Length == 0)
            {
                Point p = Cursor.Position;
                x = p.X;
                y = p.Y;
                editX.Text = x.ToString();
                editY.Text = y.ToString();
            }
            int x2 = ParseInt(editX2.Text);
            int y2 = ParseInt(editY2.Text);
            string key = editKey.Text.Trim();
            if (key.Length == 0)
                key = "left";
            key = key.ToLowerInvariant();
            if (key != "left" && key != "right" && key != "middle")
            {
                SetStatus("Click button must be left, right or middle.");
                return;
            }
            string d = editDelay.Text.Trim();
            if (d.Length == 0)
                d = "0";
            if (!StepUtil.IsValidDelay(d))
            {
                SetStatus("Delay must be a number or a range like 300-800 (ms).");
                return;
            }
            Step step = new Step();
            step.Type = "click";
            step.X = x;
            step.Y = y;
            step.Key = key;
            step.Delay = d;
            step.X2 = x2;
            step.Y2 = y2;
            step.Hold = ClickHoldFromUi();
            InsertStep(step);
        }

        private void AddWait()
        {
            if (BusyEditing())
                return;
            string color = StepUtil.NormalizeColor(editKey.Text);
            string d = editDelay.Text.Trim();
            Step step = new Step();
            if (StepUtil.IsHexColor(color))
            {
                if (d.Length == 0)
                    d = "5000";
                if (!StepUtil.IsValidDelay(d))
                {
                    SetStatus("Delay must be a number or a range like 300-800 (ms).");
                    return;
                }
                step.Type = "pixel";
                step.X = ParseInt(editX.Text);
                step.Y = ParseInt(editY.Text);
                step.Key = color;
                step.Delay = d;
                step.X2 = ParseInt(editX2.Text);
                step.Y2 = ParseInt(editY2.Text);
            }
            else
            {
                if (d.Length == 0)
                    d = "500";
                if (!StepUtil.IsValidDelay(d))
                {
                    SetStatus("Delay must be a number or a range like 300-800 (ms).");
                    return;
                }
                step.Type = "delay";
                step.Delay = d;
            }
            InsertStep(step);
        }

        private void AddFind()
        {
            if (BusyEditing())
                return;
            int x = ParseInt(editX.Text);
            int y = ParseInt(editY.Text);
            int x2 = ParseInt(editX2.Text);
            int y2 = ParseInt(editY2.Text);
            if (x2 <= x || y2 <= y)
            {
                SetStatus("Set a box first (Set Box) so kBot knows where to look for the color.");
                return;
            }
            string color = StepUtil.NormalizeColor(editKey.Text);
            if (!StepUtil.IsHexColor(color))
            {
                SetStatus("Type the 6-digit hex color in the key field (or use Pick Pixel).");
                return;
            }
            string d = editDelay.Text.Trim();
            if (d.Length == 0)
                d = "3000";
            if (!StepUtil.IsValidDelay(d))
            {
                SetStatus("Delay must be a number or a range like 300-800 (ms).");
                return;
            }
            Step step = new Step();
            step.Type = "find";
            step.X = x;
            step.Y = y;
            step.Key = color;
            step.Delay = d;
            step.X2 = x2;
            step.Y2 = y2;
            step.Hold = ClickHoldFromUi();
            InsertStep(step);
        }

        private void AddKey()
        {
            if (BusyEditing())
                return;
            using (KeyDialog dlg = new KeyDialog())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                    return;
                string key = dlg.SelectedKey;
                if (key.Length == 0)
                {
                    SetStatus("Choose a key first.");
                    return;
                }
                string d = editDelay.Text.Trim();
                if (d.Length == 0)
                    d = "0";
                if (!StepUtil.IsValidDelay(d))
                {
                    SetStatus("Delay must be a number or a range like 300-800 (ms).");
                    return;
                }
                Step step = new Step();
                step.Type = "key";
                step.Key = key;
                step.Delay = d;
                InsertStep(step);
            }
        }

        private void StartRepeat()
        {
            if (BusyEditing())
                return;
            string rep = PromptForm.Show(this, "kBot - repeat", "How many loops? A number (3) or a range for a random count (2-5).", "");
            if (rep == null)
                return;
            rep = rep.Trim();
            if (rep.Length == 0)
                return;
            int lo, hi;
            if (!TryParseRange(rep, out lo, out hi))
            {
                SetStatus("Use a number like 3 or a range like 2-5.");
                return;
            }
            if (lo < 1) lo = 1;
            if (hi < lo) hi = lo;
            Step step = new Step();
            step.Type = "repeat_start";
            step.Repeat = lo;
            step.RepeatMax = hi;
            InsertStep(step);
        }

        private void EndRepeat()
        {
            if (BusyEditing())
                return;
            Step step = new Step();
            step.Type = "repeat_end";
            step.Repeat = 1;
            step.RepeatMax = 1;
            InsertStep(step);
        }

        // ==========================================================
        //  Undo (Ctrl+Z)
        // ==========================================================
        private void PushUndo(string label)
        {
            if (recording)
                return;
            UndoState u = new UndoState();
            u.Steps = new List<Step>();
            foreach (Step s in steps)
                u.Steps.Add(s.Clone());
            u.Sel = sel;
            u.CurrentFile = currentFile;
            u.Label = label;
            undoStack.Add(u);
            if (undoStack.Count > MaxUndo)
                undoStack.RemoveAt(0);
        }

        private void UndoLastAction()
        {
            if (undoStack.Count == 0)
            {
                SetStatus("Nothing to undo.");
                return;
            }
            UndoState u = undoStack[undoStack.Count - 1];
            undoStack.RemoveAt(undoStack.Count - 1);
            steps = u.Steps;
            sel = u.Sel;
            currentFile = u.CurrentFile;
            RefreshList();
            SetStatus("Undo: " + u.Label + ".");
        }

        private void InsertStep(Step step)
        {
            PushUndo("add step");
            if (sel >= 1 && sel <= steps.Count)
            {
                steps.Insert(sel, step);
                sel++;
            }
            else
            {
                steps.Add(step);
                sel = steps.Count;
            }
            RefreshList();
            SetStatus("Step added at #" + sel + ".");
        }

        private void DeleteStep()
        {
            if (recording || playing)
            {
                SetStatus("Stop recording or playback before editing steps.");
                return;
            }
            if (sel < 1 || sel > steps.Count)
            {
                SetStatus("Select a step first.");
                return;
            }
            PushUndo("delete step");
            steps.RemoveAt(sel - 1);
            if (sel > steps.Count)
                sel = steps.Count;
            RefreshList();
            SetStatus("Step deleted.");
        }

        private void MoveStepUp()
        {
            if (recording || playing)
            {
                SetStatus("Stop recording or playback before editing steps.");
                return;
            }
            if (sel < 2 || sel > steps.Count)
            {
                SetStatus("Select a step (not the first one) to move it up.");
                return;
            }
            PushUndo("move step up");
            Step tmp = steps[sel - 2];
            steps[sel - 2] = steps[sel - 1];
            steps[sel - 1] = tmp;
            sel--;
            RefreshList();
            SetStatus("Step moved up.");
        }

        private void MoveStepDown()
        {
            if (recording || playing)
            {
                SetStatus("Stop recording or playback before editing steps.");
                return;
            }
            if (sel < 1 || sel >= steps.Count)
            {
                SetStatus("Select a step (not the last one) to move it down.");
                return;
            }
            PushUndo("move step down");
            Step tmp = steps[sel];
            steps[sel] = steps[sel - 1];
            steps[sel - 1] = tmp;
            sel++;
            RefreshList();
            SetStatus("Step moved down.");
        }

        private void DuplicateSelected()
        {
            if (sel < 1 || sel > steps.Count)
            {
                SetStatus("Select a step first.");
                return;
            }
            PushUndo("duplicate step");
            Step dup = steps[sel - 1].Clone();
            steps.Insert(sel, dup);
            sel++;
            RefreshList();
            SetStatus("Step duplicated.");
        }

        // ==========================================================
        //  Save / load / clear
        // ==========================================================
        private void SaveMacro()
        {
            if (steps.Count < 1)
            {
                SetStatus("Nothing to save. Record a macro first.");
                return;
            }
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string defaultName = "macro-" + stamp + "." + MacroIO.MacroExt;
            if (currentFile.Length > 0)
                defaultName = Path.GetFileName(currentFile);

            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "Save Macro As";
                dlg.Filter = "Macro files (*.kbot)|*.kbot|All files (*.*)|*.*";
                dlg.FileName = defaultName;
                if (dlg.ShowDialog(this) != DialogResult.OK)
                    return;
                string path = dlg.FileName;
                if (!path.EndsWith("." + MacroIO.MacroExt, StringComparison.OrdinalIgnoreCase))
                    path += "." + MacroIO.MacroExt;
                try
                {
                    MacroIO.Save(path, steps);
                }
                catch (Exception ex)
                {
                    SetStatus("Could not save: " + ex.Message);
                    return;
                }
                currentFile = path;
                SetStatus("Saved " + steps.Count + " step(s) to " + path);
                MacroIO.AddRecent(recentFile, path);
                RefreshSidebar();
            }
        }

        private void LoadMacro()
        {
            if (recording)
            {
                SetStatus("Stop recording first (F9).");
                return;
            }
            if (playing)
            {
                SetStatus("Stop playback first (F11).");
                return;
            }
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Open Macro";
                dlg.Filter = "Macro files (*.kbot;*.kmr)|*.kbot;*.kmr|All files (*.*)|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK)
                    return;
                LoadMacroFile(dlg.FileName);
            }
        }

        private void LoadMacroFile(string path)
        {
            try
            {
                PushUndo("load macro");
                int skipped = MacroIO.Load(path, steps);
                currentFile = path;
                sel = 0;
                RefreshList();
                string msg = "Loaded " + steps.Count + " step(s) from " + path;
                if (skipped > 0)
                    msg += " (" + skipped + " bad line(s) skipped)";
                SetStatus(msg);
                MacroIO.AddRecent(recentFile, path);
                RefreshSidebar();
            }
            catch (Exception ex)
            {
                SetStatus("Could not load: " + ex.Message);
            }
        }

        private void ClearEvents()
        {
            if (recording || playing)
            {
                SetStatus("Stop recording or playback first.");
                return;
            }
            if (steps.Count > 0 &&
                !InfoForm.Confirm(this, "Clear kBot Steps", "Do you really want to clear all " + steps.Count + " step(s)?\r\n\r\nYou can undo this with Ctrl+Z."))
                return;
            PushUndo("clear");
            steps.Clear();
            sel = 0;
            currentFile = "";
            RefreshList();
            SetStatus("Cleared.");
        }

        private void ShowHelp()
        {
            using (HelpForm f = new HelpForm())
                f.ShowDialog(this);
        }

        // ==========================================================
        //  Sidebar
        // ==========================================================
        private void RefreshSidebar()
        {
            sideEntries = MacroIO.ScanSidebar(appDir, recentFile, Application.ExecutablePath);
            sideList.BeginUpdate();
            sideList.Items.Clear();
            foreach (SideEntry en in sideEntries)
                sideList.Items.Add(en.Label);
            sideList.EndUpdate();
        }

        private void SideClearRecent()
        {
            try
            {
                if (File.Exists(recentFile))
                    File.Delete(recentFile);
            }
            catch
            {
                // ignore
            }
            sideEntries.Clear();
            sideList.Items.Clear();
            SetStatus("Sidebar cleared. Press Refresh to rescan.");
        }

        private void OnSideDoubleClick()
        {
            int idx = sideList.SelectedIndex;
            if (idx < 0 || idx >= sideEntries.Count)
                return;
            SideEntry en = sideEntries[idx];
            if (en.Kind == "script")
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(en.Path);
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    SetStatus("Launched: " + en.Path);
                }
                catch (Exception ex)
                {
                    SetStatus("Could not launch script: " + ex.Message);
                }
            }
            else
            {
                LoadMacroFile(en.Path);
            }
        }

        // ==========================================================
        //  Dark context menu
        // ==========================================================
        private class UndoState
        {
            public List<Step> Steps;
            public int Sel;
            public string CurrentFile;
            public string Label;
        }

        private class DarkMenuRenderer : ToolStripProfessionalRenderer
        {
            public DarkMenuRenderer() : base(new DarkColorTable()) { }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = Theme.Text;
                base.OnRenderItemText(e);
            }
        }

        private class DarkColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.Panel; } }
            public override Color ImageMarginGradientBegin { get { return Theme.Panel; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Panel; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Panel; } }
            public override Color MenuItemSelected { get { return Theme.RedDark; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.RedDark; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.RedDark; } }
            public override Color MenuItemBorder { get { return Theme.RedDark; } }
            public override Color MenuBorder { get { return Theme.Border; } }
        }
    }
}
