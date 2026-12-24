using System.Data.Common;
using Ekipzen.Infrastructure.Platform;
using Microsoft.AspNetCore.Identity;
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
