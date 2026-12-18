using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Todo.Exceptions;

namespace Todo.Tests;

public class GlobalExceptionHandlerTests
{
    private const string GenericMessage = "An unexpected error occurred.";

    [Test]
    public async Task ERR_01_02_DuplicateEmailReturnsConflictAndLogsWarning()
    {
        var logger = new Mock<ILogger<GlobalExceptionHandler>>();
        var exception = new DuplicateEmailException("Email already exists.");

        await AssertResponse(logger, exception, 409, exception.Message);

        VerifyLog(logger, LogLevel.Warning, null, "Registration failed: duplicate email.");
    }

    [Test]
    public async Task ERR_03_07_UnexpectedFailureReturnsSanitizedResponseAndLogsError()
    {
        var logger = new Mock<ILogger<GlobalExceptionHandler>>();
        var exception = new InvalidOperationException("internal test detail");

        await AssertResponse(logger, exception, 500, GenericMessage);

        VerifyLog(logger, LogLevel.Error, exception, GenericMessage);
    }

    [Test]
    public Task ERR_04_InvalidTodoArgumentReturnsSanitizedBadRequest() =>
        AssertResponse(new Mock<ILogger<GlobalExceptionHandler>>(),
            new TodoValidationException("Internal validation detail.", "Title"), 400, "Invalid Todo input.");

    [Test]
    public Task UnrelatedArgumentExceptionReturnsGenericError() =>
        AssertResponse(new Mock<ILogger<GlobalExceptionHandler>>(),
            new ArgumentException("Internal argument failure."), 500, GenericMessage);

    [Test]
    public Task ERR_05_UnmappedDbUpdateExceptionReturnsGenericError() =>
        AssertResponse(new Mock<ILogger<GlobalExceptionHandler>>(),
            new DbUpdateException("Internal database failure."), 500, GenericMessage);

    [Test]
    public Task ERR_06_EmailNotFoundExceptionCurrentlyReturnsGenericError() =>
        AssertResponse(new Mock<ILogger<GlobalExceptionHandler>>(),
            new EmailNotFoundException("Internal lookup failure."), 500, GenericMessage);

    [Test]
    public async Task ERR_10_StartedResponseIsLeftIntact()
    {
        var logger = new Mock<ILogger<GlobalExceptionHandler>>();
        var feature = new Mock<IHttpResponseFeature>(MockBehavior.Strict);
        feature.SetupGet(f => f.HasStarted).Returns(true);
        var features = new FeatureCollection();
        features.Set(feature.Object);
        var context = new DefaultHttpContext(features);

        var handled = await new GlobalExceptionHandler(logger.Object)
            .TryHandleAsync(context, new InvalidOperationException(), CancellationToken.None);

        Assert.That(handled, Is.False);
        feature.VerifyGet(f => f.HasStarted, Times.Once);
        feature.VerifyNoOtherCalls();
        logger.VerifyNoOtherCalls();
    }

    [Test]
    public void ERR_11_CanceledResponseWritePropagatesCancellation()
    {
        var logger = new Mock<ILogger<GlobalExceptionHandler>>();
        var canceled = new CancellationToken(canceled: true);
        using var body = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Response.Body = body;

        Assert.CatchAsync<OperationCanceledException>(() =>
            new GlobalExceptionHandler(logger.Object)
                .TryHandleAsync(context, new InvalidOperationException(), canceled).AsTask());

        Assert.That(body.Length, Is.Zero);
    }

    private static async Task AssertResponse(Mock<ILogger<GlobalExceptionHandler>> logger, Exception exception,
        int expectedStatus, string expectedMessage)
    {
        using var body = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Response.Body = body;

        var handled = await new GlobalExceptionHandler(logger.Object)
            .TryHandleAsync(context, exception, CancellationToken.None);

        Assert.That(handled, Is.True);
        Assert.That(context.Response.StatusCode, Is.EqualTo(expectedStatus));
        body.Position = 0;
        using var json = await JsonDocument.ParseAsync(body);
        Assert.That(json.RootElement.EnumerateObject().Select(property => property.Name), Is.EqualTo(new[] { "message" }));
        Assert.That(json.RootElement.GetProperty("message").GetString(), Is.EqualTo(expectedMessage));
    }

    private static void VerifyLog(Mock<ILogger<GlobalExceptionHandler>> logger, LogLevel level,
        Exception? exception, string message) =>
        logger.Verify(l => l.Log(level, It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => state != null && state.ToString() == message), exception,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
}
