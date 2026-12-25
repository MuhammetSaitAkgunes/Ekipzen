import { useQueryClient } from "@tanstack/react-query";
import { refreshDocuments, type Folder } from "../api/documents";
import { useSubmit } from "../ui/form";

/** Liste hatada da yeniden okunur: belge arada değişmiş ya da yanıtı ulaşmayan istek kaydedilmiş olabilir. */
export function useDocumentSubmit(folder: Folder, action: () => Promise<void>) {
  const queryClient = useQueryClient();
  return useSubmit(async () => {
    try {
      await action();
    } finally {
      void refreshDocuments(queryClient, folder);
    }
  });
}
