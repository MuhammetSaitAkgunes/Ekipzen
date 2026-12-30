import type { ComponentProps } from "react";
import { MonthHero } from "../puantaj/MonthHero";

/** Bordro ekranlarının açılışı. Ekipzen'in hesabı bildirilmez; kimse bunu resmî bordro sanmamalı. */
export const PayrollHero = (props: Omit<ComponentProps<typeof MonthHero>, "page" | "lead" | "help">) => (
  <MonthHero
    page="Bordro"
    lead={<p role="note">Kontrol amaçlıdır, resmî bordro değildir.</p>}
    help={<p>Resmî bordro müşavirin kendi programında hazırlanır ve oradan bildirilir. Ekipzen aynı ayı kapanan puantajdan hesaplayıp ikisini karşılaştırır.</p>}
    {...props}
  />
);
