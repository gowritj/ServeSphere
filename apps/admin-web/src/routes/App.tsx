import { subscribe, snapshot, restore, logout } from "../features/auth/session";
import { useState, useEffect, useSyncExternalStore } from "react";
import { useTranslation } from "react-i18next";
import { useQueryClient } from "@tanstack/react-query";
import { NavLink, Routes, Route, Navigate } from "react-router-dom";
import { CookingPot } from "lucide-react";
import { Language } from "../components/Language";
import { Login } from "../features/auth/Login";
import { Menu } from "../features/menu";
import { Orders } from "../features/orders";
export function App() {
  const { t } = useTranslation();
  const client = useQueryClient();
  const session = useSyncExternalStore(subscribe, snapshot);
  const [ready, setReady] = useState(false);
  useEffect(() => {
    const unsubscribe = subscribe(() => {
      if (!snapshot()) client.clear();
    });
    void restore().finally(() => setReady(true));
    return unsubscribe;
  }, [client]);
  if (!ready) return <p role="status">{t("loading")}</p>;
  return (
    <div className="mx-auto max-w-5xl px-5 text-start">
      <header className="flex flex-wrap items-center gap-3 py-6">
        <div className="me-auto flex items-center gap-2 text-xl font-bold">
          <CookingPot
            className="rounded-xl bg-teal-800 p-2 text-white"
            size={40}
          />
          ServeSphere
        </div>
        <Language />
        {session && (
          <button
            onClick={() => {
              void logout();
            }}
          >
            {t("logout")}
          </button>
        )}
      </header>
      <main>
        {session ? (
          <>
            <nav className="mb-6 flex gap-6">
              {(session.canManage ? ["orders", "menu"] : ["orders"]).map(
                (key) => (
                  <NavLink
                    className={({ isActive }) =>
                      isActive
                        ? "border-b-2 border-teal-700 pb-2 font-bold text-teal-800"
                        : ""
                    }
                    key={key}
                    to={"/" + key}
                  >
                    {t(key)}
                  </NavLink>
                ),
              )}
            </nav>
            <Routes>
              {session.canManage && (
                <Route path="/menu" element={<Menu {...session} />} />
              )}
              <Route path="/orders" element={<Orders {...session} />} />
              <Route path="*" element={<Navigate replace to="/orders" />} />
            </Routes>
          </>
        ) : (
          <Login />
        )}
      </main>
    </div>
  );
}
