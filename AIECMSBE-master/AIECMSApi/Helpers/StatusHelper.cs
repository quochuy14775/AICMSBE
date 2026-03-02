using AIECMSApi.Models;
using AIECMSApi.Models.Enums;

namespace AIECMSApi.Helpers
{
    public static class StatusHelper
    {
        /// <summary>
        /// Calculate real-time status for a schedule (used for business rule validation)
        /// </summary>
        public static ScheduleStatus CalculateScheduleStatus(Schedule schedule)
        {
            return CalculateScheduleStatus(schedule.ClassDate, schedule.StartTime, schedule.EndTime);
        }

        /// <summary>
        /// Calculate real-time status for a course (used for business rule validation)
        /// </summary>
        public static CourseStatus CalculateCourseStatus(Course course)
        {
            return CalculateCourseStatus(course.StartDate, course.EndDate);
        }

        /// <summary>
        /// Calculate real-time status for a schedule using date/time values
        /// </summary>
        public static ScheduleStatus CalculateScheduleStatus(DateTime classDate, TimeSpan startTime, TimeSpan endTime)
        {
            var now = DateTime.UtcNow.AddHours(7); // UTC+7 for local timezone
            var scheduleDateTime = classDate.Date + startTime;
            var scheduleEndDateTime = classDate.Date + endTime;
            
            if (now < scheduleDateTime)
                return ScheduleStatus.NotYet;
            else if (now >= scheduleDateTime && now < scheduleEndDateTime)
                return ScheduleStatus.Started;
            else
                return ScheduleStatus.Ended;
        }

        /// <summary>
        /// Calculate real-time status for a course using date values
        /// </summary>
        public static CourseStatus CalculateCourseStatus(DateTime startDate, DateTime endDate)
        {
            var now = DateTime.UtcNow.AddHours(7); // UTC+7 for local timezone
            if (now < startDate)
                return CourseStatus.NotYet;
            else if (now >= startDate && now < endDate)
                return CourseStatus.Started;
            else
                return CourseStatus.Ended;
        }

        /// <summary>
        /// Set initial status for a new schedule based on its timing
        /// </summary>
        public static ScheduleStatus GetInitialScheduleStatus(DateTime classDate, TimeSpan startTime, TimeSpan endTime)
        {
            return CalculateScheduleStatus(classDate, startTime, endTime);
        }

        /// <summary>
        /// Set initial status for a new schedule using Schedule object
        /// </summary>
        public static ScheduleStatus GetInitialScheduleStatus(Schedule schedule)
        {
            return CalculateScheduleStatus(schedule);
        }

        /// <summary>
        /// Set initial status for a new course based on its dates
        /// </summary>
        public static CourseStatus GetInitialCourseStatus(DateTime startDate, DateTime endDate)
        {
            return CalculateCourseStatus(startDate, endDate);
        }

        /// <summary>
        /// Set initial status for a new course using Course object
        /// </summary>
        public static CourseStatus GetInitialCourseStatus(Course course)
        {
            return CalculateCourseStatus(course);
        }
    }
}
