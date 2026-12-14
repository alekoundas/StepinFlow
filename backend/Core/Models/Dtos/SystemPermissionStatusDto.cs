namespace Core.Models.Dtos
{
    public class SystemPermissionStatusDto
    {
        /// <summary>Whether this system asks the person for them. Windows never does, so Home's card and the banner never show there.</summary>
        public bool IsAsked { get; set; }

        /// <summary>Desktop control: seeing the screen and pressing keys and buttons.</summary>
        public PermissionStatusDto Desktop { get; set; } = new PermissionStatusDto();

        /// <summary>Input monitoring: hearing the keyboard and mouse.</summary>
        public PermissionStatusDto Input { get; set; } = new PermissionStatusDto();
    }
}
