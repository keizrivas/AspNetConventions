namespace AspNetConventions.Configuration.Options
{
    /// <summary>
    /// The options a Minimal API route group can override in
    /// <see cref="AspNetConventionsExtensions.WithAspNetConventions"/>.
    /// </summary>
    /// <remarks>
    /// JSON options are not part of this interface: ASP.NET Core uses one set of JSON options for every Minimal API
    /// endpoint, so they are configured in <see cref="AspNetConventionsExtensions.AddMinimalApiConventions"/> and
    /// cannot differ between groups.
    /// </remarks>
    public interface IMinimalApiGroupOptions
    {
        /// <summary>
        /// Gets the route naming convention options.
        /// </summary>
        RouteConventionOptions Route { get; }

        /// <summary>
        /// Gets the response formatting options.
        /// </summary>
        ResponseFormattingOptions Response { get; }

        /// <summary>
        /// Gets the exception handling options.
        /// </summary>
        ExceptionHandlingOptions ExceptionHandling { get; }
    }
}
