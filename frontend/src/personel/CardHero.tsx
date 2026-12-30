import type { Employee } from "../api/employees";
import { paths } from "../paths";
import { Avatar } from "../ui/Avatar";
import { Button, ButtonLink } from "../ui/Button";
import { formatDate, today } from "../ui/dates";
import { Chip, Hero } from "../ui/Hero";
import { Ring } from "../ui/Ring";
import { describeService } from "./service";

/** @property documents Zorunlu belgelerden tamam olanlar; henüz okunmadıysa yok. @property onUpload Yükleme formu açıkken yok. */
type Props = { companyId: number; employee: Employee; documents: { complete: number; required: number } | undefined; onUpload: (() => void) | undefined };

/** Kişi kim, çalışıyor mu, dosyası ne kadar tam. */
export function CardHero({ companyId, employee: { id, employee }, documents, onUpload }: Props) {
  const { jobTitle, hireDate, terminationDate } = employee;
  const name = `${employee.firstName} ${employee.lastName}`;
  return (
    <Hero
      title={name}
      back={{ to: paths.employees(companyId), text: "Personel" }}
      before={<Avatar name={name} look="large" />}
      lead={jobTitle && <p>{jobTitle}</p>}
      chips={(
        <>
          {terminationDate ? <Chip icon="personOut">Ayrıldı: {formatDate(terminationDate)}</Chip> : <Chip icon="check">Çalışıyor</Chip>}
          {hireDate && <Chip icon="clock">{describeService(hireDate, terminationDate ?? today())}</Chip>}
        </>
      )}
      aside={documents && documents.required > 0 && <DocumentRing {...documents} />}
      actions={(
        <>
          {onUpload && <Button variant="moon" size="lg" icon="upload" onClick={onUpload}>Belge yükle</Button>}
          <ButtonLink variant="night" icon="edit" to={paths.editEmployee(companyId, id)}>Düzelt</ButtonLink>
          {terminationDate && <ButtonLink variant="night" icon="personIn" to={paths.rehireEmployee(companyId, id)}>Yeniden işe al</ButtonLink>}
        </>
      )}
    />
  );
}

const DocumentRing = ({ complete, required }: { complete: number; required: number }) => (
  <div className="ez-stat">
    <Ring share={complete / required} size={108} width={12}><span className="ez-ring__no">{complete}/{required}</span></Ring>
    <span>zorunlu belge</span>
  </div>
);
