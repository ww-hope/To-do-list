using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TextBox = System.Windows.Controls.TextBox;
using ComboBox = System.Windows.Controls.ComboBox;
using Button = System.Windows.Controls.Button;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using MessageBox = System.Windows.MessageBox;

namespace DeskTask;

public sealed class TaskEditor : Window
{
    public TaskRecord Result { get; }
    private readonly TextBox _title;
    private readonly TextBox _description;
    private readonly ComboBox _category;
    private readonly ComboBox _priority;
    private readonly DatePicker _date;
    private readonly TextBox _time;
    public TaskEditor(TaskRecord task)
    {
        Result = new TaskRecord { Id=task.Id, Title=task.Title, Description=task.Description, Category=task.Category, Priority=task.Priority, PlannedDate=task.PlannedDate, DueAt=task.DueAt, ReminderAt=task.ReminderAt, ReminderTriggered=task.ReminderTriggered, Recurrence=task.Recurrence, IsDone=task.IsDone, SortOrder=task.SortOrder };
        Title = task.Id == 0 ? "新建待办" : "编辑待办"; Width=370; SizeToContent=SizeToContent.Height; WindowStartupLocation=WindowStartupLocation.CenterOwner; ResizeMode=ResizeMode.NoResize; Background=Brushes.White; Padding=new Thickness(0);
        var root=new StackPanel { Margin=new Thickness(24) };
        root.Children.Add(new TextBlock { Text=Title, FontSize=20, FontWeight=FontWeights.SemiBold, Foreground=Brushes.DarkSlateGray, Margin=new Thickness(0,0,0,16) });
        root.Children.Add(Label("任务名称")); _title=Box(task.Title); root.Children.Add(_title);
        root.Children.Add(Label("备注")); _description=Box(task.Description); _description.AcceptsReturn=true; _description.Height=68; _description.TextWrapping=TextWrapping.Wrap; root.Children.Add(_description);
        var line=new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(0,12,0,0) };
        var left=new StackPanel { Width=150 }; left.Children.Add(Label("分类")); _category=new ComboBox { IsEditable=true, ItemsSource=new[]{"工作任务","个人事务","项目任务","临时记录"}, Text=task.Category, Height=34, Padding=new Thickness(6) }; left.Children.Add(_category);
        var right=new StackPanel { Margin=new Thickness(14,0,0,0), Width=150 }; right.Children.Add(Label("优先级")); _priority=new ComboBox { ItemsSource=new[]{"普通","中优先级","高优先级"}, SelectedIndex=Math.Clamp(task.Priority,0,2), Height=34, Padding=new Thickness(6) }; right.Children.Add(_priority);
        line.Children.Add(left); line.Children.Add(right); root.Children.Add(line);
        root.Children.Add(Label("计划日期")); _date=new DatePicker { SelectedDate=task.PlannedDate.ToDateTime(TimeOnly.MinValue), Height=34 }; root.Children.Add(_date);
        root.Children.Add(Label("截止时间（可选，例 15:30）")); _time=Box(task.DueAt?.ToString("HH:mm") ?? ""); root.Children.Add(_time);
        var buttons=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(0,20,0,0) };
        var cancel=new Button { Content="取消", Margin=new Thickness(0,0,8,0), Padding=new Thickness(18,9,18,9) }; cancel.Click+=(_,_)=>DialogResult=false;
        var save=new Button { Content="保存", Background=new SolidColorBrush(Color.FromRgb(69,123,114)), Foreground=Brushes.White, Padding=new Thickness(20,9,20,9) }; save.Click+=Save_Click;
        buttons.Children.Add(cancel); buttons.Children.Add(save); root.Children.Add(buttons); Content=root;
        Loaded+=(_,_)=>{ _title.Focus(); _title.SelectAll(); };
    }
    private static TextBlock Label(string text)=>new(){Text=text,Foreground=new SolidColorBrush(Color.FromRgb(112,126,118)),FontSize=12,Margin=new Thickness(0,12,0,5)};
    private static TextBox Box(string text)=>new(){Text=text,Height=38,VerticalContentAlignment=VerticalAlignment.Center};
    private void Save_Click(object sender,RoutedEventArgs e)
    {
        if(string.IsNullOrWhiteSpace(_title.Text)){MessageBox.Show(this,"请先输入任务名称。","DeskTask");_title.Focus();return;}
        Result.Title=_title.Text.Trim(); Result.Description=_description.Text.Trim(); Result.Category=string.IsNullOrWhiteSpace(_category.Text)?"工作任务":_category.Text.Trim(); Result.Priority=_priority.SelectedIndex; Result.PlannedDate=DateOnly.FromDateTime(_date.SelectedDate??DateTime.Today);
        if(Result.ReminderAt is DateTime reminder) Result.ReminderAt=Result.PlannedDate.ToDateTime(TimeOnly.FromDateTime(reminder));
        Result.DueAt=null; if(!string.IsNullOrWhiteSpace(_time.Text)){if(!TimeOnly.TryParse(_time.Text,out var time)){MessageBox.Show(this,"时间格式请填写为 15:30。","DeskTask");return;}Result.DueAt=Result.PlannedDate.ToDateTime(time);}
        DialogResult=true;
    }
}




