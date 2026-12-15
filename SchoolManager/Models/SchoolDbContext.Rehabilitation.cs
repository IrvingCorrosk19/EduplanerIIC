using Microsoft.EntityFrameworkCore;

namespace SchoolManager.Models;

public partial class SchoolDbContext
{
    public virtual DbSet<RehabilitationPolicy> RehabilitationPolicies { get; set; }
    public virtual DbSet<RehabilitationCase> RehabilitationCases { get; set; }
    public virtual DbSet<RehabilitationSubjectLine> RehabilitationSubjectLines { get; set; }
    public virtual DbSet<RehabilitationAttempt> RehabilitationAttempts { get; set; }
    public virtual DbSet<RehabilitationCorrection> RehabilitationCorrections { get; set; }
    public virtual DbSet<RehabilitationAudit> RehabilitationAudits { get; set; }
    public virtual DbSet<TrimesterOfficialValidation> TrimesterOfficialValidations { get; set; }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RehabilitationPolicy>(entity =>
        {
            entity.ToTable("rehabilitation_policies");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.SchoolId).HasColumnName("school_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.Version).HasColumnName("version");
            entity.Property(e => e.Status).HasMaxLength(20).HasColumnName("status");
            entity.Property(e => e.EligibleCounts).HasMaxLength(80).HasColumnName("eligible_counts");
            entity.Property(e => e.OutOfRangeOutcome).HasMaxLength(40).HasColumnName("out_of_range_outcome");
            entity.Property(e => e.AllGrades).HasColumnName("all_grades");
            entity.Property(e => e.GradeNames).HasMaxLength(400).HasColumnName("grade_names");
            entity.Property(e => e.AllShifts).HasColumnName("all_shifts");
            entity.Property(e => e.ShiftNames).HasMaxLength(400).HasColumnName("shift_names");
            entity.Property(e => e.AttemptsPerSubject).HasColumnName("attempts_per_subject");
            entity.Property(e => e.AttemptWindowsJson).HasColumnName("attempt_windows_json");
            entity.Property(e => e.PartialMode).HasMaxLength(40).HasColumnName("partial_mode");
            entity.Property(e => e.MaxPendingToPromote).HasColumnName("max_pending_to_promote");
            entity.Property(e => e.CarryPending).HasColumnName("carry_pending");
            entity.Property(e => e.PassingGrade).HasColumnType("numeric(4,1)").HasColumnName("passing_grade");
            entity.Property(e => e.OfficialMode).HasMaxLength(40).HasColumnName("official_mode");
            entity.Property(e => e.PublishedCap).HasColumnType("numeric(4,1)").HasColumnName("published_cap");
            entity.Property(e => e.AnnualBasis).HasMaxLength(40).HasColumnName("annual_basis");
            entity.Property(e => e.MissingRecordOutcome).HasMaxLength(40).HasColumnName("missing_record_outcome");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");
            entity.Property(e => e.ActivatedAt).HasColumnName("activated_at");
            entity.Property(e => e.ActivatedBy).HasColumnName("activated_by");
            entity.HasIndex(e => new { e.SchoolId, e.AcademicYearId, e.Version }).IsUnique();
            entity.HasOne(e => e.School).WithMany().HasForeignKey(e => e.SchoolId);
            entity.HasOne(e => e.AcademicYear).WithMany().HasForeignKey(e => e.AcademicYearId);
        });

        modelBuilder.Entity<RehabilitationCase>(entity =>
        {
            entity.ToTable("rehabilitation_cases");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.SchoolId).HasColumnName("school_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.StudentId).HasColumnName("student_id");
            entity.Property(e => e.PolicyId).HasColumnName("policy_id");
            entity.Property(e => e.PolicyVersion).HasColumnName("policy_version");
            entity.Property(e => e.Status).HasMaxLength(80).HasColumnName("status");
            entity.Property(e => e.FailedCount).HasColumnName("failed_count");
            entity.Property(e => e.StateVersion).IsConcurrencyToken().HasColumnName("state_version");
            entity.Property(e => e.Reason).HasColumnName("reason");
            entity.Property(e => e.Transferred).HasColumnName("transferred");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");
            entity.Property(e => e.ClosedAt).HasColumnName("closed_at");
            entity.Property(e => e.ClosedBy).HasColumnName("closed_by");
            entity.HasIndex(e => new { e.SchoolId, e.AcademicYearId, e.StudentId }).IsUnique();
            entity.HasOne(e => e.Policy).WithMany().HasForeignKey(e => e.PolicyId);
            entity.HasOne(e => e.Student).WithMany().HasForeignKey(e => e.StudentId);
        });

