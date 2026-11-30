using System.Text.Json.Serialization;

namespace MyMcDShifts.Models;

public sealed class FloorplanResponse
{
    [JsonPropertyName("positionGroups")]
    public List<PositionGroup> PositionGroups { get; set; } = [];
}

public sealed class PositionGroup
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("rows")]
    public List<EmployeeShift> Rows { get; set; } = [];
}
