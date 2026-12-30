import type { RefObject } from "react";

/** Sayfa değişince listenin başı görünür ve odak oraya geçer; kişi listenin altında kalmasın. */
export const showTop = ({ current }: RefObject<HTMLElement | null>) => {
  current?.focus({ preventScroll: true });
  current?.scrollIntoView();
};
