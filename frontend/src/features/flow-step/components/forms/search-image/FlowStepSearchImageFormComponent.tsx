import { centreClickOffset } from "@/shared/utils/image-size";
import type { FormMode } from "@/shared/enums/form-mode-enum";
import type z from "zod";

import { zodResolver } from "@hookform/resolvers/zod";
import { FormProvider, useForm, useWatch } from "react-hook-form";
import { useCallback, useEffect, useRef, useState } from "react";
import { Button } from "primereact/button";
import { Message } from "primereact/message";

import { FlowStepFormLayoutComponent } from "@/features/flow-step/components/forms/shared/FlowStepFormLayoutComponent";
import { BackendApiService } from "@/shared/services/backend-api-service";
import { FlowStepDto } from "@/shared/models/database/flow-step-dto";
import { FlowStepTemplateDto } from "@/shared/models/database/flow-step-template-dto";
import { FlowTemplateDto } from "@/shared/models/database/flow-template-dto";
import type { FlowAreaPreviewDto } from "@/shared/models/database/flow-area-preview-dto";
import type { ImageSearchTestResultDto } from "@/shared/models/database/image-search-test-result-dto";
import { useWindowOverlay } from "@/windows/overlay/hooks/use-window-overlay";
import { useWindowImageEditor } from "@/windows/image-editor/hooks/use-window-image-editor";
import { useDialogStore } from "@/shared/components/modal-component/store/dialog-store";
import DisabledTooltipComponent from "@/shared/components/DisabledTooltipComponent";
import { FlowStepSearchImageSchema } from "@/features/flow-step/components/forms/search-image/flow-step-search-image.zod";
import FlowStepSearchImageFormFieldsComponent from "@/features/flow-step/components/forms/search-image/FlowStepSearchImageFormFieldsComponent";
import { FlowStepTemplateListComponent } from "@/features/flow-step/components/forms/search-image/FlowStepTemplateListComponent";
import FlowStepSearchImageTestDialogComponent from "@/features/flow-step/components/forms/search-image/FlowStepSearchImageTestDialogComponent";
import { FlowTemplateAddDialogComponent } from "@/features/flow-step/components/forms/search-image/FlowTemplateAddDialogComponent";
import { FlowTemplateSharedDialogComponent } from "@/features/flow-step/components/forms/search-image/FlowTemplateSharedDialogComponent";
import { MatchModes } from "@/features/flow-step/components/forms/shared/match-modes";
import { FlowPartHooks } from "@/features/workflow/hooks/use-flow-parts";
import { FlowParts } from "@/features/workflow/flow-parts";
import { FlowHooks } from "@/features/flow/hooks/use-flow";
import { FlowAreaScaling } from "@/features/flow-area/flow-area-scaling";
import { SystemPermissionHooks } from "@/features/system-permission/hooks/use-system-permission";
import { isImageEditorPoint } from "@/windows/image-editor/utils/is-image-editor-point";
import type { ImageSearchTestImageDto } from "@/shared/models/database/image-search-test-image-dto";
import type { ImageSearchTestRun } from "@/features/flow-step/components/forms/search-image/image-search-test";

const ADD_TEMPLATE_ID = "image-search-add-template";
const SHARED_TEMPLATE_ID = "image-search-shared-template";

// What an edit changed about a picture, or null when the window was closed without one.
type PictureChange = (picture: FlowTemplateDto) => Promise<Partial<FlowTemplateDto> | null>;

interface Props {
  formMode: FormMode;
  defaultValues: FlowStepDto;
  onSubmit: (formValues: FlowStepDto) => void;
  onCancel: () => void;
  onEdit: () => void;
}

