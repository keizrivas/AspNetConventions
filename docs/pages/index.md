---
title: "Home"
description: "Convention-driven standardization for ASP.NET Core"
noStyle: true
components:
  meta: true
  favicon: true
  scripts: false
  css: false
  theme: false
customHead: |
  <script src="./assets/js/theme.js"></script>
  <script>document.documentElement.classList.add("js-reveal");</script>
  <link rel="stylesheet" href="./assets/css/main.css">
  <script type="application/ld+json">
  {
    "@context": "https://schema.org",
    "@type": "FAQPage",
    "mainEntity": [
      {
        "@type": "Question",
        "name": "Will it break my existing routes?",
        "acceptedAnswer": {
          "@type": "Answer",
          "text": "Route standardization only rewrites what the framework already generates: route tokens such as [controller] and [action], and route parameter names, which become kebab-case by default. Literal segments you typed yourself are left as written. If a controller has to keep its current URLs, add it to Route.Controllers.ExcludeControllers, or set Route.IsEnabled = false and use the other conventions on their own."
        }
      },
      {
        "@type": "Question",
        "name": "Can I exclude a specific controller or endpoint?",
        "acceptedAnswer": {
          "@type": "Answer",
          "text": "Yes, at several levels. Routing accepts ExcludeControllers and ExcludeAreas for MVC, and MinimalApi.ExcludeTags / ExcludeRoutePatterns for Minimal APIs. Exception handling accepts ExcludeException and ExcludeStatusCodes. For response wrapping, the Response.Hooks.ShouldWrapResponseAsync hook decides per request, so you can skip any single endpoint."
        }
      },
      {
        "@type": "Question",
        "name": "Does it work with Swagger / OpenAPI?",
        "acceptedAnswer": {
          "@type": "Answer",
          "text": "Routes are rewritten in the MVC application model before endpoint metadata is built, so generators report the final, transformed URLs. Response wrapping happens later, in a result filter for MVC and an endpoint filter for Minimal APIs, so the generated schema still describes your unwrapped return type. Declare the envelope with [ProducesResponseType] if it needs to appear in the spec."
        }
      },
      {
        "@type": "Question",
        "name": "Does it add external dependencies?",
        "acceptedAnswer": {
          "@type": "Answer",
          "text": "No. The package references only the Microsoft.AspNetCore.App shared framework, and serialization runs on System.Text.Json, which ships with .NET. SourceLink and the analyzers used to build it are development-only and never reach your output."
        }
      },
      {
        "@type": "Question",
        "name": "What happens to my existing filters and middleware?",
        "acceptedAnswer": {
          "@type": "Answer",
          "text": "They keep running. AspNetConventions registers one result filter and one exception filter for MVC, plus MVC and Razor Pages conventions; for Minimal APIs it adds a single endpoint filter to the group. Your own filters execute in their normal order. The one real conflict is another global exception handler such as UseExceptionHandler, which competes for the same exceptions, so remove it or exclude those types."
        }
      }
    ]
  }
  </script>
---

