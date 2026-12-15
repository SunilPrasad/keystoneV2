using FluentAssertions;

using Npgsql;

namespace App.Api.Tests.Database;

internal static class PostgresAssertions
{
    /// <summary>Asserts PostgreSQL refused the statement with the given SQLSTATE (see PostgresErrorCodes).</summary>
    public static async Task ShouldBeRefusedWithAsync(this Func<Task> act, string sqlState) =>
        await act.Should().ThrowAsync<PostgresException>().Where(error => error.SqlState == sqlState);
}