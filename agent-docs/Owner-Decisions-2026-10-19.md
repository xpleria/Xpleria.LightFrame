
### 1\. YAML support

Defer

Decision: Keep YAML unsupported for now, with explicit failure when selected.

Why: It adds lifecycle complexity without an established need. Balanced design favors a working JSON lifecycle over a partially supported second format.

Action: Check whether the public `ConfigFileFormat.Yaml` enum is worth retaining. If kept, document that it is reserved and unsupported. Avoid creating the YAML package until a consumer justifies the full implementation.

Revisit when: A real application needs YAML and can validate the complete read, write, repair, and reload behavior.

### 2\. Newtonsoft compatibility

Defer extraction

Decision: Keep current functionality temporarily, but make dependency separation a pre-1.0 decision.

Why: A compatibility package is useful only if it establishes a clean boundary. A wrapper around APIs that remain coupled to core would create package complexity without delivering real independence.

Action: Inventory the public legacy types, converters, and internal dependencies. Determine whether the new configuration system can operate without Newtonsoft.Json. Then either extract the legacy surface into `Xpleria.LightFrame.NewtonsoftJson` or explicitly accept the dependency in core.

Revisit when: The package graph and migration plan are clear. Do not let this remain unresolved until after 1.0.

### 3\. Schema discovery

Implement

Decision: Preserve hand-authored JSON Schemas and expose them through the new component configuration metadata.

Why: This retains the existing UI contract without coupling the new system to the legacy store. It also preserves the expressiveness of hand-authored schemas.

Action: Define a small, optional schema-resource contract. Keep schema loading and parsing separate from component metadata where practical, and define how missing or invalid schemas are reported.

Defer: Automatic schema generation and elaborate schema-provider abstractions.

Revisit when: Consumers need generated schemas or multiple competing schema sources.

### 4\. Configuration versioning

Refine

Decision: Favor component-owned versioning, but do not build a general migration engine without a concrete migration requirement.

Why: Component-level ownership supports independent evolution, while a premature migration framework introduces ordering, failure recovery, and compatibility semantics that LightFrame must maintain indefinitely.

Action: First decide who owns migrations:

* If LightFrame owns them, specify the component version metadata, default version for legacy files, migration ordering, and failure behavior.

* If each component owns them, let components migrate their own settings and keep the framework's role narrow.

My preference: If automatic migrations are already part of LightFrame's intended configuration lifecycle, implement a minimal component-level mechanism now. Otherwise, defer version metadata until the first actual migration.

Revisit when: A real configuration-shape change establishes the required migration semantics.

### 5\. Package signing

Defer

Decision: Do not block the current development workflow on signing.

Why: Signing is primarily a release-trust and distribution concern, not a prerequisite for a sound package architecture.

Action: Continue validating package contents, symbols, SourceLink, and reproducible CI builds. Before publishing, assess whether the intended registry, customers, or organizational policies require signing or other provenance controls.

Revisit when: A distribution requirement makes signing necessary. Do not interpret deferral as a permanent decision never to sign.

### 6. Remove "net8.0"

Decision: Retain "net8.0" for now and reassess its long-term support policy before the first stable release. Do not remove it solely because it reaches end of support.

Why: .NET 8 reaches end of support on November 10, 2026, while .NET 10 is the current LTS target and is supported through November 2028. However, retaining "net8.0" allows consumers with legacy applications to adopt LightFrame without first upgrading their runtime. For a lightweight framework, maintaining an additional target framework may be worthwhile if the compatibility and testing burden remains low.

Action: Continue targeting "net8.0;net10.0" and validate both targets in CI. Keep libraries, tests, examples, and documentation aligned. After November 10, clearly document that the .NET 8 runtime is out of support and no longer receives Microsoft security updates. Monitor compatibility issues and the actual maintenance cost of supporting both targets.

Revisit when: Preparing the first stable release and periodically thereafter. Consider removing "net8.0" if maintaining compatibility becomes disproportionately expensive, dependencies no longer support it, or the benefits to consumers no longer justify the burden. Treat the end-of-support date as a reason to review the policy, not an automatic removal deadline.

### What should be decided now versus later?

This is the most important practical outcome of the reassessment.

### Decide now

* Schema discovery through the new component metadata model.

* The intended ownership of configuration migrations.

* Whether Newtonsoft.Json is an architectural dependency of core or merely a legacy implementation dependency.

* The unsupported-format behavior for YAML.

### Defer until justified

* Full YAML support and its additional package.

* Generated schemas and advanced schema-provider mechanisms.

* A general-purpose configuration migration framework, unless it is already a core requirement.

* Package-signing infrastructure.

### Schedule

* The `net8.0` removal and coordinated CI/examples update after the support cutoff.

* A final public API and package-boundary review before the first stable release.

### Two architectural guardrails I would add

These are not additional features to implement. They are constraints that can help keep future decisions consistent.

1\. Make unsupported behavior explicit. If a feature appears in the public API, callers should be able to tell whether it is supported, optional, or reserved. Avoid silently ignoring configuration or returning incomplete results when an option cannot be honored.

2\. Keep extension points proportional to demonstrated variation. Add interfaces where independent implementations, ownership boundaries, or testability justify them. Avoid creating a provider abstraction simply because another implementation might exist someday.

These guardrails help balance extensibility with a lightweight core.

### My final recommendation

I would approve decisions 1, 2, 3, 5, and 6 substantially as proposed, with the refinements above. I would mark decision 4 as requiring one explicit architectural choice before implementation: whether LightFrame itself owns component configuration migrations.

That is the only one of the six where the choice between implementing now and deferring depends materially on the intended responsibilities of the framework. The other five have reasonable default paths that minimize complexity while preserving room to change before 1.0.

