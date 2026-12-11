// Whether StepinFlow may see the screen and press keys.
export const DesktopAccessStateEnum = {
  GRANTED: "GRANTED", // It may: always, on Windows
  NOT_GRANTED: "NOT_GRANTED", // Not yet, or no longer: the card on Home requests it
  REQUESTING: "REQUESTING", // The desktop's dialog is up
  UNSUPPORTED: "UNSUPPORTED", // Not on this desktop: the message says why
} as const;

export type DesktopAccessStateEnum = (typeof DesktopAccessStateEnum)[keyof typeof DesktopAccessStateEnum];
