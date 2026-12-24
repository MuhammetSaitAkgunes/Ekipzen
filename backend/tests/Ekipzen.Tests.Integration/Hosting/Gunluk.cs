using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;

namespace Ekipzen.Tests.Integration.Hosting;

/// <summary>Uygulamanın yazdığı günlüğü testin okuması için bellekte tutar.</summary>
internal sealed class Gunluk : ILogEventSink
{
    public ConcurrentQueue<LogEvent> Olaylar { get; } = new();

    public void Emit(LogEvent logEvent) => Olaylar.Enqueue(logEvent);

    public int IstekKodu(string yol) => Olaylar
        .Where(o => o.Properties.TryGetValue("RequestPath", out var p) && p.ToString() == $"\"{yol}\"")
        .Where(o => o.Properties.ContainsKey("Elapsed"))
        .Select(o => (int)((ScalarValue)o.Properties["StatusCode"]).Value!)
        .Single();
}
