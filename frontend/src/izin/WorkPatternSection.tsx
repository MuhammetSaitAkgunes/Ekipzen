import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { deleteWorkPattern, reloadLeaves, saveWorkPattern, useWorkPatterns, type PatternOwner, type WorkPattern } from "../api/leaves";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatDate, today } from "../ui/dates";
import { FormError, useSubmit } from "../ui/form";
import { Loaded } from "../ui/Loaded";
import { Section } from "../ui/Section";
import { summarizeWeek, toHours, totalMinutes } from "./fields";
import { WorkPatternForm } from "./WorkPatternForm";

/** @property empty Hiç düzen yokken gösterilen açıklama. */
type Props = { owner: PatternOwner; title: string; empty: string };

/** Firmanın ya da bir personelin geçerlilik tarihli çalışma düzenleri. */
export function WorkPatternSection({ owner, title, empty }: Props) {
  const queryClient = useQueryClient();
  const patterns = useWorkPatterns(owner);
  const [opened, setOpened] = useState<WorkPattern | "new">();
  const [message, setMessage] = useState<string>();

  // Bekleyen izinlerin günü de düzenle birlikte değişir; hepsi form kapanmadan tazelenir.
  const show = async (text?: string) => {
    await reloadLeaves(queryClient, owner.companyId);
    setOpened(undefined);
    setMessage(text);
  };

  if (opened) {
    const initial = opened === "new" ? undefined : opened;
    return (
      <Section title={initial ? "Çalışma düzenini düzelt" : "Çalışma düzeni ekle"}>
        <WorkPatternForm
          initial={initial}
          save={async (effectiveFrom, days) => {
            await saveWorkPattern(owner, effectiveFrom, initial?.version ?? null, days);
            await show("Çalışma düzeni kaydedildi.");
          }}
          onLeave={() => void show()}
        />
      </Section>
    );
  }

  return (
    <Section title={title} actions={patterns.data && <Button variant="secondary" onClick={() => setOpened("new")}>Çalışma düzeni ekle</Button>}>
      {message && <p className="ez-notice" role="status">{message}</p>}
      <Loaded query={patterns}>
        {(list) => (list.length === 0
          ? <p className="ez-hint">{empty}</p>
          : <Patterns owner={owner} patterns={list} onEdit={setOpened} onDeleted={() => show("Çalışma düzeni silindi.")} />)}
      </Loaded>
    </Section>
  );
}

type PatternsProps = { owner: PatternOwner; patterns: WorkPattern[]; onEdit: (pattern: WorkPattern) => void; onDeleted: () => Promise<void> };

function Patterns({ owner, patterns, onEdit, onDeleted }: PatternsProps) {
  const current = patterns.find(({ effectiveFrom }) => effectiveFrom <= today());
  return (
    <ul className="ez-files">
      {patterns.map((pattern) => (
        <Pattern key={pattern.effectiveFrom} pattern={pattern} current={pattern === current} onEdit={() => onEdit(pattern)} remove={async () => {
          await deleteWorkPattern(owner, pattern.effectiveFrom);
          await onDeleted();
        }} />
      ))}
    </ul>
  );
}

type PatternProps = { pattern: WorkPattern; current: boolean; onEdit: () => void; remove: () => Promise<void> };

function Pattern({ pattern: { effectiveFrom, days }, current, onEdit, remove }: PatternProps) {
  const [asking, setAsking] = useState(false);
  const removal = useSubmit(remove);
  const date = formatDate(effectiveFrom);
  return (
    <li>
      <div className="ez-head">
        <h3>{date} gününden itibaren</h3>
        {current && <Badge tone="success">Geçerli</Badge>}
        <div className="ez-head__actions">
          <Button variant="secondary" aria-label={`Düzelt: ${date}`} onClick={onEdit}>Düzelt</Button>
          <Button variant="secondary" aria-label={`Sil: ${date}`} onClick={() => setAsking(true)}>Sil</Button>
        </div>
      </div>
      <p>{summarizeWeek(days).join(", ")}. Haftada {toHours(totalMinutes(days))} saat.</p>
      {asking && (
        <div className="ez-panel" role="group" aria-label="Düzeni sil">
          <p>Bu düzen silinsin mi? Onaylanmış izinlerin günü değişmez.</p>
          <FormError error={removal.error} />
          <div className="ez-actions">
            <Button disabled={removal.busy} onClick={() => void removal.submit()}>Evet, sil</Button>
            <Button variant="secondary" onClick={() => setAsking(false)}>Vazgeç</Button>
          </div>
        </div>
      )}
    </li>
  );
}
