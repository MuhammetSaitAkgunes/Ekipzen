import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import type { Folder } from "../api/documents";
import { closeEmployeeLogin, inviteEmployee, setEmployeeLogin, useEmployeeLogin, type EmployeeLogin } from "../api/employeeLogin";
import { useOpenCompany } from "../firma/CompanyFrame";
import { Button } from "../ui/Button";
import { formatDay } from "../ui/dates";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { Loaded } from "../ui/Loaded";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";

type Props = Folder & { knownEmail: string | null };

/** Personelin kendi girişi: firma yetkilisi açar ve kapatır, müşavir yalnız durumunu görür. */
export function LoginSection({ knownEmail, ...owner }: Props) {
  const login = useEmployeeLogin(owner);
  const isAdmin = useOpenCompany().role === "CompanyAdmin";
  return (
    <Section title="Kendi girişi">
      <Loaded query={login}>
        {(data) => (
          <div className="ez-form">
            <p>{summaryOf(data)}</p>
            {isAdmin
              ? <Controls owner={owner} login={data} knownEmail={knownEmail} />
              : <p className="ez-meta">Girişi firmanın yetkilisi açıp kapatır.</p>}
          </div>
        )}
      </Loaded>
    </Section>
  );
}

const summaryOf = ({ state, email, openedAtUtc }: EmployeeLogin) => ({
  None: "Kapalı. Açarsanız kişi telefonundan izin ister, kalan iznini görür ve belge gönderir. Başka kimsenin bilgisini görmez.",
  Open: `Açık: ${email}, ${openedAtUtc && formatDay(openedAtUtc)} tarihinden beri. İşten ayrılınca kendiliğinden kapanır.`,
  Ended: `Kapandı: ${email}. Kişi işten ayrıldı ya da yeniden işe alındı. Çalışıyorsa yeniden davet edin.`,
}[state]);

type ControlsProps = { owner: Folder; login: EmployeeLogin; knownEmail: string | null };

function Controls({ owner, login: { state, email }, knownEmail }: ControlsProps) {
  const queryClient = useQueryClient();
  const [address, setAddress] = useState(email ?? knownEmail ?? "");
  const [invited, setInvited] = useState(false);
  const change = async (work: Promise<EmployeeLogin>, isInvitation: boolean) => {
    setInvited(false);
    setEmployeeLogin(queryClient, owner, await work);
    setInvited(isInvitation);
  };
  const invite = useSubmit(() => change(inviteEmployee(owner, address), true));
  const close = useSubmit(() => change(closeEmployeeLogin(owner), false));
  const busy = invite.busy || close.busy;

  return (
    <form className="ez-form" onSubmit={invite.submit}>
      {state !== "Open" && <Field label="Kişinin e-postası" type="email" required maxLength={256} autoComplete="off" hint="Yalnız kendisinin okuduğu bir adres olmalı: bağlantıyı açan, bu kişinin sayfasına girer." value={address} error={fieldError(invite.error, "Email")} onChange={(event) => setAddress(event.target.value)} />}
      {invited && <Notice role="status"><p>E-posta gönderildi.</p></Notice>}
      <FormError error={invite.error ?? close.error} shown={["Email"]} />
      <div className="ez-actions">
        {state === "Open"
          ? (
            <>
              <Button type="submit" variant="secondary" disabled={busy}>E-postayı yeniden gönder</Button>
              <Button variant="secondary" disabled={busy} onClick={() => void close.submit()}>Girişi kapat</Button>
            </>
          )
          : <Button type="submit" icon="mail" disabled={busy}>Davet et</Button>}
      </div>
    </form>
  );
}
