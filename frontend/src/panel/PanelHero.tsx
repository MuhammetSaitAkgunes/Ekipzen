import { paths } from "../paths";
import { formatMonth } from "../puantaj/month";
import { ButtonLink } from "../ui/Button";
import { Houses } from "../ui/Drawings";
import { Hero } from "../ui/Hero";
import { Icon, type IconName } from "../ui/Icon";
import { monthOf } from "./labels";
import { findNextPayroll, type Job, type Triage } from "./triage";

export const PAGE = "Müşavir paneli";

const help = <p>Günü gelen hatırlatma kendiliğinden e-postayla gider. Hangilerinin gideceğini Hatırlatmalar sayfasından seçersiniz.</p>;

/** Bekleyen hiçbir iş yok. */
export const DoneHero = ({ count }: { count: number }) => (
  <Hero kicker={PAGE} title={count === 1 ? "Firmanız tamam" : `${count} firmanın hepsi tamam`} lead="Bekleyen ay, bordro ya da belge yok." help={help} aside={<div className="ez-scene"><Houses /></div>} />
);

const tallies: { job: Job; icon: IconName; text: string }[] = [
  { job: "months", icon: "moon", text: "ayı kapanmadı" },
  { job: "payrolls", icon: "pay", text: "bordro onayı bekliyor" },
  { job: "documents", icon: "missing", text: "belge işi var" },
  { job: "done", icon: "check", text: "tamam" },
];

type Props = { count: number; triaged: Triage; filter: Job | undefined; onFilter: (filter: Job | undefined) => void };

/** Kaç firmanın hangi işi beklediği. Sayıya basınca liste o işe süzülür, yeniden basınca açılır. */
export function PanelHero({ count, triaged, filter, onFilter }: Props) {
  const next = findNextPayroll(triaged.payrolls);
  return (
    <Hero
      kicker={PAGE}
      title={`${count} firma`}
      help={help}
      actions={next && <NextPayroll {...next} />}
      aside={
        <div className="ez-tally" role="group" aria-label="Firmaları süz">
          {tallies.map(({ job, icon, text }) => (
            <button key={job} type="button" aria-pressed={filter === job} onClick={() => onFilter(filter === job ? undefined : job)}>
              <b>{triaged[job].length}<Icon name={icon} size={26} /></b>
              <span>{text}</span>
              <Pips count={triaged[job].length} isDone={job === "done"} />
            </button>
          ))}
        </div>
      }
    />
  );
}

function NextPayroll({ company, payroll }: NonNullable<ReturnType<typeof findNextPayroll>>) {
  const month = monthOf(payroll);
  return (
    <ButtonLink variant="moon" size="lg" icon="pay" to={paths.payroll(company.id, month)} aria-label={`Sıradaki bordro: ${formatMonth(month)}, ${company.name}`}>
      Sıradaki bordro: {formatMonth(month)}
    </ButtonLink>
  );
}

const MOST_PIPS = 12;

/** Her nokta bir firma; kalabalıkta yalnız sayı yeter. */
const Pips = ({ count, isDone }: { count: number; isDone: boolean }) =>
  count > MOST_PIPS ? null : <span className={isDone ? "ez-pips" : "ez-pips ez-pips--off"} aria-hidden="true">{Array.from({ length: count }, (_, index) => <i key={index} />)}</span>;
