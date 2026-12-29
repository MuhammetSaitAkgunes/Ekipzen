import { useEffect, useId, type ReactNode, type RefObject } from "react";

type Props = {
  /** İçindeki düğme pencereyi bununla kapatır: `ref.current?.close()`. */
  ref: RefObject<HTMLDialogElement | null>;
  title: string;
  /** Pencere kapandıktan sonra, Esc ile kapansa da çağrılır. */
  onClose: () => void;
  children: ReactNode;
};

/** Sayfanın üstünde açılan pencere. Odağı içeride tutan, Esc ile kapatan ve odağı açan düğmeye döndüren tarayıcıdır. */
export function Dialog({ ref, title, onClose, children }: Props) {
  const titleId = useId();
  useEffect(() => ref.current?.showModal(), [ref]);

  return (
    <dialog ref={ref} className="ez-dialog" aria-labelledby={titleId} onClose={onClose}>
      <h2 id={titleId}>{title}</h2>
      {children}
    </dialog>
  );
}
