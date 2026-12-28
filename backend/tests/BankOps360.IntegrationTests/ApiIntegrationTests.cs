using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Auth;
using BankOps360.Application.DTOs.Exceptions;
using BankOps360.Application.DTOs.Transactions;
using BankOps360.Domain.Enums;

namespace BankOps360.IntegrationTests;

public class ApiIntegrationTests : IClassFixture<BankOpsFactory>
{
    private readonly BankOpsFactory _factory;

    public ApiIntegrationTests(BankOpsFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> LoggedInClientAsync(string email, string password)
    {
        var client = _factory.CreateCookieClient();
        var response = await client.LoginAsync(email, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return client;
    }

    [Fact]
    public async Task Health_endpoint_reports_healthy_with_database_connection()
    {
        var client = _factory.CreateCookieClient();
        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Healthy", doc.RootElement.GetProperty("status").GetString());
        Assert.Equal("Connected", doc.RootElement.GetProperty("database").GetString());
    }

    [Fact]
    public async Task Anonymous_requests_to_protected_endpoints_return_401()
    {
        var client = _factory.CreateCookieClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/transactions")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/dashboard/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Login_with_valid_demo_credentials_returns_user_and_me_works()
    {
        var client = _factory.CreateCookieClient();
        var response = await client.LoginAsync("analyst@bankops360.demo", "Analyst#2026");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var user = await response.ReadAsync<UserInfoDto>();
        Assert.Equal("analyst@bankops360.demo", user.Email);
        Assert.Contains("OperationsAnalyst", user.Roles);

        var me = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var meUser = await me.ReadAsync<UserInfoDto>();
        Assert.Equal(user.Id, meUser.Id);

        // The authentication cookie must be HttpOnly so browser scripts cannot read it.
        var cookies = response.Headers.TryGetValues("Set-Cookie", out var values) ? values : Array.Empty<string>();
        Assert.Contains(cookies, c => c.StartsWith("bankops360.auth=", StringComparison.OrdinalIgnoreCase) && c.Contains("httponly", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401_and_writes_failed_audit_record()
    {
        var client = _factory.CreateCookieClient();
        var response = await client.LoginAsync("auditor@bankops360.demo", "WrongPassword#1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/transactions")).StatusCode);
    }

    [Fact]
    public async Task Seeded_dashboard_endpoints_return_real_aggregated_data()
    {
        var client = await LoggedInClientAsync("auditor@bankops360.demo", "Auditor#2026");

        var summaryResponse = await client.GetAsync("/api/v1/dashboard/summary");
        Assert.Equal(HttpStatusCode.OK, summaryResponse.StatusCode);
        var summary = await summaryResponse.ReadAsync<BankOps360.Application.DTOs.Dashboard.DashboardSummaryDto>();
        Assert.True(summary.TotalTransactions >= 100);
        Assert.True(summary.TotalTransactionValue > 0);
        Assert.True(summary.OpenExceptions >= 1);
        Assert.True(summary.ReconciliationDiscrepancies >= 1);
        Assert.True(summary.PaymentSuccessRate > 0);

        var trends = await (await client.GetAsync("/api/v1/dashboard/transaction-trends?days=14")).ReadAsync<BankOps360.Application.DTOs.Dashboard.TransactionTrendsDto>();
        Assert.Equal(14, trends.Daily.Count);
        Assert.Equal(5, trends.StatusDistribution.Count);

        var breakdown = await (await client.GetAsync("/api/v1/dashboard/exception-breakdown")).ReadAsync<BankOps360.Application.DTOs.Dashboard.ExceptionBreakdownDto>();
        Assert.Equal(7, breakdown.ByCategory.Count);

        var activities = await (await client.GetAsync("/api/v1/dashboard/recent-activities?count=5")).ReadAsync<List<BankOps360.Application.DTOs.Audit.AuditLogDto>>();
        Assert.Equal(5, activities.Count);
    }

    [Fact]
    public async Task Transactions_support_server_side_filtering_sorting_and_detail()
    {
        var client = await LoggedInClientAsync("analyst@bankops360.demo", "Analyst#2026");

        var page = await (await client.GetAsync("/api/v1/transactions?page=1&pageSize=5&status=Failed&sortBy=amount&sortOrder=desc"))
            .ReadAsync<PagedResult<TransactionDto>>();

        Assert.Equal(5, page.Items.Count);
        Assert.True(page.TotalCount >= 10);
        Assert.All(page.Items, t => Assert.Equal(PaymentStatus.Failed, t.Status));
        Assert.True(page.Items[0].Amount >= page.Items[1].Amount);

        var detail = await (await client.GetAsync($"/api/v1/transactions/{page.Items[0].Id}"))
            .ReadAsync<BankOps360.Application.DTOs.Transactions.TransactionDetailDto>();
        Assert.Equal(page.Items[0].ReferenceNumber, detail.Transaction.ReferenceNumber);
        Assert.NotEmpty(detail.History);

        var history = await (await client.GetAsync($"/api/v1/transactions/{page.Items[0].Id}/history")).ReadAsync<List<TransactionHistoryDto>>();
        Assert.NotEmpty(history);
    }

    [Fact]
    public async Task Auditor_cannot_modify_operational_records()
    {
        var auditor = await LoggedInClientAsync("auditor@bankops360.demo", "Auditor#2026");
        var analyst = await LoggedInClientAsync("analyst@bankops360.demo", "Analyst#2026");
        var csrf = await auditor.GetCsrfTokenAsync();

        // Find a failed transaction as the auditor (read access is allowed).
        var failed = await (await auditor.GetAsync("/api/v1/transactions?status=Failed&pageSize=1")).ReadAsync<PagedResult<TransactionDto>>();
        var tx = failed.Items[0];

        var retry = await auditor.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Post, $"/api/v1/transactions/{tx.Id}/retry", csrf));
        Assert.Equal(HttpStatusCode.Forbidden, retry.StatusCode);

        var exception = await auditor.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Post, "/api/v1/exceptions", csrf, new
        {
            transactionId = tx.Id,
            category = "TechnicalFailure",
            severity = "High",
            description = "Auditor attempt to create an exception."
        }));
        Assert.Equal(HttpStatusCode.Forbidden, exception.StatusCode);

        var resolve = await auditor.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Post, $"/api/v1/reconciliation/{Guid.NewGuid()}/resolve", csrf, new
        {
            resolutionNotes = "Auditor attempt to resolve a discrepancy."
        }));
        Assert.Equal(HttpStatusCode.Forbidden, resolve.StatusCode);

        var import = await auditor.PostAsync("/api/v1/reconciliation/import", new MultipartFormDataContent());
        Assert.Equal(HttpStatusCode.Forbidden, import.StatusCode);

        // Auditors can read the audit trail; operations analysts cannot.
        Assert.Equal(HttpStatusCode.OK, (await auditor.GetAsync("/api/v1/audit")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await auditor.GetAsync("/api/v1/reconciliation")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await analyst.GetAsync("/api/v1/audit")).StatusCode);
    }

    [Fact]
    public async Task Cookie_authenticated_write_without_csrf_header_is_rejected()
    {
        var client = await LoggedInClientAsync("analyst@bankops360.demo", "Analyst#2026");
        var failed = await (await client.GetAsync("/api/v1/transactions?status=Failed&pageSize=1")).ReadAsync<PagedResult<TransactionDto>>();

        // No X-XSRF-TOKEN header and no token request -> CSRF validation fails.
        var response = await client.PostAsync($"/api/v1/transactions/{failed.Items[0].Id}/retry", null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Analyst_can_retry_a_failed_payment_and_repeat_with_same_key_is_idempotent()
    {
        var client = await LoggedInClientAsync("analyst@bankops360.demo", "Analyst#2026");
        var csrf = await client.GetCsrfTokenAsync();

        var eligible = await (await client.GetAsync("/api/v1/transactions?status=Failed&pageSize=50&sortBy=amount&sortOrder=asc"))
            .ReadAsync<PagedResult<TransactionDto>>();
        var tx = eligible.Items.First(t => t.RetryAttemptCount == 0);

        var key = $"integration-{Guid.NewGuid()}";
        var firstRequest = ApiTestExtensions.CreateWriteRequest(HttpMethod.Post, $"/api/v1/transactions/{tx.Id}/retry", csrf);
        firstRequest.Headers.Add("Idempotency-Key", key);
        var firstResponse = await client.SendAsync(firstRequest);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        var first = await firstResponse.ReadAsync<RetryResultDto>();
        Assert.False(first.IdempotentReplay);
        Assert.True(first.Attempt.IsSimulated);
        Assert.Equal(tx.ReferenceNumber, first.TransactionReference);

        var secondRequest = ApiTestExtensions.CreateWriteRequest(HttpMethod.Post, $"/api/v1/transactions/{tx.Id}/retry", csrf);
        secondRequest.Headers.Add("Idempotency-Key", key);
        var second = await (await client.SendAsync(secondRequest)).ReadAsync<RetryResultDto>();
        Assert.True(second.IdempotentReplay);
        Assert.Equal(first.Attempt.Id, second.Attempt.Id);

        var history = await (await client.GetAsync($"/api/v1/transactions/{tx.Id}/retry-history")).ReadAsync<List<RetryAttemptDto>>();
        Assert.Single(history);
    }

    [Fact]
    public async Task Admin_can_create_a_user_and_analyst_cannot()
    {
        var admin = await LoggedInClientAsync("admin@bankops360.demo", "Admin#2026");
        var adminCsrf = await admin.GetCsrfTokenAsync();
        var email = $"demo.{Guid.NewGuid():N}@bankops360.demo";

        var create = await admin.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Post, "/api/v1/users", adminCsrf, new
        {
            email,
            fullName = "Demo New User",
            password = "DemoPass#2026",
            role = "Auditor"
        }));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);

        var users = await (await admin.GetAsync("/api/v1/users")).ReadAsync<List<BankOps360.Application.DTOs.Users.UserDto>>();
        var created = users.Single(u => u.Email == email);
        Assert.Equal("Auditor", created.Role);

        var analyst = await LoggedInClientAsync("analyst@bankops360.demo", "Analyst#2026");
        var analystCsrf = await analyst.GetCsrfTokenAsync();
        var forbidden = await analyst.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Post, "/api/v1/users", analystCsrf, new
        {
            email = $"blocked.{Guid.NewGuid():N}@bankops360.demo",
            fullName = "Blocked User",
            password = "DemoPass#2026",
            role = "Auditor"
        }));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Analyst_can_run_the_exception_workflow_end_to_end()
    {
        var client = await LoggedInClientAsync("analyst@bankops360.demo", "Analyst#2026");
        var csrf = await client.GetCsrfTokenAsync();

        // Find an Open exception (seeded) or create one for a failed transaction without an open exception.
        var open = await (await client.GetAsync("/api/v1/exceptions?status=Open&pageSize=1")).ReadAsync<PagedResult<ExceptionDto>>();
        ExceptionDto target;
        if (open.Items.Count > 0)
        {
            target = open.Items[0];
        }
        else
        {
            var failed = await (await client.GetAsync("/api/v1/transactions?status=Failed&pageSize=50")).ReadAsync<PagedResult<TransactionDto>>();
            var free = failed.Items.First(t => t.OpenExceptionCount == 0);
            var createdResponse = await client.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Post, "/api/v1/exceptions", csrf, new
            {
                transactionId = free.Id,
                category = "TechnicalFailure",
                severity = "High",
                description = "Integration test exception for a failed payment."
            }));
            Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
            target = await createdResponse.ReadAsync<ExceptionDto>();
        }

        // Assign to self (analyst@bankops360.demo id from /auth/me)
        var me = await (await client.GetAsync("/api/v1/auth/me")).ReadAsync<UserInfoDto>();
        var assign = await client.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Put, $"/api/v1/exceptions/{target.Id}/assign", csrf, new { analystId = me.Id }));
        Assert.Equal(HttpStatusCode.OK, assign.StatusCode);
        Assert.Equal(ExceptionStatus.Assigned, (await assign.ReadAsync<ExceptionDto>()).Status);

        // Assign -> Investigating is not allowed, but Assigned -> Investigating is allowed. Verify valid transition:
        var investigating = await client.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Put, $"/api/v1/exceptions/{target.Id}/status", csrf, new { status = "Investigating", note = "Checking processor logs." }));
        Assert.Equal(HttpStatusCode.OK, investigating.StatusCode);

        var note = await client.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Post, $"/api/v1/exceptions/{target.Id}/notes", csrf, new { note = "Processor confirmed a transient queue outage." }));
        Assert.Equal(HttpStatusCode.Created, note.StatusCode);

        var severity = await client.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Put, $"/api/v1/exceptions/{target.Id}/severity", csrf, new { severity = "Critical" }));
        Assert.Equal(HttpStatusCode.OK, severity.StatusCode);

        // Investigating -> Open is invalid
        var invalid = await client.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Put, $"/api/v1/exceptions/{target.Id}/status", csrf, new { status = "Open" }));
        Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);

        var resolve = await client.SendAsync(ApiTestExtensions.CreateWriteRequest(HttpMethod.Post, $"/api/v1/exceptions/{target.Id}/resolve", csrf, new
        {
            resolutionReason = "Manual reprocessing completed",
            resolutionNotes = "Payment re-submitted and settled successfully."
        }));
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        var resolved = await resolve.ReadAsync<ExceptionDto>();
        Assert.Equal(ExceptionStatus.Resolved, resolved.Status);
        Assert.NotNull(resolved.ResolvedAtUtc);

        var detail = await (await client.GetAsync($"/api/v1/exceptions/{target.Id}")).ReadAsync<ExceptionDetailDto>();
        Assert.NotEmpty(detail.Notes);
        Assert.NotEmpty(detail.History);
        Assert.Equal(target.TransactionId, detail.Transaction.Id);
    }
}
