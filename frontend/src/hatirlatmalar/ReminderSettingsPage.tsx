import { useRef, useState } from "react";
import type { ApiError } from "../api/client";
import {
  useReminderSettings, useSaveReminderChoice, withChoice, type ReminderCategory, type ReminderChoice, type ReminderCompany, type ReminderSettings,
} from "../api/reminderSettings";
import { AppBar } from "../firma/AppBar";
import { paths } from "../paths";
import { Badge } from "../ui/Badge";
import { Button, ButtonLink } from "../ui/Button";
import { FormError, toApiError } from "../ui/form";
import { Loaded } from "../ui/Loaded";
import { categories } from "./categories";
import { ReminderHistory } from "./ReminderHistory";

/** Müşavir hangi hatırlatmanın kendiliğinden gideceğini seçer ve neyin ne zaman gittiğini görür. */
export function ReminderSettingsPage() {
  const settings = useReminderSettings();
  return (
    <div className="ez-page">
      <title>Hatırlatmalar · Ekipzen</title>
      <AppBar />
      <main className="ez-page__main">
        <div className="ez-head">
          <h1>Hatırlatmalar</h1>
          <div className="ez-head__actions">
            <ButtonLink variant="secondary" to={paths.home}>Firmalarım</ButtonLink>
            <ButtonLink variant="secondary" to={paths.advisorPanel}>Müşavir paneli</ButtonLink>
          </div>
        </div>
        <Loaded query={settings}>
          {(data) => (data.companies.length === 0
            ? <NoCompanies />
            : <Settings settings={data} outdated={settings.isError} busy={settings.isFetching} onRetry={() => void settings.refetch()} />)}
        </Loaded>
      </main>
    </div>
  );
}

const NoCompanies = () => (
  <section className="ez-empty">
    <h2>Müşaviri olduğunuz firma yok</h2>
    <p>Bir firma size müşavir erişimi verdiğinde hatırlatmalarını buradan seçersiniz.</p>
  </section>
);

/**
 * Basışlar sıraya girer ve kutu hemen değişir: bir kayıt sürerken basılan kaybolmaz. Kaydedilemeyen kutu eski haline döner; hata,
 * kişi yeniden basana kadar durur.
 */
function useChoices(settings: ReminderSettings) {
  const save = useSaveReminderChoice();
  const [waiting, setWaiting] = useState<ReminderChoice[]>([]);
  const [error, setError] = useState<ApiError>();
  const last = useRef(Promise.resolve());

  const saveNext = async (choice: ReminderChoice) => {
    try {
      await save(choice);
    } catch (cause) {
      setError(toApiError(cause));
    }

    setWaiting((choices) => choices.slice(1));
  };

  const choose: Choose = (choice) => {
    if (waiting.length === 0) setError(undefined);
    setWaiting((choices) => [...choices, choice]);
    last.current = last.current.then(() => saveNext(choice));
  };

  return { shown: waiting.reduce(withChoice, settings), error, choose };
}

type Choose = (choice: ReminderChoice) => void;
type SettingsProps = { settings: ReminderSettings; outdated: boolean; busy: boolean; onRetry: () => void };

function Settings({ settings, outdated, busy, onRetry }: SettingsProps) {
  const { shown, error, choose } = useChoices(settings);
  const unread = settings.companies.filter(({ available }) => !available);

  return (
    <>
      <p className="ez-hint">
        İşaretli hatırlatmalar günü gelince kimsenin onayını beklemeden e-postayla gider. Aynı güne düşenler tek e-postada toplanır;
        size giden, bütün firmalarınızı haftada bir yazar.
        WhatsApp kendiliğinden gitmez, müşavir panelinden siz gönderirsiniz.
      </p>
      {(outdated || unread.length > 0) && (
        <div className="ez-retry">
          <div role="status">
            {outdated && <p>Sayfa yenilenemedi, en son okunan hali görünüyor.</p>}
            {unread.length > 0 && <p>Şu an okunamayan firmalar: {unread.map(({ name }) => name).join(", ")}. Onlara elle yapılan hatırlatmalar aşağıdaki listede eksiktir.</p>}
          </div>
          <Button variant="secondary" disabled={busy} onClick={onRetry}>{busy ? "Deneniyor…" : "Yeniden dene"}</Button>
        </div>
      )}
      <FormError error={error} />
      <GeneralChoices muted={shown.muted} onChoose={choose} />
      <CompanyChoices settings={shown} onChoose={choose} />
      <ReminderHistory days={settings.historyDays} records={settings.history} />
    </>
  );
}

const GeneralChoices = ({ muted, onChoose }: { muted: ReminderCategory[]; onChoose: Choose }) => (
  <section className="ez-section" aria-labelledby="genel">
    <div className="ez-head"><h2 id="genel">Bütün firmalarım</h2></div>
    <ul className="ez-files">
      {categories.map(({ code, name, to, when }) => (
        <li key={code}>
          <label className="ez-check">
            <input type="checkbox" checked={!muted.includes(code)} aria-describedby={`${code}-ne-zaman`} onChange={(event) => onChoose({ category: code, isOn: event.target.checked })} />
            {name}
          </label>
          <p id={`${code}-ne-zaman`} className="ez-hint">{to} {when}</p>
        </li>
      ))}
    </ul>
  </section>
);

const CompanyChoices = ({ settings: { companies, muted }, onChoose }: { settings: ReminderSettings; onChoose: Choose }) => (
  <section className="ez-section" aria-labelledby="firmalar">
    <div className="ez-head"><h2 id="firmalar">Firma firma</h2></div>
    <p className="ez-hint">Bir hatırlatmayı yalnız bir firmada istemiyorsanız oradaki işareti kaldırın.</p>
    <div className="ez-table-wrap">
      <table className="ez-table ez-table--top ez-table--stack">
        <thead>
          <tr><th scope="col">Firma</th>{categories.map(({ code, name }) => <th key={code} scope="col">{name}</th>)}</tr>
        </thead>
        <tbody>
          {companies.map((company) => (
            <tr key={company.id}>
              <td>
                {company.name}{!company.available && <> <Badge tone="warning">Şu an okunamıyor</Badge></>}
                {!company.hasRecipient && <p className="ez-hint">Girişini yapmış yetkili yok, firmaya e-posta gitmez.</p>}
              </td>
              {categories.map(({ code, name }) => (
                <td key={code} data-label={name}>
                  {muted.includes(code)
                    ? <span className="ez-hint">Bütün firmalarda kapalı</span>
                    : <CompanyChoice company={company} code={code} name={name} onChoose={onChoose} />}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  </section>
);

type CompanyChoiceProps = { company: ReminderCompany; code: ReminderCategory; name: string; onChoose: Choose };

function CompanyChoice({ company: { id, name: companyName, available, muted, mutedByOthers }, code, name, onChoose }: CompanyChoiceProps) {
  const others = mutedByOthers.filter(({ category }) => category === code).map(({ advisorName }) => advisorName);
  return (
    <>
      <label className="ez-check">
        <input type="checkbox" checked={!muted.includes(code)} disabled={!available} aria-label={`${companyName}: ${name}`} onChange={(event) => onChoose({ category: code, isOn: event.target.checked, companyId: id })} />
        {muted.includes(code) ? "Kapalı" : "Açık"}
      </label>
      {others.length > 0 && <p className="ez-hint">{others.join(", ")} kapattı, firmaya gitmiyor.</p>}
    </>
  );
}
