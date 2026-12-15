namespace App.Infrastructure.Persistence.Configurations;

/// <summary>Builds check-constraint SQL from C# types, so the database and the code cannot drift apart.</summary>
internal static class SqlChecks
{
    public static string EnumValues<TEnum>(string column)
        where TEnum : struct, Enum =>
        $"{column} in ({string.Join(", ", Enum.GetNames<TEnum>().Select(name => $"'{name}'"))})";

    public static string FirstOfMonth(string column) => $"extract(day from {column}) = 1";
}