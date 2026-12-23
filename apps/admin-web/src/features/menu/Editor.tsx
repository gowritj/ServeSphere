import { useEffect, useRef, useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { branches, save, type Category, type Entry, type Kind } from "./data";
export type Action = { entry: Entry; remove: boolean };
type Props = Action & {
  tenant: string;
  kind: Kind;
  options: Category[];
  close: () => void;
  done: () => Promise<void>;
};
const fields = [
  "nameEn",
  "nameAr",
  "descriptionEn",
  "descriptionAr",
  "price",
  "categoryId",
  "branchId",
  "sortOrder",
  "isActive",
  "isAvailable",
] as const;
type Errors = Record<string, string>;
function validation(problem: unknown, fallback: string) {
  const p = problem as {
    errors?: Record<string, string[] | string>;
    detail?: string;
    title?: string;
  };
  const result: Errors = {};
  for (const [key, value] of Object.entries(p?.errors ?? {})) {
    const name = fields.find(
      (field) =>
        field.toLowerCase() ===
        key.split(".").pop()?.replaceAll("_", "").toLowerCase(),
    );
    result[name ?? "root"] = Array.isArray(value) ? value.join(" ") : value;
  }
  if (!Object.keys(result).length)
    result.root = p?.detail || p?.title || fallback;
  return result;
}
export function Editor({
  entry,
  remove,
  tenant,
  kind,
  options,
  close,
  done,
}: Props) {
  const { t, i18n } = useTranslation();
  const dialog = useRef<HTMLDialogElement>(null);
  const item = kind === "items";
  const [errors, setErrors] = useState<Errors>({});
  const branch = useQuery({
    queryKey: [tenant, "menu", "branches"],
    queryFn: branches,
    enabled: !item && !remove,
  });
  const mutation = useMutation({
    mutationFn: save,
    onSuccess: done,
    onError: (error) => setErrors(validation(error, t("writeFailed"))),
  });
  useEffect(() => {
    const node = dialog.current!;
    node.showModal();
    return () => node.close();
  }, []);
  function submit(form: HTMLFormElement) {
    setErrors({});
    const id = entry.id;
    if (remove && id) return mutation.mutate({ kind, id });
    const values = new FormData(form);
    const get = (name: string) => String(values.get(name) ?? "").trim();
    const common = {
      nameEn: get("nameEn"),
      nameAr: get("nameAr"),
      descriptionEn: get("descriptionEn"),
      descriptionAr: get("descriptionAr"),
    };
    const invalid: Errors = {};
    for (const name of ["nameEn", "nameAr", item ? "categoryId" : "branchId"])
      if (!get(name)) invalid[name] = t("required");
    if (item && !/^\d{1,10}(\.\d{1,2})?$/.test(get("price")))
      invalid.price = t("priceError");
    if (
      !item &&
      (!/^\d+$/.test(get("sortOrder")) || Number(get("sortOrder")) > 2147483647)
    )
      invalid.sortOrder = t("sortError");
    if (Object.keys(invalid).length) return setErrors(invalid);
    if (item)
      mutation.mutate({
        kind: "items",
        id,
        body: {
          ...common,
          price: Number(get("price")),
          categoryId: get("categoryId"),
          isAvailable: values.has("isAvailable"),
        },
      });
    else
      mutation.mutate({
        kind: "categories",
        id,
        body: {
          ...common,
          branchId: get("branchId"),
          sortOrder: Number(get("sortOrder")),
          isActive: values.has("isActive"),
        },
      });
  }
  const status = item ? "isAvailable" : "isActive";
  const reference = item ? "categoryId" : "branchId";
  const number = item ? "price" : "sortOrder";
  const props = (key: string) => ({
    name: key,
    id: key,
    "aria-invalid": !!errors[key],
    "aria-describedby": errors[key] ? key + "-error" : undefined,
    className:
      "mt-1 w-full rounded-lg border border-stone-300 px-3 py-2 text-start",
  });
  const message = (key: string) =>
    errors[key] && (
      <span role="alert" id={key + "-error"} className="block text-red-700">
        {errors[key]}
      </span>
    );
  return (
    <dialog
      ref={dialog}
      aria-labelledby="editor-title"
      className="m-auto w-[min(92vw,36rem)] rounded-2xl p-6 text-start shadow-xl backdrop:bg-stone-950/40"
      onCancel={(e) => {
        e.preventDefault();
        if (!mutation.isPending) close();
      }}
    >
      <form
        noValidate
        onSubmit={(e) => {
          e.preventDefault();
          submit(e.currentTarget);
        }}
      >
        <h2 id="editor-title" className="mb-5 text-xl font-semibold">
          {t(
            remove
              ? "confirmDelete"
              : entry.id
                ? "edit"
                : item
                  ? "addItem"
                  : "addCategory",
          )}
        </h2>
        {remove ? (
          <p>
            {t("irreversible")}{" "}
            <bdi>
              {entry.nameEn} / {entry.nameAr}
            </bdi>
          </p>
        ) : (
          <fieldset
            disabled={mutation.isPending}
            className="grid gap-4 text-sm sm:grid-cols-2"
          >
            {(
              ["nameEn", "nameAr", "descriptionEn", "descriptionAr"] as const
            ).map((key) => {
              const input = {
                ...props(key),
                dir: key.endsWith("Ar") ? "rtl" : "ltr",
                defaultValue: entry[key] ?? "",
              };
              return (
                <div key={key}>
                  <label htmlFor={key}>{t(key)}</label>
                  {key.startsWith("name") ? (
                    <input {...input} required maxLength={item ? 200 : 120} />
                  ) : (
                    <textarea {...input} maxLength={2000} />
                  )}
                  {message(key)}
                </div>
              );
            })}
            <div>
              <label htmlFor={reference}>{t(reference)}</label>
              {!item && branch.isPending ? (
                <p>{t("loading")}</p>
              ) : !item && branch.isError ? (
                <button type="button" onClick={() => void branch.refetch()}>
                  {t("retry")}
                </button>
              ) : (
                <select
                  {...props(reference)}
                  required
                  defaultValue={entry[reference] ?? ""}
                >
                  <option value="">{t("choose")}</option>
                  {item
                    ? options.map((c) => (
                        <option key={c.id} value={c.id}>
                          {i18n.language === "ar" ? c.nameAr : c.nameEn}
                        </option>
                      ))
                    : branch.data?.map((b) => (
                        <option key={b.id} value={b.id}>
                          {b.name}
                        </option>
                      ))}
                </select>
              )}
              {message(reference)}
            </div>
            <div>
              <label htmlFor={number}>{t(number)}</label>
              <input
                {...props(number)}
                type="number"
                required
                min="0"
                step={item ? "0.01" : "1"}
                defaultValue={entry[number] ?? (item ? "" : 0)}
              />
              {message(number)}
            </div>
            <div>
              <label>
                <input
                  type="checkbox"
                  className="me-2"
                  name={status}
                  defaultChecked={entry[status] ?? true}
                />
                {t(status)}
              </label>
              {message(status)}
            </div>
          </fieldset>
        )}
        {message("root")}
        <div className="mt-6 flex justify-end gap-4">
          <button type="button" disabled={mutation.isPending} onClick={close}>
            {t("cancel")}
          </button>
          <button
            disabled={mutation.isPending}
            className={
              "rounded-lg px-5 py-2 text-white disabled:opacity-50 " +
              (remove ? "bg-red-700" : "bg-teal-800")
            }
          >
            {t(mutation.isPending ? "loading" : remove ? "delete" : "save")}
          </button>
        </div>
      </form>
    </dialog>
  );
}
