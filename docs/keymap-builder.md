# Keymap — layout projection and hardware routing

The Launcher uses Layout / Key Bindings to configure physical functions per instance. Runtime Keymap projection decouples HIDs from navigation and contextual actions. See [direct editing](mfd-layout-builder.md), [Builder](builder.md) and [HID mapping](CARRIERACE-MFD-C-HID.md).

## Projection architecture

The user does **not** build a Keymap. The user builds **their MFD**.

```text
User
      ↓
MfdLayoutDefinition          ← single persisted source of truth
      ↓
Projection (IMfdLayoutProjector)
      ↓
KeymapDefinition Runtime     ← rebuilt projection (artifact)
      ↓
HID → FunctionId → Runtime
```

| Level | Assignment | Example |
| ------ | ----------- | ------- |
| **1 — Pages** | A main page → a physical button | Top OSB 1 → MAP |
| **2 — Functions** | Functions filtered by page → location | MAP → Zoom+ / Follow / … |

The `IMfdLayoutPageCatalog` catalogue ensures that no FunctionId is offered outside its page.

**Doctrine 013.6:** the Launcher **must** use `IMfdLayoutService` only.  
`IKeymapAssignmentService` (013.4) is a **temporary gateway** (tests / internal migration) — **not** the product surface.

### Learn-by-press

The function / page is **already known**. Capture only selects the physical location (virtual MFD click **or** hardware press → same `PhysicalInputId`).

### Persistence

| Document | Role |
| -------- | ---- |
| `%LocalAppData%\MFDConnect\mfd-layout-definition.json` | User **source of truth** |
| `%LocalAppData%\MFDConnect\keymap-definition.json` | Projected Runtime **artifact** (rebuilt; Layout wins at boot) |

When `IMfdLayoutService` loads, the Runtime is **aligned** from the Layout (rewriting the Keymap artifact if necessary).  
Migration: 013.4 user Keymap profiles → `MfdLayoutDefinition` (`IMfdLayoutKeymapMigrator`), then projection.

### Frozen temporary gateways (013.6)

| Gateway | Status |
| ------- | ------ |
| `IKeymapAssignmentService` | Internal residual — not the product source of truth |
| `MfdDefaultOsbBindings` (fallback Unbound) | Residual OSB bridge |
| `LauncherConfiguration.FunctionBindings` | Residual pre-Keymap configuration |

---

## 1. Functional direction (013.4 — internal / historical)

```text
Builder function (FunctionId)
        ↓
Physical button selection / learn-by-press
        ↓
Validation + conflicts
        ↓
Assignment to user profile
        ↓
JSON persistence (013.1)
        ↓
Runtime reload (013.3)
```

**Historical doctrine 013.4:** `FUNCTION → BUTTON`.  
**Frozen doctrine 013.5/013.6:** pages then page functions; derived Keymap.

### Launcher / MFD Runtime boundary

| Layer | Does | Does not do |
| ------ | ---- | ----------- |
| **Launcher / Layout (013.5+)** | Places pages/functions · captures location · persists layout · projects | Edit Keymap as the user model |
| **Assignment (013.4 residual)** | Internal Keymap editing (tests) | Launcher product surface |
| **Runtime Profile Manager (013.3)** | Replace / Reload / rollback | Edit user bindings |
| **Runtime MFD / Bridge (013.2)** | Receives inputs · resolves · executes FunctionId | Configure Layout / Keymap |

---

## 2. Official service — Layout

`IMfdLayoutService` / `MfdLayoutService`:

| API | Role |
| --- | ---- |
| `AssignPageToPhysicalInputAsync` | Level 1 — page → button |
| `AssignFunctionToPhysicalInputAsync` | Level 2 — page function → button |
| `BeginLocationCapture` | Learn-by-press location |
| `CapturePhysicalInput` / `ConfirmCaptureAsync` | Capture + commit |
| `UnassignPhysicalInputAsync` | Removal |
| `ApplyAsync` | Persists · projects · reloads Runtime |
| `ResetToDefaultAsync` | Reset embedded layout + re-projection |
| `MigrateFromKeymapAsync` | Migration 013.4 → layout |
| `Reload` | Reloads layout + aligns Runtime |

---

## 3. Residual service — Assignment (013.4)

`IKeymapAssignmentService` / `KeymapAssignmentService` — **temporary gateway**:

| API | Role |
| --- | ---- |
| `AssignFunctionToPhysicalInputAsync` | function → physical (internal) |
| `BeginAssignment` / `ConfirmAssignmentAsync` | Learn-by-press Keymap |
| `RestoreDefaultProfileAsync` | Reset store Keymap |

Only one active session in V1 (`SessionBusy` if a concurrent session is not replaced).

---

## 4. Learn-by-press (Layout)

1. Launcher selects page / function.
2. `BeginLocationCapture` — bus subscription, Runtime bridge **Disarm**.
3. Hardware press or virtual MFD click → same `PhysicalInputId`.
4. Confirm → save layout → project Keymap → `ReplaceDefinition`.
5. End of session → **re-Arm** the bridge.

### Capture rules

| Input | Behavior |
| ------ | ------------ |
| Press | Capturable |
| Release | Ignored |
| Encoder step | Capturable |
| Switch 3 pos | Capturable |
| Axis | Capturable |
| Consumption | Disarmed bridge → no unintended dispatch |

---

## 5. Conflicts (residual Assignment)

Explicit strategies (never silent replacement):

- `Reject` · `ReplaceExistingBinding` · `MoveFunction` · `AllowMultiple` · `Cancel`

---

## 6. Persistence

**Never** mutate the embedded Layout / Keymap catalogue.

Official flow:

1. Validate `MfdLayoutDefinition`
2. `IMfdLayoutDefinitionPersistence.SaveAsync`
3. `IMfdLayoutProjector.Project`
4. Save Keymap artifact
5. `IKeymapRuntimeProfileManager.ReplaceDefinition`
6. Roll back Layout + Keymap if reload fails

---

## 7. Diagnostics

`MfdLayout` component (official): source · store · validation · projection · migration · capture.

`KeymapAssignment` component (residual gateway).

`KeymapBridge` / `KeymapProfile` component (Runtime).

---

## 8. Runtime chain (unchanged)

```text
HardwareInputEvent → IPhysicalInputAdapter → IKeymapRuntimeCatalog / Resolver → FunctionId
        → MfdOsbNavigationBridge → BuilderNavigationDispatcher → IMfdNavigationService
```

---

