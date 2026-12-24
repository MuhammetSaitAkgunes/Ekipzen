namespace Ekipzen.Application.Common;

/// <summary>İşlemin yapıldığı firma. Oturumdan okunmaz; adresteki firma numarasıyla seçilir.</summary>
public interface ICurrentTenant
{
    /// <summary>Firma seçilmemişse <see cref="InvalidOperationException"/> fırlatır.</summary>
    int Id { get; }
}
