import { Navigate, type RouteObject } from "react-router";
import { AcceptInvitePage } from "./auth/AcceptInvitePage";
import { ForgotPasswordPage } from "./auth/ForgotPasswordPage";
import { LoginPage } from "./auth/LoginPage";
import { ResetPasswordPage } from "./auth/ResetPasswordPage";
import { TwoFactorSetupPage } from "./auth/TwoFactorSetupPage";
import { RequireSession, RequireTwoFactor } from "./auth/guards";
import { CompaniesPage } from "./firma/CompaniesPage";
import { CompanyFrame } from "./firma/CompanyFrame";
import { CompanyHome } from "./firma/CompanyHome";
import { paths } from "./paths";
import { Button, ButtonLink } from "./ui/Button";
import { Message } from "./ui/Message";

const notFound = <Message title="Sayfa bulunamadı" actions={<ButtonLink to={paths.home}>Başa dön</ButtonLink>} />;

const Crashed = () => (
  <main className="ez-page__main">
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
              {
                path: "/app/f/:companyId",
                element: <CompanyFrame />,
                children: [
                  { index: true, element: <CompanyHome /> },
                  { path: "*", element: notFound },
                ],
              },
            ],
          },
        ],
      },
      { path: "*", element: <main className="ez-page__main">{notFound}</main> },
    ],
  },
];
