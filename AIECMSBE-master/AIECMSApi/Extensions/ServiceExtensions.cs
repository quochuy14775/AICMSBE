using AIECMSApi.Repositories;
using AIECMSApi.Data;
using AIECMSApi.Services;

namespace AIECMSApi.Extensions
{
    public static class ServiceExtensions
    {
        public static IServiceCollection AddRepository(this IServiceCollection services)
        {
            services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
            services.AddScoped(typeof(IRepositoryWithTypedId<,>), typeof(RepositoryWithTypedId<,>));

            return services;
        }

        public static IServiceCollection AddServices(this IServiceCollection services)
        {
            services.AddScoped<DatabaseSeeder>();
            services.AddScoped<IAttendanceCodeService, AttendanceCodeService>();
            return services;
        }

        public static IServiceCollection AddBackgroundServices(this IServiceCollection services)
        {
            services.AddHostedService<StatusInitializationService>();
            services.AddHostedService<ScheduleStatusUpdateService>();
            services.AddHostedService<CourseStatusUpdateService>();
            services.AddHostedService<PastScheduleStatusUpdateService>();
            
            // Attendance Automation Services
            services.AddHostedService<TeacherAttendanceAutomationService>();
            services.AddHostedService<StudentAttendanceAutomationService>();
            
            return services;
        }
    }
}
