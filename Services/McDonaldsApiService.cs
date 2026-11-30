using System.Globalization;
using System.Text.Json;
using MyMcDShifts.Models;

namespace MyMcDShifts.Services;

public sealed class McDonaldsApiService
{
    private readonly MyMcDSessionService _session;
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public McDonaldsApiService(MyMcDSessionService session)
    {
        _session = session;
    }

    public async Task<List<EmployeeDailyShift>> GetDailyShiftsAsync(
        int restaurantId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        if (restaurantId <= 0)
            throw new ArgumentOutOfRangeException(nameof(restaurantId));

        var relativePath =
            $"/api/eshift/floorplan/{restaurantId}/{date:yyyy-MM-dd}/employees";

        var json = await _session.GetApiJsonAsync(relativePath, cancellationToken);

        var data = JsonSerializer.Deserialize<FloorplanResponse>(json, JsonOptions);
        if (data is null)
            return [];

        var result = new List<EmployeeDailyShift>();

        foreach (var group in data.PositionGroups)
        {
            foreach (var employee in group.Rows)
            {
                // Poznámka plánované směny "A" označuje zaměstnance,
                // kteří se nemají zobrazovat ani započítávat do hodinového přehledu.
                if (string.Equals(
                    employee.ShiftPlan?.Note?.Trim(),
                    "A",
                    StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var actual = employee.EshiftReal;

                result.Add(new EmployeeDailyShift
                {
                    EmployeeId = employee.EmployeeId,
                    Name = employee.EmployeeInfo.FullName,
                    Position = employee.EmployeeInfo.Position,
                    Start = ParseApiDate(actual?.From),
                    End = ParseApiDate(actual?.To),
                    Breaks = actual?.Breaks.Select(b => new EmployeeBreak
                    {
                        From = ParseApiDate(b.From),
                        To = ParseApiDate(b.To)
                    }).ToList() ?? [],
                    IsCanceled = actual?.IsCanceled ?? false,
                    CancelReason = actual?.CancelReasonText,
                    Status = GetStatus(actual)
                });
            }
        }

        return result
            .OrderBy(x => x.Start ?? DateTime.MaxValue)
            .ThenBy(x => x.Name, StringComparer.CurrentCulture)
            .ToList();
    }

    private static DateTime? ParseApiDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return DateTime.TryParseExact(
            value,
            "yyyy-MM-dd HH:mm:ss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsed)
            ? parsed
            : null;
    }

    private static string GetStatus(ActualShift? shift)
    {
        if (shift is null)
            return "NotRecorded";
        if (shift.IsCanceled)
            return "Canceled";
        if (shift.From is not null && shift.To is null)
            return "InProgress";
        if (shift.From is null)
            return "NotStarted";
        return "Completed";
    }
}
