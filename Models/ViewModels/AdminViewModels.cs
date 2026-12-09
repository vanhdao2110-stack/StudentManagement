using System.ComponentModel.DataAnnotations;

namespace StudentManagement.Models.ViewModels;

public class AdminDashboardViewModel
{
    public int TotalStudents { get; set; }
    public int TotalTeachers { get; set; }
    public int TotalDepartments { get; set; }
    public int TotalCourses { get; set; }
    public int TotalEnrollments { get; set; }
    public double? SystemAverageScore { get; set; }
    public List<Course> RecentCourses { get; set; } = new();
    public List<Enrollment> RecentEnrollments { get; set; } = new();
}

public class StudentFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Mã sinh viên là bắt buộc")]
    [StringLength(20)]
    [Display(Name = "Mã sinh viên")]
    public string StudentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tên đăng nhập là bắt buộc")]
    [StringLength(50)]
    [Display(Name = "Tên đăng nhập")]
    public string Username { get; set; } = string.Empty;

    [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu")]
    public string? Password { get; set; }

    [Required(ErrorMessage = "Họ và tên là bắt buộc")]
    [StringLength(100)]
    [Display(Name = "Họ và tên")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email là bắt buộc")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Lớp sinh hoạt là bắt buộc")]
    [StringLength(50)]
    [Display(Name = "Lớp sinh hoạt")]
    public string ClassName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Khoa là bắt buộc")]
    [Display(Name = "Khoa")]
    public int DepartmentId { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Ngày sinh")]
    public DateTime DateOfBirth { get; set; } = new(2005, 1, 1);

    [StringLength(20)]
    [Display(Name = "Số điện thoại")]
    public string? Phone { get; set; }

    [StringLength(200)]
    [Display(Name = "Địa chỉ")]
    public string? Address { get; set; }

    [Display(Name = "Đang hoạt động")]
    public bool IsActive { get; set; } = true;
}

public class TeacherFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Mã giảng viên là bắt buộc")]
    [StringLength(20)]
    [Display(Name = "Mã giảng viên")]
    public string TeacherCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tên đăng nhập là bắt buộc")]
    [StringLength(50)]
    [Display(Name = "Tên đăng nhập")]
    public string Username { get; set; } = string.Empty;

    [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu")]
    public string? Password { get; set; }

    [Required(ErrorMessage = "Họ và tên là bắt buộc")]
    [StringLength(100)]
    [Display(Name = "Họ và tên")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email là bắt buộc")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Học vị là bắt buộc")]
    [StringLength(50)]
    [Display(Name = "Học vị")]
    public string Degree { get; set; } = "Thạc sĩ";

    [Required(ErrorMessage = "Khoa là bắt buộc")]
    [Display(Name = "Khoa")]
    public int DepartmentId { get; set; }

    [StringLength(20)]
    [Display(Name = "Số điện thoại")]
    public string? Phone { get; set; }

    [Display(Name = "Đang hoạt động")]
    public bool IsActive { get; set; } = true;
}

public class CourseFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Mã môn học là bắt buộc")]
    [StringLength(20)]
    [Display(Name = "Mã môn học")]
    public string CourseCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tên môn học là bắt buộc")]
    [StringLength(150)]
    [Display(Name = "Tên môn học")]
    public string Name { get; set; } = string.Empty;

    [Range(1, 10, ErrorMessage = "Số tín chỉ từ 1 đến 10")]
    [Display(Name = "Số tín chỉ")]
    public int Credits { get; set; } = 3;

    [Required(ErrorMessage = "Học kỳ là bắt buộc")]
    [StringLength(40)]
    [Display(Name = "Học kỳ")]
    public string Semester { get; set; } = "HK1 2026-2027";

    [Range(5, 300, ErrorMessage = "Sĩ số tối đa từ 5 đến 300")]
    [Display(Name = "Sĩ số tối đa")]
    public int MaxStudents { get; set; } = 50;

    [Required(ErrorMessage = "Khoa là bắt buộc")]
    [Display(Name = "Khoa")]
    public int DepartmentId { get; set; }

    [Required(ErrorMessage = "Giảng viên phụ trách là bắt buộc")]
    [Display(Name = "Giảng viên phụ trách")]
    public int TeacherId { get; set; }
}

public class AssignEnrollmentViewModel
{
    [Required(ErrorMessage = "Chọn sinh viên")]
    [Display(Name = "Sinh viên")]
    public int StudentId { get; set; }

    [Required(ErrorMessage = "Chọn môn học")]
    [Display(Name = "Môn học")]
    public int CourseId { get; set; }
}
