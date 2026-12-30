import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { createBrowserRouter } from "react-router";
import { RouterProvider } from "react-router/dom";
import { loadSession } from "./api/session";
import { routes } from "./routes";
import "@fontsource-variable/plus-jakarta-sans/wght.css";
import "./styles/tokens.css";
import "./styles/base.css";
import "./styles/ui.css";
import "./styles/lists.css";
import "./styles/hero.css";
import "./styles/frame.css";
import "./styles/closing.css";
import "./styles/panel.css";
import "./styles/card.css";
import "./styles/months.css";
import "./styles/retention.css";
import "./styles/me.css";

// Oturum okunmadan çizilen ilk ekran, girmiş kişiyi giriş sayfasına atardı.
await loadSession();

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <RouterProvider router={createBrowserRouter(routes)} />
  </StrictMode>,
);
