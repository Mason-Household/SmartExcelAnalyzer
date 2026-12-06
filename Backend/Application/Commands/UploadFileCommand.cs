using MediatR;
using FluentValidation;
using Persistence.Hubs;
using System.Diagnostics;
using Application.Services;
using Domain.Persistence.DTOs;
using Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;

namespace Application.Commands;

public class UploadFileCommand : IRequest<string?>
{
    [Required]
    public IFormFile File { get; set; } = null!;    
    /// <summary>The signed-in user's id ("sub" claim). Progress is sent only to this user.</summary>
    public string UserId { get; set; } = string.Empty;
    public IProgress<(double ParseProgress, double SaveProgress)> Progress { get; set; } = new Progress<(double, double)>();
}

public class UploadFileCommandValidator : AbstractValidator<UploadFileCommand>
{
    public UploadFileCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithMessage("UserId is required.");

        RuleFor(x => x.File)
            .NotNull()
            .WithMessage("File is required.");

        RuleFor(x => x.File)
            .Must(file => file?.Length > 0)
            .When(x => x.File != null)
            .WithMessage("File is empty.");
    }
}

/// <summary>
/// The service responsible for handling Excel file operations.
/// UploadFileCommandHandler handles the UploadFileCommand request
/// </summary>
/// <param name="excelService">Service for processing Excel files</param>
/// <param name="vectorDbRepository">Repository for vector database operations</param>
/// <param name="logger">Logger for operation tracking</param>
/// <param name="hubContext">SignalR hub context for reporting progress to the client on parsing and saving</param>
/// <param name="documentStore">Postgres record of who owns each document</param>
public class UploadFileCommandHandler(
    IExcelFileService _excelService,
    IVectorDbRepository _vectorDbRepository,
    ILogger<UploadFileCommandHandler> _logger,
    IProgressHubWrapper _hubContext,
    IDocumentStore _documentStore
) : IRequestHandler<UploadFileCommand, string?>
{
    #region Log Message Constants
    private const string LogFailedRecordingOwner = "Failed to record the owner of {Filename}; removed its stored rows.";
    private const string LogTimeSaveTaken = "Time taken to save document: {Time}ms";
    private const string LogTimeParseTaken = "Time taken to prepare excel file: {Time}ms";
    private const string LogPreparingExcelFile = "Preparing excel file {FileName} for LLM.";
    private const string LogSavingDocument = "Saving file {Filename} to the vector database.";
    private const string LogFailedToPrepareExcelFile = "Failed to prepare excel file {FileName} for LLM.";
    private const string LogFailedSavingVectorDb = "Failed to save file {Filename} to the vector database.";
    private const string LogSavedDocumentSuccess = "Success: Saved file {Filename} with id {DocumentId} to the vector database.";
    #endregion

    /// <summary>
    /// Handles the UploadFileCommand request. Prepares the excel file for the LLM and saves it to the vector database.
    /// Parses the excel file and computes the embedding of each row with the LLM.
    /// Saves the way the LLM computes the embedding of all the rows of each excel file in the database
    /// </summary>
    /// <param name="request">The upload file command containing the file and progress tracker</param>
    /// <param name="cancellationToken">Cancellation token for operation cancellation</param>
    /// <returns>
    /// DocumentId? string. If it is null, the operation failed either at the parsing stage
    /// or the saving to the vector db stage
    /// </returns>
    public async Task<string?> Handle(
        UploadFileCommand request, 
        CancellationToken cancellationToken = default
    )
    {
        var progress = new Progress<(
            double ParseProgress, 
            double SaveProgress
        )>(
            async report =>
                await _hubContext.SendProgress(
                    request.UserId,
                    report.ParseProgress, 
                    report.SaveProgress, 
                    cancellationToken
                )
        );

        var summarizedExcelData = await PrepareExcelFileAsync(
            file: request.File!, 
            progress: progress, 
            cancellationToken: cancellationToken
        );

        return summarizedExcelData is null 
            ? null 
            : await SaveToVectorDatabaseAsync(
                data: summarizedExcelData, 
                userId: request.UserId,
                fileName: request.File!.FileName, 
                progress: progress, 
                cancellationToken: cancellationToken
            );
    }

    private async Task<SummarizedExcelData?> PrepareExcelFileAsync(
        IFormFile file, 
        IProgress<(double, double)> progress, 
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace(LogPreparingExcelFile, file.FileName);
        var stopwatch = Now;
        var summarizedExcelData = await _excelService.PrepareExcelFileForLLMAsync(
            file: file, 
            progress: progress, 
            cancellationToken: cancellationToken
        );
        stopwatch.Stop();
        _logger.LogTrace(LogTimeParseTaken, stopwatch.ElapsedMilliseconds);
        
        if (summarizedExcelData is null) 
            _logger.LogInformation(LogFailedToPrepareExcelFile, file.FileName);

        return summarizedExcelData;
    }

    private async Task<string?> SaveToVectorDatabaseAsync(
        SummarizedExcelData data, 
        string userId,
        string fileName, 
        IProgress<(double, double)> progress, 
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace(LogSavingDocument, fileName);
        var stopwatch = Now;
        // Ids are random and made here, never taken from the client, so they
        // can't be guessed and two uploads of the same file never collide.
        var newDocumentId = Guid.NewGuid();
        var documentId = await _vectorDbRepository.SaveDocumentAsync(
            data, 
            userId,
            newDocumentId.ToString(),
            progress, 
            cancellationToken
        );           
        stopwatch.Stop();
        _logger.LogTrace(LogTimeSaveTaken, stopwatch.ElapsedMilliseconds);

        if (string.IsNullOrEmpty(documentId))
        {
            _logger.LogInformation(LogFailedSavingVectorDb, fileName);
            return null;
        }

        try
        {
            // The ownership record is what makes the rows reachable; without it
            // every question about this document returns not found.
            await _documentStore.AddAsync(userId, newDocumentId, fileName, data.Rows?.Count ?? 0, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, LogFailedRecordingOwner, fileName);
            await _vectorDbRepository.DeleteDocumentAsync(userId, documentId, CancellationToken.None);
            return null;
        }

        _logger.LogInformation(LogSavedDocumentSuccess, fileName, documentId);
        return documentId;
    }

    private static Stopwatch Now => Stopwatch.StartNew();

    internal static string NewDocumentId() => Guid.NewGuid().ToString();
}