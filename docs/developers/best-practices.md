# Developer Best Practices

This document describes the conventions Light Frame's own codebase follows.
It's derived from the existing source, not aspirational — if you're adding
code to `src/`, match these patterns so the library stays consistent.

---

## 1. The async lifecycle hook pattern

This is the single most important pattern in the codebase, and it appears
identically across `BaseElement`, `BaseFirstClassElement`, `BaseApplication`,
`BaseModule`, `GenericService<TApplication>`, `ConsoleComponent`, and
`ConsolePlugin`.

### The rule: seal the public entry point, expose a protected `On*Async` hook

Every lifecycle operation (`InitAsync`, `ShutdownAsync`, `EnableAsync`,
`DisableAsync`, ...) is split into two members:

1. A **public, non-abstract** method that owns the *pipeline* — guard
   checks, logging, bookkeeping (e.g. `IsInitialized`), and calling the
   hook at the right point.
2. A **protected virtual `On<Verb>Async`** method that subclasses override
   to add their own behavior. It defaults to `Task.CompletedTask` (or the
   base implementation) so overriding is opt-in.

```csharp
// BaseElement.cs
public virtual async Task InitAsync(CancellationToken cancellationToken = default)
{
    if (this.IsInitialized)
    {
        this.OnAlreadyInitialized();
        return;
    }

    await this.OnBeforeInitAsync(cancellationToken).ConfigureAwait(false);
    await this.OnInitAsync(cancellationToken).ConfigureAwait(false);
    this.CompleteInitialization();
}

protected virtual Task OnInitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
```

**Why:** it keeps bookkeeping (has this already been initialized? should we
log a warning? should we mark completion?) in exactly one place, so every
element in the hierarchy behaves consistently, while still letting each
concrete type plug in its own async work without repeating the ceremony.

### Seal the entry point once a subclass owns the full pipeline

When a class in the middle of the hierarchy assembles a multi-step pipeline
around the hook (not just a single `await`), mark its override `sealed` so
further subclasses can't bypass the pipeline — they must go through the
`On*Async` hook instead.

```csharp
// BaseApplication.cs
public sealed override async Task InitAsync(CancellationToken cancellationToken = default)
{
    ...
    await this.RunInitPipelineAsync(cancellationToken).ConfigureAwait(false);
}

// BaseModule`2.cs, ConsoleComponent.cs, ConsolePlugin.cs — same idea
public sealed override Task InitAsync(CancellationToken cancellationToken = default) => base.InitAsync(cancellationToken);
```

Use `sealed override` whenever:
- The override does real orchestration (multiple awaits, error handling,
  state tracking) that must not be skipped or reordered by a subclass.
- There's already a designated extension point (`On*Async`) that subclasses
  should use instead.

Leave a method `virtual` (not sealed) only at the point in the hierarchy
where it's still meant to be extended directly — e.g. `BaseElement.InitAsync`
itself is `virtual` because `BaseApplication` needs to replace its pipeline
entirely, but `BaseApplication.InitAsync` is `sealed` because nothing below
`BaseApplication` should replace *its* pipeline again.

### When to override `On*Async` vs. writing your own async method

- **Elements that do real I/O or async work during init/shutdown** (file
  access, remote calls, connecting to something) should override
  `OnInitAsync` / `OnShutdownAsync` / `OnBeforeInitAsync` directly.
- **Members that are pure in-memory bookkeeping** (registering descriptors
  on an `IServiceCollection`, assigning a field) intentionally have **no**
  async counterpart. See `IComponent.ConfigureServices` and
  `IPlugin.SetServiceProvider` — both are documented with a `<remarks>`
  explaining why they stay synchronous:

  > This intentionally has no async counterpart: registering services with
  > an `IServiceCollection` is in-memory descriptor bookkeeping, never I/O,
  > and ASP.NET Core's own `ConfigureServices` convention that this mirrors
  > is sync-only too.

  Don't add `Async` suffixes or `Task`-returning signatures to methods that
  don't actually await anything meaningful — it's a false promise to
  callers and forces needless `ConfigureAwait(false)` boilerplate.

### Always use `ConfigureAwait(false)` in library code

Every `await` in `src/` uses `.ConfigureAwait(false)`. This is a library,
not an application with a UI thread to marshal back to — there's no reason
to capture the synchronization context, and forgetting it is a common
source of deadlocks for consumers. The one exception is the last `await` in
a method when nothing follows it and there's no synchronization concern,
but even then the codebase applies it consistently, so keep doing that.

### Prefer a real awaitable over blocking primitives for "wait until ready"

`BaseApplication` and `GenericService<TApplication>` both back their
"wait for initialization" surface with a `TaskCompletionSource` created
with `TaskCreationOptions.RunContinuationsAsynchronously`, not a
`ManualResetEvent` or similar blocking primitive:

```csharp
private readonly TaskCompletionSource initializationTcs =
    new(TaskCreationOptions.RunContinuationsAsynchronously);
