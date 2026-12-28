using System.ComponentModel.DataAnnotations;
using System.Net;
using AspNetConventions.Configuration.Options;
using AspNetConventions.ExceptionHandling;
using AspNetConventions.ExceptionHandling.Abstractions;
using AspNetConventions.ExceptionHandling.Mappers;
using AspNetConventions.ExceptionHandling.Models;
using AspNetConventions.Http.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.ExceptionHandling;

/// <summary>
/// Tests for the mappings registered with <c>ExceptionHandlingOptions.Map</c>.
/// </summary>
public class ExceptionMappingTests
{
    private const string DefaultMessage = "An unexpected error occurred.";

    private class DomainException(string message) : Exception(message);

    private class ConflictException(string message) : DomainException(message);

    private sealed class DuplicateEmailException(string message) : ConflictException(message);

    private sealed class ConflictMapper : ExceptionMapper<ConflictException>
    {
        public override ExceptionDescriptor MapException(ConflictException exception, RequestDescriptor httpContext)
            => new() { StatusCode = HttpStatusCode.Gone, Type = "CLASS_MAPPER" };
    }

    private sealed class FailingMapper(bool failOnCheck) : IExceptionMapper
    {
        public bool CanMapException(Exception exception, RequestDescriptor requestDescriptor)
            => failOnCheck ? throw new FormatException("mapper-failure") : true;

        public ExceptionDescriptor MapException(Exception exception, RequestDescriptor requestDescriptor)
            => throw new FormatException("mapper-failure");
    }

    private static Task<ExceptionDescriptor?> DescribeAsync(
        Exception exception, Action<ExceptionHandlingOptions> configure, bool includeDetails = false)
    {
        var options = new AspNetConventionOptions();
        options.Response.ErrorResponse.IncludeExceptionDetails = includeDetails;
        configure(options.ExceptionHandling);

        return DescribeAsync(exception, options);
    }

    private static Task<ExceptionDescriptor?> DescribeAsync(Exception exception, AspNetConventionOptions options)
    {
        var httpContext = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().BuildServiceProvider(),
        };

