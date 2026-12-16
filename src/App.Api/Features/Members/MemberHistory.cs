using System.Globalization;
using System.Text.Json;

using App.Domain.Common;

namespace App.Api.Features.Members;

/// <summary>One audit entry about a member, as the history needs it.</summary>
internal sealed record MemberAuditEntry(string Action, string? Before, string? After, DateTimeOffset At, string? By);

/// <summary>
/// Builds a member's change history from the audit log (REQ-SETUP-003b). The audit log already holds every change
/// with its values before and after, so the history is read from it rather than stored twice.
/// </summary>
internal static class MemberHistory
{
    private static readonly string[] LineFields = ["team", "pod", "position", "pay", "inPodPay", "canCloseDeals"];
    private static readonly string[] DetailFields = ["name", "email"];

    public static IReadOnlyList<MemberChange> Build(
        IEnumerable<MemberAuditEntry> entries,
        IReadOnlyDictionary<Guid, string> teamNames,
        IReadOnlyDictionary<Guid, string> podNames,
        bool canViewPay)
    {
        var changes = new List<MemberChange>();
        foreach (var entry in entries.OrderByDescending(entry => entry.At))
        {
            var change = entry.Action switch
            {
                "member.created" => Added(entry, teamNames, podNames),
                "roster.changed" => RosterChanged(entry, teamNames, podNames),
                "member.updated" => DetailsEdited(entry),
                "member.weekly_off_changed" => WeeklyOffChanged(entry),
                "member.removed_from_pod" => Removed(entry, MemberChangeKind.RemovedFromPod, "lastMonth"),
                "member.removed" or "member.left" => Removed(entry, MemberChangeKind.RemovedFromCompany, "leftDate"),
                _ => null,
            };
            if (change is null)
            {
                continue;
            }

            // AC-5: pay is left out for viewers who can't see it; the rest of the entry stays.
            changes.Add(canViewPay ? change : change with { Items = [.. change.Items.Where(item => item.Field != "pay")] });
        }

        return changes;
    }

    private static MemberChange Added(MemberAuditEntry entry, IReadOnlyDictionary<Guid, string> teams, IReadOnlyDictionary<Guid, string> pods)
    {
        using var after = JsonDocument.Parse(entry.After ?? "{}");
        var joined = Text(after.RootElement, "joinedDate");
        var items = new List<MemberChangeItem> { new("joined", null, joined) };
        if (after.RootElement.TryGetProperty("firstLine", out var line) && line.ValueKind == JsonValueKind.Object)
        {
            var values = LineValues(line, teams, pods);
            items.AddRange(LineFields.Where(values.ContainsKey).Select(field => new MemberChangeItem(field, null, values[field])));
        }

        var fromMonth = joined is null ? null : MonthKey.From(DateOnly.Parse(joined, CultureInfo.InvariantCulture)).ToString();
        return new MemberChange(MemberChangeKind.Added, fromMonth, entry.At, entry.By, items);
    }

    /// <summary>AC-4: only what differs from the line the change replaces.</summary>
    private static MemberChange RosterChanged(MemberAuditEntry entry, IReadOnlyDictionary<Guid, string> teams, IReadOnlyDictionary<Guid, string> pods)
    {
        using var before = JsonDocument.Parse(entry.Before ?? "{}");
        using var after = JsonDocument.Parse(entry.After ?? "{}");
        var fromMonth = Text(after.RootElement, "fromMonth");
        var newValues = after.RootElement.TryGetProperty("line", out var line) ? LineValues(line, teams, pods) : [];

        Dictionary<string, string?>? oldValues = null;
        if (fromMonth is not null && before.RootElement.TryGetProperty("lines", out var lines) && lines.ValueKind == JsonValueKind.Array)
        {
            var month = MonthKey.Parse(fromMonth);
            var replaced = Covering(lines, month) ?? Covering(lines, month.AddMonths(-1));
            oldValues = replaced is { } old ? LineValues(old, teams, pods) : null;
        }

        var items = LineFields
            .Where(field => oldValues is null || oldValues.GetValueOrDefault(field) != newValues.GetValueOrDefault(field))
            .Where(field => newValues.ContainsKey(field) || oldValues?.ContainsKey(field) == true)
            .Select(field => new MemberChangeItem(field, oldValues?.GetValueOrDefault(field), newValues.GetValueOrDefault(field)))
            .ToList();
        return new MemberChange(MemberChangeKind.RosterChanged, fromMonth, entry.At, entry.By, items);
    }

