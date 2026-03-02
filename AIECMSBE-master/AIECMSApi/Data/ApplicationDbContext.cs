using AIECMSApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Data
{
    public class ApplicationDbContext : IdentityDbContext<User, Role, long, IdentityUserClaim<long>, UserRole, IdentityUserLogin<long>,
        IdentityRoleClaim<long>, IdentityUserToken<long>>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<AcademicManager> AcademicManagers { get; set; }
        public DbSet<Teacher> Teachers { get; set; }
        public DbSet<Student> Students { get; set; }
        public DbSet<Parent> Parents { get; set; }
        public DbSet<FaceData> FaceData { get; set; }
        public DbSet<TeacherAbsenceRequest> TeacherAbsenceRequests { get; set; }
        public DbSet<Curriculum> Curricula { get; set; }
        public DbSet<Subject> Subjects { get; set; }
        public DbSet<Course> Courses { get; set; }
        public DbSet<Schedule> Schedules { get; set; }
        public DbSet<TeacherAttendance> TeacherAttendances { get; set; }
        public DbSet<StudentAttendance> StudentAttendances { get; set; }
        public DbSet<Enrollment> Enrollments { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<LearningPath> LearningPaths { get; set; }
        public DbSet<Lesson> Lessons { get; set; }
        public DbSet<LessonSchedule> LessonSchedules { get; set; }
        public DbSet<Room> Rooms { get; set; }
        public DbSet<Mark> Marks { get; set; }
        public DbSet<MarkType> MarkTypes { get; set; }
        public DbSet<MarkColumn> MarkColumns { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<UserRole>(b =>
            {
                b.HasKey(ur => new { ur.UserId, ur.RoleId });
                b.HasOne(ur => ur.Role).WithMany(x => x.Users).HasForeignKey(r => r.RoleId);
                b.HasOne(ur => ur.User).WithMany(x => x.UserRoles).HasForeignKey(u => u.UserId);
            });
            // FaceData configurations
            builder.Entity<FaceData>()
                .HasOne(fd => fd.User)
                .WithMany()
                .HasForeignKey(fd => fd.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // TeacherAbsenceRequest configurations
            builder.Entity<TeacherAbsenceRequest>()
                .HasOne(tar => tar.Teacher)
                .WithMany()
                .HasForeignKey(tar => tar.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TeacherAbsenceRequest>()
                .HasOne(tar => tar.ReviewedByAcademicManager)
                .WithMany()
                .HasForeignKey(tar => tar.ReviewedByAcademicManagerId)
                .OnDelete(DeleteBehavior.Restrict);

            // Curriculum - LearningPath (many-to-many with Subject via LearningPath)
            builder.Entity<LearningPath>()
                .HasOne(lp => lp.Curriculum)
                .WithMany(c => c.LearningPaths)
                .HasForeignKey(lp => lp.CurriculumId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<LearningPath>()
                .HasOne(lp => lp.Subject)
                .WithMany(s => s.LearningPaths)
                .HasForeignKey(lp => lp.SubjectId)
                .OnDelete(DeleteBehavior.Cascade);

            // Subject - Course
            builder.Entity<Subject>()
                .HasMany(s => s.Courses)
                .WithOne(c => c.Subject)
                .HasForeignKey(c => c.SubjectId)
                .OnDelete(DeleteBehavior.Cascade);

            // Course - MainTeacher
            builder.Entity<Course>()
                .HasOne(c => c.MainTeacher)
                .WithMany()
                .HasForeignKey(c => c.MainTeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            // Course - Schedule
            builder.Entity<Course>()
                .HasMany(c => c.Schedules)
                .WithOne(s => s.Course)
                .HasForeignKey(s => s.CourseId)
                .OnDelete(DeleteBehavior.Cascade);

            // Schedule - Teacher
            builder.Entity<Schedule>()
                .HasOne(s => s.Teacher)
                .WithMany()
                .HasForeignKey(s => s.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Schedule>()
                .HasOne(s => s.SubTeacher)
                .WithMany()
                .HasForeignKey(s => s.SubTeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            // Schedule - LessonSchedule (many-to-many with Lesson)
            builder.Entity<LessonSchedule>()
                .HasOne(ls => ls.Lesson)
                .WithMany(l => l.LessonSchedules)
                .HasForeignKey(ls => ls.LessonId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<LessonSchedule>()
                .HasOne(ls => ls.Schedule)
                .WithMany()
                .HasForeignKey(ls => ls.ScheduleId)
                .OnDelete(DeleteBehavior.Restrict);

            // TeacherAttendance configurations
            builder.Entity<TeacherAttendance>()
                .HasOne(ta => ta.Teacher)
                .WithMany()
                .HasForeignKey(ta => ta.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<TeacherAttendance>()
                .HasOne(ta => ta.Schedule)
                .WithMany(s => s.TeacherAttendances)
                .HasForeignKey(ta => ta.ScheduleId)
                .OnDelete(DeleteBehavior.Restrict);

            // StudentAttendance configurations
            builder.Entity<StudentAttendance>()
                .HasOne(sa => sa.Student)
                .WithMany()
                .HasForeignKey(sa => sa.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<StudentAttendance>()
                .HasOne(sa => sa.Schedule)
                .WithMany(s => s.StudentAttendances)
                .HasForeignKey(sa => sa.ScheduleId)
                .OnDelete(DeleteBehavior.Restrict);

            // Enrollment configurations
            builder.Entity<Enrollment>()
                .HasOne(e => e.Student)
                .WithMany()
                .HasForeignKey(e => e.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<Enrollment>()
                .HasOne(e => e.Course)
                .WithMany()
                .HasForeignKey(e => e.CourseId)
                .OnDelete(DeleteBehavior.Cascade);

            // Mark configurations
            builder.Entity<Mark>()
                .HasOne(m => m.Student)
                .WithMany()
                .HasForeignKey(m => m.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<Mark>()
                .HasOne(m => m.Course)
                .WithMany()
                .HasForeignKey(m => m.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<Mark>()
                .HasOne(m => m.MarkColumn)
                .WithMany()
                .HasForeignKey(m => m.MarkColumnId)
                .OnDelete(DeleteBehavior.Restrict);

            // MarkType configurations
            builder.Entity<MarkType>()
                .HasOne(mt => mt.Subject)
                .WithOne()
                .HasForeignKey<MarkType>(mt => mt.SubjectId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<MarkType>()
                .HasMany(mt => mt.MarkColumns)
                .WithOne(mc => mc.MarkType)
                .HasForeignKey(mc => mc.MarkTypeId)
                .OnDelete(DeleteBehavior.Cascade);

            // MarkColumn configurations
            builder.Entity<MarkColumn>()
                .HasOne(mc => mc.MarkType)
                .WithMany(mt => mt.MarkColumns)
                .HasForeignKey(mc => mc.MarkTypeId)
                .OnDelete(DeleteBehavior.Cascade);

            // Notification configurations
            builder.Entity<Notification>()
                .HasOne(n => n.User)
                .WithMany()
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
