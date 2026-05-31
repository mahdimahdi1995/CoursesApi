namespace CoursesApi.Domain.Entities;

public class Enrollment
{
    public int Id { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public DateTime EnrolledAtUtc { get; set; } = DateTime.UtcNow;

    // FK + back-reference. This back-reference (Enrollment.Course) is exactly
    // what creates the JSON serialization CYCLE in Block 4 if you return the entity.
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
}