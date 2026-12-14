/** What input monitoring is and what it opens up, before the desktop asks for the password. */
export default function InputPermissionExplanationComponent() {
  return (
    <div className="flex flex-column gap-3 line-height-3">
      <span>StepinFlow hears the keyboard and mouse for its hotkeys, for picking a point or an area on the screen, and for recording.</span>
      <span>
        Linux lets a program hear them only once an administrator allows it. StepinFlow adds a rule that opens the keyboard and mouse to whoever is
        signed in at this screen, so your desktop asks for your password next. It asks once: the rule stays after a restart.
      </span>
      <span style={{ color: "var(--text-color-secondary)" }}>
        The rule opens them to every program you run, not only to StepinFlow. Stop, on Home, removes it.
      </span>
    </div>
  );
}
