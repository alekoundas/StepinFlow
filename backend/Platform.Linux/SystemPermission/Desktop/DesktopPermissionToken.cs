using Core.Helpers;

namespace Platform.Linux.SystemPermission.Desktop
{
    /// <summary>
    /// The restore token the desktop handed back the last time it granted desktop control, in the app
    /// data folder. With it the desktop grants it again without its dialog; each works once, so the
    /// newest is the one to keep.
    /// </summary>
    public static class DesktopPermissionToken
    {
        private const string FILE_NAME = "remote-desktop-token";

        /// <summary>Empty when none is saved or it cannot be read.</summary>
        public static string Read()
        {
            try
            {
                string path = PathOf();
                if (File.Exists(path))
                    return File.ReadAllText(path).Trim();
            }
            catch (IOException ex)
            {
                Console.Error.WriteLine("[DesktopPermission] The restore token could not be read: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                Console.Error.WriteLine("[DesktopPermission] The restore token could not be read: " + ex.Message);
            }

            return string.Empty;
        }

        /// <summary>An empty token deletes the saved one.</summary>
        public static void Save(string token)
        {
            try
            {
                string path = PathOf();
                if (token.Length == 0)
                    File.Delete(path);
                else
                    File.WriteAllText(path, token);
            }
            catch (IOException ex)
            {
                Console.Error.WriteLine("[DesktopPermission] The restore token could not be saved: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                Console.Error.WriteLine("[DesktopPermission] The restore token could not be saved: " + ex.Message);
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static string PathOf()
        {
            return Path.Combine(PathHelper.GetAppDataPath(), FILE_NAME);
        }
    }
}
