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

        /// <summary>Window control: finding and changing other programs' windows. Null where it takes no permission, which is everywhere but on GNOME.</summary>
        public PermissionStatusDto? Window { get; set; }

        /// <summary>Browser tabs: the desktop's switch for accessibility, which a browser's tabs and what was clicked are read through. Null where there is none, which is Windows.</summary>
        public PermissionStatusDto? BrowserTabs { get; set; }
    }
}
