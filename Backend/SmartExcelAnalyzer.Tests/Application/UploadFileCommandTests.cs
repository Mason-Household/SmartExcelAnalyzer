using Moq;
using FluentAssertions;
using Persistence.Hubs;
using Application.Commands;
using Application.Services;
using Domain.Persistence.DTOs;
using Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using FluentValidation.TestHelper;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;

namespace SmartExcelAnalyzer.Tests.Application;

public class UploadFileCommandTests
{
    public class UploadFileCommandValidatorTests
    {
        private readonly UploadFileCommandValidator _validator = new();
        
        [Fact]
        public void Validate_WhenFileIsNull_ShouldHaveValidationError()
        {
            var command = new UploadFileCommand { File = null! };
            var result = _validator.TestValidate(command);
            result
                .ShouldHaveValidationErrorFor(x => x.File)
                .WithErrorMessage("File is required.");
        }

        [Fact]
        public void Validate_WhenFileIsNotNullButEmpty_ShouldHaveValidationError()
        {
            var fileMock = new Mock<IFormFile>();
            fileMock.Setup(f => f.Length).Returns(0);
            var command = new UploadFileCommand { File = fileMock.Object, UserId = "alice" };
            var result = _validator.TestValidate(command);
            result
                .ShouldHaveValidationErrorFor(x => x.File)
                .WithErrorMessage("File is empty.");
        }

        [Fact]
        public void Validate_WhenFileIsValid_ShouldNotHaveValidationError()
        {
            var fileMock = new Mock<IFormFile>();
            fileMock.Setup(f => f.Length).Returns(1024); // 1KB file
            var command = new UploadFileCommand { File = fileMock.Object, UserId = "alice" };
            var result = _validator.TestValidate(command);
            result.ShouldNotHaveAnyValidationErrors();
        }
    }

    public class UploadFileCommandHandlerTests
    {
        private readonly Mock<IClientProxy> _clientProxyMock = new();
        private readonly Mock<IExcelFileService> _excelServiceMock = new();
        private readonly Mock<IProgressHubWrapper> _hubWrapperMock = new();
        private readonly Mock<IHubContext<ProgressHub>> _hubContextMock = new();
        private readonly Mock<IVectorDbRepository> _vectorDbRepositoryMock = new();
        private readonly Mock<ILogger<UploadFileCommandHandler>> _loggerMock = new();
        private readonly Mock<IDocumentStore> _documentStoreMock = new();
        private UploadFileCommandHandler Sut => new(_excelServiceMock.Object, _vectorDbRepositoryMock.Object, _loggerMock.Object, _hubWrapperMock.Object, _documentStoreMock.Object);

        public UploadFileCommandHandlerTests()
        {
            _hubContextMock.Setup(h => h.Clients.All).Returns(_clientProxyMock.Object);
        }

