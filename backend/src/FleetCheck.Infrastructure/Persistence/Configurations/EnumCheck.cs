namespace FleetCheck.Infrastructure.Persistence.Configurations;

/// <summary>
/// Enums are stored as their names in a text column with a check constraint listing the allowed values
/// (docs/database.md), so the database rejects a value the code does not know.
/// </summary>
internal static class EnumCheck
{
    public static string Sql<TEnum>(string column) where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(n => $"'{n}'"))})";
}
