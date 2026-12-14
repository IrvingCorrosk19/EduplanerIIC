using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SchoolManager.Models;
using SchoolManager.Dtos;
using SchoolManager.Interfaces;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;

namespace SchoolManager.Services
{
    public class StudentService : IStudentService
    {
        private readonly SchoolDbContext _context;
        private readonly ICurrentUserService _currentUserService;
        private readonly IAcademicYearService _academicYearService;

        public StudentService(
            SchoolDbContext context,
            ICurrentUserService currentUserService,
            IAcademicYearService academicYearService)
        {
            _context = context;
            _currentUserService = currentUserService;
            _academicYearService = academicYearService;
        }

        public async Task<List<Student>> GetAllAsync() =>
            await _context.Students.ToListAsync();

        public async Task<Student?> GetByIdAsync(Guid id) =>
            await _context.Students.FindAsync(id);

        public async Task CreateAsync(Student student)
        {
            _context.Students.Add(student);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Student student)
        {
            _context.Students.Update(student);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var student = await _context.Students.FindAsync(id);
            if (student != null)
            {
                _context.Students.Remove(student);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<List<Student>> GetByGroupAsync(string groupName) =>
            await _context.Students
                .Where(s => s.GroupName == groupName)
                .ToListAsync();

        public async Task<IEnumerable<StudentBasicDto>> GetByGroupAndGradeAsync(Guid groupId, Guid gradeId)
        {
            var yearId = await GetOperationalYearIdAsync();
            var scoped = _context.StudentAssignments.ActiveInYear(yearId);
            var result = await (from sa in scoped
                                join student in _context.Users on sa.StudentId equals student.Id
                                join grade in _context.GradeLevels on sa.GradeId equals grade.Id
                                join grupo in _context.Groups on sa.GroupId equals grupo.Id
                                where (student.Role == "estudiante" || student.Role == "student" || student.Role == "alumno")
                                      && sa.GroupId == groupId
                                      && sa.GradeId == gradeId
                                orderby student.LastName, student.Name
                                select new StudentBasicDto
                                {
                                    StudentId = student.Id,
                                    FullName = $"{student.LastName}, {student.Name}",  // Apellido, Nombre
                                    GradeName = grade.Name,
                                    GroupName = grupo.Name,
                                    DocumentId = student.DocumentId ?? "",
                                    IsInclusive = student.Inclusivo == true
                                }).ToListAsync();

            return result;
        }

        public async Task<IEnumerable<StudentBasicDto>> GetBySubjectGroupAndGradeAsync(Guid subjectId, Guid groupId, Guid gradeId)
        {
            // Misma lógica que GetByGroupAndGradeAsync, pero solo si existe al menos una asignación de
            // la materia a ese grupo/grado. Se usa EXISTS en lugar de JOIN a subject_assignments: varias
            // filas (p. ej. distinto area_id) duplicaban cada estudiante en el resultado.
            var yearId = await GetOperationalYearIdAsync();
            var scoped = _context.StudentAssignments.ActiveInYear(yearId);
            var result = await (from sa in scoped
                                join student in _context.Users on sa.StudentId equals student.Id
                                join grade in _context.GradeLevels on sa.GradeId equals grade.Id
                                join grupo in _context.Groups on sa.GroupId equals grupo.Id
                                where (student.Role == "estudiante" || student.Role == "student" || student.Role == "alumno")
                                      && sa.GroupId == groupId
                                      && sa.GradeId == gradeId
                                      && _context.SubjectAssignments.Any(suj =>
                                          suj.SubjectId == subjectId
                                          && suj.GroupId == groupId
                                          && suj.GradeLevelId == gradeId)
                                orderby student.LastName, student.Name
                                select new StudentBasicDto
                                {
                                    StudentId = student.Id,
                                    FullName = $"{student.LastName}, {student.Name}",  // Apellido, Nombre
                                    GradeName = grade.Name,
                                    GroupName = grupo.Name,
                                    DocumentId = student.DocumentId ?? "",
                                    IsInclusive = student.Inclusivo == true
                                }).ToListAsync();

            return result;
        }

        public async Task<IEnumerable<StudentBasicDto>> GetBySubjectGroupAndGradeOnDateAsync(
            Guid subjectId, Guid groupId, Guid gradeId, DateOnly rosterDate)
        {
            var yearId = await GetOperationalYearIdAsync();
            var hasSubject = await _context.SubjectAssignments.AnyAsync(suj =>
                suj.SubjectId == subjectId && suj.GroupId == groupId && suj.GradeLevelId == gradeId);
            if (!hasSubject)
                return Array.Empty<StudentBasicDto>();

            var assignments = await _context.StudentAssignments.AsNoTracking()
                .Where(sa => sa.GradeId == gradeId
                    && (yearId == null || sa.AcademicYearId == yearId || sa.AcademicYearId == null))
                .Select(sa => new { sa.StudentId, sa.GroupId, sa.EndDate })
                .ToListAsync();

            var visibleIds = new HashSet<Guid>();
            foreach (var studentRows in assignments.GroupBy(sa => sa.StudentId))
            {
                var ordered = studentRows.OrderBy(sa => sa.EndDate ?? DateTime.MaxValue).ToList();
                DateOnly? previous = null;
                foreach (var sa in ordered)
                {
                    DateOnly? end = sa.EndDate.HasValue ? DateOnly.FromDateTime(sa.EndDate.Value) : null;
                    if (sa.GroupId == groupId && EnrollmentWindow.Contains(previous, end, rosterDate))
                        visibleIds.Add(sa.StudentId);
                    if (end.HasValue)
                        previous = end;
                }
            }

            var visible = visibleIds.ToList();
            var gradeName = await _context.GradeLevels.AsNoTracking()
                .Where(g => g.Id == gradeId).Select(g => g.Name).FirstOrDefaultAsync() ?? "";
            var groupName = await _context.Groups.AsNoTracking()
                .Where(g => g.Id == groupId).Select(g => g.Name).FirstOrDefaultAsync() ?? "";
            var students = await _context.Users.AsNoTracking()
                .Where(student => visible.Contains(student.Id)
                    && (student.Role == "estudiante" || student.Role == "student" || student.Role == "alumno"))
                .OrderBy(student => student.LastName).ThenBy(student => student.Name)
                .Select(student => new StudentBasicDto
                {
                    StudentId = student.Id,
                    FullName = student.LastName + ", " + student.Name,
                    GradeName = gradeName,
                    GroupName = groupName,
                    DocumentId = student.DocumentId ?? "",
                    IsInclusive = student.Inclusivo == true
                }).ToListAsync();
            return students;
        }

        private async Task<Guid?> GetOperationalYearIdAsync()
        {
            var school = await _currentUserService.GetCurrentUserSchoolAsync();
            if (school == null)
                return null;
            var year = await _academicYearService.GetActiveAcademicYearAsync(school.Id);
            return year?.Id;
        }
    }
}
