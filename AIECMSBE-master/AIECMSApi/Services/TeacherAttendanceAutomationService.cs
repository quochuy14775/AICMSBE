using AIECMSApi.Data;
using AIECMSApi.Models;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AIECMSApi.Services
{
    public class TeacherAttendanceAutomationService : BackgroundService
    {
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly ILogger<TeacherAttendanceAutomationService> _logger;
        private readonly TimeSpan _currentDayUpdateInterval = TimeSpan.FromMinutes(1); // Update every 1 minute for current day
        private readonly TimeSpan _historicalUpdateInterval = TimeSpan.FromDays(1); // Update every 1 day for historical data
        private DateTime _lastHistoricalUpdate = DateTime.MinValue;

        public TeacherAttendanceAutomationService(
            IServiceScopeFactory serviceScopeFactory,
            ILogger<TeacherAttendanceAutomationService> logger)
        {
            _serviceScopeFactory = serviceScopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Initial delay to avoid startup conflicts
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var currentDateTime = DateTime.UtcNow.AddHours(7);
                    
                    // Always check current day schedules (every 1 minute)
                    await ProcessCurrentDayAbsentTeachers(currentDateTime);

                    // Check if we need to process historical data (every 24 hours)
                    if (currentDateTime.Date > _lastHistoricalUpdate.Date)
                    {
                        await ProcessHistoricalAbsentTeachers(currentDateTime);
                        _lastHistoricalUpdate = currentDateTime;
                    }

                    await Task.Delay(_currentDayUpdateInterval, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while processing teacher attendance automation");
                    // Wait longer if there's an error to prevent rapid retries
                    await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
                }
            }
        }

        private async Task ProcessCurrentDayAbsentTeachers(DateTime currentDateTime)
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            try
            {
                var currentDate = currentDateTime.Date;

                // Use optimized raw SQL with proper isolation level for maximum performance and safety
                using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

                try
                {
                    // Find schedules for current day that have ended but don't have teacher attendance records
                    var absentTeachersCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        INSERT INTO TeacherAttendances (TeacherId, ScheduleId, CheckInTime, IsPresent, Status, CreatedAt, UpdatedAt)
                        SELECT 
                            s.TeacherId,
                            s.Id,
                            NULL,
                            0,
                            'Absent',
                            {0},
                            {0}
                        FROM Schedules s WITH (READPAST)
                        WHERE s.ClassDate = {1}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) < {0}
                        AND s.IsDeleted = 0
                        AND s.IsActive = 1
                        AND NOT EXISTS (
                            SELECT 1 
                            FROM TeacherAttendances ta 
                            WHERE ta.ScheduleId = s.Id AND ta.TeacherId = s.TeacherId
                        )",
                        currentDateTime,
                        currentDate);

                    // Also handle SubTeacher if exists
                    var absentSubTeachersCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        INSERT INTO TeacherAttendances (TeacherId, ScheduleId, CheckInTime, IsPresent, Status, CreatedAt, UpdatedAt)
                        SELECT 
                            s.SubTeacherId,
                            s.Id,
                            NULL,
                            0,
                            'Absent',
                            {0},
                            {0}
                        FROM Schedules s WITH (READPAST)
                        WHERE s.ClassDate = {1}
                        AND s.SubTeacherId IS NOT NULL
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) < {0}
                        AND s.IsDeleted = 0
                        AND s.IsActive = 1
                        AND NOT EXISTS (
                            SELECT 1 
                            FROM TeacherAttendances ta 
                            WHERE ta.ScheduleId = s.Id AND ta.TeacherId = s.SubTeacherId
                        )",
                        currentDateTime,
                        currentDate);

                    await transaction.CommitAsync();

                    if (absentTeachersCount > 0 || absentSubTeachersCount > 0)
                    {
                        _logger.LogInformation("Created absent teacher attendance records for current day at {DateTime}. Main Teachers: {MainTeachers}, Sub Teachers: {SubTeachers}", 
                            currentDateTime, absentTeachersCount, absentSubTeachersCount);
                    }
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process current day absent teachers");
                throw;
            }
        }

        private async Task ProcessHistoricalAbsentTeachers(DateTime currentDateTime)
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            try
            {
                var yesterdayDate = currentDateTime.Date.AddDays(-1);
                var startDate = yesterdayDate.AddDays(-30); // Process last 30 days to catch any missed records

                // Use optimized raw SQL with proper isolation level for maximum performance and safety
                using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

                try
                {
                    // Find historical schedules that have ended but don't have teacher attendance records
                    var historicalAbsentTeachersCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        INSERT INTO TeacherAttendances (TeacherId, ScheduleId, CheckInTime, IsPresent, Status, CreatedAt, UpdatedAt)
                        SELECT 
                            s.TeacherId,
                            s.Id,
                            NULL,
                            0,
                            'Absent',
                            {0},
                            {0}
                        FROM Schedules s WITH (READPAST)
                        WHERE s.ClassDate >= {1}
                        AND s.ClassDate <= {2}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) < {0}
                        AND s.IsDeleted = 0
                        AND s.IsActive = 1
                        AND NOT EXISTS (
                            SELECT 1 
                            FROM TeacherAttendances ta 
                            WHERE ta.ScheduleId = s.Id AND ta.TeacherId = s.TeacherId
                        )",
                        currentDateTime,
                        startDate,
                        yesterdayDate);

                    // Also handle SubTeacher if exists for historical data
                    var historicalAbsentSubTeachersCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        INSERT INTO TeacherAttendances (TeacherId, ScheduleId, CheckInTime, IsPresent, Status, CreatedAt, UpdatedAt)
                        SELECT 
                            s.SubTeacherId,
                            s.Id,
                            NULL,
                            0,
                            'Absent',
                            {0},
                            {0}
                        FROM Schedules s WITH (READPAST)
                        WHERE s.ClassDate >= {1}
                        AND s.ClassDate <= {2}
                        AND s.SubTeacherId IS NOT NULL
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) < {0}
                        AND s.IsDeleted = 0
                        AND s.IsActive = 1
                        AND NOT EXISTS (
                            SELECT 1 
                            FROM TeacherAttendances ta 
                            WHERE ta.ScheduleId = s.Id AND ta.TeacherId = s.SubTeacherId
                        )",
                        currentDateTime,
                        startDate,
                        yesterdayDate);

                    await transaction.CommitAsync();

                    if (historicalAbsentTeachersCount > 0 || historicalAbsentSubTeachersCount > 0)
                    {
                        _logger.LogInformation("Created absent teacher attendance records for historical data at {DateTime}. Main Teachers: {MainTeachers}, Sub Teachers: {SubTeachers}", 
                            currentDateTime, historicalAbsentTeachersCount, historicalAbsentSubTeachersCount);
                    }
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process historical absent teachers");
                throw;
            }
        }
    }
}
