using MediatR;
using FluentValidation;
using Domain.Persistence.DTOs;
using Persistence.Repositories;
using Microsoft.Extensions.Logging;
using System.Text.Json.Serialization;
using System.ComponentModel.DataAnnotations;

namespace Application.Queries;

public class SubmitQuery : IRequest<QueryAnswer?>
{
    [Required]
    public required string Query { get; set; }
    [Required]
    public required string DocumentId { get; set; }
    public int? RelevantRowsCount { get; set; } = null;
    /// <summary>
    /// The signed-in user. Set by the controller from the verified token; never
    /// read from the request body, so a caller can't ask as someone else.
    /// </summary>
    [JsonIgnore]
    public string UserId { get; set; } = string.Empty;
}

public class SubmitQueryValidator : AbstractValidator<SubmitQuery>
{
    public SubmitQueryValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithMessage("UserId is required.");
        RuleFor(x => x.Query).NotNull().WithMessage("Query is required.");
        RuleFor(x => x.Query).NotEmpty().WithMessage("Query is required.");
        RuleFor(x => x.DocumentId).NotNull().WithMessage("DocumentId is required.");
        RuleFor(x => x.DocumentId).NotEmpty().WithMessage("DocumentId is required.");
        RuleFor(x => x.RelevantRowsCount)
            .GreaterThanOrEqualTo(0)
            .WithMessage("RelevantRowsCount must be greater than or equal to 0.")
            .When(x => x.RelevantRowsCount.HasValue);
    }
}

/// <summary>
/// SubmitQueryHandler handles the SubmitQuery request
/// dependencies: ILLMRepository, IVectorDbRepository, ILogger
/// Returns the answer to the query and possibly the most relevant rows
/// Possibly returning more rows than the default 10 if requested
/// 
/// The handler queries the LLM for the answer to the query and computes the embedding of the query.
/// If the relevantRowsCount is provided, it also queries the VectorDb for the most relevant rows.
/// 
/// </summary>
/// <param name="llmRepository"></param>
/// <param name="logger"></param>
/// <param name="vectorDbRepository"></param>
public class SubmitQueryHandler(
    ILLMRepository _llmRepository,
    ILogger<SubmitQueryHandler> _logger,
    IVectorDbRepository _vectorDbRepository,
    IDocumentStore _documentStore
) : IRequestHandler<SubmitQuery, QueryAnswer?>
{
    #region Log Message Constants
    private const string LogDocumentNotFound = "Document {DocumentId} was not found for the signed-in user.";
    private const string LogComputingEmbedding = "Computing embedding for query {Query}.";
    private const string LogQueryLLMSuccess = "Query {Query} was successful. Answer: {Answer}";
    private const string LogFailedToComputeEmbedding = "Failed to compute embedding for query {Query}.";
    private const string LogQueryingLLM = "Querying LLM for query {Query} and documentId {DocumentId}.";
    private const string LogFailedToQueryLLM = "Failed to query LLM for query {Query} and documentId {DocumentId}.";
    private const string LogQueryingVectorDb = "Querying VectorDb for the most relevant rows for query {Query} and documentId {DocumentId}.";
    private const string LogFailedToQueryVectorDb = "Failed to query VectorDb for the most relevant rows for query {Query} and documentId {DocumentId}.";
    #endregion

    #region Handle
    /// <summary>
    /// Handles the SubmitQuery request. Asks the LLM to process the query and returns the answer.
    /// If the relevantRowsCount is provided, it also asks the VectorDb to return the most relevant rows.
    /// Possibly returning more rows than the default 10 if requested
    /// dependencies: ILLMRepository, IVectorDbRepository, ILogger
    /// </summary>
    /// <param name="request"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>
    ///     QueryAnswer. The answer to the query and possibly the most relevant rows
    /// </returns>
    public async Task<QueryAnswer?> Handle(
        SubmitQuery request, 
        CancellationToken cancellationToken = default
    ) 
    {
        // Ownership is checked before any search or model call: a document id
        // that belongs to someone else looks exactly like one that doesn't exist.
        if (string.IsNullOrWhiteSpace(request.UserId) ||
            !Guid.TryParse(request.DocumentId, out var documentId) ||
            await _documentStore.GetAsync(request.UserId, documentId, cancellationToken) is null)
        {
            _logger.LogWarning(LogDocumentNotFound, request.DocumentId);
            return null;
        }
        // Qdrant stores the canonical form; "ABC..." or an id without hyphens would match nothing.
        request.DocumentId = documentId.ToString();

        var result = await QueryLLMAsync(request, cancellationToken);

        if (result is null) 
            return null;

        if (ShouldEnrichResponse(request.RelevantRowsCount)) 
            await EnrichWithRelevantRowsAsync(request, result, cancellationToken);

        _logger.LogInformation(LogQueryLLMSuccess, request.Query, result.Answer);
        return result;
    }

    /// <summary>
    /// Queries the LLM for the answer to the query and returns the result.     
    /// If the LLM returns null, it logs a warning.
    /// </summary>
    /// <param name="request"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>
    ///     QueryAnswer. The answer to the query
    /// </returns>
                
    private async Task<QueryAnswer?> QueryLLMAsync(
        SubmitQuery request, 
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogInformation(LogQueryingLLM, request.Query, request.DocumentId);
        var result = await _llmRepository.QueryLLM(
            user_id: request.UserId,
            document_id: request.DocumentId, 
            question: request.Query, 
            cancellationToken
        );

        if (result is null) 
            _logger.LogWarning(LogFailedToQueryLLM, request.Query, request.DocumentId);

        return result;
    }

    private static bool ShouldEnrichResponse(int? relevantRowsCount) => relevantRowsCount.HasValue;

    private async Task EnrichWithRelevantRowsAsync(
        SubmitQuery request, 
        QueryAnswer result, 
        CancellationToken cancellationToken = default
    )
    {
        var embedding = await ComputeEmbeddingAsync(request, cancellationToken);
        if (embedding is null) return;
        var vectorResponse = await QueryVectorDatabaseAsync(request, embedding, cancellationToken);
        if (vectorResponse is not null) 
            result.RelevantRows = vectorResponse.Rows!;
    }

    private async Task<SummarizedExcelData?> QueryVectorDatabaseAsync(
        SubmitQuery request, 
        float[] embedding, 
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogInformation(LogQueryingVectorDb, request.Query, request.DocumentId);
        var vectorResponse = await _vectorDbRepository.QueryVectorDataAsync(
            queryVector: embedding,
            userId: request.UserId,
            documentId: request.DocumentId,
            cancellationToken: cancellationToken,
            topRelevantCount: (int)request.RelevantRowsCount!
        );
        if (vectorResponse is null) 
            _logger.LogWarning(LogFailedToQueryVectorDb, request.Query, request.DocumentId);

        return vectorResponse;
    }

    private async Task<float[]?> ComputeEmbeddingAsync(
        SubmitQuery request, 
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogInformation(LogComputingEmbedding, request.Query);
        var embedding = await _llmRepository.ComputeEmbedding(text: request.Query, cancellationToken);
        if (embedding is null) _logger.LogWarning(LogFailedToComputeEmbedding, request.Query);
        return embedding;
    }
    #endregion
}
