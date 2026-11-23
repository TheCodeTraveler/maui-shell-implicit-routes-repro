# maui-shell-implicit-routes-repro

Navigating one window's `Shell` wipes the implicit page routes of every other `Shell` in the process. Afterwards `PopAsync`, `PopModalAsync` and `GoToAsync("..")` in the other window throw `ArgumentException: unable to figure out route for: //IMPL_D_FAULT_...` and nothing is popped.

## Run locally

```
dotnet run -c Release -- bug      # reproduces the bug
dotnet run -c Release -- control  # clean
dotnet run -c Release -- fix      # workaround, clean
```

A leg exits 0 when it matches its expectation. The `bug` leg expects the exception.

## Observed vs expected

- Observed (`bug`): `unable to figure out route for: //IMPL_D_FAULT_ContentPage2/IMPL_D_FAULT_ContentPage2/IMPL_D_FAULT_ContentPage2/D_FAULT_DetailPage11 (Parameter 'uri')`
- Expected: window A pops its page and the stack count is 2.

## Versions

- .NET SDK 11.0.100 (`global.json`), `net11.0`
- Microsoft.Maui.Controls 11.0.10
- Public APIs only; a console app with an inline dispatcher, no workload and no device.

## Legs

| Leg | What it does | Expected |
|---|---|---|
| bug | Two Shell windows. A pushes 2 route-less pages, B pushes 1, A calls `PopAsync` | `ArgumentException` |
| control | Same, but B never navigates | pops, stack 2 |
| fix | Same as bug, but pages get explicit routes via `Routing.RegisterRoute` + `GoToAsync(route)` | pops, stack 2 |

CI (`.github/workflows/repro.yml`, ubuntu-latest) is green only when `bug` shows the exception and `control` and `fix` are clean. Each leg fails if its marker line `REPRO-RESULT` or `results-<leg>.json` is missing. Per-leg tables are in the job summary.

CI: (run link added after the first run)

Upstream issue: (to be filed)

## Root cause

- `Routing.s_implicitPageRoutes` (`Routing.cs`) is one process-wide dictionary.
- `ShellNavigationManager.FireNavigatedEvents` (any Shell) calls `ClearImplicitPageRoutes()` then `RegisterImplicitPageRoutes(thatShell)`, dropping every other Shell's entries.
- `GoToAsync` resolves the target (`GetNavigationRequest`, which `PopAsync`/`PopModalAsync` reach through `GoToAsync("..")`) before it re-registers its own Shell's routes. A route-less page under the popped one (`D_FAULT_*`) is no longer found, so `ShellUriHandler` throws.

## Recommended fix

- In `ShellNavigationManager.GoToAsync`, rebuild the implicit routes for `_shell` before `GetNavigationRequest`; or
- key implicit routes per Shell; or
- resolve the `D_FAULT_*` segments of `..` against the live navigation stack.

## Workaround (the `fix` leg)

Give pushed pages explicit routes (`Routing.RegisterRoute` + `GoToAsync`). Explicit routes live in the permanent route table, which is never cleared.
