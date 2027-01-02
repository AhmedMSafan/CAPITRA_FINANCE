using System.Security.Cryptography;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Domain.Modules.Crm;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Crm;

public sealed record CrmClientIdImageDto(string SideCode, string FileName, string MimeType, long FileSizeBytes, string By, DateTime At);

/// <summary>
/// The photos of an individual customer's national ID card (Ahmed, 9 Dec 2026), one front and one back; a new photo of a side replaces
/// the old one. The page reads both sides with the ID card reader on our server (tools/id-ocr) for the user to confirm.
/// </summary>
public sealed class CrmClientIdImageService(ICapitraDbContext db)
{
    public const long MaxFileBytes = 10 * 1024 * 1024;
    private static readonly string[] Sides = ["FRONT", "BACK"];
    private static readonly string[] Mimes = ["image/jpeg", "image/png", "image/webp"];

    public async Task<IReadOnlyList<CrmClientIdImageDto>> ListAsync(long clientId, CancellationToken ct) =>
        await db.Set<CrmClientIdImage>().AsNoTracking().Where(x => x.ClientId == clientId).OrderBy(x => x.SideCode)
            .Select(x => new CrmClientIdImageDto(x.SideCode, x.FileName, x.MimeType, x.FileSizeBytes, x.UpdatedBy ?? x.CreatedBy, x.UpdatedAt ?? x.CreatedAt))
            .ToListAsync(ct);

    public async Task<CrmClientIdImageDto> SaveAsync(long clientId, string? sideCode, string fileName, string mimeType, byte[] content, CancellationToken ct)
    {
        var side = (sideCode ?? "").Trim().ToUpperInvariant();
        if (!Sides.Contains(side)) throw BusinessValidationException.For("side", "Choose the front or the back of the ID.");
        if (content.Length == 0 || content.Length > MaxFileBytes) throw BusinessValidationException.For("file", "The photo is empty or larger than 10 MB.");
        var mime = mimeType.Trim().ToLowerInvariant();
        if (!Mimes.Contains(mime)) throw BusinessValidationException.For("file", "Attach a JPG, PNG or WEBP photo of the ID.");
        if (!await db.Set<CrmClient>().AnyAsync(x => x.ClientId == clientId, ct)) throw new NotFoundException($"Customer {clientId} was not found.");

        var name = Path.GetFileName(fileName.Trim());
        var row = await db.Set<CrmClientIdImage>().FirstOrDefaultAsync(x => x.ClientId == clientId && x.SideCode == side, ct);
        if (row is null) db.Add(row = new CrmClientIdImage { ClientId = clientId, SideCode = side });
        row.FileName = name.Length > 260 ? name[..260] : name;
        row.MimeType = mime;
        row.FileSizeBytes = content.Length;
        row.Sha256Hash = Convert.ToHexStringLower(SHA256.HashData(content));
        row.FileBlob = content;
        await db.SaveChangesAsync(ct);
        return new CrmClientIdImageDto(row.SideCode, row.FileName, row.MimeType, row.FileSizeBytes, row.UpdatedBy ?? row.CreatedBy, row.UpdatedAt ?? row.CreatedAt);
    }

    public async Task<(string FileName, string MimeType, byte[] Content)> FileAsync(long clientId, string sideCode, CancellationToken ct)
    {
        var side = sideCode.Trim().ToUpperInvariant();
        var row = await db.Set<CrmClientIdImage>().AsNoTracking().FirstOrDefaultAsync(x => x.ClientId == clientId && x.SideCode == side, ct)
            ?? throw new NotFoundException("No photo of this side of the ID.");
        return (row.FileName, row.MimeType, row.FileBlob);
    }
}
