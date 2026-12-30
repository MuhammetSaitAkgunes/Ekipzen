import { useEffect, useId, type ReactNode, type RefObject } from "react";
import { Icon, type IconName } from "./Icon";

type Props = {
  /** İçindeki düğme pencereyi bununla kapatır: `ref.current?.close()`. */
  ref: RefObject<HTMLDialogElement | null>;
  title: ReactNode;
  icon: IconName;
  /** Pencere kapandıktan sonra, Esc ile kapansa da çağrılır. */
  onClose: () => void;
  children: ReactNode;
};

/** Sayfanın üstünde açılan pencere. Odağı içeride tutan, Esc ile kapatan ve odağı açan düğmeye döndüren tarayıcıdır. */
export function Dialog({ ref, title, icon, onClose, children }: Props) {
  const titleId = useId();
  useEffect(() => ref.current?.showModal(), [ref]);

  return (
    <dialog ref={ref} className="ez-dialog" aria-labelledby={titleId} onClose={onClose}>
      <div className="ez-dialog__top"><span className="ez-dialog__ico"><Icon name={icon} size={26} /></span><h2 id={titleId}>{title}</h2></div>
      {children}
    </dialog>
  );
}
