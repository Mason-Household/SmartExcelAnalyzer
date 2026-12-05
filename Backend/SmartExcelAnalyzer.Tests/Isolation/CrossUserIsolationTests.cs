using Moq;
using Qdrant.Client;
using FluentAssertions;
using Qdrant.Client.Grpc;
using Application.Queries;
using Application.Commands;
using Application.Services;
using Persistence.Hubs;
using Persistence.Database;
using SmartExcelAnalyzer.Tests.TestUtilities;
using Domain.Persistence.DTOs;
using Persistence.Repositories;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using Domain.Persistence.Configuration;

namespace SmartExcelAnalyzer.Tests.Isolation;

/// <summary>
/// Alice uploads a sheet with a unique marker. Bob, holding Alice's document id,
/// must not reach a single row of it through the backend's real storage path.
/// Runs against a real Qdrant (see QdrantFactAttribute).
/// </summary>
[Trait("Category", "Isolation")]
public sealed class CrossUserIsolationTests : IAsyncLifetime
{
    private const string Marker = "MARKER-only-for-alice-9c1e";
    private const int VectorSize = 4;
    private readonly string _documents = $"iso_documents_{Guid.NewGuid():N}";
    private readonly string _summaries = $"iso_summaries_{Guid.NewGuid():N}";
    private QdrantClient? _qdrant;
    private QdrantDatabaseWrapper _database = null!;
    private VectorRepository _repository = null!;
    private readonly Mock<ILLMRepository> _llm = new();

