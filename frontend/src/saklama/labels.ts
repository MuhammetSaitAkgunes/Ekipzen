import type { DocumentCategory } from "../api/documents";
import type { ExpiredDocument, ExpiredState, RetentionMinimum } from "../api/retention";
import { findType } from "../belgeler/DetailFields";
import type { IconName } from "../ui/Icon";

/** Arşivde duran belgenin ayrıca söylenecek hali yoktur. */
export const stateLabels: Record<Exclude<ExpiredState, "OnFile">, { icon: IconName; text: string }> = {
  Withdrawn: { icon: "undo", text: "Geri çekilmiş" },
  SubmissionPending: { icon: "clock", text: "Karar verilmemiş gönderi" },
  SubmissionRejected: { icon: "dash", text: "Reddedilmiş gönderi" },
  SubmissionTakenBack: { icon: "undo", text: "Çalışan geri almış" },
};

export const typeName = (categories: DocumentCategory[], code: string) => findType(categories, code)?.name ?? "Belge";

export const personName = ({ firstName, lastName }: { firstName: string; lastName: string }) => `${firstName} ${lastName}`;

/** Gönderi ile belge aynı numarayı taşıyabilir. */
export const keyOf = ({ id, version }: ExpiredDocument) => `${version === null ? "gonderi" : "belge"}-${id}`;

export const describeStart = ({ years, start }: RetentionMinimum) =>
  `Ayrılıştan sonra en az ${years} yıl${start === "NextCalendarYear" ? ", ertesi yılın başından" : ""}`;
