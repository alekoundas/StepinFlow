import { useState } from "react";
import { Tag } from "primereact/tag";

import LabelComponent from "@/shared/components/LabelComponent";
import IconComponent from "@/shared/components/IconComponent";

interface Props {
  icon: string;
  title: string;
  description: string;
  tag?: string;

  /** Why it cannot be picked now, said on the card. Null or absent leaves it pickable. */
  disabledReason?: string | null;
  onSelect: () => void;
  children?: React.ReactNode;
}

/** One answer in a dialog that asks how to do something, picked by clicking the whole card. */
export function ChoiceCardComponent({ icon, title, description, tag, disabledReason, onSelect, children }: Props) {
  const [isHovered, setIsHovered] = useState(false);

  const isDisabled = !!disabledReason;
  const isLit = isHovered && !isDisabled;

  return (
    <div
      onClick={isDisabled ? undefined : onSelect}
      onMouseEnter={() => setIsHovered(true)}
      onMouseLeave={() => setIsHovered(false)}
      aria-disabled={isDisabled}
      className={`flex align-items-start gap-3 border-1 border-round p-3 ${isDisabled ? "cursor-auto" : "cursor-pointer"}`}
      style={{
        borderColor: isLit ? "var(--primary-color)" : "var(--surface-border)",
        background: isLit ? "var(--highlight-bg)" : "var(--surface-ground)",
        opacity: isDisabled ? 0.6 : undefined,
      }}
    >
      <IconComponent
        name={icon}
        className={isLit ? "text-primary" : "text-color-secondary"}
      />

      <div className="flex flex-column gap-1">
        <div className="flex align-items-center gap-2">
          <LabelComponent
            text={title}
            weight="semibold"
            color={isLit ? "primary" : undefined}
          />
          {tag && (
            <Tag
              value={tag}
              severity="warning"
            />
          )}
        </div>
        <LabelComponent
          text={description}
          size="sm"
          color="secondary"
        />
        {disabledReason && (
          <LabelComponent
            text={disabledReason}
            size="sm"
            color="warning"
          />
        )}
        {children}
      </div>
    </div>
  );
}
