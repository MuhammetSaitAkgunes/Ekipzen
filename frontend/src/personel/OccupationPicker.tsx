import { useEffect, useId, useRef, useState, type KeyboardEvent } from "react";
import { useOccupations, type NamedCode, type OccupationMatches } from "../api/employees";
import { Button } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { Field } from "../ui/Field";

const TYPING_PAUSE_MS = 250;

/** Listede olmayan ama tam yazılmış kod: SGK listeye kod ekler, eldeki liste geride kalabilir. */
const unlisted = (text: string, items: NamedCode[]): NamedCode[] => {
  const digits = /^(\d{4})\.?(\d{2})$/.exec(text);
  const code = digits && `${digits[1]}.${digits[2]}`;
  return code && !items.some((item) => item.code === code) ? [{ code, name: "Listede yok. Kod doğruysa yine de seçebilirsiniz." }] : [];
};

const summary = (matches: OccupationMatches | undefined, isError: boolean) => {
  if (isError) return "Meslek listesi okunamadı. Kodu biliyorsanız tamamını yazıp seçin.";
  if (!matches) return "Aranıyor…";
  const { items, total } = matches;
  if (total === 0) return "Uyan meslek yok. Daha kısa ya da başka bir kelime deneyin.";
  return items.length < total ? `${total} meslekten ilk ${items.length} tanesi görünüyor. Aramayı daraltın.` : `${total} meslek bulundu.`;
};

type Props = { companyId: number; onPick: (code: string) => void; onClose: () => void };

/** Mesleği arayıp seçme penceresi: çift tıklayınca, Enter'a ya da "Seç" düğmesine basınca seçilir. */
export function OccupationPicker({ companyId, onPick, onClose }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const listId = useId();
  const [text, setText] = useState("");
  const [marked, setMarked] = useState<NamedCode>();
  const search = usePaused(text.trim());
  const { data, isError, isPlaceholderData } = useOccupations(companyId, search);
  const items = data?.items ?? [];
  const rows = isPlaceholderData ? items : [...unlisted(search, items), ...items];
  const optionId = (code: string) => `${listId}-${code}`;

  const close = () => dialog.current?.close();
  const pick = (row: NamedCode | undefined) => {
    if (!row) return;
    onPick(row.code);
    close();
  };
  const move = (step: 1 | -1) => {
    const row = rows[rows.findIndex(({ code }) => code === marked?.code) + step];
    if (!row) return;
    setMarked(row);
    document.getElementById(optionId(row.code))?.scrollIntoView({ block: "nearest" });
  };
  const onKeyDown = (event: KeyboardEvent) => {
    const act = { ArrowDown: () => move(1), ArrowUp: () => move(-1), Enter: () => pick(marked) }[event.key];
    if (!act) return;
    // Enter, pencerenin arkasındaki kartı kaydederdi.
    event.preventDefault();
    act();
  };

  return (
    <Dialog ref={dialog} icon="star" title="SGK meslek kodu seç" onClose={onClose}>
      <Field
        label="Meslek adı ya da kod"
        hint="Mesleği işaretleyip Seç'e basın ya da üzerine çift tıklayın."
        type="search"
        role="combobox"
        aria-expanded
        aria-controls={listId}
        aria-activedescendant={marked && optionId(marked.code)}
        autoComplete="off"
        maxLength={100}
        value={text}
        onChange={(event) => { setText(event.target.value); setMarked(undefined); }}
        onKeyDown={onKeyDown}
      />
      <p className="ez-meta" role="status">{summary(data, isError)}</p>
      <div id={listId} className="ez-options" role="listbox" aria-label="Meslekler">
        {rows.map((row) => (
          <button
            key={row.code}
            id={optionId(row.code)}
            type="button"
            role="option"
            tabIndex={-1}
            aria-selected={row.code === marked?.code}
            onClick={() => setMarked(row)}
            onDoubleClick={() => pick(row)}
            onKeyDown={onKeyDown}
          >
            <strong>{row.code}</strong> <span>{row.name}</span>
          </button>
        ))}
      </div>
      <div className="ez-actions">
        <Button disabled={!marked} onClick={() => pick(marked)}>Seç</Button>
        <Button variant="quiet" onClick={close}>Vazgeç</Button>
      </div>
    </Dialog>
  );
}

/** Yazma durunca değişen metin; her harfte sunucuya gidilmez. */
function usePaused(text: string) {
  const [paused, setPaused] = useState(text);
  useEffect(() => {
    const timer = setTimeout(() => setPaused(text), TYPING_PAUSE_MS);
    return () => clearTimeout(timer);
  }, [text]);
  return paused;
}
