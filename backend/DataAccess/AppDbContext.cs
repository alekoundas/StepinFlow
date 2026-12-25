using Core.Models.Database;
using DataAccess.Configurations;
using DataAccess.Converters;
using Microsoft.EntityFrameworkCore;

namespace DataAccess
{
    public class AppDbContext : DbContext
    {
        public DbSet<Flow> Flows { get; set; }
        public DbSet<FlowArea> FlowAreas { get; set; }
        public DbSet<FlowPoint> FlowPoints { get; set; }
        public DbSet<FlowInput> FlowInputs { get; set; }
        public DbSet<FlowStep> FlowSteps { get; set; }
        public DbSet<FlowTemplate> FlowTemplates { get; set; }
        public DbSet<FlowStepTemplate> FlowStepTemplates { get; set; }
        public DbSet<Execution> Executions { get; set; }
        public DbSet<ExecutionStep> ExecutionSteps { get; set; }
        public DbSet<AppSetting> AppSettings { get; set; }
        public DbSet<DiscordBot> DiscordBots { get; set; }


        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfiguration(new FlowConfiguration());
            modelBuilder.ApplyConfiguration(new FlowAreaConfiguration());
            modelBuilder.ApplyConfiguration(new FlowPointConfiguration());
            modelBuilder.ApplyConfiguration(new FlowInputConfiguration());
            modelBuilder.ApplyConfiguration(new FlowStepConfiguration());
            modelBuilder.ApplyConfiguration(new FlowTemplateConfiguration());
            modelBuilder.ApplyConfiguration(new FlowStepTemplateConfiguration());
            modelBuilder.ApplyConfiguration(new ExecutionConfiguration());
            modelBuilder.ApplyConfiguration(new ExecutionStepConfiguration());
            modelBuilder.ApplyConfiguration(new AppSettingConfiguration());
        }
    }
}
