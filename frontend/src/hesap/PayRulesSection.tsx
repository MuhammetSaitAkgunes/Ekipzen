import { deletePayRule, savePayRule, usePayItems, usePayRules, type AppliedRate, type PayItemInfo, type PayRule, type RuleOwner } from "../api/pay";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { Loaded } from "../ui/Loaded";
import { Section } from "../ui/Section";
import { describeLaw, formatRate, payItems, sources } from "./labels";
import { PayRuleForm } from "./PayRuleForm";
import { TermList } from "./TermList";
import { useTermEditor } from "./useTermEditor";

/** Firmanın ya da bir personelin hesap kuralları ve bu ay geçerli değerler. */
export function PayRulesSection({ owner, title }: { owner: RuleOwner; title: string }) {
  const items = usePayItems(owner.companyId);
  const rules = usePayRules(owner);
  const editor = useTermEditor<PayRule>(owner.companyId);
  const above = owner.employeeId === undefined ? "kanundaki değerlere" : "firmanın değerlerine";

  if (editor.isOpen && items.data && rules.data) {
    const { initial } = editor;
    return (
      <Section title={initial ? "Hesap kuralını düzelt" : "Hesap kuralı ekle"}>
        <PayRuleForm
          items={items.data}
          initial={initial}
          previous={rules.data.rules.find(({ isCurrent }) => isCurrent)}
          above={above}
          save={async (effectiveFrom, values) => {
            await savePayRule(owner, effectiveFrom, initial?.version ?? null, values);
            await editor.close("Hesap kuralı kaydedildi.");
          }}
          onLeave={() => void editor.close()}
        />
      </Section>
    );
  }

  return (
    <Section title={title} actions={items.data && rules.data && <Button variant="secondary" onClick={() => editor.open("new")}>Hesap kuralı ekle</Button>}>
      {editor.message && <p className="ez-notice" role="status">{editor.message}</p>}
      <Loaded query={items}>
        {(laws) => (
          <Loaded query={rules}>
            {({ applied, rules: written }) => (
              <>
                <Applied applied={applied} items={laws} />
                <TermList
                  terms={written}
                  question={`Bu kural silinsin mi? Geçerli olduğu aylar bir önceki kurala, o da yoksa ${above} döner.`}
                  describe={({ values }) => values.map((value) => `${payItems[value.item].name}: ${formatRate(value)}`).join(". ") || `Kendi değeri yok, ${above} dönüldü.`}
                  onEdit={editor.open}
                  remove={async (rule) => {
                    await deletePayRule(owner, rule);
                    await editor.close("Hesap kuralı silindi.");
                  }}
                />
              </>
            )}
          </Loaded>
        )}
      </Loaded>
    </Section>
  );
}

/** Bu ay geçerli değerler: kişinin kuralı firmanınkinin, o da kanunun yerine geçer. */
function Applied({ applied, items }: { applied: AppliedRate[]; items: PayItemInfo[] }) {
  return (
    <div className="ez-table-wrap">
      <table className="ez-table ez-table--stack">
        <caption className="ez-hint">Bu ay geçerli değerler</caption>
        <thead><tr><th scope="col">Kalem</th><th scope="col">Değer</th><th scope="col">Kaynağı</th><th scope="col">Kanundaki sınır</th></tr></thead>
        <tbody>
          {items.map((info) => {
            const rate = applied.find(({ item }) => item === info.item);
            return (
              <tr key={info.item}>
                <td>{payItems[info.item].name}</td>
                <td>{rate ? formatRate(rate) : "Yazılmadı"}</td>
                <td data-label="Kaynağı">{rate ? <Badge tone={rate.source === "Law" ? "neutral" : "success"}>{sources[rate.source]}</Badge> : "Yok"}</td>
                <td>{describeLaw(info) || "Kanunda yok."} {info.sources.map(({ title, url }) => <a key={url} href={url} target="_blank" rel="noreferrer">{title}</a>)}</td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
