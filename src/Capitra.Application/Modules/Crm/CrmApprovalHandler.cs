using Capitra.Application.Modules.Crm.CfSuppliers;
using Capitra.Application.Modules.Wfe;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Crm;

/// <summary>
/// Customer approvals through the Inbox (Ahmed, 22 Dec 2026): verifying a company's compliance profile and a customer's bank account, and a
/// change of a consumer finance supplier's terms. Each is an approval type with its switch. The services are taken when needed.
/// </summary>
public sealed class CrmApprovalHandler(IServiceProvider services) : IWfeApprovalHandler
{
    public bool Handles(string typeCode) =>
        typeCode is CrmCustomer360Service.ComplianceApproval or CrmCustomer360Service.BankAccountApproval or CrmCfSupplierService.ChangeApproval;

    public Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long entityId, CancellationToken cancellationToken) =>
        typeCode == CrmCfSupplierService.ChangeApproval
            ? services.GetRequiredService<CrmCfSupplierService>().DescribeChangeAsync(entityId, cancellationToken)
            : services.GetRequiredService<CrmCustomer360Service>().DescribeAsync(typeCode, entityId, cancellationToken);

    public Task ApproveAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken) => typeCode switch
    {
        CrmCustomer360Service.ComplianceApproval => services.GetRequiredService<CrmCustomer360Service>().VerifyComplianceAsync(entityId, comment, cancellationToken),
        CrmCustomer360Service.BankAccountApproval => services.GetRequiredService<CrmCustomer360Service>().VerifyBankAccountAsync(entityId, comment, cancellationToken),
        _ => services.GetRequiredService<CrmCfSupplierService>().ApproveChangeAsync(entityId, comment, true, cancellationToken),
    };

    public Task RejectAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken) => typeCode switch
    {
        CrmCustomer360Service.ComplianceApproval => services.GetRequiredService<CrmCustomer360Service>().RejectComplianceAsync(entityId, comment, cancellationToken),
        CrmCustomer360Service.BankAccountApproval => services.GetRequiredService<CrmCustomer360Service>().RejectBankAccountAsync(entityId, comment, cancellationToken),
        _ => services.GetRequiredService<CrmCfSupplierService>().RejectChangeAsync(entityId, comment, cancellationToken),
    };
}
