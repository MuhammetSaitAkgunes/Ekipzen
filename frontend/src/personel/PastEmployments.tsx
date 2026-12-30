import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import {
  correctPastReason, reloadEmployee, rememberEmployee, useEmployeeCodes, type Employee, type PastEmployment,
} from "../api/employees";
import { useFocusedForm } from "../izin/useFocusedForm";
import { Button } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { Item } from "../ui/Item";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { Section } from "../ui/Section";
import { CardFields } from "./CardFields";
import { CodeSelect } from "./CodeSelect";
import { fieldsNamed } from "./fields";

const jobFields = fieldsNamed(["terminationReason", "jobTitle", "department", "occupationCode", "contractType", "workType"]);

/** Biten çalışma dönemleri. Yalnız ayrılış nedeni düzeltilir; süren dönem kartın "İş" bölümündedir. */
export const PastEmployments = ({ companyId, employee }: { companyId: number; employee: Employee }) => (
  <Section title="Önceki çalışma dönemleri" flush>
    <ul className="ez-items">
      {employee.pastEmployments.map((employment) => (
        <Period key={employment.id} companyId={companyId} employee={employee} employment={employment} />
      ))}
    </ul>
  </Section>
);

type PeriodProps = { companyId: number; employee: Employee; employment: PastEmployment };

function Period({ companyId, employee, employment }: PeriodProps) {
  const [opened, setOpened] = useState<Employee>();
  const dates = `${formatDate(employment.hireDate)} - ${formatDate(employment.terminationDate)}`;
  const written = jobFields.filter(({ name }) => name === "terminationReason" || employment[name as keyof PastEmployment]);
  return (
    <Item
      icon="calendar"
      title={dates}
      actions={!opened && <Button variant="quiet" icon="edit" aria-label={`Ayrılış nedenini düzelt: ${dates}`} onClick={() => setOpened(employee)}>Ayrılış nedenini düzelt</Button>}
    >
      <CardFields companyId={companyId} fields={written} card={employment} />
      {opened && <ReasonForm companyId={companyId} opened={opened} employment={employment} onLeave={() => setOpened(undefined)} />}
    </Item>
  );
}

/** @property opened Form açılırken okunan kart; arkada tazelenen kartın sürümü, başkasının değişikliğini görmeden ezdirirdi. */
type ReasonProps = { companyId: number; opened: Employee; employment: PastEmployment; onLeave: () => void };

function ReasonForm({ companyId, opened, employment, onLeave }: ReasonProps) {
  const queryClient = useQueryClient();
  const codes = useEmployeeCodes(companyId);
  const [reason, setReason] = useState(employment.terminationReason ?? "");
  const { busy, error, submit } = useSubmit(async () => {
    rememberEmployee(queryClient, companyId, await correctPastReason(companyId, opened, employment.id, reason || null));
    onLeave();
  });
  const form = useFocusedForm(error);
  const leave = async () => {
    if (error?.status === 409) await reloadEmployee(queryClient, companyId, opened.id);
    onLeave();
  };

  return (
    <form ref={form} className="ez-panel" onSubmit={submit}>
      <CodeSelect
        label="Yeni SGK ayrılış nedeni"
        value={reason}
        query={codes}
        list="terminationReasons"
        hint="Dönemin tarihleri ve iş bilgileri değişmez. SGK'ya bildirilen neden buradan değişmez."
        error={fieldError(error, "TerminationReason")}
        onChange={setReason}
      />
      <FormError error={error} shown={["TerminationReason"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="quiet" onClick={() => void leave()}>{error?.status === 409 ? "Güncel karta dön" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}