        modelBuilder.Entity<RehabilitationSubjectLine>(entity =>
        {
            entity.ToTable("rehabilitation_subjects");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CaseId).HasColumnName("case_id");
            entity.Property(e => e.SubjectId).HasColumnName("subject_id");
            entity.Property(e => e.SubjectName).HasMaxLength(120).HasColumnName("subject_name");
            entity.Property(e => e.OriginalGrade).HasColumnType("numeric(4,1)").HasColumnName("original_grade");
            entity.Property(e => e.OfficialGrade).HasColumnType("numeric(4,1)").HasColumnName("official_grade");
            entity.Property(e => e.Passed).HasColumnName("passed");
            entity.Property(e => e.Carried).HasColumnName("carried");
            entity.HasOne(e => e.Case).WithMany(c => c.Subjects).HasForeignKey(e => e.CaseId);
        });

        modelBuilder.Entity<RehabilitationAttempt>(entity =>
        {
            entity.ToTable("rehabilitation_attempts");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.SubjectLineId).HasColumnName("subject_line_id");
            entity.Property(e => e.AttemptNumber).HasColumnName("attempt_number");
            entity.Property(e => e.Score).HasColumnType("numeric(4,1)").HasColumnName("score");
            entity.Property(e => e.RecordedAt).HasColumnName("recorded_at");
            entity.Property(e => e.RecordedBy).HasColumnName("recorded_by");
            entity.HasIndex(e => new { e.SubjectLineId, e.AttemptNumber }).IsUnique();
            entity.HasOne(e => e.SubjectLine).WithMany(s => s.Attempts).HasForeignKey(e => e.SubjectLineId);
        });

        modelBuilder.Entity<RehabilitationCorrection>(entity =>
        {
            entity.ToTable("rehabilitation_corrections");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AttemptId).HasColumnName("attempt_id");
            entity.Property(e => e.PreviousScore).HasColumnType("numeric(4,1)").HasColumnName("previous_score");
            entity.Property(e => e.NewScore).HasColumnType("numeric(4,1)").HasColumnName("new_score");
            entity.Property(e => e.ActorId).HasColumnName("actor_id");
            entity.Property(e => e.At).HasColumnName("at");
            entity.Property(e => e.Reason).HasMaxLength(400).HasColumnName("reason");
            entity.HasOne(e => e.Attempt).WithMany(a => a.Corrections).HasForeignKey(e => e.AttemptId);
        });

        modelBuilder.Entity<TrimesterOfficialValidation>(entity =>
        {
            entity.ToTable("trimester_official_validations");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.SchoolId).HasColumnName("school_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.StudentId).HasColumnName("student_id");
            entity.Property(e => e.SubjectName).HasMaxLength(120).HasColumnName("subject_name");
            entity.Property(e => e.Trimester).HasMaxLength(40).HasColumnName("trimester");
            entity.Property(e => e.OriginGroupId).HasColumnName("origin_group_id");
            entity.Property(e => e.DestinationGroupId).HasColumnName("destination_group_id");
            entity.Property(e => e.OriginGroupName).HasMaxLength(120).HasColumnName("origin_group_name");
            entity.Property(e => e.DestinationGroupName).HasMaxLength(120).HasColumnName("destination_group_name");
            entity.Property(e => e.OriginGrade).HasColumnType("numeric(4,1)").HasColumnName("origin_grade");
            entity.Property(e => e.DestinationGrade).HasColumnType("numeric(4,1)").HasColumnName("destination_grade");
            entity.Property(e => e.OfficialGrade).HasColumnType("numeric(4,1)").HasColumnName("official_grade");
            entity.Property(e => e.ActorId).HasColumnName("actor_id");
            entity.Property(e => e.ValidatedAt).HasColumnName("validated_at");
            entity.Property(e => e.Reason).HasMaxLength(400).HasColumnName("reason");
            entity.HasIndex(e => new { e.SchoolId, e.AcademicYearId, e.StudentId, e.SubjectName, e.Trimester }).IsUnique();
        });

        modelBuilder.Entity<RehabilitationAudit>(entity =>
        {
            entity.ToTable("rehabilitation_audits");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.SchoolId).HasColumnName("school_id");
            entity.Property(e => e.PolicyId).HasColumnName("policy_id");
            entity.Property(e => e.CaseId).HasColumnName("case_id");
            entity.Property(e => e.ActorId).HasColumnName("actor_id");
            entity.Property(e => e.At).HasColumnName("at");
            entity.Property(e => e.Action).HasMaxLength(80).HasColumnName("action");
            entity.Property(e => e.Detail).HasMaxLength(2000).HasColumnName("detail");
        });
    }
}
