import type { CSSProperties, ReactNode } from "react";
import { Dialog } from "primereact/dialog";
import { Message } from "primereact/message";
import { Skeleton } from "primereact/skeleton";
import Markdown from "react-markdown";
import type { Components } from "react-markdown";

import { DayAndTime } from "@/shared/utils/day-and-time";
import type { ReleaseNotes } from "../../../../../electron/shared/types";

const MUTED: CSSProperties = { color: "var(--text-color-secondary)" };

const NO_NOTES = "No notes were written for this version.";

// react-markdown leaves raw HTML out. A link would take the app's own window to its page, so it
// shows as its words.
const COMPONENTS: Components = {
  a: ({ children }) => <span className="font-semibold">{children}</span>,
  p: ({ children }) => <p style={{ margin: "0 0 0.6rem", lineHeight: 1.6 }}>{children}</p>,
  ul: ({ children }) => <ul style={{ margin: "0 0 0.6rem", paddingLeft: "1.2rem" }}>{children}</ul>,
  ol: ({ children }) => <ol style={{ margin: "0 0 0.6rem", paddingLeft: "1.4rem" }}>{children}</ol>,
  li: ({ children }) => <li style={{ marginBottom: "0.25rem", lineHeight: 1.55 }}>{children}</li>,
  h1: HeadingComponent,
  h2: HeadingComponent,
  h3: HeadingComponent,
  h4: HeadingComponent,
};

interface Props {
  visible: boolean;

  /** Newest first. Null when they could not be read. */
  releases: ReleaseNotes[] | null | undefined;
  isLoading: boolean;
  onHide: () => void;
}

/** The notes of one release, or of every one since they were last shown, as GitHub has them. */
export default function WhatsNewDialogComponent({ visible, releases, isLoading, onHide }: Props) {
  let header = "What's new";
  if (releases && releases.length > 0) header = `What's new in ${releases[0].version}`;

  let content: ReactNode = (
    <Message
      severity="warn"
      text="The notes could not be read: GitHub did not answer, and none were kept from before."
      className="w-full justify-content-start"
    />
  );
  if (isLoading)
    content = (
      <div className="flex flex-column gap-2">
        <Skeleton width="40%" />
        <Skeleton />
        <Skeleton />
        <Skeleton width="70%" />
      </div>
    );
  else if (releases && releases.length === 0) content = <span style={MUTED}>{NO_NOTES}</span>;
  else if (releases)
    content = (
      <div className="flex flex-column gap-4">
        {releases.map((release) => (
          <ReleaseComponent
            key={release.version}
            release={release}
            isNamed={releases.length > 1}
          />
        ))}
      </div>
    );

  return (
    <Dialog
      header={header}
      visible={visible}
      onHide={onHide}
      style={{ width: "min(640px, 94vw)" }}
      modal
      dismissableMask
    >
      {content}
    </Dialog>
  );
}

// Named when there are several; one alone has its version in the header.
function ReleaseComponent({ release, isNamed }: { release: ReleaseNotes; isNamed: boolean }) {
  return (
    <section
      aria-label={`Version ${release.version}`}
      className="flex flex-column"
    >
      {isNamed && <h2 className="m-0 text-lg font-semibold">{release.version}</h2>}
      {release.publishedAt && (
        <span
          className="text-xs mb-2"
          style={MUTED}
        >
          Published {DayAndTime.shortDate(new Date(release.publishedAt))}
        </span>
      )}

      {release.body.trim() ? (
        <Markdown components={COMPONENTS}>{release.body}</Markdown>
      ) : (
        <span style={MUTED}>{NO_NOTES}</span>
      )}
    </section>
  );
}

function HeadingComponent({ children }: { children?: ReactNode }) {
  return (
    <h3
      className="text-base font-semibold"
      style={{ margin: "0.9rem 0 0.4rem" }}
    >
      {children}
    </h3>
  );
}
