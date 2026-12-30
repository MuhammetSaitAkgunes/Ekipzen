import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { useDocumentCategories, type DocumentCategory } from "../api/documents";
import { canManageRetention, reloadRetention, saveRetention, useRetentionSetting, type RetentionMinimum, type RetentionSetting } from "../api/retention";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { Button, ButtonLink } from "../ui/Button";
import { formatMoment } from "../ui/dates";
import { Hero } from "../ui/Hero";
import { Loaded } from "../ui/Loaded";
import { Log } from "../ui/Log";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { useStep } from "../ui/useStep";
import { ErasuresSection } from "./ErasuresSection";
import { ExpiredSection } from "./ExpiredSection";
import { describeStart, typeName } from "./labels";
import { PeriodDialog } from "./PeriodDialog";

const TITLE = "Belge saklama süresi";

/** Ayrılanın belgeleri ne kadar saklanır, hangilerinin süresi doldu, neler silindi. Yalnız firma yetkilisine açıktır. */
export function RetentionPage() {
  const { id: companyId, role } = useOpenCompany();
  if (!canManageRetention(role)) {
    return (
      <Hero
        title={TITLE}
        lead={<p>Bu sayfayı yalnız firmanın yetkilisi görür.</p>}
        actions={<ButtonLink variant="moon" to={paths.company(companyId)}>Firmanın başlangıcına dön</ButtonLink>}
      />
    );
  }
  return <Retention companyId={companyId} />;
}

function Retention({ companyId }: { companyId: number }) {
  const setting = useRetentionSetting(companyId);
  const categories = useDocumentCategories(companyId);
  const queryClient = useQueryClient();
  const [isAsking, setIsAsking] = useState(false);
  const { message, conflict, run, clear } = useStep(() => reloadRetention(queryClient, companyId));
  const current = setting.data;

  return (
    <>
      <Hero
        title={TITLE}
        lead={current && <p>İşten ayrılanın belgeleri <strong>{current.years} yıl</strong> saklanır.</p>}
        help={(
          <p>
            Süre son çalışma gününde başlar. Çalışanın belgesi burada görünmez. Süresi dolan yalnız listelenir, siz onaylamadan hiçbir şey
            silinmez. Listeyi en az altı ayda bir gözden geçirin. Önceden alınmış yedeklerdeki belge, yedek silinene kadar durur.
          </p>
        )}
        actions={current && <Button variant="moon" size="lg" icon="tune" onClick={() => { clear(); setIsAsking(true); }}>Süreyi değiştir</Button>}
      />
      {message && <Notice role="status"><p>{message}</p></Notice>}
      {conflict && <Notice tone="warning" role="alert"><p>{conflict.message}</p></Notice>}
      {current && isAsking && (
        <PeriodDialog
          years={current.years}
          save={(years) => run(saveRetention(companyId, years, current.currentId), `Saklama süresi ${years} yıl oldu.`)}
          onLeave={() => setIsAsking(false)}
        />
      )}
      <Loaded query={categories}>
        {(types) => (
          <>
            <ExpiredSection companyId={companyId} categories={types} />
            <ErasuresSection companyId={companyId} categories={types} />
            <Loaded query={setting}>{(data) => <Rules setting={data} categories={types} />}</Loaded>
          </>
        )}
      </Loaded>
    </>
  );
}

/** Aynı kaynak birden çok süreye dayanak olabilir, bir kez yazılır. */
const sourcesOf = (minimums: RetentionMinimum[]) => [...new Map(minimums.flatMap(({ sources }) => sources.map(({ url, title }) => [url, title])))];

const Rules = ({ setting: { minimums, history }, categories }: { setting: RetentionSetting; categories: DocumentCategory[] }) => (
  <>
    <Section title="Daha uzun saklananlar" help={<p>Kanun ya da yönetmelik daha uzun süre istediği için sizin süreniz kısa olsa da beklenir. Hukuki görüş değildir, mali müşavirinize danışın. Çıkış evrakı ayrılışın ertesi yılı yazılmış olabildiği için bir yıl fazla bekler.</p>}>
      {minimums.map((minimum) => (
        <div key={minimum.years} className="ez-part">
          <div className="ez-part__head"><h3>{describeStart(minimum)}</h3></div>
          <p>{minimum.types.map((type) => typeName(categories, type)).join(", ")}</p>
        </div>
      ))}
      <div className="ez-part">
        <div className="ez-part__head"><h3>Kaynaklar</h3></div>
        <ul className="ez-part ez-meta">
          {sourcesOf(minimums).map(([url, title]) => <li key={url}><a href={url} target="_blank" rel="noopener noreferrer">{title}</a></li>)}
        </ul>
      </div>
    </Section>
    {history.length > 0 && (
      <Section title="Süre değişiklikleri" flush>
        <Log
          entries={history.map(({ years, setAtUtc, setByName }, index) => ({
            key: setAtUtc, icon: "tune", title: `${years} yıl`, detail: `${setByName}, ${formatMoment(setAtUtc)}`, isInForce: index === 0,
          }))}
        />
      </Section>
    )}
  </>
);
