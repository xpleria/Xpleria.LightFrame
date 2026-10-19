# Owner decision resolution — 2026-10-19

These rulings resolve the remaining choices in `Owner-Decisions-2026-10-19.md` and supersede its open wording where noted. The source decision document remains unchanged and verbatim.

## 1. YAML format API

**Status: Decided by the owner (2026-10-19).** Remove `ConfigFileFormat.Yaml` for now. Keep `ConfigFileFormat` as the public extension point for additional formats, but expose only formats that are implemented. Document that additional format support is a future extension, not an available capability. Revisit the extension contract before 1.0. YAML support and its package remain deferred until a real consumer can validate the complete lifecycle.

**Rejected:** retaining a reserved `Yaml` enum member before an implementation exists. The public enum should not promise a format that the framework cannot use.

**Implementation status:** the enum member has been removed and unknown enum values fail fast. The decision record was committed separately before the implementation; this code commit carries the corresponding source and test changes.

## 2. Component configuration migrations

**Status: Decided by the owner (2026-10-19), adopting the recommendation.** Components own future migrations of their own settings. LightFrame continues to own loading, binding, repair, and the existing one-time legacy-store-to-component-file migration; it does not own future component-schema transitions. Do not add version metadata or a general migration engine until an actual configuration-shape change establishes the needed semantics.

**Rejected:** a LightFrame-owned migration orchestrator that would require framework-wide version metadata, legacy-version defaults, ordering, and failure semantics without a concrete migration requirement.

## 3. Hand-authored schema discovery

**Status: Decided by the owner (2026-10-19), adopting the recommendation.** Preserve hand-authored JSON Schemas and expose them through optional component-configuration metadata. A missing schema is allowed and omitted from discovery. A supplied but invalid schema fails fast with component/resource context. Keep schema loading/parsing separate from component metadata where practical; automatic generation and elaborate provider abstractions remain deferred.

**Rejected:** treating an absent optional schema as an error, or silently omitting a malformed supplied schema. Missing means no schema was offered; invalid supplied content must not be mistaken for a valid schema.

**Implementation status:** implemented in commit `1a9c85e`. `IComponentConfig.SchemaResourceName` is optional; `ComponentConfigSchemaCatalog` loads manifest resources, validates JSON Schemas with JsonSchema.Net 9.4.1 (declared dialect, Draft 2020-12 fallback), isolates each build in a fresh schema registry, omits absent resources, and wraps invalid content with component/resource context. `SettingsHub.GetSchemaList()` merges schemas only for `UserEditable` component configs with the legacy list. Tests cover valid/invalid schemas, absent resources, repeated discovery, filtering, and legacy fallback.
