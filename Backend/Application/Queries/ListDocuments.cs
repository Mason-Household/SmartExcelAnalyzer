using MediatR;
using Persistence.Repositories;

namespace Application.Queries;

public record DocumentSummary(Guid Id, string FileName, int RowCount, DateTimeOffset CreatedAt);

/// <summary>The signed-in user's documents, newest first.</summary>
public record ListDocuments(string UserId) : IRequest<IReadOnlyList<DocumentSummary>>;

public class ListDocumentsHandler(IDocumentStore _documentStore) : IRequestHandler<ListDocuments, IReadOnlyList<DocumentSummary>>
{
    public async Task<IReadOnlyList<DocumentSummary>> Handle(ListDocuments request, CancellationToken cancellationToken) =>
        (await _documentStore.ListAsync(request.UserId, cancellationToken))
            .Select(d => new DocumentSummary(d.Id, d.FileName, d.RowCount, d.CreatedAt))
            .ToList();
}
