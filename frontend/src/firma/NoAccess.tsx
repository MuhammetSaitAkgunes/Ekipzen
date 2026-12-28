import { useQueryClient } from "@tanstack/react-query";
import { useEffect } from "react";
import { companiesKey } from "../api/companies";
import { useSession } from "../auth/useSession";
import { paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { Message } from "../ui/Message";
import { AppBar } from "./AppBar";

/**
 * Sunucu, erişimi olmayan firmayla hiç olmayan firmaya aynı "Firma bulunamadı" yanıtını verir; ekran da
 * hangisi olduğunu söyleyemez, kişiye ne yapacağını söyler. Çalışanın girişini Ekipzen değil firması açar.
 */
export function NoAccess({ contact = "Ekipzen'e" }: { contact?: string }) {
  const email = useSession()?.user.email;
  const queryClient = useQueryClient();

  // Eldeki liste kapatılan erişimi hâlâ gösterebilir; "Firmalarıma dön" kişiyi yine buraya getirirdi.
  useEffect(() => queryClient.removeQueries({ queryKey: companiesKey }), [queryClient]);

  return (
    <div className="ez-page">
      <title>Erişiminiz yok · Ekipzen</title>
      <AppBar />
      <main className="ez-page__main">
        <Message title="Bu firmaya erişiminiz yok" actions={<ButtonLink to={paths.home}>Firmalarıma dön</ButtonLink>}>
          <p>Adres yanlış yazılmış ya da erişiminiz kapatılmış olabilir.</p>
          <p>Şu an <strong>{email}</strong> hesabıyla giriş yaptınız. Erişiminiz olması gerekiyorsa {contact} başvurun.</p>
        </Message>
      </main>
    </div>
  );
}
