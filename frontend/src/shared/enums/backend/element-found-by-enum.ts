export const ElementFoundByEnum = {
  MODEL: "MODEL", // The detection model's rectangle
  APPLICATION: "APPLICATION", // The edges its application gives, when the model had nothing to say
  FALLBACK: "FALLBACK", // A box around the click, when neither had
  NOTHING: "NOTHING", // That box with nothing to see in it, as on an empty page
} as const;

export type ElementFoundByEnum =
  (typeof ElementFoundByEnum)[keyof typeof ElementFoundByEnum];
