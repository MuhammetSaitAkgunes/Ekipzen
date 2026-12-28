using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Access;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Personnel;

/// <remarks>
/// Girişin kaydı platform veritabanındadır (<see cref="TenantAccess"/>), personelinki firmanınkinde. İkisi tek işlemde
/// yazılamaz; bu yüzden ayrılış ve yeniden işe alma girişin kaydına dokunmaz, geçerliliği her istekte personelin
/// kartından sorulur (<see cref="Employee.AllowsLogin"/>).
/// </remarks>
public sealed class EmployeeLoginManager(
    PlatformDbContext platform,
    TenantDbContext db,
    UserManager<PlatformUser> users,
    IInvitationService invitations,
    IEmailSender email,
    IConfiguration configuration,
    ICurrentTenant tenant,
    ICurrentAccess access,
    ICurrentUser user,
    TimeProvider clock,
    ILogger<EmployeeLoginManager> logger) : IEmployeeLoginManager
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<EmployeeLoginDto> ReadAsync(int employeeId, CancellationToken cancellationToken)
    {
        var employee = await FindAsync(employeeId, cancellationToken);
        return await FindOpenAsync(employeeId, cancellationToken) is { } open
            ? ToDto(employee, open.Access, open.Email)
            : new EmployeeLoginDto(EmployeeLoginState.None);
    }

    public async Task<EmployeeLoginDto> InviteAsync(int employeeId, string address, CancellationToken cancellationToken)
    {
        var employee = await FindAsync(employeeId, cancellationToken);
        if (!employee.AllowsLogin(Now, clock.TodayInTurkey()))
        {
            throw new ConflictException("Bu personel işten ayrılmış, ona giriş açılamaz.");
        }

        var open = await FindOpenAsync(employeeId, cancellationToken);
        var continues = open is not null && Allows(employee, open.Access);
        if (continues && !string.Equals(open!.Email, address, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConflictException($"Bu personelin girişi {open.Email} adresine açık. Adres değiştiyse önce onu kapatın.");
        }

        await EnsureAddressIsFreeAsync(employeeId, address, cancellationToken);

        // Önce e-posta: gitmezse giriş açılmaz ve istek yinelenebilir.
        var userId = await NotifyAsync(employee, address, cancellationToken);
        var granted = continues
            ? open!.Access
            : await OpenAsync(TenantAccess.ForEmployee(userId, tenant.Id, employeeId, Now, user.RequiredUserId), open?.Access, cancellationToken);
        return ToDto(employee, granted, address.ToLowerInvariant());
    }

    public async Task<EmployeeLoginDto> CloseAsync(int employeeId, CancellationToken cancellationToken)
    {
        await FindAsync(employeeId, cancellationToken);
        if (await FindOpenAsync(employeeId, cancellationToken) is { } open)
        {
            open.Access.Revoke(Now, user.RequiredUserId);
            await platform.SaveChangesAsync(cancellationToken);
            logger.LogInformation(
                "Çalışan girişi kapatıldı. Firma={TenantId} Personel={EmployeeId} Kapatan={UserId}",
                tenant.Id, employeeId, user.RequiredUserId);
        }

        return new EmployeeLoginDto(EmployeeLoginState.None);
    }

    private bool Allows(Employee employee, TenantAccess login) =>
        employee.AllowsLogin(login.GrantedAtUtc, clock.TodayInTurkey());

    private EmployeeLoginDto ToDto(Employee employee, TenantAccess login, string address) => new(
        Allows(employee, login) ? EmployeeLoginState.Open : EmployeeLoginState.Ended,
        address,
        DateTime.SpecifyKind(login.GrantedAtUtc, DateTimeKind.Utc));

    private async Task<Employee> FindAsync(int employeeId, CancellationToken cancellationToken) =>
        await db.Set<Employee>().AsNoTracking().Include(e => e.PastEmployments)
            .FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken)
        ?? throw new NotFoundException("Personel bulunamadı.");

    private Task<OpenLogin?> FindOpenAsync(int employeeId, CancellationToken cancellationToken) => platform.TenantAccesses
        .Where(a => a.TenantId == tenant.Id && a.EmployeeId == employeeId && a.RevokedAtUtc == null)
        .Join(platform.Users, a => a.UserId, u => u.Id, (a, u) => new OpenLogin(a, u.Email!))
        .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Aynı hesap iki personelin girişi olsaydı kişi hangisinin kaydını gördüğünü bilemezdi.</summary>
    private async Task EnsureAddressIsFreeAsync(int employeeId, string address, CancellationToken cancellationToken)
    {
        var holder = (await users.FindByEmailAsync(address))?.Id;
        if (holder is not null && await platform.TenantAccesses.AnyAsync(
            a => a.UserId == holder && a.TenantId == tenant.Id && a.RevokedAtUtc == null
                && a.EmployeeId != null && a.EmployeeId != employeeId, cancellationToken))
        {
            throw InUse();
        }
    }

    /// <summary>
    /// Hesabı olmayana davet, olana haber gider. Firmaya hangisinin gittiği söylenmez: adresin Ekipzen'de kayıtlı olup
    /// olmadığı kişinin bilgisidir.
    /// </summary>
    private async Task<string> NotifyAsync(Employee employee, string address, CancellationToken cancellationToken)
    {
        var invitation = await invitations.InviteAsync(
            $"{employee.FirstName} {employee.LastName}", address, access.CompanyName, cancellationToken);
        if (!invitation.EmailSent)
        {
            await email.SendAsync(EmployeeLoginEmail.Compose(address, configuration["App:BaseUrl"]!), cancellationToken);
        }

        return invitation.UserId;
    }

    /// <param name="login">Yeni giriş.</param>
    /// <param name="ended">Önceki çalışma döneminden kalan, kendiliğinden kapanmış giriş; kaydı da kapanır.</param>
    /// <param name="cancellationToken">İstek bırakılınca iptal olur.</param>
    private async Task<TenantAccess> OpenAsync(TenantAccess login, TenantAccess? ended, CancellationToken cancellationToken)
    {
        await using var transaction = await platform.Database.BeginTransactionAsync(cancellationToken);
        if (ended is not null)
        {
            // Ayrı yazılır: açık girişin tek olması süzgeçli bir indekste, EF iki satırın sırasını ona göre kurmaz.
            ended.Revoke(Now, user.RequiredUserId);
            await platform.SaveChangesAsync(cancellationToken);
        }

        platform.TenantAccesses.Add(login);
        try
        {
            await platform.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsDuplicateKey(ex))
        {
            throw InUse();
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation(
            "Çalışan girişi açıldı. Firma={TenantId} Personel={EmployeeId} Kişi={UserId} Açan={GrantedBy}",
            tenant.Id, login.EmployeeId, login.UserId, login.GrantedByUserId);
        return login;
    }

    private static ConflictException InUse() =>
        new("Bu adres firmada başka bir personelin girişinde kullanılıyor ya da aynı anda başka bir istekle açıldı.");

    /// <param name="Access">Açık giriş.</param>
    /// <param name="AccountEmail">Hesapta yazılı biçim.</param>
    private sealed record OpenLogin(TenantAccess Access, string AccountEmail)
    {
        /// <summary>Firmaya gösterilen biçim. Kişinin adresini hesabında nasıl yazdığı firmanın bilgisi değildir.</summary>
        public string Email => AccountEmail.ToLowerInvariant();
    }
}
