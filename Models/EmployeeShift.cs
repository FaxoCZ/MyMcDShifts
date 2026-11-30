using System.Text.Json.Serialization;

namespace MyMcDShifts.Models;

public sealed class EmployeeShift
{
    [JsonPropertyName("employeeId")]
    public int EmployeeId { get; set; }

    [JsonPropertyName("employeeInfo")]
    public EmployeeInfo EmployeeInfo { get; set; } = new();

    [JsonPropertyName("shiftPlan")]
    public PlannedShift? ShiftPlan { get; set; }

    [JsonPropertyName("eshiftReal")]
    public ActualShift? EshiftReal { get; set; }
}

public sealed class PlannedShift
{
    [JsonPropertyName("note")]
    public string? Note { get; set; }
}

public sealed class EmployeeInfo
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("fullName")]
    public string FullName { get; set; } = string.Empty;

    [JsonPropertyName("position")]
    public int Position { get; set; }
}

public sealed class ActualShift
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("from")]
    public string? From { get; set; }

    [JsonPropertyName("to")]
    public string? To { get; set; }

    [JsonPropertyName("breaks")]
    public List<ActualBreak> Breaks { get; set; } = [];

    [JsonPropertyName("isCanceled")]
    public bool IsCanceled { get; set; }

    [JsonPropertyName("cancelReasonText")]
    public string? CancelReasonText { get; set; }
}
