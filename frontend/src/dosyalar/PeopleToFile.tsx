import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Link } from "react-router";
import { downloadsKey, type FilePerson } from "../api/payrollFiles";
import { paths } from "../paths";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { FormError, useSubmit } from "../ui/form";
import { Notice } from "../ui/Notice";
import { saveFile } from "../ui/saveFile";

const keyOf = ({ employeeId, hireDate }: FilePerson) => `${employeeId} ${hireDate}`;
/** Herkeste aynı olan notlar; satır satır yinelenince ötekiler arada kaybolur. */
const sharedNotes = (people: FilePerson[]) =>
  (people.length > 1 ? people[0]!.notes.filter((note) => people.every(({ notes }) => notes.includes(note))) : []);

const isReady = ({ missing }: FilePerson) => missing.length === 0;

/** Kişinin elle değiştirdiği seçimler; ötekiler sunucunun önerdiği gibidir. */
type Choices = Record<string, boolean>;

/**
 * @property file Düğmede ve tabloda görünen ad, ör. "Personel dosyası".
 * @property download Seçilenlerin dosyasını indirir.
 * @property reload İndirme reddedilince listeyi yeniden okur.
 */
type Props = {
  companyId: number; file: string; people: FilePerson[]; download: (chosen: FilePerson[]) => Promise<File>; reload: () => Promise<unknown>;
};

/** Dosyaya girecek kişiler ve indirme. Eksiği olan kişi seçilemez: dosyaya sessizce boş alan yazılmaz. */
export function PeopleToFile({ companyId, file, people, download, reload }: Props) {
  const [choices, setChoices] = useState<Choices>({});
  const queryClient = useQueryClient();
  const isChosen = (person: FilePerson) => isReady(person) && (choices[keyOf(person)] ?? person.preselected);
  const ready = people.filter(isReady);
  const shared = sharedNotes(people);
  const chosen = ready.filter(isChosen);
  const allChosen = ready.length > 0 && chosen.length === ready.length;

  const submission = useSubmit(async () => {
    try {
      const content = await download(chosen);
      saveFile(content, content.name);
    } catch (error) {
      await reload();
      throw error;
    }
    await queryClient.invalidateQueries({ queryKey: downloadsKey(companyId) });
  });

  return (
    <>
      {ready.length < people.length && (
        <Notice tone="warning" role="status"><p>Eksik bilgisi olan {people.length - ready.length} kişi seçilemez. Eksiği personel kartında tamamlayıp bu sayfaya dönün.</p></Notice>
      )}
      {shared.map((note) => <p key={note} className="ez-meta">Herkeste: {note}</p>)}
      <label className="ez-check">
        <input
          type="checkbox"
          checked={allChosen}
          disabled={ready.length === 0}
          onChange={() => setChoices(Object.fromEntries(ready.map((person) => [keyOf(person), !allChosen])))}
        />
        Hepsi
      </label>
      <div className="ez-table-wrap">
        <table className="ez-table ez-table--stack ez-table--top">
          <caption className="ez-sr">{file}</caption>
          <thead>
            <tr>
              <th scope="col">Ad soyad</th>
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
                notes={person.notes.filter((note) => !shared.includes(note))}
                chosen={isChosen(person)}
                onChoose={(next) => setChoices({ ...choices, [keyOf(person)]: next })}
              />
            ))}
          </tbody>
        </table>
      </div>
      <FormError error={submission.error} />
      <div className="ez-actions">
        <Button icon="download" disabled={submission.busy || chosen.length === 0} onClick={() => void submission.submit()}>
          {submission.busy ? "Hazırlanıyor…" : `${file}nı indir (${chosen.length} satır)`}
        </Button>
      </div>
    </>
  );
}

type RowProps = { companyId: number; person: FilePerson; notes: string[]; chosen: boolean; onChoose: (chosen: boolean) => void };

const Row = ({ companyId, person, notes, chosen, onChoose }: RowProps) => (
  <tr>
    <td>
      <label className="ez-check">
        <input type="checkbox" checked={chosen} disabled={!isReady(person)} onChange={(event) => onChoose(event.target.checked)} />
        {person.firstName} {person.lastName}
      </label>
    </td>
    <td data-label="Çalışma dönemi">{formatDate(person.hireDate)}{person.terminationDate ? ` ile ${formatDate(person.terminationDate)} arası` : " tarihinden beri"}</td>
    <td>
      {isReady(person)
        ? <Badge tone="success">Hazır</Badge>
        : (
          <>
            <Badge tone="danger">Eksik</Badge> {person.missing.join(", ")}
            <div><Link to={paths.employee(companyId, person.employeeId)}>Personel kartını aç</Link></div>
          </>
        )}
      {notes.map((note) => <p key={note} className="ez-meta">{note}</p>)}
    </td>
  </tr>
);