        return new ExceptionHandlingFactory(httpContext, options).BuildExceptionDescriptorAsync(exception);
    }

    [Fact]
    public void Map_IsChainable()
    {
        var options = new ExceptionHandlingOptions();

        Assert.Same(options, options.Map<DomainException>(HttpStatusCode.BadRequest));
        Assert.Same(options, options.Map<DomainException>(HttpStatusCode.BadRequest, exception => exception.Message));
    }

    [Fact]
    public void Map_NullMessageDelegate_Throws()
    {
        Func<DomainException, string?> message = null!;

        Assert.Throws<ArgumentNullException>(
            () => new ExceptionHandlingOptions().Map(HttpStatusCode.BadRequest, message));
    }

    [Theory]
    [InlineData(100, "between 200 and 599")]
    [InlineData(199, "between 200 and 599")]
    [InlineData(600, "between 200 and 599")]
    [InlineData(1000, "between 200 and 599")]
    [InlineData(204, "return NoContent()")]
    [InlineData(205, "cannot carry an error body")]
    [InlineData(304, "cannot carry an error body")]
    public void InvalidStatusCode_IsRejected_ByMapAndDefaultStatusCode(int statusCode, string expectedReason)
    {
        var code = (HttpStatusCode)statusCode;
        var options = new AspNetConventionOptions();

        var exceptions = new[]
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => options.ExceptionHandling.Map<DomainException>(code)),
            Assert.Throws<ArgumentOutOfRangeException>(
                () => options.ExceptionHandling.Map<DomainException>(code, _ => "message")),
            Assert.Throws<ArgumentOutOfRangeException>(
                () => options.Response.ErrorResponse.DefaultStatusCode = code),
        };

        Assert.All(exceptions, exception =>
        {
            Assert.Contains(expectedReason, exception.Message, StringComparison.Ordinal);
            Assert.Contains($"status code {statusCode}", exception.Message, StringComparison.Ordinal);
        });
        Assert.Contains("Map<DomainException>()", exceptions[0].Message, StringComparison.Ordinal);
        Assert.Contains("DefaultStatusCode", exceptions[2].Message, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.InternalServerError, options.Response.ErrorResponse.DefaultStatusCode);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(302)]
    [InlineData(400)]
    [InlineData(599)]
    public void ValidStatusCode_IsAccepted_ByMapAndDefaultStatusCode(int statusCode)
    {
        var code = (HttpStatusCode)statusCode;
        var options = new AspNetConventionOptions();

        options.ExceptionHandling.Map<DomainException>(code);
        options.Response.ErrorResponse.DefaultStatusCode = code;

        Assert.Equal(code, options.Response.ErrorResponse.DefaultStatusCode);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(302)]
    public async Task MappedBelow400_WithoutMessage_DoesNotUseTheReasonPhrase(int statusCode)
    {
        var descriptor = await DescribeAsync(
            new DomainException("secret"),
            options => options.Map<DomainException>((HttpStatusCode)statusCode));

        Assert.Equal(DefaultMessage, descriptor!.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailingClassMapper_ReturnsTheDefaultError(bool failOnCheck)
    {
        var exception = new DomainException("secret");

        var descriptor = await DescribeAsync(
            exception, options => options.Mappers.Add(new FailingMapper(failOnCheck)));

        Assert.Equal(HttpStatusCode.InternalServerError, descriptor!.StatusCode);
        Assert.Equal("UNEXPECTED_ERROR", descriptor.Type);
        Assert.Equal(DefaultMessage, descriptor.Message);
        Assert.Same(exception, descriptor.Exception);
    }

    [Fact]
    public async Task AfterMappingHook_NewDescriptor_GetsTheDefaults()
    {
        var exception = new DomainException("secret");

        var descriptor = await DescribeAsync(exception, options => options.Hooks.AfterMappingAsync =
            (_, _, _) => Task.FromResult(new ExceptionDescriptor { Message = "Try again later." }));

        Assert.Equal(HttpStatusCode.InternalServerError, descriptor!.StatusCode);
        Assert.Equal("UNEXPECTED_ERROR", descriptor.Type);
        Assert.Equal("Try again later.", descriptor.Message);
        Assert.Same(exception, descriptor.Exception);
    }

    [Fact]
    public async Task ClassMapper_WinsOverMap_EvenWhenLessSpecific()
    {
        var descriptor = await DescribeAsync(new DuplicateEmailException("secret"), options =>
        {
            options.Map<DuplicateEmailException>(HttpStatusCode.Conflict, "MAP");
            options.Mappers.Add(new ConflictMapper());
        });

        Assert.Equal(HttpStatusCode.Gone, descriptor!.StatusCode);
        Assert.Equal("CLASS_MAPPER", descriptor.Type);
    }

    [Fact]
    public async Task Map_WinsOverBuiltInMapper()
    {
        var descriptor = await DescribeAsync(
            new TimeoutException("secret"),
            options => options.Map<TimeoutException>(HttpStatusCode.BadGateway, "UPSTREAM"));

        Assert.Equal(HttpStatusCode.BadGateway, descriptor!.StatusCode);
        Assert.Equal("UPSTREAM", descriptor.Type);
    }

    [Fact]
    public async Task BuiltInMapper_StillHandlesTypesThatAreNotMapped()
    {
        var descriptor = await DescribeAsync(
            new ValidationException("secret"),
            options => options.Map<DomainException>(HttpStatusCode.Conflict));

        Assert.Equal(HttpStatusCode.BadRequest, descriptor!.StatusCode);
        Assert.Equal("VALIDATION_ERROR", descriptor.Type);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ValidationException_UsesTheDefaultValidationType(bool includeDetails)
    {
        var options = new AspNetConventionOptions();
        options.Response.ErrorResponse.IncludeExceptionDetails = includeDetails;
        options.Response.ErrorResponse.DefaultValidationType = "INVALID_INPUT";

        var builtIn = await DescribeAsync(new ValidationException("secret"), options);

        options.ExceptionHandling.Map<ValidationException>(HttpStatusCode.UnprocessableEntity, "MAPPED");
        var mapped = await DescribeAsync(new ValidationException("secret"), options);

        Assert.Equal(HttpStatusCode.BadRequest, builtIn!.StatusCode);
        Assert.Equal("INVALID_INPUT", builtIn.Type);
        Assert.Equal("MAPPED", mapped!.Type);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MostSpecificMapping_Wins_RegardlessOfOrder(bool baseFirst)
    {
        static void MapBase(ExceptionHandlingOptions options)
            => options.Map<DomainException>(HttpStatusCode.BadRequest, "BASE");

        static void MapDerived(ExceptionHandlingOptions options)
            => options.Map<ConflictException>(HttpStatusCode.Conflict, "DERIVED");

        void Configure(ExceptionHandlingOptions options)
        {
            if (baseFirst)
            {
                MapBase(options);
                MapDerived(options);
            }
            else
            {
                MapDerived(options);
                MapBase(options);
            }
        }

        // Not mapped itself, so the closest mapped base type is used
        var closest = await DescribeAsync(new DuplicateEmailException("secret"), Configure);
        var root = await DescribeAsync(new DomainException("secret"), Configure);

        Assert.Equal((HttpStatusCode.Conflict, "DERIVED"), (closest!.StatusCode!.Value, closest.Type));
        Assert.Equal((HttpStatusCode.BadRequest, "BASE"), (root!.StatusCode!.Value, root.Type));
    }

    [Fact]
    public async Task Map_DoesNotMatchBaseTypes()
    {
        var descriptor = await DescribeAsync(
            new DomainException("secret"),
            options => options.Map<ConflictException>(HttpStatusCode.Conflict, "DERIVED"));

        Assert.Equal(HttpStatusCode.InternalServerError, descriptor!.StatusCode);
        Assert.Equal("UNEXPECTED_ERROR", descriptor.Type);
        Assert.Equal(DefaultMessage, descriptor.Message);
    }

    [Fact]
    public async Task MappingTheSameTypeTwice_ReplacesTheWholeMapping()
    {
        var descriptor = await DescribeAsync(new DomainException("secret"), options => options
            .Map<DomainException>(HttpStatusCode.BadRequest, _ => "first", "FIRST")
            .Map<DomainException>(HttpStatusCode.NotFound));

        Assert.Equal(HttpStatusCode.NotFound, descriptor!.StatusCode);
        Assert.Equal("UNEXPECTED_ERROR", descriptor.Type);
        Assert.Equal("Not Found", descriptor.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OmittedType_UsesTheDefaultErrorType_NotTheClassName(bool withMessage)
    {
        var options = new AspNetConventionOptions();
        options.Response.ErrorResponse.IncludeExceptionDetails = false;
        options.Response.ErrorResponse.DefaultErrorType = "APP_ERROR";

        if (withMessage)
        {
            options.ExceptionHandling.Map<DuplicateEmailException>(HttpStatusCode.Conflict, _ => "Already in use.");
        }
        else
        {
            options.ExceptionHandling.Map<DuplicateEmailException>(HttpStatusCode.Conflict);
        }

        var descriptor = await DescribeAsync(new DuplicateEmailException("secret"), options);

        Assert.Equal("APP_ERROR", descriptor!.Type);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MessageDelegate_IsAlwaysSent(bool includeDetails)
    {
        var descriptor = await DescribeAsync(
            new DuplicateEmailException("secret"),
            options => options.Map<DomainException>(
                HttpStatusCode.Conflict, exception => $"Custom {exception.Message.Length}", "DUPLICATE"),
            includeDetails);

        Assert.Equal("Custom 6", descriptor!.Message);
        Assert.Equal("DUPLICATE", descriptor.Type);
    }

    [Theory]
    [InlineData(true, true, "secret")]
    [InlineData(true, false, "Not Found")]
    [InlineData(false, true, "secret")]
    [InlineData(false, false, "Not Found")]
    public async Task WithoutMessage_SendsExceptionMessage_OnlyWithDetails(
        bool nullDelegateResult, bool includeDetails, string expectedMessage)
    {
        var descriptor = await DescribeAsync(
            new DomainException("secret"),
            options =>
            {
                if (nullDelegateResult)
                {
                    options.Map<DomainException>(HttpStatusCode.NotFound, _ => null);
                }
                else
                {
                    options.Map<DomainException>(HttpStatusCode.NotFound);
                }
            },
            includeDetails);

        Assert.Equal(expectedMessage, descriptor!.Message);
    }

    [Fact]
    public async Task NonStandardStatusCode_WithoutMessage_UsesTheDefaultMessage()
    {
        var descriptor = await DescribeAsync(
            new DomainException("secret"),
            options => options.Map<DomainException>((HttpStatusCode)599));

        Assert.Equal(DefaultMessage, descriptor!.Message);
    }

    [Fact]
    public void Clone_InheritsMappings_AndIsIndependent()
    {
        var original = new ExceptionHandlingOptions().Map<DomainException>(HttpStatusCode.BadRequest, "ORIGINAL");

        var clone = (ExceptionHandlingOptions)original.Clone();
        clone.Map<DomainException>(HttpStatusCode.Conflict, "CLONE");
        clone.Map<TimeoutException>(HttpStatusCode.BadGateway);
        original.Map<KeyNotFoundException>(HttpStatusCode.NotFound);

        static HttpStatusCode? Resolve(ExceptionHandlingOptions options, Exception exception)
            => options.GetExceptionMapper(exception, null!).MapException(exception, null!).StatusCode;

        Assert.Equal(HttpStatusCode.BadRequest, Resolve(original, new DomainException("")));
        Assert.Equal(HttpStatusCode.Conflict, Resolve(clone, new DomainException("")));
        Assert.Equal(HttpStatusCode.BadRequest, Resolve((ExceptionHandlingOptions)original.Clone(), new DomainException("")));
        Assert.Equal(HttpStatusCode.GatewayTimeout, Resolve(original, new TimeoutException()));
        Assert.Null(Resolve(clone, new KeyNotFoundException()));
    }

    [Fact]
    public async Task ExcludeStatusCodes_AppliesToMappedStatusCodes()
    {
        static void Configure(ExceptionHandlingOptions options)
        {
            options.Map<DomainException>(HttpStatusCode.NotFound);
            options.ExcludeStatusCodes.Add(HttpStatusCode.NotFound);
        }

        Assert.Null(await DescribeAsync(new DomainException("secret"), Configure));
        Assert.NotNull(await DescribeAsync(new Exception("secret"), Configure));
    }

    [Fact]
    public void ExcludeException_WinsOverMap()
    {
        var options = new AspNetConventionOptions();
        options.ExceptionHandling.Map<DuplicateEmailException>(HttpStatusCode.Conflict);
        options.ExceptionHandling.ExcludeException.Add(typeof(DomainException));
        var httpContext = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().BuildServiceProvider(),
        };

        Assert.False(new ExceptionHandlingFactory(httpContext, options)
            .ShouldHandleException(new DuplicateEmailException("secret")));
    }

    [Fact]
    public async Task Hooks_ReceiveTheMapperAndTheCompletedDescriptor()
    {
        IExceptionMapper? before = null;
        IExceptionMapper? after = null;
        string? message = null;

        var descriptor = await DescribeAsync(new DomainException("secret"), options =>
        {
            options.Map<DomainException>(HttpStatusCode.NotFound);
            options.Hooks.BeforeMappingAsync = (mapper, _) =>
            {
                before = mapper;
                return Task.FromResult(mapper);
            };
            options.Hooks.AfterMappingAsync = (result, mapper, _) =>
            {
                after = mapper;
                message = result.Message;
                result.Type = "FROM_HOOK";
                return Task.FromResult(result);
            };
        });

        Assert.NotNull(before);
        Assert.True(before.CanMapException(new DuplicateEmailException(""), null!));
        Assert.False(before.CanMapException(new TimeoutException(), null!));
        Assert.Same(before, after);
        Assert.Equal("Not Found", message);
        Assert.Equal("FROM_HOOK", descriptor!.Type);
    }

    [Fact]
    public async Task BeforeMappingHook_CanReplaceTheMapping()
    {
        var descriptor = await DescribeAsync(new ConflictException("secret"), options =>
        {
            options.Map<ConflictException>(HttpStatusCode.NotFound);
            options.Hooks.BeforeMappingAsync = (_, _) => Task.FromResult<IExceptionMapper>(new ConflictMapper());
        });

        Assert.Equal("CLASS_MAPPER", descriptor!.Type);
        Assert.Equal(DefaultMessage, descriptor.Message);
    }

    [Fact]
    public async Task ShouldHandleHook_CanDeclineAMappedException()
    {
        Assert.Null(await DescribeAsync(new DomainException("secret"), options =>
        {
            options.Map<DomainException>(HttpStatusCode.NotFound);
            options.Hooks.ShouldHandleAsync = (_, _) => Task.FromResult(false);
        }));
    }
}
