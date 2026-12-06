using Microsoft.EntityFrameworkCore;

using SchoolManager.Dtos;
using SchoolManager.Models;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SchoolManager.Services.Implementations
{
    public class StudentAssignmentService : IStudentAssignmentService
    {
        private readonly SchoolDbContext _context;
        private readonly ICurrentUserService _currentUserService;
        private readonly IAcademicYearService _academicYearService;
        private readonly IEnrollmentPlacementService _enrollmentPlacementService;

        public StudentAssignmentService(
            SchoolDbContext context,
            ICurrentUserService currentUserService,
            IAcademicYearService academicYearService,
            IEnrollmentPlacementService enrollmentPlacementService)
        {
            _context = context;
            _currentUserService = currentUserService;
            _academicYearService = academicYearService;
            _enrollmentPlacementService = enrollmentPlacementService;
        }
        public async Task InsertAsync(StudentAssignment assignment)
        {
            if (assignment == null)
                throw new ArgumentNullException(nameof(assignment), "La asignación no puede ser null.");

            var result = await PlaceViaEnrollmentAsync(assignment.StudentId, assignment.GradeId, assignment.GroupId, assignment.ShiftId, assignment.AcademicYearId);
            if (!result.Success)
                throw new InvalidOperationException(result.Message);
        }


        public async Task<bool> ExistsAsync(Guid studentId, Guid gradeId, Guid groupId)
        {
            if (studentId == Guid.Empty || gradeId == Guid.Empty || groupId == Guid.Empty)
                return false;

            // Verificar solo asignaciones activas
            return await _context.StudentAssignments.AnyAsync(sa =>
                sa.StudentId == studentId &&
                sa.GradeId == gradeId &&
                sa.GroupId == groupId &&
                sa.IsActive);
        }


        public async Task<List<StudentAssignment>> GetAssignmentsByStudentIdAsync(Guid studentId, bool activeOnly = true)
        {
            var query = _context.StudentAssignments
                .Where(sa => sa.StudentId == studentId);
            
            // Por defecto, solo obtener asignaciones activas (para uso normal)
            // Si activeOnly = false, obtener todas incluyendo historial
            if (activeOnly)
            {
                query = query.Where(sa => sa.IsActive);
            }
            
            return await query
                .Select(sa => new StudentAssignment
                {
                    Id = sa.Id,
                    StudentId = sa.StudentId,
                    GradeId = sa.GradeId,
                    GroupId = sa.GroupId,
                    ShiftId = sa.ShiftId,
                    IsActive = sa.IsActive,
                    EndDate = sa.EndDate,
                    CreatedAt = sa.CreatedAt,
                    AcademicYearId = sa.AcademicYearId
                })
                .OrderByDescending(sa => sa.CreatedAt) // Más recientes primero
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<Dictionary<Guid, List<StudentAssignment>>> GetActiveAssignmentsForCurrentSchoolAsync()
        {
            var currentUser = await _currentUserService.GetCurrentUserAsync();
            if (currentUser?.SchoolId == null)
                return new Dictionary<Guid, List<StudentAssignment>>();

            var schoolId = currentUser.SchoolId.Value;

            // JOIN por escuela: el planificador usa ix_users_school_id_lower_role + ix_student_assignments_active_student_created_at
            // (evita WHERE student_id IN (~1800 valores) que encarece parseo y plan).
            var rows = await (
                from sa in _context.StudentAssignments.AsNoTracking()
                join u in _context.Users.AsNoTracking() on sa.StudentId equals u.Id
                where sa.IsActive
                    && u.SchoolId == schoolId
                    && (u.Role.ToLower() == "student" || u.Role.ToLower() == "estudiante")
                orderby sa.StudentId, sa.CreatedAt descending
                select new StudentAssignment
                {
                    Id = sa.Id,
                    StudentId = sa.StudentId,
                    GradeId = sa.GradeId,
                    GroupId = sa.GroupId,
                    ShiftId = sa.ShiftId,
                    IsActive = sa.IsActive,
                    EndDate = sa.EndDate,
                    CreatedAt = sa.CreatedAt
                }).ToListAsync();

            return rows
                .GroupBy(sa => sa.StudentId)
                .ToDictionary(g => g.Key, g => g.ToList());
        }

        public async Task AssignAsync(Guid studentId, List<(Guid SubjectId, Guid GradeId, Guid GroupId)> assignments)
        {
            foreach (var item in assignments)
            {
                var result = await PlaceViaEnrollmentAsync(studentId, item.GradeId, item.GroupId, null, null);
                if (!result.Success && !result.DuplicateRejected)
                    throw new InvalidOperationException(result.Message);
            }
        }

        public async Task RemoveAssignmentsAsync(Guid studentId, Guid? academicYearId = null)
        {
            // Inactivar solo el año indicado (o el año operativo) para no borrar historial de otros ciclos.
            var query = _context.StudentAssignments
                .Where(a => a.StudentId == studentId && a.IsActive);
            if (academicYearId.HasValue)
            {
                query = query.Where(a => a.AcademicYearId == academicYearId);
            }
            else
            {
                var student = await _context.Users.FindAsync(studentId);
                if (student?.SchoolId.HasValue == true)
                {
                    var activeYear = await _academicYearService.GetActiveAcademicYearAsync(student.SchoolId.Value);
                    if (activeYear != null)
                        query = query.Where(a => a.AcademicYearId == activeYear.Id);
                }
            }

            var activeAssignments = await query.ToListAsync();

            if (activeAssignments.Any())
            {
                foreach (var assignment in activeAssignments)
                {
                    assignment.IsActive = false;
                    assignment.EndDate = DateTime.UtcNow;
                }

                _context.StudentAssignments.UpdateRange(activeAssignments);
                await _context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// Elimina permanentemente las asignaciones (usar solo cuando sea necesario limpiar datos)
        /// </summary>
        [Obsolete("Usar RemoveAssignmentsAsync que preserva historial. Este método elimina datos permanentemente.")]
        public async Task DeleteAssignmentsPermanentlyAsync(Guid studentId)
        {
            var assignments = await _context.StudentAssignments
                .Where(a => a.StudentId == studentId)
                .ToListAsync();

            _context.StudentAssignments.RemoveRange(assignments);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> AssignStudentAsync(Guid studentId, Guid subjectId, Guid gradeId, Guid groupId)
        {
            var result = await PlaceViaEnrollmentAsync(studentId, gradeId, groupId, null, null);
            return result.Success;
        }

        private async Task<EnrollmentPlacementResult> PlaceViaEnrollmentAsync(
            Guid studentId,
            Guid gradeId,
            Guid groupId,
            Guid? shiftId,
            Guid? academicYearId)
        {
            var student = await _context.Users.FindAsync(studentId);
            if (student?.SchoolId == null)
                return EnrollmentPlacementResult.Fail("El estudiante no tiene colegio asignado.");

            var yearId = academicYearId;
            if (!yearId.HasValue)
            {
                var active = await _academicYearService.GetActiveAcademicYearAsync(student.SchoolId.Value);
                yearId = active?.Id;
            }
            if (!yearId.HasValue)
                return EnrollmentPlacementResult.Fail("No hay un año lectivo operativo para registrar la asignación.");

            if (!shiftId.HasValue)
            {
                var group = await _context.Groups.FindAsync(groupId);
                shiftId = group?.ShiftId;
            }

            var hasActiveInYear = await _context.StudentAssignments.AnyAsync(sa =>
                sa.StudentId == studentId && sa.IsActive && sa.AcademicYearId == yearId);

            var operation = hasActiveInYear
                ? EnrollmentOperation.ChangePlacement
                : EnrollmentOperation.NewIntake;

            return await _enrollmentPlacementService.PlaceAsync(new EnrollmentPlacementRequest
            {
                SchoolId = student.SchoolId.Value,
                StudentId = studentId,
                AcademicYearId = yearId.Value,
                GradeId = gradeId,
                GroupId = groupId,
                ShiftId = shiftId,
                Operation = operation
            });
        }

        public async Task BulkAssignFromFileAsync(List<(string StudentEmail, string SubjectCode, string GradeName, string GroupName)> rows)
        {
            foreach (var row in rows)
            {
                var student = await _context.Users.FirstOrDefaultAsync(u => u.Email == row.StudentEmail);
                var subject = await _context.Subjects.FirstOrDefaultAsync(s => s.Code == row.SubjectCode);
                var grade = await _context.GradeLevels.FirstOrDefaultAsync(g => g.Name == row.GradeName);
                var group = await _context.Groups.FirstOrDefaultAsync(g => g.Name == row.GroupName && g.Grade == row.GradeName);

                if (student == null || subject == null || grade == null || group == null)
                {
                    // puedes loggear error con detalles aquí
                    continue;
                }

                bool alreadyExists = await _context.StudentAssignments.AnyAsync(sa =>
                    sa.StudentId == student.Id &&
                    sa.GradeId == grade.Id &&
                    sa.GroupId == group.Id &&
                    sa.IsActive);

                if (!alreadyExists)
                {
                    await PlaceViaEnrollmentAsync(student.Id, grade.Id, group.Id, group.ShiftId, null);
                }
            }
        }

    }
}
