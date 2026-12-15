import { z } from "zod";
import { SystemActionTypeEnum } from "@/shared/enums/backend/system-action-type-enum";
import { CODE_COMMENT_SCHEMA } from "@/features/flow-step/components/forms/shared/code-comment.zod";

export const FlowStepSystemActionSchema = z.object({
  codeComment: CODE_COMMENT_SCHEMA,
  systemActionType: z.enum(SystemActionTypeEnum),

  /** How long until it shuts down, 0 for at once. The other actions save 0. */
  waitForMilliseconds: z
    .number()
    .int()
    .min(0)
    .max(2147483647, "Maximum is 2.147.483.647"), // signed int32 Max
});
