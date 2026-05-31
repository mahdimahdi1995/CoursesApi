namespace CoursesApi.Domain.Entities;

// Domain entity = the shape we persist. Deliberately free of API/JSON concerns.
public class Course
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public bool IsPublished { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    // Navigation property: one course has many enrollments.
    public List<Enrollment> Enrollments { get; set; } = new();
}