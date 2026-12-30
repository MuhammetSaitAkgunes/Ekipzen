namespace Ekipzen.Application.Common.Exceptions;

/// <summary>Hata yanıtının <c>code</c> alanı. Arayüz ekranı buna göre seçer; metinler değişebilir, bunlar değişmez.</summary>
public static class ErrorCodes
{
    /// <summary>Parola doğru, istek doğrulama koduyla yeniden gönderilmeli.</summary>
    public const string TwoFactorRequired = "two_factor_required";

    /// <summary>Parola doğru, doğrulama kodu kabul edilmedi.</summary>
    public const string TwoFactorInvalid = "two_factor_invalid";

    /// <summary>Oturum var ama iki adımlı giriş kurulmamış.</summary>
    public const string TwoFactorSetupRequired = "two_factor_setup_required";

    /// <summary>Bu işi yalnız firmanın yetkilisi yapabilir.</summary>
    public const string CompanyAdminRequired = "company_admin_required";

    /// <summary>Bu TC kimlik numarasıyla kayıtlı bir personel var.</summary>
    public const string NationalIdInUse = "national_id_in_use";

    /// <summary>Aynı form daha önce kaydedilmiş, bu gönderimin içeriği ise farklı.</summary>
    public const string AlreadySubmitted = "already_submitted";

    /// <summary>Kayıt, form açıldıktan sonra başkası tarafından değiştirilmiş.</summary>
    public const string RecordChanged = "record_changed";

    /// <summary>Bu icra dosyası bu personelde kayıtlı.</summary>
    public const string GarnishmentExists = "garnishment_exists";

    /// <summary>Düzeltme biten çalışma dönemini değiştirir ya da siler; kişi bunun düzeltme olduğunu ayrıca onaylamalı.</summary>
    public const string ErasesFinishedEmployment = "erases_finished_employment";

    /// <summary>Aynı günlerde başka bir izin var.</summary>
    public const string LeaveOverlaps = "leave_overlaps";

    /// <summary>Yıllık izin bakiyesi yetmiyor; kişi avans izin verdiğini ayrıca onaylamalı.</summary>
    public const string LeaveBalanceShort = "leave_balance_short";

    /// <summary>Tarih düzeltmesi, girilmiş bir izni ya da izin hareketini çalışma döneminin dışında bırakır.</summary>
    public const string LeavesOutsideEmployment = "leaves_outside_employment";

    /// <summary>Aynı günde bu kayıtla bağdaşmayan başka bir puantaj kaydı var.</summary>
    public const string TimesheetEntryOverlaps = "timesheet_entry_overlaps";

    /// <summary>Değişiklik, kapatılmış bir ayı değiştirirdi. Önce ay gerekçeyle yeniden açılmalı.</summary>
    public const string MonthClosed = "month_closed";

    /// <summary>İş yalnız kapanmış aydan yapılır; ay hiç kapatılmamış ya da yeniden açılmış.</summary>
    public const string MonthNotClosed = "month_not_closed";

    /// <summary>Kapanışı engelleyen kayıtlar var; kontrol listesi onları gösterir.</summary>
    public const string ClosingBlocked = "closing_blocked";

    /// <summary>Kapanan ayın donmuş kaydı bu firmanın anahtarlarıyla açılamıyor.</summary>
    public const string ClosedMonthUnreadable = "closed_month_unreadable";

    /// <summary>Bu işi yalnız müşavir yapabilir.</summary>
    public const string AdvisorRequired = "advisor_required";

    /// <summary>Ayın bordrosu onaylı; değişiklikten önce müşavir onayını geri almalı.</summary>
    public const string PayrollApproved = "payroll_approved";

    /// <summary>Bordroda onaylanacak bir hesap yok.</summary>
    public const string PayrollNotCalculated = "payroll_not_calculated";

    /// <summary>Hesaplanamayan, karşılaştırılmamış, farklı çıkan ya da önceki ayların eski haline dayanan kişiler var; müşavir bunu bilerek onayladığını ayrıca söylemeli.</summary>
    public const string PayrollHasOpenItems = "payroll_has_open_items";

    /// <summary>Bordronun şifreli bir kaydı bu firmanın anahtarlarıyla açılamıyor.</summary>
    public const string PayrollUnreadable = "payroll_unreadable";

    /// <summary>Belgenin saklama süresi dolmadı ya da kişi yeniden çalışıyor; silinemez.</summary>
    public const string RetentionNotOver = "retention_not_over";
}
