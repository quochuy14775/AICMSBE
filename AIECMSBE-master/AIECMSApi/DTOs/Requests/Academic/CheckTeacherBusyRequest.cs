using System;
using System.Collections.Generic;

namespace AIECMSApi.DTOs.Requests.Academic
{
    public class CheckTeacherBusyRequest
    {
        public List<CheckTeacherBusyItem> Items { get; set; }
    }

    public class CheckTeacherBusyItem
    {
        public DateTime ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public long TeacherId { get; set; }
    }
}

