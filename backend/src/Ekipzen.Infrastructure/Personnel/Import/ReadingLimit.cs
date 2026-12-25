using System.Diagnostics;
using Ekipzen.Application.Features.Personnel.Import;

namespace Ekipzen.Infrastructure.Personnel.Import;

/// <summary>Okumanın süresi ve kişinin vazgeçmesi. Paket ikisini de tanımaz, bu yüzden okurken biz bakarız.</summary>
internal sealed class ReadingLimit(TimeSpan longest, CancellationToken cancellationToken)
{
    private readonly long _started = Stopwatch.GetTimestamp();

    public void Check()
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Stopwatch.GetElapsedTime(_started) > longest)
        {
            throw ImportFileRules.Rejected(
                "Dosyayı okumak çok uzun sürdü. Yalnız personel listesini yeni bir dosyaya kopyalayıp onu seçin.");
        }
    }
}

/// <summary>Paketin kendi iç döngülerinde de sınıra bakılmasını sağlar: dosyadan her okuyuşu buradan geçer.</summary>
internal sealed class LimitedStream(byte[] content, ReadingLimit limit) : MemoryStream(content, writable: false)
{
    public override int Read(byte[] buffer, int offset, int count)
    {
        limit.Check();
        return base.Read(buffer, offset, count);
    }

    public override int Read(Span<byte> buffer)
    {
        limit.Check();
        return base.Read(buffer);
    }
}