        [Fact]
        public async Task Handle_WhenExcelServiceReturnsNull_ShouldReturnNull()
        {
            var command = new UploadFileCommand { File = Mock.Of<IFormFile>(), UserId = "alice" };
            _excelServiceMock.Setup(x => x.PrepareExcelFileForLLMAsync(It.IsAny<IFormFile>(), It.IsAny<IProgress<(double, double)>?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((SummarizedExcelData)null!);

            var result = await Sut.Handle(command, CancellationToken.None);

            result.Should().BeNull();
            _vectorDbRepositoryMock.Verify(x => x.SaveDocumentAsync(It.IsAny<SummarizedExcelData>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IProgress<(double, double)>?>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Handle_WhenVectorDbRepositoryReturnsNull_ShouldReturnNull()
        {
            var command = new UploadFileCommand { File = Mock.Of<IFormFile>(), UserId = "alice" };
            var summarizedData = new SummarizedExcelData();
            _excelServiceMock.Setup(x => x.PrepareExcelFileForLLMAsync(It.IsAny<IFormFile>(), It.IsAny<IProgress<(double, double)>?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(summarizedData);
            _vectorDbRepositoryMock.Setup(x => x.SaveDocumentAsync(It.IsAny<SummarizedExcelData>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IProgress<(double, double)>?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string)null!);

            var result = await Sut.Handle(command, CancellationToken.None);
            result.Should().BeNull();
        }

        [Fact]
        public async Task Handle_WhenSuccessful_ShouldReturnDocumentId()
        {
            var command = new UploadFileCommand { File = Mock.Of<IFormFile>(), UserId = "alice" };
            var summarizedData = new SummarizedExcelData();
            var expectedDocumentId = "test-document-id";
            _excelServiceMock.Setup(x => x.PrepareExcelFileForLLMAsync(It.IsAny<IFormFile>(), It.IsAny<IProgress<(double, double)>?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(summarizedData);
            _vectorDbRepositoryMock.Setup(x => x.SaveDocumentAsync(It.IsAny<SummarizedExcelData>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IProgress<(double, double)>?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(expectedDocumentId);

            var result = await Sut.Handle(command, CancellationToken.None);

            result.Should().NotBeNull();
            result.Should().Be(expectedDocumentId);
        }

        [Fact]
        public async Task Handle_ShouldReportProgress()
        {
            var progressReported = false;
            var expectedDocumentId = "test-document-id";
            var summarizedData = new SummarizedExcelData();
            var command = new UploadFileCommand { File = Mock.Of<IFormFile>(), UserId = "alice" };
            _clientProxyMock.Setup(x => x.SendCoreAsync(
                "ReceiveProgress",
                It.IsAny<object[]?>()!,
                It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            _hubContextMock
                .Setup(x => x.Clients.All)
                .Returns(_clientProxyMock.Object);
            _excelServiceMock
                .Setup(x => x.PrepareExcelFileForLLMAsync(
                    It.IsAny<IFormFile>(), 
                    It.IsAny<IProgress<(double, double)>?>(), 
                    It.IsAny<CancellationToken>()))
                .Callback<IFormFile, IProgress<(double, double)>?, CancellationToken>((_, progress, _) =>
                {
                    progress?.Report((0.5, 0.5));
                    progressReported = true;
                })
                .ReturnsAsync(summarizedData);

            _vectorDbRepositoryMock
                .Setup(x => x.SaveDocumentAsync(
                    It.IsAny<SummarizedExcelData>(), It.IsAny<string>(), It.IsAny<string>(), 
                    It.IsAny<IProgress<(double, double)>?>(), 
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(expectedDocumentId);

            var result = await Sut.Handle(command, CancellationToken.None);

            result.Should().Be(expectedDocumentId);
            progressReported.Should().BeTrue();
        }
    
        [Fact]
        public async Task Handle_SendsProgressOnlyToTheUploadingUser()
        {
            var reported = new TaskCompletionSource<string>();
            var command = new UploadFileCommand { File = Mock.Of<IFormFile>(), UserId = "alice" };
            _hubWrapperMock
                .Setup(h => h.SendProgress(It.IsAny<string>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<CancellationToken>()))
                .Callback<string, double, double, CancellationToken>((userId, _, _, _) => reported.TrySetResult(userId))
                .Returns(Task.CompletedTask);
            _excelServiceMock
                .Setup(x => x.PrepareExcelFileForLLMAsync(It.IsAny<IFormFile>(), It.IsAny<IProgress<(double, double)>?>(), It.IsAny<CancellationToken>()))
                .Callback<IFormFile, IProgress<(double, double)>?, CancellationToken>((_, progress, _) => progress?.Report((0.5, 0)))
                .ReturnsAsync((SummarizedExcelData)null!);

            await Sut.Handle(command, CancellationToken.None);

            // System.Progress<T> reports on the thread pool, so wait for the callback.
            (await reported.Task.WaitAsync(TimeSpan.FromSeconds(5))).Should().Be("alice");
        }
    }
}
