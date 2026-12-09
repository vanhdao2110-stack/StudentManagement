using System.ComponentModel.DataAnnotations;

namespace StudentManagement.Models;

public class Department
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Mã khoa là bắt buộc")]
    [StringLength(20)]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tên khoa là bắt buộc")]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    public ICollection<Teacher> Teachers { get; set; } = new List<Teacher>();
    public ICollection<Student> Students { get; set; } = new List<Student>();
    public ICollection<Course> Courses { get; set; } = new List<Course>();
}
