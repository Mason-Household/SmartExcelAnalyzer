using MediatR;
using Persistence.Repositories;
using Microsoft.Extensions.Logging;

namespace Application.Commands;

/// <summary>
/// Deletes one of the signed-in user's documents: its rows and summary in
/// Qdrant, then its ownership record. Returns false when the user doesn't own
/// it (or it doesn't exist).
/// </summary>
public record DeleteDocument(string UserId, Guid DocumentId) : IRequest<bool>;

public class DeleteDocumentHandler(
    IDocumentStore _documentStore,
    IVectorDbRepository _vectorDbRepository,
    ILogger<DeleteDocumentHandler> _logger
) : IRequestHandler<DeleteDocument, bool>
{
    public async Task<bool> Handle(DeleteDocument request, CancellationToken cancellationToken)
    {
        if (await _documentStore.GetAsync(request.UserId, request.DocumentId, cancellationToken) is null)
            return false;

        // Rows first: if this fails the record stays, so the user can retry.
        await _vectorDbRepository.DeleteDocumentAsync(request.UserId, request.DocumentId.ToString(), cancellationToken);
        var deleted = await _documentStore.DeleteAsync(request.UserId, request.DocumentId, cancellationToken);
        _logger.LogInformation("Deleted document {DocumentId}", request.DocumentId);
        return deleted;
    }
}
