using Capitra.Application.Modules.Wfe;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Lnd;

/// <summary>
/// Consumer finance approvals through the Inbox (Ahmed, 21 Dec 2026): a new CF line parameter value and a change of a product's terms. Each is
/// an approval type with its switch in Consumer finance settings › Approvals. The services are taken when needed.
/// </summary>
public sealed class LndApprovalHandler(IServiceProvider services) : IWfeApprovalHandler
{
    public bool Handles(string typeCode) =>
        typeCode is LndParameterService.ParameterApproval or LndProductVersionService.TermsApproval or LndWriteOffService.WriteOffApproval
            or LndClearanceService.ClearanceApproval or LndHardshipService.OpenApproval or LndHardshipService.ChangeApproval
            or LndLateFeeWaiverService.WaiverApproval or LndLateFeeWaiverService.ReverseApproval or LndCfCancellationService.Approval;

    public Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long entityId, CancellationToken cancellationToken) =>
        typeCode is LndHardshipService.OpenApproval or LndHardshipService.ChangeApproval
            ? services.GetRequiredService<LndHardshipService>().DescribeAsync(typeCode, entityId, cancellationToken)
        : typeCode is LndLateFeeWaiverService.WaiverApproval or LndLateFeeWaiverService.ReverseApproval
            ? services.GetRequiredService<LndLateFeeWaiverService>().DescribeAsync(typeCode, entityId, cancellationToken)
        : typeCode == LndWriteOffService.WriteOffApproval ? services.GetRequiredService<LndWriteOffService>().DescribeAsync(entityId, cancellationToken)
        : typeCode == LndCfCancellationService.Approval ? services.GetRequiredService<LndCfCancellationService>().DescribeAsync(entityId, cancellationToken)
        : typeCode == LndClearanceService.ClearanceApproval ? services.GetRequiredService<LndClearanceService>().DescribeAsync(entityId, cancellationToken)
        : typeCode == LndParameterService.ParameterApproval
            ? services.GetRequiredService<LndParameterService>().DescribeAsync(entityId, cancellationToken)
            : services.GetRequiredService<LndProductVersionService>().DescribeAsync(entityId, cancellationToken);

    public Task ApproveAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken) =>
        DecideAsync(typeCode, entityId, true, approver, comment, cancellationToken);

    public Task RejectAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken) =>
        DecideAsync(typeCode, entityId, false, approver, comment, cancellationToken);

    private Task DecideAsync(string typeCode, long entityId, bool approve, string approver, string? comment, CancellationToken cancellationToken) =>
        // a write-off (22 Dec 2026): approve posts it, reject leaves the finance as it is
        // final clearance (22 Dec 2026): approve numbers the letter, reject keeps the reason
        // hardship and the late fee waiver (22 Dec 2026): approve does it, reject leaves the finance as it is
        typeCode == LndHardshipService.OpenApproval
            ? approve ? services.GetRequiredService<LndHardshipService>().ApproveOpenAsync(entityId, comment, cancellationToken)
                : services.GetRequiredService<LndHardshipService>().RejectOpenAsync(entityId, comment, cancellationToken)
        : typeCode == LndHardshipService.ChangeApproval
            ? approve ? services.GetRequiredService<LndHardshipService>().ApproveChangeAsync(entityId, cancellationToken)
                : services.GetRequiredService<LndHardshipService>().RejectChangeAsync(entityId, comment, cancellationToken)
        : typeCode == LndLateFeeWaiverService.WaiverApproval
            ? approve ? services.GetRequiredService<LndLateFeeWaiverService>().ApproveAsync(entityId, comment, cancellationToken)
                : services.GetRequiredService<LndLateFeeWaiverService>().RejectAsync(entityId, comment, cancellationToken)
        : typeCode == LndLateFeeWaiverService.ReverseApproval
            ? approve ? services.GetRequiredService<LndLateFeeWaiverService>().ApproveReverseAsync(entityId, cancellationToken)
                : services.GetRequiredService<LndLateFeeWaiverService>().RejectReverseAsync(entityId, comment, cancellationToken)
        : typeCode == LndClearanceService.ClearanceApproval
            ? approve ? services.GetRequiredService<LndClearanceService>().ClearAsync(entityId, cancellationToken)
                : services.GetRequiredService<LndClearanceService>().RejectAsync(entityId, comment, cancellationToken)
        : typeCode == LndCfCancellationService.Approval
            ? approve ? services.GetRequiredService<LndCfCancellationService>().ApproveAsync(entityId, comment, true, cancellationToken)
                : services.GetRequiredService<LndCfCancellationService>().RejectAsync(entityId, comment, cancellationToken)
        : typeCode == LndWriteOffService.WriteOffApproval
            ? approve ? services.GetRequiredService<LndWriteOffService>().ApproveAsync(entityId, comment, true, cancellationToken)
                : services.GetRequiredService<LndWriteOffService>().RejectAsync(entityId, comment, cancellationToken)
        : typeCode == LndParameterService.ParameterApproval
            ? services.GetRequiredService<LndParameterService>().DecideAsync(entityId, approve, approver, comment, cancellationToken)
            : services.GetRequiredService<LndProductVersionService>().DecideAsync(entityId, approve, approver, comment, cancellationToken);
}
