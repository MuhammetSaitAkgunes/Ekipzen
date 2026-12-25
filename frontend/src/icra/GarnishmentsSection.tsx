import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { createGarnishment, reloadGarnishments, updateGarnishment, useGarnishments, type Garnishment, type Owner } from "../api/garnishments";
import { Button } from "../ui/Button";
import { Section } from "../ui/Section";
import { GarnishmentForm } from "./GarnishmentForm";
import { GarnishmentList } from "./GarnishmentList";

/** Düzeltmede form açılırken okunan kayıt tutulur: arkada tazelenen liste, başkasının değişikliğini ezdirirdi. */
type Opened = { requestId: string } | Garnishment;

/** Personelin icra dosyaları. Kesinti hesaplanmaz, yalnız yazıdaki bilgiler tutulur. */
export function GarnishmentsSection({ companyId, employeeId }: Owner) {
  const owner = { companyId, employeeId };
  const queryClient = useQueryClient();
  const garnishments = useGarnishments(owner);
  const [opened, setOpened] = useState<Opened | null>(null);
  const [saved, setSaved] = useState(false);

  const open = (next: Opened) => {
    setSaved(false);
    setOpened(next);
  };
  const close = async () => {
    setOpened(null);
    await reloadGarnishments(queryClient, owner);
  };

  if (opened) {
    const isNew = "requestId" in opened;
    return (
      <Section title={isNew ? "İcra dosyası ekle" : "İcra dosyasını düzelt"}>
        <GarnishmentForm
          initial={isNew ? undefined : opened.garnishment}
          save={(input) => (isNew ? createGarnishment(owner, opened.requestId, input) : updateGarnishment(owner, opened, input))}
          onSaved={async () => {
            // Liste, form kapanmadan tazelenir; kaydın eski hali bir an bile görünmez.
            await reloadGarnishments(queryClient, owner);
            setOpened(null);
            setSaved(true);
          }}
          onLeave={() => void close()}
        />
      </Section>
    );
  }

  return (
    <Section
      title="İcra dosyaları"
      actions={garnishments.data && <Button variant="secondary" onClick={() => open({ requestId: crypto.randomUUID() })}>İcra dosyası ekle</Button>}
    >
      {saved && <p className="ez-notice" role="status">İcra dosyası kaydedildi.</p>}
      {garnishments.data && <GarnishmentList owner={owner} garnishments={garnishments.data} onEdit={open} />}
      {garnishments.isPending && <p className="ez-hint">Yükleniyor…</p>}
      {garnishments.error && (
        <div className="ez-retry">
          <p>İcra dosyaları okunamadı. {garnishments.error.message}</p>
          <Button variant="secondary" disabled={garnishments.isFetching} onClick={() => void garnishments.refetch()}>Yeniden dene</Button>
        </div>
      )}
    </Section>
  );
}
