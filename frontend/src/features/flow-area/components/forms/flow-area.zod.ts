import { z } from "zod";
import { FlowAreaTypeEnum } from "@/shared/enums/backend/flow-area-type.enum";
import { AreaSizingModeEnum } from "@/shared/enums/backend/area/area-sizing-mode-enum";
import { TitleMatchModeEnum } from "@/shared/enums/backend/area/title-match-mode-enum";
import { ScalesWithEnum } from "@/shared/enums/backend/area/scales-with-enum";

export const FlowAreaZod = z
  .object({
    // Kept in the schema on purpose: zod strips unknown keys, so leaving it out sent
    // the flow save an area with no id, which reads as new - the old row was deleted
    // and every step pointing at it had its FlowAreaId nulled.
    id: z.number().int(),
    name: z
      .string()
      .min(1, "Name is required")
      .max(120, "Name too long")
      .refine((text) => !text.includes("<[") && !text.includes("]>"), "Can't contain <[ or ]>"),
    type: z.enum(FlowAreaTypeEnum),
    isMain: z.boolean(),

    scalesWith: z.enum(ScalesWithEnum).nullish(),
    aspectRatioWidth: z.number().int(),
    aspectRatioHeight: z.number().int(),
    authoredDpi: z.number().int(),

    parentFlowAreaId: z.number().int().nullish(),
    sizingMode: z.enum(AreaSizingModeEnum),

    locationX: z.number().int(),
    locationY: z.number().int(),
    width: z.number().int(),
    height: z.number().int(),

    // Stored 0..1, shown as 0..100 %, so the messages talk in percent.
    ratioX: z.number().min(0, "X must be 0% to 100%").max(1, "X must be 0% to 100%"),
    ratioY: z.number().min(0, "Y must be 0% to 100%").max(1, "Y must be 0% to 100%"),
    ratioWidth: z
      .number()
      .min(0, "Width must be 0% to 100%")
      .max(1, "Width must be 0% to 100%"),
    ratioHeight: z
      .number()
      .min(0, "Height must be 0% to 100%")
      .max(1, "Height must be 0% to 100%"),

    processName: z
      .string()
      .refine((text) => !text.includes("<[") && !text.includes("]>"), "Can't contain <[ or ]>"),
    titlePattern: z
      .string()
      .refine((text) => !text.includes("<[") && !text.includes("]>"), "Can't contain <[ or ]>"),
    titleMatchMode: z.enum(TitleMatchModeEnum),
    ignoreWindowBorders: z.boolean(),
    launchCommand: z
      .string()
      .refine((text) => !text.includes("<[") && !text.includes("]>"), "Can't contain <[ or ]>"),

    tabAddress: z
      .string()
      .refine((text) => !text.includes("<[") && !text.includes("]>"), "Can't contain <[ or ]>"),

    monitorDeviceName: z
      .string()
      .refine((text) => !text.includes("<[") && !text.includes("]>"), "Can't contain <[ or ]>"),
  })
  .superRefine((data, ctx) => {
    if (data.isMain && data.parentFlowAreaId) {
      ctx.addIssue({
        code: "custom",
        message: "The main area is the window itself, not a part of one",
        path: ["isMain"],
      });
    }

    if (data.type === FlowAreaTypeEnum.CUSTOM) {
      if (data.sizingMode === AreaSizingModeEnum.RATIO) {
        if (data.ratioWidth <= 0 || data.ratioHeight <= 0) {
          ctx.addIssue({
            code: "custom",
            message: "Capture or type a size",
            path: ["ratioWidth"],
          });
        }
      } else if (data.width <= 0 || data.height <= 0) {
        ctx.addIssue({
          code: "custom",
          message: "Capture or type a size",
          path: ["width"],
        });
      }
    }

    if (data.type === FlowAreaTypeEnum.APPLICATION) {
      // Either is enough on its own, but matching on nothing would take the first window
      // on the desktop.
      if (data.processName.length === 0 && data.titlePattern.length === 0) {
        ctx.addIssue({
          code: "custom",
          message: "Pick an application, or type a title to match",
          path: ["processName"],
        });
      }
    }

    // A native app and a game look the same from outside, so this is the one type that asks.
    if (data.type === FlowAreaTypeEnum.APPLICATION && !data.scalesWith) {
      ctx.addIssue({
        code: "custom",
        message: "Pick what its contents scale with",
        path: ["scalesWith"],
      });
    }

    if (data.scalesWith === ScalesWithEnum.AREA && (data.aspectRatioWidth <= 0 || data.aspectRatioHeight <= 0)) {
      ctx.addIssue({
        code: "custom",
        message: "Pick a shape, or type a width and a height such as 16:9",
        path: ["aspectRatioWidth"],
      });
    }

    // A tab is found by its browser and its address: a browser's title is its front tab's.
    if (data.type === FlowAreaTypeEnum.BROWSER_TAB) {
      if (data.processName.length === 0) {
        ctx.addIssue({
          code: "custom",
          message: "Pick the browser",
          path: ["processName"],
        });
      }

      if (data.tabAddress.trim().length === 0) {
        ctx.addIssue({
          code: "custom",
          message: "Type the page's address",
          path: ["tabAddress"],
        });
      }
    }

  });
