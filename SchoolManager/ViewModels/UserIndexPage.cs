namespace SchoolManager.ViewModels;

public sealed class UserIndexFilter
{
    public string? Search { get; set; }
    public string? Role { get; set; }
    public string? Grade { get; set; }
    public string? Group { get; set; }
    public int Page { get; set; } = 1;
    public const int PageSize = 25;
}

public sealed class UserIndexRow
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }
    public string? PhotoUrl { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? DocumentId { get; set; }
    public string? CellphonePrimary { get; set; }
    public string? CellphoneSecondary { get; set; }
    public string? Role { get; set; }
    public string? Status { get; set; }
    public bool? Disciplina { get; set; }
    public bool? Orientacion { get; set; }
    public bool? Inclusivo { get; set; }
    public string? Inclusion { get; set; }
    public string GradeName { get; set; } = "N/A";
    public string GroupKey { get; set; } = "N/A";
    public string GroupLabel { get; set; } = "N/A";
}

public sealed class UserIndexGroupOption
{
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
}

public sealed class UserIndexPage
{
    public List<UserIndexRow> Rows { get; set; } = new();
    public List<UserIndexGroupOption> GroupOptions { get; set; } = new();
    public UserIndexFilter Filter { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; } = UserIndexFilter.PageSize;
    public int TotalPages { get; set; }
}
