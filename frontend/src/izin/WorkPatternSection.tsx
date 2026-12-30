import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { deleteWorkPattern, reloadLeaves, saveWorkPattern, useWorkPatterns, type PatternOwner, type WorkPattern } from "../api/leaves";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { Confirm } from "../ui/Confirm";
import { formatDate } from "../ui/dates";
import { Item } from "../ui/Item";
import { Loaded } from "../ui/Loaded";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { currentPattern, summarizeWeek, toHours, totalMinutes } from "./fields";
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
    <Section title={title} actions={patterns.data && <Button variant="soft" icon="plus" onClick={() => setOpened("new")}>Çalışma düzeni ekle</Button>}>
      {message && <Notice role="status"><p>{message}</p></Notice>}
      <Loaded query={patterns}>
        {(list) => (list.length === 0
          ? <p>{empty}</p>
          : <Patterns owner={owner} patterns={list} onEdit={setOpened} onDeleted={() => show("Çalışma düzeni silindi.")} />)}
      </Loaded>
    </Section>
  );
}

type PatternsProps = { owner: PatternOwner; patterns: WorkPattern[]; onEdit: (pattern: WorkPattern) => void; onDeleted: () => Promise<void> };

function Patterns({ owner, patterns, onEdit, onDeleted }: PatternsProps) {
  const current = currentPattern(patterns);
  return (
    <ul className="ez-items ez-items--inset">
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
  const date = formatDate(effectiveFrom);
  return (
    <Item
      icon="week"
      title={`${date} gününden itibaren`}
      badges={current && <Badge tone="success">Geçerli</Badge>}
      details={<p>{summarizeWeek(days).join(", ")}. Haftada {toHours(totalMinutes(days))} saat.</p>}
      actions={(
        <>
          <Button variant="quiet" aria-label={`Düzelt: ${date}`} onClick={onEdit}>Düzelt</Button>
          <Button variant="quiet" aria-label={`Sil: ${date}`} onClick={() => setAsking(true)}>Sil</Button>
        </>
      )}
    >
      {asking && <Confirm label="Düzeni sil" question="Bu düzen silinsin mi? Onaylanmış izinlerin günü değişmez." button="Evet, sil" action={remove} onCancel={() => setAsking(false)} />}
    </Item>
  );
}
