namespace SchoolManager.Services.Helpers;

/// <summary>
/// Vigencia de una matrícula por fecha. La fecha efectiva pertenece al tramo siguiente.
/// El primer tramo cubre cualquier fecha anterior a su cierre, para no ocultar a quien se matriculó durante el año.
/// </summary>
public static class EnrollmentWindow
{
    public static bool Contains(DateOnly? previousEnd, DateOnly? end, DateOnly date)
    {
        if (end.HasValue && date >= end.Value)
            return false;
        return !previousEnd.HasValue || date >= previousEnd.Value;
    }

    public static T? Pick<T>(IEnumerable<T> rows, Func<T, DateTime?> endSelector, DateOnly date)
    {
        var ordered = rows.OrderBy(row => endSelector(row) ?? DateTime.MaxValue).ToList();
        DateOnly? previous = null;
        T? chosen = default;
        foreach (var row in ordered)
        {
            var raw = endSelector(row);
            DateOnly? end = raw.HasValue ? DateOnly.FromDateTime(raw.Value) : null;
            if (Contains(previous, end, date))
                chosen = row;
            if (end.HasValue)
                previous = end;
        }
        return chosen;
    }

    public static DateOnly? PreviousEnd<T>(IReadOnlyList<T> orderedByEnd, int index, Func<T, DateTime?> endSelector)
    {
        DateOnly? previous = null;
        for (var i = 0; i < index; i++)
        {
            var raw = endSelector(orderedByEnd[i]);
            if (raw.HasValue)
                previous = DateOnly.FromDateTime(raw.Value);
        }
        return previous;
    }
}
