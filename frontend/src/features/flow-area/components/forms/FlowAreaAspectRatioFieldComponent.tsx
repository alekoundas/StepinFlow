import { useState } from "react";
import { Dropdown } from "primereact/dropdown";
import { classNames } from "primereact/utils";
import { useController } from "react-hook-form";

import LabelComponent from "@/shared/components/LabelComponent";

const SHAPES = ["16:9", "16:10", "21:9", "4:3", "1:1", "9:16"];

// 16:9, as picked or typed.
const SHAPE_PATTERN = /^\s*(\d{1,4})\s*:\s*(\d{1,4})\s*$/;

interface Props {
  isDisabled?: boolean;
}

/**
 * The shape of a game's picture, for an area whose contents scale with its size: the game draws in
 * the largest rectangle of this shape that fits its window. Picked from the list, or typed as
 * width:height. What cannot be read is saved as 0:0, which the schema refuses.
 */
export default function FlowAreaAspectRatioFieldComponent({ isDisabled = false }: Props) {
  const width = useController({ name: "aspectRatioWidth" });
  const height = useController({ name: "aspectRatioHeight" });

  const saved = `${width.field.value}:${height.field.value}`;
  const [text, setText] = useState(saved);
  const [textOf, setTextOf] = useState(saved);

  // A load or a reset writes the fields. What is half typed stays as typed.
  if (saved !== textOf) {
    setTextOf(saved);
    if (width.field.value > 0 && height.field.value > 0) setText(saved);
  }

  const error = width.fieldState.error ?? height.fieldState.error;

  return (
    <div className="field">
      <LabelComponent
        text="Aspect ratio"
        weight="bold"
        isRequired={true}
      />

      <Dropdown
        value={text}
        options={SHAPES}
        editable={true}
        disabled={isDisabled}
        onBlur={width.field.onBlur}
        onChange={(e) => {
          const typed = String(e.value ?? "");
          setText(typed);

          const match = SHAPE_PATTERN.exec(typed);
          width.field.onChange(match ? Number(match[1]) : 0);
          height.field.onChange(match ? Number(match[2]) : 0);
        }}
        className={classNames("w-full", { "p-invalid": error !== undefined })}
      />

      <LabelComponent
        text="The shape of the game's picture. Most PC games are 16:9; one with black bars at the sides of a wide window is often 4:3, and a phone game 9:16."
        weight="bold"
        size="xs"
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
  );
}
