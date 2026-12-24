import { useEffect, useState } from "react";
import { useLocation, useNavigate } from "react-router";

export type AccountLink = { email: string; token: string };

const parse = (hash: string): AccountLink | null => {
  const values = new URLSearchParams(hash.slice(1));
  const email = values.get("email");
  const token = values.get("token");
  return email && token ? { email, token } : null;
};

/**
 * E-postadaki bağlantının (`#email=...&token=...`) taşıdığı bilgi. Token hesaba giriş verir; okunur
 * okunmaz adres çubuğundan ve geri tuşunun listesinden silinir. Tarayıcının kendi geçmiş kaydına sayfa
 * karışamaz; bağlantı bu yüzden kısa ömürlü ve tek kullanımlıktır.
 */
export const useAccountLink = () => {
  const { hash, pathname } = useLocation();
  const navigate = useNavigate();
  const [read, setRead] = useState(hash);
  const [link, setLink] = useState(() => parse(hash));

  // Sayfa açıkken adres çubuğuna başka bir bağlantı yapıştırılmış.
  if (hash && hash !== read) {
    setRead(hash);
    setLink(parse(hash));
  }

  useEffect(() => {
    if (hash) void navigate(pathname, { replace: true });
  }, [hash, pathname, navigate]);

  return link;
};
