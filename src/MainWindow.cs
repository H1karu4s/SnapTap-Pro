using System;
using System.Diagnostics;
using System.Reflection;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace SnapTapCS2
{
    public sealed class MainWindow : Window
    {
        private readonly InputEngine _engine;
        private readonly uint _showMessageId;
        private readonly uint _quitNonAdminMsgId;
        private AppConfig _config;
        private bool _isUpdatingUi;
        private bool _forceExit;
        private bool _trayHintShown;

        private Forms.NotifyIcon _trayIcon;
        private Forms.ToolStripMenuItem _trayToggleItem;
        private DispatcherTimer _uiTimer;

        private Border _statusPill;
        private TextBlock _statusPillText;
        private CheckBox _chkMaster;
        private Button _btnTheme;

        private CheckBox _chkSnapAD;
        private CheckBox _chkSnapWS;
        private CheckBox _chkAutoAD;
        private CheckBox _chkAutoWS;
        private CheckBox _chkCrouchDisable;
        private CheckBox _chkOnlyCs2;
        private CheckBox _chkSound;
        private CheckBox _chkTrayClose;

        private Slider _sldStopHold;
        private TextBlock _lblStopHoldVal;
        private Slider _sldMinMove;
        private TextBlock _lblMinMoveVal;

        private Button _btnBindLeft;
        private Button _btnBindRight;
        private Button _btnBindFwd;
        private Button _btnBindBack;
        private Button _btnBindToggleAll;
        private Button _btnBindToggleAuto;

        private KeyCapView _capW;
        private KeyCapView _capA;
        private KeyCapView _capS;
        private KeyCapView _capD;
        private TextBlock _lblLastEvent;
        private TextBlock _lblHookStatus;
        private TextBlock _lblCs2Status;
        private TextBlock _lblAdminStatus;
        private Button _btnElevate;

        private sealed class KeyCapView
        {
            public Border Box;
            public TextBlock Title;
            public TextBlock Sub;
        }

        public MainWindow(uint showMessageId, uint quitNonAdminMsgId)
        {
            _showMessageId = showMessageId;
            _quitNonAdminMsgId = quitNonAdminMsgId;
            _config = AppConfig.Load();
            Theme.Apply(_config.LightTheme);

            _engine = new InputEngine(_config);
            _engine.KeyCaptured += OnEngineKeyCaptured;
            _engine.ConfigToggledFromHotkey += OnEngineConfigToggled;

            InitializeWindow();
            BuildLayout();
            SetupTrayIcon();
            SyncControlsFromConfig();

            _uiTimer = new DispatcherTimer();
            _uiTimer.Interval = TimeSpan.FromMilliseconds(25);
            _uiTimer.Tick += OnUiTimerTick;
            _uiTimer.Start();

            SourceInitialized += OnWindowSourceInitialized;
            StateChanged += OnWindowStateChanged;
            IsVisibleChanged += OnWindowVisibilityChanged;
            Closing += OnWindowClosing;
        }

        private void OnWindowSourceInitialized(object sender, EventArgs e)
        {
            System.Windows.Interop.HwndSource src = PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource;
            if (src != null)
            {
                src.AddHook(WndProc);
                if (_showMessageId != 0)
                    NativeMethods.ChangeWindowMessageFilterEx(src.Handle, _showMessageId, NativeMethods.MSGFLT_ALLOW, IntPtr.Zero);
                if (_quitNonAdminMsgId != 0)
                    NativeMethods.ChangeWindowMessageFilterEx(src.Handle, _quitNonAdminMsgId, NativeMethods.MSGFLT_ALLOW, IntPtr.Zero);
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (_showMessageId != 0 && (uint)msg == _showMessageId)
            {
                RestoreFromTray();
                handled = true;
            }
            else if (_quitNonAdminMsgId != 0 && (uint)msg == _quitNonAdminMsgId && !IsAdministrator())
            {
                _forceExit = true;
                Close();
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void InitializeWindow()
        {
            Title = "SnapTap Pro by h1karu4";
            Width = 840;
            SizeToContent = SizeToContent.Height;
            MaxHeight = Math.Max(520, SystemParameters.WorkArea.Height - 16);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            SetResourceReference(Window.BackgroundProperty, "BgWindow");
            ResizeMode = ResizeMode.CanMinimize;
            try
            {
                Icon = UiFactory.CreateWindowIconSource();
            }
            catch
            {
            }
        }

        private void BuildLayout()
        {
            Border outer = new Border();
            outer.SetResourceReference(Border.BackgroundProperty, "BgWindow");
            outer.SetResourceReference(Border.BorderBrushProperty, "BorderControl");
            outer.BorderThickness = new Thickness(1);

            StackPanel shell = new StackPanel();
            shell.Children.Add(BuildTitleBar());

            Grid body = new Grid();
            body.Margin = new Thickness(14, 10, 14, 12);

            ColumnDefinition colLeft = new ColumnDefinition();
            colLeft.Width = new GridLength(1.32, GridUnitType.Star);
            ColumnDefinition colGap = new ColumnDefinition();
            colGap.Width = new GridLength(12);
            ColumnDefinition colRight = new ColumnDefinition();
            colRight.Width = new GridLength(1.0, GridUnitType.Star);

            body.ColumnDefinitions.Add(colLeft);
            body.ColumnDefinitions.Add(colGap);
            body.ColumnDefinitions.Add(colRight);

            StackPanel leftPanel = BuildLeftColumn();
            Grid.SetColumn(leftPanel, 0);
            body.Children.Add(leftPanel);

            StackPanel rightPanel = BuildRightColumn();
            Grid.SetColumn(rightPanel, 2);
            body.Children.Add(rightPanel);

            shell.Children.Add(body);
            outer.Child = shell;
            Content = outer;
        }

        private UIElement BuildTitleBar()
        {
            Border bar = new Border();
            bar.SetResourceReference(Border.BackgroundProperty, "BgTitleBar");
            bar.SetResourceReference(Border.BorderBrushProperty, "BorderCard");
            bar.BorderThickness = new Thickness(0, 0, 0, 1);
            bar.Padding = new Thickness(16, 10, 14, 10);
            bar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                    DragMove();
            };

            DockPanel dock = new DockPanel();

            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;
            left.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(left, Dock.Left);

            if (Icon != null)
            {
                Image logoImg = new Image();
                logoImg.Source = Icon;
                logoImg.Width = 22;
                logoImg.Height = 22;
                logoImg.Margin = new Thickness(0, 0, 10, 0);
                left.Children.Add(logoImg);
            }

            TextBlock titleTb = new TextBlock();
            titleTb.Text = "SNAPTAP PRO";
            titleTb.FontFamily = Theme.MainFont;
            titleTb.FontSize = 14.5;
            titleTb.FontWeight = FontWeights.Bold;
            titleTb.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            titleTb.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(titleTb);

            Border authorBadge = new Border();
            authorBadge.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            authorBadge.SetResourceReference(Border.BorderBrushProperty, "BorderControl");
            authorBadge.BorderThickness = new Thickness(1);
            authorBadge.CornerRadius = new CornerRadius(5);
            authorBadge.Padding = new Thickness(7, 2, 7, 2);
            authorBadge.Margin = new Thickness(10, 0, 0, 0);
            authorBadge.VerticalAlignment = VerticalAlignment.Center;

            TextBlock authorTb = new TextBlock();
            authorTb.Text = "by h1karu4";
            authorTb.FontFamily = Theme.MonoFont;
            authorTb.FontSize = 11;
            authorTb.FontWeight = FontWeights.SemiBold;
            authorTb.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            authorBadge.Child = authorTb;
            left.Children.Add(authorBadge);

            dock.Children.Add(left);

            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.HorizontalAlignment = HorizontalAlignment.Right;
            right.VerticalAlignment = VerticalAlignment.Center;

            _statusPill = new Border();
            _statusPill.CornerRadius = new CornerRadius(6);
            _statusPill.BorderThickness = new Thickness(1);
            _statusPill.Padding = new Thickness(9, 3, 9, 3);
            _statusPill.Margin = new Thickness(0, 0, 10, 0);
            _statusPill.VerticalAlignment = VerticalAlignment.Center;

            _statusPillText = new TextBlock();
            _statusPillText.FontFamily = Theme.MonoFont;
            _statusPillText.FontSize = 11;
            _statusPillText.FontWeight = FontWeights.Bold;
            _statusPill.Child = _statusPillText;
            right.Children.Add(_statusPill);

            _chkMaster = UiFactory.CreateToggleSwitch(_config.Enabled);
            _chkMaster.Margin = new Thickness(0, 0, 12, 0);
            _chkMaster.Click += delegate { OnControlChanged(); };
            right.Children.Add(_chkMaster);

            _btnTheme = UiFactory.CreatePillButton("◐", "BgControl", "TextPrimary", "BorderControl", 12, new Thickness(8, 3, 8, 3));
            _btnTheme.ToolTip = "Переключить тёмную / светлую тему";
            _btnTheme.Margin = new Thickness(0, 0, 6, 0);
            _btnTheme.Click += delegate { ToggleTheme(); };
            right.Children.Add(_btnTheme);

            Button btnMin = UiFactory.CreatePillButton("—", "BgControl", "TextSecondary", "BorderControl", 11, new Thickness(9, 3, 9, 3));
            btnMin.Margin = new Thickness(0, 0, 6, 0);
            btnMin.Click += delegate { WindowState = WindowState.Minimized; };
            right.Children.Add(btnMin);

            Button btnClose = UiFactory.CreatePillButton("✕", "BgControl", "TextSecondary", "BorderControl", 11, new Thickness(9, 3, 9, 3));
            btnClose.Click += delegate { Close(); };
            right.Children.Add(btnClose);

            dock.Children.Add(right);
            bar.Child = dock;
            return bar;
        }

        private StackPanel BuildLeftColumn()
        {
            StackPanel col = new StackPanel();

            StackPanel socdBody;
            Border socdCard = UiFactory.CreateCard("Snap Tap (SOCD)", "Приоритет последнего нажатия", out socdBody);

            socdBody.Children.Add(UiFactory.CreateToggleRow(
                "Ось A / D (Влево / Вправо)",
                "Мгновенно отжимает противоположную клавишу при смене стрейфа",
                _config.SnapTapAD,
                out _chkSnapAD));
            _chkSnapAD.Click += delegate { OnControlChanged(); };

            Grid adKeysGrid = CreateTwoBindRow(
                "Лево:", BindSlot.Left, out _btnBindLeft,
                "Право:", BindSlot.Right, out _btnBindRight);
            adKeysGrid.Margin = new Thickness(0, 0, 0, 8);
            socdBody.Children.Add(adKeysGrid);

            socdBody.Children.Add(UiFactory.CreateToggleRow(
                "Ось W / S (Вперёд / Назад)",
                "Убирает залипание при переходе вперёд/назад",
                _config.SnapTapWS,
                out _chkSnapWS));
            _chkSnapWS.Click += delegate { OnControlChanged(); };

            Grid wsKeysGrid = CreateTwoBindRow(
                "Вперёд:", BindSlot.Forward, out _btnBindFwd,
                "Назад:", BindSlot.Backward, out _btnBindBack);
            socdBody.Children.Add(wsKeysGrid);

            col.Children.Add(socdCard);

            StackPanel stopBody;
            Border stopCard = UiFactory.CreateCard("Auto-Stop (Контрстрейф)", "Мгновенная остановка при отпускании", out stopBody);

            stopBody.Children.Add(UiFactory.CreateToggleRow(
                "Auto-Stop A / D",
                "После отпускания клавиши даёт короткий контр-импульс",
                _config.AutoStopAD,
                out _chkAutoAD));
            _chkAutoAD.Click += delegate { OnControlChanged(); };

            stopBody.Children.Add(UiFactory.CreateToggleRow(
                "Auto-Stop W / S",
                "То же самое для движения вперёд и назад",
                _config.AutoStopWS,
                out _chkAutoWS));
            _chkAutoWS.Click += delegate { OnControlChanged(); };

            stopBody.Children.Add(UiFactory.CreateToggleRow(
                "Не срабатывать при приседе (Ctrl)",
                "Отключает авто-импульс, если удерживается Ctrl",
                _config.DisableAutoStopOnCrouch,
                out _chkCrouchDisable));
            _chkCrouchDisable.Click += delegate { OnControlChanged(); };

            stopBody.Children.Add(CreateSliderRow(
                "Длительность стоп-тапа", 20, 150, 1, _config.StopHoldMs, " мс",
                out _sldStopHold, out _lblStopHoldVal));

            stopBody.Children.Add(CreateSliderRow(
                "Мин. удержание для срабатывания", 0, 200, 5, _config.MinMoveMs, " мс",
                out _sldMinMove, out _lblMinMoveVal));

            col.Children.Add(stopCard);

            StackPanel miscBody;
            Border miscCard = UiFactory.CreateCard("Хоткеи и поведение", "Глобальное управление", out miscBody);
            miscCard.Margin = new Thickness(0);

            Grid hkGrid = CreateTwoBindRow(
                "Вкл/Выкл всё:", BindSlot.ToggleAll, out _btnBindToggleAll,
                "Auto-Stop:", BindSlot.ToggleAutoStop, out _btnBindToggleAuto);
            hkGrid.Margin = new Thickness(0, 0, 0, 8);
            miscBody.Children.Add(hkGrid);

            miscBody.Children.Add(UiFactory.CreateToggleRow(
                "Работать только в CS2 (cs2.exe)",
                "Выключи на время теста в Блокноте или браузере",
                _config.OnlyCS2,
                out _chkOnlyCs2));
            _chkOnlyCs2.Click += delegate { OnControlChanged(); };

            miscBody.Children.Add(UiFactory.CreateToggleRow(
                "Звуковой сигнал при переключении",
                "Короткий тон при нажатии хоткея",
                _config.SoundFeedback,
                out _chkSound));
            _chkSound.Click += delegate { OnControlChanged(); };

            Grid lastRow = UiFactory.CreateToggleRow(
                "Сворачивать в трей при закрытии",
                "Кнопка ✕ скрывает программу в системный трей",
                _config.MinimizeToTrayOnClose,
                out _chkTrayClose);
            lastRow.Margin = new Thickness(0);
            _chkTrayClose.Click += delegate { OnControlChanged(); };
            miscBody.Children.Add(lastRow);

            col.Children.Add(miscCard);
            return col;
        }

        private StackPanel BuildRightColumn()
        {
            StackPanel col = new StackPanel();

            StackPanel monBody;
            Border monCard = UiFactory.CreateCard("Live Monitor", "Мониторинг в реальном времени", out monBody);

            Grid wasdGrid = new Grid();
            wasdGrid.HorizontalAlignment = HorizontalAlignment.Center;
            wasdGrid.Margin = new Thickness(0, 2, 0, 8);
            for (int r = 0; r < 2; r++)
                wasdGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int c = 0; c < 3; c++)
                wasdGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _capW = CreateKeyCap(_config.KeyForward.Label);
            Grid.SetRow(_capW.Box, 0);
            Grid.SetColumn(_capW.Box, 1);
            wasdGrid.Children.Add(_capW.Box);

            _capA = CreateKeyCap(_config.KeyLeft.Label);
            Grid.SetRow(_capA.Box, 1);
            Grid.SetColumn(_capA.Box, 0);
            wasdGrid.Children.Add(_capA.Box);

            _capS = CreateKeyCap(_config.KeyBackward.Label);
            Grid.SetRow(_capS.Box, 1);
            Grid.SetColumn(_capS.Box, 1);
            wasdGrid.Children.Add(_capS.Box);

            _capD = CreateKeyCap(_config.KeyRight.Label);
            Grid.SetRow(_capD.Box, 1);
            Grid.SetColumn(_capD.Box, 2);
            wasdGrid.Children.Add(_capD.Box);

            monBody.Children.Add(wasdGrid);

            StackPanel legend = new StackPanel();
            legend.Orientation = Orientation.Horizontal;
            legend.HorizontalAlignment = HorizontalAlignment.Center;
            legend.Margin = new Thickness(0, 0, 0, 8);
            legend.Children.Add(CreateLegendDot("Физ. нажата", "TextMuted", false));
            legend.Children.Add(CreateLegendDot("В игру", "Accent", false));
            legend.Children.Add(CreateLegendDot("Auto-Stop", "Accent", true));
            monBody.Children.Add(legend);

            Border eventBox = new Border();
            eventBox.SetResourceReference(Border.BackgroundProperty, "BgControl");
            eventBox.SetResourceReference(Border.BorderBrushProperty, "BorderControl");
            eventBox.BorderThickness = new Thickness(1);
            eventBox.CornerRadius = new CornerRadius(7);
            eventBox.Padding = new Thickness(10, 6, 10, 6);

            _lblLastEvent = new TextBlock();
            _lblLastEvent.Text = "Ожидание ввода...";
            _lblLastEvent.FontFamily = Theme.MonoFont;
            _lblLastEvent.FontSize = 11;
            _lblLastEvent.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            _lblLastEvent.TextTrimming = TextTrimming.CharacterEllipsis;
            eventBox.Child = _lblLastEvent;
            monBody.Children.Add(eventBox);

            col.Children.Add(monCard);

            StackPanel preBody;
            Border preCard = UiFactory.CreateCard("Быстрые пресеты", "Готовые профили", out preBody);

            Button btnBalance = UiFactory.CreatePillButton(
                "CS2 Баланс  •  70 мс стоп",
                "BgControl", "TextPrimary", "BorderControl",
                12, new Thickness(10, 6, 10, 6));
            btnBalance.Margin = new Thickness(0, 0, 0, 6);
            btnBalance.Click += delegate
            {
                _config.SnapTapAD = true;
                _config.SnapTapWS = false;
                _config.AutoStopAD = true;
                _config.AutoStopWS = false;
                _config.StopHoldMs = 70;
                _config.MinMoveMs = 60;
                ApplyConfigAndRefresh();
            };
            preBody.Children.Add(btnBalance);

            Button btnFast = UiFactory.CreatePillButton(
                "Быстрый пик  •  55 мс стоп",
                "BgControl", "TextPrimary", "BorderControl",
                12, new Thickness(10, 6, 10, 6));
            btnFast.Margin = new Thickness(0, 0, 0, 6);
            btnFast.Click += delegate
            {
                _config.SnapTapAD = true;
                _config.SnapTapWS = false;
                _config.AutoStopAD = true;
                _config.AutoStopWS = false;
                _config.StopHoldMs = 55;
                _config.MinMoveMs = 45;
                ApplyConfigAndRefresh();
            };
            preBody.Children.Add(btnFast);

            Button btnPure = UiFactory.CreatePillButton(
                "Только Snap Tap (без Auto-Stop)",
                "BgControl", "TextSecondary", "BorderControl",
                12, new Thickness(10, 6, 10, 6));
            btnPure.Click += delegate
            {
                _config.SnapTapAD = true;
                _config.SnapTapWS = false;
                _config.AutoStopAD = false;
                _config.AutoStopWS = false;
                ApplyConfigAndRefresh();
            };
            preBody.Children.Add(btnPure);

            col.Children.Add(preCard);

            StackPanel sysBody;
            Border sysCard = UiFactory.CreateCard("Система и автор", "v1.0", out sysBody);

            sysBody.Children.Add(CreateStatusRow("Перехват (Hook):", out _lblHookStatus));
            sysBody.Children.Add(CreateStatusRow("Окно CS2:", out _lblCs2Status));
            sysBody.Children.Add(CreateStatusRow("Права процесса:", out _lblAdminStatus));

            Grid actionRow = new Grid();
            actionRow.Margin = new Thickness(0, 8, 0, 8);
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _btnElevate = UiFactory.CreatePillButton(
                "От Админа",
                "Accent", "AccentContrast", "Accent",
                11.5, new Thickness(8, 6, 8, 6));
            _btnElevate.Click += delegate { RelaunchAsAdmin(); };
            Grid.SetColumn(_btnElevate, 0);
            actionRow.Children.Add(_btnElevate);

            Button btnReset = UiFactory.CreatePillButton(
                "Сброс (WASD)",
                "BgControl", "TextSecondary", "BorderControl",
                11.5, new Thickness(8, 6, 8, 6));
            btnReset.Click += delegate
            {
                bool keepTheme = _config.LightTheme;
                _config = AppConfig.CreateDefault();
                _config.LightTheme = keepTheme;
                ApplyConfigAndRefresh();
            };
            Grid.SetColumn(btnReset, 2);
            actionRow.Children.Add(btnReset);
            sysBody.Children.Add(actionRow);

            Border creditBar = new Border();
            creditBar.SetResourceReference(Border.BackgroundProperty, "BgSubtle");
            creditBar.SetResourceReference(Border.BorderBrushProperty, "BorderCard");
            creditBar.BorderThickness = new Thickness(1);
            creditBar.CornerRadius = new CornerRadius(7);
            creditBar.Padding = new Thickness(10, 6, 10, 6);

            TextBlock creditTb = new TextBlock();
            creditTb.Text = "Created by h1karu4  •  Open Source Win32 Engine";
            creditTb.FontFamily = Theme.MainFont;
            creditTb.FontSize = 11;
            creditTb.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            creditTb.HorizontalAlignment = HorizontalAlignment.Center;
            creditBar.Child = creditTb;
            sysBody.Children.Add(creditBar);

            col.Children.Add(sysCard);

            StackPanel tipBody;
            Border tipCard = UiFactory.CreateCard(null, null, out tipBody);
            tipCard.Margin = new Thickness(0);
            tipCard.Padding = new Thickness(14, 10, 14, 10);

            TextBlock tipTitle = new TextBlock();
            tipTitle.Text = "Как проверить работу";
            tipTitle.FontFamily = Theme.MainFont;
            tipTitle.FontSize = 12;
            tipTitle.FontWeight = FontWeights.SemiBold;
            tipTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            tipTitle.Margin = new Thickness(0, 0, 0, 3);
            tipBody.Children.Add(tipTitle);

            TextBlock tipText = new TextBlock();
            tipText.Text = "Сними галочку «Только в CS2» и понажимай A/D — в Live Monitor будет видно Snap Tap и импульс Auto-Stop. Для игры от Админа жми «От Админа».";
            tipText.FontFamily = Theme.MainFont;
            tipText.FontSize = 11;
            tipText.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            tipText.TextWrapping = TextWrapping.Wrap;
            tipBody.Children.Add(tipText);

            col.Children.Add(tipCard);
            return col;
        }

        private Grid CreateTwoBindRow(
            string label1, BindSlot slot1, out Button btn1,
            string label2, BindSlot slot2, out Button btn2)
        {
            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Grid left = CreateSingleBindCell(label1, slot1, out btn1);
            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            Grid right = CreateSingleBindCell(label2, slot2, out btn2);
            Grid.SetColumn(right, 2);
            grid.Children.Add(right);

            return grid;
        }

        private Grid CreateSingleBindCell(string caption, BindSlot slot, out Button btn)
        {
            Grid cell = new Grid();
            cell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cell.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock tb = new TextBlock();
            tb.Text = caption;
            tb.FontFamily = Theme.MainFont;
            tb.FontSize = 12;
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            tb.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(tb, 0);
            cell.Children.Add(tb);

            Button bindBtn = UiFactory.CreatePillButton(
                "?", "BgControl", "TextPrimary", "BorderControl",
                11.5, new Thickness(12, 4, 12, 4));
            bindBtn.MinWidth = 62;
            bindBtn.Click += delegate
            {
                StartCaptureForButton(slot, bindBtn);
            };
            Grid.SetColumn(bindBtn, 1);
            cell.Children.Add(bindBtn);

            btn = bindBtn;
            return cell;
        }

        private Grid CreateSliderRow(
            string title,
            double min,
            double max,
            double step,
            double initial,
            string unit,
            out Slider slider,
            out TextBlock valueText)
        {
            Grid wrap = new Grid();
            wrap.Margin = new Thickness(0, 2, 0, 6);
            wrap.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            wrap.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            DockPanel top = new DockPanel();
            top.Margin = new Thickness(0, 0, 0, 3);

            TextBlock lbl = new TextBlock();
            lbl.Text = title;
            lbl.FontFamily = Theme.MainFont;
            lbl.FontSize = 12.5;
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            DockPanel.SetDock(lbl, Dock.Left);
            top.Children.Add(lbl);

            TextBlock valTb = new TextBlock();
            valTb.Text = ((int)initial).ToString() + unit;
            valTb.FontFamily = Theme.MonoFont;
            valTb.FontSize = 12;
            valTb.FontWeight = FontWeights.Bold;
            valTb.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            valTb.HorizontalAlignment = HorizontalAlignment.Right;
            top.Children.Add(valTb);

            Grid.SetRow(top, 0);
            wrap.Children.Add(top);

            Slider sld = UiFactory.CreateStyledSlider(min, max, initial, step);
            sld.ValueChanged += delegate
            {
                valTb.Text = ((int)sld.Value).ToString() + unit;
                if (!_isUpdatingUi)
                    OnControlChanged();
            };
            Grid.SetRow(sld, 1);
            wrap.Children.Add(sld);

            slider = sld;
            valueText = valTb;
            return wrap;
        }

        private static KeyCapView CreateKeyCap(string label)
        {
            Border box = new Border();
            box.Width = 54;
            box.Height = 46;
            box.Margin = new Thickness(3);
            box.CornerRadius = new CornerRadius(8);
            box.Background = Theme.KeyIdleBg;
            box.BorderBrush = Theme.KeyIdleBorder;
            box.BorderThickness = new Thickness(1.5);

            StackPanel sp = new StackPanel();
            sp.VerticalAlignment = VerticalAlignment.Center;
            sp.HorizontalAlignment = HorizontalAlignment.Center;

            TextBlock title = new TextBlock();
            title.Text = label;
            title.FontFamily = Theme.MainFont;
            title.FontSize = 13.5;
            title.FontWeight = FontWeights.Bold;
            title.Foreground = Theme.TextPrimary;
            title.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(title);

            TextBlock sub = new TextBlock();
            sub.Text = "IDLE";
            sub.FontFamily = Theme.MonoFont;
            sub.FontSize = 8.5;
            sub.Foreground = Theme.TextMuted;
            sub.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(sub);

            box.Child = sp;

            KeyCapView view = new KeyCapView();
            view.Box = box;
            view.Title = title;
            view.Sub = sub;
            return view;
        }

        private static StackPanel CreateLegendDot(string text, string colorKey, bool hollowRing)
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.Margin = new Thickness(6, 0, 6, 0);

            Ellipse dot = new Ellipse();
            dot.Width = 8;
            dot.Height = 8;
            if (hollowRing)
            {
                dot.Fill = Brushes.Transparent;
                dot.SetResourceReference(Shape.StrokeProperty, colorKey);
                dot.StrokeThickness = 2;
            }
            else
            {
                dot.SetResourceReference(Shape.FillProperty, colorKey);
            }
            dot.VerticalAlignment = VerticalAlignment.Center;
            dot.Margin = new Thickness(0, 0, 5, 0);
            sp.Children.Add(dot);

            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontFamily = Theme.MainFont;
            tb.FontSize = 10.5;
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            sp.Children.Add(tb);

            return sp;
        }

        private static DockPanel CreateStatusRow(string label, out TextBlock valueBlock)
        {
            DockPanel row = new DockPanel();
            row.Margin = new Thickness(0, 0, 0, 4);

            TextBlock lbl = new TextBlock();
            lbl.Text = label;
            lbl.FontFamily = Theme.MainFont;
            lbl.FontSize = 11.5;
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            DockPanel.SetDock(lbl, Dock.Left);
            row.Children.Add(lbl);

            valueBlock = new TextBlock();
            valueBlock.FontFamily = Theme.MainFont;
            valueBlock.FontSize = 11.5;
            valueBlock.FontWeight = FontWeights.SemiBold;
            valueBlock.HorizontalAlignment = HorizontalAlignment.Right;
            row.Children.Add(valueBlock);

            return row;
        }

        private void ToggleTheme()
        {
            _config.LightTheme = !_config.LightTheme;
            Theme.Apply(_config.LightTheme);
            _config.Save();
            UpdateStatusHeader();
            SyncBindButtonLabels();
        }

        private void StartCaptureForButton(BindSlot slot, Button targetBtn)
        {
            SyncBindButtonLabels();
            targetBtn.Content = "Жду клавишу...";
            targetBtn.SetResourceReference(Control.ForegroundProperty, "TextPrimary");
            targetBtn.SetResourceReference(Control.BorderBrushProperty, "Accent");
            _engine.BeginKeyCapture(slot);
        }

        private void OnEngineKeyCaptured(BindSlot slot, KeyBind captured)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (captured != null)
                {
                    switch (slot)
                    {
                        case BindSlot.Left: _config.KeyLeft = captured; break;
                        case BindSlot.Right: _config.KeyRight = captured; break;
                        case BindSlot.Forward: _config.KeyForward = captured; break;
                        case BindSlot.Backward: _config.KeyBackward = captured; break;
                        case BindSlot.ToggleAll: _config.HotkeyToggleAll = captured; break;
                        case BindSlot.ToggleAutoStop: _config.HotkeyToggleAutoStop = captured; break;
                    }
                    _config.Save();
                    _engine.UpdateConfig(_config);
                }
                SyncBindButtonLabels();
            }));
        }

        private void OnEngineConfigToggled()
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                AppConfig latest = _engine.GetConfigCopy();
                _config.Enabled = latest.Enabled;
                _config.AutoStopAD = latest.AutoStopAD;
                _config.Save();
                SyncControlsFromConfig();
            }));
        }

        private void OnControlChanged()
        {
            if (_isUpdatingUi)
                return;

            _config.Enabled = _chkMaster.IsChecked == true;
            _config.SnapTapAD = _chkSnapAD.IsChecked == true;
            _config.SnapTapWS = _chkSnapWS.IsChecked == true;
            _config.AutoStopAD = _chkAutoAD.IsChecked == true;
            _config.AutoStopWS = _chkAutoWS.IsChecked == true;
            _config.DisableAutoStopOnCrouch = _chkCrouchDisable.IsChecked == true;
            _config.StopHoldMs = (int)_sldStopHold.Value;
            _config.MinMoveMs = (int)_sldMinMove.Value;
            _config.OnlyCS2 = _chkOnlyCs2.IsChecked == true;
            _config.SoundFeedback = _chkSound.IsChecked == true;
            _config.MinimizeToTrayOnClose = _chkTrayClose.IsChecked == true;

            _config.Save();
            _engine.UpdateConfig(_config);
            UpdateStatusHeader();
        }

        private void ApplyConfigAndRefresh()
        {
            _config.Normalize();
            Theme.Apply(_config.LightTheme);
            _config.Save();
            _engine.UpdateConfig(_config);
            SyncControlsFromConfig();
        }

        private void SyncControlsFromConfig()
        {
            _isUpdatingUi = true;
            try
            {
                _chkMaster.IsChecked = _config.Enabled;
                _chkSnapAD.IsChecked = _config.SnapTapAD;
                _chkSnapWS.IsChecked = _config.SnapTapWS;
                _chkAutoAD.IsChecked = _config.AutoStopAD;
                _chkAutoWS.IsChecked = _config.AutoStopWS;
                _chkCrouchDisable.IsChecked = _config.DisableAutoStopOnCrouch;
                _sldStopHold.Value = _config.StopHoldMs;
                _lblStopHoldVal.Text = _config.StopHoldMs.ToString() + " мс";
                _sldMinMove.Value = _config.MinMoveMs;
                _lblMinMoveVal.Text = _config.MinMoveMs.ToString() + " мс";
                _chkOnlyCs2.IsChecked = _config.OnlyCS2;
                _chkSound.IsChecked = _config.SoundFeedback;
                _chkTrayClose.IsChecked = _config.MinimizeToTrayOnClose;

                SyncBindButtonLabels();
                UpdateStatusHeader();
            }
            finally
            {
                _isUpdatingUi = false;
            }
        }

        private void SyncBindButtonLabels()
        {
            SetBindButton(_btnBindLeft, _config.KeyLeft.Label);
            SetBindButton(_btnBindRight, _config.KeyRight.Label);
            SetBindButton(_btnBindFwd, _config.KeyForward.Label);
            SetBindButton(_btnBindBack, _config.KeyBackward.Label);
            SetBindButton(_btnBindToggleAll, _config.HotkeyToggleAll.Label);
            SetBindButton(_btnBindToggleAuto, _config.HotkeyToggleAutoStop.Label);

            _capW.Title.Text = _config.KeyForward.Label;
            _capA.Title.Text = _config.KeyLeft.Label;
            _capS.Title.Text = _config.KeyBackward.Label;
            _capD.Title.Text = _config.KeyRight.Label;
        }

        private static void SetBindButton(Button btn, string label)
        {
            btn.Content = label;
            btn.SetResourceReference(Control.ForegroundProperty, "TextPrimary");
            btn.SetResourceReference(Control.BorderBrushProperty, "BorderControl");
        }

        private void UpdateStatusHeader()
        {
            if (_config.Enabled)
            {
                _statusPill.Background = Theme.Accent;
                _statusPill.BorderBrush = Theme.Accent;
                _statusPillText.Text = "● ACTIVE";
                _statusPillText.Foreground = Theme.AccentContrast;
            }
            else
            {
                _statusPill.Background = Theme.BgControl;
                _statusPill.BorderBrush = Theme.BorderControl;
                _statusPillText.Text = "○ PAUSED";
                _statusPillText.Foreground = Theme.TextMuted;
            }

            if (_trayToggleItem != null)
                _trayToggleItem.Text = _config.Enabled ? "Поставить на паузу" : "Включить";
        }

        private void OnUiTimerTick(object sender, EventArgs e)
        {
            if (!IsVisible || WindowState == WindowState.Minimized)
            {
                _engine.CheckFocusGuard();
                return;
            }

            MonitorSnapshot snap = _engine.GetSnapshot();
            _engine.CheckFocusGuard();

            UpdateKeyCap(_capW, snap.FwdPhys, snap.FwdVirt, snap.FwdAutoStop);
            UpdateKeyCap(_capA, snap.LeftPhys, snap.LeftVirt, snap.LeftAutoStop);
            UpdateKeyCap(_capS, snap.BackPhys, snap.BackVirt, snap.BackAutoStop);
            UpdateKeyCap(_capD, snap.RightPhys, snap.RightVirt, snap.RightAutoStop);

            _lblLastEvent.Text = snap.LastEvent;

            _lblHookStatus.Text = snap.HookInstalled
                ? "Активен"
                : string.Format("Ошибка ({0})", snap.LastHookError);
            _lblHookStatus.Foreground = snap.HookInstalled ? Theme.TextPrimary : Theme.StatusError;

            if (_config.OnlyCS2)
            {
                _lblCs2Status.Text = snap.IsCs2Focused ? "В фокусе" : "Ожидание cs2.exe";
                _lblCs2Status.Foreground = snap.IsCs2Focused ? Theme.TextPrimary : Theme.TextMuted;
            }
            else
            {
                _lblCs2Status.Text = "Глобально (везде)";
                _lblCs2Status.Foreground = Theme.TextSecondary;
            }

            bool isAdmin = IsAdministrator();
            _lblAdminStatus.Text = isAdmin ? "Администратор" : "Обычные";
            _lblAdminStatus.Foreground = isAdmin ? Theme.TextPrimary : Theme.TextSecondary;
            _btnElevate.IsEnabled = !isAdmin;
            _btnElevate.Opacity = isAdmin ? 0.35 : 1.0;
        }

        private static void UpdateKeyCap(KeyCapView view, bool phys, bool virt, bool autoStop)
        {
            if (autoStop)
            {
                view.Box.Background = Theme.KeyStopBg;
                view.Box.BorderBrush = Theme.Accent;
                view.Box.BorderThickness = new Thickness(2);
                view.Title.Foreground = Theme.TextPrimary;
                view.Sub.Text = "STOP";
                view.Sub.Foreground = Theme.TextPrimary;
            }
            else if (virt)
            {
                view.Box.Background = Theme.Accent;
                view.Box.BorderBrush = Theme.Accent;
                view.Box.BorderThickness = new Thickness(2);
                view.Title.Foreground = Theme.AccentContrast;
                view.Sub.Text = phys ? "ACTIVE" : "VIRT";
                view.Sub.Foreground = Theme.AccentContrast;
            }
            else if (phys)
            {
                view.Box.Background = Theme.KeyHeldBg;
                view.Box.BorderBrush = Theme.KeyHeldBorder;
                view.Box.BorderThickness = new Thickness(2);
                view.Title.Foreground = Theme.TextPrimary;
                view.Sub.Text = "HELD";
                view.Sub.Foreground = Theme.TextSecondary;
            }
            else
            {
                view.Box.Background = Theme.KeyIdleBg;
                view.Box.BorderBrush = Theme.KeyIdleBorder;
                view.Box.BorderThickness = new Thickness(1.5);
                view.Title.Foreground = Theme.TextPrimary;
                view.Sub.Text = "IDLE";
                view.Sub.Foreground = Theme.TextMuted;
            }
        }

        private void SetupTrayIcon()
        {
            try
            {
                _trayIcon = new Forms.NotifyIcon();
                _trayIcon.Icon = UiFactory.CreateTrayIcon();
                _trayIcon.Text = "SnapTap Pro by h1karu4";
                _trayIcon.Visible = true;
                _trayIcon.DoubleClick += delegate { RestoreFromTray(); };

                Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
                menu.Items.Add("Открыть", null, delegate { RestoreFromTray(); });

                _trayToggleItem = new Forms.ToolStripMenuItem(_config.Enabled ? "Поставить на паузу" : "Включить");
                _trayToggleItem.Click += delegate
                {
                    _config.Enabled = !_config.Enabled;
                    ApplyConfigAndRefresh();
                };
                menu.Items.Add(_trayToggleItem);
                menu.Items.Add(new Forms.ToolStripSeparator());
                menu.Items.Add("Выход", null, delegate
                {
                    _forceExit = true;
                    Close();
                });

                _trayIcon.ContextMenuStrip = menu;
            }
            catch
            {
                _trayIcon = null;
            }
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
            _uiTimer.Interval = TimeSpan.FromMilliseconds(25);
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            _uiTimer.Interval = (WindowState == WindowState.Minimized)
                ? TimeSpan.FromMilliseconds(150)
                : TimeSpan.FromMilliseconds(25);
        }

        private void OnWindowVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            _uiTimer.Interval = (!IsVisible)
                ? TimeSpan.FromMilliseconds(150)
                : TimeSpan.FromMilliseconds(25);
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_forceExit && _config.MinimizeToTrayOnClose)
            {
                e.Cancel = true;
                Hide();
                if (!_trayHintShown && _trayIcon != null)
                {
                    _trayHintShown = true;
                    _trayIcon.ShowBalloonTip(1800, "SnapTap Pro", "Свёрнуто в трей • " + _config.HotkeyToggleAll.Label + " вкл/выкл", Forms.ToolTipIcon.Info);
                }
                return;
            }

            if (_uiTimer != null)
                _uiTimer.Stop();

            _engine.Dispose();

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
        }

        private static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        private void RelaunchAsAdmin()
        {
            if (IsAdministrator())
                return;

            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                if (string.IsNullOrEmpty(exePath))
                    exePath = Assembly.GetExecutingAssembly().Location;

                ProcessStartInfo psi = new ProcessStartInfo(exePath);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WorkingDirectory = System.IO.Path.GetDirectoryName(exePath);
                psi.Arguments = "--replace " + Process.GetCurrentProcess().Id;
                Process.Start(psi);

                Program.ReleaseMutexForRelaunch();
                _forceExit = true;
                Close();
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode != 1223)
                {
                    MessageBox.Show(
                        "Не удалось запустить от администратора:\n" + ex.Message,
                        "SnapTap Pro",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Не удалось запустить от администратора:\n" + ex.Message,
                    "SnapTap Pro",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }
}
