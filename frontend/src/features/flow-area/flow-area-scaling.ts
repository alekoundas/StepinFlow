import type { FlowAreaDto } from "@/shared/models/database/flow-area-dto";
import { ScalesWithEnum } from "@/shared/enums/backend/area/scales-with-enum";

/**
 * The game's area for an area: itself when it says Area size, the area it sits in when it follows
 * one that does. A template captured in it records that area's size. Null when it is no game's.
 */
const gameAreaOf = (areas: FlowAreaDto[] | undefined, flowAreaId: number | null | undefined): FlowAreaDto | null => {
  const area = areas?.find((x) => x.id === flowAreaId);
  if (!area) return null;

  if (area.scalesWith === ScalesWithEnum.AREA) return area;
  if (area.scalesWith) return null;

  const parent = areas?.find((x) => x.id === area.parentFlowAreaId);
  if (parent?.scalesWith === ScalesWithEnum.AREA) return parent;

  return null;
};

export const FlowAreaScaling = {
  gameAreaOf,
};