    public async Task InitializeAsync()
    {
        var host = Environment.GetEnvironmentVariable("QDRANT_TEST_HOST");
        if (string.IsNullOrWhiteSpace(host)) return;
        _qdrant = new QdrantClient(host, 6334, apiKey: Environment.GetEnvironmentVariable("QDRANT_TEST_API_KEY"));
        await _qdrant.CreateCollectionAsync(_documents, new VectorParams { Size = VectorSize, Distance = Distance.Cosine });
        await _qdrant.CreateCollectionAsync(_summaries, new VectorParams { Size = 1, Distance = Distance.Cosine });
        foreach (var collection in new[] { _documents, _summaries })
        {
            await _qdrant.CreatePayloadIndexAsync(collection, QdrantDatabaseWrapper.UserIdField, PayloadSchemaType.Keyword,
                new PayloadIndexParams { KeywordIndexParams = new KeywordIndexParams { IsTenant = true } });
            await _qdrant.CreatePayloadIndexAsync(collection, QdrantDatabaseWrapper.DocumentIdField, PayloadSchemaType.Keyword);
        }

        var options = Options.Create(new DatabaseOptions
        {
            MAX_CONNECTION_COUNT = 2,
            SAVE_BATCH_SIZE = 50,
            CollectionName = _documents,
            CollectionNameTwo = _summaries
        });
        _database = new QdrantDatabaseWrapper(new QdrantClientWrapper(_qdrant), options, Mock.Of<ILogger<QdrantDatabaseWrapper>>());
        _llm
            .Setup(l => l.ComputeBatchEmbeddings(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<string> texts, CancellationToken _) => texts.Select((_, i) => (float[]?)new float[] { 1f, 0f, 0f, i + 1 }).ToList());
        _llm
            .Setup(l => l.ComputeEmbedding(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new float[] { 1f, 0f, 0f, 1f });
        _repository = new VectorRepository(
            _database,
            Mock.Of<ILogger<VectorRepository>>(),
            _llm.Object,
            Options.Create(new LLMServiceOptions { COMPUTE_BATCH_SIZE = 10, LLM_SERVICE_URLS = ["http://unused"] }),
            options);
    }

    public async Task DisposeAsync()
    {
        if (_qdrant is null) return;
        await _qdrant.DeleteCollectionAsync(_documents);
        await _qdrant.DeleteCollectionAsync(_summaries);
        _qdrant.Dispose();
    }

    private Task<string?> Upload(string userId, string documentId, params string[] names) =>
        _repository.SaveDocumentAsync(
            new SummarizedExcelData
            {
                FileName = "sheet.xlsx",
                Rows = new ConcurrentBag<ConcurrentDictionary<string, object>>(
                    names.Select(n => new ConcurrentDictionary<string, object> { ["Name"] = n, ["Amount"] = 10 })),
                Summary = new ConcurrentDictionary<string, object> { ["Columns"] = new[] { "Name", "Amount" } }
            },
            userId,
            documentId);

    [QdrantFact]
    public async Task OtherUser_CannotReachRows_EvenWithTheDocumentId()
    {
        var aliceDoc = Guid.NewGuid().ToString();
        var bobDoc = Guid.NewGuid().ToString();
        (await Upload("alice", aliceDoc, Marker, "row two", "row three")).Should().Be(aliceDoc);
        (await Upload("bob", bobDoc, "bob's row")).Should().Be(bobDoc);

        // Alice reaches her own rows.
        (await _database.DocumentExistsAsync("alice", aliceDoc)).Should().BeTrue();
        var aliceRows = await _repository.QueryVectorDataAsync("alice", aliceDoc, [1f, 0f, 0f, 1f], 50);
        aliceRows.Rows!.Select(r => r["Name"].ToString()).Should().Contain(Marker);

        // Bob, with Alice's document id, gets nothing from any read.
        (await _database.DocumentExistsAsync("bob", aliceDoc)).Should().BeFalse();
        (await _database.GetRelevantDocumentsAsync("bob", aliceDoc, [1f, 0f, 0f, 1f], 50)).Should().BeEmpty();
        (await _database.GetSummaryAsync("bob", aliceDoc)).Should().BeEmpty();
        (await _repository.QueryVectorDataAsync("bob", aliceDoc, [1f, 0f, 0f, 1f], 50)).Should().BeNull();

        // Bob's searches of his own sheet never include Alice's rows.
        var bobRows = await _database.GetRelevantDocumentsAsync("bob", bobDoc, [1f, 0f, 0f, 1f], 50);
        bobRows.Should().NotBeEmpty();
        bobRows.SelectMany(r => r.Values).Select(v => v.ToString()).Should().NotContain(Marker);
    }

    /// <summary>
    /// The whole backend flow, through the real handlers: Alice uploads a real
    /// workbook; Bob can't ask about it, list it or delete it; Alice can delete it,
    /// and then no row of it is left in Qdrant.
    /// </summary>
    [QdrantFact]
    public async Task UploadQueryListDelete_AreAllScopedToTheOwner()
    {
        var store = new DocumentStore(TestDocumentStore.CreateInMemoryContext(), TimeProvider.System);
        var upload = new UploadFileCommandHandler(
            new ExcelFileService(), _repository, Mock.Of<ILogger<UploadFileCommandHandler>>(), Mock.Of<IProgressHubWrapper>(), store);
        var ask = new SubmitQueryHandler(_llm.Object, Mock.Of<ILogger<SubmitQueryHandler>>(), _repository, store);
        var delete = new DeleteDocumentHandler(store, _repository, Mock.Of<ILogger<DeleteDocumentHandler>>());
        var list = new ListDocumentsHandler(store);
        _llm
            .Setup(l => l.QueryLLM("alice", It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QueryAnswer { Answer = "ok" });

        var aliceDoc = await upload.Handle(
            new UploadFileCommand { File = TestWorkbook.WithNames("alice.xlsx", Marker, "row two"), UserId = "alice" },
            CancellationToken.None);
        aliceDoc.Should().NotBeNullOrEmpty();
        var aliceDocId = Guid.Parse(aliceDoc!);

        // Bob can't ask about it, see it, or delete it; the model is never called for him.
        (await ask.Handle(new SubmitQuery { UserId = "bob", DocumentId = aliceDoc!, Query = $"What is {Marker}?", RelevantRowsCount = 10 }, CancellationToken.None))
            .Should().BeNull();
        _llm.Verify(l => l.QueryLLM("bob", It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        (await list.Handle(new ListDocuments("bob"), CancellationToken.None)).Should().BeEmpty();
        (await delete.Handle(new DeleteDocument("bob", aliceDocId), CancellationToken.None)).Should().BeFalse();
        (await _database.DocumentExistsAsync("alice", aliceDoc!)).Should().BeTrue("Bob's delete must not touch Alice's rows");

        // Alice can.
        (await ask.Handle(new SubmitQuery { UserId = "alice", DocumentId = aliceDoc!, Query = "q" }, CancellationToken.None))
            .Should().NotBeNull();
        (await list.Handle(new ListDocuments("alice"), CancellationToken.None))
            .Should().ContainSingle(d => d.Id == aliceDocId && d.FileName == "alice.xlsx" && d.RowCount == 2);
        (await delete.Handle(new DeleteDocument("alice", aliceDocId), CancellationToken.None)).Should().BeTrue();

        (await _database.DocumentExistsAsync("alice", aliceDoc!)).Should().BeFalse();
        (await _qdrant!.CountAsync(_summaries, QdrantDatabaseWrapper.OwnedBy("alice", aliceDoc!))).Should().Be(0);
        (await list.Handle(new ListDocuments("alice"), CancellationToken.None)).Should().BeEmpty();
    }
}
