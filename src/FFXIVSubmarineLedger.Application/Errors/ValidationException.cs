namespace FFXIVSubmarineLedger.Application.Errors;

/// <summary>Thrown when input or state breaks a business rule. The UI shows Message directly.</summary>
public sealed class ValidationException(string message) : Exception(message);
