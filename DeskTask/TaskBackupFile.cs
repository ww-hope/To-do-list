namespace DeskTask;

public sealed class TaskBackupFile
{
    public int FormatVersion { get; set; } = 1;
    public DateTimeOffset ExportedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<TaskRecord> Tasks { get; set; } = new();
}
