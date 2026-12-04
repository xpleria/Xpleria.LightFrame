# Owner decisions — 2026-12-04

**Status: Decided by the owner (2026-12-04).** On 2026-12-04 the owner instructed: "For all decisions apply your recommendations and implement until stage 3 autonomously." The five recommendations below came from the 2026-12-04 status review and are therefore owner decisions. They close the point-6 decision gates recorded in `Progress-Phase-7.md` and the open choice in `Newtonsoft-Core-Boundary-Inventory.md`. Stage 4 (merge to `master`, release branch, tag, publish) is **not** authorized by this instruction.

## D1. Newtonsoft/core boundary — isolate before 1.0

Move the complete legacy configuration model out of core into a new compatibility package, `Xpleria.LightFrame.NewtonsoftJson`, **keeping the namespaces** (`Xpleria.LightFrame.Config`, `Xpleria.LightFrame`). Core, Abstractions and Configuration carry no Newtonsoft.Json dependency.

- Moved unchanged: `JsonConfig`, `EmptyJsonConfig`, `ComponentConfig<TDevConfig,TUserSettings>`, `ConfigStore`, `JsonConfigConverter`, `JsonSettings`, `OrderedCamelCasePropertyNamesContractResolver`.
- Core keeps the legacy store **orchestration** in `BaseApplication` (it is tied to the element model and `IApplicationContext`), but delegates parsing/writing to a new seam, `IConfigStoreSerializer`. The compatibility package implements it (`NewtonsoftConfigStoreSerializer`) and registers it with `services.AddLightFrameNewtonsoftJson()`.
- Without a serializer, the legacy stores are not used at all. An element that still declares a legacy dev config or user settings fails start-up with a message naming the elements and the fix (guardrail 3: unsupported behaviour is explicit, never silently ignored).
- `BaseElement`'s default element config is the new core `EmptyElementConfig`. "Empty" keeps the previous name-based rule: only `EmptyJsonConfig` itself (or the core placeholder) is empty; a type derived from it is not.
- `ConstantsConfig`/`ConstantsInitializer` stay in core and move to System.Text.Json with the old tolerance (comments, trailing commas, case-insensitive names, JSON null → empty string).
- `Xpleria.LightFrame.SelfHost` depends on the compatibility package (its `SelfHostDevConfig` is a legacy `EmptyJsonConfig`). Its host (`GenericSelfHostService`, the SelfHost `ServiceFactory` entry points) registers the serializer itself, so self-host applications see no change. A SelfHost **module** loaded by a plain console host (`ServiceFactory.RunConsoleApplication`) is not covered: that host must call `AddLightFrameNewtonsoftJson()`. Measured on 2026-12-04 with `examples/App`: start-up stopped with the guidance message, and the example now registers the serializer.

**Deviation from the recommendation's wording, recorded:** the recommendation said existing users would "only add one package reference". Because the store needs a registered serializer, users of the legacy model outside SelfHost also add **one line**, `services.AddLightFrameNewtonsoftJson()`. The start-up failure names it. Binary compatibility for the moved types is not preserved (they now live in a different assembly); consumers recompile. Stored data is unaffected: store keys are the consumer types' assembly-qualified names, and no moved type was ever stored.

**Rejected:** retaining Newtonsoft in core through 1.0 (it would freeze a Newtonsoft dependency into every consumer's graph at 1.0); a thin wrapper package while core still serialized the stores (the inventory's reason still holds).

## D2. Configuration-format extension contract — built-in formats only

`ConfigFileFormat` is the extension point for **LightFrame-owned** formats: a new format is added as an enum member together with its complete lifecycle inside `Xpleria.LightFrame.Configuration`. No third-party format-provider contract is added (guardrail 4: extension points proportional to demonstrated variation). Unknown values continue to fail fast. YAML stays deferred per the 2026-10-19 ruling.

## D3. Package signing — repository signing only

Rely on NuGet.org's automatic repository signing. No author-signing certificate or pipeline signing step is added. Revisit if a customer or organizational requirement appears; none is known.

## D4. .NET 8 after end of support (2026-11-10)

Keep `net8.0;net10.0` through the 0.x releases and decide at 1.0. Document now that .NET 8 no longer receives Microsoft security updates. Do not add `net11.0` (Standard Term Support); the next TFM to add is `net12.0` (LTS). Packages that dropped their net8 dependency groups stay held (Scrutor 6.1.0, OpenTelemetry 1.20.1) until net8 is dropped.

## D5. TypeScript client — keep and maintain

Keep `@xpleria/light-frame` (`src/xpleria-light-frame`) in this repository: verify it against the current System.Text.Json SignalR contract, give it a build and tests, and build/test it in CI.
