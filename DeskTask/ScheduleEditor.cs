using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ComboBox = System.Windows.Controls.ComboBox;
using Button = System.Windows.Controls.Button;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using MessageBox = System.Windows.MessageBox;

namespace DeskTask;

public sealed class ScheduleEditor : Window
{
    private readonly DatePicker _date;
    private readonly ComboBox _due;
    private readonly ComboBox _reminder;
    private readonly ComboBox _recurrence;
    public DateOnly PlannedDate { get; private set; }
    public DateTime? DueAt { get; private set; }
    public DateTime? ReminderAt { get; private set; }
    public RecurrencePattern Recurrence { get; private set; }

    public ScheduleEditor(TaskRecord task)
    {
        Title = "日期与提醒";
        Width = 360;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        Background = Brushes.White;

        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock { Text = "安排任务", FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(39,53,46)), Margin = new Thickness(0,0,0,8) });
        root.Children.Add(new TextBlock { Text = task.Title, FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(112,126,118)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,10) });

        root.Children.Add(Label("计划日期"));
        _date = new DatePicker { SelectedDate = task.PlannedDate.ToDateTime(TimeOnly.MinValue), Height = 34 };
        root.Children.Add(_date);

        root.Children.Add(Label("截止时间（可选）"));
        _due = CreateTimePicker(task.DueAt);
        root.Children.Add(_due);

        root.Children.Add(Label("提醒时间（可选）"));
        _reminder = CreateTimePicker(task.ReminderAt);
        root.Children.Add(_reminder);
        root.Children.Add(Label("重复"));
        _recurrence = new ComboBox { IsEditable = false, Height = 34 };
        _recurrence.Items.Add("不重复");
        _recurrence.Items.Add("每天");
        _recurrence.Items.Add("每周");
        _recurrence.Items.Add("每月");
        _recurrence.Items.Add("每年");
        _recurrence.SelectedIndex = (int)task.Recurrence;
        root.Children.Add(_recurrence);
        root.Children.Add(new TextBlock { Text = "提醒会在计划日期的所选时间触发。", FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(133,145,137)), Margin = new Thickness(0,6,0,0) });

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,18,0,0) };
        var clear = new Button { Content = "清除提醒", Margin = new Thickness(0,0,8,0), Padding = new Thickness(12,8,12,8) };
        clear.Click += (_,_) => _reminder.SelectedIndex = 0;
        var cancel = new Button { Content = "取消", Margin = new Thickness(0,0,8,0), Padding = new Thickness(16,8,16,8) };
        cancel.Click += (_,_) => DialogResult = false;
        var save = new Button { Content = "保存", Background = new SolidColorBrush(Color.FromRgb(69,123,114)), Foreground = Brushes.White, Padding = new Thickness(18,8,18,8) };
        save.Click += Save_Click;
        buttons.Children.Add(clear); buttons.Children.Add(cancel); buttons.Children.Add(save); root.Children.Add(buttons);
        Content = root;
    }

    private static ComboBox CreateTimePicker(DateTime? selected)
    {
        var picker = new ComboBox { IsEditable = false, Height = 34, MinWidth = 120 };
        picker.Items.Add("不设置");
        for (var minute = 0; minute < 24 * 60; minute += 5)
            picker.Items.Add(new TimeOnly(minute / 60, minute % 60).ToString("HH:mm"));
        var current = selected?.ToString("HH:mm");
        if (current is not null && !picker.Items.Contains(current)) picker.Items.Add(current);
        picker.SelectedItem = current ?? "不设置";
        return picker;
    }

    private static TextBlock Label(string text) => new() { Text = text, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(112,126,118)), Margin = new Thickness(0,12,0,5) };

    private void Save_Click(object? sender, RoutedEventArgs e)
    {
        PlannedDate = DateOnly.FromDateTime(_date.SelectedDate ?? DateTime.Today);
        DueAt = ParseTime(_due.SelectedItem as string, PlannedDate);
        ReminderAt = ParseTime(_reminder.SelectedItem as string, PlannedDate);
        Recurrence = (RecurrencePattern)Math.Clamp(_recurrence.SelectedIndex, 0, 4);
        DialogResult = true;
    }

    private static DateTime? ParseTime(string? value, DateOnly date) =>
        value is not null && value != "不设置" && TimeOnly.TryParse(value, out var time)
            ? date.ToDateTime(time)
            : null;
}
