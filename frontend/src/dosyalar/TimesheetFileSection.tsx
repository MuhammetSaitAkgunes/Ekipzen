import { downloadTimesheetFile, useTimesheetFile } from "../api/payrollFiles";
import type { Month } from "../api/timesheets";
import { paths } from "../paths";
import { MonthLoaded } from "../puantaj/MonthLoaded";
import { formatMonth } from "../puantaj/month";
import { ButtonLink } from "../ui/Button";
import { formatMoment } from "../ui/dates";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { PeopleToFile } from "./PeopleToFile";

/** Kapanmış ayın dosyası. Kapanmamış ayın sayıları daha değişebileceği için dosyası yoktur. */
export function TimesheetFileSection({ companyId, format, month }: { companyId: number; format: string; month: Month }) {
  const preview = useTimesheetFile(companyId, format, month);
  return (
    <Section title="Puantaj dosyası">
      <MonthLoaded query={preview}>
        {({ closingId, closedAtUtc, addedLater, people }) => (closingId === null || closedAtUtc === null
          ? (
            <Notice tone="warning" role="status" actions={<ButtonLink variant="soft" to={paths.closing(companyId, month)}>Ay kapanışını aç</ButtonLink>}>
              <p>{formatMonth(month)} kapalı değil. Puantaj dosyası ay kapanınca buradan iner.</p>
            </Notice>
          )
          : (
            <>
              <p className="ez-meta">Sayılar {formatMoment(closedAtUtc)} tarihinde kapatılan ayındır; sonradan yapılan değişiklikler girmez.</p>
              {addedLater > 0 && (
                <Notice tone="warning" role="status"><p>Kapanıştan sonra eklenen {addedLater} kişi bu dosyada yok. Girmesi için ayın geri açılıp yeniden kapatılması gerekir.</p></Notice>
              )}
              <PeopleToFile
                key={closingId}
                companyId={companyId}
                file="Puantaj dosyası"
                people={people}
                download={(chosen) => downloadTimesheetFile(companyId, format, month, closingId, chosen)}
                reload={preview.refetch}
              />
            </>
          ))}
      </MonthLoaded>
    </Section>
  );
}
