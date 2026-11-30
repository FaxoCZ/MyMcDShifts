namespace MyMcDShifts.Models;

public sealed class EmployeeDailyShift
{
    public int EmployeeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Position { get; set; }
    public DateTime? Start { get; set; }
    public DateTime? End { get; set; }
    public List<EmployeeBreak> Breaks { get; set; } = [];
    public bool IsCanceled { get; set; }
    public string? CancelReason { get; set; }
    public string Status { get; set; } = string.Empty;
}

public sealed class EmployeeBreak
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}
