using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Features.Access;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Expiry;
using Ekipzen.Application.Features.Garnishments;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Application.Features.Retention;
using Ekipzen.Application.Features.Self;
using Ekipzen.Application.Features.Tenancy;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Payroll.Statutory;
using Ekipzen.Infrastructure.Closing;
using Ekipzen.Infrastructure.Documents;
using Ekipzen.Infrastructure.Email;
using Ekipzen.Infrastructure.Garnishments;
using Ekipzen.Infrastructure.Identity;
using Ekipzen.Infrastructure.Leave;
using Ekipzen.Infrastructure.Notifications;
using Ekipzen.Infrastructure.Pay;
using Ekipzen.Infrastructure.Payroll;
using Ekipzen.Infrastructure.PayrollFiles;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Personnel.Import;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Reminders;
using Ekipzen.Infrastructure.Retention;
using Ekipzen.Infrastructure.Self;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Infrastructure.Timesheets;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Ekipzen.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);

        AddPlatformDatabase(services, configuration);
        AddTenantDatabases(services);
        AddPersonnel(services);
        AddLeave(services);
        AddTimesheets(services);
        AddPay(services);
        AddClosing(services);
        AddPayroll(services);
        AddPayrollFiles(services);
        AddDocuments(services);
        AddRetention(services);
        AddAutomaticReminders(services);
        AddCompanyReminders(services);
        AddIdentity(services);
        AddSessions(services, configuration);
        AddEmail(services, configuration);
        return services;
    }

    private static void AddPlatformDatabase(IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("PlatformConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:PlatformConnection tanımlı değil.");
        }

        services.AddDbContext<PlatformDbContext>(options => options.UsePlatformDatabase(connectionString));
    }

    private static void AddTenantDatabases(IServiceCollection services)
    {
        services.AddSingleton<TenantConnectionStrings>();
        services.AddSingleton<TenantDatabase>();
        services.AddSingleton<TenantScopeFactory>();
        services.AddScoped<CurrentTenant>();
        services.AddScoped<ICurrentTenant>(provider => provider.GetRequiredService<CurrentTenant>());
        services.AddScoped<TenantSelector>();
        services.AddScoped<TwoFactorPolicy>();
        services.AddScoped<TenantAccessGate>();
        services.AddScoped<IAccessibleCompanies, AccessibleCompanies>();
        services.AddScoped<CurrentAccess>();
        services.AddScoped<ICurrentAccess>(provider => provider.GetRequiredService<CurrentAccess>());
        services.AddScoped<ICurrentEmployee>(provider => provider.GetRequiredService<CurrentAccess>());
        services.AddScoped<ITenantProvisioner, TenantProvisioner>();
        services.AddScoped<ITenantUpgrader, TenantUpgrader>();

        // Firma seçilmemişse bağlam hiç oluşmaz; varsayılan bir veritabanı yoktur.
        services.AddDbContext<TenantDbContext>((provider, options) =>
            options.UseTenantDatabase(provider.GetRequiredService<CurrentTenant>().ConnectionString));
    }

    private static void AddPersonnel(IServiceCollection services)
    {
        services.AddScoped<PersonalDataProtector>();
        services.AddScoped<NationalIdHasher>();
        services.AddScoped<EmployeeCardMapper>();
        services.AddScoped<IEmployeeStore, EmployeeStore>();
        services.AddScoped<IEmployeeLoginManager, EmployeeLoginManager>();
        services.AddScoped<IMyProfileReader, MyProfileReader>();
        services.AddScoped<IGarnishmentStore, GarnishmentStore>();
        services.AddScoped<ImportWriter>();
        services.AddScoped<IEmployeeImportStore, EmployeeImportStore>();
        services.AddSingleton<ISpreadsheetReader, ExcelFileReader>();
    }

    private static void AddLeave(IServiceCollection services)
    {
        services.AddScoped<LeaveMapper>();
        services.AddScoped<IWorkPatternStore, WorkPatternStore>();
        services.AddScoped<ILeaveStore, LeaveStore>();
        services.AddScoped<ILeaveReader, LeaveReader>();
    }

    private static void AddTimesheets(IServiceCollection services)
    {
        services.AddScoped<TimesheetMapper>();
        services.AddScoped<LiveMonths>();
        services.AddScoped<ITimesheetStore, TimesheetStore>();
        services.AddScoped<ITimesheetReader, TimesheetReader>();
    }

    private static void AddPay(IServiceCollection services)
    {
        services.AddScoped<WageMapper>();
        services.AddScoped<IPayRuleStore, PayRuleStore>();
        services.AddScoped<IWageStore, WageStore>();
        services.AddScoped<PayrollStatusMapper>();
        services.AddScoped<IPayrollStatusStore, PayrollStatusStore>();
        services.AddScoped<LivePay>();
        services.AddScoped<IPayReader, PayReader>();
    }

    /// <summary>Bordro programlarının biçimleri derlemeden bulunur: yenisi yalnız kendi sınıfıdır, adı burada geçmez.</summary>
    private static void AddFormats<TFormat>(IServiceCollection services)
        where TFormat : class
    {
        foreach (var format in typeof(DependencyInjection).Assembly.GetTypes()
            .Where(type => type.IsClass && type.IsAssignableTo(typeof(TFormat))))
        {
            services.AddSingleton(typeof(TFormat), format);
        }
    }

    private static void AddPayrollFiles(IServiceCollection services)
    {
        AddFormats<IPayrollFileFormat>(services);

        services.AddSingleton<PayrollFileFormats>();
        services.AddScoped<IPayrollFileReader, PayrollFileReader>();
        services.AddScoped<IPayrollFileLog, PayrollFileLog>();
    }

    private static void AddClosing(IServiceCollection services)
    {
        services.AddScoped<ClosedRecordMapper>();
        services.AddScoped<ClosedMonths>();
        services.AddScoped<IClosedMonthReader>(provider => provider.GetRequiredService<ClosedMonths>());
        services.AddScoped<ClosingDrafts>();
        services.AddScoped<IMonthClosingReader, MonthClosingReader>();
        services.AddScoped<IMonthClosingStore, MonthClosingStore>();
    }

    private static void AddPayroll(IServiceCollection services)
    {
        services.AddSingleton(new PayrollCalculator(StatutoryCalendar.Official));
        services.AddSingleton<PayslipCalculator>();
        services.AddSingleton(new EarlierTaxBaseReader(StatutoryCalendar.Official));
        AddFormats<IExternalStatementFormat>(services);
        services.AddSingleton<ExternalStatementFile>();
        services.AddSingleton<IExternalTemplateWriter, ExternalTemplateWriter>();
        services.AddScoped<PayrollRecordMapper>();
        services.AddScoped<EarlierPayrolls>();
        services.AddScoped<PayrollDrafts>();
        services.AddScoped<StatementTaxBases>();
        services.AddScoped<IPayrollReader, PayrollReader>();
        services.AddScoped<IPayrollStore, PayrollStore>();
        services.AddScoped<IMonthlyPayStore, MonthlyPayStore>();
        services.AddScoped<IPayrollSettingsStore, PayrollSettingsStore>();
        services.AddScoped<IMyPayslipReader, MyPayslipReader>();
    }

    /// <remarks>Dosyaların klasörünü (<see cref="DocumentStorageFolder"/>) barındırma ayarı verir.</remarks>
    private static void AddDocuments(IServiceCollection services)
    {
        services.AddScoped<DocumentFiles>();
        services.AddScoped<DocumentOpener>();
        services.AddScoped<IDocumentOpeningReader, DocumentOpeningReader>();
        services.AddScoped<EmployeeDocumentMapper>();
        services.AddScoped<IEmployeeDocumentStore, EmployeeDocumentStore>();
        services.AddScoped<IDocumentSubmissionStore, DocumentSubmissionStore>();
        services.AddScoped<IDocumentGapReader, DocumentGapReader>();
    }

    /// <remarks>Süresi dolan belge yalnız listelenir; silmeyi firma yetkilisinin isteği başlatır.</remarks>
    private static void AddRetention(IServiceCollection services)
    {
        services.TryAddSingleton(RetentionSchedule.Official);
        services.AddScoped<RetentionSettings>();
        services.AddScoped<IRetentionSettings>(provider => provider.GetRequiredService<RetentionSettings>());
        services.AddScoped<IRetentionReader, RetentionReader>();
        services.AddScoped<IDocumentEraser, DocumentEraser>();
    }

    /// <remarks>Kendiliğinden giden hatırlatmalar; gönderimi operatörün isteği başlatır.</remarks>
    private static void AddAutomaticReminders(IServiceCollection services)
    {
        services.AddScoped<IExpiringDocuments, ExpiringDocuments>();
        services.AddScoped<ReminderPlanner>();
        services.AddScoped<IAutomaticReminderSender, AutomaticReminderSender>();
        services.AddScoped<IAutomaticReminders, AutomaticReminders>();
    }

    private static void AddCompanyReminders(IServiceCollection services)
    {
        services.AddScoped<ICompanyStatusReader, CompanyStatusReader>();
        services.AddScoped<LastReminders>();
        services.AddScoped<ReminderDrafts>();
        services.AddScoped<ICompanyReminders, CompanyReminders>();
    }

    private static void AddIdentity(IServiceCollection services)
    {
        services
            .AddIdentityCore<PlatformUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                options.Password.RequiredLength = 12;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);

                options.Tokens.PasswordResetTokenProvider = PasswordResetTokenProvider.ProviderName;
            })
            .AddErrorDescriber<TurkishIdentityErrorDescriber>()
            .AddEntityFrameworkStores<PlatformDbContext>()
            .AddUserStore<PlatformUserStore>()
            .AddTokenProvider<InvitationTokenProvider>(InvitationTokenProvider.ProviderName)
            .AddTokenProvider<PasswordResetTokenProvider>(PasswordResetTokenProvider.ProviderName)
            .AddTokenProvider<AuthenticatorTokenProvider<PlatformUser>>(TokenOptions.DefaultAuthenticatorProvider);

        // OWASP'ın PBKDF2-HMAC-SHA512 önerisi; çerçevenin varsayılanı bunun yarısıdır.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 210_000);

        services.AddScoped<PasswordVerifier>();
        services.AddScoped<TwoFactorCodes>();
        services.AddScoped<ITwoFactorService, TwoFactorService>();
        services.AddScoped<IInvitationService, InvitationService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddSingleton<PasswordResetMailer>();
        services.AddHostedService(provider => provider.GetRequiredService<PasswordResetMailer>());
        services.AddScoped<IAccessManager, AccessManager>();
    }

    private static void AddSessions(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = AccessTokenIssuer.ValidationParameters(jwt.Value);
            });

        services.AddSingleton<AccessTokenIssuer>();
        services.AddScoped<SessionStore>();
        services.AddScoped<IIdentityService, IdentityService>();
    }

    private static void AddEmail(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ReminderMailer>();
        if (!string.Equals(configuration["Email:Mode"], "smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEmailSender, FileOutboxEmailSender>();
            return;
        }

        services.AddOptions<SmtpOptions>()
            .Bind(configuration.GetSection(SmtpOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
    }
}
