import { useOpenCompany } from "../firma/CompanyFrame";
import { Hero } from "../ui/Hero";
import { PayRulesSection } from "./PayRulesSection";

export function PayRulesPage() {
  const { id: companyId } = useOpenCompany();
  return (
    <>
      <Hero
        title="Hesap kuralları"
        lead={<p>Fazla çalışma, tatil çalışması ve yemek bu değerlerle hesaplanır.</p>}
        help={<p>Bir personelin değeri farklıysa onu kişinin kendi kartında yazın.</p>}
      />
      <PayRulesSection owner={{ companyId }} title="Firmanın kuralları" />
    </>
  );
}
