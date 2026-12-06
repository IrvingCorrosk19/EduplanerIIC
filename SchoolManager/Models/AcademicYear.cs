using System;
using System.Collections.Generic;

namespace SchoolManager.Models;

public partial class AcademicYear
{
    public Guid Id { get; set; }

    public Guid SchoolId { get; set; }

    public string Name { get; set; } = null!; // Ej: "2024-2025"

    public string? Description { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public bool IsActive { get; set; }

    /// <summary>
    /// Marca de cierre operativo. Un año cerrado no admite matrículas nuevas.
    /// Cerrar o activar no mueve estudiantes ni reescribe notas o asistencia.
    /// </summary>
    public DateTime? ClosedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public Guid? CreatedBy { get; set; }

    public Guid? UpdatedBy { get; set; }

    public virtual School School { get; set; } = null!;

    public virtual ICollection<Trimester> Trimesters { get; set; } = new List<Trimester>();

    public virtual ICollection<StudentAssignment> StudentAssignments { get; set; } = new List<StudentAssignment>();

    public virtual ICollection<StudentActivityScore> StudentActivityScores { get; set; } = new List<StudentActivityScore>();

    public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();

    public virtual User? CreatedByUser { get; set; }

    public virtual User? UpdatedByUser { get; set; }
}

