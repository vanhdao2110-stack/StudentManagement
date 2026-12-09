namespace StudentManagement.Models.ViewModels;

public class StudentDashboardViewModel
{
    public Student Student { get; set; } = null!;
    public int EnrolledCoursesCount { get; set; }
    public int CompletedCredits { get; set; }
    public double? Gpa10 { get; set; }
    public double? Gpa4 { get; set; }
    public List<Enrollment> Enrollments { get; set; } = new();
}

public class CourseCatalogItemViewModel
{
    public Course Course { get; set; } = null!;
    public int CurrentEnrolledCount { get; set; }
    public bool IsAlreadyEnrolled { get; set; }
    public int? EnrollmentId { get; set; }
    public bool CanDrop { get; set; }
}
