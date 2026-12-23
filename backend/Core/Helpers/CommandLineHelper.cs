namespace Core.Helpers
{
    /// <summary>
    /// A command line kept as one string, the way a Launch step stores it: the program first,
    /// quoted when its path has a space, then its arguments.
    /// </summary>
    public static class CommandLineHelper
    {
        /// <summary>The link that starts a Steam game, with the game's id after it.</summary>
        public const string STEAM_GAME_LINK = "steam://rungameid/";

        /// <summary>The program, without its quotes. What follows it comes back as the arguments, trimmed.</summary>
        public static string SplitProgram(string commandLine, out string arguments)
        {
            string text = commandLine.Trim();

            if (text.StartsWith('"'))
            {
                int close = text.IndexOf('"', 1);
                if (close < 0)
                {
                    arguments = string.Empty;
                    return text.Trim('"');
                }

                arguments = text[(close + 1)..].Trim();
                return text[1..close];
            }

            int space = text.IndexOfAny([' ', '\t']);
            if (space < 0)
            {
                arguments = string.Empty;
                return text;
            }

            arguments = text[(space + 1)..].Trim();
            return text[..space];
        }

        /// <summary>
        /// Whether the program is a link, which the desktop opens: steam://rungameid/1013320 or
        /// ms-settings:display. One letter before the colon is a drive.
        /// </summary>
        public static bool IsLink(string program)
        {
            int colon = program.IndexOf(':');
            if (colon < 2 || !char.IsAsciiLetter(program[0]))
                return false;

            return program[..colon].All(x => char.IsAsciiLetterOrDigit(x) || x == '+' || x == '-' || x == '.');
        }
    }
}
