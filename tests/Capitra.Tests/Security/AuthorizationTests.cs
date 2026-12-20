using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using Capitra.Api.Controllers.Sec;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Tests.Security;

public sealed class AuthorizationTests : IClassFixture<CapitraApiFactory>
{
    private readonly CapitraApiFactory _factory;

    public AuthorizationTests(CapitraApiFactory factory) => _factory = factory;

    [Fact]
    public void Only_login_and_the_emailed_account_links_allow_anonymous_access()
    {
        var anonymous = typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => t.IsDefined(typeof(AllowAnonymousAttribute)) || m.IsDefined(typeof(AllowAnonymousAttribute)))
                .Select(m => $"{t.Name}.{m.Name}"))
            .ToList();

        // signing in, and what a user does from an e-mailed link before signing in (activate, reset, forgot password)
        string[] expected =
        [
            nameof(SecAuthController.Login), nameof(SecAuthController.CheckLink),
            nameof(SecAuthController.SetPasswordFromLink), nameof(SecAuthController.ForgotPassword),
            nameof(SecAuthController.SecondStepSetup), nameof(SecAuthController.SecondStepEnable), nameof(SecAuthController.SecondStepVerify),
            // the company name shown on the sign-in page (names only)
            nameof(SecAuthController.Company), nameof(SecAuthController.CompanyLogo)
        ];
        // and the Screening API's token request (client credentials)
        Assert.Equal(expected.Select(m => $"{nameof(SecAuthController)}.{m}").Append("ScrApiV1Controller.Token").Order(), anonymous.Order());
    }

    [Fact]
    public async Task Requests_without_a_token_are_rejected()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync(new Uri("/api/adm/lookups", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Tampered_tokens_are_rejected()
    {
        using var client = _factory.CreateClient();
        var token = _factory.IssueToken(Permissions.All);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token[..^2] + "xx");
        var response = await client.GetAsync(new Uri("/api/adm/lookups", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_user_token_does_not_open_the_screening_api()
    {
        // the Screening API takes only its own tokens (client credentials), even a user's with every permission
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _factory.IssueToken(Permissions.All));
        var response = await client.GetAsync(new Uri("/api/scr/v1/inquiries", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Any_signed_in_user_can_read_lookup_definitions()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _factory.IssueToken());
        var response = await client.GetAsync(new Uri("/api/adm/lookups", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("country", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("POST", "/api/adm/lookups/country", Permissions.Gl.SetupView)]
    [InlineData("GET", "/api/adm/products", "")]
    [InlineData("POST", "/api/adm/products", Permissions.Adm.ProductView)]
    [InlineData("POST", "/api/adm/charges", Permissions.Adm.ProductView)]
    [InlineData("GET", "/api/crm/cf-suppliers", Permissions.Crm.View)]
    [InlineData("POST", "/api/crm/cf-suppliers/1/submit", Permissions.Crm.CfSupplierView)]
    [InlineData("PUT", "/api/adm/product-event-rules/1", Permissions.Adm.ProductView)]
    [InlineData("POST", "/api/adm/product-event-rules/1/charges", Permissions.Adm.LookupEdit)]
    [InlineData("GET", "/api/lnd/parameters", Permissions.Adm.SettingsView)]
    [InlineData("POST", "/api/lnd/loans/1/receipts", Permissions.Lnd.LoanEdit)]
    [InlineData("POST", "/api/eod/run", Permissions.Eod.View)]
    [InlineData("POST", "/api/eod/run", Permissions.Lnd.EodRun)]
    [InlineData("GET", "/api/eod", Permissions.Lnd.LoanView)]
    [InlineData("PUT", "/api/eod/jobs/LND_DAILY", Permissions.Eod.Run)]
    [InlineData("GET", "/api/lnd/eod", Permissions.Lnd.ParametersView)]
    [InlineData("POST", "/api/tls/loan-scenarios/preview", Permissions.Lnd.LoanView)]
    [InlineData("GET", "/api/tls/loan-scenarios", Permissions.Lnd.LoanView)]
    [InlineData("POST", "/api/lnd/loans/1/write-offs", Permissions.Lnd.LoanEdit)]
    [InlineData("POST", "/api/lnd/loans/1/write-offs/1/approve", Permissions.Lnd.WriteOffRequest)]
    [InlineData("GET", "/api/lnd/loans/1/write-offs", Permissions.Lnd.ParametersView)]
    [InlineData("POST", "/api/lnd/loans/1/receipts/1/reverse", Permissions.Lnd.LoanReceive)]
    [InlineData("GET", "/api/lnd/loans/1/receipts/1/reversal", Permissions.Lnd.LoanView)]
    [InlineData("POST", "/api/lnd/loans/1/receipts/prepayment", Permissions.Lnd.LoanView)]
    [InlineData("GET", "/api/lnd/loans/1/receipts/prepayment-quote", Permissions.Lnd.ParametersView)]
    [InlineData("GET", "/api/lnd/customers", Permissions.Lnd.ParametersView)]
    [InlineData("GET", "/api/lnd/customers/1", Permissions.Lnd.ParametersView)]
    [InlineData("GET", "/api/lnd/loans/goods-categories", Permissions.Lnd.LoanView)]
    [InlineData("GET", "/api/lnd/loans/1/receipts", Permissions.Lnd.ParametersView)]
    [InlineData("POST", "/api/lnd/loans/1/disbursements", Permissions.Lnd.LoanView)]
    [InlineData("POST", "/api/lnd/loans/1/disbursements/1/pay", Permissions.Lnd.LoanEdit)]
    [InlineData("GET", "/api/lnd/loans", Permissions.Lnd.ParametersView)]
    [InlineData("POST", "/api/lnd/loans", Permissions.Lnd.LoanView)]
    [InlineData("POST", "/api/lnd/loans/1/cancel", Permissions.Lnd.LoanView)]
    [InlineData("GET", "/api/adm/lending-products", Permissions.Lnd.ParametersView)]
    [InlineData("POST", "/api/adm/lending-products/1/versions", Permissions.Adm.ProductView)]
    [InlineData("POST", "/api/adm/lending-products/versions/1/approve", Permissions.Adm.ProductEdit)]
    [InlineData("POST", "/api/lnd/parameters/LND.OTP_AT_USE/CF/request", Permissions.Lnd.ParametersView)]
    [InlineData("POST", "/api/lnd/parameters/values/1/approve", Permissions.Lnd.ParametersEdit)]
    [InlineData("POST", "/api/lnd/parameters/values/1/withdraw", Permissions.Lnd.ParametersApprove)]
    [InlineData("POST", "/api/apex/120/600/IR_ACCOUNTING_EVENT_SOURCES_CATALOGUE", "GL.SOMETHING.ELSE")]
    [InlineData("POST", "/api/apex/120/601/FORM_DML_ACCOUNTING_EVENT_SOURCE_DETAILS", Permissions.Gl.SetupView)]
    [InlineData("GET", "/api/cmc/mail-servers", Permissions.Cmc.EmailLogView)]
    [InlineData("POST", "/api/cmc/mail-servers", Permissions.Cmc.EmailLogView)]
    [InlineData("POST", "/api/cmc/mail-servers/1/test", Permissions.Cmc.EmailLogView)]
    [InlineData("POST", "/api/cmc/mail-servers/1/activate", Permissions.Cmc.EmailLogView)]
    [InlineData("GET", "/api/cmc/email-log", Permissions.Cmc.MailServerEdit)]
    [InlineData("GET", "/api/scr/billing/overview", Permissions.Scr.InquiryCreate)]
    [InlineData("GET", "/api/scr/billing/invoices", Permissions.Scr.CompanyUsers)]
    [InlineData("POST", "/api/scr/billing/plans", Permissions.Scr.BillingView)]
    [InlineData("POST", "/api/scr/billing/companies/1/invoices", Permissions.Scr.BillingView)]
    [InlineData("POST", "/api/scr/billing/invoices/1/cancel", Permissions.Scr.BillingView)]
    [InlineData("POST", "/api/scr/billing/invoices/1/payments", Permissions.Scr.BillingView)]
    [InlineData("GET", "/api/scr/companies/1/api-clients", Permissions.Scr.DecisionView)]
    [InlineData("GET", "/api/scr/portal/invoices", Permissions.Scr.InquiryCreate)]
    [InlineData("GET", "/api/scr/portal/sign-ins", Permissions.Scr.InquiryCreate)]
    [InlineData("POST", "/api/scr/companies/1/api-clients", Permissions.Scr.InquiryCreate)]
    [InlineData("GET", "/api/scr/billing/bank-accounts", Permissions.Scr.BillingView)]
    [InlineData("GET", "/api/scr/access-log", Permissions.Scr.InquiryCreate)]
    [InlineData("GET", "/api/scr/access-log/1", Permissions.Scr.BillingManage)]
    public async Task Missing_permission_is_forbidden(string method, string url, string permission)
    {
        using var client = _factory.CreateClient();
        var token = permission.Length == 0 ? _factory.IssueToken() : _factory.IssueToken(permission);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(url, UriKind.Relative))
        {
            Content = method != "POST" ? null
                // Upload endpoints only match multipart requests.
                : url.Contains("excel-import", StringComparison.Ordinal) ? new MultipartFormDataContent()
                : new StringContent("{}", System.Text.Encoding.UTF8, "application/json"),
        };
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(Permissions.Adm.LookupEdit)]
    [InlineData(Permissions.All)]
    public async Task Granted_permission_reaches_the_service(string permission)
    {
        // The request passes authorization and is rejected by validation, before any database call.
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _factory.IssueToken(permission));
        using var body = new StringContent("""{"code":"bad code","nameAr":"","nameEn":"x","displayOrder":0,"isActive":true,"extras":{}}""",
            System.Text.Encoding.UTF8, "application/json");
        var response = await client.PostAsync(new Uri("/api/adm/lookups/country", UriKind.Relative), body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.Contains("NameAr", text, StringComparison.Ordinal);
    }
}
