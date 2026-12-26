using Core.Ports;
using Microsoft.Extensions.DependencyInjection;

using Platform.Shared.Git;
using Platform.Shared.Images;
using Platform.Shared.Input;
using Platform.Shared.Ocr;

namespace Platform.Shared
{
    /// <summary>The ports that have one adapter for every system.</summary>
    public static class PlatformSharedRegistration
    {
        public static void Register(IServiceCollection services)
        {
            services.AddSingleton<IGitService, GitService>();
            services.AddSingleton<IOcrService, PaddleOcrService>();
            services.AddSingleton<IImageMatchService, ImageMatchService>();
            services.AddSingleton<IImageCodecService, ImageCodecService>();
            services.AddSingleton<IInputListenerPlatform, InputListenerPlatform>();
        }
    }
}
