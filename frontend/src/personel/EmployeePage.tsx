import { useEffect, useRef, type ReactNode } from "react";
import { useLocation, useNavigate, useSearchParams } from "react-router";
import { useDocumentCategories, useDocuments, type Folder } from "../api/documents";
import type { Employee, EmployeeCard } from "../api/employees";
import { arrange } from "../belgeler/arrange";
import { DocumentsSection } from "../belgeler/DocumentsSection";
import { useDocumentDesk } from "../belgeler/useDocumentDesk";
import { PayRulesSection } from "../hesap/PayRulesSection";
import { PayrollStatusSection } from "../hesap/PayrollStatusSection";
import { WagesSection } from "../hesap/WagesSection";
import { GarnishmentsSection } from "../icra/GarnishmentsSection";
import { LeavesSection } from "../izin/LeavesSection";
import { WorkPatternSection } from "../izin/WorkPatternSection";
import { LeftOutNotice } from "../kapanis/LeftOutNotice";
import { cardParts, paths, type CardPart } from "../paths";
import { today } from "../ui/dates";
import { FocusArea } from "../ui/FocusArea";
import { Notice } from "../ui/Notice";
import { CardDetails } from "./CardDetails";
import { CardHero } from "./CardHero";
import { CardLinks } from "./CardLinks";
import { LoginSection } from "./LoginSection";
import { OpenEmployee } from "./OpenEmployee";
import { PastEmployments } from "./PastEmployments";

export const EmployeePage = () => (
  <OpenEmployee>{(employee, companyId) => <Card employee={employee} companyId={companyId} />}</OpenEmployee>
);

/** Personelin kartı: solda belgeler ya da sağdaki listeden açılan bölüm. */
function Card({ employee, companyId }: { employee: Employee; companyId: number }) {
  const { id, employee: card, pastEmployments } = employee;
  const folder = { companyId, employeeId: id };
  const navigate = useNavigate();
  const saved = (useLocation().state as { saved?: boolean } | null)?.saved;
  const part = useOpenPart();
  const desk = useDocumentDesk(folder);
  const hasLeft = card.terminationDate !== null;
  const shelf = useShelf(folder, hasLeft);
  const upload = () => {
    desk.show({ kind: "upload", no: 0 });
    if (part) void navigate(paths.employee(companyId, id));
  };
  const isUploading = !part && desk.form?.kind === "upload";

  return (
    <>
      <CardHero companyId={companyId} employee={employee} documents={shelf} onUpload={isUploading || desk.saving ? undefined : upload} />
      {saved && <Notice role="status"><p>Kaydedildi.</p></Notice>}
      <LeftOutNotice {...folder} />
      <div className="ez-cols">
        <OpenedPart key={part} isChosen={part !== undefined}>
          {part ? parts[part](folder, card) : <DocumentsSection desk={desk} hasLeft={hasLeft} />}
          {!part && pastEmployments.length > 0 && <PastEmployments companyId={companyId} employee={employee} />}
        </OpenedPart>
        <div>
          <CardLinks folder={folder} open={part} />
          <CardDetails companyId={companyId} employee={employee} />
        </div>
      </div>
    </>
  );
}

const parts: Record<CardPart, (owner: Folder, card: EmployeeCard) => ReactNode> = {
  izin: (owner) => <LeavesSection {...owner} />,
  "calisma-duzeni": (owner) => <WorkPatternSection owner={owner} title="Kişinin çalışma düzeni" empty="Firmanın çalışma düzeniyle çalışıyor. Günleri farklıysa kendi düzenini ekleyin." />,
  ucret: (owner) => <WagesSection owner={owner} />,
  "sigorta-vergi": (owner) => <PayrollStatusSection owner={owner} />,
  giris: (owner, { email }) => <LoginSection {...owner} knownEmail={email} />,
  icra: (owner) => <GarnishmentsSection {...owner} />,
  "hesap-kurallari": (owner) => <PayRulesSection owner={owner} title="Kişinin hesap kuralları" />,
};

function useOpenPart() {
  const [params] = useSearchParams();
  return cardParts.find((name) => name === params.get("bolum"));
}

/** Zorunlu belgelerin sayısı; belgeler okunana kadar yok. */
function useShelf(folder: Folder, hasLeft: boolean) {
  const categories = useDocumentCategories(folder.companyId).data;
  const documents = useDocuments(folder).data;
  return categories && documents && arrange(categories, documents.filter((item) => !item.withdrawal), hasLeft, today());
}

/** Seçilen bölüm odağı alır: dar ekranda liste altta kalır, açılan bölüm görünmeden kalmamalı. */
function OpenedPart({ isChosen, children }: { isChosen: boolean; children: ReactNode }) {
  const area = useRef<HTMLDivElement>(null);
  useEffect(() => { if (isChosen) area.current?.focus(); }, [isChosen]);
  return <FocusArea ref={area}>{children}</FocusArea>;
}
