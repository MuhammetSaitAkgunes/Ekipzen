using System.Runtime.CompilerServices;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Identity;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Reminders;
using Ekipzen.Infrastructure.Retention;
using Ekipzen.Infrastructure.Tenancy;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Tests.Unit.Mimari;

/// <summary>
/// Kapalı ayın kilidi <see cref="TenantDbContext"/>'in kaydetmesindedir. Onun görmediği bir yazma ya da ayı değiştirdiği
/// söylenmemiş bir tablo, kapanmış ayı sessizce değiştirebilirdi.
/// </summary>
public sealed class KapaliAyaYazilamazTests
{
    private static readonly Type[] AyiDegistiren =
    [
        typeof(Employee), typeof(PastEmployment), typeof(TimesheetEntry), typeof(LeaveRequest), typeof(WorkPattern), typeof(WorkPatternDay),
        typeof(PayRule), typeof(EmployeeWage), typeof(EmployeePayrollStatus),
    ];

    private static readonly string[] AyiDegistirmeyen =
    [
        "ClosedEmployee", "CompanyContact", "CompanyReminder", "DocumentErasure", "DocumentOpening", "DocumentSubmission", "EmployeeDocument", "Garnishment",
        "LeaveMovement", "MonthClosing", "NationalIdKey", "PayrollFileDownload", "RetentionSetting",

        // Kapanmış aydan sonra yazılırlar; onlara izin veren ya da vermeyen, ayın bordrosunun onayıdır.
        "ApprovedPayroll", "ApprovedPayslip", "MonthlyPayRecord", "PayrollSettings",
    ];

    /// <summary>
    /// Yeni bir firma tablosu bu testi kırar. Ayın sayısını, ücretini ya da kuralını değiştiriyorsa <c>ClosedMonthGuard</c> onu da
    /// denetlemeli; değiştirmiyorsa buradaki listeye yazılır.
    /// </summary>
    [Fact]
    public void HerFirmaTablosununAyiDegistiripDegistirmedigiBellidir()
    {
        using var baglam = new TenantDbContextFactory().CreateDbContext([]);
        var tablolar = baglam.Model.GetEntityTypes().Select(t => t.ClrType).ToList();

        tablolar.Except(AyiDegistiren).Select(t => t.Name).Should().BeEquivalentTo(AyiDegistirmeyen);
        tablolar.Should().Contain(AyiDegistiren);
    }

    /// <summary>Ayı değiştiren satır eşzamanlı kaydedilemez; kapalı aya yalnız eşzamansız yolda bakılır.</summary>
    [Fact]
    public void AyiDegistirenSatir_KilideTakilir()
    {
        foreach (var tablo in AyiDegistiren)
        {
            foreach (var durum in new[] { EntityState.Added, EntityState.Modified, EntityState.Deleted })
            {
                using var baglam = new TenantDbContextFactory().CreateDbContext([]);
                baglam.Entry(RuntimeHelpers.GetUninitializedObject(tablo)).State = durum;

                var kaydet = () => baglam.SaveChanges();

                kaydet.Should().Throw<NotSupportedException>($"{tablo.Name} {durum}").WithMessage("*kapalı aya bakılması gerekir*");
            }
        }
    }

    /// <summary>Değişiklik izleyicisine uğramadan yazanlar. Listeye ekleyen, ayı etkileyen bir firma tablosuna yazmamalı.</summary>
    [Fact]
    public void DogrudanYazanlar_YalnizBunlardir() => TipBasvurulari.DogrudanYazan().Should().BeEquivalentTo(
        nameof(PlatformDbContext), nameof(TenantDatabase), nameof(PasswordVerifier), nameof(SessionStore), nameof(TwoFactorCodes),
        nameof(InvitationService), nameof(AutomaticReminders),
        nameof(DocumentEraser),

        // Yalnız kilit alırlar.
        "MonthLock", "EmployeeLock");
}