    private static MemberChange DetailsEdited(MemberAuditEntry entry)
    {
        using var before = JsonDocument.Parse(entry.Before ?? "{}");
        using var after = JsonDocument.Parse(entry.After ?? "{}");
        var items = DetailFields
            .Select(field => new MemberChangeItem(field, Text(before.RootElement, field), Text(after.RootElement, field)))
            .Where(item => item.Before != item.After)
            .ToList();
        return new MemberChange(MemberChangeKind.DetailsEdited, null, entry.At, entry.By, items);
    }

    private static MemberChange WeeklyOffChanged(MemberAuditEntry entry)
    {
        using var before = JsonDocument.Parse(entry.Before ?? "{}");
        using var after = JsonDocument.Parse(entry.After ?? "{}");
        return new MemberChange(
            MemberChangeKind.WeeklyOffChanged,
            Text(after.RootElement, "fromMonth"),
            entry.At,
            entry.By,
            [new("weeklyOff", WeeklyOff(before.RootElement), WeeklyOff(after.RootElement))]);
    }

    /// <summary>A removal takes effect from the month after the last month that still counts the member.</summary>
    private static MemberChange Removed(MemberAuditEntry entry, MemberChangeKind kind, string lastField)
    {
        using var after = JsonDocument.Parse(entry.After ?? "{}");
        var last = Text(after.RootElement, lastField);
        MonthKey? lastMonth = last is null ? null : last.Length == 7
            ? MonthKey.Parse(last)
            : MonthKey.From(DateOnly.Parse(last, CultureInfo.InvariantCulture));
        return new MemberChange(kind, lastMonth?.AddMonths(1).ToString(), entry.At, entry.By, []);
    }

    private static JsonElement? Covering(JsonElement lines, MonthKey month)
    {
        foreach (var line in lines.EnumerateArray())
        {
            var from = Text(line, "fromMonth");
            var until = Text(line, "untilMonth");
            if (from is not null && MonthKey.Parse(from) <= month && (until is null || MonthKey.Parse(until) >= month))
            {
                return line;
            }
        }

        return null;
    }

    private static Dictionary<string, string?> LineValues(JsonElement line, IReadOnlyDictionary<Guid, string> teams, IReadOnlyDictionary<Guid, string> pods)
    {
        var teamId = Text(line, "teamId");
        var podId = Text(line, "podId");
        return new Dictionary<string, string?>
        {
            ["team"] = teamId is null ? null : teams.GetValueOrDefault(Guid.Parse(teamId), "a removed team"),
            ["pod"] = podId is null ? null : pods.GetValueOrDefault(Guid.Parse(podId), "a removed pod"),
            ["position"] = Text(line, "position"),
            ["pay"] = line.TryGetProperty("fixedPay", out var pay) && pay.ValueKind == JsonValueKind.Number
                ? pay.GetDecimal().ToString("0.00", CultureInfo.InvariantCulture)
                : null,
            ["inPodPay"] = Text(line, "inPodPay"),
            ["canCloseDeals"] = Text(line, "canCloseDeals"),
        };
    }

    private static string? WeeklyOff(JsonElement value) =>
        Text(value, "choice") switch
        {
            "Day" => Text(value, "day"),
            null => null,
            var choice => choice,
        };

    /// <summary>A property as plain text: strings as they are, true/false in lower case, missing or null as null.</summary>
    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Number => value.GetRawText(),
                _ => null,
            }
            : null;
}