using AIECMSApi.Models;

namespace AIECMSApi.DTOs.Responses.Academic
{
    public class MarkResponse
    {
        public long Id { get; set; }
        public double? Score { get; set; }
        public long StudentId { get; set; }
        public string StudentName { get; set; } = "";
        public string StudentCode { get; set; } = "";
        public long CourseId { get; set; }
        public string CourseName { get; set; } = "";
        public long MarkColumnId { get; set; }
        public string MarkColumnName { get; set; } = "";
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public MarkResponse(Mark mark)
        {
            Id = mark.Id;
            Score = mark.Score;
            StudentId = mark.StudentId;
            StudentName = mark.Student?.FullName ?? "";
            StudentCode = mark.Student?.UserName ?? "";
            CourseId = mark.CourseId;
            CourseName = mark.Course?.Name ?? "";
            MarkColumnId = mark.MarkColumnId;
            MarkColumnName = mark.MarkColumn?.Name ?? "";
            IsActive = mark.IsActive;
            CreatedAt = mark.CreatedAt;
            UpdatedAt = mark.UpdatedAt;
        }
    }

    public class StudentMarkDetailResponse
    {
        public long StudentId { get; set; }
        public string StudentName { get; set; } = "";
        public string StudentCode { get; set; } = "";
        public string Email { get; set; } = "";
        public List<MarkColumnScoreResponse> MarkScores { get; set; } = new();
        public double? Average { get; set; }
        public string Status { get; set; } = "";

        public StudentMarkDetailResponse(Student student, List<Mark> marks, List<SubjectMarkColumnResponse> markColumns)
        {
            StudentId = student.Id;
            StudentName = student.FullName ?? "";
            StudentCode = student.UserName ?? "";
            Email = student.Email ?? "";

            foreach (var column in markColumns)
            {
                var mark = marks.FirstOrDefault(m => m.MarkColumnId == column.Id);
                MarkScores.Add(new MarkColumnScoreResponse
                {
                    MarkColumnId = column.Id,
                    MarkColumnName = column.Name,
                    Weight = column.Weight,
                    Score = mark?.Score,
                    IsActive = mark?.IsActive ?? false
                });
            }

            // Calculate weighted average
            CalculateAverage();
        }

        public StudentMarkDetailResponse(Student student, List<Mark> marks, List<SubjectMarkColumnResponse> markColumns,
            double? passPercentage, double? attendancePercentage) : this(student, marks, markColumns)
        {
            // Calculate status based on average and attendance
            CalculateStatus(passPercentage, attendancePercentage);
        }

        private void CalculateAverage()
        {
            // Consider all mark scores, not just active ones
            var allMarkScores = MarkScores.ToList();

            // Only calculate average if ALL mark columns have scores
            if (!allMarkScores.Any() || allMarkScores.Any(ms => !ms.Score.HasValue))
            {
                Average = null;
                return;
            }

            var totalWeight = allMarkScores.Sum(ms => ms.Weight);
            if (totalWeight == 0)
            {
                Average = null;
                return;
            }

            var weightedSum = allMarkScores.Sum(ms => ms.Score!.Value * ms.Weight);
            Average = Math.Round(weightedSum / totalWeight, 2);
        }

        private void CalculateStatus(double? passPercentage, double? attendancePercentage)
        {
            // If average is not calculated (not all mark columns filled), show N/A
            if (!Average.HasValue)
            {
                Status = "N/A";
                return;
            }

            // Default to NOT PASSED if no pass percentage criteria provided
            if (!passPercentage.HasValue)
            {
                Status = "NOT PASSED";
                return;
            }

            // Check average requirement
            var averagePassed = Average.Value >= passPercentage.Value / 100;

            // Check attendance requirement (80% minimum, default to absent if no data)
            var attendancePassed = attendancePercentage.HasValue && attendancePercentage.Value >= 80.0;

            Status = (averagePassed && attendancePassed) ? "PASSED" : "NOT PASSED";
        }
    }

    public class MarkColumnScoreResponse
    {
        public long MarkColumnId { get; set; }
        public string MarkColumnName { get; set; } = "";
        public double Weight { get; set; }
        public double? Score { get; set; }
        public bool IsActive { get; set; }
    }

