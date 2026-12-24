using System.Reflection;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ekipzen.Tests.Integration.Firma;

/// <summary>
/// Uygulamanın ileride yayımlanacak bir sürümü: üretimin migration'larına yalnız testte var olanları
/// ekler. Migration'ları seçen, sıralayan ve uygulayan yine üretim kodudur.
/// </summary>
public abstract class DenemeSurumu(params Type[] eklenenler) : IMigrationsAssembly
{
    public Assembly Assembly => typeof(TenantDbContext).Assembly;

    public ModelSnapshot? ModelSnapshot => null;

    public IReadOnlyDictionary<string, TypeInfo> Migrations { get; } = new SortedDictionary<string, TypeInfo>(
        typeof(TenantDbContext).Assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<DbContextAttribute>()?.ContextType == typeof(TenantDbContext)
                && t.IsAssignableTo(typeof(Migration)))
            .Concat(eklenenler)
            .ToDictionary(t => t.GetCustomAttribute<MigrationAttribute>()!.Id, t => t.GetTypeInfo()));

    public string? FindMigrationId(string nameOrId) => Migrations.Keys.SingleOrDefault(id => id == nameOrId);

    public Migration CreateMigration(TypeInfo migrationClass, string activeProvider)
    {
        var migration = (Migration)Activator.CreateInstance(migrationClass.AsType())!;
        migration.ActiveProvider = activeProvider;
        return migration;
    }
}

public sealed class TabloluSurum() : DenemeSurumu(typeof(DenemeTablosu));

public sealed class NotluSurum() : DenemeSurumu(typeof(DenemeTablosu), typeof(NotSutunu));

/// <summary><see cref="NotluSurum"/> ile aynı yere varacaktı; ikinci migration'ı veriye takılıyor.</summary>
public sealed class HataliSurum() : DenemeSurumu(typeof(DenemeTablosu), typeof(TekrarEdenAdaTakilan));

[Migration(Id)]
public sealed class DenemeTablosu : Migration
{
    public const string Id = "29990101000000_DenemeTablosu";

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(DenemeKaydi.TabloAc);
}

[Migration(Id)]
public sealed class NotSutunu : Migration
{
    public const string Id = "29990102000000_NotSutunu";

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.AddColumn<string>(
        "Aciklama", "DenemeKaydi", "nvarchar(50)", nullable: false, defaultValue: "yok");
}

[Migration("29990102000000_TekrarEdenAdaTakilan")]
public sealed class TekrarEdenAdaTakilan : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE TABLE YarimKalan (Id int NOT NULL)");
        migrationBuilder.CreateIndex("IX_DenemeKaydi_Ad", "DenemeKaydi", "Ad", unique: true);
    }
}
