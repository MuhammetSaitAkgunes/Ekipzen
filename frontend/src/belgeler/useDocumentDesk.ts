import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { refreshDocuments, type Folder } from "../api/documents";
import type { Save } from "./save";

/** @property type Eksik çerçevesinden açıldıysa seçili gelen tür. */
export type DeskForm = { kind: "upload"; no: number; type?: string } | { kind: "edit" | "withdraw"; id: number };

export type DocumentDesk = {
  folder: Folder;
  /** Aynı anda tek form açıktır. */
  form: DeskForm | undefined;
  notice: string | undefined;
  /** Bir form kaydediliyor: başka form açılsaydı kayıt bitince içindekiler silinir, hata da görünmezdi. */
  saving: boolean;
  show: (form: DeskForm | undefined, notice?: string) => void;
  save: Save;
};

/** Belgelerle yapılan işin hali. Kartın üst alanındaki düğme ile belge bölümü aynı formu paylaşır. */
export function useDocumentDesk(folder: Folder): DocumentDesk {
  const [form, setForm] = useState<DeskForm>();
  const [notice, setNotice] = useState<string>();
  const [saving, setSaving] = useState(false);
  const queryClient = useQueryClient();

  return {
    folder,
    form,
    notice,
    saving,
    show: (next, message) => {
      setForm(next);
      setNotice(message);
    },
    save: async (work) => {
      setSaving(true);
      try {
        await work();
      } finally {
        setSaving(false);
        // Hatada da okunur: belge arada değişmiş ya da yanıtı ulaşmayan istek kaydedilmiş olabilir.
        void refreshDocuments(queryClient, folder);
      }
    },
  };
}
