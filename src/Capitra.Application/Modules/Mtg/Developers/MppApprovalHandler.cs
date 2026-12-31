using Capitra.Application.Modules.Wfe;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>The Purchased Portfolio approvals in the Inbox (31 Dec 2026): a developer's new limit.</summary>
public sealed class MppApprovalHandler(IServiceProvider services) : IWfeApprovalHandler
{
    public bool Handles(string typeCode) => typeCode is MtgDeveloperService.LimitApproval;

    private MtgDeveloperService Developers => services.GetRequiredService<MtgDeveloperService>();

    public Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long entityId, CancellationToken cancellationToken) =>
        Developers.DescribeAsync(entityId, cancellationToken);

    public Task ApproveAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken) =>
        Developers.DecideAsync(entityId, true, cancellationToken);

    public Task RejectAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken) =>
        Developers.DecideAsync(entityId, false, cancellationToken);
}
