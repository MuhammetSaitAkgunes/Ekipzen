import { useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { ApiError, isOutcomeUnknown } from "../api/client";
import { refreshDocuments, uploadDocument, ACCEPTED_FILES, MAX_FILE_BYTES, type EmployeeDocument, type Folder } from "../api/documents";
import type { Garnishment, GarnishmentCard, GarnishmentInput } from "../api/garnishments";
import { Button } from "../ui/Button";
import { Field, SelectField } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { LETTER, NEW_FILE, amountHints, deductionTypes, emptyValues, serverField, statuses, toInput, toValues, type Name, type Values } from "./fields";

type Props = {
  folder: Folder;
  /** Personelin arşivindeki icra yazıları, geri çekilenler dahil. */
  letters: EmployeeDocument[];
  initial?: GarnishmentCard;
  save: (input: GarnishmentInput) => Promise<Garnishment>;
  onSaved: () => Promise<void>;
  /** Vazgeçince ya da kayıt başkasınca değiştirilmişse listeye döner. */
  onLeave: () => void;
};

const names = Object.keys(emptyValues) as Name[];

const fileProblem = (message: string) => new ApiError(400, message, { errors: { File: [message] } });

/** Ekleme ve düzeltmenin ortak formu. Kuralları sunucu denetler; hatalar kutuların altında görünür. */
export function GarnishmentForm({ folder, letters, initial, save, onSaved, onLeave }: Props) {
  const [values, setValues] = useState(() => (initial ? toValues(initial) : emptyValues));
  const form = useRef<HTMLFormElement>(null);
  // Seçilen dosyayla birlikte doğar: aynı dosyanın yinelenen yüklemesi arşivde ikinci bir belge açmaz.
  const [letter, setLetter] = useState<{ file: File; requestId: string }>();
  const queryClient = useQueryClient();

  /** Yüklenen yazı hemen seçili olur; kayıt reddedilirse sonraki deneme dosyayı yeniden göndermez. */
  const uploadLetter = async () => {
    if (!letter) throw fileProblem("Dosyayı seçin.");
    if (letter.file.size > MAX_FILE_BYTES) throw fileProblem("Dosya en fazla 10 MB olabilir.");
    const { id } = await uploadDocument(folder, { ...letter, details: { type: LETTER, expiresOn: null, description: null } });
    await refreshDocuments(queryClient, folder);
    setValues((current) => ({ ...current, documentId: String(id) }));
    return String(id);
  };

  const { busy, error, submit } = useSubmit(async () => {
    const input = toInput(values);
    await save({ ...input, documentId: input.documentId === NEW_FILE ? await uploadLetter() : input.documentId });
    await onSaved();
  });

  // Form, basılan düğmenin yerini alır; klavye ve ekran okuyucu sayfanın başına düşmemeli.
  useEffect(() => form.current?.querySelector<HTMLElement>("input")?.focus(), []);
  useEffect(() => {
    if (error) form.current?.querySelector<HTMLElement>("[aria-invalid]")?.focus();
  }, [error]);

  const bind = (name: Name) => ({
    value: values[name],
    error: fieldError(error, serverField(name)),
    autoComplete: "off",
    onChange: (event: { target: { value: string } }) => {
      const { value } = event.target;
      // Dosya kutusu kapanıp açılınca boş görünür; önceki seçim de unutulmalı.
      if (name === "documentId") setLetter(undefined);
      setValues((current): Values => ({ ...current, [name]: value }));
    },
  });

  const hints = amountHints(values.deductionType);

  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <div className="ez-grid">
        <Field label="İcra dairesi ya da kurum" required {...bind("office")} />
        <Field label="Dosya no" required {...bind("fileNumber")} />
        <Field label="Alacaklı" {...bind("creditor")} />
        <Field label="Tebliğ tarihi" type="date" required hint="Yazının size ulaştığı gün." {...bind("servedOn")} />
        <SelectField label="Kesinti türü" required {...bind("deductionType")}>
          <option value="">Seçilmedi</option>
          <Options of={deductionTypes} />
        </SelectField>
        <Field label="Borç tutarı (TL)" inputMode="decimal" hint={hints.debtAmount} {...bind("debtAmount")} />
        <Field label="Kesinti oranı" hint={hints.rate} {...bind("rate")} />
        <Field label="Aylık sabit kesinti (TL)" inputMode="decimal" hint={hints.monthlyAmount} {...bind("monthlyAmount")} />
        <SelectField label="Durum" required {...bind("status")}>
          <Options of={statuses} />
        </SelectField>
        <SelectField label="İcra yazısı" {...bind("documentId")}>
          <option value="">Bağlı değil</option>
          <option value={NEW_FILE}>Yeni dosya yükle</option>
          <LetterOptions letters={letters} linked={String(initial?.documentId ?? "")} selected={values.documentId} />
        </SelectField>
        {values.documentId === NEW_FILE && (
          <Field label="Yazının dosyası" type="file" accept={ACCEPTED_FILES} hint="PDF, JPG, PNG ya da Word (.docx), en çok 10 MB. Belgeler bölümüne de eklenir." error={fieldError(error, "File")} onChange={({ target: { files } }) => setLetter(files?.[0] && { file: files[0], requestId: crypto.randomUUID() })} />
        )}
        {values.status === "Closed" && <Field label="Kapanış tarihi" type="date" required {...bind("closedOn")} />}
      </div>
      <SaveError error={error} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="secondary" onClick={onLeave}>{error?.status === 409 ? "Güncel listeye dön" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}

/**
 * Geri çekilen yazı yeniden seçilemez; zaten bağlıysa seçenek olarak kalır. Az önce yüklenen yazı, liste
 * tazelenemese de görünür: kutu, kayda gideni göstermeli.
 */
function LetterOptions({ letters, linked, selected }: { letters: EmployeeDocument[]; linked: string; selected: string }) {
  const active = letters.filter(({ withdrawal }) => !withdrawal);
  const isUnlisted = (id: string) => id !== "" && id !== NEW_FILE && !active.some((letter) => String(letter.id) === id);
  return (
    <>
      {active.map(({ id, fileName, unreadable }) => (
        <option key={id} value={id} disabled={unreadable && String(id) !== linked}>{unreadable ? "Okunamıyor" : fileName}</option>
      ))}
      {isUnlisted(linked) && <option value={linked}>Bağlı yazı</option>}
      {selected !== linked && isUnlisted(selected) && <option value={selected}>Yüklenen yazı</option>}
    </>
  );
}

const Options = ({ of }: { of: Record<string, string> }) =>
  Object.entries(of).map(([key, text]) => <option key={key} value={key}>{text}</option>);

function SaveError({ error }: { error: ApiError | undefined }) {
  if (error && isOutcomeUnknown(error)) {
    return (
      <p className="ez-form-error" role="alert">
        {error.message} Kaydın yazılıp yazılmadığı belli değil. Bilgileri değiştirmeden yeniden Kaydet'e basın; ikinci bir kayıt oluşmaz.
      </p>
    );
  }
  return <FormError error={error} shown={["File", ...names.map(serverField)]} />;
}
