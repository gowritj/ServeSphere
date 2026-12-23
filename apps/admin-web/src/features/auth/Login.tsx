import { useTranslation } from "react-i18next";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { ArrowRight } from "lucide-react";
import { login } from "./session";
const schema = z.object({
  tenantSlug: z.string().trim().min(1, "required"),
  email: z.string().trim().email("invalidEmail"),
  password: z.string().min(1, "required"),
});
export function Login() {
  const { t } = useTranslation();
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<z.infer<typeof schema>>({ resolver: zodResolver(schema) });
  const submit = handleSubmit(async (values) => {
    try {
      await login(values);
    } catch {
      setError("root", { type: "login" });
    }
  });
  return (
    <form
      noValidate
      onSubmit={submit}
      className="mx-auto my-10 w-full max-w-md rounded-3xl border border-stone-200 bg-white p-7 shadow-sm sm:p-10"
    >
      <p className="mb-3 text-xs font-bold tracking-wide text-teal-700">
        {t("admin")}
      </p>
      <h1 className="text-3xl font-semibold">{t("title")}</h1>
      <p className="mt-2 mb-8 text-stone-600">{t("intro")}</p>
      {(["tenantSlug", "email", "password"] as const).map((name) => (
        <div key={name} className="mb-5 text-sm font-medium">
          <label htmlFor={name}>{t(name)}</label>
          <input
            id={name}
            {...register(name)}
            aria-invalid={!!errors[name]}
            aria-describedby={errors[name] ? name + "-error" : undefined}
            className="mt-2 block w-full rounded-xl border border-stone-300 px-4 py-3 text-start outline-teal-700"
            required
            autoComplete={
              name === "email"
                ? "username"
                : name === "password"
                  ? "current-password"
                  : "organization"
            }
            type={name === "tenantSlug" ? "text" : name}
          />
          {errors[name] && (
            <p id={name + "-error"} className="mt-1 text-red-700">
              {t(errors[name].message ?? "required")}
            </p>
          )}
        </div>
      ))}
      {errors.root && (
        <p role="alert" className="mb-4 text-sm text-red-700">
          {t("denied")}
        </p>
      )}
      <button
        disabled={isSubmitting}
        className="flex w-full items-center justify-center gap-3 rounded-xl bg-teal-800 p-3 font-semibold text-white hover:bg-teal-900 disabled:opacity-60"
      >
        {t(isSubmitting ? "loading" : "login")}
        <ArrowRight className="rtl:rotate-180" size={18} />
      </button>
    </form>
  );
}
