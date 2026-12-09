import type { ShellCommandModeEnum } from "@/shared/enums/backend/shell/shell-command-mode-enum";

// Sent by the backend, so the form says what a mode does in the words the executor reports.
export interface ShellCommandModeDto {
  mode: ShellCommandModeEnum;
  label: string;
  description: string;

  // What a step of this mode does, {0} its parameter. Custom's is its command.
  summaryTemplate: string;

  hasParameter: boolean;
  parameterLabel: string;
  parameterPlaceholder: string;
  parameterDefault: string;

  isEditable: boolean;
  isConfirmationRequired: boolean;
}
