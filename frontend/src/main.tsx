import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { createHashRouter, RouterProvider } from "react-router-dom";
import { PrimeReactProvider } from "primereact/api";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
// import { ReactQueryDevtools } from "@tanstack/react-query-devtools"; // optional

// Global CSS PrimeReact
import "primeicons/primeicons.css";
import "primereact/resources/themes/lara-dark-indigo/theme.css";
import "primeflex/primeflex.css";
import "@/styles/app.css";

// Global shared types
// import {
//   BroadcastTypeEnum,
//   type RecordedInput,
// } from "../../electron/shared/types";

// Services
// import { ElectronApiService } from "@/shared/services/electron-api-service";

import { FormMode } from "@/shared/enums/form-mode-enum";

// Pages
import AppLayout from "@/app-layout";
import HomePage from "@/features/home/HomePage";
import WorkflowPage from "@/features/workflow/WorkflowPage";
import ExecutionPage from "@/features/execution/ExecutionPage";
import ExecutionsPage from "@/features/execution/ExecutionsPage";
import FlowListPage from "@/features/flow/FlowListPage";
import FlowFormPage from "@/features/flow/FlowFormPage";
import SettingsPage from "@/features/settings/SettingsPage";
import RecordingPage from "@/features/recording/RecordingPage";
import ImportFlowPage from "@/features/flow-script/ImportFlowPage";
import UpdateGateComponent from "@/features/auto-updater/components/UpdateGateComponent";
import BackendGateComponent from "@/shared/components/BackendGateComponent";
import DialogRootComponent from "@/shared/components/modal-component/DialogRootComponent";
import OverlayCapturePage from "@/windows/overlay/OverlayCapturePage";
import ImageEditorPage from "@/windows/image-editor/ImageEditorPage";
import RecordingBarPage from "@/windows/recording-bar/RecordingBarPage";
import RecordingGesturePage from "@/windows/recording-gesture/RecordingGesturePage";

const router = createHashRouter([
  {
    element: (
      <UpdateGateComponent>
        <BackendGateComponent>
          <AppLayout />
        </BackendGateComponent>
      </UpdateGateComponent>
    ),
    children: [
      {
        path: "/",
        element: <HomePage />,
      },
      {
        path: "/flows",
        element: <FlowListPage />,
      },
      {
        path: "/sub-flows",
        element: <FlowListPage isSubFlow={true} />,
      },
      {
        path: "/flows/new",
        element: <FlowFormPage formMode={FormMode.ADD} />,
      },
      {
        path: "/flows/:id/view",
        element: <FlowFormPage formMode={FormMode.VIEW} />,
      },
      {
        path: "/flows/:id/edit",
        element: <FlowFormPage formMode={FormMode.EDIT} />,
      },
      {
        path: "/flows/:id/clone",
        element: <FlowFormPage formMode={FormMode.CLONE} />,
      },
      {
        path: "/workflow/:id",
        element: <WorkflowPage />,
      },
      {
        path: "/executions",
        element: <ExecutionsPage />,
      },
      {
        path: "/execution/:id",
        element: <ExecutionPage />,
      },
      {
        path: "/settings/:section?",
        element: <SettingsPage />,
      },
      {
        path: "/record",
        element: <RecordingPage />,
      },
      {
        path: "/import",
        element: <ImportFlowPage />,
      },

      // { path: "app", element: <App /> },
    ],
  },
  {
    path: "/overlay-capture",
    element: <OverlayCapturePage />,
  },
  {
    path: "/overlay-preview",
    element: <OverlayCapturePage />,
  },
  {
    path: "/image-editor",
    element: <ImageEditorPage />,
  },
  {
    path: "/recording-bar",
    element: <RecordingBarPage />,
  },
  {
    path: "/recording-gesture",
    element: <RecordingGesturePage />,
  },
]);

// TanStack Query(formerly React Query)
const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 5 * 60 * 1000, // 5 minutes - data stays fresh
      gcTime: 10 * 60 * 1000, // 10 minutes - how long to keep in memory
      refetchOnWindowFocus: false, // prevents unnecessary refetches
    },
  },
});

// Logs every overlay mouse event, 60 a second during a drag. Uncomment to debug the overlay.
// console.log("============LISTENING BACKEND BROADCASTS: ============");
// ElectronApiService.backendApi.OnBroadcast((msg) => {
//   if (msg.type === BroadcastTypeEnum.OVERLAY_MOUSE_EVENT) {
//     const recordedInput = msg.payload as RecordedInput;
//     switch (recordedInput.type) {
//       case "BUTTON_DOWN":
//       case "BUTTON_UP":
//         console.log(
//           "Received backend broadcast - " +
//             recordedInput.type +
//             ", Button Type: " +
//             recordedInput.cursorButtonType,
//         );
//         break;
//       case "CURSOR_MOVE":
//       case "CURSOR_DRAG":
//         console.log(
//           "Received backend broadcast - " +
//             recordedInput.type +
//             ", Physical Position: " +
//             recordedInput.physicalX +
//             ", " +
//             recordedInput.physicalY,
//         );
//         break;
//       case "KEY_UP":
//       case "KEY_DOWN":
//         console.log(
//           "Received backend broadcast - " +
//             recordedInput.type +
//             ", Key Code: " +
//             recordedInput.keyCode,
//         );
//         break;
//       default:
//         console.log("Received backend broadcast - OTHER_EVENT:", msg);
//     }
//   }
//   // console.log("Received backend broadcast:", msg);
// });

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    {/* <PrimeReactProvider theme={theme}> */}
    {/* <ToastProvider>
        <ThemeProvider> */}
    <QueryClientProvider client={queryClient}>
      <PrimeReactProvider>
        <RouterProvider router={router} />
        <DialogRootComponent />
        {/* <ReactQueryDevtools initialIsOpen={false} /> only shows in dev */}
      </PrimeReactProvider>
    </QueryClientProvider>
    {/* </ThemeProvider>
      </ToastProvider> */}
    {/* </PrimeReactProvider> */}
  </StrictMode>,
);
