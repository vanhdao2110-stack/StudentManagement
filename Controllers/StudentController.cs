using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentManagement.Data;
using StudentManagement.Helpers;
using StudentManagement.Models;
using StudentManagement.Models.ViewModels;

namespace StudentManagement.Controllers;

[Authorize(Roles = nameof(UserRole.Student))]
public class StudentController : Controller
{
    private readonly AppDbContext _context;

    public StudentController(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var student = await GetCurrentStudentAsync();
        if (student == null)
        {
            return Forbid();
        }

        var enrollments = await _context.Enrollments
            .Include(e => e.Course).ThenInclude(c => c.Teacher).ThenInclude(t => t.AppUser)
            .Include(e => e.Course).ThenInclude(c => c.Department)
            .Where(e => e.StudentId == student.Id)
            .OrderBy(e => e.Course.CourseCode)
            .ToListAsync();

        var graded = enrollments.Where(e => e.TotalScore.HasValue).ToList();
        var totalGradedCredits = graded.Sum(e => e.Course.Credits);

        double? gpa10 = null;
        double? gpa4 = null;
        if (totalGradedCredits > 0)
        {
            gpa10 = Math.Round(graded.Sum(e => e.TotalScore!.Value * e.Course.Credits) / totalGradedCredits, 2);
            gpa4 = Math.Round(graded.Sum(e => Enrollment.ToGpa4(e.LetterGrade) * e.Course.Credits) / totalGradedCredits, 2);
        }

        var completedCredits = graded
            .Where(e => e.LetterGrade != "F")
            .Sum(e => e.Course.Credits);

        var vm = new StudentDashboardViewModel
        {
            Student = student,
            EnrolledCoursesCount = enrollments.Count,
            CompletedCredits = completedCredits,
            Gpa10 = gpa10,
            Gpa4 = gpa4,
            Enrollments = enrollments
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> ExportTranscriptCsv()
    {
        var student = await GetCurrentStudentAsync();
        if (student == null)
        {
            return Forbid();
        }

        var enrollments = await _context.Enrollments
            .Include(e => e.Course).ThenInclude(c => c.Teacher).ThenInclude(t => t.AppUser)
            .Where(e => e.StudentId == student.Id)
            .OrderBy(e => e.Course.CourseCode)
            .ToListAsync();

        var rows = new List<string?[]>
        {
            new[] { "StudentCode", "StudentName", "CourseCode", "CourseName", "Credits", "Semester", "Teacher", "MidtermScore", "FinalScore", "TotalScore", "LetterGrade" }
        };

        foreach (var e in enrollments)
        {
            rows.Add(new string?[]
            {
                student.StudentCode,
                student.AppUser.FullName,
                e.Course.CourseCode,
                e.Course.Name,
                e.Course.Credits.ToString(),
                e.Course.Semester,
                e.Course.Teacher.AppUser.FullName,
                e.MidtermScore?.ToString("0.0"),
                e.FinalScore?.ToString("0.0"),
                e.TotalScore?.ToString("0.00"),
                e.LetterGrade
            });
        }

        var bytes = CsvHelper.BuildCsvBytes(rows);
        return File(bytes, "text/csv; charset=utf-8", $"btec_transcript_{student.StudentCode}.csv");
    }

    [HttpGet]
    public async Task<IActionResult> RegisterCourses(string? search)
    {
        var student = await GetCurrentStudentAsync();
        if (student == null)
        {
            return Forbid();
        }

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
                c.Name.ToLower().Contains(term));
        }

        var courses = await query.OrderBy(c => c.CourseCode).ToListAsync();
        var myEnrollments = await _context.Enrollments
            .Where(e => e.StudentId == student.Id)
            .ToDictionaryAsync(e => e.CourseId);

        ViewBag.Search = search;

        var items = courses.Select(c =>
        {
            myEnrollments.TryGetValue(c.Id, out var myEnrollment);
            return new CourseCatalogItemViewModel
            {
                Course = c,
                CurrentEnrolledCount = c.Enrollments.Count,
                IsAlreadyEnrolled = myEnrollment != null,
                EnrollmentId = myEnrollment?.Id,
                CanDrop = myEnrollment != null && !myEnrollment.MidtermScore.HasValue && !myEnrollment.FinalScore.HasValue
            };
        }).ToList();

        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int courseId)
    {
        var student = await GetCurrentStudentAsync();
        if (student == null)
        {
            return Forbid();
        }

        var course = await _context.Courses
            .Include(c => c.Enrollments)
            .FirstOrDefaultAsync(c => c.Id == courseId);

        if (course == null)
        {
            return NotFound();
        }

        if (course.Enrollments.Any(e => e.StudentId == student.Id))
        {
            TempData["ErrorMessage"] = $"Bạn đã đăng ký môn {course.Name} rồi.";
            return RedirectToAction(nameof(RegisterCourses));
        }

        if (course.Enrollments.Count >= course.MaxStudents)
        {
            TempData["ErrorMessage"] = $"Môn {course.Name} đã đủ sĩ số tối đa.";
            return RedirectToAction(nameof(RegisterCourses));
        }

        _context.Enrollments.Add(new Enrollment
        {
            StudentId = student.Id,
            CourseId = course.Id,
            Status = EnrollmentStatus.Enrolled
        });
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đăng ký thành công môn {course.Name}.";
        return RedirectToAction(nameof(RegisterCourses));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Drop(int enrollmentId)
    {
        var student = await GetCurrentStudentAsync();
        if (student == null)
        {
            return Forbid();
        }

        var enrollment = await _context.Enrollments
            .Include(e => e.Course)
            .FirstOrDefaultAsync(e => e.Id == enrollmentId);

        if (enrollment == null)
        {
            return NotFound();
        }

        if (enrollment.StudentId != student.Id)
        {
            return Forbid();
        }

        if (enrollment.MidtermScore.HasValue || enrollment.FinalScore.HasValue)
        {
            TempData["ErrorMessage"] = "Không thể hủy môn học đã có điểm.";
            return RedirectToAction(nameof(RegisterCourses));
        }

        _context.Enrollments.Remove(enrollment);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã hủy đăng ký môn {enrollment.Course.Name}.";
        return RedirectToAction(nameof(RegisterCourses));
    }

    private async Task<Student?> GetCurrentStudentAsync()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(claim, out var userId))
        {
            return null;
        }

        return await _context.Students
            .Include(s => s.AppUser)
            .Include(s => s.Department)
            .FirstOrDefaultAsync(s => s.AppUserId == userId);
    }
}
