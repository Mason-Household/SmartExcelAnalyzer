using Moq;
using MediatR;
using System.Text;
using API.Controllers;
using FluentAssertions;
using Persistence.Hubs;
using Application.Queries;
using Application.Commands;
using Domain.Persistence.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace SmartExcelAnalyzer.Tests.API.Controllers;

public class AnalysisControllerTests
{
    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly Mock<IProgressHubWrapper> _hubWrapperMock = new();
    private AnalysisController Sut => CreateController(userId: "alice");

    private AnalysisController CreateController(string? userId)
    {
        var claims = userId is null ? Array.Empty<Claim>() : [new Claim("sub", userId)];
        return new(_mediatorMock.Object, _hubWrapperMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) }
            }
        };
    }

    [Fact]
    public async Task SubmitQuery_ReturnsOkResult_WhenQueryIsValid()
    {
        var query = new SubmitQuery { Query = "test query", DocumentId = "doc1" };
        var expectedResult = new QueryAnswer { Answer = "test answer" };
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<SubmitQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResult);

        var result = await Sut.SubmitQuery(query);

        var okResult = Assert.IsType<OkObjectResult>(result);
        okResult.Value.Should().BeEquivalentTo(expectedResult);
    }

    [Fact]
    public async Task UploadFile_ReturnsOkResult_WhenFileIsValid()
    {
        var file = new FormFile(new MemoryStream(Encoding.UTF8.GetBytes("test file")), 0, 0, "file", "test.txt");
        var expectedResult = "doc1";
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<UploadFileCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResult);

        var result = await Sut.UploadFile(file);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var expectedObject = new { DocumentId = expectedResult };
        okResult.Value.Should().BeEquivalentTo(expectedObject);
    }

    [Fact]
    public async Task UploadFile_WhenNothingWasSaved_ReturnsAnError()
    {
        var file = new FormFile(new MemoryStream(Encoding.UTF8.GetBytes("test file")), 0, 0, "file", "test.txt");
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<UploadFileCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);

        var result = await Sut.UploadFile(file);

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
    }

    [Fact]
    public async Task UploadFile_PassesSignedInUserToUploadCommand()
    {
        var file = new FormFile(new MemoryStream(Encoding.UTF8.GetBytes("test file")), 0, 0, "file", "test.txt");
        UploadFileCommand? sent = null;
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<UploadFileCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<string?>, CancellationToken>((command, _) => sent = (UploadFileCommand)command)
            .ReturnsAsync("doc1");

        await Sut.UploadFile(file);

        sent.Should().NotBeNull();
        sent!.UserId.Should().Be("alice");
    }

    [Fact]
    public async Task UploadFile_WithoutSignedInUser_ReturnsUnauthorized()
    {
        var file = new FormFile(new MemoryStream(Encoding.UTF8.GetBytes("test file")), 0, 0, "file", "test.txt");

        var result = await CreateController(userId: null).UploadFile(file);

        result.Should().BeOfType<UnauthorizedResult>();
        _mediatorMock.Verify(m => m.Send(It.IsAny<UploadFileCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SubmitQuery_UsesSignedInUser_NotAnythingFromTheRequest()
    {
        var query = new SubmitQuery { Query = "q", DocumentId = "doc1", UserId = "mallory" };
        SubmitQuery? sent = null;
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<SubmitQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<QueryAnswer?>, CancellationToken>((q, _) => sent = (SubmitQuery)q)
            .ReturnsAsync(new QueryAnswer { Answer = "a" });

        await Sut.SubmitQuery(query);

        sent!.UserId.Should().Be("alice");
    }

    [Fact]
    public async Task SubmitQuery_ReturnsNotFound_WhenDocumentIsNotTheUsers()
    {
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<SubmitQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((QueryAnswer?)null);

        var result = await Sut.SubmitQuery(new SubmitQuery { Query = "q", DocumentId = "someone-elses" });

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task SubmitQuery_WithoutSignedInUser_ReturnsUnauthorized()
    {
        var result = await CreateController(userId: null).SubmitQuery(new SubmitQuery { Query = "q", DocumentId = "d" });

        result.Should().BeOfType<UnauthorizedResult>();
        _mediatorMock.Verify(m => m.Send(It.IsAny<SubmitQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void SubmitQuery_UserIdIsNeverReadFromJson()
    {
        var query = System.Text.Json.JsonSerializer.Deserialize<SubmitQuery>(
            "{\"query\":\"q\",\"documentId\":\"d\",\"userId\":\"mallory\"}",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        query!.UserId.Should().BeEmpty();
    }

    [Fact]
    public async Task ListDocuments_SendsTheTokensUser()
    {
        IReadOnlyList<DocumentSummary> docs = [new(Guid.NewGuid(), "a.xlsx", 2, DateTimeOffset.UnixEpoch)];
        _mediatorMock
            .Setup(m => m.Send(new ListDocuments("alice"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(docs);

        var result = await Sut.ListDocuments();

        result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeSameAs(docs);
    }

    [Fact]
    public async Task ListDocuments_WithoutSignedInUser_ReturnsUnauthorized()
    {
        (await CreateController(userId: null).ListDocuments()).Should().BeOfType<UnauthorizedResult>();
        _mediatorMock.Verify(m => m.Send(It.IsAny<ListDocuments>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(true, typeof(NoContentResult))]
    [InlineData(false, typeof(NotFoundObjectResult))]
    public async Task DeleteDocument_MapsResult(bool deleted, Type expected)
    {
        var id = Guid.NewGuid();
        _mediatorMock
            .Setup(m => m.Send(new DeleteDocument("alice", id), It.IsAny<CancellationToken>()))
            .ReturnsAsync(deleted);

        (await Sut.DeleteDocument(id)).Should().BeOfType(expected);
    }

    [Fact]
    public async Task DeleteDocument_WithoutSignedInUser_ReturnsUnauthorized()
    {
        (await CreateController(userId: null).DeleteDocument(Guid.NewGuid())).Should().BeOfType<UnauthorizedResult>();
        _mediatorMock.Verify(m => m.Send(It.IsAny<DeleteDocument>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
