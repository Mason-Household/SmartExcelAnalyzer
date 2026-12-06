using Persistence.Database;
using Microsoft.EntityFrameworkCore;

namespace SmartExcelAnalyzer.Tests.TestUtilities;

public static class TestDocumentStore
{
    /// <summary>A fresh, private in-memory database per call.</summary>
    public static AppDbContext CreateInMemoryContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"documents-{Guid.NewGuid():N}")
            .Options);
}
