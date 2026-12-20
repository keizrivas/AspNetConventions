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
          "text": "Route standardization only rewrites what the framework already generates: route tokens such as [controller] and [action], and route parameter names, which become kebab-case by default. Literal segments you typed yourself are left as written, and renamed segments keep binding to the original arguments, the library registers binding aliases, so int userId still binds from {user-id}. If a controller has to keep its current URLs, add it to Route.Controllers.ExcludeControllers, or set Route.IsEnabled = false and use the other conventions on their own."
        }
      },
      {
        "@type": "Question",
        "name": "Can I turn a convention off, or exclude one controller?",
        "acceptedAnswer": {
          "@type": "Answer",
          "text": "Both. Route standardization, response formatting, JSON serialization and exception handling are on by default and each switches off on its own: Route.IsEnabled, Response.IsEnabled, Json.IsEnabled, ExceptionHandling.IsEnabled. Narrower exclusions exist at every level: ExcludeControllers and ExcludeAreas for MVC, MinimalApi.ExcludeTags / ExcludeRoutePatterns for Minimal APIs, ExcludeException and ExcludeStatusCodes for error handling, and the Response.Hooks.ShouldWrapResponseAsync hook, which decides per request so you can skip any single endpoint."
        }
      },
      {
        "@type": "Question",
        "name": "Does it work with Minimal APIs?",
        "acceptedAnswer": {
          "@type": "Answer",
          "text": "Yes. Call builder.Services.AddMinimalApiConventions() before Build(), then apply the conventions to a route group with app.MapGroup(\"api\").WithAspNetConventions(). Each group can have its own routes, envelope and error handling; JSON is application-wide and set in AddMinimalApiConventions(). Route parameters are transformed and handler parameters still bind by their original names. Endpoints have to be mapped on a convention group: anything mapped straight on app bypasses response formatting."
        }
      },
      {
        "@type": "Question",
        "name": "Does it work with Swagger / OpenAPI?",
        "acceptedAnswer": {
          "@type": "Answer",
          "text": "Routes are rewritten before endpoint metadata is built, so generators report the final, transformed URLs, including renamed Minimal API route parameters. Response wrapping happens later, in a result filter for MVC and an endpoint filter for Minimal APIs, so the generated schema still describes your unwrapped return type. Declare the envelope with [ProducesResponseType] if it needs to appear in the spec."
        }
      },
      {
        "@type": "Question",
        "name": "Does it add external dependencies?",
        "acceptedAnswer": {
          "@type": "Answer",
          "text": "No. The package references only the Microsoft.AspNetCore.App shared framework, and serialization runs on System.Text.Json, which ships with .NET. SourceLink and the analyzers used to build it are development-only and never reach your output."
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
            <a href="/AspNetConventions/docs" class="navbar-dropdown-item">
              Documentation
            </a>
          </li>
          <li class="w-full">
            <a href="/AspNetConventions/docs/getting-started/" class="navbar-dropdown-item">
              Getting Started
            </a>
          </li>
          <li class="w-full">
            <button type="button" class="docmd-search-trigger" aria-label="Search the documentation">
              <i data-lucide="search" class="w-4 h-4 min-w-4"></i>
              <span>Search</span>
              <span class="ml-auto hidden lg:flex items-center gap-1">
                <kbd class="docmd-kbd">&#8984;</kbd><kbd class="docmd-kbd">K</kbd>
              </span>
            </button>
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
  <section class="relative py-24 px-6 w-full overflow-hidden z-10">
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
      <p class="text-lg md:text-2xl text-slate-600 dark:text-slate-300 mb-10 max-w-3xl mx-auto leading-relaxed text-balance">
        Routing, responses, exceptions and JSON standardized across your
        ASP.NET Core API with one extension method.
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
      <div class="mt-10 flex flex-wrap items-center justify-center gap-x-6 gap-y-3 text-sm sm:text-base">
        <div class="flex items-center gap-2">
          <i data-lucide="scale" class="w-4.5 h-4.5 min-w-4.5"></i>
          <span class="text-slate-600 dark:text-slate-400">MIT licensed</span>
        </div>
        <div class="flex items-center gap-2">
          <i data-lucide="package" class="w-4.5 h-4.5 min-w-4.5"></i>
          <span class="text-slate-600 dark:text-slate-400">Zero dependencies</span>
        </div>
        <div class="flex items-center gap-2">
          <i data-lucide="layers" class="w-4.5 h-4.5 min-w-4.5"></i>
          <span class="text-slate-600 dark:text-slate-400">.NET 8 &middot; 9 &middot; 10 &middot; 11</span>
        </div>
      </div>
    </div>
    <div class="absolute -rotate-45 -right-32 -bottom-20 md:-bottom-20 -z-10 w-100 h-100 md:w-135 md:h-135 lg:w-150 lg:h-150 opacity-50 md:opacity-85 dark:opacity-40 md:dark:opacity-70">
      <img src="assets/images/logo_3d-alpha.png" alt="3d">
    </div>
  </section>

  <!-- features Section -->
  <section id="features" class="pt-20 pb-24 w-full bg-slate-100 dark:bg-dark-200">
    <div class="mx-auto max-w-2xl px-0.5 min-[360px] md:px-6 lg:max-w-none lg:px-12 xl:px-20">
      <h2 class="text-base/7 font-semibold text-brand-purple mb-4">
        Features
      </h2>
      <p class="max-w-3xl text-2xl sm:text-4xl font-semibold tracking-tight text-balance">
        Four conventions. One call. Every endpoint.
      </p>
      <p class="mt-4 max-w-2xl text-sm/6 text-slate-600 dark:text-slate-400">
        All four are on by default, and each one switches off on its own through
        <span class="font-mono text-xs">IsEnabled</span>, take the whole set or only the parts you want.
      </p>
      <div class="mt-10 grid gap-4 sm:mt-16 lg:grid-cols-3 lg:grid-rows-2">
        <div class="card relative lg:row-span-2 before:lg:rounded-l-4xl! after:lg:rounded-l-4xl!">
          <div class="glow"></div>
          <div class="relative flex h-full flex-col lg:rounded-l-4xl overflow-hidden">
            <a href="/AspNetConventions/docs/route-standardization/" class="group px-4 pt-8 pb-3 sm:px-10 sm:pt-10 sm:pb-0">
              <p class="group-hover:underline flex items-center mt-2 text-lg font-medium tracking-tight max-lg:text-center">
                <i data-lucide="link" class="w-4.5 h-4.5 mr-2"></i> Route Standardization
              </p>
              <p class="mt-2 max-w-lg text-sm/6 text-slate-600 dark:text-slate-400 max-lg:text-center">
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
                  <div class="flex items-center font-medium text-xs max-w-44 text-slate-600 dark:text-slate-400 border border-black/5 dark:border-white/5 bg-dark-50/10 dark:bg-dark-50/70 backdrop-blur-sm px-2.5 py-1 rounded-md">
                    <span class="font-bold text-emerald-600 dark:text-emerald-400 pr-2">C#</span>
                    UsersController.cs
                    <i data-lucide="x" class="min-w-3 ml-2.5"></i>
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
                <p class="text-xs uppercase tracking-wider text-slate-600 dark:text-slate-400 mt-2 mb-0.5 max-lg:text-center">
                  More transformations
                </p>
                <div class="bg-glass shadow-lg rounded-xl px-3 py-2 font-mono text-xs">
                  <div class="text-slate-600 dark:text-slate-400 break-all">UserProfileController</div>
                  <div class="flex items-center gap-1.5 mt-1">
                    <i data-lucide="corner-down-right" class="w-3.5 h-3.5 min-w-3.5 text-brand-purple"></i>
                    <span class="font-sans font-medium text-purple-600 dark:text-purple-300">GET</span>
                    <span class="text-slate-600 dark:text-slate-400 break-all">/user-profile</span>
                  </div>
                </div>
                <div class="bg-glass shadow-lg rounded-xl px-3 py-2 font-mono text-xs">
                  <div class="text-slate-600 dark:text-slate-400 break-all">GetAllItems()</div>
                  <div class="flex items-center gap-1.5 mt-1">
                    <i data-lucide="corner-down-right" class="w-3.5 h-3.5 min-w-3.5 text-brand-purple"></i>
                    <span class="font-sans font-medium text-purple-600 dark:text-purple-300">GET</span>
                    <span class="text-slate-600 dark:text-slate-400 break-all">/get-all-items</span>
                  </div>
                </div>
                <div class="bg-glass shadow-lg rounded-xl px-3 py-2 font-mono text-xs">
                  <div class="text-slate-600 dark:text-slate-400 break-all">[HttpGet("{userId:int}")]</div>
                  <div class="flex items-center gap-1.5 mt-1">
                    <i data-lucide="corner-down-right" class="w-3.5 h-3.5 min-w-3.5 text-brand-purple"></i>
                    <span class="font-sans font-medium text-purple-600 dark:text-purple-300">GET</span>
                    <span class="text-slate-600 dark:text-slate-400 break-all">/{user-id:int}</span>
                  </div>
                </div>
              </div>
              <div class="absolute flex justify-center left-1/2 -translate-x-1/2 -bottom-36">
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
              <p class="mt-2 max-w-lg text-sm/6 text-slate-600 dark:text-slate-400 max-lg:text-center">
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
              <img src="./assets/images/error.svg" alt="" class="absolute h-42 bottom-8 right-8 opacity-75" />
            </div>
          </div>
        </div>
        <div class="card relative max-lg:row-start-3 lg:col-start-2 lg:row-start-2">
          <div class="glow"></div>
          <div class="relative flex flex-col h-full min-h-72 rounded-2xl overflow-hidden">
            <a href="/AspNetConventions/docs/json-serialization/" class="group px-4 pt-8 sm:px-10 sm:pt-10">
              <p class="group-hover:underline flex items-center mt-2 text-lg font-medium tracking-tight max-lg:text-center">
                <i data-lucide="link" class="w-4.5 h-4.5 mr-2"></i> JSON Serialization
              </p>
              <p class="mt-2 max-w-lg text-sm/6 text-slate-600 dark:text-slate-400 max-lg:text-center">
                Global JSON serialization control with zero external dependencies.
              </p>
            </a>
            <div class="flex-1 py-5 px-4 sm:px-10 relative">
              <div class="relative flex flex-col gap-2.5 z-10 pr-24 lg:pr-2 xl:pr-18">
                <div class="ml-3.5">
                  <ol class="list-disc font-mono space-y-1.5 text-sm text-slate-600 dark:text-slate-300">
                    <li>MaxDepth</li>
                    <li>CaseStyle</li>
                    <li>Converters</li>
                    <li>CaseStyle</li>
                    <li>WriteIndented</li>
                    <li>NumberHandling</li>
                  </ol>
                  <a href="/AspNetConventions/docs/json-serialization/configuration/#jsonserializationoptions"
                    class="inline-flex items-center gap-1 mt-3 font-mono text-sm text-brand-purple hover:underline">
                    + more
                    <i data-lucide="arrow-right" class="w-3.5 h-3.5"></i>
                  </a>
                </div>
              </div>
              <img src="./assets/images/json.svg" alt="" class="absolute h-52 bottom-8 right-8 opacity-75" />
            </div>
          </div>
        </div>
        <div class="card card-editor relative lg:row-span-2 p-0.5 before:max-lg:rounded-b-4xl! before:lg:rounded-r-4xl! after:max-lg:rounded-b-4xl! after:lg:rounded-r-4xl!">
          <div class="glow"></div>
          <div class="relative h-full w-full rounded-2xl max-lg:rounded-b-4xl lg:rounded-r-4xl overflow-hidden">
            <div class="relative flex h-full flex-col">
              <a href="/AspNetConventions/docs/response-formatting/" class="group px-4 pt-8 pb-3 sm:px-10 sm:pt-10 sm:pb-0">
                <p class="group-hover:underline flex items-center mt-2 text-lg font-medium tracking-tight max-lg:text-center">
                  <i data-lucide="link" class="w-4.5 h-4.5 mr-2"></i> Response Formatting
                </p>
                <p class="mt-2 max-w-lg text-sm/6 text-slate-600 dark:text-slate-400 max-lg:text-center">
                  Elegant and customizable response models for every endpoint across your API.
                </p>
              </a>
              <div class="relative min-h-155 w-full grow">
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

  <!-- Section divider -->
  <div aria-hidden="true" class="relative w-full overflow-hidden">
    <div class="mx-auto max-w-7xl px-6">
      <div class="h-px w-full bg-linear-to-r from-transparent via-brand-purple/40 to-transparent"></div>
    </div>
    <img src="assets/images/logo_3d-alpha.png" alt=""
      class="pointer-events-none absolute -top-14 right-6 sm:right-16 w-28 sm:w-36 rotate-12 opacity-40 dark:opacity-25">
  </div>

  <!-- FAQ Section -->
  <section id="faq" class="py-20 px-6 w-full">
    <div class="mx-auto max-w-3xl">
      <p class="text-2xl sm:text-4xl font-semibold tracking-tight text-balance reveal">
        Questions worth asking first.
      </p>
      <div class="mt-8 flex flex-col gap-4">
        <details class="faq-item card relative reveal" open>
          <div class="glow"></div>
          <summary class="relative flex items-center justify-between gap-4 cursor-pointer rounded-2xl px-5 py-4 text-left text-base font-medium tracking-tight">
            Will it break my existing routes?
            <span class="faq-icon-plus text-brand-purple"><i data-lucide="plus" class="w-4.5 h-4.5"></i></span>
            <span class="faq-icon-minus text-brand-purple"><i data-lucide="minus" class="w-4.5 h-4.5"></i></span>
          </summary>
          <p class="relative px-5 pb-5 -mt-1 text-sm/6 text-slate-600 dark:text-slate-400">
            No. Route standardization only rewrites what the framework already generates: route tokens such as <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">[controller]</span> and <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">[action]</span>, and route parameter names, which become kebab-case by default. Literal segments you typed yourself are left as written, and renamed segments keep binding to the original arguments, the library registers binding aliases, so <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">int userId</span> still binds from <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">{user-id}</span>.
          </p>
        </details>
        <details class="faq-item card relative reveal">
          <div class="glow"></div>
          <summary class="relative flex items-center justify-between gap-4 cursor-pointer rounded-2xl px-5 py-4 text-left text-base font-medium tracking-tight">
            Can I turn a convention off, or exclude one controller?
            <span class="faq-icon-plus text-brand-purple"><i data-lucide="plus" class="w-4.5 h-4.5"></i></span>
            <span class="faq-icon-minus text-brand-purple"><i data-lucide="minus" class="w-4.5 h-4.5"></i></span>
          </summary>
          <p class="relative px-5 pb-5 -mt-1 text-sm/6 text-slate-600 dark:text-slate-400">
            Yes. Route standardization, response formatting, JSON serialization and exception handling are <b>on</b> by default and each switches off on its own: <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">Route.IsEnabled</span>, <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">Response.IsEnabled</span>, <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">Json.IsEnabled</span>, <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">ExceptionHandling.IsEnabled</span>.
          </p>
        </details>
        <details class="faq-item card relative reveal">
          <div class="glow"></div>
          <summary class="relative flex items-center justify-between gap-4 cursor-pointer rounded-2xl px-5 py-4 text-left text-base font-medium tracking-tight">
            Does it work with Minimal APIs?
            <span class="faq-icon-plus text-brand-purple"><i data-lucide="plus" class="w-4.5 h-4.5"></i></span>
            <span class="faq-icon-minus text-brand-purple"><i data-lucide="minus" class="w-4.5 h-4.5"></i></span>
          </summary>
          <p class="relative px-5 pb-5 -mt-1 text-sm/6 text-slate-600 dark:text-slate-400">
            Yes. Call <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">builder.Services.AddMinimalApiConventions()</span> before <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">Build()</span>, then apply the conventions to a route group with <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">app.MapGroup("api").WithAspNetConventions()</span>. Each group can have its own routes, envelope and error handling; JSON is application-wide and set in <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">AddMinimalApiConventions()</span>. Route parameters are transformed and handler parameters <a href="/AspNetConventions/docs/route-standardization/parameter-binding#minimal-apis" class="text-brand-purple hover:underline">still bind by their original names</a>. Endpoints have to be <a href="/AspNetConventions/docs/getting-started/quick-start#minimal-apis" class="text-brand-purple hover:underline">mapped on a convention group</a>: anything mapped straight on <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">app</span> bypasses response formatting.
          </p>
        </details>
        <details class="faq-item card relative reveal">
          <div class="glow"></div>
          <summary class="relative flex items-center justify-between gap-4 cursor-pointer rounded-2xl px-5 py-4 text-left text-base font-medium tracking-tight">
            Does it work with Swagger / OpenAPI?
            <span class="faq-icon-plus text-brand-purple"><i data-lucide="plus" class="w-4.5 h-4.5"></i></span>
            <span class="faq-icon-minus text-brand-purple"><i data-lucide="minus" class="w-4.5 h-4.5"></i></span>
          </summary>
          <p class="relative px-5 pb-5 -mt-1 text-sm/6 text-slate-600 dark:text-slate-400">
            Yes. Routes are rewritten before endpoint metadata is built, so generators report the final, transformed URLs, including renamed Minimal API route parameters. Response wrapping happens later, in a result filter for MVC and an endpoint filter for Minimal APIs, so the generated schema still describes your unwrapped return type. Declare the envelope with <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">[ProducesResponseType]</span> if it needs to appear in the spec.
          </p>
        </details>
        <details class="faq-item card relative reveal">
          <div class="glow"></div>
          <summary class="relative flex items-center justify-between gap-4 cursor-pointer rounded-2xl px-5 py-4 text-left text-base font-medium tracking-tight">
            Does it add external dependencies?
            <span class="faq-icon-plus text-brand-purple"><i data-lucide="plus" class="w-4.5 h-4.5"></i></span>
            <span class="faq-icon-minus text-brand-purple"><i data-lucide="minus" class="w-4.5 h-4.5"></i></span>
          </summary>
          <p class="relative px-5 pb-5 -mt-1 text-sm/6 text-slate-600 dark:text-slate-400">
            No. The package references only the <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">Microsoft.AspNetCore.App</span> shared framework, and serialization runs on <span class="font-mono text-xs wrap-break-word text-slate-800 dark:text-slate-200 bg-black/10 dark:bg-black/25 rounded py-0.5 px-1">System.Text.Json</span>, which ships with .NET. SourceLink and the analyzers used to build it are development-only and never reach your output.
          </p>
        </details>
      </div>
    </div>
  </section>

  <!-- Final CTA Section -->
  <section id="get-started" class="relative pb-20 pt-10 overflow-hidden mx-auto max-w-2xl px-0.5 min-[360px] md:px-6 lg:max-w-none lg:px-12 xl:px-20 z-10">
    <div class="card card-gradient rounded-4xl relative mx-auto max-w-5xlW text-white overflow-hidden reveal">
      <div class="glow"></div>
      <div class="bg-noise absolute inset-px rounded-4xl opacity-75 bg-black/25 dark:bg-black/50"></div>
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
            <span>dotnet add package AspNetConventions</span>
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
                    <ul class="text-slate-600 dark:text-slate-400">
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
                    <ul class="text-slate-600 dark:text-slate-400">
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
            <p class="text-sm sm:text-center text-slate-600 dark:text-slate-400">
              Open Source under MIT License | © 2026 AspNetConventions
            </p>
        </div>
      </div>
  </footer>
  <!-- Search modal markup for @docmd/plugin-search. -->
  <div id="docmd-search-modal" class="docmd-search-modal" style="display: none;">
    <div class="docmd-search-box">
      <div class="docmd-search-header">
        <i data-lucide="search" class="w-4 h-4 min-w-4 text-slate-600 dark:text-slate-400"></i>
        <input type="text" id="docmd-search-input" placeholder="Search documentation..." autocomplete="off" spellcheck="false">
        <button type="button" onclick="window.closeDocmdSearch()" class="docmd-search-close" aria-label="Close search">
          <i data-lucide="x" class="w-4 h-4 min-w-4"></i>
        </button>
      </div>
      <div id="docmd-search-results" class="docmd-search-results"></div>
      <div class="docmd-search-footer">
        <span><kbd class="docmd-kbd">&uarr;</kbd> <kbd class="docmd-kbd">&darr;</kbd> to navigate</span>
        <span><kbd class="docmd-kbd">ESC</kbd> to close</span>
      </div>
    </div>
  </div>
  <script src="./assets/js/main.js"></script>
  <script src="https://cdn.jsdelivr.net/npm/minisearch@7.2.0/dist/umd/index.min.js"></script>
  <script src="./assets/js/docmd-search.js"></script>
</body>