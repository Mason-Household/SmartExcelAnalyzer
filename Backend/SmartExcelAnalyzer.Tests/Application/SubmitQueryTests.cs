using Moq;
using FluentAssertions;
using Application.Queries;
using Domain.Persistence;
using Domain.Persistence.DTOs;
using Persistence.Repositories;
using FluentValidation.TestHelper;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using SmartExcelAnalyzer.Tests.TestUtilities;

namespace SmartExcelAnalyzer.Tests.Application;

public class SubmitQueryTests
{
    public class SubmitQueryValidatorTests
    {
        private readonly SubmitQueryValidator _validator = new();

        [Fact]
        public void Validate_WhenQueryIsNull_ShouldHaveValidationError()
        {
            var query = new SubmitQuery { Query = null!, DocumentId = "doc1" };
            var result = _validator.TestValidate(query);
            result
                .ShouldHaveValidationErrorFor(x => x.Query)
                .WithErrorMessage("Query is required.");
        }

        [Fact]
        public void Validate_WhenQueryIsEmpty_ShouldHaveValidationError()
        {
            var query = new SubmitQuery { Query = "", DocumentId = "doc1" };
            var result = _validator.TestValidate(query);
            result
                .ShouldHaveValidationErrorFor(x => x.Query)
                .WithErrorMessage("Query is required.");
        }

        [Fact]
        public void Validate_WhenDocumentIdIsNull_ShouldHaveValidationError()
        {
            var query = new SubmitQuery { Query = "test", DocumentId = null! };
            var result = _validator.TestValidate(query);
            result
                .ShouldHaveValidationErrorFor(x => x.DocumentId)
                .WithErrorMessage("DocumentId is required.");
        }

        [Fact]
        public void Validate_WhenDocumentIdIsEmpty_ShouldHaveValidationError()
        {
            var query = new SubmitQuery { Query = "test", DocumentId = "" };
            var result = _validator.TestValidate(query);
            result
                .ShouldHaveValidationErrorFor(x => x.DocumentId)
                .WithErrorMessage("DocumentId is required.");
        }

        [Fact]
        public void Validate_WhenRelevantRowsCountIsNegative_ShouldHaveValidationError()
        {
            var query = new SubmitQuery { UserId = "alice", Query = "test", DocumentId = "doc1", RelevantRowsCount = -1 };
            var result = _validator.TestValidate(query);
            result
                .ShouldHaveValidationErrorFor(x => x.RelevantRowsCount)
                .WithErrorMessage("RelevantRowsCount must be greater than or equal to 0.");
        }

        [Fact]
        public void Validate_WhenAllFieldsAreValid_ShouldNotHaveValidationError()
        {
            var query = new SubmitQuery { UserId = "alice", Query = "test", DocumentId = "doc1", RelevantRowsCount = 5 };
            var result = _validator.TestValidate(query);
            result.ShouldNotHaveAnyValidationErrors();
        }

        [Fact]
        public void Validate_WhenRelevantRowsCountIsNull_ShouldNotHaveValidationError()
        {
            var query = new SubmitQuery { UserId = "alice", Query = "test", DocumentId = "doc1", RelevantRowsCount = null };
            var result = _validator.TestValidate(query);
            result.ShouldNotHaveAnyValidationErrors();
        }
    }

    public class SubmitQueryHandlerTests
    {
        private readonly Mock<ILLMRepository> _llmRepositoryMock = new();
        private readonly Mock<ILogger<SubmitQueryHandler>> _loggerMock = new();
        private readonly Mock<IVectorDbRepository> _vectorDbRepositoryMock = new();
        private readonly Mock<IDocumentStore> _documentStoreMock = new();
        private const string Doc1 = "0b6f2c3a-7d0e-4c55-9a2b-2f8d1c4e5a01";
        private SubmitQueryHandler Sut => new(_llmRepositoryMock.Object, _loggerMock.Object, _vectorDbRepositoryMock.Object, _documentStoreMock.Object);

