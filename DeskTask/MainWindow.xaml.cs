using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;
using Color = System.Windows.Media.Color;
using Brushes = System.Windows.Media.Brushes;
using Cursors = System.Windows.Input.Cursors;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Button = System.Windows.Controls.Button;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using Application = System.Windows.Application;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace DeskTask;

public partial class MainWindow : Window
{
    private readonly TaskStore _store = new();
    private readonly DesktopHostManager _desktop;
    private readonly Forms.NotifyIcon _tray;
    private readonly DispatcherTimer _reminderTimer;
    private readonly DispatcherTimer _positionSaveTimer;
    private ReminderToastWindow? _reminderToast;
    private MenuItem? _lockMenuItem;
    private MenuItem? _historyMenuItem;
    private List<TaskRecord> _tasks = new();
    private bool _showHistory;
    private bool _closingByExit;
    private bool _locked;
    private bool _loadingSettings = true;
    private double _panelAlpha = 1;
    private bool _headerDragging;
    private Point _dragStart;
    private Point _windowStart;
    private bool _startInTray;

    public MainWindow()
    {
        InitializeComponent();
        _desktop = new DesktopHostManager(this);
        RestoreWindowLayout();
        _positionSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _positionSaveTimer.Tick += (_, _) =>
        {
            _positionSaveTimer.Stop();
            SaveWindowLayout();
        };
        LocationChanged += (_, _) =>
        {
            if (!IsLoaded) return;
            _positionSaveTimer.Stop();
            _positionSaveTimer.Start();
        };
        SizeChanged += (_, _) =>
        {
            if (!IsLoaded) return;
            _positionSaveTimer.Stop();
            _positionSaveTimer.Start();
        };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("显示待办面板", null, (_, _) => ShowPanel());
        menu.Items.Add("新建待办", null, (_, _) => { ShowPanel(); QuickInput.Focus(); });
        menu.Items.Add("导入任务…", null, (_, _) => { ShowPanel(); ImportTasks(); });
        menu.Items.Add("导出任务…", null, (_, _) => { ShowPanel(); ExportTasks(); });
        menu.Items.Add("隐藏面板", null, (_, _) => Hide());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出 DeskTask", null, (_, _) => ExitApp());
        var appIcon = Environment.ProcessPath is string exePath ? Drawing.Icon.ExtractAssociatedIcon(exePath) : null;
        _tray = new Forms.NotifyIcon { Icon = appIcon ?? Drawing.SystemIcons.Application, Text = "DeskTask 待办", ContextMenuStrip = menu, Visible = true };
        _tray.DoubleClick += (_, _) => ShowPanel();
        var windowMenu = new ContextMenu();
        _lockMenuItem = new MenuItem(); _lockMenuItem.Click += Lock_Click; windowMenu.Items.Add(_lockMenuItem);
        _historyMenuItem = new MenuItem { Header = "历史记录" };
        _historyMenuItem.Click += (_, _) =>
        {
            _showHistory = !_showHistory;
            _historyMenuItem.Header = _showHistory ? "返回当前待办" : "历史记录";
            LoadData();
        };
        windowMenu.Items.Add(_historyMenuItem);
        var importItem = new MenuItem { Header = "导入任务…" }; importItem.Click += (_, _) => ImportTasks(); windowMenu.Items.Add(importItem);
        var exportItem = new MenuItem { Header = "导出任务…" }; exportItem.Click += (_, _) => ExportTasks(); windowMenu.Items.Add(exportItem);
        windowMenu.Items.Add(new Separator());
        var opacityItem = new MenuItem { Header = "透明度…" };
        opacityItem.Click += (_, _) => SettingsPanel.Visibility = SettingsPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        windowMenu.Items.Add(opacityItem);
        windowMenu.Items.Add(new Separator());
        var hideItem = new MenuItem { Header = "隐藏到托盘" }; hideItem.Click += Hide_Click; windowMenu.Items.Add(hideItem);
        MoreButton.ContextMenu = windowMenu;
        var savedOpacity = double.TryParse(_store.GetSetting("Opacity"), out var opacity) ? Math.Clamp(opacity, 0.05, 1) : 1;
        OpacitySlider.Value = savedOpacity; _panelAlpha = savedOpacity; ApplyTransparency(); OpacityLabel.Text = $"{(int)Math.Round(savedOpacity * 100)}%";
        _locked = _store.GetSetting("WindowLocked") == "1"; ApplyLockState(); _loadingSettings = false;
        SourceInitialized += (_, _) =>
        {
            LoadData();
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WindowProc);
        };
        ContentRendered += FirstRender;
        _reminderTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _reminderTimer.Tick += (_, _) => CheckReminders(); _reminderTimer.Start();
        Closing += (_, e) => { if (!_closingByExit) { e.Cancel = true; _desktop.SetUserHidden(true); Hide(); } };
        StateChanged += (_, _) =>
        {
            if (WindowState != WindowState.Minimized) return;
            Dispatcher.BeginInvoke(() => WindowState = WindowState.Normal);
        };
    }

    private IntPtr WindowProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_NCHITTEST = 0x0084, HTCAPTION = 2, HTCLIENT = 1;
        const int WM_EXITSIZEMOVE = 0x0232;
        const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14;
        const int HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
        if (message == WM_EXITSIZEMOVE)
        {
            SaveWindowLayout();
            return IntPtr.Zero;
        }
        if (message == WM_NCHITTEST)
        {
            var packed = lParam.ToInt64();
            var screen = new Point((short)(packed & 0xffff), (short)((packed >> 16) & 0xffff));
            var local = PointFromScreen(screen);
            if (_locked) { handled = true; return new IntPtr(HTCLIENT); }

            const double resizeEdge = 7;
            var onLeft = local.X <= resizeEdge;
            var onRight = local.X >= ActualWidth - resizeEdge;
            var onTop = local.Y <= resizeEdge;
            var onBottom = local.Y >= ActualHeight - resizeEdge;
            var menuOrigin = MoreButton.TranslatePoint(new Point(0, 0), this);
            var menuBounds = new Rect(menuOrigin, new Size(MoreButton.ActualWidth, MoreButton.ActualHeight));
            if (menuBounds.Contains(local)) { handled = true; return new IntPtr(HTCLIENT); }
            if (onTop && onLeft) { handled = true; return new IntPtr(HTTOPLEFT); }
            if (onTop && onRight) { handled = true; return new IntPtr(HTTOPRIGHT); }
            if (onBottom && onLeft) { handled = true; return new IntPtr(HTBOTTOMLEFT); }
            if (onBottom && onRight) { handled = true; return new IntPtr(HTBOTTOMRIGHT); }
            if (onLeft) { handled = true; return new IntPtr(HTLEFT); }
            if (onRight) { handled = true; return new IntPtr(HTRIGHT); }
            if (onTop) { handled = true; return new IntPtr(HTTOP); }
            if (onBottom) { handled = true; return new IntPtr(HTBOTTOM); }
            var inputOrigin = QuickInput.TranslatePoint(new Point(0, 0), this);
            var inputBounds = new Rect(inputOrigin, new Size(QuickInput.ActualWidth, QuickInput.ActualHeight));
            if (inputBounds.Contains(local)) { handled = true; return new IntPtr(HTCLIENT); }
            if (local.Y >= 0 && local.Y <= 48 && local.X >= 42 && local.X < ActualWidth - 52)
            { handled = true; return new IntPtr(HTCAPTION); }
            handled = true;
            return new IntPtr(HTCLIENT);
        }
        return IntPtr.Zero;
    }

    private void FirstRender(object? sender, EventArgs e)
    {
        ContentRendered -= FirstRender;
        _desktop.Attach(activate: !_startInTray);
        if (_startInTray)
        {
            _desktop.SetUserHidden(true);
            Hide();
            Opacity = 1;
        }
    }

    private void RestoreWindowLayout()
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        if (double.TryParse(_store.GetSetting("WindowWidth"), System.Globalization.NumberStyles.Float, culture, out var savedWidth) && double.IsFinite(savedWidth))
            Width = Math.Clamp(savedWidth, MinWidth, Math.Max(MinWidth, SystemParameters.VirtualScreenWidth));
        if (double.TryParse(_store.GetSetting("WindowHeight"), System.Globalization.NumberStyles.Float, culture, out var savedHeight) && double.IsFinite(savedHeight))
            Height = Math.Clamp(savedHeight, MinHeight, Math.Max(MinHeight, SystemParameters.VirtualScreenHeight));

        var leftText = _store.GetSetting("WindowLeft");
        var topText = _store.GetSetting("WindowTop");
        if (!double.TryParse(leftText, System.Globalization.NumberStyles.Float, culture, out var savedLeft) ||
            !double.TryParse(topText, System.Globalization.NumberStyles.Float, culture, out var savedTop)) return;

        var minLeft = SystemParameters.VirtualScreenLeft;
        var minTop = SystemParameters.VirtualScreenTop;
        var maxLeft = Math.Max(minLeft, minLeft + SystemParameters.VirtualScreenWidth - Width);
        var maxTop = Math.Max(minTop, minTop + SystemParameters.VirtualScreenHeight - Height);
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = Math.Clamp(savedLeft, minLeft, maxLeft);
        Top = Math.Clamp(savedTop, minTop, maxTop);
    }

    private void SaveWindowLayout()
    {
        if (!IsLoaded || !double.IsFinite(Left) || !double.IsFinite(Top) || !double.IsFinite(Width) || !double.IsFinite(Height)) return;
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        _store.SetSetting("WindowLeft", Left.ToString(culture));
        _store.SetSetting("WindowTop", Top.ToString(culture));
        _store.SetSetting("WindowWidth", Width.ToString(culture));
        _store.SetSetting("WindowHeight", Height.ToString(culture));
    }

    public void StartHiddenToTray()
    {
        _startInTray = true;
        Opacity = 0;
        ShowInTaskbar = false;
        Show();
    }

    private void LoadData() { _tasks = _store.GetAll(); RefreshView(); }
    private void RefreshView()
    {
        var view = _tasks.Where(t => _showHistory ? t.IsDone : !t.IsDone)
            .OrderBy(t => t.SortOrder).ThenBy(t => t.IsDone)
            .ThenBy(t => t.PlannedDate).ThenByDescending(t => t.Priority).ToList();
        TaskList.Children.Clear();
        if (view.Count == 0)
            TaskList.Children.Add(new TextBlock { Text = _showHistory ? "还没有已完成的任务。" : "还没有待办，先记下要做的事吧。", Foreground = new SolidColorBrush(Color.FromRgb(140,151,144)), FontSize = 13, Margin = new Thickness(4,18,4,0), TextWrapping = TextWrapping.Wrap });
        foreach (var task in view) TaskList.Children.Add(BuildTaskCard(task));
    }

    private Border BuildTaskCard(TaskRecord task)
    {
        var card = new Border { Background = Brushes.Transparent, BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(0), Padding = new Thickness(0,5,0,5), Margin = new Thickness(0,0,0,2), Cursor = Cursors.Hand };
        var grid = new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) }); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var checkMark = new TextBlock
        {
            Text = task.IsDone ? "✓" : "",
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromArgb((byte)Math.Round(_panelAlpha * 255), 255,255,255)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var boxAlpha = (byte)Math.Clamp(Math.Round(_panelAlpha * 255), 64, 255);
        var checkBox = new Border
        {
            Width = 17,
            Height = 17,
            Margin = new Thickness(0,3,0,0),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(boxAlpha, 69,123,114)),
            Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(_panelAlpha * (task.IsDone ? 220 : 38)), 69,123,114)),
            Child = checkMark,
            Cursor = Cursors.Hand,
            Focusable = true,
            ToolTip = task.IsDone ? "恢复到待办" : "标记完成"
        };
        checkBox.MouseLeftButtonUp += (_, e) => { SetTaskDone(task, !task.IsDone); e.Handled = true; };
        checkBox.KeyDown += (_, e) => { if (e.Key is Key.Space or Key.Enter) { SetTaskDone(task, !task.IsDone); e.Handled = true; } };
        grid.Children.Add(checkBox);
        var body = new StackPanel { Margin = new Thickness(2,0,2,0) };
        body.Children.Add(new TextBlock { Text = task.Title, FontSize = 14, FontWeight = FontWeights.Medium, Foreground = new SolidColorBrush(Color.FromRgb(42,52,47)), TextWrapping = TextWrapping.Wrap, TextDecorations = task.IsDone ? TextDecorations.Strikethrough : null });
        var meta = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0,5,0,0) };
        if (task.Recurrence != RecurrencePattern.None)
            meta.Children.Add(new TextBlock { Text = "  ·  循环" + RecurrenceLabel(task.Recurrence), FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(69,123,114)) });
        if (task.DueAt is DateTime overdueAt && overdueAt < DateTime.Now && !task.IsDone) meta.Children.Add(new TextBlock { Text = "  ·  已逾期", FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(187,91,74)) });
        if (task.DueAt is DateTime due) meta.Children.Add(new TextBlock { Text = "  ·  截止 " + due.ToString("M月d日 HH:mm"), FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(133,145,137)) });
        if (task.ReminderAt is DateTime reminder)
        {
            var reminderText = task.ReminderTriggered ? "  ·  已提醒 " : "  ·  定时提醒 ";
            var reminderColor = task.ReminderTriggered ? Color.FromRgb(133,145,137) : Color.FromRgb(69,123,114);
            meta.Children.Add(new TextBlock { Text = reminderText + reminder.ToString("M月d日 HH:mm"), FontSize = 10, Foreground = new SolidColorBrush(reminderColor), ToolTip = task.ReminderTriggered ? "提醒已触发" : "等待到时提醒" });
        }
        if (meta.Children.Count > 0) body.Children.Add(meta);
        if (!string.IsNullOrWhiteSpace(task.Description)) body.Children.Add(new TextBlock { Text = task.Description, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(126,138,130)), Margin = new Thickness(0,5,0,0), TextWrapping = TextWrapping.Wrap, MaxHeight = 34 });
        Grid.SetColumn(body,1); grid.Children.Add(body);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        var reminderButton = new Button
        {
            Content = "提醒",
            Background = task.ReminderAt is null ? Brushes.Transparent : new SolidColorBrush(Color.FromRgb(221,235,229)),
            Foreground = new SolidColorBrush(Color.FromRgb(48,111,93)),
            Padding = new Thickness(5,4,5,4), FontSize = 10, Margin = new Thickness(0,1,2,0),
            ToolTip = task.ReminderAt is DateTime scheduled ? $"定时提醒：{scheduled:yyyy-MM-dd HH:mm}（点击修改）" : "设置截止时间和定时提醒",
            Tag = task
        };
        reminderButton.Click += (_, _) => EditSchedule(task); actions.Children.Add(reminderButton);
        var remove = new Button { Content = "×", Background = Brushes.Transparent, Foreground = new SolidColorBrush(Color.FromRgb(149,159,152)), Padding = new Thickness(6,0,0,3), FontSize = 17, VerticalAlignment = VerticalAlignment.Top, Tag = task }; remove.Click += Delete_Click; actions.Children.Add(remove);
        Grid.SetColumn(actions,2); grid.Children.Add(actions);
        card.Child = grid; card.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) Edit(task); };
        var context = new ContextMenu();
        var schedule = new MenuItem { Header = "设置日期和提醒…" }; schedule.Click += (_, _) => EditSchedule(task); context.Items.Add(schedule);
        var edit = new MenuItem { Header = "编辑任务…" }; edit.Click += (_, _) => Edit(task); context.Items.Add(edit);
        var delete = new MenuItem { Header = "删除任务" }; delete.Click += (_, _) => DeleteTask(task); context.Items.Add(delete);
        card.ContextMenu = context; return card;
    }

    private void Add_Click(object sender, RoutedEventArgs e) => AddQuick();
    private void QuickInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == Key.Enter) { AddQuick(); e.Handled = true; } }
    private void QuickInput_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e) => QuickInput.Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(_panelAlpha * 38), 64,86,74));
    private void QuickInput_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e) => QuickInput.Background = Brushes.Transparent;
    private void AddQuick()
    {
        var text = QuickInput.Text.Trim(); if (text.Length == 0) { QuickInput.Focus(); return; }
        if (_showHistory) { _showHistory = false; if (_historyMenuItem is not null) _historyMenuItem.Header = "历史记录"; }
        var nextOrder = _tasks.Count == 0 ? 0 : _tasks.Max(t => t.SortOrder) + 1;
        _store.Save(new TaskRecord { Title = text, SortOrder = nextOrder }); QuickInput.Clear(); LoadData(); QuickInput.Focus();
    }
    private void Edit(TaskRecord task) { var editor = new TaskEditor(task) { Owner = this }; if (editor.ShowDialog() == true) { _store.Save(editor.Result); LoadData(); } }
    private void SetTaskDone(TaskRecord task, bool isDone)
    {
        if (isDone && task.Recurrence != RecurrencePattern.None)
        {
            var next = NextOccurrence(task.PlannedDate, task.Recurrence);
            task.PlannedDate = next;
            task.DueAt = MoveToDate(task.DueAt, next);
            task.ReminderAt = MoveToDate(task.ReminderAt, next);
            task.ReminderTriggered = false;
            task.IsDone = false;
            _store.Save(task);
            LoadData();
            return;
        }
        task.IsDone = isDone; _store.Save(task); RefreshView();
    }
    private void Delete_Click(object sender, RoutedEventArgs e) { if (sender is Button b && b.Tag is TaskRecord task) DeleteTask(task); }
    private void DeleteTask(TaskRecord task) { if (MessageBox.Show(this, $"确定删除“{task.Title}”吗？", "删除待办", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) { _store.Delete(task.Id); LoadData(); } }
    private void EditSchedule(TaskRecord task)
    {
        var editor = new ScheduleEditor(task) { Owner = this };
        if (editor.ShowDialog() == true) { task.PlannedDate = editor.PlannedDate; task.DueAt = editor.DueAt; task.ReminderAt = editor.ReminderAt; task.Recurrence = editor.Recurrence; task.ReminderTriggered = false; _store.Save(task); LoadData(); }
    }
    private static DateTime? MoveToDate(DateTime? value, DateOnly date) => value is DateTime time ? date.ToDateTime(TimeOnly.FromDateTime(time)) : null;
    private static DateOnly NextOccurrence(DateOnly planned, RecurrencePattern pattern)
    {
        DateOnly Advance(DateOnly date) => pattern switch
        {
            RecurrencePattern.Daily => date.AddDays(1),
            RecurrencePattern.Weekly => date.AddDays(7),
            RecurrencePattern.Monthly => date.AddMonths(1),
            RecurrencePattern.Yearly => date.AddYears(1),
            _ => date
        };
        var next = Advance(planned);
        var today = DateOnly.FromDateTime(DateTime.Today);
        while (next <= today) next = Advance(next);
        return next;
    }
    private static string RecurrenceLabel(RecurrencePattern pattern) => pattern switch
    {
        RecurrencePattern.Daily => "每天",
        RecurrencePattern.Weekly => "每周",
        RecurrencePattern.Monthly => "每月",
        RecurrencePattern.Yearly => "每年",
        _ => ""
    };
    private void More_Click(object sender, RoutedEventArgs e)
    {
        if (MoreButton.ContextMenu is not ContextMenu menu) return;
        menu.PlacementTarget = MoreButton; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; menu.IsOpen = true;
    }
    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_locked || e.OriginalSource is Button || e.ButtonState != MouseButtonState.Pressed) return;
        _dragStart = PointToScreen(e.GetPosition(this)); _windowStart = _desktop.GetScreenPosition();
        _headerDragging = true; ((UIElement)sender).CaptureMouse(); e.Handled = true;
    }
    private void Header_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_headerDragging || e.LeftButton != MouseButtonState.Pressed) return;
        var current = PointToScreen(e.GetPosition(this));
        _desktop.MoveToScreen(_windowStart.X + current.X - _dragStart.X, _windowStart.Y + current.Y - _dragStart.Y);
    }
    private void Header_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_headerDragging) return; _headerDragging = false; ((UIElement)sender).ReleaseMouseCapture(); SaveWindowLayout(); e.Handled = true;
    }
    private void Hide_Click(object sender, RoutedEventArgs e) { _desktop.SetUserHidden(true); Hide(); }
    private void ShowPanel() { _desktop.SetUserHidden(false); Show(); WindowState = WindowState.Normal; Activate(); }
    private void ExitApp() { _closingByExit = true; _tray.Visible = false; _tray.Dispose(); _desktop.Dispose(); Application.Current.Shutdown(); }
    protected override void OnClosed(EventArgs e) { if (_closingByExit) _tray.Dispose(); _desktop.Dispose(); base.OnClosed(e); }

    private void Lock_Click(object sender, RoutedEventArgs e) { _locked = !_locked; _store.SetSetting("WindowLocked", _locked ? "1" : "0"); ApplyLockState(); }
    private void ApplyLockState()
    {
        if (_lockMenuItem is not null) _lockMenuItem.Header = _locked ? "解锁窗口" : "锁定窗口";
        ResizeMode = _locked ? ResizeMode.NoResize : ResizeMode.CanResizeWithGrip;
    }
    private void Opacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (OpacityLabel is null) return;
        _panelAlpha = e.NewValue; Opacity = 1; ApplyTransparency(); OpacityLabel.Text = $"{(int)Math.Round(e.NewValue * 100)}%"; RefreshView();
        if (!_loadingSettings) _store.SetSetting("Opacity", e.NewValue.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
    private void ApplyTransparency()
    {
        var a = (byte)Math.Round(Math.Clamp(_panelAlpha, 0.05, 1) * 255);
        PanelSurface.Background = new SolidColorBrush(Color.FromArgb(a, 248, 250, 248));
        SettingsPanel.Background = new SolidColorBrush(Color.FromArgb(a, 237, 243, 239));
    }
    private void CheckReminders()
    {
        var now = DateTime.Now;
        var pending = _tasks.Where(t => !t.IsDone && !t.ReminderTriggered && t.ReminderAt is DateTime at && at <= now).ToList();
        foreach (var task in pending)
        {
            task.ReminderTriggered = true; _store.Save(task);
        }
        if (pending.Count > 0)
        {
            if (_reminderToast is null || _reminderToast.IsClosed) _reminderToast = new ReminderToastWindow();
            var lines = pending.Select(t => $"{t.Title}  ·  {t.ReminderAt:HH:mm}");
            _reminderToast.ShowReminder(string.Join(Environment.NewLine, lines));
            LoadData();
        }
    }

    private void ExportTasks()
    {
        var dialog = new SaveFileDialog
        {
            Title = "导出 DeskTask 任务",
            Filter = "DeskTask 备份 (*.desktask.json)|*.desktask.json|JSON 文件 (*.json)|*.json",
            FileName = $"DeskTask-{DateTime.Now:yyyyMMdd-HHmm}.desktask.json",
            DefaultExt = ".desktask.json",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var backup = new TaskBackupFile { Tasks = _store.GetAll() };
            var json = JsonSerializer.Serialize(backup, BackupJsonOptions());
            File.WriteAllText(dialog.FileName, json, new UTF8Encoding(false));
            MessageBox.Show(this, $"已导出 {backup.Tasks.Count} 条任务。", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"导出失败：{ex.Message}", "DeskTask", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportTasks()
    {
        var dialog = new OpenFileDialog
        {
            Title = "导入 DeskTask 任务",
            Filter = "DeskTask 备份 (*.desktask.json;*.json)|*.desktask.json;*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var backup = JsonSerializer.Deserialize<TaskBackupFile>(File.ReadAllText(dialog.FileName), BackupJsonOptions());
            if (backup is null || backup.FormatVersion != 1 || backup.Tasks is null)
            {
                MessageBox.Show(this, "这个文件不是受支持的 DeskTask 备份。", "导入失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var existing = _store.GetAll();
            var known = existing.Select(TaskIdentity).ToHashSet(StringComparer.Ordinal);
            var incoming = backup.Tasks.Where(t => !string.IsNullOrWhiteSpace(t.Title))
                .OrderBy(t => t.SortOrder).ToList();
            var additions = incoming.Where(t => known.Add(TaskIdentity(t))).ToList();
            var skipped = incoming.Count - additions.Count;
            var result = MessageBox.Show(this,
                $"备份中有 {incoming.Count} 条任务，其中 {additions.Count} 条会添加，{skipped} 条重复任务会跳过。是否继续？",
                "导入任务", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes) return;

            var nextOrder = existing.Count == 0 ? 0 : existing.Max(t => t.SortOrder) + 1;
            foreach (var source in additions)
            {
                var task = new TaskRecord
                {
                    Title = source.Title.Trim(),
                    Description = source.Description ?? "",
                    Category = string.IsNullOrWhiteSpace(source.Category) ? "工作任务" : source.Category,
                    Priority = Math.Clamp(source.Priority, 0, 2),
                    PlannedDate = source.PlannedDate,
                    DueAt = source.DueAt,
                    ReminderAt = source.ReminderAt,
                    ReminderTriggered = source.ReminderTriggered,
                    Recurrence = Enum.IsDefined(source.Recurrence) ? source.Recurrence : RecurrencePattern.None,
                    IsDone = source.IsDone,
                    SortOrder = nextOrder++
                };
                _store.Save(task);
            }
            _showHistory = false;
            if (_historyMenuItem is not null) _historyMenuItem.Header = "历史记录";
            LoadData();
            MessageBox.Show(this, $"已导入 {additions.Count} 条任务，跳过 {skipped} 条重复任务。", "导入完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"导入失败：{ex.Message}", "DeskTask", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static JsonSerializerOptions BackupJsonOptions()
    {
        var options = new JsonSerializerOptions { WriteIndented = true, PropertyNameCaseInsensitive = true };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private static string TaskIdentity(TaskRecord task) => string.Join("\u001f",
        task.Title.Trim(), task.Description, task.Category, task.Priority.ToString(), task.PlannedDate.ToString("yyyy-MM-dd"),
        task.DueAt?.ToString("O") ?? "", task.ReminderAt?.ToString("O") ?? "", task.Recurrence.ToString(), task.IsDone.ToString());
}
