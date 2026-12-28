import { useOpenCompany } from "../firma/CompanyFrame";
import { PayRulesSection } from "./PayRulesSection";

export function PayRulesPage() {
  const { id: companyId } = useOpenCompany();
  return (
    <>
      <h1>Hesap kuralları</h1>
      <p className="ez-hint">
        Puantajdaki fazla çalışma, tatil çalışması ve yemek bu değerlerle hesaplanır. Bir personelin değeri farklıysa onu kişinin kendi sayfasında yazın.
      </p>
      <PayRulesSection owner={{ companyId }} title="Firmanın kuralları" />
    </>
  );
}
