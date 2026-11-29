import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { BackendApiService } from "@/shared/services/backend-api-service";
import type { ExecutionStatusEnum } from "@/shared/enums/backend/execution/execution-status-enum";
import type { ExecutionStartDto } from "@/shared/models/execution-start-dto";
import type { ExecutionStepDto } from "@/shared/models/database/execution-step-dto";

// As GetExecutionFeedHandler's: a page shorter than this is the last one.
const FEED_PAGE_SIZE = 50;

const executionKeys = {
  detail: (id: number) => ["execution", "detail", id] as const,
  list: (flowId: number) => ["execution", "list", flowId] as const,
  state: () => ["execution", "state"] as const,
  liveState: () => ["execution", "liveState"] as const,
  flowSummaries: () => ["execution", "flowSummaries"] as const,
  feeds: () => ["execution", "feed"] as const,
  feed: (flowId: number | null, statuses: ExecutionStatusEnum[]) => ["execution", "feed", flowId, statuses] as const,
  allStats: () => ["execution", "stats"] as const,
  stats: (flowId: number | null, days: number | null) => ["execution", "stats", flowId, days] as const,
  stepScreenshot: (executionStepId: number) =>
    ["execution", "stepScreenshot", executionStepId] as const,
  savedStep: (executionId: number, sequence: number, isLive: boolean) =>
    ["execution", "savedStep", executionId, sequence, isLive] as const,
} as const;

/** Every flow with the shape of its execution history, for the executions list. */
function useFlowExecutionSummaries() {
  return useQuery({
    queryKey: executionKeys.flowSummaries(),
    queryFn: () => BackendApiService.Execution.getFlowSummaries(),
    staleTime: 0,
  });
}

/** Every flow's executions, or one flow's, newest first, a page at a time. */
function useExecutionFeed(flowId: number | null, statuses: ExecutionStatusEnum[]) {
  return useInfiniteQuery({
    queryKey: executionKeys.feed(flowId, statuses),
    queryFn: ({ pageParam }) => BackendApiService.Execution.getFeed({ flowId, beforeId: pageParam, statuses }),
    initialPageParam: null as number | null,
    getNextPageParam: (page) => (page.length < FEED_PAGE_SIZE ? undefined : page[page.length - 1].id),
    staleTime: 0,
  });
}

/** How executions ended, counted: every flow's or one flow's, over every day or the last few. */
function useExecutionStats(flowId: number | null, days: number | null) {
  return useQuery({
    queryKey: executionKeys.stats(flowId, days),
    queryFn: () => BackendApiService.Execution.getStats({ flowId, days }),
    staleTime: 0,
  });
}

/** The engine's state asked again every second while it executes, for a count of steps that keeps moving. */
function useLiveExecutionState(isExecuting: boolean) {
  return useQuery({
    queryKey: executionKeys.liveState(),
    queryFn: () => BackendApiService.Execution.getState(),
    enabled: isExecuting,
    refetchInterval: isExecuting ? 1000 : false,
  });
}

/** One past execution and every step of it. */
function useExecution(id: number | null) {
  return useQuery({
    queryKey: id ? executionKeys.detail(id) : ["execution", "detail", "disabled"],
    queryFn: () => BackendApiService.Execution.get(id!),
    enabled: !!id,
  });
}

/** One screenshot an execution left on disk, base64. Null when it is not there any more. */
function useExecutionStepScreenshot(executionStepId: number | null) {
  return useQuery({
    queryKey: executionStepId
      ? executionKeys.stepScreenshot(executionStepId)
      : ["execution", "stepScreenshot", "disabled"],
    queryFn: () => BackendApiService.Execution.getStepScreenshot(executionStepId!),
    enabled: !!executionStepId,
  });
}

/**
 * A live row as the history saved it. A broadcast carries no database id, so no screenshot, and no
 * exit code or stderr. Null until the step is written, which for a failure is straight away and for
 * the rest within a batch; asked again once the execution ends, when everything is.
 */
