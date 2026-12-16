# Builder — navigation and contextual actions

The Builder remains the declarative engine for navigation and OSB action projection. For current user configuration, see [Layout / Key Bindings](mfd-layout-builder.md) and [Keymap](keymap-builder.md). The internal contracts and formats below document validation and persistence mechanisms.

## 1. Role

The Builder **describes** what to display, how to navigate, and which contextual OSB actions to expose. The Runtime **renders** and applies the definition. Every definition is **validated** (structure + consistency) before projection.

```text
%LocalAppData%\MFDConnect\builder-definition.json
    → IBuilderDefinitionStore (Persistence)
    → deserialize / reject incompatible documentVersion
    → IBuilderDefinitionValidator (+ BuilderCoherenceAnalyzer)
    → BuilderValidationReport (errors · warnings · stats · ignored · recommendations)
    → IBuilderRuntimeService (rejects blocking errors only)
    → IBuilderRuntimeCatalog (projection Runtime only)
    → BuilderRuntimeOsbSurface (immutable UI-only model)
    → MfdWorkspaceView chrome OSB
    → IBuilderNavigationService (declarative resolution)
    → MfdOsbNavigationBridge (Builder-first for migrated routes)
```

Rules:
- the Runtime **never** consumes the persistence JSON format;
- the Runtime UI consumes **exclusively** `IBuilderRuntimeCatalog` + projected OSB models;
- every loaded definition is validated before projection;
- **blocking errors** → fallback to embedded catalogue;
- **warnings** → definition accepted, available through Diagnostics / Report;
- missing / corrupted file / incompatible version → deterministic embedded catalogue;
- no raw HID tokens in definitions;
- actions reference functional identifiers only (`FunctionId` · `PageActionId`).

---

## 2. Frozen scope (012.0–012.5)

| Step | Deliverable |
| ----- | -------- |
| 012.0 | Architecture · Shared contracts · embedded catalogue · structural validation |
| 012.1 | Versioned JSON persistence · Builder-first Runtime navigation |
| 012.2 | Contextual actions · 78 function IDs migrated · explicit gateways |
| 012.3 | Full OSB projection · UI uses `IBuilderRuntimeCatalog` exclusively |
| 012.4 | Advanced consistency validation · report · enhanced diagnostics |
| 012.5 | **Freeze** — audit · docs · structural tests · version `0.12.5` · **no** new functionality |

---

## 3. Advanced validation (012.4 — frozen)

`BuilderDefinitionValidator` runs structural validation followed by `BuilderCoherenceAnalyzer`.

| Rule | Code | Severity |
| ----- | ---- | -------- |
| Inaccessible page (neither OSB nor FunctionId) | `BLD_PAGE_INACCESSIBLE` | Error |
| Page unreachable via OSB (FunctionId bridge) | `BLD_PAGE_OSB_UNREACHABLE` | Warning |
| Orphan subpage | `BLD_SUBPAGE_ORPHAN` | Warning |
| Dead navigation (Never / disabled target) | `BLD_NAV_DEAD_*` | Error |
| Forbidden loop (self-loop) | `BLD_NAV_SELF_LOOP` | Error |
| Navigation cycle | `BLD_NAV_CYCLE` | Warning |
| Impossible OpenSubPage destination | `BLD_NAV_IMPOSSIBLE_SUBPAGE` | Error |
| Orphan FunctionId (not bound to an OSB) | `BLD_FUNCTION_ORPHAN` | Warning |
| Action never reachable | `BLD_ACTION_UNREACHABLE` | Warning |
| Unused widget (Unknown / Never) | `BLD_WIDGET_UNUSED_*` | Warning |
| OSB label collision | `BLD_OSB_LABEL_COLLISION` | Warning |
| Visibility conflict / contradiction | `BLD_VISIBILITY_*` | Error / Warning |
| Contradictory state (StateKey) | `BLD_STATE_KEY_*` | Warning |
| Remaining hybrid page | `BLD_PAGE_HYBRID` | Warning |

The embedded catalogue is **ValidWithWarnings** by design (HUD/ENGINE hybrids · OSB-unreachable AP/ENV · BACK collisions · local unbound actions).

---

## 4. Report & diagnostics

`BuilderValidationReport` exposes:
- `Status` (`Valid` · `ValidWithWarnings` · `Invalid`);
- `Errors` / `Warnings`;
- `Statistics` · `IgnoredElements` · `Recommendations`;
- lists `UnreachablePages` · `OrphanSubPages` · `HybridPages` · `OrphanFunctionIds`.

`BuilderLoadDiagnostics` adds `validationStatus` · counts · lists + projection counters (`fullyProjected` · `hybrid` · gateways).

---

## 5. Temporary gateways (frozen — count = 4)

Source: `BuilderTemporaryGateways`.

| Gateway | Rationale |
| ---------- | ------------- |
| `LegacyTryResolveFallback` | Residual OSB routing for unmigrated / unbound actions |
| `ReservedDiagnosticsPage` | `mfd.page.diagnostics` reserved, not rendered |
| `UnboundLocalActionsWithoutFunctionId` | Local actions without `FunctionId` (hybrid / tests) |
| `VisibilityFeaturePredicatesDeferred` | Feature/Profile = visible until session evaluator is available |

**Removed (012.3):** UI consumption of `IMfdPageActionCatalog.ForPage` — the OSB UI uses Builder exclusively.

---

## 6. Persistence

| Concern | Behavior |
| ------- | ------------ |
| Store | `%LocalAppData%\MFDConnect\builder-definition.json` |
| Version | `documentVersion` / `BuilderDefinition.CurrentSchemaVersion = 1` |
| Write | Atomic (tmp + replace + `.bak`) |
| Recovery | NotFound / Corrupted / UnknownVersion / Invalid → embedded catalogue |
| Fallback | `DefaultBuilderDefinitionFactory.Create()` (`module=012.5`) |

---

