using Core.Enums;

namespace Core.Models.Dtos
{
    /// <summary>
    /// One entry of the mode catalog, sent to the form so it can render the picker and say what a
    /// step does from the same definition the executor uses.
    /// </summary>
    public class ShellCommandModeDto
    {
        public ShellCommandModeEnum Mode { get; set; }
        public string Label { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        /// <summary>What a step of this mode does, {0} its parameter. Custom's is its command.</summary>
        public string SummaryTemplate { get; set; } = string.Empty;

        public bool HasParameter { get; set; }
        public string ParameterLabel { get; set; } = string.Empty;
        public string ParameterPlaceholder { get; set; } = string.Empty;
        public string ParameterDefault { get; set; } = string.Empty;

        /// <summary>CUSTOM only. Everything else is edited through its parameter.</summary>
        public bool IsEditable { get; set; }

        /// <summary>Testing this for real does something the user may not want. Ask first.</summary>
        public bool IsConfirmationRequired { get; set; }
    }
}
