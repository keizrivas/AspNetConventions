# Quick Start

This guide covers installation and basic setup for each supported endpoint type.

---

## Installation {#installation}
Install the package via your preferred package manager.

::: tabs

== tab "dotnet CLI"
```bash
dotnet add package AspNetConventions
```

== tab "Package Manager Console (PMC)"
```powershell
Install-Package AspNetConventions
```
:::

[<svg width="24" height="24" color="#fff" role="img" viewBox="0 0 24 24" xmlns="http://www.w3.org/2000/svg"><path fill="currentColor" d="M12 .297c-6.63 0-12 5.373-12 12 0 5.303 3.438 9.8 8.205 11.385.6.113.82-.258.82-.577 0-.285-.01-1.04-.015-2.04-3.338.724-4.042-1.61-4.042-1.61C4.422 18.07 3.633 17.7 3.633 17.7c-1.087-.744.084-.729.084-.729 1.205.084 1.838 1.236 1.838 1.236 1.07 1.835 2.809 1.305 3.495.998.108-.776.417-1.305.76-1.605-2.665-.3-5.466-1.332-5.466-5.93 0-1.31.465-2.38 1.235-3.22-.135-.303-.54-1.523.105-3.176 0 0 1.005-.322 3.3 1.23.96-.267 1.98-.399 3-.405 1.02.006 2.04.138 3 .405 2.28-1.552 3.285-1.23 3.285-1.23.645 1.653.24 2.873.12 3.176.765.84 1.23 1.91 1.23 3.22 0 4.61-2.805 5.625-5.475 5.92.42.36.81 1.096.81 2.22 0 1.606-.015 2.896-.015 3.286 0 .315.21.69.825.57C20.565 22.092 24 17.592 24 12.297c0-6.627-5.373-12-12-12"></path></svg> Package Source Code](external:https://github.com/keizrivas/AspNetConventions){.text-color .link .link-white ._blank .less-mt}

**Requirements:** .NET 8, .NET 9, .NET 10, or .NET 11 ([.NET SDK](https://dotnet.microsoft.com/en-us/download){target="_blank"})

### Newtonsoft.Json (optional) {#installation-newtonsoft-json}

**AspNetConventions** uses System.Text.Json by default. If your MVC controllers or Razor Pages need Newtonsoft.Json, also install the adapter package:

::: tabs

== tab "dotnet CLI"
```bash
dotnet add package AspNetConventions.Mvc.NewtonsoftJson
```

== tab "Package Manager Console (PMC)"
```powershell
Install-Package AspNetConventions.Mvc.NewtonsoftJson
```
:::

[<svg width="24" height="24" color="#fff" role="img" viewBox="0 0 24 24" xmlns="http://www.w3.org/2000/svg"><path fill="currentColor" d="M12 .297c-6.63 0-12 5.373-12 12 0 5.303 3.438 9.8 8.205 11.385.6.113.82-.258.82-.577 0-.285-.01-1.04-.015-2.04-3.338.724-4.042-1.61-4.042-1.61C4.422 18.07 3.633 17.7 3.633 17.7c-1.087-.744.084-.729.084-.729 1.205.084 1.838 1.236 1.838 1.236 1.07 1.835 2.809 1.305 3.495.998.108-.776.417-1.305.76-1.605-2.665-.3-5.466-1.332-5.466-5.93 0-1.31.465-2.38 1.235-3.22-.135-.303-.54-1.523.105-3.176 0 0 1.005-.322 3.3 1.23.96-.267 1.98-.399 3-.405 1.02.006 2.04.138 3 .405 2.28-1.552 3.285-1.23 3.285-1.23.645 1.653.24 2.873.12 3.176.765.84 1.23 1.91 1.23 3.22 0 4.61-2.805 5.625-5.475 5.92.42.36.81 1.096.81 2.22 0 1.606-.015 2.896-.015 3.286 0 .315.21.69.825.57C20.565 22.092 24 17.592 24 12.297c0-6.627-5.373-12-12-12"></path></svg> Package Source Code](external:https://github.com/keizrivas/AspNetConventions.Mvc.NewtonsoftJson){.text-color .link .link-white ._blank .less-mt}


See [Newtonsoft.Json](../json-serialization/adapter-and-extensions.md#newtonsoft-json) for setup and limitations.

---

## Setup {#setup}

### MVC Controllers {#mvc-controllers}

Call [`.AddAspNetConventions()`](../getting-started.md#addaspnetconventions) on the `IMvcBuilder` returned by `.AddControllers()` or `.AddControllersWithViews()`:


```csharp "Program.cs"
using AspNetConventions;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddAspNetConventions();

var app = builder.Build();

app.MapControllers();
app.Run();
```
---

### Minimal APIs {#minimal-apis}

Call [`AddMinimalApiConventions()`](../getting-started.md#addminimalapiconventions) before `Build()`, then call [`.WithAspNetConventions()`](../getting-started.md#withaspnetconventions) on a route group and map your endpoints on it.

```csharp "Program.cs"
using AspNetConventions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMinimalApiConventions();

var app = builder.Build();

var api = app
    .MapGroup("")
    .WithAspNetConventions();

api.MapGet("/WeatherForecast/{City}", (string City) =>
    Results.Ok(new { City, ZipCode = 000 }));

app.Run();
```

---

### Razor Pages {#razor-pages}

Call [`.AddAspNetConventions()`](../getting-started.md#addaspnetconventions) on the `IMvcBuilder` returned by `.AddRazorPages()` or `.AddControllersWithViews()`:

```csharp "Program.cs"
using AspNetConventions;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddRazorPages()
    .AddAspNetConventions();

var app = builder.Build();

app.MapRazorPages();
app.Run();
```

#### Enable Tag Helpers {#enable-tag-helpers}

To support standardized routing and property binding within your views, add the `AspNetConventions` directive to your `_ViewImports.cshtml` file. 
This ensures that helper attributes like `asp-for` correctly map your C# properties to the transformed HTML name attributes:

```less "_ViewImports.cshtml"
@addTagHelper *, AspNetConventions
```

**How it works:**
The Tag Helper automatically aligns your HTML forms with your selected casing style:

```html
<!-- Input Source -->
<input asp-for="CityName" />

<!-- Generated Output (e.g., kebab-case) -->
<input name="city-name" id="CityName" type="text" value="" />
```

See [Disabling Property Transformation](./basic-usage.md#disabling-property-transformation) If you need to maintain the original C# property names.