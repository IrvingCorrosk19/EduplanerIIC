namespace SchoolManager.Services.Helpers;

public static class PrematriculationWorkflow
{
    public const string Pendiente = "Pendiente";
    public const string Prematriculado = "Prematriculado";
    public const string Aprobado = "Aprobado";
    public const string Pagado = "Pagado";
    public const string Matriculado = "Matriculado";
    public const string Rechazado = "Rechazado";
    public const string Cancelado = "Cancelado";

    public static bool PeriodAcceptsRequests(bool isActive, DateTime start, DateTime end, DateTime now) =>
        isActive && start <= now && end >= now;

    public static bool CanApprove(string status) =>
        status is Prematriculado or Pendiente;

    public static bool CanReject(string status) =>
        status is Prematriculado or Pendiente or Aprobado or Pagado;

    public static bool CanCancel(string status) =>
        status is Prematriculado or Pendiente or Aprobado or Pagado;

    public static bool CanConfirm(string status) =>
        status is Aprobado or Pagado;

    public static bool IsTerminal(string status) =>
        status is Matriculado or Rechazado or Cancelado;

    public static bool BlocksDuplicate(string status) => !IsTerminal(status);

    /// <summary>
    /// Comparación de estados abierta para LINQ a EF. No usar <see cref="BlocksDuplicate"/>
    /// dentro de IQueryable: Npgsql no traduce el método.
    /// </summary>
    public static bool StatusBlocksDuplicate(string? status) =>
        status != Cancelado && status != Rechazado;

    public static bool PaymentMeetsRequirement(decimal requiredAmount, decimal confirmedTotal) =>
        requiredAmount <= 0 || confirmedTotal >= requiredAmount;

    public static string StatusAfterPayment(string currentStatus) =>
        currentStatus == Aprobado ? Pagado : currentStatus;
}
