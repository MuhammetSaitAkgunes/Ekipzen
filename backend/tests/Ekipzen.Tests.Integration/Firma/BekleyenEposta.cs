using Ekipzen.Application.Common.Email;

namespace Ekipzen.Tests.Integration.Firma;

/// <summary>Araya ikinci bir istek sokabilmek için ilk isteği davet anında bekletir.</summary>
internal sealed class BekleyenEposta : IEmailSender
{
    public TaskCompletionSource Geldi { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Birak { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        Geldi.TrySetResult();
        return Birak.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
    }
}
