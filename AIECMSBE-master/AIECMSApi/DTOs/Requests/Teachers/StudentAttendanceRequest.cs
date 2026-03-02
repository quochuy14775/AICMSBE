using System.Collections.Generic;

namespace AIECMSApi.DTOs.Requests.Teachers
{
    public class StudentAttendanceRequest
    {
        public long ScheduleId { get; set; }
        public List<string> Images { get; set; } = new List<string>();
    }
} 