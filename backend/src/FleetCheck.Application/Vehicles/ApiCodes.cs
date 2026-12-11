using System.Text;

namespace FleetCheck.Application.Vehicles;

/// <summary>
/// The API's names for enum values: snake_case, as the contract lists them (<c>in_service</c>, <c>due_soon</c>),
/// while the database stores the C# name (docs/database.md, Types).
/// </summary>
public static class ApiCodes
{
    public static string Of<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        var name = value.ToString();
        var code = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
            {
                code.Append('_');
            }

            code.Append(char.ToLowerInvariant(name[i]));
        }

        return code.ToString();
    }

    /// <summary>The enum value with this API name, or null when there is none.</summary>
    public static TEnum? Parse<TEnum>(string? code) where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().Select(v => (TEnum?)v).FirstOrDefault(v => Of(v!.Value) == code); // v is never null: it comes from GetValues.

    public static IReadOnlyList<string> All<TEnum>() where TEnum : struct, Enum => Enum.GetValues<TEnum>().Select(Of).ToList();
}

/// <summary>A vehicle's compliance status (FR-C3), worked out from its due items (specs/compliance-engine.md, Demo v1).</summary>
public enum ComplianceStatus
{
    Ok,
    DueSoon,
    Overdue,
    Unknown,
}
