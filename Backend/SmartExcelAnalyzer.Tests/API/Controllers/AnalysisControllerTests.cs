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
using Microsoft.Extensions.Caching.Memory;

namespace SmartExcelAnalyzer.Tests.API.Controllers;

public class AnalysisControllerTests
{
    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly Mock<IProgressHubWrapper> _hubWrapperMock = new();
    private readonly Mock<IMemoryCache> _cacheMock = new();
    private AnalysisController Sut => CreateController(userId: "alice");

    private AnalysisController CreateController(string? userId)
    {
        var claims = userId is null ? Array.Empty<Claim>() : [new Claim("sub", userId)];
        return new(_mediatorMock.Object, _hubWrapperMock.Object, _cacheMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) }
            }
        };
    }

    public AnalysisControllerTests()
    {
        // IMemoryCache.Set is an extension method over CreateEntry, which returns
        // null on a bare mock and makes the controller throw.
        _cacheMock
            .Setup(c => c.CreateEntry(It.IsAny<object>()))
            .Returns(Mock.Of<ICacheEntry>());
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
    public async Task FinalizeUpload_SendsProgressOnlyToSignedInUser()
    {
        await Sut.FinalizeUpload(new global::API.DTOs.FinalizeUploadRequest { UploadId = "upload1" });

        _hubWrapperMock.Verify(h => h.SendProgress("alice", 100, 100, It.IsAny<CancellationToken>()), Times.Once);
    }
}
