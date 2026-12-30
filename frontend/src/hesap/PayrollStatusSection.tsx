import { useEmployeeCodes } from "../api/employees";
import type { LeaveOwner } from "../api/leaves";
import { deletePayrollStatus, savePayrollStatus, usePayrollStatuses, type PayrollStatus } from "../api/pay";
import { nameCode } from "../personel/fields";
import { Button } from "../ui/Button";
import { Loaded } from "../ui/Loaded";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { describeStatus } from "./labels";
import { PayrollStatusForm } from "./PayrollStatusForm";
import { TermList } from "./TermList";
import { useTermEditor } from "./useTermEditor";

const TITLE = "Sigorta ve vergi durumu";

/** Bordroyu değiştiren, aydan aya farklı olabilen durum: emeklilik, teşvik, engellilik indirimi, asgari ücret istisnası. */
export function PayrollStatusSection({ owner }: { owner: LeaveOwner }) {
  const statuses = usePayrollStatuses(owner);
  const codes = useEmployeeCodes(owner.companyId);
  const editor = useTermEditor<PayrollStatus>(owner.companyId);

  if (editor.isOpen) {
    const { initial } = editor;
    return (
      <Section title={initial ? "Durumu düzelt" : "Durum ekle"}>
        <PayrollStatusForm
          initial={initial}
          written={statuses.data ?? { rehires: [], statuses: [] }}
          codes={codes}
          save={async (effectiveFrom, values) => {
            await savePayrollStatus(owner, effectiveFrom, initial?.version ?? null, values);
            await editor.close("Durum kaydedildi.");
          }}
          onLeave={() => void editor.close()}
        />
      </Section>
    );
  }

  const nameIncentive = (value: string) => {
    const listed = codes.data?.incentives.find(({ code }) => code === value);
    return listed ? nameCode(listed) : value;
  };

  return (
    <Section title={TITLE} actions={statuses.data && <Button variant="soft" icon="plus" onClick={() => editor.open("new")}>Durum ekle</Button>}>
      {editor.message && <Notice role="status"><p>{editor.message}</p></Notice>}
      <Loaded query={statuses}>
        {({ statuses: list }) => (list.length === 0
          ? <p>Henüz girilmedi. Emeklilik, prim teşviki ve engellilik indirimi bordroyu değiştirir; bilinenleri yazın.</p>
          : (
            <TermList
              terms={list}
              question="Bu durum silinsin mi? Geçerli olduğu aylar bir önceki duruma döner."
              describe={({ values }) => (values ? describeStatus(values, nameIncentive) : "Kayıt okunamıyor. Düzelt'e basıp yeniden yazın.")}
              onEdit={editor.open}
              remove={async (status) => {
                await deletePayrollStatus(owner, status);
                await editor.close("Durum silindi.");
              }}
            />
          ))}
      </Loaded>
    </Section>
  );
}