<body x-data="{ 
    isSidebarOpen: false, 
    isScrolled: false,
    copied: false,
    copyToClipboard(text) {
      navigator.clipboard.writeText(text);
      this.copied = true;
      setTimeout(() => this.copied = false, 2000);
    },
    init() {
      this.isScrolled = window.scrollY > 20;
    }
  }" 
  @scroll.window="isScrolled = window.scrollY > 20">

  <!-- Navbar -->
  <nav :class="isScrolled ? 'glass-nav py-3' : 'bg-transparent py-6'" class="fixed top-0 left-0 right-0 z-50 w-full border border-transparent transition-all duration-300">
    <div class="max-w-7xl mx-auto px-6 flex items-center justify-between">
      <div class="flex flex-1 items-center">
        <a href="/AspNetConventions" class="max-w-60 flex items-center gap-2">
          <img src="assets/images/logo_light.svg" alt="AspNetConventions" class="dark:hidden block">
          <img src="assets/images/logo_dark.svg" alt="AspNetConventions" class="dark:block hidden">
        </a>
      </div>
      <div 
        :class="{
          'max-md:mt-0!': isScrolled,
          'navbar-dropdown' : isSidebarOpen
        }" 
        class="transition-all duration-300 hidden w-full mx-auto md:block md:w-auto z-50">
        <ul class="font-medium flex items-center justify-center flex-col space-y-2 md:space-y-0 p-4 md:p-0 rounded-lg md:flex-row md:space-x-2">
          <li class="w-full">
            <a href="#features" class="navbar-dropdown-item" aria-current="page">
              Features
            </a>
          </li>
          <li class="w-full">
            <a href="/AspNetConventions/docs" class="navbar-dropdown-item">
              Documentation
            </a>
          </li>
          <li class="hidden md:block">
            <span class="opacity-25 px-1">|</span>
          </li>
          <li class="w-full">
            <a href="https://github.com/keizrivas/AspNetConventions" target="_blank" rel="noopener noreferrer" class="navbar-dropdown-item flex! justify-between items-center">
              <div class="flex">
                <svg class="w-5 h-5" role="img" viewBox="0 0 24 24" xmlns="http://www.w3.org/2000/svg">
                  <title>GitHub</title>
                  <path fill="currentColor" d="M12 .297c-6.63 0-12 5.373-12 12 0 5.303 3.438 9.8 8.205 11.385.6.113.82-.258.82-.577 0-.285-.01-1.04-.015-2.04-3.338.724-4.042-1.61-4.042-1.61C4.422 18.07 3.633 17.7 3.633 17.7c-1.087-.744.084-.729.084-.729 1.205.084 1.838 1.236 1.838 1.236 1.07 1.835 2.809 1.305 3.495.998.108-.776.417-1.305.76-1.605-2.665-.3-5.466-1.332-5.466-5.93 0-1.31.465-2.38 1.235-3.22-.135-.303-.54-1.523.105-3.176 0 0 1.005-.322 3.3 1.23.96-.267 1.98-.399 3-.405 1.02.006 2.04.138 3 .405 2.28-1.552 3.285-1.23 3.285-1.23.645 1.653.24 2.873.12 3.176.765.84 1.23 1.91 1.23 3.22 0 4.61-2.805 5.625-5.475 5.92.42.36.81 1.096.81 2.22 0 1.606-.015 2.896-.015 3.286 0 .315.21.69.825.57C20.565 22.092 24 17.592 24 12.297c0-6.627-5.373-12-12-12"/>
                </svg>
                <span class="block md:hidden ml-2.5">Github</span>
              </div>
              <i data-lucide="square-arrow-out-up-right" class="block md:hidden w-5 h-5"></i>
            </a>
          </li>
          <li class="w-full">
            <button @click="$store.Appearance.SwitchTheme()" class="navbar-dropdown-item w-full cursor-pointer flex! items-center">
              <i x-show="$store.Appearance.theme === 'light'" data-lucide="sun" class="w-5 h-5"></i>
              <i x-show="$store.Appearance.theme === 'dark'" data-lucide="moon" class="w-5 h-5"></i>
              <span class="capitalize block md:hidden ml-2.5">
                <span x-text="$store.Appearance.theme"></span> Mode
              </span>
            </button>
          </li>
        </ul>
      </div>
      <button class="navbar-dropdown-item md:hidden! cursor-pointer" @click="isSidebarOpen = !isSidebarOpen">
        <i x-show="!isSidebarOpen" data-lucide="menu" class="w-5 h-5"></i>
        <i x-show="isSidebarOpen" data-lucide="x" class="w-5 h-5"></i>
      </button>
    </div>
  </nav>

  <!-- Hero Section -->
  <section class="relative pt-24 pb-6 px-6 w-full2 overflow-hidden z-10">
    <div class="absolute top-0 left-1/2 -translate-y-1/2 -translate-x-1/2  w-full max-w-4xl h-40 bg-brand-purple/25 dark:bg-brand-purple/10 blur-[120px] rounded-full -z-10"></div>
    <div class="max-w-7xl mx-auto text-center">
      <a class="package-box mb-8"
        href="https://www.nuget.org/packages/AspNetConventions" target="_blank" rel="noopener noreferrer">
          <svg role="img" class="w-3.5 h-3.5" viewBox="0 0 24 24" xmlns="http://www.w3.org/2000/svg">
            <title>NuGet</title>
            <path fill="currentColor" d="M1.998.342a1.997 1.997 0 1 0 0 3.995 1.997 1.997 0 0 0 0-3.995zm9.18 4.34a6.156 6.156 0 0 0-6.153 6.155v6.667c0 3.4 2.756 6.154 6.154 6.154h6.667c3.4 0 6.154-2.755 6.154-6.154v-6.667a6.154 6.154 0 0 0-6.154-6.155zm-1.477 2.8a2.496 2.496 0 1 1 0 4.993 2.496 2.496 0 0 1 0-4.993zm7.968 6.16a3.996 3.996 0 1 1-.002 7.992 3.996 3.996 0 0 1 .002-7.992z"/>
          </svg>
          <span class="font-mono" x-text="$store.packageMetadata.version"></span> Now available
      </a>
      <h1 class="text-5xl md:text-7xl font-extrabold tracking-tight leading-tight mb-6">
        Stop writing
        <br>
        <span class="bg-linear-to-r from-brand-pink via-purple-500 to-brand-purple text-transparent bg-clip-text animate-gradient">
          the same API plumbing.
        </span>
      </h1>
      <p class="text-lg md:text-2xl text-slate-500 mb-10 max-w-3xl mx-auto leading-relaxed">
        AspNetConventions applies routing, response shape, exception handling and JSON rules globally
        across your ASP.NET Core API. Add the package, call one extension method, done.
      </p>
      <div class="flex flex-wrap justify-center items-center gap-4">
        <a href="/AspNetConventions/docs" class="group relative inline-flex items-center justify-center overflow-hidden rounded-full duration-500 font-medium text-white bg-slate-950 dark:text-slate-950 dark:bg-white h-12 px-6">
          <div class="relative inline-flex translate-x-0 items-center transition group-hover:-translate-x-6">
            <div class="absolute translate-x-0 opacity-100 transition group-hover:-translate-x-6 group-hover:opacity-0">
              <i data-lucide="book_open_text" class="w-4.5 h-4.5"></i>
            </div>
            <span class="pl-6">Get Started</span>
            <div class="absolute right-0 translate-x-12 opacity-0 transition group-hover:translate-x-6 group-hover:opacity-100">
              <i data-lucide="arrow-right" class="w-4.5 h-4.5"></i>
            </div>
          </div>
        </a>
        <div class="card p-1 relative rounded-full before:rounded-full! after:rounded-full!">
          <div class="glow"></div>
          <div class="px-8 py-4 font-mono text-sm flex items-center gap-3 rounded-full cursor-pointer border border-white/10 -m-1"
            @click="copyToClipboard('dotnet add package AspNetConventions')">
            <i data-lucide="terminal" class="text-brand-purple w-4.5 h-4.5"></i>
            dotnet add package AspNetConventions
            <div x-show="copied">
              <i data-lucide="check" class="text-green-500 w-4 h-4"></i>
            </div>
            <div x-show="!copied">
              <i data-lucide="copy" class="text-slate-500 w-4 h-4"></i>
            </div>
          </div>
        </div>
      </div>
      <div class="mt-10 flex items-center justify-center gap-4 sm:gap-8 text-sm sm:text-base"
        x-show="$store.packageMetadata.loaded" x-cloak>
        <div class="flex items-center gap-2">
          <i data-lucide="star" class="w-4.5 h-4.5"></i>
          <span class="font-medium font-mono" x-text="Formatter.format($store.packageMetadata.stargazersCount)"></span>
          <span class="text-slate-500">Stars</span>
        </div>
        <div class="flex items-center gap-2">
          <i data-lucide="download" class="w-4.5 h-4.5"></i>
          <span class="font-medium font-mono" x-text="Formatter.format($store.packageMetadata.totalDownloads)"></span>
          <span class="text-slate-500">Downloads</span>
        </div>
        <div class="flex items-center gap-2">
          <i data-lucide="git-fork" class="w-4.5 h-4.5"></i>
          <span class="font-medium font-mono" x-text="Formatter.format($store.packageMetadata.forksCount)"></span>
          <span class="text-slate-500">Forks</span>
        </div>
      </div>
    </div>
    <div class="absolute -rotate-45 -right-32 -bottom-20 md:-bottom-32 -z-10 w-100 h-100 md:w-135 md:h-135 lg:w-150 lg:h-150 opacity-85 dark:opacity-70">
      <img src="assets/images/logo_3d-alpha.png" alt="3d">
    </div>
  </section>

  <!-- Before / After Section -->
  <section id="before-after" class="py-20 px-6 w-full overflow-hidden">
    <div class="mx-auto max-w-7xl">
      <h2 class="text-center text-base/7 font-semibold text-brand-purple reveal">
        Before / After
      </h2>
      <p class="mx-auto mt-2 max-w-3xl text-center text-2xl sm:text-4xl font-semibold tracking-tight text-balance reveal">
        Same behavior. A fraction of the code.
      </p>
      <div class="mt-10 grid gap-6 lg:grid-cols-2 items-start">
        <div class="card relative reveal">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col rounded-2xl overflow-hidden">
            <div class="flex items-center gap-x-1.5 px-4 pt-4">
              <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
              <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
              <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
              <span class="ml-2 font-mono text-xs text-slate-500">OrdersController.cs</span>
              <span class="ml-auto rounded-full bg-rose-500/10 text-rose-600 dark:text-rose-300 text-xs font-medium px-2.5 py-1 whitespace-nowrap">
                Before
              </span>
            </div>
            <pre class="mt-3 mx-3 mb-3 rounded-xl bg-slate-100 dark:bg-dark-300 border border-black/10 dark:border-white/5 p-4 overflow-x-auto font-mono text-xs sm:text-sm leading-relaxed"><code><span class="text-amber-600 dark:text-amber-300">[ApiController]</span>
