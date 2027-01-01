# Configuration

Complete reference for all Route Standardization configuration options.

---

## RouteConventionOptions {#routeconventionoptions}

**Namespace:** `AspNetConventions.Configuration.Options`
**Accessed via:** [`options`{.code-left}](../configuration-reference.md#aspnetconventionoptions)`.Route`{.code-right}

Controls how route paths and parameters are transformed across all endpoint types.

| Property | Type | Default | Description |
|---|---|---|---|
| `IsEnabled` | `bool` | `true` | Enables or disables all route transformations |
| `CaseStyle` | [`CasingStyle`](#casingstyle) | `KebabCase` | The casing style applied to all route segments and parameters |
| `CaseConverter` | `ICaseConverter?` | `null` | A custom case converter. When set, takes precedence over `CaseStyle` |
| `MaxRouteTemplateLength` | `int` | `2048` | Maximum allowed route template length in characters. Templates exceeding this are rejected at startup |
| `Controllers` | [`ControllerRouteOptions`](#controllerrouteoptions) | `new()` | MVC Controller–specific route options |
| `RazorPages` | [`RazorPagesRouteOptions`](#razorpagesrouteoptions) | `new()` | Razor Pages–specific route options |
| `MinimalApi` | [`MinimalApiRouteOptions`](#minimalapirouteoptions) | `new()` | Minimal API–specific route options |
| `Hooks` | [`RouteConventionHooks`](#routeconventionhooks) | `new()` | Hooks for intercepting the route transformation pipeline |

### Disabling Route Standardization {#disabling-route-standardization}

```csharp "Program.cs"
builder.Services.AddControllers()
    .AddAspNetConventions(options =>
    {
        // Disables all route transformations
        options.Route.IsEnabled = false;
    });
```

---

## CasingStyle {#casingstyle}

**Namespace:** `AspNetConventions.Core.Enums`
**Accessed via:** [`options`{.code-left}](../configuration-reference.md#aspnetconventionoptions)`.`{.code-left .code-right}[`Route`{.code-left .code-right}](#routeconventionoptions)`.CaseStyle`{.code-right}

| Value | Index | Route example | Parameter example |
|---|---|---|---|
| `KebabCase` *(default)* | `0` | `/get-user-by-id` | `{user-id}` |
| `SnakeCase` | `1` | `/get_user_by_id` | `{user_id}` |
| `CamelCase` | `2` | `/getUserById` | `{userId}` |
| `PascalCase` | `3` | `/GetUserById` | `{UserId}` |


See [Custom Case Converter](../route-standardization.md#custom-case-converter) for more information about override the default `CasingStyle` options.

---

## ControllerRouteOptions {#controllerrouteoptions}

**Namespace:** `AspNetConventions.Configuration.Options.Route`
**Accessed via:** [`options`{.code-left}](../configuration-reference.md#aspnetconventionoptions)`.`{.code-left .code-right}[`Route`{.code-left .code-right}](#routeconventionoptions)`.Controllers`{.code-right}

| Property | Type | Default | Description |
|---|---|---|---|
| `IsEnabled` | `bool` | `true` | Enables or disables route transformations for MVC controllers |
| `RoutePrefix` | `string?` | `null` | Global prefix prepended to every non-absolute controller route template (e.g. `"api"` or `"api/v{version:apiVersion}"`). See [Global Route Prefix](../route-standardization.md#global-route-prefix) |
| `TransformParameterNames` | `bool` | `true` | Transforms route parameter names, and the names of bound controller properties, to the configured casing style |
| `TransformRouteTokens` | `bool` | `true` | Transforms route segment tokens  (e.g. `"[area]"`, `"[action]"`, `"[controller]"`, etc.) to the configured casing style |
| `PreserveExplicitBindingNames` | `bool` | `false` | When `true`, parameters with an explicit binding name are not transformed. Applies to controllers only. See [Preserving Explicit Names](./parameter-binding.md#preserve-explicit-binding-names-mvc) |
| `RemoveActionPrefixes` | `HashSet<string>` | `[]` | Action name prefixes stripped before the route is generated (e.g. `"Get"`, `"Post"`) |
| `RemoveActionSuffixes` | `HashSet<string>` | `[]` | Action name suffixes stripped before the route is generated (e.g. `"Async"`) |
| `ExcludeControllers` | `HashSet<string>` | `[]` | Controller names (without `"Controller"` suffix) excluded from transformation |
| `ExcludeAreas` | `HashSet<string>` | `[]` | Area names excluded from transformation |

**Example:**
```csharp
// Route prefix
options.Route.Controllers.RoutePrefix = "api";
// Remove action prefixes/suffixes
options.Route.Controllers.RemoveActionPrefixes.Add("Get");
options.Route.Controllers.RemoveActionPrefixes.Add("Post");
options.Route.Controllers.RemoveActionSuffixes.Add("Async");
// Exclude controllers and areas
options.Route.Controllers.ExcludeControllers.Add("Health");
options.Route.Controllers.ExcludeAreas.Add("Admin");
```
```
// Before: GET /api/profile/get-user/{user-id}
// After : GET /api/profile/user/{user-id}
```

---

## MinimalApiRouteOptions {#minimalapirouteoptions}

**Namespace:** `AspNetConventions.Configuration.Options.Route`
**Accessed via:** [`options`{.code-left}](../configuration-reference.md#aspnetconventionoptions)`.`{.code-left .code-right}[`Route`{.code-left .code-right}](#routeconventionoptions)`.MinimalApi`{.code-right}

| Property | Type | Default | Description |
|---|---|---|---|
| `IsEnabled` | `bool` | `true` | Enables or disables route transformations for Minimal API endpoints |
| `TransformRouteParameters` | `bool` | `true` | Transforms route parameter names to the configured casing style. Renamed parameters are described under their new names in OpenAPI documents |
| `TransformQueryParameters` | `bool` | `true` | Binds query string parameters from the configured casing style, like MVC: `int pageSize` binds from `?page-size=`. See [Query String Parameters](./parameter-binding.md#query-string-parameters-minimal-apis) |
| `PreserveExplicitBindingNames` | `bool` | `false` | When `true`, parameters with an explicit `[FromRoute(Name = "...")]` or `[FromQuery(Name = "...")]` binding name are not transformed |
| `ExcludeRoutePatterns` | `HashSet<string>` | `[]` | Route patterns excluded from transformation. Supports `*` wildcards. Matched against the full route, group prefixes included |
| `ExcludeTags` | `HashSet<string>` | `[]` | Endpoint tags excluded from transformation |

::: callout info title:"<u>Note:</u> Parameter Binding in Minimal APIs"
Minimal APIs bind route parameters by name. When `TransformRouteParameters` (enabled by default) renames `{userId}` to `{user-id}`, the renamed value is also exposed under its original name, so handler parameters keep binding without any extra attributes.
<br>See [Parameter Binding](./parameter-binding.md#minimal-apis-parameter-binding).
:::


**Keeping the original names**
Set [`TransformRouteParameters`](./configuration.md#minimalapirouteoptions) to `false` to leave every route parameter name as written:

```csharp
var api = app.MapGroup("api/v1").WithAspNetConventions(options => {
    options.Route.MinimalApi.TransformRouteParameters = false;
});

// GET api/v1/user-transactions/{userId}
api.MapGet("/UserTransactions/{userId}", (int userId) => Results.Ok(new { ... }));

```

**Excluding routes** 
`ExcludeRoutePatterns` entries are matched case-insensitively, ignoring leading and trailing slashes, against the full route template, including the prefixes of every enclosing group. With `app.MapGroup("api").WithAspNetConventions(...)`, `"api/metrics/*"` excludes `api/metrics/RequestCount`; use a leading wildcard such as `"*/metrics/*"` to match under any prefix.

**Example:**
```csharp
options.Route.MinimalApi.TransformRouteParameters = true;
options.Route.MinimalApi.PreserveExplicitBindingNames = true;
options.Route.MinimalApi.ExcludeRoutePatterns.Add("/health");
options.Route.MinimalApi.ExcludeRoutePatterns.Add("api/metrics/*");
options.Route.MinimalApi.ExcludeTags.Add("internal");
```

---

## RazorPagesRouteOptions {#razorpagesrouteoptions}

**Namespace:** `AspNetConventions.Configuration.Options.Route`
**Accessed via:** [`options`{.code-left}](../configuration-reference.md#aspnetconventionoptions)`.`{.code-left .code-right}[`Route`{.code-left .code-right}](#routeconventionoptions)`.RazorPages`{.code-right}

| Property | Type | Default | Description |
|---|---|---|---|
| `IsEnabled` | `bool` | `true` | Enables or disables route transformations for Razor Pages |
| `TransformParameterNames` | `bool` | `true` | Transforms route parameter names to the configured casing style |
| `TransformPropertyNames` | `bool` | `true` | Transforms page model property names used in binding to the configured casing style. A route parameter bound to a property is transformed only when `TransformParameterNames` is enabled too |
| `PreserveExplicitBindingNames` | `bool` | `false` | When `true`, page model properties, handler parameters and route parameters with an explicit binding name are not transformed. Applies to Razor Pages only. See [Preserving Explicit Names](./parameter-binding.md#preserve-explicit-binding-names-razor-pages) |
| `ExcludeFolders` | `HashSet<string>` | `[]` | Folder names excluded from route transformation |
| `ExcludePages` | `HashSet<string>` | `[]` | Page names (without extension) excluded from route transformation |

**Example:**
```csharp
options.Route.RazorPages.ExcludeFolders.Add("Admin");
options.Route.RazorPages.ExcludePages.Add("Privacy");
options.Route.RazorPages.PreserveExplicitBindingNames = true;
```

---

## RouteConventionHooks {#routeconventionhooks}

**Namespace:** `AspNetConventions.Core.Hooks`
**Accessed via:** [`options`{.code-left}](../configuration-reference.md#aspnetconventionoptions)`.`{.code-left .code-right}[`Route`{.code-left .code-right}](#routeconventionoptions)`.Hooks`{.code-right}

Hooks provide fine-grained control over the transformation pipeline. Each hook is optional — set only the ones you need.

| Property | Delegate signature | Description |
|---|---|---|
| `ShouldTransformParameter` | `(`{.code-left}[`RouteParameterContext`{.code-left .code-right}](#routeparametercontext)` model) → bool`{.code-right} | Return `false` to skip transformation of a specific route parameter |
| `ShouldTransformToken` | `(string token) → bool` | Return `false` to skip transformation of a resolved `[controller]` / `[action]` / `[area]` value. |
| `BeforeRouteTransform` | `(string route, `{.code-left}[`RouteModelContext`{.code-left .code-right}](#routemodelcontext)` model) → void`{.code-right} | Called before a route is transformed. Use for logging or pre-processing |
| `AfterRouteTransform` | `(string route, string originalRoute, `{.code-left}[`RouteModelContext`{.code-left .code-right}](#routemodelcontext)` model) → void`{.code-right} | Called after a route is transformed. Receives both the new and original template |

**Example — preserve acronyms in resolved `[controller]` / `[action]` tokens and log all transformations:**
```csharp
// e.g. OAuthController.GetJWT → "OAuth" and "JWT" remain unchanged
// instead of becoming "o-auth" / "j-w-t" under kebab-case
var preserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "JWT", "OAuth", "SSO", "API"
};
options.Route.Hooks.ShouldTransformToken = token => !preserved.Contains(token);

options.Route.Hooks.AfterRouteTransform = (route, originalRoute, model) =>
{
    Console.WriteLine($"Transformed: {originalRoute} → {route}");
};
```

### RouteModelContext {#routemodelcontext}

The `RouteModelContext` provides information about the endpoint being transformed:

| Property | Description |
|----------|-------------|
| `Identity.Kind` | Endpoint type: `MvcAction`, `RazorPage`, or `MinimalApi` |
| `DisplayName` | Human-readable route name |
| `Action` | MVC action model (null for others) |
| `Page` | Razor page model (null for others) |
| `RouteEndpointBuilder` | Minimal API endpoint builder (null for others) |

### RouteParameterContext {#routeparametercontext}

The `RouteParameterContext` provides information about the parameter being transformed:

| Property | Description |
|----------|-------------|
| [`RouteModelContext`](#routemodelcontext) | The route model context containing information about the parent route |
| `ParameterName` | The name of the route parameter |
| `DisplayName` | Human-readable parameter name |

---

## Default Values Reference {#default-values-reference}

| Option | Default |
|---|---|
| `Route.IsEnabled` | `true` |
| `Route.CaseStyle` | `KebabCase` |
| `Route.MaxRouteTemplateLength` | `2048` |
| `Controllers.IsEnabled` | `true` |
| `Controllers.RoutePrefix` | `null` |
| `Controllers.TransformParameterNames` | `true` |
| `Controllers.TransformRouteTokens` | `true` |
| `Controllers.PreserveExplicitBindingNames` | `false` |
| `RazorPages.IsEnabled` | `true` |
| `RazorPages.TransformParameterNames` | `true` |
| `RazorPages.TransformPropertyNames` | `true` |
| `RazorPages.PreserveExplicitBindingNames` | `false` |
| `MinimalApi.IsEnabled` | `true` |
| `MinimalApi.TransformRouteParameters` | `true` |
| `MinimalApi.TransformQueryParameters` | `true` |
| `MinimalApi.PreserveExplicitBindingNames` | `false` |