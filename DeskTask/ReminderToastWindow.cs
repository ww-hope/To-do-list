using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Button = System.Windows.Controls.Button;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace DeskTask;

public sealed class ReminderToastWindow : Window
{
    private readonly TextBlock _message;
    private readonly DispatcherTimer _timer;
    public bool IsClosed { get; private set; }

    public ReminderToastWindow()
    {
        Title = "DeskTask 提醒";
        Width = 320;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        AllowsTransparency = true;
        Background = Brushes.Transparent;

        var panel = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(248,250,248)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(69,123,114)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16),
            CornerRadius = new CornerRadius(0)
        };
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var heading = new TextBlock
        {
            Text = "定时提醒",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(48,111,93)),
            VerticalAlignment = VerticalAlignment.Center
        };
        layout.Children.Add(heading);
        var close = new Button
        {
            Content = "×",
            Width = 28,
            Height = 26,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = new SolidColorBrush(Color.FromRgb(110,125,116)),
            FontSize = 17,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        close.Click += (_, _) => Close();
        Grid.SetColumn(close, 1);
        layout.Children.Add(close);

        _message = new TextBlock
        {
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromRgb(42,52,47)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0,8,0,0)
        };
        Grid.SetRow(_message, 1);
        Grid.SetColumnSpan(_message, 2);
        layout.Children.Add(_message);
        panel.Child = layout;
        Content = panel;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _timer.Tick += (_, _) => { _timer.Stop(); Close(); };
        Loaded += (_, _) => PositionOnScreen();
        Closed += (_, _) => { IsClosed = true; _timer.Stop(); };
    }

    public void ShowReminder(string message)
    {
        _message.Text = string.IsNullOrWhiteSpace(_message.Text) ? message : _message.Text + Environment.NewLine + message;
        _timer.Stop();
        if (!IsVisible) Show();
        _timer.Start();
    }

    private void PositionOnScreen()
    {
        var workArea = SystemParameters.WorkArea;
        Left = Math.Max(workArea.Left, workArea.Right - ActualWidth - 20);
        Top = Math.Max(workArea.Top, workArea.Bottom - ActualHeight - 20);
    }
}
