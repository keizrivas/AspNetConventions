using System.Net;
using AspNetConventions.ExceptionHandling.Models;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AspNetConventions.Tests.ExceptionHandling;

public class ExceptionDescriptorTests
{
    [Fact]
    public void Defaults_NullablePropertiesAreNull_ShouldLog_True_LogLevel_Error()
    {
        var descriptor = new ExceptionDescriptor();

        Assert.Null(descriptor.StatusCode);
        Assert.Null(descriptor.Type);
        Assert.Null(descriptor.Message);
        Assert.Null(descriptor.Value);
        Assert.Null(descriptor.Exception);
        Assert.True(descriptor.ShouldLog);
        Assert.Equal(LogLevel.Error, descriptor.LogLevel);
    }

    [Fact]
    public void GenericVariant_ExposesStronglyTypedValue()
    {
        var descriptor = new ExceptionDescriptor<ValidationErrors>
        {
            StatusCode = HttpStatusCode.BadRequest,
            Type = "VALIDATION_ERROR",
            Value = new ValidationErrors { Field = "email", Message = "Required" }
        };

        Assert.Equal(HttpStatusCode.BadRequest, descriptor.StatusCode);
        Assert.IsType<ValidationErrors>(descriptor.Value);
        Assert.Equal("email", descriptor.Value.Field);
    }

    [Fact]
    public void GenericVariant_SharesValueWithBaseDescriptor()
    {
        var errors = new ValidationErrors { Field = "email", Message = "Required" };
        var descriptor = new ExceptionDescriptor<ValidationErrors> { Value = errors };

        // The library reads descriptors through the base type
        ExceptionDescriptor baseDescriptor = descriptor;
        Assert.Same(errors, baseDescriptor.Value);

        var replacement = new ValidationErrors { Field = "name", Message = "Too long" };
        baseDescriptor.Value = replacement;
        Assert.Same(replacement, descriptor.Value);

        // A base value of another type reads as default through the typed property
        baseDescriptor.Value = "not a ValidationErrors";
        Assert.Null(descriptor.Value);
    }

    private record ValidationErrors
    {
        public string Field { get; init; } = "";
        public string Message { get; init; } = "";
    }
}
