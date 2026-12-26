namespace Platform.Linux.RemoteDesktop
{
    /// <summary>
    /// Which Linux desktop this is, from what the session sets at sign-in. 
    /// StepinFlow drives GNOME and KDE on Wayland, which share the screen and take input with the person's permission.
    /// </summary>
    internal static class DesktopEnvironment
    {
        /// <summary>Why this session cannot be driven, in a sentence for the person; empty when it can.</summary>
        public static string UnsupportedReason(string? sessionType, string? currentDesktop)
        {
            string session = sessionType ?? string.Empty;
            List<string> desktops = DesktopsOf(currentDesktop);

            if (!session.Equals("wayland", StringComparison.OrdinalIgnoreCase))
            {
                string named = "not a Wayland one";
                if (session.Length > 0)
                    named = session;

                return "StepinFlow drives GNOME and KDE in a Wayland session, and this session is " + named + ". Choose a Wayland session on the sign-in screen.";
            }

            if (!IsGnome(currentDesktop) && !desktops.Any(x => x.Equals("KDE", StringComparison.OrdinalIgnoreCase)))
            {
                string named = "not named";
                if (desktops.Count > 0)
                    named = string.Join(", ", desktops);

                return "StepinFlow drives GNOME and KDE for now, and this desktop is " + named + ".";
            }

            return string.Empty;
        }

        /// <summary>The same, for the session this process runs in.</summary>
        public static string UnsupportedReason()
        {
            return UnsupportedReason(Environment.GetEnvironmentVariable("XDG_SESSION_TYPE"), Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"));
        }

        /// <summary>GNOME, Ubuntu's included, which names itself ubuntu:GNOME.</summary>
        public static bool IsGnome(string? currentDesktop)
        {
            return DesktopsOf(currentDesktop).Any(x => x.Equals("GNOME", StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsGnome()
        {
            return IsGnome(Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"));
        }

        /// <summary>
        /// Why the desktop's answer to desktop control is not enough, in a sentence for the person:
        /// what it left out and how to allow it. Empty when it gave both the keyboard and the mouse.
        /// </summary>
        public static string MissingInputReason(bool hasKeyboard, bool hasMouse, bool isGnome)
        {
            if (hasKeyboard && hasMouse)
                return string.Empty;

            string missing = "keyboard and mouse";
            if (hasKeyboard)
                missing = "mouse";
            else if (hasMouse)
                missing = "keyboard";

            // GNOME's dialog has one switch for both.
            string how = "allow the " + missing;
            if (isGnome)
                how = "turn on Allow Remote Interaction";

            return "The desktop let StepinFlow see the screen but not use the " + missing + ". Press Request, and " + how + " in the dialog.";
        }


        // ================================================================
        // Private methods
        // ================================================================

        // XDG_CURRENT_DESKTOP lists the desktop's names split by colons, as Ubuntu's ubuntu:GNOME.
        private static List<string> DesktopsOf(string? currentDesktop)
        {
            return (currentDesktop ?? string.Empty)
                .Split(':', StringSplitOptions.RemoveEmptyEntries)
                .ToList();
        }
    }
}
