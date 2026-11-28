import { useState } from "react";
import { classNames } from "primereact/utils";
import { Message } from "primereact/message";
import { ScrollPanel } from "primereact/scrollpanel";
import { Splitter, SplitterPanel } from "primereact/splitter";

import type { FlowDto } from "@/shared/models/database/flow-dto";
import { DataTreeComponent } from "@/shared/components/data-tree/DataTreeComponent";
import { useWorkflowStore } from "@/features/workflow/store/workflow-store";
import { FlowPartHooks } from "@/features/workflow/hooks/use-flow-parts";
import { WorkflowTabsComponent } from "@/features/workflow/components/WorkflowTabsComponent";
import { WorkflowTreeExpansionComponent } from "@/features/workflow/components/WorkflowTreeExpansionComponent";
import { WorkflowTreeZoomComponent } from "@/features/workflow/components/WorkflowTreeZoomComponent";
import { WorkflowContentComponent } from "@/features/workflow/components/WorkflowContentComponent";
import { CopiedStepBarComponent } from "@/features/workflow/components/CopiedStepBarComponent";
import { WorkflowTemplateGridComponent } from "@/features/workflow/components/WorkflowTemplateGridComponent";
import { WorkflowTemplatePanelComponent } from "@/features/workflow/components/WorkflowTemplatePanelComponent";
import { WorkflowScriptComponent } from "@/features/workflow/components/WorkflowScriptComponent";
import { FlowAreaListComponent } from "@/features/flow-area/components/FlowAreaListComponent";
import { FlowAreaPanelComponent } from "@/features/flow-area/components/FlowAreaPanelComponent";
import { FlowPointListComponent } from "@/features/flow-point/components/FlowPointListComponent";
import { FlowPointPanelComponent } from "@/features/flow-point/components/FlowPointPanelComponent";
import { FlowInputListComponent } from "@/features/flow-input/components/FlowInputListComponent";
import { FlowInputPanelComponent } from "@/features/flow-input/components/FlowInputPanelComponent";
import { WorkflowIssueListComponent, type WorkflowPartTab } from "@/features/workflow/components/WorkflowIssueListComponent";
import { useFlowValidation } from "@/features/flow/hooks/use-flow-validation";
import { FlowValidation } from "@/features/flow/flow-validation";
import type { WorkflowPartSelection } from "@/features/workflow/components/WorkflowPartListComponent";

interface Props {
  flowId: number;
  flow: FlowDto | undefined;

  /** While the flow executes: it is read, and nothing changes it. */
  isReadOnly: boolean;
}

/**
 * The editor below its header: the tabs across the whole width, and under them what the tab lists on
 * the left and the picked one's form on the right. The Issues tab opens a step in the Flow tab's form.
 * The Script tab takes the whole width.
 *
 * The Flow tab is hidden rather than unmounted while another is open, so the tree keeps the
 * branches that were open and a half-edited step keeps its edits.
 */