    public class CourseMarkSummaryResponse
    {
        public long CourseId { get; set; }
        public string CourseName { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public int CourseStatus { get; set; }
        public string CourseStatusName { get; set; } = "";
        public long MarkTypeId { get; set; }
        public string MarkTypeName { get; set; } = "";
        public List<SubjectMarkColumnResponse> MarkColumns { get; set; } = new();
        public List<StudentMarkDetailResponse> Students { get; set; } = new();
        public bool CanToggleActive { get; set; }
        public bool IsActive { get; set; }

        public CourseMarkSummaryResponse(Course course, List<Student> students, List<Mark> marks, List<MarkColumn> markColumns, MarkType? markType = null)
        {
            CourseId = course.Id;
            CourseName = course.Name;
            SubjectName = course.Subject?.Name ?? "";
            CourseStatus = (int)course.Status;
            CourseStatusName = GetStatusName((int)course.Status);
            MarkTypeId = markType?.Id ?? 0;
            MarkTypeName = markType?.Name ?? "";
            MarkColumns = markColumns.OrderBy(mc => mc.DisplayOrder).Select(mc => new SubjectMarkColumnResponse(mc)).ToList();

            Students = students.Select(s => new StudentMarkDetailResponse(s,
                marks.Where(m => m.StudentId == s.Id).ToList(),
                MarkColumns)).ToList();

            // Check if can toggle active - all students must have at least one score
            CanToggleActive = Students.Count > 0 && Students.All(s => s.MarkScores.Any(ms => ms.Score.HasValue));
            IsActive = marks.Any() && marks.All(m => m.IsActive);
        }

        public CourseMarkSummaryResponse(Course course, List<StudentMarkDetailResponse> studentResponses, List<MarkColumn> markColumns, MarkType? markType = null)
        {
            CourseId = course.Id;
            CourseName = course.Name;
            SubjectName = course.Subject?.Name ?? "";
            CourseStatus = (int)course.Status;
            CourseStatusName = GetStatusName((int)course.Status);
            MarkTypeId = markType?.Id ?? 0;
            MarkTypeName = markType?.Name ?? "";
            MarkColumns = markColumns.OrderBy(mc => mc.DisplayOrder).Select(mc => new SubjectMarkColumnResponse(mc)).ToList();
            Students = studentResponses;

            // Check if can toggle active - all students must have at least one score
            CanToggleActive = Students.Count > 0 && Students.All(s => s.MarkScores.Any(ms => ms.Score.HasValue));
            IsActive = Students.Any() && Students.All(s => s.MarkScores.All(ms => ms.IsActive));
        }

        private string GetStatusName(int status)
        {
            return status switch
            {
                0 => "Not Started",
                1 => "In Progress", 
                2 => "Completed",
                _ => "Unknown"
            };
        }
    }

    public class ParentStudentCourseResponse
    {
        public long StudentId { get; set; }
        public string StudentName { get; set; } = "";
        public string StudentCode { get; set; } = "";
        public long CourseId { get; set; }
        public string CourseName { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public string SubjectCode { get; set; } = "";
        public string TeacherName { get; set; } = "";

        public ParentStudentCourseResponse(Student student, Course course)
        {
            StudentId = student.Id;
            StudentName = student.FullName ?? "";
            StudentCode = student.UserName ?? "";
            CourseId = course.Id;
            CourseName = course.Name;
            SubjectName = course.Subject?.Name ?? "";
            SubjectCode = course.Subject?.Code ?? "";
            TeacherName = course.MainTeacher?.FullName ?? "";
        }
    }

    // Student Marks Report DTOs - Following AcademicScheduleAttendancePage Pattern
    public class StudentMarkReportResponse
    {
        public long StudentId { get; set; }
        public string StudentName { get; set; } = "";
        public string StudentCode { get; set; } = "";
        public string Email { get; set; } = "";
        public List<CourseMarkDetail> CourseMarks { get; set; } = new();
        public StudentMarkStatistics MarkStatistics { get; set; } = new StudentMarkStatistics(new List<CourseMarkDetail>());

        public StudentMarkReportResponse(Student student, List<CourseMarkDetail> courseMarks)
        {
            StudentId = student.Id;
            StudentName = student.FullName ?? "";
            StudentCode = student.UserName ?? "";
            Email = student.Email ?? "";
            CourseMarks = courseMarks;
            MarkStatistics = new StudentMarkStatistics(courseMarks);
        }
    }

