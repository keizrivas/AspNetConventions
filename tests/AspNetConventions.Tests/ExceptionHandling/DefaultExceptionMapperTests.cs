using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security;
using AspNetConventions.ExceptionHandling.Mappers;
using Xunit;

namespace AspNetConventions.Tests.ExceptionHandling;

public class DefaultExceptionMapperTests
{
    private readonly DefaultExceptionMapper _mapper = new();

    public static TheoryData<Exception, HttpStatusCode, string> ExceptionMappings => new()
    {
        { new ValidationException("msg"),           HttpStatusCode.BadRequest,     "VALIDATION_ERROR" },
        { new NotImplementedException(),            HttpStatusCode.NotImplemented, "NOT_IMPLEMENTED" },
        { new TimeoutException(),                   HttpStatusCode.GatewayTimeout, "TIMEOUT" },
        { new TaskCanceledException(),              HttpStatusCode.ServiceUnavailable, "REQUEST_CANCELLED" },
        { new OperationCanceledException(),         HttpStatusCode.ServiceUnavailable, "OPERATION_CANCELLED" },
    };

    [Theory, MemberData(nameof(ExceptionMappings))]
    public void Maps_KnownException_ToExpectedStatusAndType(
        Exception exception, HttpStatusCode expectedStatus, string expectedType)
    {
        Assert.True(_mapper.CanMapException(exception, null!));

        var descriptor = _mapper.MapException(exception, null!);

        Assert.Equal(expectedStatus, descriptor.StatusCode);
        Assert.Equal(expectedType, descriptor.Type);
    }

    [Fact]
    public void Maps_ValidationException_ExtractsErrorsByMember()
    {
        var result = new ValidationResult("Required", ["Email"]);
        var exception = new ValidationException(result, null, null);

        var descriptor = _mapper.MapException(exception, null!);

        Assert.Equal(HttpStatusCode.BadRequest, descriptor.StatusCode);
        Assert.Equal("VALIDATION_ERROR", descriptor.Type);
        Assert.NotNull(descriptor.Value);
    }

    public static TheoryData<Exception> UnmappedExceptions => new()
    {
        new Exception("unhandled"),
        new ArgumentException("msg"),
        new ArgumentNullException("param"),
        new ArgumentOutOfRangeException("param"),
        new UnauthorizedAccessException(),
        new SecurityException(),
        new KeyNotFoundException(),
        new FileNotFoundException(),
        new DirectoryNotFoundException(),
        new InvalidOperationException(),
        new ObjectDisposedException("obj"),
    };

    [Theory, MemberData(nameof(UnmappedExceptions))]
    public void DoesNotMap_OtherExceptions_ReturnsNullStatusAndType(Exception exception)
    {
        Assert.False(_mapper.CanMapException(exception, null!));

        var descriptor = _mapper.MapException(exception, null!);

        Assert.Null(descriptor.StatusCode);
        Assert.Null(descriptor.Type);
    }
}
