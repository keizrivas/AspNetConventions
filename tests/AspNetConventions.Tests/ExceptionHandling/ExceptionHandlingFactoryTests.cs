using AspNetConventions.Configuration.Options;
using AspNetConventions.ExceptionHandling;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.ExceptionHandling;

public class ExceptionHandlingFactoryTests
{
    private static ExceptionHandlingFactory CreateFactory(
        Action<AspNetConventionOptions>? configure = null,
        bool requestAborted = false)
    {
        var options = new AspNetConventionOptions();
        configure?.Invoke(options);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().BuildServiceProvider(),
            RequestAborted = new CancellationToken(requestAborted),
        };

        return new ExceptionHandlingFactory(httpContext, options);
    }

    [Fact]
    public void ExcludeException_ExcludesDerivedTypes()
    {
        var factory = CreateFactory(options =>
            options.ExceptionHandling.ExcludeException.Add(typeof(OperationCanceledException)));

        Assert.False(factory.ShouldHandleException(new OperationCanceledException()));
        Assert.False(factory.ShouldHandleException(new TaskCanceledException()));
        Assert.True(factory.ShouldHandleException(new TimeoutException()));
    }

    [Fact]
    public void ExcludeException_DoesNotExcludeBaseTypes()
    {
        var factory = CreateFactory(options =>
            options.ExceptionHandling.ExcludeException.Add(typeof(TaskCanceledException)));

        Assert.False(factory.ShouldHandleException(new TaskCanceledException()));
        Assert.True(factory.ShouldHandleException(new OperationCanceledException()));
    }

    [Theory]
    [InlineData(typeof(OperationCanceledException), true, false)]
    [InlineData(typeof(TaskCanceledException), true, false)]
    [InlineData(typeof(OperationCanceledException), false, true)]
    [InlineData(typeof(TimeoutException), true, true)]
    public void ClientDisconnect_IsNotHandled(Type exceptionType, bool requestAborted, bool expectedHandled)
    {
        var factory = CreateFactory(requestAborted: requestAborted);
        var exception = (Exception)Activator.CreateInstance(exceptionType)!;

        Assert.Equal(expectedHandled, factory.ShouldHandleException(exception));
    }
}