export function WorkflowEditorComponent({ flowId, flow, isReadOnly }: Props) {
  const activeTab = useWorkflowStore((x) => x.activeTab);
  const setActiveTab = useWorkflowStore((x) => x.setActiveTab);
  const treeZoom = useWorkflowStore((x) => x.treeZoom);
  const { data: uses } = FlowPartHooks.useFlowStepUses(flowId);
  const { data: templates } = FlowPartHooks.useFlowTemplates(flowId);
  const { data: validation } = useFlowValidation(flowId);
  const issues = validation?.issues ?? [];

  const [area, setArea] = useState<WorkflowPartSelection>(null);
  const [location, setLocation] = useState<WorkflowPartSelection>(null);
  const [input, setInput] = useState<WorkflowPartSelection>(null);
  const [templateId, setTemplateId] = useState<number | null>(null);

  const isFlow = activeTab === "flow";
  const isScript = activeTab === "script";

  // The Issues tab fixes a step in the same form the Flow tab does.
  const showsStepForm = isFlow || activeTab === "issues";

  const openPart = (tab: WorkflowPartTab, id: number) => {
    if (tab === "areas") setArea(id);
    if (tab === "locations") setLocation(id);
    if (tab === "inputs") setInput(id);

    setActiveTab(tab);
  };

  const readOnlyMessage = isReadOnly && (
    <Message
      severity="info"
      text="This flow is executing. It can be edited again once the execution ends."
      className="w-full justify-content-start mb-3"
    />
  );

  return (
    <div className="flex flex-column flex-1 min-h-0">
      <WorkflowTabsComponent
        areaCount={flow?.flowAreas.length}
        locationCount={flow?.flowPoints.length}
        inputCount={flow?.flowInputs.length}
        templateCount={templates?.length}
        issueCount={issues.length > 0 ? issues.length : undefined}
        issueColor={FlowValidation.flowHealthOf(issues).color}
      />

      <div className="flex-1 min-h-0">
        <Splitter
          stateKey="workflow-editor-splitter" // remembers the user's choice in localStorage
          stateStorage="local"
          layout="horizontal"
          gutterSize={6}
          className={classNames("h-full border-none border-noround", { hidden: isScript })}
        >
          <SplitterPanel
            size={58}
            minSize={25}
            className="flex flex-column min-w-0"
            style={{ overflow: "hidden" }}
          >
            {/* Never flex and hidden together: PrimeFlex's flex comes later and wins. */}
            <div className={classNames("flex-column flex-1 min-h-0", isFlow ? "flex" : "hidden")}>
              <div className="flex align-items-center justify-content-end gap-2 px-3 pt-2">
                <WorkflowTreeExpansionComponent />
                <WorkflowTreeZoomComponent />
              </div>
              <CopiedStepBarComponent />
              <ScrollPanel
                className="flex-1 px-2"
                style={{ minHeight: 0 }}
              >
                {/* zoom rather than a font size: the rows' padding, icons and thumbnails are in rem
                    and would not follow. */}
                <div style={{ zoom: treeZoom / 100 }}>
                  <DataTreeComponent
                    flowId={flowId}
                    isReadOnly={isReadOnly}
                  />
                </div>
              </ScrollPanel>
            </div>

            {!isFlow && flow && (
              <ScrollPanel
                className="flex-1"
                style={{ minHeight: 0 }}
              >
                {activeTab === "areas" && (
                  <FlowAreaListComponent
                    areas={flow.flowAreas}
                    uses={uses}
                    selected={area}
                    onSelect={setArea}
                  />
                )}
                {activeTab === "locations" && (
                  <FlowPointListComponent
                    points={flow.flowPoints}
                    areas={flow.flowAreas}
                    uses={uses}
                    selected={location}
                    onSelect={setLocation}
                  />
                )}
                {activeTab === "inputs" && (
                  <FlowInputListComponent
                    inputs={flow.flowInputs}
                    uses={uses}
                    selected={input}
                    onSelect={setInput}
                  />
                )}
                {activeTab === "templates" && (
                  <WorkflowTemplateGridComponent
                    templates={templates}
                    selected={templateId}
                    onSelect={setTemplateId}
                  />
                )}
                {activeTab === "issues" && (
                  <WorkflowIssueListComponent
                    flowId={flowId}
                    flow={flow}
                    issues={issues}
                    onOpenPart={openPart}
                  />
                )}
              </ScrollPanel>
            )}
          </SplitterPanel>

          <SplitterPanel
            size={42}
            minSize={20}
            className="flex flex-column min-w-0"
            style={{ overflow: "hidden" }}
          >
            <ScrollPanel
              className={classNames("flex-1", { hidden: !showsStepForm })}
              style={{ minHeight: 0 }}
            >
              {/* A disabled fieldset turns off every button and field inside it. */}
              <fieldset
                disabled={isReadOnly}
                className="p-4 m-0 border-none min-w-0"
              >
                {readOnlyMessage}
                <WorkflowContentComponent />
              </fieldset>
            </ScrollPanel>

            {!showsStepForm && flow && (
              <ScrollPanel
                className="flex-1"
                style={{ minHeight: 0 }}
              >
                <fieldset
                  disabled={isReadOnly}
                  className="p-4 m-0 border-none min-w-0"
                >
                  {readOnlyMessage}
                  {activeTab === "areas" && (
                    <FlowAreaPanelComponent
                      flow={flow}
                      uses={uses}
                      selected={area}
                      onSelect={setArea}
                    />
                  )}
                  {activeTab === "locations" && (
                    <FlowPointPanelComponent
                      flow={flow}
                      uses={uses}
                      selected={location}
                      onSelect={setLocation}
                    />
                  )}
                  {activeTab === "inputs" && (
                    <FlowInputPanelComponent
                      flow={flow}
                      uses={uses}
                      selected={input}
                      onSelect={setInput}
                    />
                  )}
                  {activeTab === "templates" && (
                    <WorkflowTemplatePanelComponent
                      template={templates?.find((x) => x.id === templateId)}
                      uses={uses}
                    />
                  )}
                </fieldset>
              </ScrollPanel>
            )}
          </SplitterPanel>
        </Splitter>

        {isScript && (
          <ScrollPanel className="h-full">
            <WorkflowScriptComponent
              flowId={flowId}
              isReadOnly={isReadOnly}
            />
          </ScrollPanel>
        )}
      </div>
    </div>
  );
}
