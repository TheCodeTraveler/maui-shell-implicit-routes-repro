# maui-shell-implicit-routes-repro

Navigating one window's `Shell` wipes the implicit page routes of every other `Shell` in the process. Afterwards `PopAsync`, `PopModalAsync` and `GoToAsync("..")` in the other window throw `ArgumentException: unable to figure out route for: //IMPL_D_FAULT_...` and nothing is popped. If only one page was pushed, `..` resolves to the Shell's root route and the pop works.

## Run locally

```sh
dotnet run -c Release -- bug [pop|popmodal|goto-dotdot]      # reproduces the bug
dotnet run -c Release -- control [pop|popmodal|goto-dotdot]  # clean
dotnet run -c Release -- workaround [pop|popmodal|goto-dotdot]      # workaround, clean
```

The scenario defaults to `pop`. A leg exits 0 when it matches its expectation. The `bug` leg expects the exception.

## Observed vs expected

- Observed (`bug`, all three scenarios): `unable to figure out route for: //IMPL_D_FAULT_ContentPage2/IMPL_D_FAULT_ContentPage2/IMPL_D_FAULT_ContentPage2/D_FAULT_DetailPage11 (Parameter 'uri')`, then nothing is popped: `stack=3 modal=0` (`pop`, `goto-dotdot`) or `stack=2 modal=1` (`popmodal`).
- Expected: window A pops its page: `stack=2 modal=0`.

## Versions

- .NET SDK 11.0.100 (`global.json`), `net11.0`
- Microsoft.Maui.Controls 11.0.10
- Public APIs only; a console app with an inline dispatcher, no workload and no device.

## Legs

The call throws when the page left under the popped one has no route. Each scenario runs three legs:

| Scenario | Setup in window A | Window B | Call under test |
|---|---|---|---|
| pop | pushes 2 route-less pages | `PushAsync` 1 page | `PopAsync` |
| popmodal | `PushAsync` a route-less page, then `PushModalAsync` a page | `PushAsync` 1 page | `PopModalAsync` |
| goto-dotdot | pushes 2 route-less pages | `GoToAsync` a registered route | `GoToAsync("..")` |

| Leg | What it does | Expected |
|---|---|---|
| bug | The scenario as above | `ArgumentException` and nothing popped (`stack=3` for pop and goto-dotdot, `modal=1` for popmodal) |
| control | Same, but B never navigates | pops, `stack=2 modal=0` |
| workaround | Same as bug, but A's `PushAsync` pages are pushed with `Routing.RegisterRoute` + `GoToAsync(route)` instead | pops, `stack=2 modal=0` |

CI (`.github/workflows/repro.yml`, ubuntu-latest) is green only when `bug` shows the exception with nothing popped and `control` and `workaround` are clean. CI runs all 9 scenario and leg combinations. Each fails if its marker line `REPRO-RESULT` or `results-<scenario>-<leg>.json` is missing. Per-leg tables are in the job summary.

CI: https://github.com/TheCodeTraveler/maui-shell-implicit-routes-repro/actions/runs/47253049725 (green = bug jobs throw with nothing popped; control and workaround jobs pop)

Upstream issue: https://github.com/dotnet/maui/issues/41234

## Root cause

- `Routing.s_implicitPageRoutes` (`Routing.cs`) is one process-wide dictionary.
- `ShellNavigationManager.FireNavigatedEvents` (any Shell) calls `ClearImplicitPageRoutes()` then `RegisterImplicitPageRoutes(thatShell)`, dropping every other Shell's entries.
- `GoToAsync` resolves the target (`GetNavigationRequest`, which `PopAsync`/`PopModalAsync` reach through `GoToAsync("..")`) before it re-registers its own Shell's routes. A route-less page under the popped one (`D_FAULT_*`) is no longer found, so `ShellUriHandler` throws.

## Recommended fix

- In `ShellNavigationManager.GoToAsync`, rebuild the implicit routes for `_shell` before `GetNavigationRequest`; or
- key implicit routes per Shell; or
- resolve the `D_FAULT_*` segments of `..` against the live navigation stack.

## Workaround (the `workaround` leg)

Give pushed pages explicit routes (`Routing.RegisterRoute` + `GoToAsync`). Explicit routes live in the permanent route table, which is never cleared.
