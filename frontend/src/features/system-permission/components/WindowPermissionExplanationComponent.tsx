/** What window control is and what it opens up, before StepinFlow puts its extension in GNOME. */
export default function WindowPermissionExplanationComponent() {
  return (
    <div className="flex flex-column gap-3 line-height-3">
      <span>
        Flows use it to find the windows of other programs, bring them to the front, and move, resize and close them. Where you have more
        than one keyboard layout, typing uses it to switch to the one that has the text, and back.
      </span>
      <span>
        GNOME lets no program do that from outside, so StepinFlow adds a small extension to GNOME. It goes into your own account, which takes no
        password. GNOME loads a new extension only as you sign in: sign out and in again once, then start StepinFlow.
      </span>
      <span style={{ color: "var(--text-color-secondary)" }}>
        Every program you run can use the extension, not only StepinFlow. Stop, on Home, removes it.
      </span>
    </div>
  );
}
