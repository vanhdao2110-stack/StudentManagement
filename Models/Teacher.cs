using System.ComponentModel.DataAnnotations;

namespace StudentManagement.Models;

public class Teacher
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Mã giảng viên là bắt buộc")]
    [StringLength(20)]
    public string TeacherCode { get; set; } = string.Empty;

    [StringLength(50)]
    public string Degree { get; set; } = "Thạc sĩ";

    [StringLength(20)]
    public string? Phone { get; set; }

    public int AppUserId { get; set; }
    public AppUser AppUser { get; set; } = null!;

    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;

    public ICollection<Course> Courses { get; set; } = new List<Course>();
}
