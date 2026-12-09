using System.ComponentModel.DataAnnotations;

namespace StudentManagement.Models.ViewModels;

public class TeacherDashboardViewModel
{
    public Teacher Teacher { get; set; } = null!;
    public List<TeacherCourseSummary> Courses { get; set; } = new();
}

public class TeacherCourseSummary
{
    public Course Course { get; set; } = null!;
    public int EnrolledCount { get; set; }
    public int GradedCount { get; set; }
}

public class CourseGradesViewModel
{
    public Course Course { get; set; } = null!;
    public List<GradeInputItem> Items { get; set; } = new();
}

public class GradeInputItem
{
    public int EnrollmentId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;

    [Range(0, 10, ErrorMessage = "Điểm giữa kỳ từ 0 đến 10")]
    public double? MidtermScore { get; set; }

    [Range(0, 10, ErrorMessage = "Điểm cuối kỳ từ 0 đến 10")]
    public double? FinalScore { get; set; }

    public double? TotalScore { get; set; }
    public string? LetterGrade { get; set; }
    public EnrollmentStatus Status { get; set; }
}
