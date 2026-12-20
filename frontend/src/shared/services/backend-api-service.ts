import type { BackendStatus, IpcBroadcastMessage, IpcRequestMessage } from "../../../../electron/shared/types";
import type { LazyResponseDto } from "@/shared/models/lazy-data/lazy-response-dto";
import type { LazyDto } from "@/shared/models/lazy-data/lazy-dto";
import type { FlowDto } from "@/shared/models/database/flow-dto";
import type { FlowValidationResultDto } from "@/shared/models/database/flow-validation-result-dto";
import type { TreeNodeDto } from "@/shared/models/tree-node-dto";
import type { FlowStepDeleteImpactDto } from "@/shared/models/database/flow-step-delete-impact-dto";
import type { TreeNodeRequestDto } from "@/shared/models/tree-node-request.dto";
import type { FlowStepMoveDto } from "@/shared/models/flow-step-move.dto";
import type { FlowStepScriptLineDto } from "@/shared/models/flow-step-script-line-dto";
import type { FlowStepDto } from "@/shared/models/database/flow-step-dto";
import type { FlowTemplateDto } from "@/shared/models/database/flow-template-dto";
import type { FlowAreaDto } from "@/shared/models/database/flow-area-dto";
import type { FlowPointDto } from "@/shared/models/database/flow-point-dto";
import type { FlowInputDto } from "@/shared/models/database/flow-input-dto";
import type { FlowStepUseDto } from "@/shared/models/flow-step-use-dto";
import type { FlowAreaPreviewDto } from "@/shared/models/database/flow-area-preview-dto";
import type { ImageSearchTestResultDto } from "@/shared/models/database/image-search-test-result-dto";
import type { ShellCommandResultDto } from "@/shared/models/database/shell-command-result-dto";
import type { SearchTextTestResultDto } from "@/shared/models/database/search-text-test-result-dto";
import type { OcrLanguageDto } from "@/shared/models/database/ocr-language-dto";
import type { AppSettingDto } from "@/shared/models/database/app-setting-dto";
import type { AppSettingKeyEnum } from "@/shared/enums/backend/app-setting-key-enum";
import type { RecordingSetupDto } from "@/shared/models/recording-setup-dto";
import type { RecordingResultDto } from "@/shared/models/recording-result-dto";
import type { RecordingScreenDto } from "@/shared/models/recording-screen-dto";
import type { RecordingGestureDto } from "@/shared/models/recording-gesture-dto";
import type { ReviewedRecordingDto } from "@/shared/models/reviewed-recording-dto";
import type { FlowScriptImportResultDto } from "@/shared/models/flow-script-import-result-dto";
import type { RecordingDraftPositionDto } from "@/shared/models/recording-draft-position-dto";
import type { FlowGenerationResultDto } from "@/shared/models/flow-generation-result-dto";
import type { RecordingDraftRevisionDto } from "@/shared/models/recording-draft-revision-dto";
import type { ProposedCheckDropDto } from "@/shared/models/proposed-check-drop-dto";
import type { FlowScriptPreviewDto } from "@/shared/models/flow-script-preview-dto";
import type { ShellCommandModeDto } from "@/shared/models/database/shell-command-mode-dto";
import type { LookupRequestDto } from "@/shared/models/lazy-data/lookup-request.dto";
import type { LookupResponseDto } from "@/shared/models/lazy-data/lookup-response.dto";
import type { LookupItemDto } from "@/shared/models/lazy-data/lookup-item.dto";
import type { DiscordBotDto } from "@/shared/models/database/discord-bot-dto";
import type { ExtractSubFlowDto } from "@/shared/models/database/extract-sub-flow-dto";
import type { CloneFlowDto } from "@/shared/models/database/clone-flow-dto";
import type { FlowHealthDto } from "@/shared/models/database/flow-health-dto";
import type { FlowSearchHitDto } from "@/shared/models/flow-search-hit-dto";
import type { ScreenshotRequestDto } from "@/shared/models/lazy-data/screenshot-request.dto";
import type { ScreenPointDto } from "@/shared/models/screen-point.dto";
import type { ExecutionDto } from "@/shared/models/database/execution-dto";
import type { ExecutionStartDto } from "@/shared/models/execution-start-dto";
import type { ExecutionStepRangeDto } from "@/shared/models/execution-step-range-dto";
import type { ExecutionStepDto } from "@/shared/models/database/execution-step-dto";
import type { ExecutionStateDto } from "@/shared/models/execution-state-dto";
import type { FlowExecutionSummaryDto } from "@/shared/models/database/flow-execution-summary-dto";
import type { ExecutionFeedItemDto } from "@/shared/models/database/execution-feed-item-dto";
import type { ExecutionFeedRequestDto } from "@/shared/models/execution-feed-request-dto";
import type { ExecutionStatsDto } from "@/shared/models/database/execution-stats-dto";
import type { ExecutionStatsRequestDto } from "@/shared/models/execution-stats-request-dto";
import type { AiModelsDto } from "@/shared/models/ai-models-dto";
import type { AiLocalModelStatusDto } from "@/shared/models/ai-local-model-status-dto";
import type { AiModelSuggestionDto } from "@/shared/models/ai-model-suggestion-dto";
import type { AiModelDownloadEventDto } from "@/shared/models/ai-model-download-event-dto";
import type { AiChatRequestDto } from "@/shared/models/ai-chat/ai-chat-request-dto";
import type { AiChatAvailabilityDto } from "@/shared/models/ai-chat/ai-chat-availability-dto";
import type { CleanupStatusDto } from "@/shared/models/cleanup/cleanup-status-dto";
import type { SystemPermissionStatusDto } from "@/shared/models/system-permission/system-permission-status-dto";
import type { ExtractSubFlowResultDto } from "@/shared/models/database/extract-sub-flow-result-dto";
import type { FlowScriptExportResultDto } from "@/shared/models/flow-script-export/flow-script-export-result-dto";
import type { FlowScriptExportFolderDto } from "@/shared/models/flow-script-export/flow-script-export-folder-dto";
import type { FlowStepPasteDto } from "@/shared/models/flow-step-paste-dto";
import type { FlowStepDisabledDto } from "@/shared/models/flow-step-disabled-dto";
import type { FlowStepMovePreviewDto } from "@/shared/models/flow-step-move-preview-dto";
import type { RecordingGestureDecisionDto } from "@/shared/models/recording-gesture-decision-dto";
import type { RecordingGestureRuleDto } from "@/shared/models/recording-gesture-rule-dto";
import type { RepositoryStatusDto } from "@/shared/models/repository/repository-status-dto";
import type { RepositoryFileChangeDto } from "@/shared/models/repository/repository-file-change-dto";
import type { RepositoryFlowChangesDto } from "@/shared/models/repository/repository-flow-changes-dto";
import type { RepositoryCommitRequestDto } from "@/shared/models/repository/repository-commit-request-dto";
import type { RepositoryCommitDto } from "@/shared/models/repository/repository-commit-dto";
import type { RepositoryFlowCommitRequestDto } from "@/shared/models/repository/repository-flow-commit-request-dto";
import type { RepositoryFlowCommitDto } from "@/shared/models/repository/repository-flow-commit-dto";
import type { RepositoryBranchDto } from "@/shared/models/repository/repository-branch-dto";
import type { RepositoryBranchSwitchDto } from "@/shared/models/repository/repository-branch-switch-dto";
import type { RepositoryConnectRequestDto } from "@/shared/models/repository/repository-connect-request-dto";
import type { RepositoryPullDto } from "@/shared/models/repository/repository-pull-dto";
import type { RepositoryConnectDto } from "@/shared/models/repository/repository-connect-dto";
import type { RepositoryPushDto } from "@/shared/models/repository/repository-push-dto";
import type { WindowMatchTestRequestDto } from "@/shared/models/window-match-test-request-dto";
import type { WindowMatchTestResultDto } from "@/shared/models/window-match-test-result-dto";

