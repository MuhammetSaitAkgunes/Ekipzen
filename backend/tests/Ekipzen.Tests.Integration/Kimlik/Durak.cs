using System.Data.Common;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Platform;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Ekipzen.Tests.Integration.Kimlik;

/// <summary>İlk geleni bırakılana kadar bekletir, sonrakilere karışmaz.</summary>
internal sealed class Durak
{
    private static readonly TimeSpan EnUzun = TimeSpan.FromSeconds(30);
    private readonly TaskCompletionSource _varildi = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _birakildi = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task VarildiAsync() => _varildi.Task.WaitAsync(EnUzun);

    public void Birak() => _birakildi.TrySetResult();

    public Task BekleAsync() => _varildi.TrySetResult() ? _birakildi.Task.WaitAsync(EnUzun) : Task.CompletedTask;
}

internal sealed class BekletenHasher(Durak durak) : PasswordHasher<PlatformUser>
{
    public override PasswordVerificationResult VerifyHashedPassword(
        PlatformUser user, string hashedPassword, string providedPassword)
    {
        var sonuc = base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        durak.BekleAsync().GetAwaiter().GetResult();
        return sonuc;
    }
}

internal sealed class YeniOturumKaydiniBekleten(Durak durak) : DbCommandInterceptor
{
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("INSERT INTO [RefreshTokens]", StringComparison.Ordinal))
        {
            await durak.BekleAsync();
        }

        return result;
    }
}

/// <summary>İsteği, kişiyi okuduktan sonra ve satırını kilitlemeden hemen önce bekletir.</summary>
internal sealed class KisiKilidiniBekleten(Durak durak) : DbCommandInterceptor
{
    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("WITH (UPDLOCK)", StringComparison.Ordinal))
        {
            await durak.BekleAsync();
        }

        return result;
    }
}

/// <summary>Belli sıradaki okumayı, sunucunun reddedeceği bir sorguyla değiştirir.</summary>
internal sealed class SiradakiOkumayiBozan(int sira) : DbCommandInterceptor
{
    private int _okuma;

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (Interlocked.Increment(ref _okuma) == sira)
        {
            command.CommandText = "THROW 50000, N'Platform veritabanı hatası.', 1;";
        }

        return ValueTask.FromResult(result);
    }
}

/// <summary>Platform veritabanındaki belli sıradaki okumayı bekletir.</summary>
internal sealed class SiradakiOkumayiBekleten(Durak durak, int sira) : DbCommandInterceptor
{
    private int _okuma;

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (Interlocked.Increment(ref _okuma) == sira)
        {
            await durak.BekleAsync();
        }

        return result;
    }
}

/// <summary>Metninde belli bir parça geçen ilk komutu, çalışmadan hemen önce bekletir.</summary>
internal sealed class KomutuBekleten(Durak durak, string parca) : DbCommandInterceptor
{
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        await BekleAsync(command);
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        await BekleAsync(command);
        return result;
    }

    private Task BekleAsync(DbCommand command) =>
        command.CommandText.Contains(parca, StringComparison.Ordinal) ? durak.BekleAsync() : Task.CompletedTask;
}

/// <summary>Metninde belli bir parça geçen ilk <paramref name="kez"/> komutun yerine verilen SQL'i çalıştırır.</summary>
internal sealed class KomutuDegistiren(string parca, string sql, int kez = int.MaxValue) : DbCommandInterceptor
{
    private int _kalan = kez;

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Degistir(command);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Degistir(command);
        return ValueTask.FromResult(result);
    }

    private void Degistir(DbCommand command)
    {
        if (command.CommandText.Contains(parca, StringComparison.Ordinal) && Interlocked.Decrement(ref _kalan) >= 0)
        {
            command.CommandText = sql;
        }
    }
}

/// <summary>Komutun yazdığı kalıcı olur, hemen ardından sunucu bağlantıyı keser.</summary>
internal sealed class YazdiktanSonraKoparan(string parca) : DbCommandInterceptor
{
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains(parca, StringComparison.Ordinal))
        {
            command.CommandText += "\nRAISERROR(N'Bağlantı kesildi.', 20, 1) WITH LOG;";
        }

        return ValueTask.FromResult(result);
    }
}

/// <summary>Personele yazılan kalıcı olur, sonucu uygulamaya ulaşmadan bağlantı kopar.</summary>
internal sealed class KaydettiktenSonraKoparan : DbTransactionInterceptor
{
    public override async Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (eventData.Context!.ChangeTracker.Entries<Employee>().Any())
        {
            await using var kes = eventData.Context.Database.GetDbConnection().CreateCommand();
            kes.CommandText = "RAISERROR(N'Bağlantı kesildi.', 20, 1) WITH LOG;";
            await kes.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
