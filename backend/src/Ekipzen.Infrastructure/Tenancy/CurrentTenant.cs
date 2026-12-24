using Ekipzen.Application.Common;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Kapsamın firması. Bir kez seçilir ve değişmez: seçim sonradan değişebilseydi daha önce açılmış
/// bir bağlam eski firmanın veritabanına yazmayı sürdürürdü.
/// </summary>
public sealed class CurrentTenant : ICurrentTenant
{
    private (int Id, string ConnectionString)? _selected;

    public int Id => Selected.Id;

    public string ConnectionString => Selected.ConnectionString;

    private (int Id, string ConnectionString) Selected =>
        _selected ?? throw new InvalidOperationException("Firma seçilmeden firma verisine erişilemez.");

    public void Select(int tenantId, string connectionString)
    {
        if (_selected is not null)
        {
            throw new InvalidOperationException("Bu kapsamda firma zaten seçilmiş; başka firma için yeni kapsam açın.");
        }

        _selected = (tenantId, connectionString);
    }
}
