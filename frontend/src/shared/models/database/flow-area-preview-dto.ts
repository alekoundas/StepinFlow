export interface FlowAreaPreviewDto {
  isResolved: boolean;
  errorMessage?: string;

  locationX: number;
  locationY: number;
  width: number;
  height: number;

  // The DPI of the monitor holding most of it: what a capture inside it records.
  dpi: number;

  // What its contents are sized by: its game's area when it scales with area size, else its own
  // size. What a capture inside it records as its size.
  scalingAreaWidth: number;
  scalingAreaHeight: number;

  // JPEG bytes, arrives as base64.
  screenshot?: string;
}
