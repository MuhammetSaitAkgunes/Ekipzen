import type { EmployeeCard, EmployeeCodes } from "../api/employees";
import { formatDate } from "../ui/dates";

export type CardField = {
  name: keyof EmployeeCard;
  label: string;
  type?: "text" | "date" | "tel" | "email";
  options?: Record<string, string>;
  /** Yalnız kartta zaten yazılıysa görünen, yeniden seçilemeyen seçenekler. */
  legacy?: string[];
  /** Seçenekleri sunucudan gelen resmî liste. */
  codes?: keyof EmployeeCodes;
  /** SGK meslek kodu: arayarak seçilir, okunurken mesleğin adı da görünür. */
  occupation?: true;
  required?: boolean;
  hint?: string;
  inputMode?: "numeric";
  /** Kartta okunurken; yazılmazsa değer olduğu gibi görünür. */
  show?: (value: string) => string;
};

/** Kartın bölümleri. Hem form hem okuma ekranı buradan çizilir; yeni alan yalnız buraya eklenir. */
export const cardSections: { title: string; fields: CardField[] }[] = [
  {
    title: "Kimlik",
    fields: [
      { name: "firstName", label: "Ad", required: true },
      { name: "lastName", label: "Soyad", required: true },
      { name: "nationalId", label: "TC kimlik no", inputMode: "numeric", hint: "Yabancı uyrukluda 99 ile başlayan kimlik numarası." },
      { name: "birthDate", label: "Doğum tarihi", type: "date", show: formatDate },
      { name: "gender", label: "Cinsiyet", options: { Female: "Kadın", Male: "Erkek" } },
      {
        name: "educationLevel",
        label: "Öğrenim durumu",
        legacy: ["HigherEducation"],
        options: {
          NotLiterate: "Okur yazar değil",
          PrimarySchool: "İlkokul",
          MiddleSchool: "Ortaokul",
          HighSchool: "Lise",
          HigherEducation: "Yüksekokul ya da üniversite (hangisi belirtilmemiş)",
          College: "Yüksekokul",
          University: "Üniversite",
          Masters: "Yüksek lisans",
          Doctorate: "Doktora",
        },
      },
    ],
  },
  {
    title: "İş",
    fields: [
      { name: "hireDate", label: "İşe giriş tarihi", type: "date", required: true, show: formatDate },
      { name: "terminationDate", label: "İşten ayrılış tarihi", type: "date", hint: "Yalnız ayrılan personelde, son çalışma günü.", show: formatDate },
      { name: "terminationReason", label: "SGK ayrılış nedeni", codes: "terminationReasons", hint: "İşten ayrılış bildirgesindeki neden. Sonra da yazılabilir." },
      { name: "jobTitle", label: "Görev" },
      { name: "department", label: "Bölüm" },
      { name: "occupationCode", label: "SGK meslek kodu", occupation: true, hint: "Listeden arayıp seçin." },
      { name: "contractType", label: "Sözleşme türü", options: { Indefinite: "Belirsiz süreli", FixedTerm: "Belirli süreli" } },
      { name: "workType", label: "Çalışma şekli", options: { FullTime: "Tam zamanlı", PartTime: "Kısmi zamanlı", Remote: "Uzaktan" } },
      { name: "iban", label: "IBAN", hint: "Ücretin yattığı hesap.", show: (value) => value.replace(/(.{4})(?=.)/g, "$1 ") },
    ],
  },
  {
    title: "İletişim",
    fields: [
      { name: "phone", label: "Telefon", type: "tel" },
      { name: "email", label: "E-posta", type: "email" },
      { name: "address", label: "Adres" },
      { name: "emergencyContactName", label: "Acil durumda aranacak kişi" },
      { name: "emergencyContactPhone", label: "Acil durum telefonu", type: "tel" },
    ],
  },
];

/** Kartta aynı adla duran alanlar; önceki dönemler de bunlarla çizilir. */
export const fieldsNamed = (names: CardField["name"][]) =>
  cardSections.flatMap((section) => section.fields).filter(({ name }) => names.includes(name));

/** Sunucunun doğrulama hatasındaki alan adı. */
export const serverField = (name: keyof EmployeeCard) => `Employee.${name[0]!.toUpperCase()}${name.slice(1)}`;

export const nameCode = ({ code, name }: { code: string; name?: string }) => (name ? `${code} - ${name}` : code);

/** Kod listesi henüz gelmediyse kodun kendisi görünür. */
export const displayValue = ({ name, options, codes, show }: CardField, card: Partial<EmployeeCard>, lists?: EmployeeCodes) => {
  const value = card[name];
  if (!value) return null;
  const listed = codes && lists?.[codes].find(({ code }) => code === value);
  if (listed) return nameCode(listed);
  return options?.[value] ?? show?.(value) ?? value;
};
