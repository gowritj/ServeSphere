import { useTranslation } from "react-i18next";
export function Page({
  rows,
  loading,
  error,
}: {
  rows: { id?: string; label?: string | null; amount?: number }[];
  loading: boolean;
  error: boolean;
}) {
  const { t, i18n } = useTranslation();
  const money = new Intl.NumberFormat(i18n.language, {
    style: "currency",
    currency: "AED",
  });
  if (error || loading || !rows.length)
    return (
      <p role="status">{t(error ? "error" : loading ? "loading" : "empty")}</p>
    );
  return (
    <ul className="divide-y divide-stone-200 rounded-xl border border-stone-200 bg-white">
      {rows.map((row) => (
        <li className="flex justify-between gap-4 p-5" key={row.id}>
          <span>{row.label}</span>
          <span>{row.amount != null && money.format(row.amount)}</span>
        </li>
      ))}
    </ul>
  );
}
