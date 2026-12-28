import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Link } from "react-router";
import { downloadEmployeeFile, downloadsKey, useFilePeople, type FilePerson } from "../api/payrollFiles";
import type { Month } from "../api/timesheets";
import { paths } from "../paths";
import { MonthLoaded } from "../puantaj/MonthLoaded";
import { formatMonth } from "../puantaj/month";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { FormError, useSubmit } from "../ui/form";
import { saveFile } from "../ui/saveFile";
import { Section } from "../ui/Section";

type Props = { companyId: number; format: string; month: Month };

/** Personel kartlarının dosyası. Eksiği olan kişi seçilemez: dosyaya sessizce boş alan yazılmaz. */
export function EmployeeFileSection({ companyId, format, month }: Props) {
  const people = useFilePeople(companyId, format, month);
  return (
    <Section title="Personel dosyası">
      <MonthLoaded query={people}>
        {(items) => (items.length === 0
          ? <p className="ez-hint" role="status">{formatMonth(month)} içinde çalışan personel yok.</p>
          : <People companyId={companyId} format={format} month={month} people={items} reload={people.refetch} />)}
      </MonthLoaded>
    </Section>
  );
}

const keyOf = ({ employeeId, hireDate }: FilePerson) => `${employeeId} ${hireDate}`;
const isReady = ({ missing }: FilePerson) => missing.length === 0;

/** Kişinin elle seçmediği satır, ayda işe girdiyse seçilidir. */
type Choices = Record<string, boolean>;

function People({ companyId, format, month, people, reload }: Props & { people: FilePerson[]; reload: () => Promise<unknown> }) {
  const [choices, setChoices] = useState<Choices>({});
  const queryClient = useQueryClient();
  const isChosen = (person: FilePerson) => isReady(person) && (choices[keyOf(person)] ?? person.startsInMonth);
  const ready = people.filter(isReady);
  const chosen = ready.filter(isChosen);
  const allChosen = ready.length > 0 && chosen.length === ready.length;

  const download = useSubmit(async () => {
    try {
      const file = await downloadEmployeeFile(companyId, format, month, chosen);
      saveFile(file, file.name);
    } catch (error) {
      await reload();
      throw error;
    }
    await queryClient.invalidateQueries({ queryKey: downloadsKey(companyId) });
  });

  return (
    <>
      <p className="ez-hint">{formatMonth(month)} içinde işe girenler seçili gelir. Ücret ve sigorta durumu bu ayınkidir.</p>
      {ready.length < people.length && (
        <p role="status">Eksik bilgisi olan {people.length - ready.length} kişi seçilemez. Eksiği personel kartında tamamlayıp bu sayfaya dönün.</p>
      )}
      <div className="ez-table-wrap">
        <table className="ez-table ez-table--top">
          <caption className="ez-sr">{formatMonth(month)} personeli</caption>
          <thead>
            <tr>
              <th scope="col">
                <label className="ez-check">
                  <input
                    type="checkbox"
                    checked={allChosen}
                    disabled={ready.length === 0}
                    onChange={() => setChoices(Object.fromEntries(ready.map((person) => [keyOf(person), !allChosen])))}
                  />
                  Hepsi
                </label>
              </th>
              <th scope="col">Çalışma dönemi</th>
              <th scope="col">Durum</th>
            </tr>
          </thead>
          <tbody>
            {people.map((person) => (
              <Row
                key={keyOf(person)}
                companyId={companyId}
                person={person}
                chosen={isChosen(person)}
                onChoose={(next) => setChoices({ ...choices, [keyOf(person)]: next })}
              />
            ))}
          </tbody>
        </table>
      </div>
      <FormError error={download.error} />
      <div className="ez-actions">
        <Button disabled={download.busy || chosen.length === 0} onClick={() => void download.submit()}>
          {download.busy ? "Hazırlanıyor…" : `Personel dosyasını indir (${chosen.length} kişi)`}
        </Button>
      </div>
    </>
  );
}

type RowProps = { companyId: number; person: FilePerson; chosen: boolean; onChoose: (chosen: boolean) => void };

const Row = ({ companyId, person, chosen, onChoose }: RowProps) => (
  <tr>
    <td>
      <label className="ez-check">
        <input type="checkbox" checked={chosen} disabled={!isReady(person)} onChange={(event) => onChoose(event.target.checked)} />
        {person.firstName} {person.lastName}
      </label>
    </td>
    <td>{formatDate(person.hireDate)}{person.terminationDate ? ` ile ${formatDate(person.terminationDate)} arası` : " tarihinden beri"}</td>
    <td>
      {isReady(person)
        ? <Badge tone="success">Hazır</Badge>
        : (
          <>
            <Badge tone="danger">Eksik</Badge> {person.missing.join(", ")}
            <div><Link to={paths.employee(companyId, person.employeeId)}>Personel kartını aç</Link></div>
          </>
        )}
      {person.notes.map((note) => <p key={note} className="ez-hint">{note}</p>)}
    </td>
  </tr>
);
