using System.Text.Json;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Pay;

internal sealed class PayRuleConfiguration : IEntityTypeConfiguration<PayRule>
{
    public void Configure(EntityTypeBuilder<PayRule> rule)
    {
        rule.ToTable("PayRules", table => table.HasCheckConstraint(
            "CK_PayRules_Month", "[EmployeeId] IS NOT NULL OR DAY([EffectiveFrom]) = 1"));
        rule.Property(r => r.CreatedByUserId).HasMaxLength(450);
        rule.Property(r => r.UpdatedByUserId).HasMaxLength(450);
        rule.Property(r => r.Version).IsRowVersion();

        // Kalemler hep birlikte okunur ve yazılır; kuralın satırında durunca sürümü onları da korur.
        rule.Property(r => r.Values).HasMaxLength(1000).HasConversion(
            values => JsonSerializer.Serialize(values, JsonSerializerOptions.Default),
            text => JsonSerializer.Deserialize<Dictionary<PayItem, decimal>>(text, JsonSerializerOptions.Default)!,
            new ValueComparer<IReadOnlyDictionary<PayItem, decimal>>(
                (one, other) => ReferenceEquals(one, other), values => values.Count));
        rule.HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        // Süzgeç kaldırılır: EF boş değerleri dışarıda bırakırdı, oysa firmanın kuralı da her ayda tektir.
        rule.HasIndex(r => new { r.TenantId, r.EmployeeId, r.EffectiveFrom }).IsUnique().HasFilter(null);
    }
}
