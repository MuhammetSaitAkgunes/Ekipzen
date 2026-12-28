import { Link } from "react-router";
import { downloadTimesheetFile, useTimesheetFile } from "../api/payrollFiles";
import type { Month } from "../api/timesheets";
import { paths } from "../paths";
import { MonthLoaded } from "../puantaj/MonthLoaded";
import { formatMonth } from "../puantaj/month";
import { formatMoment } from "../ui/dates";
import { Section } from "../ui/Section";
import { PeopleToFile } from "./PeopleToFile";

/** Kapanmış ayın dosyası. Kapanmamış ayın sayıları daha değişebileceği için dosyası yoktur. */
export function TimesheetFileSection({ companyId, format, month }: { companyId: number; format: string; month: Month }) {
  const preview = useTimesheetFile(companyId, format, month);
  return (
    <Section title="Puantaj dosyası">
      <MonthLoaded query={preview}>
        {({ closingId, closedAtUtc, people }) => (closingId === null || closedAtUtc === null
          ? (
            <p role="status">
              {formatMonth(month)} kapalı değil. Puantaj dosyası, firma yetkilisi ayı onaylayıp kapatınca buradan iner.{" "}
              <Link to={paths.timesheets(companyId, month)}>Puantajı aç</Link>
            </p>
          )
          : (
            <>
              <p className="ez-hint">Sayılar {formatMoment(closedAtUtc)} tarihinde kapatılan ayındır; sonradan yapılan değişiklikler girmez.</p>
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
