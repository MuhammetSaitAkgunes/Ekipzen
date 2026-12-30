import { useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { Link } from "react-router";
import { ApiError } from "../api/client";
import type { DocumentCategory } from "../api/documents";
import { eraseDocuments, reloadRetention, useExpiredDocuments, type ExpiredDocument, type ExpiredPerson } from "../api/retention";
import { paths } from "../paths";
import { Avatar } from "../ui/Avatar";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { FocusArea } from "../ui/FocusArea";
import { Loaded } from "../ui/Loaded";
import { Pager } from "../ui/Pager";
import { Section } from "../ui/Section";
import { EraseDialog, type EraseOutcome } from "./EraseDialog";
import { keyOf, personName, stateLabels, typeName } from "./labels";
import { showTop } from "./showTop";

type Props = { companyId: number; categories: DocumentCategory[] };
type Asked = { person: ExpiredPerson; documents: ExpiredDocument[] };

/** Süresi dolan belgeler, kişi kişi. Seçim bir kişinin içindedir: silme de kişi kişi onaylanır. */
export function ExpiredSection({ companyId, categories }: Props) {
  const [page, setPage] = useState(1);
  const [asked, setAsked] = useState<Asked>();
  const queryClient = useQueryClient();
  const expired = useExpiredDocuments(companyId, page);
  const area = useRef<HTMLDivElement>(null);
  const wasAsked = useRef(false);

  /** Belge arada değişmişse (409) hiçbiri silinmemiştir. İki halde de liste, pencere kapanmadan yenilenir. */
  const erase = async ({ person, documents }: Asked): Promise<EraseOutcome> => {
    const outcome = await eraseDocuments(companyId, person.employeeId, documents).then(
      ({ filesRemaining }): EraseOutcome => ({ isErased: true, waiting: filesRemaining }),
      (error: unknown): EraseOutcome => {
        if (error instanceof ApiError && error.status === 409) return { isErased: false, reason: error.message };
        throw error;
      },
    );
    await reloadRetention(queryClient, companyId);
    return outcome;
  };

  // Pencereyi açan düğme, belgeleri silinen kişiyle birlikte gitmiş olabilir; odak sayfanın başına düşmesin, sayfa da kaymasın.
  useEffect(() => {
    if (!asked && wasAsked.current && document.activeElement === document.body) area.current?.focus({ preventScroll: true });
    wasAsked.current = !!asked;
  }, [asked]);

  return (
    <Section title="Süresi dolanlar" count={expired.data?.total} tone={expired.data?.total ? "warning" : "success"}>
      <FocusArea ref={area}>
        <Loaded query={expired}>
          {({ items, total, pageSize }) => (total === 0
            ? <p role="status">Süresi dolan belge yok.</p>
            : (
              <>
                <ul className="ez-items ez-items--open">
                  {items.map((person) => (
                    // Liste değişince seçim de düşer: kişi görmediği bir hali silmesin.
                    <Person
                      key={`${person.employeeId}/${person.documents.map((document) => `${keyOf(document)}/${document.version}/${document.state}`).join()}`}
                      companyId={companyId}
                      person={person}
                      categories={categories}
                      onErase={(documents) => setAsked({ person, documents })}
                    />
                  ))}
                </ul>
                <Pager page={page} pages={Math.ceil(total / pageSize)} onPage={(next) => { setPage(next); showTop(area); }}>{total} kişi</Pager>
              </>
            ))}
        </Loaded>
      </FocusArea>
      {asked && (
        <EraseDialog
          name={personName(asked.person)}
          types={asked.documents.map(({ type }) => typeName(categories, type))}
          erase={() => erase(asked)}
          onLeave={() => setAsked(undefined)}
        />
      )}
    </Section>
  );
}

type PersonProps = Props & { person: ExpiredPerson; onErase: (documents: ExpiredDocument[]) => void };

function Person({ companyId, person, categories, onErase }: PersonProps) {
  const [picked, setPicked] = useState<string[]>([]);
  const name = personName(person);
  const chosen = person.documents.filter((document) => picked.includes(keyOf(document)));
  const isAll = chosen.length === person.documents.length;
  const toggle = (key: string) => setPicked((keys) => (keys.includes(key) ? keys.filter((item) => item !== key) : [...keys, key]));

  return (
    <li className="ez-item">
      <Avatar name={name} />
      <div className="ez-item__main">
        <div className="ez-item__title"><h3><Link to={paths.employee(companyId, person.employeeId)}>{name}</Link></h3></div>
        <p className="ez-meta">Son çalışma günü {formatDate(person.leftOn)}</p>
      </div>
      <div className="ez-item__acts" role="group" aria-label={name}>
        {person.documents.length > 1 && <Button variant="quiet" onClick={() => setPicked(isAll ? [] : person.documents.map(keyOf))}>{isAll ? "Seçimi kaldır" : "Hepsini seç"}</Button>}
        <Button variant="soft" disabled={chosen.length === 0} onClick={() => onErase(chosen)}>{chosen.length > 0 ? `Seçilen ${chosen.length} belgeyi sil` : "Seçilenleri sil"}</Button>
      </div>
      <ul className="ez-expired" aria-label={`${name}: süresi dolan belgeler`}>
        {person.documents.map((document) => (
          <li key={keyOf(document)}>
            <DocumentChoice document={document} type={typeName(categories, document.type)} isPicked={picked.includes(keyOf(document))} onToggle={() => toggle(keyOf(document))} />
          </li>
        ))}
      </ul>
    </li>
  );
}

type ChoiceProps = { document: ExpiredDocument; type: string; isPicked: boolean; onToggle: () => void };

function DocumentChoice({ document: { state, fileName, keptUntil, unreadable }, type, isPicked, onToggle }: ChoiceProps) {
  const label = state === "OnFile" ? undefined : stateLabels[state];
  return (
    <label className="ez-check">
      <input type="checkbox" checked={isPicked} onChange={onToggle} />
      <span className="ez-expired__doc">
        <span className="ez-expired__type">
          <strong>{type}</strong>
          {label && <Badge icon={label.icon}>{label.text}</Badge>}
          {unreadable && <Badge tone="danger">Adı okunamıyor</Badge>}
        </span>
        {!unreadable && fileName && <span className="ez-meta ez-expired__file" title={fileName}>{fileName}</span>}
        <span className="ez-meta">Süresi {formatDate(keptUntil)} günü doldu</span>
      </span>
    </label>
  );
}
