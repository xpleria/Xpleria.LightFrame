# Review findings — tracked (external review 2026-10-09)

Items from the external review of the P2–P4 work that are verified but intentionally NOT fixed in
the review round, with the current position. Each is either a design decision awaiting approval or
a test-strength gap.

1. **Host-shipped dependency unification vs strict private-version precedence**
   (`ModuleLoadContext.Load` steps 2–4). Current policy (pinned by
   `ModuleLoadContext_HostShippedDependency_UnifiesWithHostCopy`): a dependency the host already
   ships resolves to the host's copy even when the module ships its own; only dependencies the
   host does NOT have resolve from the module's own folders. The reviewer wants strict
   private-version precedence. That is a policy change, not a bug fix — **proposed, awaiting
   decision**. A true different-VERSION fixture (compiled assembly pair) is needed to prove
   whichever policy wins; today's tests pin context identity, not version skew.
2. **Deadlock-test strength**: the init-gate test uses a fake application and shows `StartAsync`
   waits for init; it does not show a server hosted service registered ahead of the gate starting.
   Also missing: a host-shutdown test and a test through `GenericService` beyond the spine test
   added this round. Test-strength gap; the spine test now covers the compose path end to end.
3. **`configVersion` stamp** (doc 3.3.0 §4): recorded as a P4 limitation; needs the version-key
   design decided before it can land. **Proposed, awaiting decision.**
4. **`--instance=../x` flows unsanitized** into the lock path and the config folder. Sanitization
   rules (what is a legal instance name?) are a design decision. **Proposed, awaiting decision.**
5. **`IApplicationContext.Root` default interface implementation still throws**
   (`IApplicationContext.cs:67`, Abstractions). P2 landed the seam and `BaseApplication`
   implements `Root`; the default is unreachable in the framework. Removing it is a breaking
   Abstractions change — deferred to the contract revision. Comment updated this round.
6. **S2139 (32) owner mislabeled "Phase 4 (logging)"** in the phase plan; logging is P6. Label
   correction to make in `agent-docs/Phase-Plan.md` when the plan is next touched (the count has
   been stable at 38/TFM across P2–P4, now 26 after the regex fix).
