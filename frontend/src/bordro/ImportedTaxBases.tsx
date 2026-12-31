import { Link } from "react-router";
import type { ImportedTaxBase, TaxBaseDoubt } from "../api/payroll";
import type { Month } from "../api/timesheets";
import { paths } from "../paths";
import { Badge } from "../ui/Badge";
import { formatMoney } from "../ui/money";
import { Notice } from "../ui/Notice";

const doubts: Record<TaxBaseDoubt, string> = {
  SeveralRows: "Dosyada birden çok satırı var; yıl içi matrah hepsini saymış olabilir.",
  MonthNotConfirmed: "Yılın aylarından birinin kanuni tutarı kesinleşmemiş.",
  ExemptionNotApplied: "Asgari ücret istisnası yılın her ayında burada uygulanmış görünmüyor: kişinin sigorta ve vergi durumunda seçilmemiş ya da \"Uygulanmıyor\" yazılmış.",
  NotEmployedEarlier: "Yıl içinde burada daha önce çalışmamış, ama dosyada önceki aylardan matrah var. Başka bir işyerinden gelmiş ya da yılbaşında sıfırlanmamış olabilir.",
  Rehired: "Yıl içinde ayrılıp yeniden girmiş; dosyadaki matrahın hangi dönemleri kapsadığı bilinmiyor.",
  LooksUnpaid: "Matrah düşük: çalışılan aylardan biri bütünüyle ücretsiz geçmiş ya da işe giriş tarihi yanlış yazılmış olabilir.",
  IncomeTaxMissing: "Dosyada kesilen gelir vergisi yok, bulunan tutar sınanamadı.",
  IncomeTaxDiffers: "Dosyada kesilen gelir vergisi bu tutarla çıkmıyor. İşe giriş tarihi yanlış yazılmış, yıl içinde başka bir işyeri ya da ücretsiz ay olabilir.",
};

const isFilled = ({ result }: ImportedTaxBase) => result === "Filled";
const isAsked = ({ result }: ImportedTaxBase) => result === "NeedsEntry" || result === "Removed";

type Props = { companyId: number; month: Month; people: ImportedTaxBase[] };

/** Dosyadan çıkan önceki matrahlar: kime yazıldığı, kimde neden yazılmadığı. Kişinin işi olanlar önce gelir. */
export function ImportedTaxBases({ companyId, month, people }: Props) {
  if (people.length === 0) return null;
  const filled = people.filter(isFilled);
  const waiting = people.filter((person) => !isFilled(person));
  return (
    <section aria-label="Önceki ayların vergi matrahı">
      <Notice tone={waiting.length > 0 ? "warning" : "success"} role="status">
        {filled.length > 0 && <p>{filled.length} kişinin önceki aylardan birikmiş matrahı ayın girdilerine yazıldı. Yanındaki ay sayısını denetleyin: yanlışsa sonraki ayların vergisi şaşabilir.</p>}
        {waiting.length > 0 && <p>{waiting.length} kişininki yazılmadı; nedeni yanında. Yazmak ya da düzeltmek için adına basın.</p>}
      </Notice>
      <div className="ez-table-wrap">
        <table className="ez-table ez-table--stack ez-table--top">
          <caption>Önceki ayların matrahı <span className="ez-meta">(vergi matrahı dosyadan; istisna matrahı dosyada yok, Ekipzen'in hesabı: çalışılan her ay için asgari ücretin matrahı)</span></caption>
          <thead><tr><th scope="col">Ad soyad</th><th scope="col" className="ez-amount">Vergi matrahı</th><th scope="col" className="ez-amount">İstisna matrahı</th><th scope="col">Sonuç</th></tr></thead>
          <tbody>
            {[...waiting, ...filled].map((person) => (
              <tr key={person.employeeId}>
                <td><Link to={paths.payrollPerson(companyId, person.employeeId, month)}>{person.firstName} {person.lastName}</Link></td>
                <td data-label="Vergi matrahı" className="ez-amount">{formatMoney(person.taxBase)}</td>
                <td data-label="İstisna matrahı" className="ez-amount"><Exempt person={person} /></td>
                <td data-label="Sonuç"><Result person={person} /></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}

/** Yazılmayan tutar yalnız öneridir; hangi koşulda doğru olduğu yanında yazar. */
function Exempt({ person }: { person: ImportedTaxBase }) {
  const { months, minimumWageTaxBase } = person;
  if (isFilled(person)) return <>{formatMoney(minimumWageTaxBase!)}<br /><span className="ez-meta">{months} ay</span></>;
  if (!isAsked(person) || minimumWageTaxBase === null || months === 0) return "Yazılmadı";
  return <>Yazılmadı<br /><span className="ez-meta">{months} ayın hepsinde uygulandıysa {formatMoney(minimumWageTaxBase)}</span></>;
}

function Result({ person }: { person: ImportedTaxBase }) {
  const { result, current, doubt } = person;
  if (isFilled(person)) return <Badge tone="success">Dolduruldu</Badge>;
  if (isAsked(person)) return <><Badge tone="warning">Siz yazın</Badge><p>{doubt && doubts[doubt]}{result === "Removed" && " Önceki dosyadan dolan matrah silindi."}</p></>;
  const source = result === "DiffersFromEntered" ? "Elle yazılmış matrah" : "Önceki ayın onaylı bordrosundaki matrah";
  return <><Badge tone="danger">Fark var</Badge><p>{source} {formatMoney(current!)}. Değiştirilmedi.</p></>;
}
