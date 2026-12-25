import { useEffect, useState } from "react";
import { useLocation, useNavigate } from "react-router";
import type { EmployeeSearch } from "../api/employees";

const TYPING_PAUSE_MS = 300;
const NATIONAL_ID_LENGTH = 11;
const everyone: EmployeeSearch = { search: "", status: null, page: 1 };

/** Yalnız rakam ama 11 hane değil: TC'nin parçasıyla arama yapılamaz. */
const isPartialNationalId = (text: string) => {
  const compact = text.replace(/\s/g, "");
  return /^\d+$/.test(compact) && compact.length !== NATIONAL_ID_LENGTH;
};

/**
 * Listenin araması. Karttan geri dönünce ve sayfa yenilenince durur; adreste değil tarayıcının geçmiş
 * durumunda tutulur, çünkü aranan ad ya da TC adres çubuğunda ve sunucu günlüğünde kalmamalı.
 */
export function useEmployeeSearch() {
  const navigate = useNavigate();
  const current = (useLocation().state as { list?: EmployeeSearch } | null)?.list ?? everyone;
  const [text, setText] = useState(current.search);
  const partial = isPartialNationalId(text);

  const apply = (change: Partial<EmployeeSearch>) =>
    void navigate(".", { replace: true, state: { list: { ...current, page: 1, ...change } } });

  useEffect(() => {
    if (partial || text.trim() === current.search) return;
    const timer = setTimeout(() => apply({ search: text.trim() }), TYPING_PAUSE_MS);
    return () => clearTimeout(timer);
  });

  return { current, text, setText, partial, apply };
}
