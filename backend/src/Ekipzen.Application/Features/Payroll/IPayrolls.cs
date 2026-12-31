using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Application.Features.Payroll;

/// <summary>
/// Ayın bordrosu. Onaylanana kadar kapanmış aydan, icra kayıtlarından ve yazılan girdilerden okunurken hesaplanır;
/// onaylanınca yalnız donmuş kayıttan gelir.
/// </summary>
public interface IPayrollReader
{
    Task<PayrollMonthDto> OfMonthAsync(TimesheetMonth month, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">Personel bu firmada yok.</exception>
    Task<PayrollPersonDetailDto> OfEmployeeAsync(TimesheetMonth month, int employeeId, CancellationToken cancellationToken);
}

public interface IPayrollStore
{
    /// <summary>
    /// Bordroyu yeniden hesaplar, ekranda görülenle aynıysa dondurur ve onaylar. İşlem sürerken ay açılamaz, girdiler ve icra
    /// kayıtları değişemez.
    /// </summary>
    /// <param name="month">Ay.</param>
    /// <param name="requestId">Aynı gönderim yinelenirse ikinci bir onay yazılmaz.</param>
    /// <param name="fingerprint">Ekranda görülen bordronun <see cref="PayrollMonthDto.Fingerprint"/> değeri.</param>
    /// <param name="acceptsOpenItems">Müşavir hesaplanamayan, karşılaştırılmamış, farklı çıkan ya da önceki ayların eski haline dayanan kişileri bilerek onaylıyor.</param>
    /// <param name="cancellationToken">İptal.</param>
    /// <exception cref="ConflictException">Ay kapalı değil, bordro değişmiş, zaten onaylı ya da onaylanamıyor.</exception>
    Task ApproveAsync(
        TimesheetMonth month, Guid requestId, string fingerprint, bool acceptsOpenItems, CancellationToken cancellationToken);

    /// <summary>Onayı geri alır; çalışanlar bordrolarını artık görmez.</summary>
    /// <exception cref="NotFoundException">Bu ayın böyle bir onayı yok.</exception>
    /// <exception cref="ConflictException">Onay zaten geçersiz.</exception>
    Task WithdrawAsync(TimesheetMonth month, int payrollId, string reason, CancellationToken cancellationToken);
}

/// <summary>Kişinin bir ayı için yazılan girdiler ve müşavirin programındaki tutarlar.</summary>
/// <remarks>Ayın bordrosu onaylıyken yazılamaz: kaydedilmiş görünen değişiklik donmuş bordroya girmezdi.</remarks>
public interface IMonthlyPayStore
{
    /// <param name="version">Hiç yazılmamış kayıtta boş.</param>
    /// <exception cref="ConflictException">Kayıt bu arada değişmiş ya da ayın bordrosu onaylı.</exception>
    Task SaveEntryAsync(
        int employeeId, TimesheetMonth month, byte[]? version, MonthlyPayValues values, CancellationToken cancellationToken);

    /// <param name="version">Hiç yazılmamış kayıtta boş.</param>
    /// <param name="amounts">Yalnız bilinen kalemler; hepsi boşaltılabilir.</param>
    /// <exception cref="ConflictException">Kayıt bu arada değişmiş ya da ayın bordrosu onaylı.</exception>
    Task SaveExternalAsync(
        int employeeId, TimesheetMonth month, byte[]? version, IReadOnlyDictionary<StatementLine, decimal> amounts,
        CancellationToken cancellationToken);

    /// <summary>
    /// Dosyadan okunan satırları kişilerine yazar, eskilerinin yerine geçer. Okunamayan ya da kişisi bulunamayan satır atlanır. Satırda önceki
    /// ayların vergi matrahı da varsa ayın girdilerini doldurur; elle yazılana ve onaylı aydan gelene dokunmaz.
    /// </summary>
    /// <returns>Satırların sonucu, verilen sırayla.</returns>
    /// <exception cref="ConflictException">Ay kapalı değil ya da bordrosu onaylı.</exception>
    Task<IReadOnlyList<ExternalRowOutcome>> ImportExternalAsync(
        TimesheetMonth month, IReadOnlyList<ExternalRow> rows, CancellationToken cancellationToken);

