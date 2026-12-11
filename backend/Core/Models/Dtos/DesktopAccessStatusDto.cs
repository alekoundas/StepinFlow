using Core.Enums;

namespace Core.Models.Dtos
{
    public class DesktopAccessStatusDto
    {
        public DesktopAccessStateEnum State { get; set; }

        /// <summary>Why access is not granted, in a sentence for the person; empty when there is nothing to say.</summary>
        public string Message { get; set; } = string.Empty;
    }
}
