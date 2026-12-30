import { useState } from "react";
import { canReadDownloads, usePayrollFileFormats, type PayrollFileFormat } from "../api/payrollFiles";
import { useOpenCompany } from "../firma/CompanyFrame";
import { useMonth } from "../puantaj/month";
import { MonthHero } from "../puantaj/MonthHero";
import { SelectField } from "../ui/Field";
import { Loaded } from "../ui/Loaded";
import { DownloadsSection } from "./DownloadsSection";
import { EmployeeFileSection } from "./EmployeeFileSection";
import { TimesheetFileSection } from "./TimesheetFileSection";

/** Müşavirin bordro programına yükleyeceği dosyalar. Hangi programların olduğunu ekran bilmez, sunucudan okur. */
export function PayrollFilesPage() {
  const { id: companyId, role } = useOpenCompany();
  const { month } = useMonth();
  const formats = usePayrollFileFormats(companyId);
  return (
    <>
      <MonthHero
        companyId={companyId}
        month={month}
        page="Bordro dosyaları"
        lead={<p>TC, ücret ve IBAN taşırlar: indirdiğiniz dosyayı işiniz bitince silin.</p>}
        help={<p>Müşavirin bordro programına yükleyeceği dosyalar.</p>}
      />
      <Loaded query={formats}>
        {(items) => <Files companyId={companyId} month={month} formats={items} />}
      </Loaded>
      {canReadDownloads(role) && <DownloadsSection companyId={companyId} />}
    </>
  );
}

function Files({ companyId, month, formats }: { companyId: number; month: string; formats: PayrollFileFormat[] }) {
  const [format, setFormat] = useState(formats[0]!.code);
  return (
    <>
      <SelectField
        label="Dosya biçimi"
        hint="Programınız listede yoksa Genel Excel'i seçin; bütün bilgiler okunur adlarıyla yazılır."
        value={format}
        onChange={(event) => setFormat(event.target.value)}
      >
        {formats.map(({ code, name }) => <option key={code} value={code}>{name}</option>)}
      </SelectField>
      <EmployeeFileSection key={`personel ${format} ${month}`} companyId={companyId} format={format} month={month} />
      <TimesheetFileSection key={`puantaj ${format} ${month}`} companyId={companyId} format={format} month={month} />
    </>
  );
}
