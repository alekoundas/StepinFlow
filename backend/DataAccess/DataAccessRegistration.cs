using DataAccess.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DataAccess
{
    public static class DataAccessRegistration
    {
        /// <summary> Create the Database file on the disk if needed and set DbContextFactory along with the interceptors. </summary>
        public static void Register(IServiceCollection services, string databaseFile)
        {
            // Create the database file if it doesn’t exist.
            if (!File.Exists(databaseFile))
                File.Create(databaseFile).Close();

            services.AddSingleton<TimestampInterceptor>();
            services.AddSingleton<TemplateThumbnailInterceptor>();

            // DB context factory.
            services.AddPooledDbContextFactory<AppDbContext>((serviceProvider, options) =>
            {
                options.UseSqlite($"Data Source={databaseFile};");

                // Intercept INSERT/UPDATE commands and fill the CreatedOn/UpdatedOn of the BaseDbModel.
                options.AddInterceptors(serviceProvider.GetRequiredService<TimestampInterceptor>());

                // A template thumbnail is made whenever its picture is saved.
                options.AddInterceptors(serviceProvider.GetRequiredService<TemplateThumbnailInterceptor>());
            });
        }
    }
}
