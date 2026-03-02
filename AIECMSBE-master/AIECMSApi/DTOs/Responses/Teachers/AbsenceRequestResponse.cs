using AIECMSApi.Models;

namespace AIECMSApi.DTOs.Responses.Teachers
{
    public class AbsenceRequestResponse
    {
        public long Id { get; set; }
        public long TeacherId { get; set; }
        public string? TeacherName { get; set; }
        public DateTime RequestDate { get; set; }
        public long ScheduleId { get; set; }
        public string? Status { get; set; }
        public string? ReviewedByAcademicManagerName { get; set; }
        public string? CourseName { get; set; }


        public AbsenceRequestResponse(TeacherAbsenceRequest request)
        {
            Id = request.Id;
            TeacherId = request.TeacherId;
            TeacherName = request.Teacher?.FullName;
            RequestDate = request.RequestDate;
            ScheduleId = request.ScheduleId;
            Status = request.Status;
            ReviewedByAcademicManagerName = request.ReviewedByAcademicManager?.FullName;
            CourseName = request.Schedule?.Course?.Name;
        }
    }

    public class AbsenceRequestDetailResponse
    {
        public long Id { get; set; }
        public long TeacherId { get; set; }
        public string? TeacherName { get; set; }
        public DateTime RequestDate { get; set; }
        public long ScheduleId { get; set; }
        public string? Reason { get; set; }
        public string? Status { get; set; }
        public long ReviewedByAcademicManagerId { get; set; }
        public string? ReviewedByAcademicManagerName { get; set; }
        public string? Comment { get; set; }



        public AbsenceRequestDetailResponse(TeacherAbsenceRequest request)
        {
            Id = request.Id;
            TeacherId = request.TeacherId;
            TeacherName = request.Teacher?.FullName;
            RequestDate = request.RequestDate;
            ScheduleId = request.ScheduleId;
            Reason = request.Reason;
            Status = request.Status;
            ReviewedByAcademicManagerId = request.ReviewedByAcademicManagerId;
            ReviewedByAcademicManagerName = request.ReviewedByAcademicManager?.FullName;
            Comment = request.Comment;
        }
    }
}
