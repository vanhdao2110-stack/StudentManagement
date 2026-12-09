using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StudentManagement.Data;
using StudentManagement.Helpers;
using StudentManagement.Models;
using StudentManagement.Models.ViewModels;

namespace StudentManagement.Controllers;

[Authorize(Roles = nameof(UserRole.Admin))]
public class AdminController : Controller
{
    private readonly AppDbContext _context;
    private readonly IPasswordHasher<AppUser> _passwordHasher;

    public AdminController(AppDbContext context, IPasswordHasher<AppUser> passwordHasher)
    {
        _context = context;
        _passwordHasher = passwordHasher;
    }

    public async Task<IActionResult> Index()
    {
        var completedScores = await _context.Enrollments
            .Where(e => e.TotalScore.HasValue)
            .Select(e => e.TotalScore!.Value)
            .ToListAsync();

        var vm = new AdminDashboardViewModel
        {
            TotalStudents = await _context.Students.CountAsync(),
            TotalTeachers = await _context.Teachers.CountAsync(),
            TotalDepartments = await _context.Departments.CountAsync(),
            TotalCourses = await _context.Courses.CountAsync(),
            TotalEnrollments = await _context.Enrollments.CountAsync(),
            SystemAverageScore = completedScores.Count > 0 ? Math.Round(completedScores.Average(), 2) : null,
            RecentCourses = await _context.Courses
                .Include(c => c.Department)
                .Include(c => c.Teacher).ThenInclude(t => t.AppUser)
                .Include(c => c.Enrollments)
                .OrderByDescending(c => c.Id)
                .Take(5)
                .ToListAsync(),
            RecentEnrollments = await _context.Enrollments
                .Include(e => e.Student).ThenInclude(s => s.AppUser)
                .Include(e => e.Course)
                .OrderByDescending(e => e.EnrolledAt)
                .Take(6)
                .ToListAsync()
        };

        return View(vm);
    }

    #region Students CRUD

    public async Task<IActionResult> Students(string? search, int? departmentId)
    {
        var query = BuildStudentsQuery(search, departmentId);

        ViewBag.Search = search;
        ViewBag.DepartmentId = departmentId;
        ViewBag.Departments = await GetDepartmentSelectListAsync(departmentId);

        var students = await query.OrderBy(s => s.StudentCode).ToListAsync();
        return View(students);
    }