<span class="text-amber-600 dark:text-amber-300">[Route(<span class="text-emerald-600 dark:text-emerald-300">"api/[controller]"</span>)]</span>
<span class="text-purple-600 dark:text-purple-300">public class</span> <span class="text-blue-600 dark:text-blue-400">OrdersController</span> : <span class="text-blue-600 dark:text-blue-400">ControllerBase</span>
{
    <span class="text-amber-600 dark:text-amber-300">[HttpGet(<span class="text-emerald-600 dark:text-emerald-300">"GetOrderById/{orderId}"</span>)]</span>
    <span class="text-purple-600 dark:text-purple-300">public async</span> Task&lt;IActionResult&gt; GetOrderById(<span class="text-purple-600 dark:text-purple-300">int</span> orderId)
    {
        <span class="text-purple-600 dark:text-purple-300">try</span>
        {
            <span class="text-purple-600 dark:text-purple-300">var</span> order = <span class="text-purple-600 dark:text-purple-300">await</span> _orders.FindAsync(orderId);
<span></span>
            <span class="text-purple-600 dark:text-purple-300">if</span> (order <span class="text-purple-600 dark:text-purple-300">is null</span>)
                <span class="text-purple-600 dark:text-purple-300">return</span> NotFound(<span class="text-purple-600 dark:text-purple-300">new</span> ApiResponse&lt;Order&gt;
                {
                    Success = <span class="text-purple-600 dark:text-purple-300">false</span>,
                    Message = <span class="text-emerald-600 dark:text-emerald-300">"Order not found."</span>
                });
<span></span>
            <span class="text-purple-600 dark:text-purple-300">return</span> Ok(<span class="text-purple-600 dark:text-purple-300">new</span> ApiResponse&lt;Order&gt;
            {
                Success = <span class="text-purple-600 dark:text-purple-300">true</span>,
                Data = order
            });
        }
        <span class="text-purple-600 dark:text-purple-300">catch</span> (ValidationException ex)
        {
            <span class="text-purple-600 dark:text-purple-300">return</span> BadRequest(<span class="text-purple-600 dark:text-purple-300">new</span> ApiResponse&lt;Order&gt;
            {
                Success = <span class="text-purple-600 dark:text-purple-300">false</span>,
                Message = ex.Message
            });
        }
        <span class="text-purple-600 dark:text-purple-300">catch</span> (Exception)
        {
            <span class="text-purple-600 dark:text-purple-300">return</span> StatusCode(<span class="text-amber-600 dark:text-amber-300">500</span>, <span class="text-purple-600 dark:text-purple-300">new</span> ApiResponse&lt;Order&gt;
            {
                Success = <span class="text-purple-600 dark:text-purple-300">false</span>,
                Message = <span class="text-emerald-600 dark:text-emerald-300">"An unexpected error occurred."</span>
            });
        }
    }
}</code></pre>
          </div>
        </div>
        <div class="flex flex-col gap-6">
        <div class="card relative reveal">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col rounded-2xl overflow-hidden">
            <div class="flex items-center gap-x-1.5 px-4 pt-4">
              <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
              <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
              <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
              <span class="ml-2 font-mono text-xs text-slate-500">OrdersController.cs</span>
              <span class="ml-auto rounded-full bg-brand-purple/15 text-brand-purple text-xs font-medium px-2.5 py-1 whitespace-nowrap">
                After
              </span>
            </div>
            <pre class="mt-3 mx-3 mb-3 rounded-xl bg-slate-100 dark:bg-dark-300 border border-black/10 dark:border-white/5 p-4 overflow-x-auto font-mono text-xs sm:text-sm leading-relaxed"><code><span class="text-amber-600 dark:text-amber-300">[ApiController]</span>
<span class="text-amber-600 dark:text-amber-300">[Route(<span class="text-emerald-600 dark:text-emerald-300">"[controller]/[action]"</span>)]</span>
<span class="text-purple-600 dark:text-purple-300">public class</span> <span class="text-blue-600 dark:text-blue-400">OrdersController</span> : <span class="text-blue-600 dark:text-blue-400">ControllerBase</span>
{
    <span class="text-amber-600 dark:text-amber-300">[HttpGet(<span class="text-emerald-600 dark:text-emerald-300">"{orderId}"</span>)]</span>
    <span class="text-purple-600 dark:text-purple-300">public async</span> Task&lt;IActionResult&gt; GetOrderById(<span class="text-purple-600 dark:text-purple-300">int</span> orderId)
    {
        <span class="text-purple-600 dark:text-purple-300">var</span> order = <span class="text-purple-600 dark:text-purple-300">await</span> _orders.FindAsync(orderId);
<span></span>
        <span class="text-purple-600 dark:text-purple-300">if</span> (order <span class="text-purple-600 dark:text-purple-300">is null</span>)
            <span class="text-purple-600 dark:text-purple-300">return</span> ApiResults.NotFound(<span class="text-emerald-600 dark:text-emerald-300">$"Order {orderId} not found."</span>);
<span></span>
        <span class="text-purple-600 dark:text-purple-300">return</span> ApiResults.Ok(order);
    }
}
<span></span>
<span class="text-slate-500">// GET /orders/get-order-by-id/{order-id}</span>
<span class="text-slate-500">// The envelope, status codes and exception mapping are applied globally.</span></code></pre>
          </div>
        </div>
        <div class="card relative reveal">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col rounded-2xl overflow-hidden">
            <div class="flex items-center gap-x-1.5 px-4 pt-4">
              <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
              <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
              <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
              <span class="ml-2 font-mono text-xs text-slate-500">Program.cs</span>
              <span class="ml-auto rounded-full bg-brand-purple/15 text-brand-purple text-xs font-medium px-2.5 py-1 whitespace-nowrap">
                One-time setup
              </span>
            </div>
            <pre class="mt-3 mx-3 mb-3 rounded-xl bg-slate-100 dark:bg-dark-300 border border-black/10 dark:border-white/5 p-4 overflow-x-auto font-mono text-xs sm:text-sm leading-relaxed"><code><span class="text-purple-600 dark:text-purple-300">using</span> AspNetConventions;
<span></span>
<span class="text-purple-600 dark:text-purple-300">var</span> builder = WebApplication.CreateBuilder(args);
<span></span>
builder.Services
    .AddControllers()
    .<span class="text-blue-600 dark:text-blue-400">AddAspNetConventions</span>();