function useSavedExecutionStep(
  executionStep: ExecutionStepDto | undefined,
  isLive: boolean,
  isHistoryKept: boolean,
) {
  const isUnsaved = !!executionStep && executionStep.id === 0 && isHistoryKept;

  return useQuery({
    queryKey: isUnsaved
      ? executionKeys.savedStep(executionStep.executionId, executionStep.sequence, isLive)
      : ["execution", "savedStep", "disabled"],
    queryFn: async () => {
      const steps = await BackendApiService.Execution.getSteps({
        executionId: executionStep!.executionId,
        firstSequence: executionStep!.sequence,
        lastSequence: executionStep!.sequence,
      });

      return steps[0] ?? null;
    },
    enabled: isUnsaved,
  });
}

/** Past executions of one flow, newest first. */
function useExecutionList(flowId: number | null) {
  return useQuery({
    queryKey: flowId ? executionKeys.list(flowId) : ["execution", "list", "disabled"],
    queryFn: () => BackendApiService.Execution.getList(flowId!),
    enabled: !!flowId,
  });
}

/**
 * What the engine is doing. Read once on mount - after that the broadcast says what changed, so
 * this never polls.
 */
function useExecutionState() {
  return useQuery({
    queryKey: executionKeys.state(),
    queryFn: () => BackendApiService.Execution.getState(),
    staleTime: 0,
  });
}

// Mutation CRUD
function useExecutionMutations() {
  const queryClient = useQueryClient();

  const startExecutionMutation = useMutation({
    mutationFn: (dto: ExecutionStartDto) => BackendApiService.Execution.start(dto),
    onSuccess: (_, dto) => {
      queryClient.invalidateQueries({ queryKey: executionKeys.list(dto.flowId) });
      queryClient.invalidateQueries({ queryKey: executionKeys.state() });
    },
  });

  // The engine's own state settles it, if the execution had already ended and nothing will say so.
  const stopExecutionMutation = useMutation({
    mutationFn: () => BackendApiService.Execution.stop(),
    onSettled: () => queryClient.invalidateQueries({ queryKey: executionKeys.state() }),
  });

  const pauseExecutionMutation = useMutation({
    mutationFn: () => BackendApiService.Execution.pause(),
  });

  const continueExecutionMutation = useMutation({
    mutationFn: () => BackendApiService.Execution.continue(),
  });

  const stepIntoExecutionMutation = useMutation({
    mutationFn: () => BackendApiService.Execution.stepInto(),
  });

  const stepOverExecutionMutation = useMutation({
    mutationFn: () => BackendApiService.Execution.stepOver(),
  });

  const setBreakpointsMutation = useMutation({
    mutationFn: (flowStepIds: number[]) =>
      BackendApiService.Execution.setBreakpoints(flowStepIds),
  });

  // Every list, count and summary of executions is out of date after a delete. Awaited, so the
  // dialog closes on a page that no longer shows what went.
  const deleteExecutionMutation = useMutation({
    mutationFn: (executionId: number) => BackendApiService.Execution.delete(executionId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["execution"] }),
  });

  const deleteFlowExecutionsMutation = useMutation({
    mutationFn: (flowId: number) => BackendApiService.Execution.deleteForFlow(flowId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["execution"] }),
  });

  return {
    startExecutionMutation,
    stopExecutionMutation,
    pauseExecutionMutation,
    continueExecutionMutation,
    stepIntoExecutionMutation,
    stepOverExecutionMutation,
    setBreakpointsMutation,
    deleteExecutionMutation,
    deleteFlowExecutionsMutation,
  };
}

export const ExecutionHooks = {
  keys: executionKeys,
  useFlowExecutionSummaries,
  useExecutionFeed,
  useExecutionStats,
  useLiveExecutionState,
  useExecution,
  useExecutionStepScreenshot,
  useSavedExecutionStep,
  useExecutionList,
  useExecutionState,
  useExecutionMutations,
};
