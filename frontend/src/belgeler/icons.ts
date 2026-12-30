import type { IconName } from "../ui/Icon";

/** Tanınan türlerin simgesi; kataloğa sonradan giren tür düz belge görünür. */
const icons: Record<string, IconName> = {
  identity_card: "idCard",
  residence_record: "home",
  family_register: "team",
  photo: "person",
  diploma: "star",
  vocational_certificate: "star",
  criminal_record: "shield",
  driving_license: "idCard",
  employment_contract: "signature",
  contract_amendment: "signature",
  explicit_consent: "signature",
  overtime_consent: "signature",
  sgk_entry: "shield",
  sgk_exit: "shield",
  family_status: "team",
  health_report: "heart",
  sick_leave_report: "heart",
  disability_report: "heart",
  other_health: "heart",
  safety_training: "helmet",
  protective_equipment: "helmet",
  safety_instruction: "helmet",
  work_accident: "helmet",
  pay_slip: "pay",
  leave_form: "sun",
  wage_attachment: "gavel",
  wage_deduction: "pay",
  equipment_handover: "archive",
  termination_notice: "personOut",
  release: "signature",
  severance_statement: "pay",
};

export const iconOf = (type: string | null): IconName => icons[type ?? ""] ?? "document";
