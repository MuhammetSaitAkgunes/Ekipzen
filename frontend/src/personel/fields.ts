import type { EmployeeCard, EmployeeCodes } from "../api/employees";
import { formatDate } from "../ui/dates";
import type { IconName } from "../ui/Icon";

export type CardField = {
  name: keyof EmployeeCard;
  label: string;
  /** Kartta okunurken adının yanında. */
  icon: IconName;
  type?: "text" | "date" | "tel" | "email";
  options?: Record<string, string>;
  /** Yalnız kartta zaten yazılıysa görünen, yeniden seçilemeyen seçenekler. */
  legacy?: string[];
  /** Seçenekleri sunucudan gelen resmî liste. */
  codes?: keyof EmployeeCodes;
  /** SGK meslek kodu: arayarak seçilir, okunurken mesleğin adı da görünür. */
  occupation?: true;
  required?: boolean;
  /** Boş olması eksik sayılmaz. */
  optional?: true;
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
      { name: "firstName", icon: "person", label: "Ad", required: true },
      { name: "lastName", icon: "person", label: "Soyad", required: true },
      { name: "nationalId", icon: "idCard", label: "TC kimlik no", inputMode: "numeric", hint: "Yabancı uyrukluda 99 ile başlayan kimlik numarası." },
      { name: "birthDate", icon: "calendar", label: "Doğum tarihi", type: "date", show: formatDate },
      { name: "gender", icon: "person", label: "Cinsiyet", options: { Female: "Kadın", Male: "Erkek" } },
      {
        name: "educationLevel",
        icon: "document",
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
      { name: "hireDate", icon: "enter", label: "İşe giriş tarihi", type: "date", required: true, show: formatDate },
      { name: "terminationDate", icon: "personOut", label: "İşten ayrılış tarihi", type: "date", hint: "Yalnız ayrılan personelde, son çalışma günü.", show: formatDate },
      { name: "terminationReason", icon: "personOut", label: "SGK ayrılış nedeni", codes: "terminationReasons", hint: "İşten ayrılış bildirgesindeki neden. Sonra da yazılabilir." },
      { name: "jobTitle", icon: "star", label: "Görev" },
      { name: "department", icon: "team", label: "Bölüm" },
      { name: "occupationCode", icon: "star", label: "SGK meslek kodu", occupation: true, hint: "Listeden arayıp seçin." },
      { name: "contractType", icon: "signature", label: "Sözleşme türü", options: { Indefinite: "Belirsiz süreli", FixedTerm: "Belirli süreli" } },
      { name: "workType", icon: "clock", label: "Çalışma şekli", options: { FullTime: "Tam zamanlı", PartTime: "Kısmi zamanlı", Remote: "Uzaktan" } },
      { name: "iban", icon: "pay", label: "IBAN", hint: "Ücretin yattığı hesap.", show: (value) => value.replace(/(.{4})(?=.)/g, "$1 ") },
      { name: "bankName", icon: "pay", label: "Banka", optional: true },
      { name: "bankBranch", icon: "pay", label: "Banka şubesi", optional: true, hint: "Adı ya da kodu." },
      { name: "bankAccountNumber", icon: "pay", label: "Hesap no", optional: true, hint: "IBAN varsa gerekmez." },
      { name: "insuranceNumber", icon: "idCard", label: "SGK sicil no", optional: true, hint: "Çoğu kişide TC kimlik no ile aynıdır." },
    ],
  },
  {
    title: "İletişim",
    fields: [
      { name: "phone", icon: "phone", label: "Telefon", type: "tel" },
      { name: "email", icon: "mail", label: "E-posta", type: "email" },
      { name: "address", icon: "home", label: "Adres" },
      { name: "emergencyContactName", icon: "heart", label: "Acil durumda aranacak kişi" },
      { name: "emergencyContactPhone", icon: "phone", label: "Acil durum telefonu", type: "tel" },
    ],
  },
];

const cardFields = cardSections.flatMap((section) => section.fields);

/** Kartta aynı adla duran alanlar, verilen sırayla. */
export const fieldsNamed = (names: CardField["name"][]) => names.map((name) => cardFields.find((field) => field.name === name)!);

/** Çalışanda boş olması doğal alanlar. */
const leavingFields: CardField["name"][] = ["terminationDate", "terminationReason"];

/** Kartta henüz yazılmamış bilgiler. */
export const countBlanks = (card: EmployeeCard) =>
  cardFields.filter(({ name, optional }) => !optional && !card[name] && (card.terminationDate || !leavingFields.includes(name))).length;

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
