using BankOps360.Application.Interfaces;
using BankOps360.Application.Services;
using BankOps360.Domain.Entities;
using BankOps360.Infrastructure.Identity;
using BankOps360.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BankOps360.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the database context, ASP.NET Core Identity, application services and validators.
    /// </summary>
    public static IServiceCollection AddBankOps360(this IServiceCollection services, string connectionString, string provider = "Postgres")
    {
        // PostgreSQL is the production database provider. SQLite is a local-development fallback
        // (Database:Provider=Sqlite with Database:EnsureCreated=true) for machines without PostgreSQL.
        // Automated tests replace this registration with an isolated SQLite in-memory database.
        var useSqlite = string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase);
        services.AddDbContext<AppDbContext>(options =>
        {
            if (useSqlite)
            {
                options.UseSqlite(connectionString);
            }
            else
            {
                options.UseNpgsql(connectionString);
            }
        });

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 10;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = true;
                options.SignIn.RequireConfirmedEmail = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddScoped<IIdentityService, IdentityService>();

        // Application services
        services.AddScoped<ITransactionService, TransactionService>();
        services.AddScoped<IExceptionManagementService, ExceptionManagementService>();
        services.AddScoped<IPaymentRetryService, PaymentRetryService>();
        services.AddScoped<IReconciliationService, ReconciliationService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddSingleton<IPaymentSimulator, DeterministicPaymentSimulator>();

        // Request validators (FluentValidation) from the Application assembly
        services.AddValidatorsFromAssemblyContaining<BankOps360.Application.Validators.CreateExceptionRequestValidator>();

        return services;
    }
}
