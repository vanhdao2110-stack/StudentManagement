using System.ComponentModel.DataAnnotations;

namespace StudentManagement.Models;

public class Course
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Mã môn học là bắt buộc")]
    [StringLength(20)]
    public string CourseCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tên môn học là bắt buộc")]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Range(1, 10, ErrorMessage = "Số tín chỉ từ 1 đến 10")]
    public int Credits { get; set; } = 3;

    [Required(ErrorMessage = "Học kỳ là bắt buộc")]
    [StringLength(40)]
    public string Semester { get; set; } = "HK1 2026-2027";

    [Range(5, 300, ErrorMessage = "Sĩ số tối đa từ 5 đến 300")]
    public int MaxStudents { get; set; } = 50;

    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;

    public int TeacherId { get; set; }
    public Teacher Teacher { get; set; } = null!;

    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
}
