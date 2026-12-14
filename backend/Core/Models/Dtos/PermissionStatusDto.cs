using Core.Enums;

namespace Core.Models.Dtos
{
    public class PermissionStatusDto
    {
        public PermissionStateEnum State { get; set; }

        /// <summary>Why it is not granted, or how the last request or stop went, in a sentence for the person; empty when there is nothing to say.</summary>
        public string Message { get; set; } = string.Empty;
    }
}
