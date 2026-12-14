using SchoolManager.Services.Helpers;

namespace SchoolManager.Tests;

public class EnrollmentWindowTests
{
    private static readonly DateTime D1 = new(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime D2 = new(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void SingleTransfer_KeepsOriginUntilTheEffectiveDate()
    {
        var origin = new Row("A", D1);
        var destination = new Row("B", null);
        var rows = new[] { origin, destination };

        Assert.Equal("A", EnrollmentWindow.Pick(rows, r => r.End, DateOnly.FromDateTime(D1.AddDays(-1)))!.Group);
        Assert.Equal("B", EnrollmentWindow.Pick(rows, r => r.End, DateOnly.FromDateTime(D1))!.Group);
    }

    [Fact]
    public void SecondTransfer_ShowsEachSegmentOnce()
    {
        var first = new Row("A", D1);
        var middle = new Row("B", D2);
        var back = new Row("A2", null);
        var rows = new[] { back, first, middle };

        Assert.Equal("A", EnrollmentWindow.Pick(rows, r => r.End, new DateOnly(2026, 12, 10))!.Group);
        Assert.Equal("B", EnrollmentWindow.Pick(rows, r => r.End, new DateOnly(2026, 12, 12))!.Group);
        Assert.Equal("B", EnrollmentWindow.Pick(rows, r => r.End, new DateOnly(2026, 12, 13))!.Group);
        Assert.Equal("A2", EnrollmentWindow.Pick(rows, r => r.End, DateOnly.FromDateTime(D2))!.Group);
    }

    [Fact]
    public void OpenAssignmentWithoutHistory_IsVisibleOnEarlierDates()
    {
        var only = new Row("A", null);
        Assert.Equal("A", EnrollmentWindow.Pick(new[] { only }, r => r.End, new DateOnly(2026, 10, 1))!.Group);
    }

    private sealed record Row(string Group, DateTime? End);
}
