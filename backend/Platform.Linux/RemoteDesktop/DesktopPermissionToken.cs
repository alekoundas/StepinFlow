using Core.Paths;

namespace Platform.Linux.RemoteDesktop
{
    /// <summary>
    /// The restore token the desktop handed back the last time it granted desktop control, in the app
    /// data folder. With it the desktop grants it again without its dialog; each works once, so the
    /// newest is the one to keep.
    /// </summary>
    internal sealed class DesktopPermissionToken
    {
        private readonly string _path;

        public DesktopPermissionToken(IPathService pathService)
        {
            _path = Path.Combine(pathService.GetAppDataPath(), "remote-desktop-token");
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Empty when none is saved or it cannot be read.</summary>
        public string Read()
        {
            try
            {
                if (File.Exists(_path))
                    return File.ReadAllText(_path).Trim();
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
        public void Save(string token)
        {
            try
            {
                if (token.Length == 0)
                    File.Delete(_path);
                else
                    File.WriteAllText(_path, token);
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
    }
}
