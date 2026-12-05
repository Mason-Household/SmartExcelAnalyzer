using Moq;
using FluentAssertions;
using Application.Queries;
using Application.Commands;
using Domain.Persistence;
using Persistence.Repositories;
using Microsoft.Extensions.Logging;

namespace SmartExcelAnalyzer.Tests.Application;

public class DocumentHandlersTests
{
    private readonly Mock<IDocumentStore> _store = new();
    private readonly Mock<IVectorDbRepository> _vectors = new();
    private static readonly Guid Doc = Guid.NewGuid();

    private DeleteDocumentHandler DeleteSut => new(_store.Object, _vectors.Object, Mock.Of<ILogger<DeleteDocumentHandler>>());

    private static OwnedDocument Owned(string user) =>
        new() { Id = Doc, UserId = user, FileName = "a.xlsx", RowCount = 4, CreatedAt = DateTimeOffset.UnixEpoch };

    [Fact]
    public async Task Delete_NotOwned_TouchesNothing()
    {
        _store.Setup(s => s.GetAsync("bob", Doc, It.IsAny<CancellationToken>())).ReturnsAsync((OwnedDocument?)null);

        (await DeleteSut.Handle(new DeleteDocument("bob", Doc), CancellationToken.None)).Should().BeFalse();

        _vectors.Verify(v => v.DeleteDocumentAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _store.Verify(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Delete_Owned_RemovesRowsThenRecord()
    {
        var order = new List<string>();
        _store.Setup(s => s.GetAsync("alice", Doc, It.IsAny<CancellationToken>())).ReturnsAsync(Owned("alice"));
        _vectors.Setup(v => v.DeleteDocumentAsync("alice", Doc.ToString(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("rows")).Returns(Task.CompletedTask);
        _store.Setup(s => s.DeleteAsync("alice", Doc, It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("record")).ReturnsAsync(true);

        (await DeleteSut.Handle(new DeleteDocument("alice", Doc), CancellationToken.None)).Should().BeTrue();
        order.Should().Equal("rows", "record");
    }

    [Fact]
    public async Task Delete_WhenRowDeleteFails_KeepsRecordSoUserCanRetry()
    {
        _store.Setup(s => s.GetAsync("alice", Doc, It.IsAny<CancellationToken>())).ReturnsAsync(Owned("alice"));
        _vectors.Setup(v => v.DeleteDocumentAsync("alice", Doc.ToString(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("qdrant down"));

        await DeleteSut.Invoking(h => h.Handle(new DeleteDocument("alice", Doc), CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>();
        _store.Verify(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task List_MapsTheUsersDocuments()
    {
        _store.Setup(s => s.ListAsync("alice", It.IsAny<CancellationToken>())).ReturnsAsync([Owned("alice")]);

        var result = await new ListDocumentsHandler(_store.Object).Handle(new ListDocuments("alice"), CancellationToken.None);

        result.Should().ContainSingle().Which.Should().Be(new DocumentSummary(Doc, "a.xlsx", 4, DateTimeOffset.UnixEpoch));
    }
}
