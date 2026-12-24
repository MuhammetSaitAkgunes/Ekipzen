using Ekipzen.Application.Common;
using Ekipzen.Domain.Common;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Ekipzen.Tests.Integration.Firma;

/// <summary>Ürün tablosu gelene kadar firma verisinin yerini tutar; yalnız testte vardır.</summary>
public sealed class DenemeKaydi : ITenantScoped
{
    public const string TabloAc =
        "CREATE TABLE DenemeKaydi (Id int IDENTITY PRIMARY KEY, TenantId int NOT NULL, Ad nvarchar(50) NOT NULL)";

    public int Id { get; init; }

    public int TenantId { get; private set; }

    public required string Ad { get; init; }
}

/// <summary>Tabloyu üretim yapılandırmasından önce ekler; süzgeç testin değil bağlamın işidir.</summary>
public sealed class DenemeTablosuEkleyen(ModelCustomizerDependencies bagimliliklar) : ModelCustomizer(bagimliliklar)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        modelBuilder.Entity<DenemeKaydi>().ToTable("DenemeKaydi");
        base.Customize(modelBuilder, context);
    }
}

/// <summary>İleride yazılacak bir firma ucu gibi: yetkiye kendisi bakmaz, yalnız veriyi okur ve yazar.</summary>
[ApiController]
[Route("api/firmalar/{firmaId:int}/deneme")]
public sealed class DenemeController(TenantDbContext firma) : ControllerBase
{
    [HttpGet]
    public Task<List<string>> Listele() => firma.Set<DenemeKaydi>().Select(k => k.Ad).ToListAsync();

    [HttpPost]
    public async Task Ekle([FromBody] string ad)
    {
        firma.Add(new DenemeKaydi { Ad = ad });
        await firma.SaveChangesAsync();
    }

    [HttpGet("{kayit:int}")]
    [AllowAnonymous]
    public Task<string> YanlisliklaAcik(int kayit) =>
        firma.Set<DenemeKaydi>().Where(k => k.Id == kayit).Select(k => k.Ad).SingleAsync();
}

/// <summary>Adresinde firma numarası unutulmuş uç.</summary>
[ApiController]
[Route("api/deneme-numarasiz")]
public sealed class NumarasizDenemeController : ControllerBase
{
    [HttpGet]
    public Task<List<string>> Listele([FromServices] TenantDbContext firma) =>
        firma.Set<DenemeKaydi>().Select(k => k.Ad).ToListAsync();
}

/// <summary>İleride yazılacak, bütün yetkili firmaları okuyan bir ekran gibi.</summary>
[ApiController]
[Route("api/deneme-butun-firmalar")]
public sealed class ButunFirmalarDenemeController(IAccessibleCompanies firmalar) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<CompanyReading<List<string>>>> Listele(CancellationToken iptal) =>
        firmalar.ReadAsync<TenantDbContext, List<string>>(
            (firma, sure) => firma.Set<DenemeKaydi>().Select(k => k.Ad).ToListAsync(sure), iptal);

    [HttpGet("takilan/{firma:int}")]
    public Task<IReadOnlyList<CompanyReading<int>>> Takilan(int firma, CancellationToken iptal) =>
        firmalar.ReadAsync<ICurrentTenant, int>(
            async (secili, sure) =>
            {
                await Task.Delay(secili.Id == firma ? Timeout.InfiniteTimeSpan : TimeSpan.Zero, sure);
                return secili.Id;
            },
            iptal);

    [HttpGet("hatali")]
    public Task<IReadOnlyList<CompanyReading<int>>> Hatali(CancellationToken iptal) =>
        firmalar.ReadAsync<TenantDbContext, int>((_, _) => throw new InvalidOperationException("Kod hatası."), iptal);
}
