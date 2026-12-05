namespace Domain.Persistence;

/// <summary>
/// One uploaded spreadsheet and the user who owns it. This table is the source
/// of truth for ownership: a document id that isn't listed here for the
/// signed-in user is treated as not found, whatever is stored in Qdrant.
/// </summary>
public class OwnedDocument
{
    public Guid Id { get; set; }
    /// <summary>The owner's "sub" claim from the sign-in token.</summary>
    public required string UserId { get; set; }
    public required string FileName { get; set; }
    public int RowCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