export default function FlowStepSearchImageFormComponent({
  formMode,
  defaultValues,
  onSubmit,
  onCancel,
  onEdit,
}: Props) {
  const form = useForm<z.infer<typeof FlowStepSearchImageSchema>>({
    resolver: zodResolver(FlowStepSearchImageSchema),
    mode: "onChange",
    defaultValues: { ...defaultValues } as never,
  });

  const {
    formState: { isValid, isDirty },
    trigger,
  } = form;

  // Templates are a list rather than form fields: they carry binary and are edited through
  // their own windows.
  const [images, setImages] = useState<FlowStepTemplateDto[]>(
    defaultValues.flowStepTemplates ?? [],
  );

  // Capturing a template opens a window and waits, so by the time it resolves this component has
  // re-rendered and anything read from the closure is from before. Updates are computed against
  // the ref instead, so a slow capture cannot drop what came before it.
  const imagesRef = useRef(images);

  // Every template edit goes through here so it lands in the form too. Without that the list is
  // invisible to react-hook-form, isDirty never flips, and Save stays disabled. Setting the real
  // value rather than a flag also means undoing a change goes back to clean.
  const applyImages = useCallback(
    (update: (previous: FlowStepTemplateDto[]) => FlowStepTemplateDto[]) => {
      const next = update(imagesRef.current);

      imagesRef.current = next;
      setImages(next);
      form.setValue("flowStepTemplates", next, { shouldDirty: true });
    },
    [form],
  );

  const [testResult, setTestResult] = useState<ImageSearchTestResultDto | null>(
    null,
  );
  // The templates and mode the result was found with, so the details read it against those.
  const [testRun, setTestRun] = useState<ImageSearchTestRun | null>(null);
  const [isTesting, setIsTesting] = useState(false);
  const [isDetailsOpen, setIsDetailsOpen] = useState(false);
  const [templateError, setTemplateError] = useState<string | null>(null);

  const { openWindow, isWindowOpen } = useWindowOverlay();
  const { openImageEditor } = useWindowImageEditor();
  const { openCustom } = useDialogStore();
  const { isGranted, reason } = SystemPermissionHooks.useGranted();

  // Which other steps link to each picture, as the flow was last saved.
  const { data: uses } = FlowPartHooks.useFlowStepUses(defaultValues.rootId || null);
  const sharedWith = images.map((x) =>
    x.flowTemplateId > 0 ? FlowParts.stepsSearchingFor(uses, x.flowTemplate.name, defaultValues.id) : [],
  );

  // A template captured in a game's area records the game window's size, so the list says whose.
  const { data: flow } = FlowHooks.useFlow(defaultValues.rootId || null);
  const flowAreaId = useWatch({ control: form.control, name: "flowAreaId" });
  const gameArea = FlowAreaScaling.gameAreaOf(flow?.flowAreas, flowAreaId);

  useEffect(() => {
    const timer = setTimeout(() => {
      trigger();
    }, 0);
    return () => clearTimeout(timer);
  }, [trigger]);

  const buildDto = (data?: z.infer<typeof FlowStepSearchImageSchema>) =>
    new FlowStepDto({
      ...defaultValues,
      ...(data ?? (form.getValues() as never)),
      flowAreaId: (data ?? form.getValues()).flowAreaId ?? undefined,
      flowStepTemplates: imagesRef.current,
    });

  // Capture a new picture, or link one the flow already has.
  const handleAddTemplate = () => {
    setTemplateError(null);

    openCustom(
      ADD_TEMPLATE_ID,
      <FlowTemplateAddDialogComponent
        flowId={defaultValues.rootId}
        stepName={form.getValues().name ?? ""}
        takenIds={imagesRef.current.map((x) => x.flowTemplateId).filter((x) => x > 0)}
        onCapture={handleCaptureTemplate}
        onReuse={reuseTemplate}
      />,
    );
  };

  // A template is measured against the area it is searched in - that area's size and DPI are
  // what let it scale on another screen - so there is no capturing one until the step has an
  // area. The drag is confined to it, because a template from outside it can never be found.
  const handleCaptureTemplate = async () => {
    setTemplateError(null);

    const areaId = form.getValues().flowAreaId;
    if (!areaId) {
      setTemplateError(
        "Pick where to look first. A template is measured against the area it is searched in.",
      );
      return;
    }

    // An area added in this same editing session only has a temporary negative id, so there is
    // nothing for the backend to resolve yet.
    if (areaId < 0) {
      setTemplateError(
        "Save the flow before capturing in that area, which has not been created yet.",
      );
      return;
    }

    try {
      const area = await BackendApiService.FlowArea.getPreview(areaId);
      if (!area.isResolved) {
        setTemplateError(
          area.errorMessage ??
            "The search area is not on screen right now, so a template cannot be measured against it.",
        );
        return;
      }

      const selection = await openWindow(
        {
          x: area.locationX,
          y: area.locationY,
          width: area.width,
          height: area.height,
        },
        "Search area",
        true,
      );
      if (!selection) return;

      if (!selection.image) {
        setTemplateError("The template could not be cut from the screenshot. Capture it again.");
        return;
      }

      addTemplate(selection.image, area);
    } catch (err) {
      // Without this the capture fails and the list simply stays empty, which reads as the
      // button doing nothing.
      console.error(err);
      setTemplateError(
        err instanceof Error ? err.message : "The template could not be captured.",
      );
    }
  };

  // The name is only what the list shows until the save gives the picture its file name.
  const addTemplate = (screenshot: string, area: FlowAreaPreviewDto) => {
    applyImages((previous) => [
      ...previous,
      new FlowStepTemplateDto({
        accuracy: MatchModes.DEFAULT_ACCURACY,
        flowTemplate: new FlowTemplateDto({
          name: `Template ${previous.length + 1}`,
          templateImage: screenshot,
          authoredFlowAreaWidth: area.scalingAreaWidth,
          authoredFlowAreaHeight: area.scalingAreaHeight,
          authoredDpi: area.dpi,
          ...centreClickOffset(screenshot),
        }),
      }),
    ]);
  };

  // The step links to the picture; the accuracy is its own, on the default.
  const reuseTemplate = (template: FlowTemplateDto) => {
    applyImages((previous) => [
      ...previous,
      new FlowStepTemplateDto({
        accuracy: MatchModes.DEFAULT_ACCURACY,
        flowTemplateId: template.id,
        flowTemplate: new FlowTemplateDto(template),
      }),
    ]);
  };

  // A copy has no id, so the save makes it a new picture of the flow and only this step links to it.
  const editPicture = async (index: number, asCopy: boolean, change: PictureChange) => {
    const image = imagesRef.current[index];
    const changed = await change(image.flowTemplate);
    if (!changed) return;

    if (!asCopy) {
      updateImage(
        index,
        new FlowStepTemplateDto({
          ...image,
          flowTemplate: new FlowTemplateDto({ ...image.flowTemplate, ...changed }),
        }),
      );
      return;
    }

    updateImage(
      index,
      new FlowStepTemplateDto({
        ...image,
        flowTemplateId: 0,
        flowTemplate: new FlowTemplateDto({
          ...image.flowTemplate,
          ...changed,
          id: 0,
          name: `Template ${index + 1}`,
          flowStepsCount: 0,
        }),
      }),
    );
  };

  // Changing a picture other steps link to asks first: for all of them, or a copy for this step.
  const askThenEdit = (index: number, change: PictureChange) => {
    const others = sharedWith[index] ?? [];
    if (others.length === 0) {
      editPicture(index, false, change);
      return;
    }

    openCustom(
      SHARED_TEMPLATE_ID,
      <FlowTemplateSharedDialogComponent
        template={imagesRef.current[index].flowTemplate}
        stepName={form.getValues().name ?? ""}
        otherSteps={others}
        onAll={() => editPicture(index, false, change)}
        onCopy={() => editPicture(index, true, change)}
      />,
    );
  };

  // Re-cropping moves every pixel, so a click point picked on the old image now points at
  // something else - or off the edge. The middle of the new one is the honest answer.
  const cropPicture: PictureChange = async (picture) => {
    if (!picture.templateImage) return null;

    const edited = await openImageEditor(picture.templateImage);
    if (typeof edited !== "string") return null;

    return { templateImage: edited, ...centreClickOffset(edited) };
  };

  const pickClickPoint: PictureChange = async (picture) => {
    if (!picture.templateImage) return null;

    const point = await openImageEditor(picture.templateImage, "PICK_POINT");
    if (!isImageEditorPoint(point)) return null;

    return { clickOffsetX: point.x, clickOffsetY: point.y };
  };

  const handleEditImage = (index: number) => askThenEdit(index, cropPicture);
  const handleSetClickPoint = (index: number) => askThenEdit(index, pickClickPoint);
  const handleEditCopy = (index: number) => editPicture(index, true, cropPicture);

  const updateImage = (index: number, image: FlowStepTemplateDto) =>
    applyImages((previous) => previous.map((x, i) => (i === index ? image : x)));

  const handleTest = async () => {
    setIsTesting(true);
    try {
      const dto = buildDto();
      const result = await BackendApiService.FlowStep.testImageSearch(dto);

      setTestResult(result);
      setTestRun({
        images: dto.flowStepTemplates ?? [],
        searchMode: dto.searchMode,
        maxMatches: dto.maxMatches,
      });
    } catch (err) {
      console.error(err);
    } finally {
      setIsTesting(false);
    }
  };

  // Written to the form like the slider would, so Save is what keeps it.
  const handleUseAccuracy = (index: number, accuracy: number) =>
    updateImage(index, new FlowStepTemplateDto({ ...imagesRef.current[index], accuracy }));

  const testResultsByIndex = new Map<number, ImageSearchTestImageDto>(
    (testResult?.images ?? []).map((x, index) => [index, x]),
  );

  return (
    <FormProvider {...form}>
      <form onSubmit={(e) => form.handleSubmit((data) => onSubmit(buildDto(data)))(e)}>
        <FlowStepFormLayoutComponent
          formMode={formMode}
          isValid={isValid}
          isDirty={isDirty}
          onEdit={onEdit}
          onCancel={onCancel}
          baseValues={defaultValues}
          testAction={
            <div className="flex gap-2">
              <DisabledTooltipComponent
                tooltip={reason}
                position="top"
              >
                <Button
                  type="button"
                  label="Test now"
                  icon="pi pi-play"
                  loading={isTesting}
                  disabled={images.length === 0 || !isGranted}
                  onClick={handleTest}
                  outlined
                  tooltip="Searches the live screen without clicking anything"
                  tooltipOptions={{ position: "top" }}
                />
              </DisabledTooltipComponent>

              <Button
                type="button"
                label="Details"
                icon="pi pi-image"
                disabled={!testResult?.isResolved}
                onClick={() => setIsDetailsOpen(true)}
                outlined
                severity="secondary"
                tooltip="See what matched, and where it would click"
                tooltipOptions={{ position: "top" }}
              />
            </div>
          }
        >
          <FlowStepSearchImageFormFieldsComponent
            flowId={defaultValues.flowId ?? defaultValues.rootId}
            isDisabled={formMode === "VIEW"}
          />

          <FlowStepTemplateListComponent
            images={images}
            testResults={testResultsByIndex}
            sharedWith={sharedWith}
            gameName={gameArea?.name ?? null}
            isDisabled={formMode === "VIEW" || isWindowOpen}
            onAdd={handleAddTemplate}
            onEditImage={handleEditImage}
            onSetClickPoint={handleSetClickPoint}
            onEditCopy={handleEditCopy}
            onChange={updateImage}
            onRemove={(index) =>
              applyImages((previous) => previous.filter((_, i) => i !== index))
            }
          />

          {templateError && (
            <Message
              severity="error"
              className="w-full justify-content-start mt-2"
              text={templateError}
            />
          )}

          {testResult && !testResult.isResolved && (
            <Message
              severity="error"
              className="w-full justify-content-start mt-3"
              text={testResult.errorMessage ?? "Could not resolve the search area."}
            />
          )}

          {testResult?.isResolved && (
            <Message
              severity={testResult.wouldSucceed ? "success" : "warn"}
              className="w-full justify-content-start mt-3"
              text={
                testResult.wouldSucceed
                  ? `Would succeed. ${testResult.totalMatches} match(es) in ${testResult.searchAreaWidth}×${testResult.searchAreaHeight}.`
                  : `Would go on to the Failure steps. ${testResult.totalMatches} match(es) found.`
              }
            />
          )}
        </FlowStepFormLayoutComponent>
      </form>

      {/* Outside the form, so nothing in it can submit the step. */}
      {testResult && testRun && (
        <FlowStepSearchImageTestDialogComponent
          isVisible={isDetailsOpen}
          result={testResult}
          run={testRun}
          images={images}
          isTesting={isTesting}
          canEdit={formMode !== "VIEW"}
          onTestAgain={handleTest}
          onUseAccuracy={handleUseAccuracy}
          onHide={() => setIsDetailsOpen(false)}
        />
      )}
    </FormProvider>
  );
}
