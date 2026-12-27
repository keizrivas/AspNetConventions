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
