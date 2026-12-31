import type { TreeNode } from "primereact/treenode";
import type { TreeExpandedKeysType } from "primereact/tree";
import {
  useCallback,
  useEffect,
  useEffectEvent,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from "react";
import {
  Tree,
  type TreeEventNodeEvent,
  type TreeSelectionEvent,
} from "primereact/tree";
import { classNames } from "primereact/utils";
import { Button } from "primereact/button";
import { useWorkflowStore, type TreeExpansion } from "@/features/workflow/store/workflow-store";
import { FlowStepTypeEnum } from "@/shared/enums/backend/flow-step-types-enum";
import { DataTreeFlowTemplate } from "@/features/flow/components/data-tree-templates/DataTreeFlowTemplate";
import { BackendApiService } from "@/shared/services/backend-api-service";
import { TreeNodeDto } from "@/shared/models/tree-node-dto";
import type { FlowStepMoveDto } from "@/shared/models/flow-step-move.dto";
import IconComponent from "@/shared/components/IconComponent";
import { FlowStepTreeNodeComponent } from "@/features/flow-step/components/templates/data-tree/FlowStepTreeNodeComponent";
import { useDialogStore } from "@/shared/components/modal-component/store/dialog-store";
import { TreeMoveConfirmContentComponent } from "@/shared/components/data-tree/TreeMoveConfirmContentComponent";
import { useTreeDragDrop } from "@/shared/components/data-tree/use-tree-drag-drop";
import { TreeSelectionRingComponent } from "@/shared/components/data-tree/TreeSelectionRingComponent";
import { FlowStepCatalog } from "@/shared/models/flow-step-catalog";
import { FlowStepHooks } from "@/features/flow-step/hooks/use-flow-step";
import { useSetFlowStepDisabled } from "@/features/flow-step/hooks/use-set-flow-step-disabled";
import { useFlowValidation } from "@/features/flow/hooks/use-flow-validation";
import { TreeNodeKeys } from "@/shared/utils/tree-node-keys";
import { FlowValidation } from "@/features/flow/flow-validation";
import type { FlowStepMovePreviewDto } from "@/shared/models/flow-step-move-preview-dto";

interface Props {
  flowId: number;

  /** No moves, pastes or enabling: the flow is executing. */
  isReadOnly: boolean;
}

// A step and everything under it. A branch belongs to its step, so it is copied with it.
const isCopyable = (node: TreeNodeDto): boolean =>
  !node.isFlow &&
  !node.isNew &&
  node.flowStepType !== FlowStepTypeEnum.SUCCESS &&
  node.flowStepType !== FlowStepTypeEnum.FAILURE;

// A stage marker, like a branch, executes nothing of its own. As TreeStepHelper.CanBeDisabled has it.
const canBeDisabled = (node: TreeNodeDto): boolean =>
  isCopyable(node) && node.flowStepType !== FlowStepTypeEnum.STAGE_MARKER;

export function DataTreeComponent({ flowId, isReadOnly }: Props) {
  const [data, setData] = useState<TreeNodeDto[]>([]);
  const [expandedKeys, setExpandedKeys] = useState<TreeExpandedKeysType>({});
  const {
    selectedTreeNode,
    copiedStep,
    stepToReveal,
    setSelectedTreeNode,
    setSelectedFlowStepTypeToAdd,
    setTreeRefreshTrigger,
    setCopiedStep,
    setStepToReveal,
    setTreeExpansion,
  } = useWorkflowStore();
  const [loading, setLoading] = useState(false);
  const { openConfirm, close } = useDialogStore();
  const { moveFlowStepMutation, pasteFlowStepMutation } = FlowStepHooks.useFlowStepMutations();
  const { setDisabled, isSettingDisabled } = useSetFlowStepDisabled();

  // Fetched once for the flow rather than per branch: whether a step can read another step's
  // result depends on the whole parent chain, not on the branch being expanded.
  const { data: validation } = useFlowValidation(flowId);
  const issuesByStepId = useMemo(
    () => FlowValidation.groupIssuesByStep(validation?.issues ?? []),
    [validation],
  );
  const issuesBelowByStepId = useMemo(
    () => FlowValidation.groupIssuesBelowStep(validation?.issues ?? []),
    [validation],
  );

  // ====================== HELPERS ======================

  const getNewChild = useCallback(
    (
      orderNumber: number,
      flowId?: number,
      parentFlowStepId?: number,
    ): TreeNodeDto =>
      new TreeNodeDto({
        key: flowId ? `new-in-flow-${flowId}` : `new-in-step-${parentFlowStepId}`,
        name: "New item",
        isNew: true,
        leaf: true,
        draggable: false,

        parentFlowId: flowId,
        parentFlowStepId: parentFlowStepId,
        orderNumber: orderNumber,
      }),
    [],
  );

  // A branch ends in a + row. Steps go under Success / Failure / Loop, never directly under the
  // branching step that owns them, so the + only belongs where a drop would be allowed.
  const withNewChild = useCallback(
    (
      children: TreeNodeDto[],
      parentNodeId: number,
      isParentNodeFlow: boolean,
      canAddChildren: boolean,
    ): TreeNodeDto[] => {
      if (!canAddChildren) return children;

      const maxOrderNumber = children.reduce(
        (max, node) => (node.orderNumber > max ? node.orderNumber : max),
        0,
      );

      return isParentNodeFlow
        ? [...children, getNewChild(maxOrderNumber + 1, parentNodeId, undefined)]
        : [...children, getNewChild(maxOrderNumber + 1, undefined, parentNodeId)];
    },
    [getNewChild],
  );

  //Recursive immutable update – finds the node by key and replaces its children
  const updateTreeNodeChildren = (
    nodes: TreeNodeDto[],
    targetKey: string,
    newChildren: TreeNodeDto[],
  ): TreeNodeDto[] => {
    return nodes.map((node) => {
      if (node.key === targetKey) {
        return {
          ...node,
          children: newChildren,
        };
      }
      if (node.children?.length) {
        return {
          ...node,
          children: updateTreeNodeChildren(
            node.children,
            targetKey,
            newChildren,
          ),
        };
      }
      return node;
    });
  };

  // Flat key -> node lookup, rebuilt whenever the tree changes.
  const nodesByKey = useMemo(() => {
    const map = new Map<string, TreeNodeDto>();

    const walk = (nodes: TreeNodeDto[]) => {
      for (const node of nodes) {
        map.set(node.key, node);
        if (node.children?.length) walk(node.children);
      }
    };

    walk(data);
    return map;
  }, [data]);

  const underDisabled = useMemo(() => TreeNodeKeys.keysUnderDisabled(data), [data]);

  // Read inside loadTreeChildren without making it a dependency, which would rebuild the
  // callback on every data change and retrigger the refresh effect.
  const nodesByKeyRef = useRef(nodesByKey);
  useEffect(() => {
    nodesByKeyRef.current = nodesByKey;
  }, [nodesByKey]);

  // Same reason: which rows are open decides which ones have to be reloaded after a branch is
  // replaced, and reading it from state would put loadTreeChildren back in the dependency churn.
  const expandedKeysRef = useRef(expandedKeys);
  useEffect(() => {
    expandedKeysRef.current = expandedKeys;
  }, [expandedKeys]);

  // Set below, so loadTreeChildren can recurse into its own expanded children.
  const loadTreeChildrenRef =
    useRef<(id: number, isFlow: boolean) => Promise<TreeNodeDto[] | undefined>>(null);

  // ====================== LAZY LOADING ======================
  const loadTreeChildren = useCallback(
    async (
      parentNodeId: number,
      isParentNodeFlow: boolean,
    ): Promise<TreeNodeDto[] | undefined> => {
      setLoading(true);
      try {
        // isFlow decides which column the backend matches the id against: the Flow node wants
        // its root steps, a FlowStep node wants its children.
        const parentKey = TreeNodeKeys.buildTreeNodeKey(parentNodeId, isParentNodeFlow);
        const response = withNewChild(
          await BackendApiService.FlowStep.getTreeNodes({
            id: parentNodeId,
            isFlow: isParentNodeFlow,
          }),
          parentNodeId,
          isParentNodeFlow,
          isParentNodeFlow || nodesByKeyRef.current.get(parentKey)?.droppable !== false,
        );
        setData((prev) => updateTreeNodeChildren(prev, parentKey, response));

        // Known at once rather than after the next render, so a branch opened straight after this
        // one is given its add placeholder by its own rules.
        for (const node of response) nodesByKeyRef.current.set(node.key, node);

        // Every child here is a fresh node with no children of its own, but expandedKeys still
        // says the ones that were open are open. PrimeReact would draw them expanded and empty,
        // and never fire onExpand again because it thinks they already are. Reloading them keeps
        // what the user had on screen instead of silently emptying it.
        await Promise.all(
          response
            .filter((x) => !x.isNew && !x.leaf && expandedKeysRef.current[x.key])
            .map((x) => loadTreeChildrenRef.current?.(x.entityId, x.isFlow)),
        );

        return response;
      } catch (err) {
        console.error(err);
      } finally {
        setLoading(false);
      }
      return;
    },
    [withNewChild],
  );

  useEffect(() => {
    loadTreeChildrenRef.current = loadTreeChildren;
  }, [loadTreeChildren]);

  useEffect(() => {
    BackendApiService.Flow.getTreeNodes(flowId).then((response) =>
      setData(response),
    );
  }, [flowId]);

  // A reload asked for by another part of the editor, taken as it is asked rather than after the
  // next render. The workflow page clears any left from before, and the tree loads afresh anyway.
  const refreshTree = useEffectEvent(
    (id: number, isFlow: boolean, selectNodeIdAfterLoad?: number) => {
      setTreeRefreshTrigger(null);

      if (id === -1) {
        BackendApiService.Flow.getTreeNodes(flowId).then((response) =>
          setData(response),
        );
        return;
      }

      loadTreeChildren(id, isFlow).then((response) => {
        if (selectNodeIdAfterLoad) {
          const newSelectedNode = response?.find(
            (x) => x.entityId === selectNodeIdAfterLoad,
          );
          setSelectedTreeNode(newSelectedNode);
        }
      });
    },
  );

  useEffect(() => {
    return useWorkflowStore.subscribe((state) => {
      const trigger = state.treeRefreshTrigger;
      if (trigger)
        refreshTree(trigger.id, trigger.isFlow, trigger.selectNodeIdAfterLoad);
    });
  }, []);

  // A "Used by" list asked for this step. Its branches are loaded and opened from the top down,
  // then it is selected, so it shows where it sits and not only in the panel.
  useEffect(() => {
    if (stepToReveal == null) return;

    const flowStepId = stepToReveal;
    setStepToReveal(null);

    const reveal = async () => {
      const ancestors: number[] = [];
      let step = await BackendApiService.FlowStep.get(flowStepId);
      while (step.parentFlowStepId) {
        ancestors.unshift(step.parentFlowStepId);
        step = await BackendApiService.FlowStep.get(step.parentFlowStepId);
      }

      const opened: TreeExpandedKeysType = { [TreeNodeKeys.buildTreeNodeKey(flowId, true)]: true };
      let children = await loadTreeChildren(flowId, true);
      for (const id of ancestors) {
        opened[TreeNodeKeys.buildTreeNodeKey(id, false)] = true;
        children = await loadTreeChildren(id, false);
      }

      setExpandedKeys((prev) => ({ ...prev, ...opened }));

      const node = children?.find((x) => x.entityId === flowStepId);
      if (!node) return;

      setSelectedFlowStepTypeToAdd(undefined);
      setSelectedTreeNode(node);
    };

    void reveal();
  }, [
    stepToReveal,
    flowId,
    loadTreeChildren,
    setStepToReveal,
    setSelectedTreeNode,
    setSelectedFlowStepTypeToAdd,
  ]);

  const onExpand = async (e: TreeEventNodeEvent) => {
    const node = e.node as TreeNodeDto;
    await loadTreeChildren(node.entityId, node.isFlow);
  };

  // ====================== EXPAND & COLLAPSE ALL ======================

  // The whole flow in one query: a level at a time would be a request for every step with
  // something under it.
  const expandAll = async () => {
    setLoading(true);
    try {
      const roots = await BackendApiService.FlowStep.getTreeNodesRecursive(flowId);
      const opened: TreeExpandedKeysType = {};

      const open = (
        children: TreeNodeDto[],
        parentNodeId: number,
        isParentNodeFlow: boolean,
        canAddChildren: boolean,
      ): TreeNodeDto[] => {
        opened[TreeNodeKeys.buildTreeNodeKey(parentNodeId, isParentNodeFlow)] = true;

        return withNewChild(
          children.map((node) =>
            node.leaf ? node : { ...node, children: open(node.children, node.entityId, false, node.droppable) },
          ),
          parentNodeId,
          isParentNodeFlow,
          canAddChildren,
        );
      };

      const flowKey = TreeNodeKeys.buildTreeNodeKey(flowId, true);
      const loaded = open(roots, flowId, true, true);
      setData((prev) => updateTreeNodeChildren(prev, flowKey, loaded));
      setExpandedKeys(opened);
    } catch (err) {
      console.error(err);
    } finally {
      setLoading(false);
    }
  };

  // The flow stays open on its first steps, if it was open at all.
  const collapseAll = () => {
    const flowKey = TreeNodeKeys.buildTreeNodeKey(flowId, true);
    setExpandedKeys((prev) => (prev[flowKey] ? { [flowKey]: true } : {}));
  };

  const changeExpansion = useEffectEvent((expansion: TreeExpansion) => {
    setTreeExpansion(null);

    if (expansion === "expand") void expandAll();
    else collapseAll();
  });

  useEffect(() => {
    return useWorkflowStore.subscribe((state) => {
      if (state.treeExpansion) changeExpansion(state.treeExpansion);
    });
  }, []);

  // ====================== DRAG & DROP ======================

  // It opens so the step can be dropped inside it.
  const handleSpringLoad = useCallback(
    (node: TreeNodeDto) => {
      setExpandedKeys((prev) => ({ ...prev, [node.key]: true }));
      loadTreeChildren(node.entityId, node.isFlow);
    },
    [loadTreeChildren],
  );

  // Both ends of a move need reloading: the branch the step left and the one it joined.
  //
  // A root level step has no parent step, and the backend sends that as JSON null rather than
  // leaving the property out, so every check here has to treat null and undefined alike.
  const reloadAfterMove = useCallback(
    async (move: FlowStepMoveDto, dragged: TreeNodeDto) => {
      const parents: { id: number; isFlow: boolean }[] = [];

      const add = (id: number | null | undefined, isFlow: boolean) => {
        if (id == null) return;
        if (parents.some((x) => x.id === id && x.isFlow === isFlow)) return;
        parents.push({ id, isFlow });
      };

      // Where it came from.
      if (dragged.parentFlowStepId == null) add(flowId, true);
      else add(dragged.parentFlowStepId, false);

      // Where it landed.
      if (move.targetParentFlowStepId == null) add(move.targetFlowId ?? flowId, true);
      else add(move.targetParentFlowStepId, false);

      for (const parent of parents) {
        const children = await loadTreeChildren(parent.id, parent.isFlow);

        // The selection is a copy from before the move, with the old parent and number.
        const selectedKey = useWorkflowStore.getState().selectedTreeNode?.key;
        const selected = children?.find((x) => x.key === selectedKey);
        if (selected) setSelectedTreeNode(selected);
      }
    },
    [flowId, loadTreeChildren, setSelectedTreeNode],
  );

  // The drop asks the backend what the move would do, then confirms it. The preview is what makes
  // the dialog worth showing: it names the steps that would lose their search-result reference.
  const handleDrop = useCallback(
    async (move: FlowStepMoveDto, dragged: TreeNodeDto) => {
      let preview: FlowStepMovePreviewDto;
      try {
        preview = await BackendApiService.FlowStep.getMovePreview(move);
      } catch (err) {
        console.error(err);
        return;
      }

      openConfirm("tree-move-confirm", {
        headerText: preview.isValid ? "Move step" : "Cannot move step",
        confirmLabel: "Move",
        confirmSeverity:
          preview.brokenReferences.length > 0 ? "warning" : undefined,
        cancelLabel: preview.isValid ? "Cancel" : "Close",
        hideConfirm: !preview.isValid,
        children: <TreeMoveConfirmContentComponent preview={preview} />,
        onConfirm: async () => {
          // Through the mutation, not the api service: a move clears the search results that
          // steps below it can no longer reach, so every cached step detail is now suspect and
          // the form would otherwise keep showing the reference the backend just removed.
          await moveFlowStepMutation.mutateAsync(move);
          await reloadAfterMove(move, dragged);
        },
      });
    },
    [openConfirm, reloadAfterMove, moveFlowStepMutation],
  );

  const { draggedKey, dropTarget, isDragging, getRowDragProps } =
    useTreeDragDrop({
      data,
      flowId,
      onSpringLoad: handleSpringLoad,
      onDrop: handleDrop,
    });

  // ====================== COPY & PASTE ======================

  const copy = useCallback(
    (node: TreeNodeDto) =>
      setCopiedStep({
        id: node.entityId,
        name: node.name,
        flowStepType: node.flowStepType,
      }),
    [setCopiedStep],
  );

  // Lands where the + is, at the end of that branch, and is selected. The copy stays, so the same
  // step can go in several places.
  const paste = useCallback(
    async (placeholder: TreeNodeDto) => {
      if (!copiedStep) return;

      const isFlow = placeholder.parentFlowStepId == null;
      const parentId = isFlow ? placeholder.parentFlowId : placeholder.parentFlowStepId;
      if (parentId == null) return;

      try {
        const pastedId = await pasteFlowStepMutation.mutateAsync({
          flowStepId: copiedStep.id,
          targetParentFlowStepId: placeholder.parentFlowStepId ?? undefined,
          targetFlowId: placeholder.parentFlowId ?? undefined,
          targetIndex: placeholder.orderNumber,
        });

        setTreeRefreshTrigger({ id: parentId, isFlow, selectNodeIdAfterLoad: pastedId });
      } catch (err) {
        openConfirm("tree-paste-error", {
          headerText: "Cannot paste here",
          hideConfirm: true,
          cancelLabel: "Close",
          children: <span>{err instanceof Error ? err.message : String(err)}</span>,
          onConfirm: () => close("tree-paste-error"),
        });
      }
    },
    [copiedStep, pasteFlowStepMutation, setTreeRefreshTrigger, openConfirm, close],
  );

  // ====================== CONTROLLED SELECTION ======================

  const onSelectionChange = (e: TreeSelectionEvent) => {
    const key = (e.value ?? null) as string | null; // this can be string | object | null

    // Reselecting the row that is already selected is not a change. Clearing the picker there
    // would unmount a half filled ADD form, which is how a captured template goes missing.
    if (key === (selectedTreeNode?.key ?? null)) return;

    setSelectedFlowStepTypeToAdd(undefined);

    if (key == null) {
      setSelectedTreeNode(undefined);
      return;
    }

    const found = nodesByKey.get(key);
    if (found) {
      setSelectedTreeNode(found);
    }
  };

  const nodeTemplate = (treeNode: TreeNode): ReactNode => {
    const treeNodeDto = treeNode as TreeNodeDto;
    const isSelected = selectedTreeNode?.key === treeNodeDto.key;

    let template: ReactNode;
    if (treeNodeDto.isFlow) {
      template = <DataTreeFlowTemplate treeNode={treeNodeDto} />;
    } else if (treeNodeDto.isNew) {
      template = (
        <div className="flex align-items-center gap-3">
          <span className="flex align-items-center gap-2 text-color-secondary text-sm">
            <IconComponent name="plus" />
            Add step
          </span>
          {copiedStep && !isReadOnly && (
            <Button
              type="button"
              label="Paste here"
              icon="pi pi-clipboard"
              size="small"
              text
              className="py-1 px-2"
              loading={pasteFlowStepMutation.isPending}
              onClick={(e) => {
                // The row underneath would take the click as a selection and open the type picker.
                e.stopPropagation();
                void paste(treeNodeDto);
              }}
            />
          )}
        </div>
      );
    } else {
      template = (
        <FlowStepTreeNodeComponent
          treeNode={treeNodeDto}
          issues={issuesByStepId.get(treeNodeDto.entityId)}
          // An open row shows its children's own badges instead.
          issuesBelow={expandedKeys[treeNodeDto.key] ? undefined : issuesBelowByStepId.get(treeNodeDto.entityId)}
          isUnderDisabled={underDisabled.has(treeNodeDto.key)}
        />
      );
    }

    const isDropTarget = dropTarget?.key === treeNodeDto.key;
    const showEdge = isDropTarget && dropTarget.position !== "inside";
    const showInside = isDropTarget && dropTarget.position === "inside";
    const indicatorColor = dropTarget?.isValid
      ? "var(--primary-color)"
      : "var(--red-500)";

    // The picked row wears its step's colour; the flow and the + rows have none of their own.
    const accent =
      treeNodeDto.isFlow || treeNodeDto.isNew
        ? "var(--primary-color)"
        : FlowStepCatalog.flowStepAccent(treeNodeDto.flowStepType);

    let borderRadius: number | undefined;
    if (isSelected) borderRadius = 6;
    else if (showInside) borderRadius = 4;

    return (
      <div
        {...(isReadOnly ? {} : getRowDragProps(treeNodeDto))}
        className={classNames("relative flex w-full gap-2 cursor-pointer", {
          "opacity-40": draggedKey === treeNodeDto.key,
        })}
        style={{
          // Outline the row when the step would land inside it.
          outline: showInside ? `2px solid ${indicatorColor}` : undefined,
          outlineOffset: showInside ? "2px" : undefined,
          borderRadius,
          backgroundColor:
            showInside && dropTarget?.isValid
              ? "var(--highlight-bg)"
              : undefined,
          boxShadow: isSelected
            ? `0 0 0 4px ${FlowStepCatalog.tint(accent, 12)}, 0 8px 22px -10px ${accent}`
            : undefined,
          transition: "box-shadow 160ms ease",
        }}
        title={
          !dropTarget?.isValid && isDropTarget ? dropTarget?.reason : undefined
        }
      >
        {/* A line on the edge the step would slot into. */}
        {showEdge && (
          <span
            style={{
              position: "absolute",
              left: 0,
              right: 0,
              height: 2,
              backgroundColor: indicatorColor,
              [dropTarget.position === "before" ? "top" : "bottom"]: -1,
              pointerEvents: "none",
            }}
          />
        )}

        {isSelected && <TreeSelectionRingComponent accent={accent} />}

        <div className="flex w-full">{template}</div>
        {isSelected && treeNodeDto.isFlow && <IconComponent name="check" />}
        {isSelected && isCopyable(treeNodeDto) && (
          <Button
            type="button"
            label={copiedStep?.id === treeNodeDto.entityId ? "Copied" : "Copy"}
            icon="pi pi-copy"
            size="small"
            outlined
            className="flex-shrink-0 py-1 px-2"
            onClick={(e) => {
              e.stopPropagation();
              copy(treeNodeDto);
            }}
          />
        )}
        {isSelected && canBeDisabled(treeNodeDto) && !isReadOnly && (
          <Button
            type="button"
            label={treeNodeDto.isDisabled ? "Enable" : "Disable"}
            icon={treeNodeDto.isDisabled ? "pi pi-check-circle" : "pi pi-ban"}
            size="small"
            outlined
            className="flex-shrink-0 py-1 px-2"
            loading={isSettingDisabled}
            onClick={(e) => {
              e.stopPropagation();
              setDisabled({
                flowStepId: treeNodeDto.entityId,
                isDisabled: !treeNodeDto.isDisabled,
                parentFlowStepId: treeNodeDto.parentFlowStepId,
                flowId: treeNodeDto.parentFlowId,
              });
            }}
          />
        )}
      </div>
    );
  };

  return (
    <Tree
      value={data}
      onExpand={onExpand}
      expandedKeys={expandedKeys}
      onToggle={(e) => setExpandedKeys(e.value)}
      selectionMode="single"
      selectionKeys={selectedTreeNode?.key ?? null}
      onSelectionChange={onSelectionChange}
      loading={loading}
      nodeTemplate={nodeTemplate}
      className={classNames({ "select-none": isDragging })}
      pt={{
        // PassThrough
        content: () => ({
          className: "border-none bg-transparent shadow-none",
        }),
      }}
    />
  );
}
