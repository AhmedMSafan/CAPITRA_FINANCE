using Capitra.Domain.Common;

namespace Capitra.Application.Modules.Adm.Lookups;

/// <summary>
/// Binds a lookup name used in the API route (api/adm/lookups/{name}) to its entity, and describes its form
/// as the APEX page does: lengths, which standard columns it shows, and any extra fields.
/// </summary>
public sealed record LookupDefinition(
    string LookupName,
    string Module,
    string Title,
    string ApexPages,
    LookupAccess Access)
{
    public Type EntityType => Access.EntityType;

    public int CodeMaxLength { get; init; } = LookupEntity.CodeMaxLength;

    public int NameMaxLength { get; init; } = 200;

    public bool ShowDisplayOrder { get; init; } = true;

    public string DisplayOrderLabel { get; init; } = "Display Sequence";

    /// <summary>When true the order must be 1 or more (approval step sequence).</summary>
    public bool DisplayOrderRequired { get; init; }

    public bool ShowDescription { get; init; }

    public IReadOnlyList<LookupField> Fields { get; init; } = [];

    public static LookupDefinition For<TEntity>(string lookupName, string module, string title, string apexPages)
        where TEntity : LookupEntity, new() =>
        new(lookupName, module, title, apexPages, new LookupAccess<TEntity>(nameof(LookupEntity.Code), nameof(LookupEntity.NameAr), nameof(LookupEntity.NameEn),
            nameof(LookupEntity.DisplayOrder), nameof(LookupEntity.Description)));

    /// <summary>A table copied from APEX, with its own column names (31 Dec 2026); without an order column the screen hides the order.</summary>
    public static LookupDefinition Mapped<TEntity>(string lookupName, string module, string title, string apexPages, string code, string nameAr, string nameEn,
        string? order = null, string? description = null)
        where TEntity : AuditableEntity, new() =>
        new(lookupName, module, title, apexPages, new LookupAccess<TEntity>(code, nameAr, nameEn, order, description))
        {
            ShowDisplayOrder = order is not null,
            ShowDescription = description is not null,
        };
}
