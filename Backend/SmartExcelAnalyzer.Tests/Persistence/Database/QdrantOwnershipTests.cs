using Moq;
using FluentAssertions;
using Qdrant.Client.Grpc;
using Persistence.Database;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using Domain.Persistence.Configuration;

namespace SmartExcelAnalyzer.Tests.Persistence.Database;

/// <summary>
/// Every write stamps the owner, and every read filters on owner and document.
/// </summary>
public class QdrantOwnershipTests
{
    private readonly Mock<IQdrantClient> _client = new();
    private QdrantDatabaseWrapper Sut => new(
        _client.Object,
        Options.Create(new DatabaseOptions
        {
            MAX_CONNECTION_COUNT = 2,
            SAVE_BATCH_SIZE = 100,
            CollectionName = "documents",
            CollectionNameTwo = "summaries"
        }),
        Mock.Of<ILogger<QdrantDatabaseWrapper>>());

    private static readonly string[] OwnerFields = ["user_id", "document_id"];

    private static void ShouldMatchOwner(Filter? filter, string userId, string documentId)
    {
        filter.Should().NotBeNull();
        var conditions = filter!.Must.Select(c => (c.Field.Key, c.Field.Match.Keyword)).ToList();
        conditions.Should().Contain(("user_id", userId));
        conditions.Should().Contain(("document_id", documentId));
        filter.Should.Should().BeEmpty("a 'should' clause would let either condition match on its own");
    }

    [Fact]
    public async Task StoreVectorsAsync_StampsOwnerOnEveryPoint()
    {
        IReadOnlyList<PointStruct>? stored = null;
        _client
            .Setup(c => c.UpsertAsync("documents", It.IsAny<IReadOnlyList<PointStruct>>(), It.IsAny<bool>(), It.IsAny<WriteOrderingType?>(), It.IsAny<ShardKeySelector?>(), It.IsAny<CancellationToken>()))
            .Callback<string, IReadOnlyList<PointStruct>, bool, WriteOrderingType?, ShardKeySelector?, CancellationToken>((_, points, _, _, _, _) => stored = points)
            .ReturnsAsync(new UpdateResult { Status = UpdateStatus.Completed });
        var rows = Enumerable.Range(0, 3).Select(i => new ConcurrentDictionary<string, object> { ["n"] = i, ["embedding"] = new float[] { 1f } });

        await Sut.StoreVectorsAsync(rows, "alice", "doc-a");

        stored.Should().HaveCount(3);
        stored!.Should().OnlyContain(p => p.Payload["user_id"].StringValue == "alice" && p.Payload["document_id"].StringValue == "doc-a");
    }

    [Fact]
    public async Task StoreSummaryAsync_StampsOwner()
    {
        IReadOnlyList<PointStruct>? stored = null;
        _client
            .Setup(c => c.UpsertAsync("summaries", It.IsAny<IReadOnlyList<PointStruct>>(), It.IsAny<bool>(), It.IsAny<WriteOrderingType?>(), It.IsAny<ShardKeySelector?>(), It.IsAny<CancellationToken>()))
            .Callback<string, IReadOnlyList<PointStruct>, bool, WriteOrderingType?, ShardKeySelector?, CancellationToken>((_, points, _, _, _, _) => stored = points)
            .ReturnsAsync(new UpdateResult { Status = UpdateStatus.Completed });

        await Sut.StoreSummaryAsync("alice", "doc-a", new ConcurrentDictionary<string, object> { ["k"] = 1 });

        stored!.Single().Payload["user_id"].StringValue.Should().Be("alice");
    }

    [Fact]
    public async Task Reads_FilterOnOwnerAndDocument()
    {
        var filters = new List<Filter?>();
        _client
            .Setup(c => c.SearchAsync(It.IsAny<string>(), It.IsAny<ReadOnlyMemory<float>>(), It.IsAny<Filter?>(), It.IsAny<SearchParams?>(), It.IsAny<ulong>(), It.IsAny<ulong>(), It.IsAny<WithPayloadSelector?>(), It.IsAny<WithVectorsSelector?>(), It.IsAny<float?>(), It.IsAny<string?>(), It.IsAny<ReadConsistency?>(), It.IsAny<ShardKeySelector?>(), It.IsAny<ReadOnlyMemory<uint>?>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .Callback(new InvocationAction(i => filters.Add((Filter?)i.Arguments[2])))
            .ReturnsAsync(new List<ScoredPoint>());
        _client
            .Setup(c => c.CountAsync(It.IsAny<string>(), It.IsAny<Filter?>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Callback(new InvocationAction(i => filters.Add((Filter?)i.Arguments[1])))
            .ReturnsAsync(0UL);

        await Sut.GetRelevantDocumentsAsync("bob", "doc-a", [1f], 5);
        await Sut.GetSummaryAsync("bob", "doc-a");
        (await Sut.DocumentExistsAsync("bob", "doc-a")).Should().BeFalse();

        filters.Should().HaveCount(3);
        foreach (var filter in filters) ShouldMatchOwner(filter, "bob", "doc-a");
    }

    [Theory]
    [InlineData("", "doc")]
    [InlineData("  ", "doc")]
    [InlineData("alice", "")]
    public async Task ReadsAndWrites_WithoutAnOwner_AreRefused(string userId, string documentId)
    {
        await Sut.Invoking(s => s.GetRelevantDocumentsAsync(userId, documentId, [1f], 5)).Should().ThrowAsync<ArgumentException>();
        await Sut.Invoking(s => s.GetSummaryAsync(userId, documentId)).Should().ThrowAsync<ArgumentException>();
        await Sut.Invoking(s => s.StoreVectorsAsync([], userId, documentId)).Should().ThrowAsync<ArgumentException>();
        (await Sut.DocumentExistsAsync(userId, documentId)).Should().BeFalse();
    }
}
