using System;
using System.Collections.Generic;

namespace AIECMSApi.DTOs.Requests.Academic
{
    public class SuggestRoomScheduleRequest
    {
        public string Keyword { get; set; }
        public List<ScheduleInformation> Schedules { get; set; }
    }

    public class ScheduleInformation
    {
        public DateTime ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public long? CourseId { get; set; }
    }
}