export const BackendApiService = {
  greet: (name: string) => call<{ greeting: string }>("greet", { name }),

  Flow: {
    create: (dto: FlowDto) => call<number>("Flow.create", dto),
    /** A new flow with a copy of everything the flow has, and its id. */
    clone: (dto: CloneFlowDto) => call<number>("Flow.clone", dto),
    update: (dto: FlowDto) => call<FlowDto>("Flow.update", dto),
    delete: (id: number) => call<boolean>("Flow.delete", id),

    get: (id: number) => call<FlowDto>("Flow.get", id),
    getLazy: (dto: LazyDto) =>
      call<LazyResponseDto<FlowDto>>("Flow.getLazy", dto),
    getTreeNodes: (id: number) => call<TreeNodeDto[]>("Flow.getTreeNodes", id),
    /** What each step uses: its area, locations, {{names}} and templates. */
    getStepUses: (id: number) => call<FlowStepUseDto[]>("Flow.getStepUses", id),
    validate: (id: number) =>
      call<FlowValidationResultDto>("Flow.validate", id),

    getCallers: (id: number) => call<LookupItemDto[]>("Flow.getCallers", id),
    getHealth: (flowIds: number[]) =>
      call<FlowHealthDto[]>("Flow.getHealth", { flowIds }),
    promoteToSubFlow: (id: number) => call<boolean>("Flow.promoteToSubFlow", id),
    search: (text: string) => call<FlowSearchHitDto[]>("Flow.search", text),
    extractSubFlow: (dto: ExtractSubFlowDto) =>
      call<ExtractSubFlowResultDto>("Flow.extractSubFlow", dto),
  },

  FlowScript: {
    // The script and a folder of its templates, named after the flow. An empty folder is the export folder.
    export: (flowId: number, folderPath: string) =>
      call<FlowScriptExportResultDto>("FlowScript.export", { flowId, folderPath }),
    // A file that does not read cleanly is an answer with errors, not a failure.
    import: (scriptPath: string) =>
      call<FlowScriptImportResultDto>("FlowScript.import", { scriptPath }),
    // What importing would do, with nothing saved.
    preview: (scriptPath: string) =>
      call<FlowScriptPreviewDto>("FlowScript.preview", { scriptPath }),
    getExportFolder: () => call<FlowScriptExportFolderDto>("FlowScript.getExportFolder"),
    // The script Export would write, with nothing written.
    render: (flowId: number) => call<string>("FlowScript.render", flowId),
  },

  Repository: {
    getStatus: () => call<RepositoryStatusDto>("Repository.getStatus"),
    // Every file not committed yet, whichever flow it belongs to.
    getChanges: () => call<RepositoryFileChangeDto[]>("Repository.getChanges"),
    getFlowChanges: (flowId: number) =>
      call<RepositoryFlowChangesDto>("Repository.getFlowChanges", flowId),
    // Exactly the files named, nothing else.
    commit: (dto: RepositoryCommitRequestDto) =>
      call<RepositoryCommitDto>("Repository.commit", dto),
    getFlowHistory: (flowId: number) =>
      call<RepositoryCommitDto[]>("Repository.getFlowHistory", flowId),
    getFlowCommit: (dto: RepositoryFlowCommitRequestDto) =>
      call<RepositoryFlowCommitDto>("Repository.getFlowCommit", dto),
    // The flow back as the last commit has it.
    discard: (flowId: number) =>
      call<FlowScriptImportResultDto>("Repository.discard", flowId),
    // The flow back as an older commit has it, as a change not committed yet.
    restore: (dto: RepositoryFlowCommitRequestDto) =>
      call<FlowScriptImportResultDto>("Repository.restore", dto),
    getBranches: () => call<RepositoryBranchDto[]>("Repository.getBranches"),
    // At the last commit, and checked out; nothing else changes.
    createBranch: (name: string) => call<RepositoryBranchDto>("Repository.createBranch", name),
    // Every flow brought to the branch's version; REPOSITORY_BRANCH_SWITCH says how far.
    switchBranch: (name: string) => call<RepositoryBranchSwitchDto>("Repository.switchBranch", name),
    // An empty remote is sent every branch; one with history says what a pull would do.
    connect: (dto: RepositoryConnectRequestDto) => call<RepositoryConnectDto>("Repository.connect", dto),
    // Fetches, and says what pulling the branch checked out would bring and drop.
    previewPull: () => call<RepositoryPullDto>("Repository.previewPull"),
    // The branch moved to that remote commit, every flow with it; REPOSITORY_BRANCH_SWITCH says how far.
    pull: (remoteSha: string) => call<RepositoryBranchSwitchDto>("Repository.pull", remoteSha),
    push: () => call<RepositoryPushDto>("Repository.push"),
  },

  DiscordBot: {
    create: (dto: DiscordBotDto) => call<number>("DiscordBot.create", dto),
    update: (dto: DiscordBotDto) => call<DiscordBotDto>("DiscordBot.update", dto),
    delete: (id: number) => call<boolean>("DiscordBot.delete", id),

    get: (id: number) => call<DiscordBotDto>("DiscordBot.get", id),
    getLazy: (dto: LazyDto) =>
      call<LazyResponseDto<DiscordBotDto>>("DiscordBot.getLazy", dto),

    /** Sends immediately, skipping the throttle. Takes form values so an unsaved URL can be checked. */
    test: (dto: { webhookUrl: string; botName: string; avatarUrl: string }) =>
      call<boolean>("DiscordBot.test", dto),
  },

  FlowStep: {
    create: (dto: FlowStepDto) => call<number>("FlowStep.create", dto),
    update: (dto: FlowStepDto) => call<FlowStepDto>("FlowStep.update", dto),
    delete: (id: number) => call<boolean>("FlowStep.delete", id),
    getDeleteImpact: (id: number) =>
      call<FlowStepDeleteImpactDto>("FlowStep.getDeleteImpact", id),

    get: (id: number) => call<FlowStepDto>("FlowStep.get", id),
    getDataTable: (dto: LazyDto) =>
      call<LazyResponseDto<FlowStepDto>>("FlowStep.getLazy", dto),
    getTreeNodes: (dto: TreeNodeRequestDto) =>
      call<TreeNodeDto[]>("FlowStep.getTreeNodes", dto),

    /** A whole flow in one query, for a screen that needs every step at once. */
    getTreeNodesRecursive: (flowId: number) =>
      call<TreeNodeDto[]>("FlowStep.getTreeNodesRecursive", flowId),
    getMovePreview: (dto: FlowStepMoveDto) =>
      call<FlowStepMovePreviewDto>("FlowStep.getMovePreview", dto),
    move: (dto: FlowStepMoveDto) => call<boolean>("FlowStep.move", dto),
    /** The id of the copy. */
    paste: (dto: FlowStepPasteDto) => call<number>("FlowStep.paste", dto),
    setDisabled: (dto: FlowStepDisabledDto) => call<boolean>("FlowStep.setDisabled", dto),
    getScriptLine: (dto: FlowStepDto) =>
      call<FlowStepScriptLineDto>("FlowStep.getScriptLine", dto),
    testImageSearch: (dto: FlowStepDto) =>
      call<ImageSearchTestResultDto>("FlowStep.testImageSearch", dto),
    testShellCommand: (dto: FlowStepDto) =>
      call<ShellCommandResultDto>("FlowStep.testShellCommand", dto),
    testSearchText: (dto: FlowStepDto) =>
      call<SearchTextTestResultDto>("FlowStep.testSearchText", dto),
    /** Moves or drags the real cursor as the step would. Saved locations only. */
    testCursor: (dto: FlowStepDto) => call<boolean>("FlowStep.testCursor", dto),
  },

  FlowTemplate: {
    /** Every picture of the flow, with its image and how many steps link to it. */
    getByFlow: (flowId: number) =>
      call<FlowTemplateDto[]>("FlowTemplate.getByFlow", flowId),
    /** The picture and its click point, for every step that links to it. */
    update: (dto: FlowTemplateDto) =>
      call<FlowTemplateDto>("FlowTemplate.update", dto),
  },

  FlowArea: {
    create: (dto: FlowAreaDto) =>
      call<number>("FlowArea.create", dto),
    update: (dto: FlowAreaDto) =>
      call<FlowAreaDto>("FlowArea.update", dto),
    delete: (id: number) => call<boolean>("FlowArea.delete", id),
    get: (id: number) => call<FlowAreaDto>("FlowArea.get", id),
    getLazy: (dto: LazyDto) =>
      call<LazyResponseDto<FlowAreaDto>>("FlowArea.getLazy", dto),
    getPreview: (id: number) =>
      call<FlowAreaPreviewDto>("FlowArea.getPreview", id),
  },

  FlowPoint: {
    create: (dto: FlowPointDto) => call<number>("FlowPoint.create", dto),
    update: (dto: FlowPointDto) =>
      call<FlowPointDto>("FlowPoint.update", dto),
    delete: (id: number) => call<boolean>("FlowPoint.delete", id),
    get: (id: number) => call<FlowPointDto>("FlowPoint.get", id),
    getPreview: (id: number) =>
      call<ScreenPointDto>("FlowPoint.getPreview", id),
    /** Where a location as its form has it lands now, measured from its saved area. */
    resolve: (dto: FlowPointDto) =>
      call<ScreenPointDto>("FlowPoint.resolve", dto),
  },

  FlowInput: {
    create: (dto: FlowInputDto) => call<number>("FlowInput.create", dto),
    update: (dto: FlowInputDto) =>
      call<FlowInputDto>("FlowInput.update", dto),
    delete: (id: number) => call<boolean>("FlowInput.delete", id),
  },

  Lookup: {
    window: (dto: LookupRequestDto) =>
      call<LookupResponseDto>("Lookup.window", dto),
    monitor: (dto: LookupRequestDto) =>
      call<LookupResponseDto>("Lookup.monitor", dto),
    flowStep: (dto: LookupRequestDto) =>
      call<LookupResponseDto>("Lookup.flowStep", dto),
    flowPoint: (dto: LookupRequestDto) =>
      call<LookupResponseDto>("Lookup.flowPoint", dto),
    flowArea: (dto: LookupRequestDto) =>
      call<LookupResponseDto>("Lookup.flowArea", dto),
    subFlow: (dto: LookupRequestDto) =>
      call<LookupResponseDto>("Lookup.subFlow", dto),
    discordBot: (dto: LookupRequestDto) =>
      call<LookupResponseDto>("Lookup.discordBot", dto),

    /** Steps whose result a Notify step can include from where it sits: the ones it is under, either side. */
    reportedStep: (dto: LookupRequestDto) =>
      call<LookupResponseDto>("Lookup.reportedStep", dto),

    /** Steps a Break can leave, by its parent: flowId and parent flowStepId. */
    break: (dto: LookupRequestDto) =>
      call<LookupResponseDto>("Lookup.break", dto),

    /** Runs a window matcher against this machine and returns every window it hits. */
    testWindowMatch: (dto: WindowMatchTestRequestDto) =>
      call<WindowMatchTestResultDto>("Lookup.testWindowMatch", dto),

    /** What starts the app a window belongs to: its Steam game's link, on Linux its package's launcher, or its program. Empty when unreadable. */
    launchCommand: (processId: number) => call<string>("Lookup.launchCommand", processId),

    shellCommandModes: () => call<ShellCommandModeDto[]>("Lookup.shellCommandModes"),
    ocrLanguages: () => call<OcrLanguageDto[]>("Lookup.ocrLanguages"),
    aiModels: () => call<AiModelsDto>("Lookup.aiModels"),
    aiModelSuggestions: () =>
      call<AiModelSuggestionDto[]>("Lookup.aiModelSuggestions"),
  },


  Recording: {
    // Creates the flow the recording goes into, and returns its id.
    setup: (dto: RecordingSetupDto) => call<number>("Recording.setup", dto),

    // With a flow, against its main area.
    // Electron's process owns every StepinFlow window, and nothing done on them is recorded.
    start: async (flowId: number) => {
      const electronProcessId = await window.electronApi.electronProcess.getId();
          return call<boolean>("Recording.start", { flowId, electronProcessId });
    },
    pause: () => call<boolean>("Recording.pause"),
    resume: () => call<boolean>("Recording.resume"),
    // The bar's Stage button, as its key: where a stage begins, for Review to name.
    markStage: () => call<boolean>("Recording.markStage"),
    // Returns at once. The recording is then worked through in the background: RECORDING_PROGRESS
    // says how far, then READY, and getResult has it. Stopped already, it is left as it is.
    stop: () => call<boolean>("Recording.stop"),
    getResult: () => call<RecordingResultDto>("Recording.getResult"),
    // An action's own press, or for a key or typed text the last click before it. Null with no main area.
    getScreen: (actionIndex: number) =>
      callNullable<RecordingScreenDto>("Recording.getScreen", actionIndex),
    // Once, as the tester continues from Review.
    review: (dto: ReviewedRecordingDto) => call<boolean>("Recording.review", dto),
    // The gesture the recording is paused at, asking what it is for. Null once it no longer asks.
    getGesture: () => callNullable<RecordingGestureDto>("Recording.getGesture"),
    // An answer for Review to start from, or null to leave it for Review. Resumes the recording.
    decideGesture: (dto: RecordingGestureDecisionDto) => call<boolean>("Recording.decideGesture", dto),
    // As an execution would test it, against the words read on what the gesture pressed.
    testGestureRule: (dto: RecordingGestureRuleDto) => call<boolean>("Recording.testGestureRule", dto),
    // The reviewed recording written into its flow with no model, as an imported file would be,
    // with what was saved for the Check page.
    importDraft: (flowId: number) =>
      call<FlowGenerationResultDto>("Recording.importDraft", flowId),
    // Into a flow that already existed, at a position: only the new rows are written.
    insertDraft: (dto: RecordingDraftPositionDto) =>
      call<FlowScriptImportResultDto>("Recording.insertDraft", dto),
    // Starts the model's draft and returns. FLOW_GENERATION_PROGRESS says how far, then DONE,
    // and getGeneratedDraft has what was saved.
    generateDraft: (flowId: number) => call<boolean>("Recording.generateDraft", flowId),
    // The Check page's "Ask for changes", followed the same way.
    reviseDraft: (dto: RecordingDraftRevisionDto) => call<boolean>("Recording.reviseDraft", dto),
    // A check the model added, out of the flow; what its Success branch held takes its place.
    dropProposedCheck: (dto: ProposedCheckDropDto) =>
      call<FlowGenerationResultDto>("Recording.dropProposedCheck", dto),
    getGeneratedDraft: () => callNullable<FlowGenerationResultDto>("Recording.getGeneratedDraft"),
    // The request shown as WAITING_TO_SEND goes to the cloud model, and the generation goes on.
    sendDraftRequest: () => call<boolean>("Recording.sendDraftRequest"),
    // Saves nothing.
    cancelDraftGeneration: () => call<boolean>("Recording.cancelDraftGeneration"),
    // The flow the setup created goes with it while nothing but the setup is in it.
    discard: (flowId?: number) => call<boolean>("Recording.discard", { flowId }),
  },

  Settings: {
    getAll: () => call<AppSettingDto[]>("Settings.getAll"),
    set: (key: AppSettingKeyEnum, value: string) =>
      call<boolean>("Settings.set", { key, value }),
  },

  System: {
    // .Net returns byte[], which arrives here as a base64 string
    takeScreenshot: (dto: ScreenshotRequestDto) =>
      call<string>("System.takeScreenshot", dto),
    moveCursor: (dto: ScreenPointDto) =>
      call<boolean>("System.moveCursor", dto),
    downloadOcrLanguage: (language: string) =>
      call<boolean>("System.downloadOcrLanguage", language),
    inputRecordOverlayStart: () =>
      call<boolean>("System.inputRecordOverlayStart"),
    inputRecordOverlayStop: () =>
      call<boolean>("System.inputRecordOverlayStop"),
    inputRecordPointCaptureStart: () =>
      call<boolean>("System.inputRecordPointCaptureStart"),
    inputRecordPointCaptureStop: () =>
      call<boolean>("System.inputRecordPointCaptureStop"),
    inputRecordHotkeyStart: () => call<boolean>("System.inputRecordHotkeyStart"),
    inputRecordHotkeyStop: () => call<boolean>("System.inputRecordHotkeyStop"),
  },

  Execution: {
    start: (dto: ExecutionStartDto) => call<number>("Execution.start", dto),
    stop: () => call<boolean>("Execution.stop"),
    pause: () => call<boolean>("Execution.pause"),
    continue: () => call<boolean>("Execution.continue"),
    stepInto: () => call<boolean>("Execution.stepInto"),
    stepOver: () => call<boolean>("Execution.stepOver"),
    setBreakpoints: (flowStepIds: number[]) =>
      call<boolean>("Execution.setBreakpoints", flowStepIds),

    get: (id: number) => call<ExecutionDto>("Execution.get", id),
    getSteps: (dto: ExecutionStepRangeDto) => call<ExecutionStepDto[]>("Execution.getSteps", dto),
    getList: (flowId: number) => call<ExecutionDto[]>("Execution.getList", flowId),
    getState: () => call<ExecutionStateDto>("Execution.getState"),
    getFlowSummaries: () =>
      call<FlowExecutionSummaryDto[]>("Execution.getFlowSummaries"),
    getFeed: (dto: ExecutionFeedRequestDto) => call<ExecutionFeedItemDto[]>("Execution.getFeed", dto),
    getStats: (dto: ExecutionStatsRequestDto) => call<ExecutionStatsDto>("Execution.getStats", dto),
    getStepScreenshot: (executionStepId: number) =>
      callNullable<string>("Execution.getStepScreenshot", executionStepId),
    delete: (executionId: number) => call<boolean>("Execution.delete", executionId),
    // How many went: every execution of the flow but one still going.
    deleteForFlow: (flowId: number) => call<number>("Execution.deleteForFlow", flowId),
  },

  Cleanup: {
    getStatus: () => call<CleanupStatusDto>("Cleanup.getStatus"),
    // Starts it and returns. CLEANUP_PROGRESS says how it goes.
    start: () => call<boolean>("Cleanup.start"),
  },

  SystemPermission: {
    getStatus: () => call<SystemPermissionStatusDto>("SystemPermission.getStatus"),
    requestDesktop: () => call<boolean>("SystemPermission.requestDesktop"),
    stopDesktop: () => call<boolean>("SystemPermission.stopDesktop"),
    requestInput: () => call<boolean>("SystemPermission.requestInput"),
    stopInput: () => call<boolean>("SystemPermission.stopInput"),
    requestWindow: () => call<boolean>("SystemPermission.requestWindow"),
    stopWindow: () => call<boolean>("SystemPermission.stopWindow"),
    requestBrowserTabs: () => call<boolean>("SystemPermission.requestBrowserTabs"),
    stopBrowserTabs: () => call<boolean>("SystemPermission.stopBrowserTabs"),
  },

  Ai: {
    getStatus: () => call<boolean>("Ai.getStatus"),
    getLocalModelStatus: () => call<AiLocalModelStatusDto>("Ai.getLocalModelStatus"),
    freeLocalModel: () => call<boolean>("Ai.freeLocalModel"),
    getChatAvailability: () =>
      call<AiChatAvailabilityDto>("Ai.getChatAvailability"),
    getChatImages: (executionId: number) => call<string[]>("Ai.getChatImages", executionId),
    // Starts the answer and returns. AI_CHAT_EVENT says how it goes.
    ask: (dto: AiChatRequestDto) => call<boolean>("Ai.ask", dto),
    stopAnswer: (answerId: string) => call<boolean>("Ai.stopAnswer", answerId),
    downloadModel: (model: string) => call<boolean>("Ai.downloadModel", model),
    getDownloadState: () => callNullable<AiModelDownloadEventDto>("Ai.getDownloadState"),
    clearDownloadState: () => call<boolean>("Ai.clearDownloadState"),
  },

  onBroadcast: (callback: (msg: IpcBroadcastMessage<any>) => void): (() => void) => {
    return window.electronApi.backendApi.onBroadcast(callback);
  },

  getStatus: (): Promise<BackendStatus> => {
    return window.electronApi.backendApi.getStatus();
  },

  onStatusChange: (callback: (status: BackendStatus) => void): (() => void) => {
    return window.electronApi.backendApi.onStatusChange(callback);
  },
};

async function call<T = any>(action: string, payload: any = {}): Promise<T> {
  const data = await callNullable<T>(action, payload);

  if (data === null) {
    console.error(`Backend call returned no data [${action}]`);
    throw new Error(`Backend call returned no data [${action}]`);
  }

  return data;
}

// For actions whose answer is legitimately nothing. A missing payload is a value here, not a failure.
async function callNullable<T = any>(
  action: string,
  payload: any = {},
): Promise<T | null> {
  const msg: IpcRequestMessage = {
    action,
    payload,
  };

  const resultDto = await window.electronApi.backendApi.invoke<T>(msg);

  if (!resultDto.isSuccess) {
    console.error(`Backend call failed [${action}]`, resultDto?.errorMessage);
    throw new Error(resultDto?.errorMessage ?? `Backend call failed [${action}]`);
  }

  return resultDto.data ?? null;
}
