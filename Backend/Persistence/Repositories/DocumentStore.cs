using Domain.Persistence;
using Persistence.Database;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

/// <summary>
/// Ownership records in Postgres. Every method takes the user id and only ever
/// touches that user's rows: another user's document id behaves exactly like
/// one that doesn't exist.
/// </summary>
public interface IDocumentStore
{
    Task AddAsync(string userId, Guid documentId, string fileName, int rowCount, CancellationToken cancellationToken = default);
    Task<OwnedDocument?> GetAsync(string userId, Guid documentId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OwnedDocument>> ListAsync(string userId, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string userId, Guid documentId, CancellationToken cancellationToken = default);
}

public class DocumentStore(AppDbContext _db, TimeProvider _clock) : IDocumentStore
{
    public async Task AddAsync(string userId, Guid documentId, string fileName, int rowCount, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        _db.Documents.Add(new OwnedDocument
        {
            Id = documentId,
            UserId = userId,
            FileName = string.IsNullOrWhiteSpace(fileName) ? "spreadsheet" : fileName,
            RowCount = rowCount,
            CreatedAt = _clock.GetUtcNow()
        });
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<OwnedDocument?> GetAsync(string userId, Guid documentId, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(userId)
            ? Task.FromResult<OwnedDocument?>(null)
            : _db.Documents.AsNoTracking()
                .FirstOrDefaultAsync(d => d.Id == documentId && d.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<OwnedDocument>> ListAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId)) return [];
        return await _db.Documents.AsNoTracking()
            .Where(d => d.UserId == userId)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(string userId, Guid documentId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId)) return false;
        var document = await _db.Documents
            .FirstOrDefaultAsync(d => d.Id == documentId && d.UserId == userId, cancellationToken);
        if (document is null) return false;
        _db.Documents.Remove(document);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
