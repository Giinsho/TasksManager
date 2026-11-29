using System.Text.Json;
using TasksManager.Application.DTOs;
using TasksManager.Domain.Enums;

namespace TasksManager.Application.Services;

public static class ChangeLogDiffParser
{
    public static IReadOnlyList<FieldDiffItemDto> ParseFieldDiffs(string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return [];
        }

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return [];
            }

            var items = new List<FieldDiffItemDto>();
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Object)
                {
                    string? oldVal = prop.Value.TryGetProperty("old", out var oldEl)
                        ? FormatJsonValue(oldEl)
                        : null;
                    string? newVal = prop.Value.TryGetProperty("new", out var newEl)
                        ? FormatJsonValue(newEl)
                        : null;

                    items.Add(new FieldDiffItemDto(prop.Name, oldVal, newVal));
                }
                else
                {
                    items.Add(new FieldDiffItemDto(prop.Name, null, FormatJsonValue(prop.Value)));
                }
            }

            return items;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static string BuildSummary(string entityType, AuditAction action, IReadOnlyList<FieldDiffItemDto> diffs)
    {
        var verb = action switch
        {
            AuditAction.Created => "Created",
            AuditAction.Updated => "Updated",
            AuditAction.Deleted => "Deleted",
            _ => action.ToString()
        };

        if (action == AuditAction.Updated && diffs.Count > 0)
        {
            var fieldNames = string.Join(", ", diffs.Take(4).Select(d => d.FieldName));
            var suffix = diffs.Count > 4 ? $", +{diffs.Count - 4} more" : string.Empty;
            return $"{verb} {entityType} ({fieldNames}{suffix})";
        }

        return $"{verb} {entityType}";
    }

    private static string? FormatJsonValue(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.String => element.GetString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Number => element.GetRawText(),
            _ => element.GetRawText()
        };
    }
}
