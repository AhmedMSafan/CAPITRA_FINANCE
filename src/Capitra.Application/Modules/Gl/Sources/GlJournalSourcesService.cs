using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Gl;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Gl.Sources;

public sealed record GlJournalSourceDto(
    long SourceId, string SourceCode, string SourceNameEn, string? SourceNameAr, string SourceGroupCode, string? Description, bool IsSystemSource,
    bool IsManualAllowed, bool IsImportAllowed, bool IsApprovalRequired, bool IsAutoPostAllowed, bool IsReversalAllowed, bool IsDuplicateCheck, bool IsActive);

public sealed record GlJournalSourceFormDto(
    string SourceCode, string SourceNameEn, string? SourceNameAr, string SourceGroupCode, string? Description, bool IsSystemSource, bool IsManualAllowed,
    bool IsImportAllowed, bool IsApprovalRequired, bool IsAutoPostAllowed, bool IsReversalAllowed, bool IsDuplicateCheck, bool IsActive);

/// <summary>
/// GL > Journal sources (agreed with Ahmed, 11 Dec 2026): where each GL entry comes from and whether its entries post at once or wait for
/// approval. The same GL_JOURNAL_SOURCES rows the GL posting reads; only the screen is new.
/// </summary>
public sealed class GlJournalSourcesService(ICapitraDbContext db)
{
    public async Task<IReadOnlyList<GlJournalSourceDto>> ListAsync(CancellationToken cancellationToken) =>
        await db.Set<GlJournalSource>().AsNoTracking().OrderBy(x => x.SourceCode)
            .Select(x => new GlJournalSourceDto(x.SourceId, x.SourceCode, x.SourceNameEn, x.SourceNameAr, x.SourceGroupCode, x.Description, x.IsSystemSource,
                x.IsManualAllowed, x.IsImportAllowed, x.IsApprovalRequired, x.IsAutoPostAllowed, x.IsReversalAllowed, x.IsDuplicateCheck, x.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<long> SaveAsync(long? sourceId, GlJournalSourceFormDto dto, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        void Err(string field, string message) => errors[field] = [message];
        var code = dto.SourceCode?.Trim().ToUpperInvariant() ?? "";
        var name = dto.SourceNameEn?.Trim() ?? "";
        var group = dto.SourceGroupCode?.Trim().ToUpperInvariant() ?? "";
        if (code.Length == 0) Err("sourceCode", "Enter the source code.");
        if (name.Length == 0) Err("sourceNameEn", "Enter the source name.");
        if (group.Length == 0) Err("sourceGroupCode", "Enter the group.");

        GlJournalSource? s = null;
        if (sourceId is long id)
        {
            s = await db.Set<GlJournalSource>().SingleOrDefaultAsync(x => x.SourceId == id, cancellationToken)
                ?? throw new NotFoundException($"Journal source {id} was not found.");
            if (s.SourceCode != code) Err("sourceCode", "The code of a source cannot be changed: journals already carry it.");
        }
        else if (code.Length > 0 && await db.Set<GlJournalSource>().AnyAsync(x => x.SourceCode == code, cancellationToken))
            Err("sourceCode", "Another source has this code.");
        if (errors.Count > 0) throw new BusinessValidationException(errors);

        if (s is null)
        {
            s = new GlJournalSource { SourceCode = code };
            db.Set<GlJournalSource>().Add(s);
        }
        s.SourceNameEn = name;
        s.SourceNameAr = string.IsNullOrWhiteSpace(dto.SourceNameAr) ? null : dto.SourceNameAr.Trim();
        s.SourceGroupCode = group;
        s.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        s.IsSystemSource = dto.IsSystemSource;
        s.IsManualAllowed = dto.IsManualAllowed;
        s.IsImportAllowed = dto.IsImportAllowed;
        s.IsApprovalRequired = dto.IsApprovalRequired;
        s.IsAutoPostAllowed = dto.IsAutoPostAllowed;
        s.IsReversalAllowed = dto.IsReversalAllowed;
        s.IsDuplicateCheck = dto.IsDuplicateCheck;
        s.IsActive = dto.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return s.SourceId;
    }
}