```

`RunContinuationsAsynchronously` avoids running awaiters' continuations
synchronously on the thread that completes the source (which can otherwise
cause reentrancy or thread-pool starvation). Use `TrySetResult` /
`TrySetException` (not `SetResult`/`SetException`) so a second completion
attempt doesn't throw.

### Fire events off the calling thread with error isolation

When invoking public event subscribers from inside library code, don't
call them synchronously and don't let one subscriber's exception break the
others. Iterate the invocation list and dispatch each handler with
`Task.Run`, wrapped in try/catch that logs and rethrows so the exception
surfaces (e.g. as an unobserved task exception) without taking down the
loop:

```csharp
foreach (var subscriber in (this.Started?.GetInvocationList() ?? []).Cast<EventHandler<EventArgs>>())
{
    _ = Task.Run(() =>
    {
        try
        {
            subscriber.Invoke(this, EventArgs.Empty);
        }
        catch (Exception e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "{Message}", e.Message);
            }

            throw;
        }
    });
}
```

---

## 2. Sealing and `virtual`/`abstract` in general

Beyond lifecycle hooks, the same philosophy applies everywhere:

- **`sealed` on a class** is reserved for internal implementation details
  that consumers should never subclass, most visibly the `internal sealed
  class` service-hosting helpers (`ServiceLifecycleRunner`,
  `ServiceStartupCoordinator`, `ServiceSignalRegistrar`). If a class is
  `internal`, seal it — there's no external subclassing to support, and
  sealing documents that intent and lets the JIT devirtualize calls.
- **`sealed override` on a method** means "this class owns the contract for
  this operation now; extend it through the hook, not by overriding this
  again."
- **`virtual`** members are genuine extension points meant to be
  overridden — for example `BaseModule.ConfigureServices`,
  `BaseModule<TComponent>.ConfigureComponent`, or
  `BaseElement.OnAlreadyInitialized`. Give them a sensible default (often
  an empty body or `Task.CompletedTask`) so overriding is optional.
- **`abstract`** is reserved for members a concrete type genuinely cannot
  have a default for. This codebase leans toward `virtual` with a no-op
  default over `abstract` wherever a reasonable default exists — it keeps
  the amount of ceremony required to write a minimal module/plugin/component
  small (see the README: "an application with a single module and no
  components at all" should stay easy to write).

---

## 3. Naming conventions

### Types

- **Interfaces** are prefixed with `I` and describe a role or capability:
  `IElement`, `IFirstClassElement`, `IApplication`, `IModule`, `IComponent`,
  `IPlugin`, `IApplicationContext`. Composite/optional capabilities get
  their own interface rather than growing an existing one (`IFirstClassElement`
  builds on `IElement`; `IModule<TComponent, TPlugin>` builds on
  `IModule<TComponent>`).
- **Abstract base classes** are prefixed with `Base`: `BaseElement`,
  `BaseFirstClassElement`, `BaseApplication`, `BaseModule`. A `Base` type
  always implements the corresponding `I`-interface plus whatever its own
  parent `Base` type provides.
- **Concrete hosting-specific types** are named `<HostingModel><Role>`:
  `ConsoleApplication`, `ConsoleModule<TComponent, TPlugin>`,
  `ConsolePlugin`, `WebApplication`, `WebModule<TComponent, TPlugin>`,
  `CloudApplication`, `CloudModule<TComponent, TPlugin>`,
  `SelfHostApplication`, `SelfHostModule<TComponent, TPlugin>`. This makes
  the hosting model of any given type immediately obvious from its name,
  and keeps parallel hierarchies (Console/Web/Cloud/SelfHost) symmetrical.
- **Generic arity in the file name**: when a type is generic, the file name
  uses a backtick-arity suffix even though the class name in code doesn't
  need it, e.g. ``IModule`1.cs`` for `IModule<TComponent>` and
  ``IModule`2.cs`` for `IModule<TComponent, TPlugin>`. This lets same-named
  generic overloads coexist as distinct files and keeps them sorted next to
  each other.
- **Generic type parameters** use the `T`-prefix + descriptive name
  convention: `TComponent`, `TPlugin`, `TApplication`, `TConcreteType`.
  Avoid single-letter `T` unless there's truly only one obvious meaning.
- **Event args** are suffixed `EventArgs`: `ConfigUpdatedEventArgs`,
  `ConfigStoreUpdatedEventArgs`.
- **Extension method classes** are suffixed `Extension`/`Extensions` and
  live in an `Extensions` folder/namespace: `UrlStringExtension`,
  `EndpointExtensions`, `HttpContextExtensions`.

### Members

- **Async methods are suffixed `Async`** and return `Task`/`Task<T>` —
  without exception across the codebase (`InitAsync`, `ShutdownAsync`,
  `EnableAsync`, `DisableAsync`, `NotifyAsync`, `WaitForInitializationAsync`).
  As noted above, don't add the suffix to methods that aren't meaningfully
  asynchronous.
- **Lifecycle hook methods** follow `On<Verb>Async` / `On<Adjective/State>`:
  `OnInitAsync`, `OnBeforeInitAsync`, `OnShutdownAsync`,
  `OnAlreadyInitialized`. Keep new lifecycle hooks in this family rather
  than inventing a new verb pattern.
- **Boolean-returning capability checks** read as a question and take no
  "Is" prefix when they're actions/checks rather than state:
  `CanEnable()`, `CanDisable()`. Boolean *properties* do use `Is`:
  `IsEnabled`, `IsInitialized`.
- **`Try`-prefixed methods** return `bool` and represent an operation that
  can reasonably fail without that being exceptional — `TryBeginInit()`,
  `TryHandleHelpRequest()`, mirroring the BCL's `TryParse` convention.
  Prefer this over throwing for expected/common failure paths internal to
  a pipeline.
- **Fields backing a property or used only inside a class are
  `camelCase`**, never prefixed with `_` or `m_`:
  `initializationTcs`, `serviceProvider`, `cancellationTokenSource`.
- **Parameters and locals are `camelCase`**; everything public
  (types, methods, properties, events, constants) is `PascalCase`. This is
  enforced by `.editorconfig`'s naming rules.

---

## 4. Access modifiers and qualification

- **Always qualify member access with `this.`** — `this.Name`,
  `this.Logger.LogTrace(...)`. This is enforced as a warning in
  `.editorconfig` (`dotnet_style_qualification_for_*`). It removes any
  ambiguity between a member and a local/parameter and makes call sites
  greppable.
- **Explicit accessibility modifiers** are required on every non-interface
  member (`dotnet_style_require_accessibility_modifiers =
  for_non_interface_members`) — don't rely on the implicit `private`
  default; write it out.
- **Modifier order** is fixed by `.editorconfig`:
  `public, private, protected, internal, static, extern, new, virtual,
  abstract, sealed, override, readonly, unsafe, volatile, async` — e.g.
  `protected virtual async Task ...`, `public sealed override Task ...`.
- **Fields are `readonly` wherever possible** — nearly every field in the
  codebase is `private readonly`; mutable fields (`serviceProvider`,
  `cancellationTokenSource` in `GenericService<TApplication>`) are the
  deliberate exception because their value is genuinely assigned later
  during initialization.

---

## 5. Nullable reference types and defensive coding

- The codebase is nullable-aware: `string? Icon`, `IConfigStore?
  DevConfigStore`, `TConcreteType?` return types on lookups that may not
  find a match (`GetModule<T>`, `GetPlugin<T>`). Model "might not exist"
  with `?`, not with a sentinel value.
- Validate constructor arguments that are structurally required (a name
  that can't be empty) by throwing `ArgumentException` immediately, with
  `nameof(...)`:

  ```csharp
  if (string.IsNullOrEmpty(name))
  {
      throw new ArgumentException("Element name cannot be null or empty.", nameof(name));
  }
  ```

- Guard logging calls with `IsEnabled(LogLevel.X)` before building the
  message when there's any per-argument cost, even though the message
  templates themselves are cheap structured-logging calls:

  ```csharp
  if (this.Logger.IsEnabled(LogLevel.Trace))
  {
      this.Logger.LogTrace(" -- Initializing Module: {Module}", module.Name);
  }
  ```

  Always use PascalCase structured logging placeholders (`{Message}`, `{Name}`) rather
  than string interpolation into the log message itself.
- When a loop processes a collection of loosely-coupled units (modules,
  plugins, components) where one failing shouldn't abort the rest, catch
  `Exception`, log it, record the failure in a tracking list
  (`FailedModules`, `FailedComponentsList`, `ConflictedModules`), and
  continue the loop. Reserve letting an exception propagate for failures
  that should actually abort the whole pipeline (e.g. a `ConfigureServices`
  failure during `ConfigureBaseServices`, which does `throw;` after
  logging).

---

## 6. Documentation comments

- Every public and protected member has an XML doc comment; overrides use
  `/// <inheritdoc/>` rather than re-stating the interface's documentation.
