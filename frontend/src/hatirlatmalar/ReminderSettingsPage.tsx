import { useEffect, useRef, useState } from "react";
import type { ApiError } from "../api/client";
import {
  useReminderSettings, useSaveReminderChoice, withChoice, type ReminderCategory, type ReminderChoice, type ReminderCompany, type ReminderSettings,
} from "../api/reminderSettings";
import { OfficePage } from "../firma/OfficePage";
import { Avatar } from "../ui/Avatar";
import { Badge } from "../ui/Badge";
import { Empty } from "../ui/Empty";
import { FormError, toApiError } from "../ui/form";
import { Hero } from "../ui/Hero";
import { Icon } from "../ui/Icon";
import { Loaded } from "../ui/Loaded";
import { RetryNotice } from "../ui/RetryNotice";
import { Section } from "../ui/Section";
import { endSentence } from "../ui/text";
import { categories } from "./categories";
import { ReminderHistory } from "./ReminderHistory";

/** Müşavir hangi hatırlatmanın kendiliğinden gideceğini seçer ve neyin ne zaman gittiğini görür. */
export function ReminderSettingsPage() {
  const settings = useReminderSettings();
  return (
    <OfficePage title="Hatırlatmalar" forAdvisor>
      <Hero
        title="Hatırlatmalar"
        lead={<p>İşaretliler günü gelince e-postayla kendiliğinden gider.</p>}
        help={(
          <p>
            Aynı güne düşenler tek e-postada toplanır; size giden, bütün firmalarınızı haftada bir yazar.
            WhatsApp kendiliğinden gitmez, müşavir panelinden siz gönderirsiniz.
          </p>
        )}
      />
      <Loaded query={settings}>
        {(data) => (data.companies.length === 0
          ? <Empty title="Müşaviri olduğunuz firma yok"><p>Erişim veren firmanın hatırlatmalarını buradan seçersiniz.</p></Empty>
          : <Settings settings={data} outdated={settings.isError} busy={settings.isFetching} onRetry={() => void settings.refetch()} />)}
      </Loaded>
    </OfficePage>
  );
}

/**
 * Basışlar sıraya girer ve kutu hemen değişir: bir kayıt sürerken basılan kaybolmaz. Kaydedilemeyen kutu eski haline döner; hata,
 * kişi yeniden basana kadar durur.
 */
function useChoices(settings: ReminderSettings) {
  const save = useSaveReminderChoice();
  const [waiting, setWaiting] = useState<ReminderChoice[]>([]);
  const [error, setError] = useState<ApiError>();
  const last = useRef(Promise.resolve());
  useLeaveWarning(waiting.length > 0);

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

/** Sekme, sıradaki seçim kaydedilmeden kapatılırsa tarayıcı sorar. */
function useLeaveWarning(isSaving: boolean) {
  useEffect(() => {
    if (!isSaving) return;
    const ask = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener("beforeunload", ask);
    return () => window.removeEventListener("beforeunload", ask);
  }, [isSaving]);
}

type Choose = (choice: ReminderChoice) => void;
type SettingsProps = { settings: ReminderSettings; outdated: boolean; busy: boolean; onRetry: () => void };

function Settings({ settings, outdated, busy, onRetry }: SettingsProps) {
  const { shown, error, choose } = useChoices(settings);
  const unread = settings.companies.filter(({ available }) => !available).map(({ name }) => name);

  return (
    <>
      {(outdated || unread.length > 0) && (
        <RetryNotice busy={busy} onRetry={onRetry}>
          {outdated && <p>Sayfa yenilenemedi, en son okunan hali görünüyor.</p>}
          {unread.length > 0 && <p>Şu an okunamayan firmalar: {endSentence(unread.join(", "))} Onlara elle yapılan hatırlatmalar aşağıdaki listede eksiktir.</p>}
        </RetryNotice>
      )}
      <FormError error={error} />
      <GeneralChoices muted={shown.muted} onChoose={choose} />
      <CompanyChoices settings={shown} onChoose={choose} />
      <ReminderHistory days={settings.historyDays} records={settings.history} />
    </>
  );
}

const GeneralChoices = ({ muted, onChoose }: { muted: ReminderCategory[]; onChoose: Choose }) => (
  <Section title="Bütün firmalarım" flush>
    <ul className="ez-items">
      {categories.map(({ code, name, icon, to, when }) => (
        <li key={code} className="ez-item">
          <span className="ez-ico"><Icon name={icon} /></span>
          <div className="ez-item__main">
            <label className="ez-check">
              <input type="checkbox" checked={!muted.includes(code)} aria-describedby={`${code}-ne-zaman`} onChange={(event) => onChoose({ category: code, isOn: event.target.checked })} />
              <strong>{name}</strong>
            </label>
            <p id={`${code}-ne-zaman`} className="ez-meta">{to} {when}</p>
          </div>
        </li>
      ))}
    </ul>
  </Section>
);

const CompanyChoices = ({ settings: { companies, muted }, onChoose }: { settings: ReminderSettings; onChoose: Choose }) => (
  <Section title="Firma firma" help={<p>Bir hatırlatmayı yalnız bir firmada istemiyorsanız oradaki işareti kaldırın.</p>} flush>
    <div className="ez-table-wrap">
      <table className="ez-table ez-table--top ez-table--stack">
        <thead>
          <tr><th scope="col">Firma</th>{categories.map(({ code, name }) => <th key={code} scope="col">{name}</th>)}</tr>
        </thead>
        <tbody>
          {companies.map((company) => (
            <tr key={company.id}>
              <td>
                <div className="ez-who"><Avatar name={company.name} look="firm" /><strong>{company.name}</strong></div>
                {!company.available && <Badge tone="warning">Şu an okunamıyor</Badge>}
                {!company.hasRecipient && <p className="ez-meta">Girişini yapmış yetkili yok, firmaya e-posta gitmez.</p>}
              </td>
              {categories.map(({ code, name }) => (
                <td key={code} data-label={name}>
                  {muted.includes(code)
                    ? <span className="ez-meta">Bütün firmalarda kapalı</span>
                    : <CompanyChoice company={company} code={code} name={name} onChoose={onChoose} />}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  </Section>
);

type CompanyChoiceProps = { company: ReminderCompany; code: ReminderCategory; name: string; onChoose: Choose };

function CompanyChoice({ company: { id, name: companyName, available, muted, mutedByOthers }, code, name, onChoose }: CompanyChoiceProps) {
  const others = mutedByOthers.filter(({ category }) => category === code).map(({ advisorName }) => advisorName);
  const isOn = !muted.includes(code);
  // Kutu yalnız kişinin kendi seçimidir: öteki müşavir kapattıysa "Açık" yazmak gittiğini düşündürürdü.
  const onText = others.length > 0 ? "Sizde açık" : "Açık";
  return (
    <>
      <label className="ez-check">
        <input type="checkbox" checked={isOn} disabled={!available} aria-label={`${companyName}: ${name}`} onChange={(event) => onChoose({ category: code, isOn: event.target.checked, companyId: id })} />
        {isOn ? onText : "Kapalı"}
      </label>
      {others.length > 0 && <p className="ez-meta">{others.join(", ")} kapattı, firmaya gitmiyor.</p>}
    </>
  );
}
