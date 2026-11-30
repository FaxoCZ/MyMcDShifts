using System.Text.Json.Serialization;

namespace MyMcDShifts.Models;

public sealed class ActualBreak
{
    [JsonPropertyName("from")]
    public string? From { get; set; }

    [JsonPropertyName("to")]
    public string? To { get; set; }
}
