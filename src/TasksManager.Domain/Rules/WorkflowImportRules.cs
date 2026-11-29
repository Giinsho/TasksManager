using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;

namespace TasksManager.Domain.Rules;

public sealed record WorkflowStageSpec(
    string? Name,
    StageCategory Category,
    string? Color,
    int Order,
    int? WipLimit);

public sealed record WorkflowTransitionSpec(
    string? FromStageName,
    string? ToStageName,
    string? Name = null);

public sealed record WorkflowImportSpec(
    int? SchemaVersion,
    string? Name,
    string? Description,
    IReadOnlyList<WorkflowStageSpec>? Stages,
    IReadOnlyList<WorkflowTransitionSpec>? Transitions);

public sealed record WorkflowValidationResult(
    bool IsValid,
    IReadOnlyList<string> Errors)
{
    public static WorkflowValidationResult Success() => new(true, []);
    public static WorkflowValidationResult Failure(IReadOnlyList<string> errors) => new(false, errors);
}

public static class WorkflowImportRules
{
    public const int SupportedSchemaVersion = 1;

    public static WorkflowValidationResult Validate(WorkflowImportSpec? spec)
    {
        if (spec is null)
        {
            return WorkflowValidationResult.Failure(["Workflow specification cannot be null."]);
        }

        var errors = new List<string>();

        if (spec.SchemaVersion.HasValue && spec.SchemaVersion.Value != SupportedSchemaVersion)
        {
            errors.Add($"Unsupported schema version '{spec.SchemaVersion.Value}'. Expected version {SupportedSchemaVersion}.");
        }

        if (string.IsNullOrWhiteSpace(spec.Name))
        {
            errors.Add("Workflow name is required.");
        }
        else if (spec.Name.Trim().Length > 120)
        {
            errors.Add("Workflow name cannot exceed 120 characters.");
        }

        if (!string.IsNullOrWhiteSpace(spec.Description) && spec.Description.Trim().Length > 1000)
        {
            errors.Add("Workflow description cannot exceed 1000 characters.");
        }

        var stageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (spec.Stages is null || spec.Stages.Count == 0)
        {
            errors.Add("Workflow must contain at least one stage.");
        }
        else
        {
            for (var i = 0; i < spec.Stages.Count; i++)
            {
                var stage = spec.Stages[i];
                if (stage is null)
                {
                    errors.Add($"Stage at index {i} cannot be null.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(stage.Name))
                {
                    errors.Add($"Stage at index {i} must have a non-empty name.");
                }
                else
                {
                    var trimmedName = stage.Name.Trim();
                    if (trimmedName.Length > 80)
                    {
                        errors.Add($"Stage '{trimmedName}' name cannot exceed 80 characters.");
                    }
                    else if (!stageNames.Add(trimmedName))
                    {
                        errors.Add($"Duplicate stage name '{trimmedName}' (stage names must be unique ignoring case).");
                    }
                }

                if (!Enum.IsDefined(stage.Category))
                {
                    errors.Add($"Stage '{stage.Name ?? $"#{i}"}' has an undefined StageCategory value '{(int)stage.Category}'.");
                }

                if (!ColorValidationRules.IsValidHexColor(stage.Color))
                {
                    errors.Add($"Stage '{stage.Name ?? $"#{i}"}' color '{stage.Color}' must be a valid #RRGGBB hex color.");
                }

                if (stage.Order < 0)
                {
                    errors.Add($"Stage '{stage.Name ?? $"#{i}"}' order must be >= 0.");
                }

                if (stage.WipLimit.HasValue && stage.WipLimit.Value <= 0)
                {
                    errors.Add($"Stage '{stage.Name ?? $"#{i}"}' WIP limit must be >= 1 when specified.");
                }
            }
        }

        if (spec.Transitions is not null)
        {
            var seenTransitions = new HashSet<(string From, string To)>(TransitionPairComparer.Instance);

            for (var i = 0; i < spec.Transitions.Count; i++)
            {
                var transition = spec.Transitions[i];
                if (transition is null)
                {
                    errors.Add($"Transition at index {i} cannot be null.");
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(transition.Name) && transition.Name.Trim().Length > 80)
                {
                    errors.Add("Transition name cannot exceed 80 characters.");
                }

                var hasFrom = !string.IsNullOrWhiteSpace(transition.FromStageName);
                var hasTo = !string.IsNullOrWhiteSpace(transition.ToStageName);

                if (!hasFrom)
                {
                    errors.Add($"Transition at index {i} must specify FromStageName.");
                }

                if (!hasTo)
                {
                    errors.Add($"Transition at index {i} must specify ToStageName.");
                }

                if (!hasFrom || !hasTo)
                {
                    continue;
                }

                var from = transition.FromStageName!.Trim();
                var to = transition.ToStageName!.Trim();

                if (!stageNames.Contains(from))
                {
                    errors.Add($"Transition at index {i} references unknown source stage '{from}'.");
                }

                if (!stageNames.Contains(to))
                {
                    errors.Add($"Transition at index {i} references unknown target stage '{to}'.");
                }

                if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"Transition '{from}' -> '{to}' cannot be a self-loop.");
                }

                if (!seenTransitions.Add((from, to)))
                {
                    errors.Add($"Duplicate transition '{from}' -> '{to}'.");
                }
            }
        }

        return errors.Count == 0
            ? WorkflowValidationResult.Success()
            : WorkflowValidationResult.Failure(errors);
    }

    public static void ValidateAndThrow(WorkflowImportSpec? spec)
    {
        var result = Validate(spec);
        if (!result.IsValid)
        {
            throw new DomainValidationException(result.Errors);
        }
    }

    private sealed class TransitionPairComparer : IEqualityComparer<(string From, string To)>
    {
        public static readonly TransitionPairComparer Instance = new();

        public bool Equals((string From, string To) x, (string From, string To) y) =>
            string.Equals(x.From, y.From, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.To, y.To, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string From, string To) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.From),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.To));
    }
}
