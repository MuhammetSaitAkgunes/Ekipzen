import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { useDocuments, type Folder } from "../api/documents";
import { createGarnishment, reloadGarnishments, updateGarnishment, useGarnishments, type Garnishment, type GarnishmentInput } from "../api/garnishments";
import { Button } from "../ui/Button";
import { Section } from "../ui/Section";
import { LETTER } from "./fields";
import { GarnishmentForm } from "./GarnishmentForm";
import { GarnishmentList } from "./GarnishmentList";

/** Düzeltmede form açılırken okunan kayıt tutulur: arkada tazelenen liste, başkasının değişikliğini ezdirirdi. */
type Opened = { requestId: string } | Garnishment;

const saveOpened = (folder: Folder, opened: Opened, input: GarnishmentInput) =>
  "requestId" in opened ? createGarnishment(folder, opened.requestId, input) : updateGarnishment(folder, opened, input);

/** Personelin icra dosyaları. Kesinti hesaplanmaz, yalnız yazıdaki bilgiler tutulur. */
export function GarnishmentsSection({ companyId, employeeId }: Folder) {
  const folder = { companyId, employeeId };
  const queryClient = useQueryClient();
  const letters = useDocuments(folder).data?.filter((item) => item.document.type === LETTER);
  const [opened, setOpened] = useState<Opened>();
  const [saved, setSaved] = useState(false);

  // Liste, form kapanmadan tazelenir; kaydın eski hali bir an bile görünmez.
  const close = async (isSaved: boolean) => {
    await reloadGarnishments(queryClient, folder);
    setOpened(undefined);
    setSaved(isSaved);
  };

  if (!opened) return <Files folder={folder} letters={letters} saved={saved} onOpen={setOpened} />;

  const initial = "garnishment" in opened ? opened.garnishment : undefined;
  return (
    <Section title={initial ? "İcra dosyasını düzelt" : "İcra dosyası ekle"}>
      <GarnishmentForm
        folder={folder}
        letters={letters ?? []}
        initial={initial}
        save={(input) => saveOpened(folder, opened, input)}
        onSaved={() => close(true)}
        onLeave={() => void close(false)}
      />
    </Section>
  );
}

type FilesProps = { folder: Folder; letters: Parameters<typeof GarnishmentList>[0]["letters"]; saved: boolean; onOpen: (opened: Opened) => void };

function Files({ folder, letters, saved, onOpen }: FilesProps) {
  const { data, error, isPending, isFetching, refetch } = useGarnishments(folder);
  return (
    <Section
      title="İcra dosyaları"
      actions={data && <Button variant="secondary" onClick={() => onOpen({ requestId: crypto.randomUUID() })}>İcra dosyası ekle</Button>}
    >
      {saved && <p className="ez-notice" role="status">İcra dosyası kaydedildi.</p>}
      {data && <GarnishmentList folder={folder} garnishments={data} letters={letters} onEdit={onOpen} />}
      {isPending && <p className="ez-hint">Yükleniyor…</p>}
      {error && (
        <div className="ez-retry">
          <p>İcra dosyaları okunamadı. {error.message}</p>
          <Button variant="secondary" disabled={isFetching} onClick={() => void refetch()}>Yeniden dene</Button>
        </div>
      )}
    </Section>
  );
}
