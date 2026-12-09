using System.ComponentModel.DataAnnotations;

namespace StudentManagement.Models;

public class Enrollment
{
    public int Id { get; set; }

    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;

    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;

    [Range(0, 10, ErrorMessage = "Điểm giữa kỳ từ 0 đến 10")]
    public double? MidtermScore { get; set; }

    [Range(0, 10, ErrorMessage = "Điểm cuối kỳ từ 0 đến 10")]
    public double? FinalScore { get; set; }

    public double? TotalScore { get; set; }

    [StringLength(5)]
    public string? LetterGrade { get; set; }

    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Enrolled;

    public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Computes weighted total score (40% midterm + 60% final) and letter grade when both scores exist.
    /// </summary>
    public void RecalculateGrade()
    {
        if (MidtermScore.HasValue && FinalScore.HasValue)
        {
            var total = Math.Round(MidtermScore.Value * 0.4 + FinalScore.Value * 0.6, 2);
            TotalScore = total;
            LetterGrade = ToLetterGrade(total);
            Status = EnrollmentStatus.Completed;
        }
        else
        {
            TotalScore = null;
            LetterGrade = null;
            if (Status == EnrollmentStatus.Completed)
            {
                Status = EnrollmentStatus.Enrolled;
            }
        }
    }

    public static string ToLetterGrade(double score) => score switch
    {
        >= 8.5 => "A",
        >= 8.0 => "B+",
        >= 7.0 => "B",
        >= 6.5 => "C+",
        >= 5.5 => "C",
        >= 5.0 => "D+",
        >= 4.0 => "D",
        _ => "F"
    };

    public static double ToGpa4(string? letterGrade) => letterGrade switch
    {
        "A" => 4.0,
        "B+" => 3.5,
        "B" => 3.0,
        "C+" => 2.5,
        "C" => 2.0,
        "D+" => 1.5,
        "D" => 1.0,
        _ => 0.0
    };
}
