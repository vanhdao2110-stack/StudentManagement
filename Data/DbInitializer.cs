using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentManagement.Models;

namespace StudentManagement.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();

        await context.Database.EnsureCreatedAsync();

        if (await context.Users.AnyAsync())
        {
            return;
        }

        // 1. Departments
        var deptCNTT = new Department { Code = "CNTT", Name = "Công nghệ thông tin" };
        var deptKT = new Department { Code = "KT", Name = "Kinh tế - Quản trị" };
        var deptNN = new Department { Code = "NN", Name = "Ngoại ngữ" };
        context.Departments.AddRange(deptCNTT, deptKT, deptNN);
        await context.SaveChangesAsync();

        // 2. Admin User
        var adminUser = new AppUser
        {
            Username = "admin",
            FullName = "Quản trị viên Hệ thống",
            Email = "admin@university.edu.vn",
            Role = UserRole.Admin,
            IsActive = true
        };
        adminUser.PasswordHash = hasher.HashPassword(adminUser, "Admin@123");
        context.Users.Add(adminUser);

        // 3. Teachers
        var teacherUser1 = new AppUser
        {
            Username = "gv001",
            FullName = "TS. Nguyễn Văn Hùng",
            Email = "hung.nv@university.edu.vn",
            Role = UserRole.Teacher,
            IsActive = true
        };
        teacherUser1.PasswordHash = hasher.HashPassword(teacherUser1, "Teacher@123");

        var teacherUser2 = new AppUser
        {
            Username = "gv002",
            FullName = "ThS. Trần Thị Lan",
            Email = "lan.tt@university.edu.vn",
            Role = UserRole.Teacher,
            IsActive = true
        };
        teacherUser2.PasswordHash = hasher.HashPassword(teacherUser2, "Teacher@123");

        context.Users.AddRange(teacherUser1, teacherUser2);
        await context.SaveChangesAsync();

        var teacher1 = new Teacher
        {
            TeacherCode = "GV001",
            Degree = "Tiến sĩ",
            Phone = "0901234567",
            AppUserId = teacherUser1.Id,
            DepartmentId = deptCNTT.Id
        };
        var teacher2 = new Teacher
        {
            TeacherCode = "GV002",
            Degree = "Thạc sĩ",
            Phone = "0902345678",
            AppUserId = teacherUser2.Id,
            DepartmentId = deptKT.Id
        };
        context.Teachers.AddRange(teacher1, teacher2);

        // 4. Students
        var studentSpecs = new[]
        {
            ("sv001", "SV2026001", "Lê Minh Tuấn", "tuan.lm@student.edu.vn", "CNTT-K20A", deptCNTT.Id, new DateTime(2005, 3, 15), "0911111111", "Hà Nội"),
            ("sv002", "SV2026002", "Phạm Thu Hà", "ha.pt@student.edu.vn", "CNTT-K20A", deptCNTT.Id, new DateTime(2005, 7, 22), "0912222222", "Hải Phòng"),
            ("sv003", "SV2026003", "Hoàng Gia Bảo", "bao.hg@student.edu.vn", "KT-K20B", deptKT.Id, new DateTime(2005, 11, 8), "0913333333", "Đà Nẵng"),
            ("sv004", "SV2026004", "Đỗ Ngọc Anh", "anh.dn@student.edu.vn", "NN-K20A", deptNN.Id, new DateTime(2005, 5, 19), "0914444444", "TP. Hồ Chí Minh")
        };

        var students = new List<Student>();
        foreach (var spec in studentSpecs)
        {
            var u = new AppUser
            {
                Username = spec.Item1,
                FullName = spec.Item3,
                Email = spec.Item4,
                Role = UserRole.Student,
                IsActive = true
            };
            u.PasswordHash = hasher.HashPassword(u, "Student@123");
            context.Users.Add(u);
            await context.SaveChangesAsync();

            var s = new Student
            {
                StudentCode = spec.Item2,
                ClassName = spec.Item5,
                DepartmentId = spec.Item6,
                DateOfBirth = spec.Item7,
                Phone = spec.Item8,
                Address = spec.Item9,
                AppUserId = u.Id
            };
            students.Add(s);
        }
        context.Students.AddRange(students);
        await context.SaveChangesAsync();

        // 5. Courses
        var c1 = new Course
        {
            CourseCode = "IT101",
            Name = "Lập trình Web với ASP.NET Core",
            Credits = 3,
            Semester = "HK1 2026-2027",
            MaxStudents = 45,
            DepartmentId = deptCNTT.Id,
            TeacherId = teacher1.Id
        };
        var c2 = new Course
        {
            CourseCode = "IT202",
            Name = "Cơ sở dữ liệu và SQL",
            Credits = 3,
            Semester = "HK1 2026-2027",
            MaxStudents = 40,
            DepartmentId = deptCNTT.Id,
            TeacherId = teacher1.Id
        };
        var c3 = new Course
        {
            CourseCode = "EC105",
            Name = "Quản trị học đại cương",
            Credits = 2,
            Semester = "HK1 2026-2027",
            MaxStudents = 60,
            DepartmentId = deptKT.Id,
            TeacherId = teacher2.Id
        };
        var c4 = new Course
        {
            CourseCode = "EN101",
            Name = "Tiếng Anh chuyên ngành CNTT",
            Credits = 3,
            Semester = "HK1 2026-2027",
            MaxStudents = 35,
            DepartmentId = deptNN.Id,
            TeacherId = teacher2.Id
        };
        context.Courses.AddRange(c1, c2, c3, c4);
        await context.SaveChangesAsync();

        // 6. Sample Enrollments
        var enrollments = new List<Enrollment>
        {
            CreateEnrollment(students[0].Id, c1.Id, 8.5, 9.0),
            CreateEnrollment(students[0].Id, c2.Id, 7.5, 8.0),
            CreateEnrollment(students[0].Id, c3.Id, null, null),
            CreateEnrollment(students[1].Id, c1.Id, 9.0, 9.5),
            CreateEnrollment(students[1].Id, c2.Id, 8.0, null),
            CreateEnrollment(students[2].Id, c3.Id, 7.0, 7.5),
            CreateEnrollment(students[2].Id, c1.Id, null, null),
            CreateEnrollment(students[3].Id, c4.Id, 8.0, 8.5)
        };
        context.Enrollments.AddRange(enrollments);
        await context.SaveChangesAsync();
    }

    private static Enrollment CreateEnrollment(int studentId, int courseId, double? midterm, double? final)
    {
        var e = new Enrollment
        {
            StudentId = studentId,
            CourseId = courseId,
            MidtermScore = midterm,
            FinalScore = final
        };
        e.RecalculateGrade();
        return e;
    }
}
