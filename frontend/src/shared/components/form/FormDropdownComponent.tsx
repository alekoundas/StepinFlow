import LabelComponent from "@/shared/components/LabelComponent";

import { classNames } from "primereact/utils";
import { useController, type FieldValues, type Path } from "react-hook-form";
import {
  Dropdown,
  type DropdownFilterEvent,
  type DropdownProps,
} from "primereact/dropdown";
import { useQuery } from "@tanstack/react-query";
import { useMemo, useState, type ReactNode } from "react";

interface BaseProps<TForm extends FieldValues, T> {
  fieldName: Path<TForm>;
  labelText: string;
  placeholderText?: string;
  hintText?: string;
  isDisabled?: boolean;
  isRequired?: boolean;
  className?: string;
  classNameContainer?: string;
  defaultValue?: any;

  // Display & value extraction
  optionLabel?: keyof T | ((item: T) => string);
  optionValue?: keyof T | ((item: T) => any);

  itemTemplate?: (item: T) => ReactNode;
  valueTemplate?: (option: T | null, props: DropdownProps) => ReactNode;

  /** Beside the dropdown, such as New. The hint and the error go under both. */
  action?: ReactNode;

  /**
   * Fires after the field is set, with the option behind the value. For callers that need more
   * than the id — filling a name field from the picked label, say.
   */
  onChanged?: (value: number | string | null, option: T | undefined) => void;

  // Filtering
  filter?: boolean;
  filterBy?: string;
}

type LocalProps<TForm extends FieldValues, T> = BaseProps<TForm, T> & {
  mode: "local";
  options: T[];
  queryKey?: never;
  queryFn?: never;
};

type RemoteProps<TForm extends FieldValues, T> = BaseProps<TForm, T> & {
  mode: "remote";
  options?: never;
  queryKey: readonly unknown[];
  queryFn: (filter?: string) => Promise<T[]>;

  /**
   * Overrides the global five minute cache. Lookups of live state — open windows, connected
   * monitors — are stale the moment they are fetched, so they pass 0.
   */
  staleTime?: number;
};

export function FormDropdownComponent<TForm extends FieldValues, T>({
  fieldName,
  labelText,
  placeholderText = "Select...",
  hintText,
  isDisabled = false,
  isRequired = false,
  filter = true,
  filterBy,
  optionLabel,
  optionValue,
  classNameContainer,
  defaultValue,

  // Actionns
  itemTemplate,
  valueTemplate,
  onChanged,
  action,

  ...props // Rest of props includes either local or remote specific props
}: LocalProps<TForm, T> | RemoteProps<TForm, T>) {
  const [filterValue, setFilterValue] = useState("");

  const {
    field: { value, onChange, onBlur, ref },
    fieldState: { invalid, error },
  } = useController<TForm>({ name: fieldName });

  const showClear =
    !isRequired && value !== null && value !== undefined && value !== "";

  // Local or Remote data
  const isRemote = "mode" in props && props.mode === "remote";

  const {
    data: remoteData,
    isLoading,
    error: lookupError,
  } = useQuery({
    queryKey: isRemote ? [...props.queryKey, filterValue] : ["dummy"],
    queryFn: isRemote
      ? () => props.queryFn(filterValue)
      : () => Promise.resolve([]),
    enabled: isRemote,
    staleTime: isRemote ? props.staleTime : undefined,
    retry: false,
  });

  const options = useMemo(() => {
    if (!isRemote) return (props as LocalProps<any, any>).options;
    return remoteData ?? [];
  }, [isRemote, props, remoteData]);

  const onFilter = (e: DropdownFilterEvent) => {
    setFilterValue(e.filter ?? "");
  };

  const handleChange = (value: number | string | null): void => {
    onChange(value ?? defaultValue ?? null);

    if (!onChanged) return;

    const valueOf = (item: T): unknown => {
      if (typeof optionValue === "function") return optionValue(item);
      if (optionValue !== undefined) return item[optionValue as keyof T];
      return item;
    };

    onChanged(
      value,
      (options as T[]).find((item) => valueOf(item) === value),
    );
  };

  // Helper to get display value
  // const getOptionLabel = (item: T): string => {
  //   if (!item) return "";
  //   if (typeof optionLabel === "function") return optionLabel(item);
  //   if (typeof optionLabel === "string" && typeof item === "object")
  //     return (item as any)[optionLabel] ?? String(item);
  //   return String(item);
  // };

  // const getOptionValue = (item: T) => {
  //   if (typeof optionValue === "function") return optionValue(item);
  //   if (typeof optionValue === "string" && typeof item === "object")
  //     return (item as any)[optionValue];
  //   return item;
  // };

  const dropdown = (
    <Dropdown
      ref={ref}
      value={value}
      onChange={(e) => handleChange(e.value)}
      onBlur={onBlur}
      options={options}
      optionLabel={typeof optionLabel === "string" ? optionLabel : undefined}
      optionValue={typeof optionValue === "string" ? optionValue : undefined}
      disabled={isDisabled}
      placeholder={placeholderText}
      className={classNames(action ? "flex-1 min-w-0" : "w-full", {
        "p-invalid": invalid,
      })}
      itemTemplate={itemTemplate}
      valueTemplate={valueTemplate}
      loading={isRemote ? isLoading : false}
      filter={filter}
      filterDelay={300}
      onFilter={onFilter}
      filterBy={filterBy}
      showClear={showClear}
      focusInputRef={ref as any} // PrimeReact RHF recommendation
    />
  );

  return (
    <>
      <div className={classNames("field", classNameContainer)}>
        <LabelComponent
          text={labelText}
          weight="bold"
          isRequired={isRequired}
        />

        {action ? (
          <div className="flex align-items-center gap-3">
            {dropdown}
            {action}
          </div>
        ) : (
          dropdown
        )}
        <LabelComponent
          text={hintText ?? ""}
          weight="bold"
          size="xs"
          hidden={hintText === undefined}
        />
        <LabelComponent
          text={lookupError?.message ?? ""}
          weight="normal"
          size="sm"
          hidden={!lookupError}
          color="error"
          className="mt-1"
        />
        <LabelComponent
          text={error?.message ?? ""}
          weight="normal"
          size="sm"
          hidden={error?.message === undefined}
          color="error"
          className="mt-1"
        />
      </div>
    </>
  );
}