        public SubmitQueryHandlerTests()
        {
            _documentStoreMock
                .Setup(x => x.GetAsync("alice", Guid.Parse(Doc1), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new OwnedDocument { Id = Guid.Parse(Doc1), UserId = "alice", FileName = "f.xlsx" });
        }

        [Fact]
        public async Task Handle_WhenDocumentBelongsToAnotherUser_ReturnsNullWithoutCallingTheModel()
        {
            var query = new SubmitQuery { UserId = "bob", Query = "test", DocumentId = Doc1 };

            var result = await Sut.Handle(query, CancellationToken.None);

            result.Should().BeNull();
            _llmRepositoryMock.Verify(x => x.QueryLLM(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            _vectorDbRepositoryMock.Verify(x => x.QueryVectorDataAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<float[]>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Handle_WhenDocumentIdIsNotAnId_ReturnsNull()
        {
            var query = new SubmitQuery { UserId = "alice", Query = "test", DocumentId = "../../etc" };

            (await Sut.Handle(query, CancellationToken.None)).Should().BeNull();
            _documentStoreMock.Verify(x => x.GetAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData("0B6F2C3A-7D0E-4C55-9A2B-2F8D1C4E5A01")]
        [InlineData("0b6f2c3a7d0e4c559a2b2f8d1c4e5a01")]
        public async Task Handle_WhenIdIsWrittenDifferently_UsesTheStoredForm(string documentId)
        {
            _llmRepositoryMock
                .Setup(x => x.QueryLLM("alice", Doc1, "test", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new QueryAnswer { Answer = "a" });

            var result = await Sut.Handle(new SubmitQuery { UserId = "alice", Query = "test", DocumentId = documentId }, CancellationToken.None);

            result.Should().NotBeNull();
            _llmRepositoryMock.Verify(x => x.QueryLLM("alice", Doc1, "test", It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Handle_WhenUserIdIsMissing_ReturnsNull()
        {
            var query = new SubmitQuery { Query = "test", DocumentId = Doc1 };

            (await Sut.Handle(query, CancellationToken.None)).Should().BeNull();
            _llmRepositoryMock.Verify(x => x.QueryLLM(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Handle_PassesTheOwnerToTheModelAndVectorSearch()
        {
            var query = new SubmitQuery { UserId = "alice", Query = "test", DocumentId = Doc1, RelevantRowsCount = 3 };
            _llmRepositoryMock
                .Setup(x => x.QueryLLM("alice", Doc1, "test", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new QueryAnswer { Answer = "a" });
            _llmRepositoryMock
                .Setup(x => x.ComputeEmbedding("test", It.IsAny<CancellationToken>()))
                .ReturnsAsync([1f]);

            await Sut.Handle(query, CancellationToken.None);

            _llmRepositoryMock.Verify(x => x.QueryLLM("alice", Doc1, "test", It.IsAny<CancellationToken>()), Times.Once);
            _vectorDbRepositoryMock.Verify(x => x.QueryVectorDataAsync("alice", Doc1, It.IsAny<float[]>(), 3, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Handle_WhenLLMQueryFails_ShouldReturnNull()
        {
            var query = new SubmitQuery { UserId = "alice", Query = "test", DocumentId = Doc1 };
            _llmRepositoryMock
                .Setup(x => x.QueryLLM(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((QueryAnswer)null!);

            var result = await Sut.Handle(query, CancellationToken.None);

            result.Should().BeNull();
            _loggerMock.VerifyLog(LogLevel.Warning, "Failed to query LLM");
        }

        [Fact]
        public async Task Handle_WhenLLMQuerySucceedsWithoutRelevantRows_ShouldReturnAnswer()
        {
            var query = new SubmitQuery { UserId = "alice", Query = "test", DocumentId = Doc1 };
            var expectedAnswer = new QueryAnswer { Answer = "Test answer" };
            _llmRepositoryMock
                .Setup(x => x.QueryLLM(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(expectedAnswer);

            var result = await Sut.Handle(query, CancellationToken.None);

            result.Should().NotBeNull();
            result!.Answer.Should().Be(expectedAnswer.Answer);
            result.RelevantRows.Should().BeEmpty();
        }

        [Fact]
        public async Task Handle_WhenVectorDbQueryFails_ShouldReturnNull()
        {
            var query = new SubmitQuery { UserId = "alice", Query = "test", DocumentId = Doc1, RelevantRowsCount = 25 };
            _llmRepositoryMock
                .Setup(x => x.QueryLLM(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((QueryAnswer)null!);
            _llmRepositoryMock
                .Setup(x => x.ComputeEmbedding(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync([1.0f, 2.0f, 3.0f]);
            _vectorDbRepositoryMock
                .Setup(x => x.QueryVectorDataAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<float[]>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))!
                .ReturnsAsync((SummarizedExcelData?)null);

            var result = await Sut.Handle(query, CancellationToken.None);

            result.Should().BeNull();
            _loggerMock.VerifyLog(LogLevel.Warning, "Failed to query");
        }

        [Fact]
        public async Task Handle_WhenEverythingSucceeds_ShouldReturnCompleteAnswer()
        {
            var query = new SubmitQuery { UserId = "alice", Query = "test", DocumentId = Doc1, RelevantRowsCount = 105 };
            var expectedAnswer = new QueryAnswer { Answer = "Test answer" };
            var row = new ConcurrentDictionary<string, object>();
            row.TryAdd("col1", "value1");
            var expectedRelevantRows = new ConcurrentBag<ConcurrentDictionary<string, object>> { row };
            _llmRepositoryMock
                .Setup(x => x.QueryLLM(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(expectedAnswer);
            _llmRepositoryMock
                .Setup(x => x.ComputeEmbedding(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync([1.0f, 2.0f, 3.0f]);
            _vectorDbRepositoryMock
                .Setup(x => x.QueryVectorDataAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<float[]>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new SummarizedExcelData { Rows = expectedRelevantRows });

            var result = await Sut.Handle(query, CancellationToken.None);

            result.Should().NotBeNull();
            result!.Answer.Should().Be(expectedAnswer.Answer);
            result.RelevantRows.Should().BeEquivalentTo(expectedRelevantRows);
        }
    }
}
