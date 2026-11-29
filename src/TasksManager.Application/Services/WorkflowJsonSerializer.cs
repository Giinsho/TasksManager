using System.Text.Json;
using System.Text.Json.Serialization;
using TasksManager.Application.DTOs;
using TasksManager.Domain.Enums;
using TasksManager.Domain.Rules;

namespace TasksManager.Application.Services;

public static class WorkflowJsonSerializer
{
    private static readonly JsonSerializerOptions ExportOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly JsonSerializerOptions ImportOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    public static string Serialize(WorkflowExportDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return JsonSerializer.Serialize(dto, ExportOptions);
    }

    public static (WorkflowValidationResult Validation, WorkflowImportSpec? Spec) DeserializeAndValidate(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return (WorkflowValidationResult.Failure(["Workflow JSON cannot be empty."]), null);
        }

        WorkflowImportRawDto? raw;
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            });

            if (doc.RootElement.ValueKind == JsonValueKind.Null)
            {
                return (WorkflowImportRules.Validate(null), null);
            }

            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (WorkflowValidationResult.Failure(["Workflow JSON root must be a JSON object."]), null);
            }

            raw = doc.RootElement.Deserialize<WorkflowImportRawDto>(ImportOptions);
        }
        catch (JsonException ex)
        {
            return (WorkflowValidationResult.Failure([$"Invalid workflow JSON: {ex.Message}"]), null);
        }

        if (raw is null)
        {
            return (WorkflowImportRules.Validate(null), null);
        }

        List<WorkflowStageSpec>? stages = null;
        if (raw.Stages is not null)
        {
            stages = new List<WorkflowStageSpec>(raw.Stages.Count);
            foreach (var rawStage in raw.Stages)
            {
                if (rawStage is null)
                {
                    stages.Add(null!);
                    continue;
                }

                var category = ParseCategory(rawStage.Category);
                stages.Add(new WorkflowStageSpec(
                    rawStage.Name,
                    category,
                    rawStage.Color,
                    rawStage.Order,
                    rawStage.WipLimit));
            }
        }

        List<WorkflowTransitionSpec>? transitions = null;
        if (raw.Transitions is not null)
        {
            transitions = new List<WorkflowTransitionSpec>(raw.Transitions.Count);
            foreach (var rawTransition in raw.Transitions)
            {
                if (rawTransition is null)
                {
                    transitions.Add(null!);
                    continue;
                }

                transitions.Add(new WorkflowTransitionSpec(
                    rawTransition.FromStageName,
                    rawTransition.ToStageName,
                    rawTransition.Name));
            }
        }

        var spec = new WorkflowImportSpec(
            raw.SchemaVersion,
            raw.Name,
            raw.Description,
            stages,
            transitions);

        var validation = WorkflowImportRules.Validate(spec);
        return (validation, validation.IsValid ? spec : null);
    }

    private static StageCategory ParseCategory(JsonElement? element)
    {
        if (!element.HasValue)
        {
            return (StageCategory)(-1);
        }

        var value = element.Value;
        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString();
            if (string.IsNullOrWhiteSpace(text))
            {
                return (StageCategory)(-1);
            }

            var trimmed = text.Trim();
            if (int.TryParse(trimmed, out _))
            {
                return (StageCategory)(-1);
            }

            if (Enum.TryParse<StageCategory>(trimmed, ignoreCase: true, out var parsed)
                && Enum.IsDefined(parsed))
            {
                return parsed;
            }

            return (StageCategory)(-1);
        }

        if (value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var numeric)
            && Enum.IsDefined(typeof(StageCategory), numeric))
        {
            return (StageCategory)numeric;
        }

        return (StageCategory)(-1);
    }

    private sealed class WorkflowImportRawDto
    {
        public int? SchemaVersion { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public List<WorkflowStageImportRawDto?>? Stages { get; set; }
        public List<WorkflowTransitionImportRawDto?>? Transitions { get; set; }
    }

    private sealed class WorkflowStageImportRawDto
    {
        public string? Name { get; set; }
        public JsonElement? Category { get; set; }
        public string? Color { get; set; }
        public int Order { get; set; }
        public int? WipLimit { get; set; }
    }

    private sealed class WorkflowTransitionImportRawDto
    {
        public string? FromStageName { get; set; }
        public string? ToStageName { get; set; }
        public string? Name { get; set; }
    }
}
