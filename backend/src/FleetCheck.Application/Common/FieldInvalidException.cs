namespace FleetCheck.Application.Common;

/// <summary>
/// A request field that passed its validator but is wrong for a reason only the handler can see (for example
/// a current password that does not match). Returned as 400 validation problem details naming the field, the
/// same shape as a validator failure.
/// </summary>
/// <param name="field">The request property's name, as the validator would name it.</param>
public sealed class FieldInvalidException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}