<span></span>
<span class="text-purple-600 dark:text-purple-300">var</span> app = builder.Build();
<span></span>
app.MapControllers();
app.Run();</code></pre>
          </div>
        </div>
        </div>
      </div>
    </div>
  </section>

  <!-- features Section -->
  <section id="features" class="pt-10 pb-24 w-full bg-slate-100 dark:bg-dark-200">
    <div class="mx-auto max-w-2xl px-0.5 min-[360px] md:px-6 lg:max-w-7xl lg:px-8">
      <h2 class="text-center text-base/7 font-semibold text-brand-purple">
        Features
      </h2>
      <p class="mx-auto mt-2 max-w-7xl text-center sm:text-4xl font-semibold tracking-tight text-balance">
        Beautifully structured ASP.NET applications through Consistent Conventions
      </p>
      <div class="mt-10 grid gap-4 sm:mt-16 lg:grid-cols-3 lg:grid-rows-2">
        <div class="card relative lg:row-span-2 before:lg:rounded-l-4xl! after:lg:rounded-l-4xl!">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col lg:rounded-l-4xl overflow-hidden">
            <a href="/AspNetConventions/docs/route-standardization/" class="group px-4 pt-8 pb-3 sm:px-10 sm:pt-10 sm:pb-0">
              <p class="group-hover:underline flex items-center mt-2 text-lg font-medium tracking-tight max-lg:text-center">
                <i data-lucide="link" class="w-4.5 h-4.5 mr-2"></i> Route Standardization
              </p>
              <p class="mt-2 max-w-lg text-sm/6 text-slate-500 max-lg:text-center">
                Turn complex, inconsistent URLs into clean, SEO-friendly paths automatically.
              </p>
            </a>
            <div class="flex flex-col gap-4 px-2 pt-2 sm:px-6 pb-8 mt-4 h-full">
              <div class="relative z-10">
                <div class="flex flex-col gap-y-3 bg-glass shadow-xl rounded-3xl p-3 mt-4">
                  <div class="flex gap-x-1.5 ml-1.5 mt-1 mb-2">
                    <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
                    <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
                    <div class="rounded-full bg-dark-50/20 dark:bg-dark-50 w-2 h-2"></div>
                  </div>
                  <div class="flex items-center font-medium text-xs max-w-52 text-slate-600 dark:text-slate-400 border border-black/5 dark:border-white/5 bg-dark-50/10 dark:bg-dark-50/70 backdrop-blur-sm px-4 py-2.5 rounded-xl">
                    <span class="font-bold text-emerald-600 dark:text-emerald-400 pr-2">C#</span>
                    UsersController.cs
                    <i data-lucide="x" class="w-5 h-5 ml-2.5"></i>
                  </div>
                  <div class="bg-slate-100 dark:bg-dark-300 border border-black/10 dark:border-white/5 rounded-xl font-mono text-sm whitespace-nowrap min-h-52 p-4">
                    <p class="text-slate-500 pb-2 mt-2.5">// Get user data </p>
                    <span id="typed"></span>
                  </div>
                  <div class="flex ml-1.5 gap-x-2">
                    <div class="bg-blue-400/40 rounded-2xl w-5 p-1.5"></div>
                    <div class="bg-dark-50/20 dark:bg-dark-50/80 rounded-2xl w-24 p-1.5"></div>
                  </div>
                </div>
              </div>
              <div class="relative z-10 flex flex-col gap-2">
                <p class="text-xs uppercase tracking-wider text-slate-500 mt-2 mb-0.5 max-lg:text-center">
                  More transformations
                </p>
                <div class="bg-glass shadow-lg rounded-xl px-3 py-2 font-mono text-xs">
                  <div class="text-slate-600 dark:text-slate-400 break-all">UserProfileController</div>
                  <div class="flex items-center gap-1.5 mt-1">
                    <i data-lucide="corner-down-right" class="w-3.5 h-3.5 min-w-3.5 text-brand-purple"></i>
                    <span class="font-bold text-purple-600 dark:text-purple-300">GET</span>
                    <span class="text-slate-500 break-all">/user-profile</span>
                  </div>
                </div>
                <div class="bg-glass shadow-lg rounded-xl px-3 py-2 font-mono text-xs">
                  <div class="text-slate-600 dark:text-slate-400 break-all">GetAllItems()</div>
                  <div class="flex items-center gap-1.5 mt-1">
                    <i data-lucide="corner-down-right" class="w-3.5 h-3.5 min-w-3.5 text-brand-purple"></i>
                    <span class="font-bold text-purple-600 dark:text-purple-300">GET</span>
                    <span class="text-slate-500 break-all">/get-all-items</span>
                  </div>
                </div>
                <div class="bg-glass shadow-lg rounded-xl px-3 py-2 font-mono text-xs">
                  <div class="text-slate-600 dark:text-slate-400 break-all">[HttpGet("{userId:int}")]</div>
                  <div class="flex items-center gap-1.5 mt-1">
                    <i data-lucide="corner-down-right" class="w-3.5 h-3.5 min-w-3.5 text-brand-purple"></i>
                    <span class="font-bold text-purple-600 dark:text-purple-300">GET</span>
                    <span class="text-slate-500 break-all">/{user-id:int}</span>
                  </div>
                </div>
              </div>
              <div class="absolute flex justify-center left-1/2 -translate-x-1/2 -bottom-24">
                <div class="gradient-ring">
                  <div class="inner-content-ring flex justify-center items-center">
                    <div class="wave-ring"></div>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
        <div class="card max-lg:row-start-1 before:max-lg:rounded-t-4xl! after:max-lg:rounded-t-4xl!">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col rounded-2xl max-lg:rounded-t-4xl min-h-72 overflow-hidden">
            <a href="/AspNetConventions/docs/exception-handling/" class="group px-4 pt-8 sm:px-10 sm:pt-10">
              <p class="group-hover:underline flex items-center mt-2 text-lg font-medium tracking-tight max-lg:text-center">
                <i data-lucide="link" class="w-4.5 h-4.5 mr-2"></i> Exception Handling
              </p>
              <p class="mt-2 max-w-lg text-sm/6 text-slate-500 max-lg:text-center">
                A safety net that intercepts, maps and formats every failure.
              </p>
            </a>
            <div class="flex-1 px-4 sm:px-10 py-5 relative">
              <div class="relative flex flex-col gap-2.5 z-10 pr-24 lg:pr-2 xl:pr-18">
                <div class="flex gap-2 font-mono text-sm bg-glass shadow-lg rounded-xl px-4 py-2">
                  <i data-lucide="info" class="text-pink-500 w-5 min-w-5 h-5"></i> ValidationException
                </div>
                <div class="flex gap-2 font-mono text-sm bg-glass shadow-lg rounded-xl px-4 py-2 ml-4 -mr-4">
                  <i data-lucide="bug" class="text-pink-500 w-5 min-w-5 h-5"></i> ArgumentNullException
                </div>
                <div class="flex gap-2 font-mono text-sm bg-glass shadow-lg rounded-xl px-4 py-2">
                  <i data-lucide="shield-alert" class="text-pink-500 w-5 min-w-5 h-5"></i> SecurityException
                </div>
              </div>
              <img src="./assets/images/error.svg" alt="" class="absolute h-42 top-4 right-4 opacity-75" />
            </div>
          </div>
        </div>
        <div class="card relative max-lg:row-start-3 lg:col-start-2 lg:row-start-2">
          <div class="glow"></div>
          <div class="relative flex flex-col h-full min-h-72 overflow-hidden">
            <a href="/AspNetConventions/docs/json-serialization/" class="group px-4 pt-8 sm:px-10 sm:pt-10">
              <p class="group-hover:underline flex items-center mt-2 text-lg font-medium tracking-tight max-lg:text-center">
                <i data-lucide="link" class="w-4.5 h-4.5 mr-2"></i> JSON Serialization
              </p>
              <p class="mt-2 max-w-lg text-sm/6 text-slate-500 max-lg:text-center">
                Global JSON serialization control with zero external dependencies.
              </p>
            </a>
            <div class="flex-1 py-5 px-4 sm:px-10 relative">
              <div class="relative flex flex-col gap-2.5 z-10 pr-24 lg:pr-2 xl:pr-18">
                <div class="ml-3.5">
                  <ol class="list-disc font-mono space-y-1.5 text-sm text-slate-600 dark:text-slate-300">
                    <li>CaseStyle</li>
                    <li>WriteIndented</li>
                    <li>NumberHandling</li>
                    <li>Converters</li>
                  </ol>
                  <a href="/AspNetConventions/docs/json-serialization/serialization-options"
                    class="inline-flex items-center gap-1 mt-3 font-mono text-sm text-brand-purple hover:underline">
                    + more
                    <i data-lucide="arrow-right" class="w-3.5 h-3.5"></i>
                  </a>
                </div>
              </div>
              <img src="./assets/images/json.svg" alt="" class="absolute h-56 top-3 right-3 opacity-15 dark:opacity-25" />
            </div>
          </div>
        </div>
        <div class="card card-gradient card-editor relative lg:row-span-2 p-0.5 text-white before:max-lg:rounded-b-4xl! before:lg:rounded-r-4xl! after:max-lg:rounded-b-4xl! after:lg:rounded-r-4xl!">
          <div class="glow"></div>
          <div class="bg-noise absolute inset-px rounded-2xl max-lg:rounded-b-4xl lg:rounded-r-4xl opacity-75 bg-black/25 dark:bg-black/50"></div>
          <div class="relative h-full w-full rounded-2xl max-lg:rounded-b-4xl lg:rounded-r-4xl overflow-hidden">
            <div class="relative flex h-full flex-col">
              <a href="/AspNetConventions/docs/response-formatting/" class="group px-4 pt-8 pb-3 sm:px-10 sm:pt-10 sm:pb-0">
                <p class="group-hover:underline flex items-center mt-2 text-lg font-medium tracking-tight max-lg:text-center">
                  <i data-lucide="link" class="w-4.5 h-4.5 mr-2"></i> Response Formatting
                </p>
                <p class="mt-2 max-w-lg text-sm/6 text-slate-200 max-lg:text-center">
                  Elegant and customizable response models for every endpoint across your API.
                </p>
              </a>
              <div class="relative min-h-120 w-full grow">
                <div class="absolute top-10 right-0 bottom-0 left-6 rounded-tl-3xl outline outline-black/20 dark:outline-white/10 border-glass -mb-0.5 -mr-0.5">
                  <div class="absolute inset-px mt-2 ml-2 rounded-tl-2xl text-black dark:text-white bg-slate-100 dark:bg-dark-300 outline outline-black/10 dark:outline-white/5 overflow-hidden">
                    <div class="flex bg-slate-200 dark:bg-dark-300 outline outline-black/10 dark:outline-white/5 -mb-1">
                      <div class="-mb-px flex text-sm/6 font-medium w-full">
                        <div class="w-full border-r border-b border-white/10 bg-white/5 px-4 py-2 dark:text-white whitespace-nowrap flex items-center">
                          <div class="flex items-center pr-2">
                            <span class="font-bold text-emerald-600 dark:text-emerald-400 pr-2">POST</span>
                            <i data-lucide="chevron-down" class="w-5 h-5"></i>
                          </div> 
                          <div class="flex-1 whitespace-nowrap my-1 mx-1 bg-white/5 rounded-xl px-2 py-2 font-mono dark:text-slate-200">
                            <span class="rounded-lg text-white bg-brand-purple px-1.5 py-0.5">_.base_url</span>
                            /api/transactions
                          </div>
                          <button class="font-bold ml-2 my-1 flex items-center justify-center gap-2 rounded-xl px-2.5 py-1.5 text-white bg-brand-purple">
                            Send 
                            <i data-lucide="chevron-down" class="w-5 h-5"></i>
                          </button>
                        </div>
                      </div>
                    </div>
                    <div class="text-sm pt-4 pb-24 overflow-hidden" x-data="jsonViewer($store.jsonResponse)">
                        <template x-for="(line, index) in lines" :key="index">
                          <div class="flex">
                            <div class="w-12 min-w-12 text-center p-0.5 select-none text-slate-500"
                              x-text="index + 1">
                            </div>
                            <pre><p x-html="line" class="overflow-hidden"></p></pre>
                          </div>
                      </template>
                    </div>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  </section>

  <!-- Quickstart Section -->
  <section id="quickstart" class="py-20 px-6 w-full">
    <div class="mx-auto max-w-7xl">
      <h2 class="text-center text-base/7 font-semibold text-brand-purple reveal">
        Quickstart
      </h2>
      <p class="mx-auto mt-2 max-w-3xl text-center text-2xl sm:text-4xl font-semibold tracking-tight text-balance reveal">
        Up and running in under a minute.
      </p>
      <div class="mt-10 grid gap-6 lg:grid-cols-3 items-stretch">
        <div class="card relative reveal">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col rounded-2xl p-6">
            <div class="flex items-center gap-3">
              <span class="bg-gradient-brand text-white w-8 h-8 min-w-8 rounded-full flex items-center justify-center font-mono text-sm">1</span>
              <p class="text-lg font-medium tracking-tight">Install</p>
            </div>
            <p class="mt-3 text-sm/6 text-slate-500">
              Add the package to your ASP.NET Core project. No other dependency is pulled in.
            </p>
            <div class="mt-auto pt-5" x-data="{ copied: false }">
              <div class="flex items-center gap-3 rounded-xl bg-slate-100 dark:bg-dark-300 border border-black/10 dark:border-white/5 px-4 py-3 font-mono text-xs cursor-pointer overflow-x-auto"
                @click="navigator.clipboard.writeText('dotnet add package AspNetConventions'); copied = true; setTimeout(() =&gt; copied = false, 2000)">
                <i data-lucide="terminal" class="text-brand-purple w-4 h-4 min-w-4"></i>
                <span class="whitespace-nowrap">dotnet add package AspNetConventions</span>
                <i x-show="copied" x-cloak data-lucide="check" class="ml-auto text-green-500 w-4 h-4 min-w-4"></i>
                <i x-show="!copied" data-lucide="copy" class="ml-auto text-slate-500 w-4 h-4 min-w-4"></i>
              </div>
            </div>
          </div>
        </div>
        <div class="card relative reveal">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col rounded-2xl p-6">
            <div class="flex items-center gap-3">
              <span class="bg-gradient-brand text-white w-8 h-8 min-w-8 rounded-full flex items-center justify-center font-mono text-sm">2</span>
              <p class="text-lg font-medium tracking-tight">Configure</p>
            </div>
            <p class="mt-3 text-sm/6 text-slate-500">
              Call one extension method on the MVC builder. Defaults cover every convention.
            </p>
            <div class="mt-auto pt-5">
              <pre class="rounded-xl bg-slate-100 dark:bg-dark-300 border border-black/10 dark:border-white/5 p-4 overflow-x-auto font-mono text-xs leading-relaxed"><code><span class="text-slate-500">// Program.cs</span>
