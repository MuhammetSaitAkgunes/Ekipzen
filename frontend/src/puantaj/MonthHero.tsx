import type { ComponentProps } from "react";
import type { Month } from "../api/timesheets";
import { Hero } from "../ui/Hero";
import { formatMonth } from "./month";
import { YearBar } from "./YearBar";

type Props = Omit<ComponentProps<typeof Hero>, "title" | "kicker" | "foot"> & {
  companyId: number;
  month: Month;
  /** Sayfanın adı. */
  page: string;
  /** Tek kişinin ayıysa adı başlık olur. */
  person?: string;
};

/** Bir ayı gösteren sayfanın açılışı; altında yılın ayları durur. */
export const MonthHero = ({ companyId, month, page, person, ...rest }: Props) => (
  <Hero
    kicker={person ? `${page}, ${formatMonth(month)}` : page}
    title={person ?? formatMonth(month)}
    foot={<YearBar companyId={companyId} month={month} />}
    {...rest}
  />
);
