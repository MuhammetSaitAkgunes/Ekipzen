import { useNavigate } from "react-router";
import { logOut } from "../api/auth";
import { paths } from "../paths";

export function useLeave() {
  const navigate = useNavigate();
  return async () => {
    await logOut();
    // Kapının eklediği "kaldığın yer" bilgisini siler; sıradaki kişi başkası olabilir.
    await navigate(paths.login, { replace: true });
  };
}
