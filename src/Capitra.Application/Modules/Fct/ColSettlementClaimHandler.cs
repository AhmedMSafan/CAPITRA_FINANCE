using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Col;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Fct;

/// <summary>
/// The settlement approval task (COL_SETTLEMENT_APPROVAL) cannot be claimed by the user who proposed the settlement (Ahmed, 18 Dec 2026):
/// they cannot approve it, so their claim would only hide the task from the users who can. Runs before the claim is saved.
/// </summary>
public sealed class ColSettlementClaimHandler(ICapitraDbContext db) : IWfeTaskClaimHandler
{
    public bool CanHandle(WfeTaskContext context) => context.WorkflowCode == ColSettlementService.WorkflowCode;

    public async Task HandleAsync(WfeTaskContext context, CancellationToken cancellationToken)
    {
        var proposer = await db.Set<ColSettlement>().AsNoTracking().Where(x => x.WorkflowInstanceId == context.WorkflowInstanceId)
            .Select(x => x.CreatedBy).FirstOrDefaultAsync(cancellationToken);
        if (proposer is not null && string.Equals(proposer, context.User, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("You proposed this settlement, so another user must approve or reject it. The task stays open for them.");
    }
}