    public class CourseMarkDetail
    {
        public long CourseId { get; set; }
        public string CourseName { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public string TeacherName { get; set; } = "";
        public int CourseStatus { get; set; }
        public string CourseStatusName { get; set; } = "";
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public List<MarkColumnScoreResponse> MarkScores { get; set; } = new();
        public double? Average { get; set; }
        public string Status { get; set; } = "";
        public double? AttendancePercentage { get; set; }
        public bool HasActiveMarks { get; set; }

        public CourseMarkDetail(Course course, List<Mark> marks, List<SubjectMarkColumnResponse> markColumns, 
            double? passPercentage, double? attendancePercentage)
        {
            CourseId = course.Id;
            CourseName = course.Name;
            SubjectName = course.Subject?.Name ?? "";
            TeacherName = course.MainTeacher?.FullName ?? "";
            CourseStatus = (int)course.Status;
            CourseStatusName = GetStatusName((int)course.Status);
            StartDate = course.StartDate;
            EndDate = course.EndDate;
            AttendancePercentage = attendancePercentage;
            
            // Build mark scores
            foreach (var column in markColumns)
            {
                var mark = marks.FirstOrDefault(m => m.MarkColumnId == column.Id);
                MarkScores.Add(new MarkColumnScoreResponse
                {
                    MarkColumnId = column.Id,
                    MarkColumnName = column.Name,
                    Weight = column.Weight,
                    Score = mark?.Score,
                    IsActive = mark?.IsActive ?? false
                });
            }

            HasActiveMarks = MarkScores.Any(ms => ms.IsActive && ms.Score.HasValue);
            CalculateAverage();
            CalculateStatus(passPercentage, attendancePercentage);
        }

        private void CalculateAverage()
        {
            var activeScores = MarkScores.Where(ms => ms.IsActive && ms.Score.HasValue).ToList();
            
            if (!activeScores.Any())
            {
                Average = null;
                return;
            }

            // Only calculate average if ALL active mark columns have scores
            var totalActiveColumns = MarkScores.Count(ms => ms.IsActive);
            if (totalActiveColumns > 0 && activeScores.Count != totalActiveColumns)
            {
                Average = null;
                return;
            }

            var totalWeight = activeScores.Sum(ms => ms.Weight);
            if (totalWeight == 0)
            {
                Average = null;
                return;
            }

            var weightedSum = activeScores.Sum(ms => ms.Score!.Value * ms.Weight);
            Average = Math.Round(weightedSum / totalWeight, 2);
        }

        private void CalculateStatus(double? passPercentage, double? attendancePercentage)
        {
            if (!Average.HasValue)
            {
                Status = "N/A";
                return;
            }

            if (!passPercentage.HasValue)
            {
                Status = "NOT PASSED";
                return;
            }

            var averagePassed = Average.Value >= passPercentage.Value / 100;
            var attendancePassed = attendancePercentage.HasValue && attendancePercentage.Value >= 80.0;

            Status = (averagePassed && attendancePassed) ? "PASSED" : "NOT PASSED";
        }

        private string GetStatusName(int status)
        {
            return status switch
            {
                0 => "Not Started",
                1 => "In Progress", 
                2 => "Completed",
                _ => "Unknown"
            };
        }
    }

    public class StudentMarkStatistics
    {
        public int TotalCourses { get; set; }
        public int NotStartedCourses { get; set; }
        public int InProgressCourses { get; set; }
        public int CompletedCourses { get; set; }
        public int PassedCourses { get; set; }
        public int NotPassedCourses { get; set; }
        public int PendingCourses { get; set; }
        public double PassRate { get; set; }
        public double? OverallAverage { get; set; }
        public int CoursesWithActiveMarks { get; set; }

        public StudentMarkStatistics(List<CourseMarkDetail> courseMarks)
        {
            TotalCourses = courseMarks.Count;
            NotStartedCourses = courseMarks.Count(c => c.CourseStatus == 0);
            InProgressCourses = courseMarks.Count(c => c.CourseStatus == 1);
            CompletedCourses = courseMarks.Count(c => c.CourseStatus == 2);
            CoursesWithActiveMarks = courseMarks.Count(c => c.HasActiveMarks);

            var coursesWithStatus = courseMarks.Where(c => c.Status != "N/A").ToList();
            PassedCourses = coursesWithStatus.Count(c => c.Status == "PASSED");
            NotPassedCourses = coursesWithStatus.Count(c => c.Status == "NOT PASSED");
            PendingCourses = courseMarks.Count(c => c.Status == "N/A");

            PassRate = coursesWithStatus.Count > 0 
                ? Math.Round((double)PassedCourses / coursesWithStatus.Count * 100, 2)
                : 0.0;

            var coursesWithAverage = courseMarks.Where(c => c.Average.HasValue).ToList();
            OverallAverage = coursesWithAverage.Count > 0 
                ? Math.Round(coursesWithAverage.Average(c => c.Average!.Value), 2)
                : null;
        }
    }
}
