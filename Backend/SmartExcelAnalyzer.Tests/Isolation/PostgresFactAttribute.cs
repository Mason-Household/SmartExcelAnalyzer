namespace SmartExcelAnalyzer.Tests.Isolation;

/// <summary>
/// A test that needs a real Postgres. Runs when POSTGRES_TEST_CONNECTION is set
/// (the isolation CI job always sets it); locally: docker compose up -d postgres, then
/// POSTGRES_TEST_CONNECTION="Host=localhost;Database=smartexcel;Username=smartexcel;Password=local-dev-password" dotnet test.
/// </summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION")))
            Skip = "Set POSTGRES_TEST_CONNECTION to run tests against a real Postgres.";
    }
}
