import { Navigate, type RouteObject } from "react-router";
import { AcceptInvitePage } from "./auth/AcceptInvitePage";
import { ForgotPasswordPage } from "./auth/ForgotPasswordPage";
import { LoginPage } from "./auth/LoginPage";
import { ResetPasswordPage } from "./auth/ResetPasswordPage";
import { TwoFactorSetupPage } from "./auth/TwoFactorSetupPage";
import { RequireSession, RequireTwoFactor } from "./auth/guards";
import { MyDocumentsPage } from "./ben/MyDocumentsPage";
import { MyFrame } from "./ben/MyFrame";
import { MyLeavesPage } from "./ben/MyLeavesPage";
import { MyPayslipsPage } from "./ben/MyPayslipsPage";
import { PayrollPage } from "./bordro/PayrollPage";
import { PayrollPersonPage } from "./bordro/PayrollPersonPage";
import { PayrollFilesPage } from "./dosyalar/PayrollFilesPage";
import { AllGapsPage } from "./eksikler/AllGapsPage";
import { CompanyGapsPage } from "./eksikler/CompanyGapsPage";
import { DocumentOpeningsPage } from "./erisim/DocumentOpeningsPage";
import { CompaniesPage } from "./firma/CompaniesPage";
import { CompanyFrame } from "./firma/CompanyFrame";
import { CompanyHome } from "./firma/CompanyHome";
import { SubmissionsPage } from "./gelen/SubmissionsPage";
import { ReminderSettingsPage } from "./hatirlatmalar/ReminderSettingsPage";
import { PayRulesPage } from "./hesap/PayRulesPage";
import { LeavesPage } from "./izin/LeavesPage";
import { WorkPatternsPage } from "./izin/WorkPatternsPage";
import { ClosingPage } from "./kapanis/ClosingPage";
import { AdvisorPanelPage } from "./panel/AdvisorPanelPage";
import { paths } from "./paths";
import { ImportPage } from "./personel/aktar/ImportPage";
import { EditEmployeePage } from "./personel/EditEmployeePage";
import { EmployeePage } from "./personel/EmployeePage";
import { EmployeesPage } from "./personel/EmployeesPage";
import { NewEmployeePage } from "./personel/NewEmployeePage";
import { RehirePage } from "./personel/RehirePage";
import { EmployeeTimesheetPage } from "./puantaj/EmployeeTimesheetPage";
import { TimesheetPage } from "./puantaj/TimesheetPage";
import { RetentionPage } from "./saklama/RetentionPage";
import { ExpiringDocumentsPage } from "./sureler/ExpiringDocumentsPage";
import { Button, ButtonLink } from "./ui/Button";
import { Message } from "./ui/Message";

const notFound = <Message title="Sayfa bulunamadı" actions={<ButtonLink to={paths.home}>Başa dön</ButtonLink>} />;

const Crashed = () => (
  <main className="ez-main">
    <Message title="Beklenmeyen bir hata oluştu" actions={<Button onClick={() => window.location.reload()}>Sayfayı yenile</Button>} />
  </main>
);

export const routes: RouteObject[] = [
  {
    errorElement: <Crashed />,
    children: [
      { path: "/", element: <Navigate to={paths.home} replace /> },
      { path: paths.login, element: <LoginPage /> },
      { path: paths.invite, element: <AcceptInvitePage /> },
      { path: paths.forgotPassword, element: <ForgotPasswordPage /> },
      { path: paths.resetPassword, element: <ResetPasswordPage /> },
      {
        element: <RequireSession />,
        children: [
          { path: paths.twoFactorSetup, element: <TwoFactorSetupPage /> },
          {
            element: <RequireTwoFactor />,
            children: [
              { path: paths.home, element: <CompaniesPage /> },
              { path: paths.allGaps, element: <AllGapsPage /> },
              { path: paths.advisorPanel, element: <AdvisorPanelPage /> },
              { path: paths.reminders, element: <ReminderSettingsPage /> },
              { path: paths.expiringDocuments, element: <ExpiringDocumentsPage /> },
              {
                path: "/app/f/:companyId/ben",
                element: <MyFrame />,
                children: [
                  { index: true, element: <MyLeavesPage /> },
                  { path: "belgeler", element: <MyDocumentsPage /> },
                  { path: "bordrolar", element: <MyPayslipsPage /> },
                  { path: "*", element: notFound },
                ],
              },
              {
                path: "/app/f/:companyId",
                element: <CompanyFrame />,
                children: [
                  { index: true, element: <CompanyHome /> },
                  { path: "eksik-belgeler", element: <CompanyGapsPage /> },
                  { path: "gelen-belgeler", element: <SubmissionsPage /> },
                  { path: "belge-erisimleri", element: <DocumentOpeningsPage /> },
                  { path: "saklama-suresi", element: <RetentionPage /> },
                  { path: "izinler", element: <LeavesPage /> },
                  { path: "calisma-duzeni", element: <WorkPatternsPage /> },
                  { path: "hesap-kurallari", element: <PayRulesPage /> },
                  { path: "puantaj", element: <TimesheetPage /> },
                  { path: "puantaj/:employeeId", element: <EmployeeTimesheetPage /> },
                  { path: "ay-kapanisi", element: <ClosingPage /> },
                  { path: "bordro", element: <PayrollPage /> },
                  { path: "bordro/:employeeId", element: <PayrollPersonPage /> },
                  { path: "dosyalar", element: <PayrollFilesPage /> },
                  { path: "personel", element: <EmployeesPage /> },
                  { path: "personel/yeni", element: <NewEmployeePage /> },
                  { path: "personel/aktar", element: <ImportPage /> },
                  { path: "personel/:employeeId", element: <EmployeePage /> },
                  { path: "personel/:employeeId/duzelt", element: <EditEmployeePage /> },
                  { path: "personel/:employeeId/yeniden-ise-al", element: <RehirePage /> },
                  { path: "*", element: notFound },
                ],
              },
            ],
          },
        ],
      },
      { path: "*", element: <main className="ez-main">{notFound}</main> },
    ],
  },
];
