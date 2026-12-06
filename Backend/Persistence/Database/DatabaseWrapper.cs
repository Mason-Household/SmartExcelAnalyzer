using System.Collections.Concurrent;

namespace Persistence.Database;

/// <summary>
/// Storage for spreadsheet rows and summaries. Every call is scoped to one user:
/// rows are written with the owner's id, and reads only ever return rows whose
/// owner and document id both match. There is no way to read without a user id.
/// </summary>
public interface IDatabaseWrapper
{
    Task<ConcurrentDictionary<string, object>> GetSummaryAsync(
        string userId,
        string documentId, 
        CancellationToken cancellationToken = default
    );
    
    Task<int?> StoreSummaryAsync(
        string userId,
        string documentId, 
        ConcurrentDictionary<string, object> summary, 
        CancellationToken cancellationToken = default
    );

    Task<string?> StoreVectorsAsync(
        IEnumerable<ConcurrentDictionary<string, object>> rows, 
        string userId,
        string documentId, 
        CancellationToken cancellationToken = default
    );

    /// <summary>True only when this user has stored rows under this document id.</summary>
    Task<bool> DocumentExistsAsync(
        string userId,
        string documentId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes every row and summary this user stored under this document id.</summary>
    Task DeleteDocumentAsync(
        string userId,
        string documentId,
        CancellationToken cancellationToken = default
    );

    Task<IEnumerable<ConcurrentDictionary<string, object>>> GetRelevantDocumentsAsync(
        string userId,
        string documentId, 
        float[] queryVector, 
        int topRelevantCount, 
        CancellationToken cancellationToken = default
    );
}
