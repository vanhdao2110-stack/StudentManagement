using System.ComponentModel.DataAnnotations;

namespace StudentManagement.Models;

public class Student
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Mã sinh viên là bắt buộc")]
    [StringLength(20)]
    public string StudentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Lớp sinh hoạt là bắt buộc")]
    [StringLength(50)]
    public string ClassName { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime DateOfBirth { get; set; } = new(2005, 1, 1);

    [StringLength(20)]
    public string? Phone { get; set; }

    [StringLength(200)]
    public string? Address { get; set; }

    public int AppUserId { get; set; }
    public AppUser AppUser { get; set; } = null!;

    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;

    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
}