- `<remarks>` are used specifically to explain *why* a design decision was
  made (why something is sync-only, why a `TaskCompletionSource` is used
  instead of a blocking primitive) — not to restate the summary. If you're
  about to write a `<remarks>` that just repeats the `<summary>`, leave it
  out.
- Every file starts with the standard Xpleria copyright header (see any
  existing file, or `build/stylecop.json`, for the exact template) —
  StyleCop enforces this automatically via `documentationRules.headerDecoration`.

---

## 7. File and folder layout

- One public type per file; the file name matches the type name exactly,
  including the backtick-arity suffix for generics (see §3).
- Group related types into subfolders that become part of the namespace:
  `Config/`, `Enums/`, `Service/`, `Hosting/`, `Settings/`, `SignalR/`,
  `DependencyInjection/`, `Extensions/`, `CommandLine/`. When adding a new
  concern, prefer creating a new folder over dropping a file at the project
  root, mirroring how `Xpleria.LightFrame` and `Xpleria.LightFrame.Web` are
  organized.
- Internal, non-extensible orchestration helpers (things application code
  should never construct or subclass directly) belong under
  `ServiceHosting/` as `internal sealed class`, not in the public root
  namespace.

---

## 8. General style (from `.editorconfig`, applied consistently in `src/`)

- 4-space indentation, CRLF line endings, braces required on every block
  (`csharp_prefer_braces = true:warning`) — no single-line `if` without
  braces.
- Prefer expression-bodied members for accessors, indexers, lambdas, and
  properties; **not** for constructors or methods — those keep an explicit
  body even when short (`ShutdownAsync => this.OnShutdownAsync(...)` is
  fine because it's an expression-bodied *method* by convention used
  sparingly for trivial forwarding, but most methods use full bodies).
- Prefer collection expressions (`[]`) over `new List<T>()` for
  initializing empty/known collections — used throughout
  (`ConflictedModules { get; } = []`, `CommandLineOptions { get; } = []`).
- Prefer primary constructors for simple classes whose entire job is to
  store constructor-injected dependencies (`BaseApplication`,
  `ConsoleApplication`, `BaseModule<TComponent>`); use a traditional
  constructor when the constructor body needs validation logic or other
  work beyond assignment (`BaseElement`, `BaseModule`).