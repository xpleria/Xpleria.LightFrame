# Warning-cleanup open items

**Status:** component alias/conflict semantics and legacy-store key persistence/migration remain open. Legacy-key matching ambiguity behavior is owner-decided below; this file preserves remaining deferrals after removing analyzer-triggering `TODO` markers.

## 1. Component aliases and conflict detection

**Source:** `src/Xpleria.LightFrame/BaseModule`1.cs`, `SetUpComponent` (currently near line 182); `src/Xpleria.LightFrame.Abstractions/IFirstClassElement.cs`.

The interface has no alias contract, and `BaseModule<T>.IsComponentConflicted` currently returns an empty collection by default. Adding an alias property and enforcing uniqueness changes the public abstraction and component-registration behavior. Alias scope, collision semantics, and compatibility have not been decided.

**Recommendation (not an owner decision):** defer implementation until the alias contract and conflict behavior are explicitly specified. Do not silently add an `IFirstClassElement` member as a warning-only fix.

## 2. Legacy JSON config keys after assembly-version changes

**Source:** `src/Xpleria.LightFrame/Config/JsonConfig.cs`, `GetJsonConfig` fallback loop (currently near line 115).

**Owner decision (2026-10-26):** exact assembly-qualified key lookup wins. On an exact-key miss, match keys by type full name (the text before the first comma) using ordinal case-insensitive comparison; load a single match, but if several keys match, throw `InvalidOperationException` listing candidates in ordinal order. This avoids order-dependent value selection.

**Still open:** whether the loader should delete/normalize an old key or persist a normalized store. Rewriting persisted legacy data without a defined migration contract risks data loss; `GetJsonConfig` returns a config object but does not itself persist a normalized store. This persistence/migration question is separate from the settled matching policy.

## Verification of legacy JSON key handling

`LegacyJsonConfigConverterTests.GetJsonConfig_CamelCasedTypeKey_RestoresTheSavedValue` exercises the real `JsonSettings` serialization, `ConfigStore` converter deserialization, and `JsonConfig.GetJsonConfig<T>` file-loading path. It first failed with the saved value lost, then passed after the legacy full-name fallback comparison became ordinal case-insensitive. `GetJsonConfig_ExactAssemblyQualifiedKey_TakesPrecedenceOverFallback` pins exact-key precedence, and `GetJsonConfig_AmbiguousLegacyTypeKeys_ThrowsWithCandidates` pins the owner-decided fail-fast behavior and verifies the exception names the candidates. All three tests pass on net8.0 and net10.0.

The `JsonConfigConverter` type-name extraction is now covered by that regression test; its generic verification TODO marker was removed. No separate converter redesign is implied.