    [HttpGet]
    public async Task<IActionResult> ExportStudentsCsv(string? search, int? departmentId)
    {
        var students = await BuildStudentsQuery(search, departmentId)
            .OrderBy(s => s.StudentCode)
            .ToListAsync();

        var rows = new List<string?[]>
        {
            new[] { "StudentCode", "FullName", "Username", "Email", "ClassName", "DepartmentCode", "DepartmentName", "DateOfBirth", "Phone", "Address", "IsActive" }
        };

        foreach (var s in students)
        {
            rows.Add(new string?[]
            {
                s.StudentCode,
                s.AppUser.FullName,
                s.AppUser.Username,
                s.AppUser.Email,
                s.ClassName,
                s.Department.Code,
                s.Department.Name,
                s.DateOfBirth.ToString("yyyy-MM-dd"),
                s.Phone,
                s.Address,
                s.AppUser.IsActive ? "Active" : "Locked"
            });
        }

        var bytes = CsvHelper.BuildCsvBytes(rows);
        return File(bytes, "text/csv; charset=utf-8", $"btec_students_{DateTime.Now:yyyyMMdd_HHmm}.csv");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadStudentCsvTemplate()
    {
        var defaultDeptCode = await _context.Departments
            .OrderBy(d => d.Id)
            .Select(d => d.Code)
            .FirstOrDefaultAsync() ?? "CNTT";

        var rows = new List<string?[]>
        {
            new[] { "StudentCode", "FullName", "Username", "Password", "Email", "ClassName", "DepartmentCode", "DateOfBirth", "Phone", "Address" },
            new[] { "BH00100", "Nguyễn Minh Khôi", "khoinm", "Student@123", "khoinm@btec.edu.vn", "BTEC-IT01", defaultDeptCode, "2006-05-15", "0988111222", "Hà Nội" }
        };

        var bytes = CsvHelper.BuildCsvBytes(rows);
        return File(bytes, "text/csv; charset=utf-8", "btec_students_template.csv");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportStudentsCsv(IFormFile? csvFile)
    {
        if (csvFile == null || csvFile.Length == 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn file CSV hợp lệ để nhập.";
            return RedirectToAction(nameof(Students));
        }

        if (!csvFile.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ErrorMessage"] = "Chỉ hỗ trợ định dạng file .csv.";
            return RedirectToAction(nameof(Students));
        }

        using var stream = csvFile.OpenReadStream();
        var rows = await CsvHelper.ParseCsvAsync(stream);
        if (rows.Count < 2)
        {
            TempData["ErrorMessage"] = "File CSV không có dữ liệu sinh viên (cần ít nhất 1 dòng tiêu đề và 1 dòng dữ liệu).";
            return RedirectToAction(nameof(Students));
        }

        var departments = await _context.Departments.ToDictionaryAsync(d => d.Code.ToUpperInvariant(), d => d.Id);
        var existingUsernames = (await _context.Users.Select(u => u.Username.ToLower()).ToListAsync()).ToHashSet();
        var existingEmails = (await _context.Users.Select(u => u.Email.ToLower()).ToListAsync()).ToHashSet();
        var existingCodes = (await _context.Students.Select(s => s.StudentCode.ToLower()).ToListAsync()).ToHashSet();

        var imported = 0;
        var errors = new List<string>();

        for (var i = 1; i < rows.Count; i++)
        {
            var cols = rows[i];
            var lineNo = i + 1;
            if (cols.Length < 7)
            {
                errors.Add($"Dòng {lineNo}: thiếu cột (cần tối thiểu 7 cột).");
                continue;
            }

            var studentCode = cols[0].Trim();
            var fullName = cols[1].Trim();
            var username = cols[2].Trim();
            var password = string.IsNullOrWhiteSpace(cols[3]) ? "Student@123" : cols[3].Trim();
            var email = cols[4].Trim();
            var className = cols[5].Trim();
            var deptCode = cols[6].Trim().ToUpperInvariant();
            var dob = cols.Length > 7 ? CsvHelper.ParseDateOrDefault(cols[7], new DateTime(2005, 1, 1)) : new DateTime(2005, 1, 1);
            var phone = cols.Length > 8 ? cols[8].Trim() : null;
            var address = cols.Length > 9 ? cols[9].Trim() : null;

            if (string.IsNullOrWhiteSpace(studentCode) || string.IsNullOrWhiteSpace(fullName) ||
                string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(className))
            {
                errors.Add($"Dòng {lineNo}: thiếu thông tin bắt buộc.");
                continue;
            }

            if (!departments.TryGetValue(deptCode, out var departmentId))
            {
                errors.Add($"Dòng {lineNo}: mã khoa '{deptCode}' không tồn tại.");
                continue;
            }

            if (existingCodes.Contains(studentCode.ToLower()) ||
                existingUsernames.Contains(username.ToLower()) ||
                existingEmails.Contains(email.ToLower()))
            {
                errors.Add($"Dòng {lineNo}: trùng Mã SV, Username hoặc Email ({studentCode}).");
                continue;
            }

            var user = new AppUser
            {
                Username = username,
                FullName = fullName,
                Email = email,
                Role = UserRole.Student,
                IsActive = true
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, password);

            var student = new Student
            {
                StudentCode = studentCode,
                ClassName = className,
                DepartmentId = departmentId,
                DateOfBirth = dob,
                Phone = string.IsNullOrWhiteSpace(phone) ? null : phone,
                Address = string.IsNullOrWhiteSpace(address) ? null : address,
                AppUser = user
            };

            _context.Students.Add(student);
            existingCodes.Add(studentCode.ToLower());
            existingUsernames.Add(username.ToLower());
            existingEmails.Add(email.ToLower());
            imported++;
        }

        if (imported > 0)
        {
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã nhập thành công {imported} sinh viên từ file CSV.";
        }

        if (errors.Count > 0)
        {
            var preview = string.Join(" | ", errors.Take(4));
            var suffix = errors.Count > 4 ? $" (+{errors.Count - 4} lỗi khác)" : "";
            TempData["ErrorMessage"] = $"Có {errors.Count} dòng bị bỏ qua: {preview}{suffix}";
        }

        return RedirectToAction(nameof(Students));
    }

    private IQueryable<Student> BuildStudentsQuery(string? search, int? departmentId)
    {
        var query = _context.Students
            .Include(s => s.AppUser)
            .Include(s => s.Department)
            .Include(s => s.Enrollments)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(s =>
                s.StudentCode.ToLower().Contains(term) ||
                s.AppUser.FullName.ToLower().Contains(term) ||
                s.ClassName.ToLower().Contains(term) ||
                s.AppUser.Email.ToLower().Contains(term));
        }

        if (departmentId.HasValue)
        {
            query = query.Where(s => s.DepartmentId == departmentId.Value);
        }

        return query;
    }

    [HttpGet]
    public async Task<IActionResult> CreateStudent()
    {
        ViewBag.Departments = await GetDepartmentSelectListAsync();
        return View("StudentForm", new StudentFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStudent(StudentFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Password))
        {
            ModelState.AddModelError(nameof(model.Password), "Mật khẩu là bắt buộc khi tạo mới sinh viên.");
        }

        await ValidateUniqueUserFieldsAsync(model.Username, model.Email, null);
        if (await _context.Students.AnyAsync(s => s.StudentCode == model.StudentCode.Trim()))
        {
            ModelState.AddModelError(nameof(model.StudentCode), "Mã sinh viên đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            ViewBag.Departments = await GetDepartmentSelectListAsync(model.DepartmentId);
            return View("StudentForm", model);
        }

        var user = new AppUser
        {
            Username = model.Username.Trim(),
            FullName = model.FullName.Trim(),
            Email = model.Email.Trim(),
            Role = UserRole.Student,
            IsActive = model.IsActive
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, model.Password!);

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var student = new Student
        {
            StudentCode = model.StudentCode.Trim(),
            ClassName = model.ClassName.Trim(),
            DepartmentId = model.DepartmentId,
            DateOfBirth = model.DateOfBirth,
            Phone = model.Phone?.Trim(),
            Address = model.Address?.Trim(),
            AppUserId = user.Id
        };

        _context.Students.Add(student);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã thêm sinh viên {user.FullName} ({student.StudentCode}).";
        return RedirectToAction(nameof(Students));
    }

    [HttpGet]
    public async Task<IActionResult> EditStudent(int id)
    {
        var student = await _context.Students
            .Include(s => s.AppUser)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (student == null)
        {
            return NotFound();
        }

        var model = new StudentFormViewModel
        {
            Id = student.Id,
            StudentCode = student.StudentCode,
            Username = student.AppUser.Username,
            FullName = student.AppUser.FullName,
            Email = student.AppUser.Email,
            ClassName = student.ClassName,
            DepartmentId = student.DepartmentId,
            DateOfBirth = student.DateOfBirth,
            Phone = student.Phone,
            Address = student.Address,
            IsActive = student.AppUser.IsActive
        };

        ViewBag.Departments = await GetDepartmentSelectListAsync(student.DepartmentId);
        return View("StudentForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditStudent(int id, StudentFormViewModel model)
    {
        var student = await _context.Students
            .Include(s => s.AppUser)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (student == null)
        {
            return NotFound();
        }

        await ValidateUniqueUserFieldsAsync(model.Username, model.Email, student.AppUserId);
        if (await _context.Students.AnyAsync(s => s.StudentCode == model.StudentCode.Trim() && s.Id != id))
        {
            ModelState.AddModelError(nameof(model.StudentCode), "Mã sinh viên đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            ViewBag.Departments = await GetDepartmentSelectListAsync(model.DepartmentId);
            return View("StudentForm", model);
        }

        student.StudentCode = model.StudentCode.Trim();
        student.ClassName = model.ClassName.Trim();
        student.DepartmentId = model.DepartmentId;
        student.DateOfBirth = model.DateOfBirth;
        student.Phone = model.Phone?.Trim();
        student.Address = model.Address?.Trim();

        student.AppUser.Username = model.Username.Trim();
        student.AppUser.FullName = model.FullName.Trim();
        student.AppUser.Email = model.Email.Trim();
        student.AppUser.IsActive = model.IsActive;

        if (!string.IsNullOrWhiteSpace(model.Password))
        {
            student.AppUser.PasswordHash = _passwordHasher.HashPassword(student.AppUser, model.Password);
        }

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã cập nhật thông tin sinh viên {student.AppUser.FullName}.";
        return RedirectToAction(nameof(Students));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteStudent(int id)
    {
        var student = await _context.Students
            .Include(s => s.AppUser)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (student == null)
        {
            return NotFound();
        }

        _context.Users.Remove(student.AppUser);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã xóa sinh viên {student.AppUser.FullName}.";
        return RedirectToAction(nameof(Students));
    }

    #endregion

    #region Teachers CRUD

    public async Task<IActionResult> Teachers(string? search)
    {
        var query = _context.Teachers
            .Include(t => t.AppUser)
            .Include(t => t.Department)
            .Include(t => t.Courses)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(t =>
                t.TeacherCode.ToLower().Contains(term) ||
                t.AppUser.FullName.ToLower().Contains(term) ||
                t.AppUser.Email.ToLower().Contains(term));
        }

        ViewBag.Search = search;
        var teachers = await query.OrderBy(t => t.TeacherCode).ToListAsync();
        return View(teachers);
    }

    [HttpGet]
    public async Task<IActionResult> CreateTeacher()
    {
        ViewBag.Departments = await GetDepartmentSelectListAsync();
        return View("TeacherForm", new TeacherFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTeacher(TeacherFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Password))
        {
            ModelState.AddModelError(nameof(model.Password), "Mật khẩu là bắt buộc khi tạo mới giảng viên.");
        }

        await ValidateUniqueUserFieldsAsync(model.Username, model.Email, null);
        if (await _context.Teachers.AnyAsync(t => t.TeacherCode == model.TeacherCode.Trim()))
        {
            ModelState.AddModelError(nameof(model.TeacherCode), "Mã giảng viên đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            ViewBag.Departments = await GetDepartmentSelectListAsync(model.DepartmentId);
            return View("TeacherForm", model);
        }

        var user = new AppUser
        {
            Username = model.Username.Trim(),
            FullName = model.FullName.Trim(),
            Email = model.Email.Trim(),
            Role = UserRole.Teacher,
            IsActive = model.IsActive
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, model.Password!);

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var teacher = new Teacher
        {
            TeacherCode = model.TeacherCode.Trim(),
            Degree = model.Degree.Trim(),
            Phone = model.Phone?.Trim(),
            DepartmentId = model.DepartmentId,
            AppUserId = user.Id
        };

        _context.Teachers.Add(teacher);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã thêm giảng viên {user.FullName} ({teacher.TeacherCode}).";
        return RedirectToAction(nameof(Teachers));
    }

    [HttpGet]
    public async Task<IActionResult> EditTeacher(int id)
    {
        var teacher = await _context.Teachers
            .Include(t => t.AppUser)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (teacher == null)
        {
            return NotFound();
        }

        var model = new TeacherFormViewModel
        {
            Id = teacher.Id,
            TeacherCode = teacher.TeacherCode,
            Username = teacher.AppUser.Username,
            FullName = teacher.AppUser.FullName,
            Email = teacher.AppUser.Email,
            Degree = teacher.Degree,
            DepartmentId = teacher.DepartmentId,
            Phone = teacher.Phone,
            IsActive = teacher.AppUser.IsActive
        };

        ViewBag.Departments = await GetDepartmentSelectListAsync(teacher.DepartmentId);
        return View("TeacherForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditTeacher(int id, TeacherFormViewModel model)
    {
        var teacher = await _context.Teachers
            .Include(t => t.AppUser)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (teacher == null)
        {
            return NotFound();
        }

        await ValidateUniqueUserFieldsAsync(model.Username, model.Email, teacher.AppUserId);
        if (await _context.Teachers.AnyAsync(t => t.TeacherCode == model.TeacherCode.Trim() && t.Id != id))
        {
            ModelState.AddModelError(nameof(model.TeacherCode), "Mã giảng viên đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            ViewBag.Departments = await GetDepartmentSelectListAsync(model.DepartmentId);
            return View("TeacherForm", model);
        }

        teacher.TeacherCode = model.TeacherCode.Trim();
        teacher.Degree = model.Degree.Trim();
        teacher.DepartmentId = model.DepartmentId;
        teacher.Phone = model.Phone?.Trim();

        teacher.AppUser.Username = model.Username.Trim();
        teacher.AppUser.FullName = model.FullName.Trim();
        teacher.AppUser.Email = model.Email.Trim();
        teacher.AppUser.IsActive = model.IsActive;

        if (!string.IsNullOrWhiteSpace(model.Password))
        {
            teacher.AppUser.PasswordHash = _passwordHasher.HashPassword(teacher.AppUser, model.Password);
        }

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã cập nhật giảng viên {teacher.AppUser.FullName}.";
        return RedirectToAction(nameof(Teachers));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTeacher(int id)
    {
        var teacher = await _context.Teachers
            .Include(t => t.AppUser)
            .Include(t => t.Courses)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (teacher == null)
        {
            return NotFound();
        }

        if (teacher.Courses.Any())
        {
            TempData["ErrorMessage"] = "Không thể xóa giảng viên đang phụ trách môn học. Hãy chuyển giảng viên cho môn học trước.";
            return RedirectToAction(nameof(Teachers));
        }

        _context.Users.Remove(teacher.AppUser);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã xóa giảng viên {teacher.AppUser.FullName}.";
        return RedirectToAction(nameof(Teachers));
    }

    #endregion

    #region Departments

    public async Task<IActionResult> Departments()
    {
        var departments = await _context.Departments
            .Include(d => d.Students)
            .Include(d => d.Teachers)
            .Include(d => d.Courses)
            .OrderBy(d => d.Code)
            .ToListAsync();

        return View(departments);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateDepartment(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            TempData["ErrorMessage"] = "Mã khoa và Tên khoa không được để trống.";
            return RedirectToAction(nameof(Departments));
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        if (await _context.Departments.AnyAsync(d => d.Code == normalizedCode))
        {
            TempData["ErrorMessage"] = $"Mã khoa '{normalizedCode}' đã tồn tại.";
            return RedirectToAction(nameof(Departments));
        }

        _context.Departments.Add(new Department
        {
            Code = normalizedCode,
            Name = name.Trim()
        });
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã thêm khoa {name.Trim()}.";
        return RedirectToAction(nameof(Departments));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDepartment(int id)
    {
        var dept = await _context.Departments
            .Include(d => d.Students)
            .Include(d => d.Teachers)
            .Include(d => d.Courses)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (dept == null)
        {
            return NotFound();
        }

        if (dept.Students.Any() || dept.Teachers.Any() || dept.Courses.Any())
        {
            TempData["ErrorMessage"] = "Không thể xóa khoa đang có sinh viên, giảng viên hoặc môn học.";
            return RedirectToAction(nameof(Departments));
        }

        _context.Departments.Remove(dept);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã xóa khoa {dept.Name}.";
        return RedirectToAction(nameof(Departments));
    }

    #endregion

    #region Courses CRUD

    public async Task<IActionResult> Courses(string? search)
    {
        var query = _context.Courses
            .Include(c => c.Department)
            .Include(c => c.Teacher).ThenInclude(t => t.AppUser)
            .Include(c => c.Enrollments)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c =>
                c.CourseCode.ToLower().Contains(term) ||
                c.Name.ToLower().Contains(term) ||
                c.Semester.ToLower().Contains(term));
        }

        ViewBag.Search = search;
        var courses = await query.OrderBy(c => c.CourseCode).ToListAsync();
        return View(courses);
    }

    [HttpGet]
    public async Task<IActionResult> CreateCourse()
    {
        await PopulateCourseDropdownsAsync();
        return View("CourseForm", new CourseFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCourse(CourseFormViewModel model)
    {
        if (await _context.Courses.AnyAsync(c => c.CourseCode == model.CourseCode.Trim()))
        {
            ModelState.AddModelError(nameof(model.CourseCode), "Mã môn học đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateCourseDropdownsAsync(model.DepartmentId, model.TeacherId);
            return View("CourseForm", model);
        }

        var course = new Course
        {
            CourseCode = model.CourseCode.Trim().ToUpperInvariant(),
            Name = model.Name.Trim(),
            Credits = model.Credits,
            Semester = model.Semester.Trim(),
            MaxStudents = model.MaxStudents,
            DepartmentId = model.DepartmentId,
            TeacherId = model.TeacherId
        };

        _context.Courses.Add(course);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã thêm môn học {course.Name} ({course.CourseCode}).";
        return RedirectToAction(nameof(Courses));
    }

    [HttpGet]
    public async Task<IActionResult> EditCourse(int id)
    {
        var course = await _context.Courses.FindAsync(id);
        if (course == null)
        {
            return NotFound();
        }

        var model = new CourseFormViewModel
        {
            Id = course.Id,
            CourseCode = course.CourseCode,
            Name = course.Name,
            Credits = course.Credits,
            Semester = course.Semester,
            MaxStudents = course.MaxStudents,
            DepartmentId = course.DepartmentId,
            TeacherId = course.TeacherId
        };

        await PopulateCourseDropdownsAsync(course.DepartmentId, course.TeacherId);
        return View("CourseForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCourse(int id, CourseFormViewModel model)
    {
        var course = await _context.Courses.FindAsync(id);
        if (course == null)
        {
            return NotFound();
        }

        if (await _context.Courses.AnyAsync(c => c.CourseCode == model.CourseCode.Trim() && c.Id != id))
        {
            ModelState.AddModelError(nameof(model.CourseCode), "Mã môn học đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateCourseDropdownsAsync(model.DepartmentId, model.TeacherId);
            return View("CourseForm", model);
        }

        course.CourseCode = model.CourseCode.Trim().ToUpperInvariant();
        course.Name = model.Name.Trim();
        course.Credits = model.Credits;
        course.Semester = model.Semester.Trim();
        course.MaxStudents = model.MaxStudents;
        course.DepartmentId = model.DepartmentId;
        course.TeacherId = model.TeacherId;

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã cập nhật môn học {course.Name}.";
        return RedirectToAction(nameof(Courses));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCourse(int id)
    {
        var course = await _context.Courses.FindAsync(id);
        if (course == null)
        {
            return NotFound();
        }

        _context.Courses.Remove(course);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã xóa môn học {course.Name}.";
        return RedirectToAction(nameof(Courses));
    }

    #endregion

    #region Enrollments Management

    public async Task<IActionResult> Enrollments(int? courseId)
    {
        var query = _context.Enrollments
            .Include(e => e.Student).ThenInclude(s => s.AppUser)
            .Include(e => e.Course).ThenInclude(c => c.Teacher).ThenInclude(t => t.AppUser)
            .AsQueryable();

        if (courseId.HasValue)
        {
            query = query.Where(e => e.CourseId == courseId.Value);
        }

        ViewBag.CourseId = courseId;
        ViewBag.Courses = await GetCourseSelectListAsync(courseId);
        ViewBag.Students = await GetStudentSelectListAsync();

        var list = await query
            .OrderByDescending(e => e.EnrolledAt)
            .ToListAsync();

        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignEnrollment(AssignEnrollmentViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn đầy đủ sinh viên và môn học.";
            return RedirectToAction(nameof(Enrollments));
        }

        var exists = await _context.Enrollments
            .AnyAsync(e => e.StudentId == model.StudentId && e.CourseId == model.CourseId);

        if (exists)
        {
            TempData["ErrorMessage"] = "Sinh viên đã đăng ký môn học này rồi.";
            return RedirectToAction(nameof(Enrollments));
        }

        var course = await _context.Courses
            .Include(c => c.Enrollments)
            .FirstOrDefaultAsync(c => c.Id == model.CourseId);

        if (course == null)
        {
            return NotFound();
        }

        if (course.Enrollments.Count >= course.MaxStudents)
        {
            TempData["ErrorMessage"] = $"Môn học {course.Name} đã đủ sĩ số ({course.MaxStudents}).";
            return RedirectToAction(nameof(Enrollments));
        }

        _context.Enrollments.Add(new Enrollment
        {
            StudentId = model.StudentId,
            CourseId = model.CourseId,
            Status = EnrollmentStatus.Enrolled
        });
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã ghi danh sinh viên vào môn học thành công.";
        return RedirectToAction(nameof(Enrollments));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveEnrollment(int id)
    {
        var enrollment = await _context.Enrollments.FindAsync(id);
        if (enrollment == null)
        {
            return NotFound();
        }

        _context.Enrollments.Remove(enrollment);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã hủy đăng ký học phần.";
        return RedirectToAction(nameof(Enrollments));
    }

    #endregion

    #region Helpers

    private async Task ValidateUniqueUserFieldsAsync(string username, string email, int? excludeUserId)
    {
        var trimmedUsername = username.Trim();
        var trimmedEmail = email.Trim();

        if (await _context.Users.AnyAsync(u => u.Username == trimmedUsername && u.Id != excludeUserId))
        {
            ModelState.AddModelError(nameof(StudentFormViewModel.Username), "Tên đăng nhập đã được sử dụng.");
        }

        if (await _context.Users.AnyAsync(u => u.Email == trimmedEmail && u.Id != excludeUserId))
        {
            ModelState.AddModelError(nameof(StudentFormViewModel.Email), "Email đã được sử dụng.");
        }
    }

    private async Task<List<SelectListItem>> GetDepartmentSelectListAsync(int? selectedId = null)
    {
        return await _context.Departments
            .OrderBy(d => d.Name)
            .Select(d => new SelectListItem
            {
                Value = d.Id.ToString(),
                Text = $"{d.Code} - {d.Name}",
                Selected = selectedId.HasValue && d.Id == selectedId.Value
            })
            .ToListAsync();
    }

    private async Task PopulateCourseDropdownsAsync(int? selectedDepartmentId = null, int? selectedTeacherId = null)
    {
        ViewBag.Departments = await GetDepartmentSelectListAsync(selectedDepartmentId);
        ViewBag.Teachers = await _context.Teachers
            .Include(t => t.AppUser)
            .OrderBy(t => t.AppUser.FullName)
            .Select(t => new SelectListItem
            {
                Value = t.Id.ToString(),
                Text = $"{t.TeacherCode} - {t.AppUser.FullName}",
                Selected = selectedTeacherId.HasValue && t.Id == selectedTeacherId.Value
            })
            .ToListAsync();
    }

    private async Task<List<SelectListItem>> GetCourseSelectListAsync(int? selectedId = null)
    {
        return await _context.Courses
            .OrderBy(c => c.CourseCode)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = $"{c.CourseCode} - {c.Name}",
                Selected = selectedId.HasValue && c.Id == selectedId.Value
            })
            .ToListAsync();
    }

    private async Task<List<SelectListItem>> GetStudentSelectListAsync()
    {
        return await _context.Students
            .Include(s => s.AppUser)
            .OrderBy(s => s.StudentCode)
            .Select(s => new SelectListItem
            {
                Value = s.Id.ToString(),
                Text = $"{s.StudentCode} - {s.AppUser.FullName} ({s.ClassName})"
            })
            .ToListAsync();
    }

    #endregion
}
