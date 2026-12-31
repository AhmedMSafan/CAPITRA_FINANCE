using System.Reflection;
using Capitra.Application.Abstractions;
using Capitra.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Adm.Lookups;

/// <summary>
/// How the generic lookup screen reads and writes one table (Ahmed, 31 Dec 2026): the standard lookup tables (Code, NameAr, NameEn, Description,
/// DisplayOrder) and the tables copied from APEX with their own column names (INQUIRY_TYPE_CODE, INQUIRY_NAME_EN, DISPLAY_SEQ...), by naming
/// their properties. Every table has IS_ACTIVE and the audit columns.
/// </summary>
public abstract class LookupAccess(Type entityType, string codeProp, string nameArProp, string nameEnProp, string? orderProp, string? descriptionProp)
{
    public Type EntityType { get; } = entityType;

    public bool HasOrder => orderProp is not null;

    /// <summary>The entity properties of the code and the two names (the registry tests check their lengths).</summary>
    public string CodeProperty => codeProp;
    public string NameArProperty => nameArProp;
    public string NameEnProperty => nameEnProp;

    public abstract Task<List<AuditableEntity>> ListAsync(ICapitraDbContext db, bool includeInactive, CancellationToken ct);

    public abstract Task<AuditableEntity?> FindAsync(ICapitraDbContext db, string code, bool tracking, CancellationToken ct);

    public abstract Task<bool> ExistsAsync(ICapitraDbContext db, string code, bool activeOnly, CancellationToken ct);

    public abstract AuditableEntity New();

    private PropertyInfo Prop(string name) =>
        EntityType.GetProperty(name) ?? throw new InvalidOperationException($"{EntityType.Name} has no property {name}.");

    public string Code(object e) => (string)Prop(codeProp).GetValue(e)!;
    public string NameAr(object e) => (string?)Prop(nameArProp).GetValue(e) ?? string.Empty;
    public string NameEn(object e) => (string?)Prop(nameEnProp).GetValue(e) ?? string.Empty;
    public string? Description(object e) => descriptionProp is null ? null : (string?)Prop(descriptionProp).GetValue(e);
    public int Order(object e) => orderProp is null ? 0 : (int?)Prop(orderProp).GetValue(e) ?? 0;
    public bool IsActive(object e) => (bool)Prop("IsActive").GetValue(e)!;

    public void SetCode(object e, string v) => Prop(codeProp).SetValue(e, v);
    public void SetNames(object e, string ar, string en) { Prop(nameArProp).SetValue(e, ar); Prop(nameEnProp).SetValue(e, en); }
    public void SetDescription(object e, string? v) { if (descriptionProp is not null) Prop(descriptionProp).SetValue(e, v); }
    public void SetOrder(object e, int v) { if (orderProp is not null) Prop(orderProp).SetValue(e, v); }
    public void SetActive(object e, bool v) => Prop("IsActive").SetValue(e, v);
}

public sealed class LookupAccess<T>(string codeProp, string nameArProp, string nameEnProp, string? orderProp, string? descriptionProp)
    : LookupAccess(typeof(T), codeProp, nameArProp, nameEnProp, orderProp, descriptionProp) where T : AuditableEntity, new()
{
    public override async Task<List<AuditableEntity>> ListAsync(ICapitraDbContext db, bool includeInactive, CancellationToken ct)
    {
        var q = db.Set<T>().AsNoTracking();
        if (!includeInactive) q = q.Where(x => EF.Property<bool>(x, "IsActive"));
        var rows = await q.ToListAsync(ct);
        return [.. rows.OrderBy(Order).ThenBy(NameEn, StringComparer.OrdinalIgnoreCase)];
    }

    public override async Task<AuditableEntity?> FindAsync(ICapitraDbContext db, string code, bool tracking, CancellationToken ct)
    {
        var q = tracking ? db.Set<T>() : db.Set<T>().AsNoTracking();
        var name = CodeProperty;
        return await q.FirstOrDefaultAsync(x => EF.Property<string>(x, name) == code, ct);
    }

    public override Task<bool> ExistsAsync(ICapitraDbContext db, string code, bool activeOnly, CancellationToken ct)
    {
        var name = CodeProperty;
        return db.Set<T>().AnyAsync(x => EF.Property<string>(x, name) == code && (!activeOnly || EF.Property<bool>(x, "IsActive")), ct);
    }

    public override AuditableEntity New() => new T();
}
