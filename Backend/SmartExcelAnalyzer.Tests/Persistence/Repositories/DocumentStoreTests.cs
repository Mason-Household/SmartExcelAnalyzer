using FluentAssertions;
using Persistence.Database;
using Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using SmartExcelAnalyzer.Tests.Isolation;
using SmartExcelAnalyzer.Tests.TestUtilities;

namespace SmartExcelAnalyzer.Tests.Persistence.Repositories;

/// <summary>
/// The ownership rules, run on EF InMemory always and on a real Postgres
/// (with the real migration) when POSTGRES_TEST_CONNECTION is set.
/// </summary>
public class DocumentStoreTests
{
    private static async Task OwnershipRulesHold(AppDbContext db)
    {
        var store = new DocumentStore(db, TimeProvider.System);
        var aliceOld = Guid.NewGuid();
        var aliceNew = Guid.NewGuid();
        var bobs = Guid.NewGuid();
        await store.AddAsync("alice", aliceOld, "old.xlsx", 3);
        await Task.Delay(5);
        await store.AddAsync("alice", aliceNew, "new.xlsx", 7);
        await store.AddAsync("bob", bobs, "bob.xlsx", 1);

        (await store.ListAsync("alice")).Select(d => d.Id).Should().Equal(aliceNew, aliceOld);
        (await store.ListAsync("bob")).Should().ContainSingle(d => d.Id == bobs);
        (await store.ListAsync("carol")).Should().BeEmpty();
        (await store.ListAsync("")).Should().BeEmpty();

        (await store.GetAsync("alice", aliceNew))!.FileName.Should().Be("new.xlsx");
        (await store.GetAsync("bob", aliceNew)).Should().BeNull("another user's id must look like a missing one");
        (await store.GetAsync("", aliceNew)).Should().BeNull();

        (await store.DeleteAsync("bob", aliceNew)).Should().BeFalse();
        (await store.GetAsync("alice", aliceNew)).Should().NotBeNull();
        (await store.DeleteAsync("alice", aliceNew)).Should().BeTrue();
        (await store.DeleteAsync("alice", aliceNew)).Should().BeFalse();
        (await store.ListAsync("alice")).Select(d => d.Id).Should().Equal(aliceOld);
    }

    [Fact]
    public Task OwnershipRules_InMemory() => OwnershipRulesHold(TestDocumentStore.CreateInMemoryContext());

    [Fact]
    public async Task AddAsync_WithoutUser_Throws()
    {
        var store = new DocumentStore(TestDocumentStore.CreateInMemoryContext(), TimeProvider.System);
        await store.Invoking(s => s.AddAsync(" ", Guid.NewGuid(), "a.xlsx", 1))
            .Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AddAsync_WithoutFileName_UsesAPlaceholder()
    {
        var store = new DocumentStore(TestDocumentStore.CreateInMemoryContext(), TimeProvider.System);
        var id = Guid.NewGuid();
        await store.AddAsync("alice", id, "", 1);
        (await store.GetAsync("alice", id))!.FileName.Should().Be("spreadsheet");
    }

    [PostgresFact]
    public async Task OwnershipRules_Postgres()
    {
        // A throwaway database per run, built by the real migration.
        var builder = new Npgsql.NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION"))
        {
            Database = $"docstore_test_{Guid.NewGuid():N}"
        };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(builder.ConnectionString).Options;
        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync();
        try
        {
            await OwnershipRulesHold(db);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
