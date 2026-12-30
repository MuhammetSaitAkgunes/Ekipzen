import { useState } from "react";
import { canReadOpenings } from "../api/documentOpenings";
import { useDocumentCategories, useDocuments, type DocumentCategory, type EmployeeDocument } from "../api/documents";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { Button, ButtonLink } from "../ui/Button";
import { formatDay, today } from "../ui/dates";
import { Item } from "../ui/Item";
import { Loaded } from "../ui/Loaded";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { arrange, type Filed } from "./arrange";
import { findType } from "./DetailFields";
import { EditForm, WithdrawForm } from "./DocumentForms";
import { DocumentTile, MissingTile, summaryOf } from "./DocumentTile";
import { iconOf } from "./icons";
import { UploadForm } from "./UploadForm";
import type { DocumentDesk } from "./useDocumentDesk";

type Props = { desk: DocumentDesk; hasLeft: boolean };

/** Personelin özlük dosyası: önce eksik zorunlu belgelerin boş çerçeveleri, sonra belgeler. */
export function DocumentsSection({ desk, hasLeft }: Props) {
  const { folder: { companyId, employeeId }, notice } = desk;
  const categories = useDocumentCategories(companyId);
  const documents = useDocuments(desk.folder);
  const [showsWithdrawn, setShowsWithdrawn] = useState(false);
  const readsOpenings = canReadOpenings(useOpenCompany().role);
  const withdrawn = documents.data?.filter((item) => item.withdrawal) ?? [];

  return (
    <Section
      title="Belgeler"
      actions={(
        <>
          {withdrawn.length > 0 && <Button variant="quiet" icon="archive" aria-expanded={showsWithdrawn} onClick={() => setShowsWithdrawn(!showsWithdrawn)}>Geri çekilenler ({withdrawn.length})</Button>}
          {readsOpenings && <ButtonLink variant="quiet" icon="eye" to={paths.documentOpenings(companyId, employeeId)}>Kimler açtı</ButtonLink>}
        </>
      )}
    >
      <Loaded query={categories}>
        {(types) => (
          <>
            <Upload desk={desk} categories={types} />
            {notice && <Notice role="status"><p>{notice}</p></Notice>}
            <Loaded query={documents}>
              {(all) => <Tiles desk={desk} categories={types} documents={all.filter((item) => !item.withdrawal)} hasLeft={hasLeft} />}
            </Loaded>
            {showsWithdrawn && withdrawn.length > 0 && <Withdrawn categories={types} documents={withdrawn} />}
          </>
        )}
      </Loaded>
    </Section>
  );
}

type ShelfProps = { desk: DocumentDesk; categories: DocumentCategory[] };

function Upload({ desk: { folder, form, show, save }, categories }: ShelfProps) {
  if (form?.kind !== "upload") return null;
  // Yüklenen belgenin ardından form boşalır ve yeni bir gönderim numarası alır.
  const next = () => show({ kind: "upload", no: form.no + 1 }, "Belge yüklendi. Sıradakini seçebilirsiniz.");
  return <UploadForm key={`${form.no}-${form.type}`} folder={folder} categories={categories} type={form.type} save={save} onClose={() => show(undefined)} onSaved={next} />;
}

function Tiles({ desk, categories, documents, hasLeft }: ShelfProps & { documents: EmployeeDocument[]; hasLeft: boolean }) {
  const { missing, filed } = arrange(categories, documents, hasLeft, today());
  return (
    <>
      {filed.length === 0 && <p>Bu personelin dosyasında henüz belge yok.</p>}
      <ul className="ez-docs">
        {missing.map((type) => <MissingTile key={type.code} type={type} locked={desk.saving} onUpload={() => desk.show({ kind: "upload", no: 0, type: type.code })} />)}
        {filed.map((item) => <FiledTile key={item.document.id} desk={desk} categories={categories} item={item} />)}
      </ul>
    </>
  );
}

function FiledTile({ desk: { folder, form, saving, show, save }, categories, item: { document, type, state } }: ShelfProps & { item: Filed }) {
  const { id } = document;
  const shared = { folder, document, save, onClose: () => show(undefined) };
  const open = form && form.kind !== "upload" && form.id === id ? form.kind : undefined;
  return (
    <>
      <DocumentTile folder={folder} document={document} typeName={type.name} state={state} locked={saving} onEdit={() => show({ kind: "edit", id })} onWithdraw={() => show({ kind: "withdraw", id })} />
      {open === "edit" && <li className="ez-docs__form"><EditForm {...shared} categories={categories} onSaved={() => show(undefined, "Belge bilgisi kaydedildi.")} /></li>}
      {open === "withdraw" && <li className="ez-docs__form"><WithdrawForm {...shared} onSaved={() => show(undefined, "Belge geri çekildi.")} /></li>}
    </>
  );
}

const Withdrawn = ({ categories, documents }: { categories: DocumentCategory[]; documents: EmployeeDocument[] }) => (
  <ul className="ez-items ez-items--inset" aria-label="Geri çekilen belgeler">
    {documents.map((item) => (
      <Item
        key={item.id}
        icon={iconOf(item.document.type)}
        title={findType(categories, item.document.type)?.name}
        details={(
          <>
            <p>{formatDay(item.withdrawal!.atUtc)} tarihinde geri çekildi: {item.withdrawal!.reason || "nedeni okunamıyor"}</p>
            <p className="ez-meta">{summaryOf(item)}</p>
          </>
        )}
      />
    ))}
  </ul>
);
