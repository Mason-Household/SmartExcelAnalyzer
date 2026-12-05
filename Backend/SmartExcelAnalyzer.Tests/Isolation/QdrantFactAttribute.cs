namespace SmartExcelAnalyzer.Tests.Isolation;

/// <summary>
/// A test that needs a real Qdrant. Runs when QDRANT_TEST_HOST is set (the
/// isolation CI job always sets it); locally: docker compose up -d qdrant, then
/// QDRANT_TEST_HOST=localhost dotnet test.
/// </summary>
public sealed class QdrantFactAttribute : FactAttribute
{
    public QdrantFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("QDRANT_TEST_HOST")))
            Skip = "Set QDRANT_TEST_HOST to run tests against a real Qdrant.";
    }
}
