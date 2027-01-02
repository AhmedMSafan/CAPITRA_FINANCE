using Capitra.Application.Modules.Wfe;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>
/// The Purchased Portfolio approvals in the Inbox (31 Dec 2026): a developer's new limit, a portfolio over the developer's limit, and new
/// Portfolio Purchasing terms.
/// </summary>
public sealed class MppApprovalHandler(IServiceProvider services) : IWfeApprovalHandler
{
    public bool Handles(string typeCode) => typeCode is MtgDeveloperService.LimitApproval or MtgDeveloperService.ExcessApproval or MppTermsService.TermsApproval;

    private MtgDeveloperService Developers => services.GetRequiredService<MtgDeveloperService>();

    private MppTermsService Terms => services.GetRequiredService<MppTermsService>();

    public Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long entityId, CancellationToken cancellationToken) => typeCode switch
    {
        MtgDeveloperService.ExcessApproval => Developers.DescribeExcessAsync(entityId, cancellationToken),
        MppTermsService.TermsApproval => Terms.DescribeAsync(entityId, cancellationToken),
        _ => Developers.DescribeAsync(entityId, cancellationToken),
    };

    public Task ApproveAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken) =>
        DecideAsync(typeCode, entityId, true, cancellationToken);

    public Task RejectAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken) =>
        DecideAsync(typeCode, entityId, false, cancellationToken);

    private Task DecideAsync(string typeCode, long entityId, bool approve, CancellationToken cancellationToken) => typeCode switch
    {
        MtgDeveloperService.ExcessApproval => Developers.DecideExcessAsync(entityId, approve, cancellationToken),
        MppTermsService.TermsApproval => Terms.DecideAsync(entityId, approve, cancellationToken),
        _ => Developers.DecideAsync(entityId, approve, cancellationToken),
    };
}