<span class="text-purple-600 dark:text-purple-300">using</span> AspNetConventions;
<span></span>
builder.Services
    .AddControllers()
    .<span class="text-blue-600 dark:text-blue-400">AddAspNetConventions</span>();</code></pre>
            </div>
          </div>
        </div>
        <div class="card relative reveal">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col rounded-2xl p-6">
            <div class="flex items-center gap-3">
              <span class="bg-gradient-brand text-white w-8 h-8 min-w-8 rounded-full flex items-center justify-center font-mono text-sm">3</span>
              <p class="text-lg font-medium tracking-tight">Run</p>
            </div>
            <p class="mt-3 text-sm/6 text-slate-500">
              Every endpoint now answers with the same standardized envelope.
            </p>
            <div class="mt-auto pt-5">
              <div class="rounded-xl bg-slate-100 dark:bg-dark-300 border border-black/10 dark:border-white/5 py-3 overflow-x-auto">
                <div class="text-xs" x-data="jsonViewer($store.jsonQuickstart)">
                  <template x-for="(line, index) in lines" :key="index">
                    <div class="flex">
                      <div class="w-8 min-w-8 text-center p-0.5 select-none text-slate-500" x-text="index + 1"></div>
                      <pre><p x-html="line"></p></pre>
                    </div>
                  </template>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  </section>

  <!-- Compatibility Section -->
  <section id="compatibility" class="py-20 px-6 w-full bg-slate-100 dark:bg-dark-200">
    <div class="mx-auto max-w-7xl">
      <h2 class="text-center text-base/7 font-semibold text-brand-purple reveal">
        Compatibility
      </h2>
      <p class="mx-auto mt-2 max-w-3xl text-center text-2xl sm:text-4xl font-semibold tracking-tight text-balance reveal">
        Where it runs, and where it stops short.
      </p>
      <div class="mt-8 flex flex-wrap items-center justify-center gap-3 reveal">
        <span class="package-box">.NET 8</span>
        <span class="package-box">.NET 9</span>
        <span class="package-box">.NET 10</span>
      </div>
      <div class="mt-8 grid gap-6 lg:grid-cols-3 items-stretch">
        <div class="card relative reveal">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col rounded-2xl p-6">
            <div class="flex items-center gap-2">
              <i data-lucide="circle-check" class="w-4.5 h-4.5 min-w-4.5 text-emerald-600 dark:text-emerald-400"></i>
              <p class="text-base font-medium tracking-tight">MVC Controllers</p>
            </div>
            <p class="mt-3 text-sm/6 text-slate-500">
              Fully supported. Routing, parameter binding, response formatting, JSON rules and exception
              handling all apply through <span class="font-mono text-xs break-words">AddAspNetConventions()</span> on the
              MVC builder.
            </p>
          </div>
        </div>
        <div class="card relative reveal">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col rounded-2xl p-6">
            <div class="flex items-center gap-2">
              <i data-lucide="circle-check" class="w-4.5 h-4.5 min-w-4.5 text-emerald-600 dark:text-emerald-400"></i>
              <p class="text-base font-medium tracking-tight">Razor Pages</p>
            </div>
            <p class="mt-3 text-sm/6 text-slate-500">
              Fully supported, including page route and property transformation. Add the
              <span class="font-mono text-xs break-words">@addTagHelper *, AspNetConventions</span> directive so form fields
              bind to the transformed names.
            </p>
          </div>
        </div>
        <div class="card relative reveal">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col rounded-2xl p-6">
            <div class="flex items-center gap-2">
              <i data-lucide="circle" class="w-4.5 h-4.5 min-w-4.5 text-amber-600 dark:text-amber-400"></i>
              <p class="text-base font-medium tracking-tight">Minimal APIs</p>
            </div>
            <p class="mt-3 text-sm/6 text-slate-500">
              Supported through the route group returned by <span class="font-mono text-xs break-words">UseAspNetConventions()</span>,
              with two limitations worth knowing up front:
            </p>
            <ul class="mt-3 space-y-2 text-sm/6 text-slate-500 list-disc pl-5">
              <li>
                Route parameter transformation is <strong>off by default</strong>
                (<span class="font-mono text-xs break-words">MinimalApi.TransformRouteParameters</span>). Minimal APIs bind strictly
                by name, so turning it on also requires
                <span class="font-mono text-xs break-words">[FromRoute(Name = "...")]</span> on the handler parameters.
              </li>
              <li>
                Endpoints must be mapped on the returned group. Anything mapped straight on
                <span class="font-mono text-xs break-words">app</span> bypasses response formatting.
              </li>
            </ul>
            <a href="/AspNetConventions/docs/route-standardization/parameter-binding"
              class="mt-auto pt-4 inline-flex items-center gap-1 text-sm text-brand-purple hover:underline">
              Parameter binding details
              <i data-lucide="arrow-right" class="w-3.5 h-3.5"></i>
            </a>
          </div>
        </div>
      </div>
      <p class="mt-8 text-center text-sm text-slate-500 reveal">
        Requires only the <span class="font-mono text-xs break-words">Microsoft.AspNetCore.App</span> shared framework.
        Serialization runs on <span class="font-mono text-xs break-words">System.Text.Json</span>.
      </p>
    </div>
  </section>

  <!-- Opt-in Configuration Section -->
  <section id="configuration" class="py-20 px-6 w-full">
    <div class="mx-auto max-w-7xl">
      <h2 class="text-center text-base/7 font-semibold text-brand-purple reveal">
        Configuration
      </h2>
      <p class="mx-auto mt-2 max-w-3xl text-center text-2xl sm:text-4xl font-semibold tracking-tight text-balance reveal">
        Every convention is opt-in.
      </p>
      <p class="mx-auto mt-4 max-w-2xl text-center text-sm/6 text-slate-500 reveal">
        Route standardization, response formatting, JSON serialization and exception handling are four
        independent switches. Take the whole set, take one, or narrow any of them down to specific
        controllers, areas, tags or route patterns.
      </p>
      <div class="mt-10 grid gap-6 lg:grid-cols-5 items-start">
        <div class="card relative lg:col-span-3 reveal">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col rounded-2xl p-4 sm:p-6">
            <pre class="rounded-xl bg-slate-100 dark:bg-dark-300 border border-black/10 dark:border-white/5 p-4 overflow-x-auto font-mono text-xs leading-relaxed"><code>builder.Services
    .AddControllers()
    .<span class="text-blue-600 dark:text-blue-400">AddAspNetConventions</span>(options =&gt;
    {
        <span class="text-slate-500">// Turn whole conventions on or off</span>
        options.Route.IsEnabled = <span class="text-purple-600 dark:text-purple-300">true</span>;
        options.Response.IsEnabled = <span class="text-purple-600 dark:text-purple-300">true</span>;
        options.Json.IsEnabled = <span class="text-purple-600 dark:text-purple-300">true</span>;
        options.ExceptionHandling.IsEnabled = <span class="text-purple-600 dark:text-purple-300">false</span>;
<span></span>
        <span class="text-slate-500">// ...or scope them down to the parts you want</span>
        options.Route.Controllers.RoutePrefix = <span class="text-emerald-600 dark:text-emerald-300">"api"</span>;
        options.Route.Controllers.ExcludeControllers.Add(<span class="text-emerald-600 dark:text-emerald-300">"Health"</span>);
        options.Route.MinimalApi.IsEnabled = <span class="text-purple-600 dark:text-purple-300">false</span>;
        options.Response.IncludeMetadata = <span class="text-purple-600 dark:text-purple-300">false</span>;
        options.Json.CaseStyle = CasingStyle.SnakeCase;
    });</code></pre>
          </div>
        </div>
        <div class="lg:col-span-2 flex flex-col gap-4">
          <div class="card relative reveal">
            <div class="glow"></div>
            <div class="relative rounded-2xl p-5">
              <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-1 sm:gap-3">
                <p class="text-base font-medium tracking-tight">Route Standardization</p>
                <span class="font-mono text-xs text-brand-purple break-words">Route.IsEnabled</span>
              </div>
              <p class="mt-2 text-sm/6 text-slate-500">Rewrites route tokens and parameter names to the configured casing style.</p>
            </div>
          </div>
          <div class="card relative reveal">
            <div class="glow"></div>
            <div class="relative rounded-2xl p-5">
              <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-1 sm:gap-3">
                <p class="text-base font-medium tracking-tight">Response Formatting</p>
                <span class="font-mono text-xs text-brand-purple break-words">Response.IsEnabled</span>
              </div>
              <p class="mt-2 text-sm/6 text-slate-500">Wraps successful and failed results in one consistent envelope.</p>
            </div>
          </div>
          <div class="card relative reveal">
            <div class="glow"></div>
            <div class="relative rounded-2xl p-5">
              <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-1 sm:gap-3">
                <p class="text-base font-medium tracking-tight">JSON Serialization</p>
                <span class="font-mono text-xs text-brand-purple break-words">Json.IsEnabled</span>
              </div>
              <p class="mt-2 text-sm/6 text-slate-500">Applies naming, casing and serializer settings across the whole app.</p>
            </div>
          </div>
          <div class="card relative reveal">
            <div class="glow"></div>
            <div class="relative rounded-2xl p-5">
              <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-1 sm:gap-3">
                <p class="text-base font-medium tracking-tight">Exception Handling</p>
                <span class="font-mono text-xs text-brand-purple break-words">ExceptionHandling.IsEnabled</span>
              </div>
              <p class="mt-2 text-sm/6 text-slate-500">Maps exceptions to status codes and standardized error payloads.</p>
            </div>
          </div>
        </div>
      </div>
    </div>
  </section>

  <!-- FAQ Section -->
  <section id="faq" class="py-20 px-6 w-full bg-slate-100 dark:bg-dark-200">
    <div class="mx-auto max-w-3xl">
      <h2 class="text-center text-base/7 font-semibold text-brand-purple reveal">
        FAQ
      </h2>
      <p class="mx-auto mt-2 text-center text-2xl sm:text-4xl font-semibold tracking-tight text-balance reveal">
        Questions worth asking first.
      </p>
      <div class="mt-10 flex flex-col gap-4">
        <details class="faq-item card relative reveal">
          <div class="glow"></div>
          <summary class="relative flex items-center justify-between gap-4 cursor-pointer rounded-2xl px-5 py-4 text-left text-base font-medium tracking-tight">
            Will it break my existing routes?
            <span class="faq-icon-plus text-brand-purple"><i data-lucide="plus" class="w-4.5 h-4.5"></i></span>
            <span class="faq-icon-minus text-brand-purple"><i data-lucide="minus" class="w-4.5 h-4.5"></i></span>
          </summary>
          <p class="relative px-5 pb-5 -mt-1 text-sm/6 text-slate-500">
            Route standardization only rewrites what the framework already generates: route tokens such as <span class="font-mono text-xs break-words">[controller]</span> and <span class="font-mono text-xs break-words">[action]</span>, and route parameter names, which become kebab-case by default. Literal segments you typed yourself are left as written. If a controller has to keep its current URLs, add it to <span class="font-mono text-xs break-words">Route.Controllers.ExcludeControllers</span>, or set <span class="font-mono text-xs break-words">Route.IsEnabled = false</span> and use the other conventions on their own.
          </p>
        </details>
        <details class="faq-item card relative reveal">
          <div class="glow"></div>
          <summary class="relative flex items-center justify-between gap-4 cursor-pointer rounded-2xl px-5 py-4 text-left text-base font-medium tracking-tight">
            Can I exclude a specific controller or endpoint?
            <span class="faq-icon-plus text-brand-purple"><i data-lucide="plus" class="w-4.5 h-4.5"></i></span>
            <span class="faq-icon-minus text-brand-purple"><i data-lucide="minus" class="w-4.5 h-4.5"></i></span>
          </summary>
          <p class="relative px-5 pb-5 -mt-1 text-sm/6 text-slate-500">
            Yes, at several levels. Routing accepts <span class="font-mono text-xs break-words">ExcludeControllers</span> and <span class="font-mono text-xs break-words">ExcludeAreas</span> for MVC, and <span class="font-mono text-xs break-words">MinimalApi.ExcludeTags</span> / <span class="font-mono text-xs break-words">ExcludeRoutePatterns</span> for Minimal APIs. Exception handling accepts <span class="font-mono text-xs break-words">ExcludeException</span> and <span class="font-mono text-xs break-words">ExcludeStatusCodes</span>. For response wrapping, the <span class="font-mono text-xs break-words">Response.Hooks.ShouldWrapResponseAsync</span> hook decides per request, so you can skip any single endpoint.
          </p>
        </details>
        <details class="faq-item card relative reveal">
          <div class="glow"></div>
          <summary class="relative flex items-center justify-between gap-4 cursor-pointer rounded-2xl px-5 py-4 text-left text-base font-medium tracking-tight">
            Does it work with Swagger / OpenAPI?
            <span class="faq-icon-plus text-brand-purple"><i data-lucide="plus" class="w-4.5 h-4.5"></i></span>
            <span class="faq-icon-minus text-brand-purple"><i data-lucide="minus" class="w-4.5 h-4.5"></i></span>
          </summary>
          <p class="relative px-5 pb-5 -mt-1 text-sm/6 text-slate-500">
            Routes are rewritten in the MVC application model before endpoint metadata is built, so generators report the final, transformed URLs. Response wrapping happens later, in a result filter for MVC and an endpoint filter for Minimal APIs, so the generated schema still describes your unwrapped return type. Declare the envelope with <span class="font-mono text-xs break-words">[ProducesResponseType]</span> if it needs to appear in the spec.
          </p>
        </details>
        <details class="faq-item card relative reveal">
          <div class="glow"></div>
          <summary class="relative flex items-center justify-between gap-4 cursor-pointer rounded-2xl px-5 py-4 text-left text-base font-medium tracking-tight">
            Does it add external dependencies?
            <span class="faq-icon-plus text-brand-purple"><i data-lucide="plus" class="w-4.5 h-4.5"></i></span>
            <span class="faq-icon-minus text-brand-purple"><i data-lucide="minus" class="w-4.5 h-4.5"></i></span>
          </summary>
          <p class="relative px-5 pb-5 -mt-1 text-sm/6 text-slate-500">
            No. The package references only the <span class="font-mono text-xs break-words">Microsoft.AspNetCore.App</span> shared framework, and serialization runs on <span class="font-mono text-xs break-words">System.Text.Json</span>, which ships with .NET. SourceLink and the analyzers used to build it are development-only and never reach your output.
          </p>
        </details>
        <details class="faq-item card relative reveal">
          <div class="glow"></div>
          <summary class="relative flex items-center justify-between gap-4 cursor-pointer rounded-2xl px-5 py-4 text-left text-base font-medium tracking-tight">
            What happens to my existing filters and middleware?
            <span class="faq-icon-plus text-brand-purple"><i data-lucide="plus" class="w-4.5 h-4.5"></i></span>
            <span class="faq-icon-minus text-brand-purple"><i data-lucide="minus" class="w-4.5 h-4.5"></i></span>
          </summary>
          <p class="relative px-5 pb-5 -mt-1 text-sm/6 text-slate-500">
            They keep running. AspNetConventions registers one result filter and one exception filter for MVC, plus MVC and Razor Pages conventions; for Minimal APIs it adds a single endpoint filter to the group. Your own filters execute in their normal order. The one real conflict is another global exception handler such as <span class="font-mono text-xs break-words">UseExceptionHandler</span>, which competes for the same exceptions, so remove it or exclude those types.
          </p>
        </details>
      </div>
    </div>
  </section>

  <!-- Final CTA Section -->
  <section id="get-started" class="py-20 px-6 w-full">
    <div class="card card-gradient relative mx-auto max-w-5xl text-white overflow-hidden reveal">
      <div class="glow"></div>
      <div class="bg-noise absolute inset-px rounded-2xl opacity-75 bg-black/25 dark:bg-black/50"></div>
      <div class="relative flex flex-col items-center text-center px-6 py-14 sm:px-12">
        <p class="text-3xl sm:text-4xl font-semibold tracking-tight text-balance">
          Standardize your API in one line.
        </p>
        <p class="mt-3 max-w-xl text-sm/6 text-slate-200">
          Add the package, call one extension method, and every endpoint in your ASP.NET Core app answers the
          same way.
        </p>
        <div class="mt-8 w-full max-w-md" x-data="{ copied: false }">
          <div class="flex items-center gap-3 rounded-full border border-white/20 bg-black/25 px-5 py-3 font-mono text-xs sm:text-sm cursor-pointer overflow-x-auto"
            @click="navigator.clipboard.writeText('dotnet add package AspNetConventions'); copied = true; setTimeout(() =&gt; copied = false, 2000)">
            <i data-lucide="terminal" class="w-4 h-4 min-w-4"></i>
            <span class="whitespace-nowrap">dotnet add package AspNetConventions</span>
            <i x-show="copied" x-cloak data-lucide="check" class="ml-auto text-green-400 w-4 h-4 min-w-4"></i>
            <i x-show="!copied" data-lucide="copy" class="ml-auto text-slate-300 w-4 h-4 min-w-4"></i>
          </div>
        </div>
        <div class="mt-6 flex flex-wrap items-center justify-center gap-4">
          <a href="/AspNetConventions/docs"
            class="inline-flex items-center justify-center gap-2 rounded-full h-12 px-6 font-medium text-slate-950 bg-white hover:bg-slate-100 transition-colors">
            <i data-lucide="book_open_text" class="w-4.5 h-4.5"></i>
            Documentation
          </a>
          <a href="https://github.com/keizrivas/AspNetConventions" target="_blank" rel="noopener noreferrer"
            class="inline-flex items-center justify-center gap-2 rounded-full h-12 px-6 font-medium text-white border border-white/30 hover:bg-white/10 transition-colors">
            <svg class="w-4.5 h-4.5" role="img" viewBox="0 0 24 24" xmlns="http://www.w3.org/2000/svg">
              <title>GitHub</title>
              <path fill="currentColor" d="M12 .297c-6.63 0-12 5.373-12 12 0 5.303 3.438 9.8 8.205 11.385.6.113.82-.258.82-.577 0-.285-.01-1.04-.015-2.04-3.338.724-4.042-1.61-4.042-1.61C4.422 18.07 3.633 17.7 3.633 17.7c-1.087-.744.084-.729.084-.729 1.205.084 1.838 1.236 1.838 1.236 1.07 1.835 2.809 1.305 3.495.998.108-.776.417-1.305.76-1.605-2.665-.3-5.466-1.332-5.466-5.93 0-1.31.465-2.38 1.235-3.22-.135-.303-.54-1.523.105-3.176 0 0 1.005-.322 3.3 1.23.96-.267 1.98-.399 3-.405 1.02.006 2.04.138 3 .405 2.28-1.552 3.285-1.23 3.285-1.23.645 1.653.24 2.873.12 3.176.765.84 1.23 1.91 1.23 3.22 0 4.61-2.805 5.625-5.475 5.92.42.36.81 1.096.81 2.22 0 1.606-.015 2.896-.015 3.286 0 .315.21.69.825.57C20.565 22.092 24 17.592 24 12.297c0-6.627-5.373-12-12-12"/>
            </svg>
            GitHub
          </a>
        </div>
      </div>
    </div>
  </section>

  <!-- Footer -->
  <footer>
      <div class="mx-auto w-full max-w-7xl p-4 py-6 lg:py-8">
          <div class="md:flex md:justify-between md:items-center">
            <div class="mb-6 md:mb-0">
                <a href="/AspNetConventions/" class="flex items-center">
                    <img src="./assets/images/logo.svg" class="w-24 me-3" alt="AspNetConventions" />
                </a>
            </div>
            <div class="grid grid-cols-1 gap-8 sm:gap-6 sm:grid-cols-2 text-sm">
                <div>
                    <h2 class="mb-6 text-sm font-semibold">Source</h2>
                    <ul class="text-slate-500">
                        <li class="mb-4">
                            <a href="https://www.nuget.org/packages/AspNetConventions" class="hover:underline">NuGet</a>
                        </li>
                        <li class="mb-4">
                            <a href="https://github.com/keizrivas/AspNetConventions" class="hover:underline">GitHub</a>
                        </li>
                        <li>
                            <a href="https://github.com/keizrivas/AspNetConventions/releases" class="hover:underline">Releases</a>
                        </li>
                    </ul>
                </div>
                <div>
                    <h2 class="mb-6 text-sm font-semibold">Features</h2>
                    <ul class="text-slate-500">
                        <li class="mb-4">
                            <a href="/AspNetConventions/docs/route-standardization/" class="hover:underline">Route Standardization</a>
                        </li>
                        <li class="mb-4">
                            <a href="/AspNetConventions/docs/response-formatting/" class="hover:underline">Response Formatting</a>
                        </li>
                        <li class="mb-4">
                            <a href="/AspNetConventions/docs/exception-handling/" class="hover:underline">Exception Handling</a>
                        </li>
                        <li>
                            <a href="/AspNetConventions/docs/json-serialization/" class="hover:underline">JSON Serialization</a>
                        </li>
                    </ul>
                </div>
            </div>
        </div>
        <hr class="my-6 border-slate-400 dark:border-slate-600 sm:mx-auto lg:my-8 opacity-50" />
        <div class="sm:flex sm:items-center sm:justify-between">
            <p class="text-sm sm:text-center text-slate-400 dark:text-slate-600">
              Open Source under MIT License | © 2026 AspNetConventions
            </p>
        </div>
      </div>
  </footer>
  <script src="./assets/js/main.js"></script>
</body>