using Microsoft.Data.Sqlite;
using System.IO;

namespace DeskTask;

public enum RecurrencePattern { None = 0, Daily = 1, Weekly = 2, Monthly = 3, Yearly = 4 }

public sealed class TaskRecord
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "工作任务";
    public int Priority { get; set; } = 1;
    public DateOnly PlannedDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateTime? DueAt { get; set; }
    public DateTime? ReminderAt { get; set; }
    public bool ReminderTriggered { get; set; }
    public RecurrencePattern Recurrence { get; set; }
    public bool IsDone { get; set; }
    public int SortOrder { get; set; }
}

public sealed class TaskStore
{
    private readonly string _connectionString;
    public TaskStore()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskTask");
        Directory.CreateDirectory(dir);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(dir, "desktask.db") }.ToString();
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
        CREATE TABLE IF NOT EXISTS Tasks (
          Id INTEGER PRIMARY KEY AUTOINCREMENT,
          Title TEXT NOT NULL,
          Description TEXT NOT NULL DEFAULT '',
          Category TEXT NOT NULL DEFAULT '工作任务',
          Priority INTEGER NOT NULL DEFAULT 1,
          PlannedDate TEXT NOT NULL,
          DueAt TEXT NULL,
          ReminderAt TEXT NULL,
          ReminderTriggered INTEGER NOT NULL DEFAULT 0,
          Recurrence INTEGER NOT NULL DEFAULT 0,
          IsDone INTEGER NOT NULL DEFAULT 0,
          SortOrder INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS Settings (Key TEXT PRIMARY KEY, Value TEXT NOT NULL);
        """;
        cmd.ExecuteNonQuery();
        using var info = db.CreateCommand(); info.CommandText = "PRAGMA table_info(Tasks)";
        using var reader = info.ExecuteReader(); var columns = new HashSet<string>(); while (reader.Read()) columns.Add(reader.GetString(1)); reader.Close();
        if (!columns.Contains("ReminderAt")) { using var alter = db.CreateCommand(); alter.CommandText = "ALTER TABLE Tasks ADD COLUMN ReminderAt TEXT NULL"; alter.ExecuteNonQuery(); }
        if (!columns.Contains("ReminderTriggered")) { using var alter = db.CreateCommand(); alter.CommandText = "ALTER TABLE Tasks ADD COLUMN ReminderTriggered INTEGER NOT NULL DEFAULT 0"; alter.ExecuteNonQuery(); }
        if (!columns.Contains("Recurrence")) { using var alter = db.CreateCommand(); alter.CommandText = "ALTER TABLE Tasks ADD COLUMN Recurrence INTEGER NOT NULL DEFAULT 0"; alter.ExecuteNonQuery(); }
    }
    private SqliteConnection Open() { var db = new SqliteConnection(_connectionString); db.Open(); return db; }
    public List<TaskRecord> GetAll()
    {
        using var db = Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Id,Title,Description,Category,Priority,PlannedDate,DueAt,ReminderAt,ReminderTriggered,IsDone,SortOrder,Recurrence FROM Tasks ORDER BY IsDone, PlannedDate, SortOrder, Id DESC";
        using var rd = cmd.ExecuteReader(); var rows = new List<TaskRecord>();
        while (rd.Read()) rows.Add(new TaskRecord { Id=rd.GetInt64(0), Title=rd.GetString(1), Description=rd.GetString(2), Category=rd.GetString(3), Priority=rd.GetInt32(4), PlannedDate=DateOnly.Parse(rd.GetString(5)), DueAt=rd.IsDBNull(6)?null:DateTime.Parse(rd.GetString(6)), ReminderAt=rd.IsDBNull(7)?null:DateTime.Parse(rd.GetString(7)), ReminderTriggered=rd.GetInt32(8)!=0, IsDone=rd.GetInt32(9)!=0, SortOrder=rd.GetInt32(10), Recurrence=(RecurrencePattern)rd.GetInt32(11) });
        return rows;
    }
    public void Save(TaskRecord t)
    {
        using var db = Open(); using var cmd = db.CreateCommand();
        if (t.Id == 0) cmd.CommandText = "INSERT INTO Tasks(Title,Description,Category,Priority,PlannedDate,DueAt,ReminderAt,ReminderTriggered,IsDone,SortOrder,Recurrence) VALUES($title,$description,$category,$priority,$date,$due,$reminder,$triggered,$done,$sort,$recurrence); SELECT last_insert_rowid();";
        else cmd.CommandText = "UPDATE Tasks SET Title=$title,Description=$description,Category=$category,Priority=$priority,PlannedDate=$date,DueAt=$due,ReminderAt=$reminder,ReminderTriggered=$triggered,IsDone=$done,SortOrder=$sort,Recurrence=$recurrence WHERE Id=$id";
        cmd.Parameters.AddWithValue("$title",t.Title); cmd.Parameters.AddWithValue("$description",t.Description); cmd.Parameters.AddWithValue("$category",t.Category); cmd.Parameters.AddWithValue("$priority",t.Priority); cmd.Parameters.AddWithValue("$date",t.PlannedDate.ToString("yyyy-MM-dd")); cmd.Parameters.AddWithValue("$due",t.DueAt?.ToString("O") is string due ? due : DBNull.Value); cmd.Parameters.AddWithValue("$reminder",t.ReminderAt?.ToString("O") is string reminder ? reminder : DBNull.Value); cmd.Parameters.AddWithValue("$triggered",t.ReminderTriggered?1:0); cmd.Parameters.AddWithValue("$done",t.IsDone?1:0); cmd.Parameters.AddWithValue("$sort",t.SortOrder); cmd.Parameters.AddWithValue("$recurrence",(int)t.Recurrence);
        if (t.Id == 0) t.Id = (long)(cmd.ExecuteScalar() ?? 0L); else { cmd.Parameters.AddWithValue("$id",t.Id); cmd.ExecuteNonQuery(); }
    }
    public void Delete(long id) { using var db=Open(); using var cmd=db.CreateCommand(); cmd.CommandText="DELETE FROM Tasks WHERE Id=$id"; cmd.Parameters.AddWithValue("$id",id); cmd.ExecuteNonQuery(); }
    public string? GetSetting(string key) { using var db=Open(); using var cmd=db.CreateCommand(); cmd.CommandText="SELECT Value FROM Settings WHERE Key=$key"; cmd.Parameters.AddWithValue("$key",key); return cmd.ExecuteScalar() as string; }
    public void SetSetting(string key,string value) { using var db=Open(); using var cmd=db.CreateCommand(); cmd.CommandText="INSERT INTO Settings(Key,Value) VALUES($key,$value) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value"; cmd.Parameters.AddWithValue("$key",key); cmd.Parameters.AddWithValue("$value",value); cmd.ExecuteNonQuery(); }
}
