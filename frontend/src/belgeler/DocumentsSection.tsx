import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { canReadOpenings } from "../api/documentOpenings";
import { refreshDocuments, useDocumentCategories, useDocuments, type DocumentCategory, type EmployeeDocument, type Folder } from "../api/documents";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { Button, ButtonLink } from "../ui/Button";
import { formatDay } from "../ui/dates";
import { Loaded } from "../ui/Loaded";
import { Section } from "../ui/Section";
import { findType } from "./DetailFields";
import { EditForm, WithdrawForm } from "./DocumentForms";
import { DocumentRow, summaryOf } from "./DocumentRow";
import type { Save } from "./save";
import { UploadForm } from "./UploadForm";

/** Aynı anda tek form açıktır. */
type OpenForm = { kind: "upload"; no: number } | { kind: "edit" | "withdraw"; id: number };

/** Personelin özlük dosyası: belgeler kategorilere göre, geri çekilenler en altta. */
export function DocumentsSection({ companyId, employeeId }: Folder) {
  const folder = { companyId, employeeId };
  const categories = useDocumentCategories(companyId);
  const documents = useDocuments(folder);
  const [form, setForm] = useState<OpenForm>();
  const [notice, setNotice] = useState<string>();
  const [saving, setSaving] = useState(false);
  const queryClient = useQueryClient();
  const readsOpenings = canReadOpenings(useOpenCompany().role);

  const show = (next: OpenForm | undefined, message?: string) => {
    setForm(next);
    setNotice(message);
  };
  const save: Save = async (work) => {
    setSaving(true);
    try {
      await work();
    } finally {
      setSaving(false);
      // Hatada da okunur: belge arada değişmiş ya da yanıtı ulaşmayan istek kaydedilmiş olabilir.
      void refreshDocuments(queryClient, folder);
    }
  };

  return (
    <Section
      title="Belgeler"
      actions={(
        <>
          {readsOpenings && <ButtonLink variant="secondary" to={paths.documentOpenings(companyId, employeeId)}>Kimler açtı</ButtonLink>}
          {form?.kind !== "upload" && <Button disabled={saving} onClick={() => show({ kind: "upload", no: 0 })}>Belge yükle</Button>}
        </>
      )}
    >
      <Loaded query={categories}>
        {(types) => (
          <div className="ez-archive">
            {form?.kind === "upload" && (
              // Yüklenen belgenin ardından form boşalır ve yeni bir gönderim numarası alır.
              <UploadForm key={form.no} folder={folder} categories={types} save={save} onClose={() => show(undefined)} onSaved={() => show({ kind: "upload", no: form.no + 1 }, "Belge yüklendi. Sıradakini seçebilirsiniz.")} />
            )}
            {notice && <p className="ez-notice" role="status">{notice}</p>}
            <Loaded query={documents}>
              {(all) => (
                <>
                  <ActiveDocuments folder={folder} categories={types} documents={all.filter((item) => !item.withdrawal)} form={form} saving={saving} save={save} onShow={show} />
                  <WithdrawnDocuments categories={types} documents={all.filter((item) => item.withdrawal)} />
                </>
              )}
            </Loaded>
          </div>
        )}
      </Loaded>
    </Section>
  );
}

type ActiveProps = {
  folder: Folder;
  categories: DocumentCategory[];
  documents: EmployeeDocument[];
  form: OpenForm | undefined;
  /** Bir form kaydediliyor: başka form açılsaydı kayıt bitince içindekiler silinir, hata da görünmezdi. */
  saving: boolean;
  save: Save;
  onShow: (form: OpenForm | undefined, message?: string) => void;
};

function ActiveDocuments({ folder, categories, documents, form, saving, save, onShow }: ActiveProps) {
  if (documents.length === 0) return <p>Bu personelin dosyasında henüz belge yok.</p>;

  const formOf = (document: EmployeeDocument) => {
    if (!form || form.kind === "upload" || form.id !== document.id) return null;
    const shared = { folder, document, save, onClose: () => onShow(undefined) };
    return form.kind === "edit"
      ? <EditForm {...shared} categories={categories} onSaved={() => onShow(undefined, "Belge bilgisi kaydedildi.")} />
      : <WithdrawForm {...shared} onSaved={() => onShow(undefined, "Belge geri çekildi.")} />;
  };

  return categories
    .map((category) => ({ category, items: inOrder(category, documents) }))
    .filter(({ items }) => items.length > 0)
    .map(({ category, items }) => (
      <section key={category.code} aria-label={category.name}>
        <h3>{category.name}</h3>
        <ul className="ez-docs">
          {items.map(({ document, typeName }) => (
            <DocumentRow key={document.id} folder={folder} document={document} typeName={typeName} locked={saving} onEdit={() => onShow({ kind: "edit", id: document.id })} onWithdraw={() => onShow({ kind: "withdraw", id: document.id })}>
              {formOf(document)}
            </DocumentRow>
          ))}
        </ul>
      </section>
    ));
}

/** Kategorinin belgeleri türlerin sırasıyla; aynı türde en yenisi önce gelir. */
const inOrder = (category: DocumentCategory, documents: EmployeeDocument[]) =>
  category.types.flatMap((type) =>
    documents.filter((item) => item.document.type === type.code).map((document) => ({ document, typeName: type.name })));

function WithdrawnDocuments({ categories, documents }: { categories: DocumentCategory[]; documents: EmployeeDocument[] }) {
  if (documents.length === 0) return null;
  return (
    <details>
      <summary>Geri çekilenler ({documents.length})</summary>
      <ul className="ez-docs">
        {documents.map((item) => (
          <li key={item.id} className="ez-doc">
            <div className="ez-doc__main">
              <p className="ez-doc__title">{findType(categories, item.document.type)?.name}</p>
              <p>{formatDay(item.withdrawal!.atUtc)} tarihinde geri çekildi: {item.withdrawal!.reason || "nedeni okunamıyor"}</p>
              <p className="ez-hint">{summaryOf(item)}</p>
            </div>
          </li>
        ))}
      </ul>
    </details>
  );
}