    /// <summary>Kapanmış ayın kişileri, ada göre.</summary>
    /// <exception cref="ConflictException">Ay kapalı değil.</exception>
    Task<IReadOnlyList<TemplatePerson>> ListPeopleAsync(TimesheetMonth month, CancellationToken cancellationToken);
}

public sealed record TemplatePerson(int EmployeeId, string FirstName, string LastName)
{
    public override string ToString() => $"{nameof(TemplatePerson)} {EmployeeId}";
}

/// <summary>Dosyadaki bir kişi: ya TC'si ya da personel numarası ile adı vardır.</summary>
/// <param name="FullName">TC'nin yanında yazılıysa kişiyi bulmaz, yalnız denetler.</param>
public sealed record ExternalRow(int? EmployeeId, string? FullName, string? NationalId)
{
    public IReadOnlyDictionary<StatementLine, decimal> Amounts { get; init; } = new Dictionary<StatementLine, decimal>();

    /// <summary>Satır okunamadıysa nedeni. Yazılmaz, ama kişinin dosyada bir satırı daha olduğunu gösterir.</summary>
    public string? Problem { get; init; }

    public override string ToString() => nameof(ExternalRow);
}

/// <param name="EmployeeId">Yazıldıysa kişi.</param>
/// <param name="Problem">Yazılmadıysa nedeni.</param>
/// <param name="Warnings">Yazıldı, ama biri bakmalı.</param>
/// <param name="TaxBase">Satırdan bulunan önceki matrah; söylenecek bir şey yoksa boş.</param>
public sealed record ExternalRowOutcome(int? EmployeeId, string? Problem, IReadOnlyList<string> Warnings, ImportedTaxBase? TaxBase = null);

public enum TaxBaseImport
{
    /// <summary>İki matrah da ayın girdilerine yazıldı; aynı dosya önceden yazdıysa da böyledir.</summary>
    Filled,

    /// <summary>İstisna matrahı güvenle bulunamadı, hiçbiri yazılmadı. İkisini kişi yazar.</summary>
    NeedsEntry,

    /// <summary><see cref="NeedsEntry"/> gibi; üstelik önceki dosyadan dolmuş matrah da silindi.</summary>
    Removed,

    /// <summary>Elle yazılmış matrah başka; ona dokunulmadı.</summary>
    DiffersFromEntered,

    /// <summary>Önceki ayın onaylı bordrosundan gelen matrah başka; ona dokunulmadı.</summary>
    DiffersFromPayroll,
}

/// <summary>Dökümden çıkan, bu aydan önce birikmiş vergi matrahı ve ne yapıldığı.</summary>
/// <param name="TaxBase">Dökümdeki yıl içi matrah ile bu ayınkinin farkı.</param>
/// <param name="MinimumWageTaxBase">Ekipzen'in bulduğu istisna matrahı; dökümde yoktur. Yazılmadıysa çalışılan ay sayısına göre çıkan tutardır.</param>
/// <param name="Months">Yıl içinde burada, bu aydan önce çalışılan ay sayısı.</param>
/// <param name="Current">Dokunulmadıysa bugünkü matrah.</param>
/// <param name="Doubt">Yazılmadıysa nedeni.</param>
public sealed record ImportedTaxBase(
    int EmployeeId, string FirstName, string LastName, TaxBaseImport Result, decimal TaxBase, decimal? MinimumWageTaxBase, int Months,
    decimal? Current, TaxBaseDoubt? Doubt)
{
    public override string ToString() => $"{nameof(ImportedTaxBase)} {EmployeeId}";
}

public interface IPayrollSettingsStore
{
    /// <returns>En yenisi önce.</returns>
    Task<IReadOnlyList<PayrollSettingsDto>> ListAsync(CancellationToken cancellationToken);

    /// <param name="version">Yeni ayda boş.</param>
    /// <exception cref="ConflictException">Kayıt bu arada değişmiş.</exception>
    Task SaveAsync(
        DateOnly effectiveFrom, byte[]? version, MealPayment mealPayment, EmployerDiscount employerDiscount,
        CancellationToken cancellationToken);

    /// <exception cref="ConflictException">Kayıt bu arada değişmiş.</exception>
    Task DeleteAsync(DateOnly effectiveFrom, byte[] version, CancellationToken cancellationToken);
}
