using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentManagement.Data;
using StudentManagement.Helpers;
using StudentManagement.Models;
using StudentManagement.Models.ViewModels;

namespace StudentManagement.Controllers;

[Authorize(Roles = nameof(UserRole.Teacher))]
public class TeacherController : Controller
{
    private readonly AppDbContext _context;

    public TeacherController(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var teacher = await GetCurrentTeacherAsync();
        if (teacher == null)
        {
            return Forbid();
        }

        var courses = await _context.Courses
            .Include(c => c.Department)
            .Include(c => c.Enrollments)
            .Where(c => c.TeacherId == teacher.Id)
            .OrderBy(c => c.CourseCode)
            .ToListAsync();

        var vm = new TeacherDashboardViewModel
        {
            Teacher = teacher,
            Courses = courses.Select(c => new TeacherCourseSummary
            {
                Course = c,
                EnrolledCount = c.Enrollments.Count,
                GradedCount = c.Enrollments.Count(e => e.TotalScore.HasValue)
            }).ToList()
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> CourseGrades(int id)
    {
        var teacher = await GetCurrentTeacherAsync();
        if (teacher == null)
        {
            return Forbid();
        }

        var course = await _context.Courses
            .Include(c => c.Department)
            .Include(c => c.Enrollments)
                .ThenInclude(e => e.Student)
                    .ThenInclude(s => s.AppUser)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (course == null)
        {
            return NotFound();
        }

        // Enforce course ownership so teachers can only access their assigned courses
        if (course.TeacherId != teacher.Id)
        {
            return Forbid();
        }

        var vm = new CourseGradesViewModel
        {
            Course = course,
            Items = course.Enrollments
                .OrderBy(e => e.Student.StudentCode)
                .Select(e => new GradeInputItem
                {
                    EnrollmentId = e.Id,
                    StudentCode = e.Student.StudentCode,
                    StudentName = e.Student.AppUser.FullName,
                    ClassName = e.Student.ClassName,
                    MidtermScore = e.MidtermScore,
                    FinalScore = e.FinalScore,
                    TotalScore = e.TotalScore,
                    LetterGrade = e.LetterGrade,
                    Status = e.Status
                })
                .ToList()
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveGrades(int courseId, List<GradeInputItem> items)
    {
        var teacher = await GetCurrentTeacherAsync();
        if (teacher == null)
        {
            return Forbid();
        }

        var course = await _context.Courses
            .Include(c => c.Department)
            .Include(c => c.Enrollments)
                .ThenInclude(e => e.Student)
                    .ThenInclude(s => s.AppUser)
            .FirstOrDefaultAsync(c => c.Id == courseId);

        if (course == null)
        {
            return NotFound();
        }

        if (course.TeacherId != teacher.Id)
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Điểm phải nằm trong khoảng từ 0 đến 10.";
            return RedirectToAction(nameof(CourseGrades), new { id = courseId });
        }

        var enrollmentMap = course.Enrollments.ToDictionary(e => e.Id);
        foreach (var item in items)
        {
            if (!enrollmentMap.TryGetValue(item.EnrollmentId, out var enrollment))
            {
                continue;
            }

            enrollment.MidtermScore = item.MidtermScore.HasValue ? Math.Round(item.MidtermScore.Value, 2) : null;
            enrollment.FinalScore = item.FinalScore.HasValue ? Math.Round(item.FinalScore.Value, 2) : null;
            enrollment.RecalculateGrade();
        }

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã lưu bảng điểm môn {course.Name}.";
        return RedirectToAction(nameof(CourseGrades), new { id = courseId });
    }

    [HttpGet]
    public async Task<IActionResult> ExportCourseGradesCsv(int id)
    {
        var teacher = await GetCurrentTeacherAsync();
        if (teacher == null)
        {
            return Forbid();
        }

        var course = await _context.Courses
            .Include(c => c.Enrollments)
                .ThenInclude(e => e.Student)
                    .ThenInclude(s => s.AppUser)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (course == null)
        {
            return NotFound();
        }

        if (course.TeacherId != teacher.Id)
        {
            return Forbid();
        }

        var rows = new List<string?[]>
        {
            new[] { "CourseCode", "CourseName", "StudentCode", "StudentName", "ClassName", "MidtermScore", "FinalScore", "TotalScore", "LetterGrade" }
        };

        foreach (var e in course.Enrollments.OrderBy(x => x.Student.StudentCode))
        {
            rows.Add(new string?[]
            {
                course.CourseCode,
                course.Name,
                e.Student.StudentCode,
                e.Student.AppUser.FullName,
                e.Student.ClassName,
                e.MidtermScore?.ToString("0.0"),
                e.FinalScore?.ToString("0.0"),
                e.TotalScore?.ToString("0.00"),
                e.LetterGrade
            });
        }

        var bytes = CsvHelper.BuildCsvBytes(rows);
        return File(bytes, "text/csv; charset=utf-8", $"btec_grades_{course.CourseCode}_{DateTime.Now:yyyyMMdd}.csv");
    }

    private async Task<Teacher?> GetCurrentTeacherAsync()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(claim, out var userId))
        {
            return null;
        }

        return await _context.Teachers
            .Include(t => t.AppUser)
            .Include(t => t.Department)
            .FirstOrDefaultAsync(t => t.AppUserId == userId);
    }
}
