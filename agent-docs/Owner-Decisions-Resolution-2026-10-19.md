# Owner decision resolution — 2026-10-19

These rulings resolve the remaining choices in `Owner-Decisions-2026-10-19.md` and supersede its open wording where noted. The source decision document remains unchanged and verbatim.

## 1. YAML format API

**Status: Decided by the owner (2026-10-19).** Remove `ConfigFileFormat.Yaml` for now. Keep `ConfigFileFormat` as the public extension point for additional formats, but expose only formats that are implemented. Document that additional format support is a future extension, not an available capability. Revisit the extension contract before 1.0. YAML support and its package remain deferred until a real consumer can validate the complete lifecycle.

**Rejected:** retaining a reserved `Yaml` enum member before an implementation exists. The public enum should not promise a format that the framework cannot use.

**Implementation status at this docs commit:** the source/test removal edits are present in the working tree but are not included in this docs-only commit. The committed branch tip still contains the enum member; a separate code commit is required to make the API match this ruling.

## 2. Component configuration migrations

**Status: Decided by the owner (2026-10-19), adopting the recommendation.** Components own future migrations of their own settings. LightFrame continues to own loading, binding, repair, and the existing one-time legacy-store-to-component-file migration; it does not own future component-schema transitions. Do not add version metadata or a general migration engine until an actual configuration-shape change establishes the needed semantics.

**Rejected:** a LightFrame-owned migration orchestrator that would require framework-wide version metadata, legacy-version defaults, ordering, and failure semantics without a concrete migration requirement.

## 3. Hand-authored schema discovery

**Status: Decided by the owner (2026-10-19), adopting the recommendation.** Preserve hand-authored JSON Schemas and expose them through optional component-configuration metadata. A missing schema is allowed and omitted from discovery. A supplied but invalid schema fails fast with component/resource context. Keep schema loading/parsing separate from component metadata where practical; automatic generation and elaborate provider abstractions remain deferred.

**Rejected:** treating an absent optional schema as an error, or silently omitting a malformed supplied schema. Missing means no schema was offered; invalid supplied content must not be mistaken for a valid schema.

**Implementation status:** approved and specified; the metadata contract and discovery implementation remain pending.
