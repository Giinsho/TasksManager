using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;

namespace TasksManager.Domain.Entities;

public class Resource : BaseEntity, IAuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public ResourceType Type { get; set; }
    public decimal Capacity { get; private set; }
    public string Unit { get; private set; } = string.Empty;
    public decimal CostPerUnit { get; private set; }
    public string? Notes { get; set; }

    public ICollection<ResourceAllocation> Allocations { get; } = new List<ResourceAllocation>();

    private Resource()
    {
    }

    public Resource(
        string name,
        ResourceType type,
        decimal capacity,
        string unit,
        decimal costPerUnit = 0m,
        string? notes = null)
    {
        Update(name, type, capacity, unit, costPerUnit, notes);
    }

    public void Update(
        string name,
        ResourceType type,
        decimal capacity,
        string unit,
        decimal costPerUnit,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Resource name is required.");
        }

        var trimmedName = name.Trim();
        if (trimmedName.Length > 120)
        {
            throw new DomainValidationException("Resource name cannot exceed 120 characters.");
        }

        if (!Enum.IsDefined(type))
        {
            throw new DomainValidationException($"Invalid ResourceType value '{(int)type}'.");
        }

        if (capacity < 0m)
        {
            throw new DomainValidationException("Resource capacity cannot be negative.");
        }

        if (string.IsNullOrWhiteSpace(unit))
        {
            throw new DomainValidationException("Resource unit is required.");
        }

        var trimmedUnit = unit.Trim();
        if (trimmedUnit.Length > 30)
        {
            throw new DomainValidationException("Resource unit cannot exceed 30 characters.");
        }

        if (costPerUnit < 0m)
        {
            throw new DomainValidationException("CostPerUnit cannot be negative.");
        }

        string? normalizedNotes = null;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            normalizedNotes = notes.Trim();
            if (normalizedNotes.Length > 1000)
            {
                throw new DomainValidationException("Resource notes cannot exceed 1000 characters.");
            }
        }

        Name = trimmedName;
        Type = type;
        Capacity = capacity;
        Unit = trimmedUnit;
        CostPerUnit = costPerUnit;
        Notes = normalizedNotes;
    }
}
