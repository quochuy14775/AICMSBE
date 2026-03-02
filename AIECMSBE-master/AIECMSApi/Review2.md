# Project Model & DbContext Review

## Entities Added or Modified

### New/Refactored Entities
- **LearningPath**: Join entity for many-to-many between `Curriculum` and `Subject`, with a `Level` property.
- **Lesson**: Represents a lesson, now related to `Schedule` via `LessonSchedule`.
- **LessonSchedule**: Join entity for many-to-many between `Lesson` and `Schedule`.
- **Room**: Represents a classroom, related to `Schedule`.
- **Mark**: Represents a student's mark for a course, with a `MarkType` enum for assessment type.
- **AcademicManager, Teacher, Student, Parent**: Split into separate files, all inherit from `User`.

### Key Model Changes
- **Curriculum**:  Removed direct `Subjects` collection. Added `ICollection<LearningPath> LearningPaths`.
- **Subject**:  Removed direct `CurriculumId` and `Curriculum` navigation. Added `ICollection<LearningPath> LearningPaths`.
- **Course**:  Added `MainTeacherId` and `MainTeacher` navigation property.
- **Student**:  Added `CurriculumId` and navigation to `Curriculum`.
- **Mark**:  Now relates to `Student` and `Course` only (no `Lesson` or `Schedule`). Uses `MarkType` enum with comments for weight.

---

## DbContext (`ApplicationDbContext.cs`)

### DbSet Properties Added
- `LearningPath`, `Lesson`, `LessonSchedule`, `Room`, `Mark`

### Key Relationship Configurations
- **Curriculum–LearningPath–Subject**: Many-to-many via `LearningPath` (with `Level`).
- **Subject–Course**: One-to-many.
- **Course–MainTeacher**: Each course has a main teacher (`MainTeacherId`).
- **Course–Schedule**: One-to-many.
- **Schedule–Teacher/SubTeacher**: Each schedule has a main and sub teacher.
- **Schedule–Room**: Each schedule can be assigned to a room.
- **Schedule–LessonSchedule–Lesson**: Many-to-many via `LessonSchedule`. Cascade delete on `LessonId`, Restrict on `ScheduleId` to avoid multiple cascade paths.
- **Mark–Student, Mark–Course**: Each mark is for a student and a course.
- **Student–Curriculum**: Each student follows a curriculum.

---

## Cascade/Restrict Delete Behaviors
- **LessonSchedule**: `LessonId` uses `Cascade`. `ScheduleId` uses `Restrict` (to avoid multiple cascade paths).
- **Other relationships**: Cascade or restrict as appropriate for data integrity and business rules.

---

## Summary Table of Key Relationships

| Entity 1         | Relationship         | Entity 2         | Join Entity/Details         |
|------------------|---------------------|------------------|-----------------------------|
| Curriculum       | many-to-many        | Subject          | via LearningPath (with Level)|
| Subject          | one-to-many         | Course           |                             |
| Course           | many-to-one         | Teacher          | MainTeacherId               |
| Course           | one-to-many         | Schedule         |                             |
| Schedule         | many-to-one         | Teacher          | TeacherId, SubTeacherId     |
| Schedule         | many-to-one         | Room             | RoomId                      |
| Schedule         | many-to-many        | Lesson           | via LessonSchedule          |
| Mark             | many-to-one         | Student          |                             |
| Mark             | many-to-one         | Course           |                             |
| Student          | many-to-one         | Curriculum       | CurriculumId                |

---

## Conclusion

Your model and context now accurately reflect a robust, normalized academic system with:
- Proper many-to-many and one-to-many relationships.
- Join entities for complex relationships.
- Enum-based mark types with weights.
- Clean separation of user roles and responsibilities.

**This review documents the current state of your Models and DbContext after all recent changes.** 