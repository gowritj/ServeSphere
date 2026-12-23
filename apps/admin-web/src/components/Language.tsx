import { Languages } from "lucide-react";
import { useTranslation } from "react-i18next";
export function Language() {
  const { i18n } = useTranslation();
  const arabic = i18n.language === "ar";
  return (
    <button
      className="inline-flex gap-2 items-center rounded-full border border-stone-300 bg-white px-4 py-2 text-sm hover:bg-stone-100"
      onClick={() => void i18n.changeLanguage(arabic ? "en" : "ar")}
    >
      <Languages size={17} />
      {arabic ? "English" : "العربية"}
    </button>
  );
}
