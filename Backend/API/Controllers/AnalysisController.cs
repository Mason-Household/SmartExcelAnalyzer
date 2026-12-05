using MediatR;
using API.DTOs;
using API.Attributes;
using Persistence.Hubs;
using Application.Queries;
using Application.Commands;
using Domain.Persistence.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace API.Controllers;

/// <summary>
/// AnalysisController handles the API requests for the LLM and the vector database.
/// dependencies: IMediator, IProgressHubWrapper
/// routes: api/analysis
/// endpoints: /query, /upload, /documents (list), /documents/{id} (delete)
/// Every endpoint acts as the signed-in user only; user ids never come from the request.
/// </summary>
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class AnalysisController(
    IMediator _mediator, 
    IProgressHubWrapper _hubContext
) : ControllerBase
{
    /// <summary>The signed-in user's id, taken from the verified token, never from the request body.</summary>
    private string? CurrentUserId => UserIdentity.GetUserId(HttpContext?.User);

    /// <summary>
    /// Submits a query to the LLM and returns the answer.
    /// Computes the embedding of the query with the LLM and compares it to the embeddings of the rows in the database.
    /// </summary>
    /// <param name="queryAboutExcelDocument"></param>
    /// <returns>
    ///     string Answer
    ///     string Question
    ///     string DocumentId
    ///     List<Dictionary<string, object>> RelevantRows
    /// </returns>
    [HttpPost("query")]
    [CommonResponseTypesAttribute]
    [ProducesResponseType(typeof(QueryAnswer), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitQuery(
        [FromBody] SubmitQuery queryAboutExcelDocument,
        CancellationToken cancellationToken = default
    )
    {
        if (CurrentUserId is not { } userId) return Unauthorized();
        queryAboutExcelDocument.UserId = userId;
        var answer = await _mediator.Send(queryAboutExcelDocument, cancellationToken);
        // Someone else's document and a missing one get the same answer.
        return answer is null ? NotFound("Document not found.") : Ok(answer);
    }

    /// <summary>
    /// Uploads an excel file to the vector database and returns the documentId. 
    /// If the upload fails, returns null.
    /// Iterates over the rows of the excel file and saves them to the vector database.
    /// Computes each row's embedding with the LLM and stores it in the database.
    /// So when a query is submitted, the LLM can be used to compute the embedding of the query and compare it to the embeddings of the rows.
    /// </summary>
    /// <param name="fileToUpload"></param>
    /// <returns>Document Id - Nullable</returns>
    [HttpPost("upload")]
    [CommonResponseTypesAttribute]
    [ProducesResponseType(typeof(BaseResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UploadFile(
        [FromForm] IFormFile fileToUpload,
        CancellationToken cancellationToken = default
    ) 
    {
        if (CurrentUserId is not { } userId) return Unauthorized();
        var documentId = await _mediator.Send(new UploadFileCommand
        {
            File = fileToUpload,
            UserId = userId,
            Progress = new Progress<(
                double ParseProgress,
                double SaveProgress
            )>(
                async progressTuple =>
                    await _hubContext.SendProgress(
                        userId,
                        progressTuple.ParseProgress,
                        progressTuple.SaveProgress,
                        cancellationToken
                    )
            )
        }, cancellationToken);
        // Nothing was kept (the rows or the ownership record couldn't be saved), so say so.
        if (string.IsNullOrEmpty(documentId))
            return Problem(detail: "The file could not be saved. Please try again.", statusCode: StatusCodes.Status500InternalServerError);
        return Ok(new { Filename = fileToUpload.FileName, DocumentId = documentId });
    }

    /// <summary>The signed-in user's documents, newest first.</summary>
    [HttpGet("documents")]
    [CommonResponseTypesAttribute]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentSummary>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListDocuments(CancellationToken cancellationToken = default)
    {
        if (CurrentUserId is not { } userId) return Unauthorized();
        return Ok(await _mediator.Send(new ListDocuments(userId), cancellationToken));
    }

    /// <summary>
    /// Deletes one of the signed-in user's documents and every stored row of it.
    /// Another user's document returns 404, the same as a missing one.
    /// </summary>
    [HttpDelete("documents/{documentId:guid}")]
    [CommonResponseTypesAttribute]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteDocument(Guid documentId, CancellationToken cancellationToken = default)
    {
        if (CurrentUserId is not { } userId) return Unauthorized();
        return await _mediator.Send(new DeleteDocument(userId, documentId), cancellationToken)
            ? NoContent()
            : NotFound("Document not found.");
    }
}
