import type { ReactNode } from "react";
import { Icon, type IconName } from "./Icon";

type Props = { label: string; icon: IconName; className: string; children: ReactNode };

const close = (box: HTMLDetailsElement) => {
  box.open = false;
  box.querySelector("summary")?.focus();
};

/** Esc ve seçilen işlem kutuyu kapatır, odak açan düğmeye döner. Kutunun kendisi düğme olmadığı için olaylar burada dinlenir. */
const listen = (box: HTMLDetailsElement) => {
  const closeOnEscape = (event: KeyboardEvent) => {
    if (event.key !== "Escape" || !box.open) return;
    // Pencerenin içindeyken Esc pencereyi değil yalnız bu kutuyu kapatsın.
    event.preventDefault();
    close(box);
  };
  const closeOnPick = (event: MouseEvent) => {
    if ((event.target as Element).closest("button, a")) close(box);
  };
  const closeOnLeave = (event: FocusEvent) => {
    if (event.relatedTarget && !box.contains(event.relatedTarget as Node)) box.open = false;
  };
  box.addEventListener("keydown", closeOnEscape);
  box.addEventListener("click", closeOnPick);
  box.addEventListener("focusout", closeOnLeave);
  return () => {
    box.removeEventListener("keydown", closeOnEscape);
    box.removeEventListener("click", closeOnPick);
    box.removeEventListener("focusout", closeOnLeave);
  };
};

/** Düğmesinin yanında açılan küçük kutu. */
const Disclosure = ({ label, icon, className, children }: Props) => (
  <details ref={listen} className={className}>
    <summary aria-label={label}><Icon name={icon} size={22} /></summary>
    {children}
  </details>
);

/** Açıklama istenince okunur. @param about Neyin açıklaması; sayfadaki ötekilerden ayırır. */
export const Help = ({ about, children }: { about: string; children: ReactNode }) => (
  <Disclosure label={`Açıklama: ${about}`} icon="help" className="ez-help"><div className="ez-pop">{children}</div></Disclosure>
);

/** Üç noktanın altındaki seyrek işlemler. @param label Hangi satırın işlemleri. */
export const More = ({ label, children }: { label: string; children: ReactNode }) => (
  <Disclosure label={`${label}: öteki işlemler`} icon="dots" className="ez-more"><div className="ez-more__list">{children}</div></Disclosure>
);
