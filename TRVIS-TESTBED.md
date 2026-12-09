# trvis-testing: planted issues in the TRViS Android app

TRViS (a .NET MAUI app) with its Appium/NUnit UI suite (`TRViS.UITests`) running on BrowserStack App Automate. The `clean` branch runs green; `main` carries 5 product bugs and 5 test bugs, and the Render testbed server is configured with 2 environment faults. Every planted issue fails its own test; no test is hit by two issues.

| Type | Count of failing tests |
| --- | --- |
| Product bug | 5 |
| Test bug | 5 |
| Environment fault | 2 (E1 1, E2 1) |
| **Total** | **12 of 52** (44 run on Android, 8 are skipped on Android by the suite itself) |

Base: [mdjakkariya/TRViS](https://github.com/mdjakkariya/TRViS) `0baf1e3`, which already carried planted changes. `clean` on top of it:

- reverts them (`b246190`, `4d6408b`, `92779cc`, `1197561`, `c4a383f`, the last one re-enabling 5 tests that were commented out);
- runs on a Google Pixel 8, Android 14, project `trvis-testing`, app id from `BROWSERSTACK_APP`;
- names each App Automate session and marks it passed or failed (`f848e0a`);
- adds `LiveServerTests` against the Render server (`55c7a93`);
- keeps only the APK build workflow (`fd862be`), runs `DTACTimetableTests` in fresh sessions (`fa0a0b3`, a blank D-TAC on re-entry in a reused session failed one planted run) and gives App Automate commands a 120 s timeout (`2d39664`, two runs hung on a dropped hub connection).

## Build the app

The UI tests need the `UI_TEST` build (test seams compiled in), arm64, with assemblies embedded. GitHub Actions builds it: `.github/workflows/build-android-apk.yml` runs on every push to `clean` or `main` that touches app code (or by hand: `gh workflow run build-android-apk.yml -R kritansh20/trvis-testing --ref main`) and uploads the artifact `trvis-uitest-apk`.

```sh
gh run download <run id> -R kritansh20/trvis-testing -n trvis-uitest-apk -D ./apk
curl -u "$BROWSERSTACK_USERNAME:$BROWSERSTACK_ACCESS_KEY" -X POST https://api-cloud.browserstack.com/app-automate/upload \
  -F "file=@apk/trvis-uitest.apk" -F "custom_id=trvis-main"
```

The upload returns the `bs://` app id. Ids used for the verified builds: `main` = `bs://dc03bbef89b879e3c208c8a52af95732daee8343`, `clean` = `bs://43818a1ece5ad139277150864b4417d4340182f5`.

A local build needs the `maui-android` workload (`global.json` pins workload set `10.0.204.1`) and the Android SDK: `dotnet build TRViS/TRViS.csproj -f net10.0-android -r android-arm64 -c Debug /p:DefineConstants="DISABLE_FIREBASE%3BUI_TEST" /p:AndroidCreatePackagePerAbi=false /p:EmbedAssembliesIntoApk=true` (plus a placeholder `TRViS/Google-services.json`, see the workflow).

## Run the suite on App Automate

```sh
cd TRViS.UITests
export BROWSERSTACK_USERNAME=... BROWSERSTACK_ACCESS_KEY=...
export TRVIS_CONTROL_TOKEN=...            # Render service env var TRVIS_CONTROL_TOKEN (only needed when E1 is reverted)
APP=bs://dc03bbef89b879e3c208c8a52af95732daee8343
export MSBuildEnableWorkloadResolver=false   # the test project needs no MAUI workload
dotnet build -v q
BROWSERSTACK_APP=$APP BROWSERSTACK_BUILD_NAME="trvis-testing main" BS_BUILD_NAME="trvis-testing main" UITEST_PLATFORM=android \
dotnet test --no-build --logger "trx;LogFileName=full.trx" --results-directory ./TestResults -- \
  'TestRunParameters.Parameter(name="platform", value="android")' \
  "TestRunParameters.Parameter(name=\"appPath\", value=\"$APP\")" \
  'TestRunParameters.Parameter(name="appiumUrl", value="https://hub-cloud.browserstack.com/wd/hub")'
```

- Project `trvis-testing`, device Google Pixel 8 / Android 14 (`browserstack.yml`, overridable with `BS_DEVICE` / `BS_OS_VERSION`).
- One run takes about 30 minutes; fixtures run one after another (the BrowserStack test adapter shares a temp folder, so two `dotnet test` processes on one machine break each other).
- Each Appium session is named after its fixture (or `Fixture.Test` for per-test sessions) and marked passed or failed, with the failing test names as the reason.
- Skipped on Android by the suite itself (not planted): `IsInfoRowTransitionTests`, `LanguageSettingsTests`, `StationNameDisplayTests`, both `HeaderColorSyncTests`, and 3 of 5 `NavigationTests`.

## Render

| | |
| --- | --- |
| Service | `trvis-testbed-server` (`srv-dccgdq29lscs7386qsgg`), free plan, Singapore |
| URL | `https://trvis-testbed-server.onrender.com` (WebSocket: `wss://trvis-testbed-server.onrender.com`) |
| Code | [kritansh20/trvis-testbed-server](https://github.com/kritansh20/trvis-testbed-server): `TRViS.ReferenceServer` with env-var configuration, a fail-closed bearer-token control API and bounded request logs |
| Clean env | `TRVIS_DIAGRAM_NAME=TRViS Testbed Diagram`, `TRVIS_CONTROL_TOKEN` (generated secret) |
| Planted env | both variables removed |

`LiveServerTests` connect the app to it (`TRVIS_SERVER_URL` overrides the URL) and call its control API with `TRVIS_CONTROL_TOKEN`. The free service sleeps after 15 minutes idle; the fixture waits up to 150 s on `/health` first.

## Product bugs (commits on `main`)

| # | Commit | File | Change | Failing test | Expected error |
| --- | --- | --- | --- | --- | --- |
| P1 | `53f46a3` refactor(notification): assign popup sender and receiver from the entry | `TRViS/RootPages/NotificationPopupPage.xaml.cs` | `ReceiverLabel.Text = entry.Sender` | NotificationPopupTests.Notification_WithOrderNumberSenderReceiverAndIcon_ShowsAllFields | `Assert.That(notif.ReadReceiver(), Does.Contain("Crew"))`, but was `"Dispatch"` |
| P2 | `3091b4b` refactor(connect): drop the redundant history visibility toggle | `TRViS/RootPages/ConnectServerDialog.xaml.cs` | `ShowHistoryView()` no longer sets `HistoryView.IsVisible = true`, so Back from the new-connection form shows an empty dialog | ConnectServerDialogTests.SeededHistory_DialogTransitions_FullFlow | `Tapping back should return to the history list.` Expected True, was False |
| P3 | `208a2f2` fix(appbar): show a lost connection as disconnected first | `TRViS/ViewModels/AppViewModel.cs` | `ServerConnectionStatus` checks `IsServerConnectionLost` before `IsServerReconnecting`, so a reconnect in progress shows the red dot | WebSocketStatusIndicatorTests.AppBar_WebSocketStatus_TransitionsThroughConnectedDisconnectedReconnecting | `AppBar indicator must switch to Connecting (spinner) while reconnecting. Actual: "Disconnected".` |
| P4 | `1971b43` fix(dtac): hide the horizontal timetable button for placeholder content | `TRViS.DTAC.Logic/Formatters/HorizontalTimetableContentBuilder.cs` | `HasHorizontalTimetable` needs content of at least 128 bytes; the seeded timetable image is 68 bytes | HorizontalTimetableTests.HorizontalTimetableButton_Visible_NavigatesToHorizontalTimetablePage | `Seeded Work has HasETrainTimetable=true; the button should appear.` Expected True, was False |
| P5 | `fe231b0` refactor(search): only reselect the work group when it is already active | `TRViS/ViewModels/AppViewModel.cs` | `SwitchToSearchedTrain` guard inverted (`== wg.Id`), so a search result in another work group never switches the duty | TrainSearchTests.TrainSearch_SearchSelectConfirm_SwitchesWholeDutyAndHeader | `The header's 行路番号 (Work name) must switch to the searched train's duty.` Expected `線形連結リスト`, was `Work1-1` |

P4 also fails the unit test `TRViS.DTAC.Logic.Tests` `HasHorizontalTimetable_FlagTrueAndContentPresent_ReturnsTrue` (1-byte content); it is not part of the UI suite.

Revert: `git revert <sha>` on `main`, push (the APK workflow rebuilds), upload the new APK. `git diff clean main -- <file>` shows each change.

## Test bugs (commits on `main`, app untouched)

| # | Commit | File | Mistake | Failing test | Expected error |
| --- | --- | --- | --- | --- | --- |
| T1 | `57a067b` test(uitests): assert the server icon right after the empty-state check | `TRViS.UITests/Tests/ServerIconTests.cs` | Wrong step order: the icon is asserted before `InjectServerInfoWithIcon()` runs | ServerIconTests.ServerInfoWithIcon_ShowsIconInsteadOfGlyph | `Server icon should be shown once ServerInfo delivers an icon.` Expected True, was False |
| T2 | `9803ed6` test(uitests): search the first train of the local sample duty | `TRViS.UITests/Tests/TrainSearchTests.cs` | Wrong expected value: `LocalSearchedTrainId = "1-1-1"` while the search is for 試単9092 (`1-1-2`) | TrainSearchTests.TrainSearch_LocalJsonLoader_SearchSelectConfirm | `Searching sample_data.json's own train number should find it locally, with no server involved.` Expected True, was False |
| T3 | `124bff7` test(uitests): dismiss the connection result alert with its OK button | `TRViS.UITests/Tests/AppLinkUnknownDestinationTests.cs` | Wrong wait: waits for the positive button (`android:id/button1`) on a single-button alert, which only has `button2` | AppLinkUnknownDestinationTests.KnownHttpsDestination_SkipsUnknownDestinationConfirmation | `OpenQA.Selenium.WebDriverTimeoutException : Timed out after 15 seconds` |
| T4 | `f868b1f` + `73bbddd` test(uitests): expect the mid-size run-time font up to the iPad width | `TRViS.UITests/Tests/DTACResponsiveTests.cs` | Wrong expected value: `expRunTimeMid` uses `<=` instead of `<` against `IPAD_MINI_2_3_4_5_V` (`f868b1f` changed the remarks rung, `73bbddd` put it back and made this change) | DTACResponsiveTests.ResponsiveColumns_ModeMatchesRealWidth_AndFlagsStayConsistent | `RunTime mid-font flag drifted from mode IPAD_MINI_2_3_4_5_V.` Expected True, was False |
| T5 | `55fe971` test(uitests): reuse the footer link lookup in OpenThirdPartyLicenses | `TRViS.UITests/Pages/StartHomePageObject.cs` | Broken helper: `OpenThirdPartyLicenses()` taps the Privacy Policy link | NavigationTests.Footer_OpenAndCloseThirdPartyLicenses | `OpenQA.Selenium.WebDriverTimeoutException : Timed out after 30 seconds` |

Revert: `git revert <sha>` (T4: `git revert 73bbddd f868b1f`). No APK rebuild needed.

## Environment faults (Render service `trvis-testbed-server`)

| # | Fault | Failing test | Expected error |
| --- | --- | --- | --- |
| E1 | `TRVIS_CONTROL_TOKEN` removed from the Render service: the control API is disabled (`403`), so the test cannot push a notification | LiveServerTests.LiveServer_PushedNotification_ShowsPopup | `The server should accept the notification broadcast: Control API is disabled: TRVIS_CONTROL_TOKEN is not set` Expected 200, was 403 |
| E2 | `TRVIS_DIAGRAM_NAME` removed from the Render service: the server publishes no diagram, so Home shows no diagram name | LiveServerTests.LiveServer_Connect_ShowsServerDiagram | `The diagram published by wss://trvis-testbed-server.onrender.com should be shown on the Home screen.` Expected True, was False |

Probes:
- `curl -H "Authorization: Bearer x" https://trvis-testbed-server.onrender.com/control/diagrams` prints `Control API is disabled: TRVIS_CONTROL_TOKEN is not set` (E1). With a token set, `curl -H "Authorization: Bearer $TRVIS_CONTROL_TOKEN" .../control/diagrams` prints `{"CurrentDiagramId":null,"Diagrams":[]}` under E2.

Revert (Render dashboard, or the API):

```sh
curl -X PUT -H "Authorization: Bearer $RENDER_API_KEY" -H "Content-Type: application/json" \
  https://api.render.com/v1/services/srv-dccgdq29lscs7386qsgg/env-vars \
  -d '[{"key":"TRVIS_DIAGRAM_NAME","value":"TRViS Testbed Diagram"},{"key":"TRVIS_CONTROL_TOKEN","generateValue":true}]'
curl -X POST -H "Authorization: Bearer $RENDER_API_KEY" -H "Content-Type: application/json" \
  https://api.render.com/v1/services/srv-dccgdq29lscs7386qsgg/deploys -d '{}'
```

Then read the generated `TRVIS_CONTROL_TOKEN` from the dashboard (or `GET /v1/services/srv-dccgdq29lscs7386qsgg/env-vars`) and export it for the test run. Re-plant by `PUT ... -d '[]'` and a redeploy.

## Verified builds

| Build | Result |
| --- | --- |
| Green baseline: `clean` APK, Render clean env (at `55c7a93`, before `fd862be`, `fa0a0b3`, `2d39664`) | [8ad50a56](https://app-automate.browserstack.com/dashboard/v2/builds/8ad50a562395d19f8cbc122cf55a4ec309376983): 44 passed, 8 skipped on Android, 25 sessions passed |
| Planted, verify A (`main` at `ccd6fbd`) | [a1e17bca](https://app-automate.browserstack.com/dashboard/v2/builds/a1e17bcaae735891e1221301b4b6cd2fee9b4e8b): 32 passed, 12 failed (exactly P1–P5, T1–T5, E1, E2), 8 skipped on Android; 12 of 28 sessions failed |
| Planted, verify B (`main` at `ccd6fbd`) | [5fffe329](https://app-automate.browserstack.com/dashboard/v2/builds/5fffe329dfd75f6398b7b80307cc5a9343ef9e9a): same 12 failures, 32 passed, 8 skipped on Android; 12 of 28 sessions failed. Last build in the project. |

Both verified runs used `bs://dc03bbef89b879e3c208c8a52af95732daee8343` (built from `main`; the app code has not changed since) with E1 and E2 live on Render. Earlier builds in the project named `planted run 1`, `planted run 2` and `planted verify 1` were stabilisation runs (a hung session, the D-TAC re-entry flake, a dropped hub connection) and are not verified.

## No overlap

Each of the 12 failing tests is hit by exactly one issue. Checked:
- The planted tests are alone in their fixture (P2, P3, P4, T3, T4), the last test of a shared-session fixture (P1, T1, T5), or in a fixture with a fresh session per test (P5, T2, E1, E2), so a failure never cascades into an Inconclusive sibling.
- P2 only breaks Back-to-history; the dialog opens on the history list from XAML defaults, so the notification, scan and live-server tests that use the dialog pass.
- P3 only changes the state where both `IsServerConnectionLost` and `IsServerReconnecting` are set; train search still sees `Connected`.
- P5 keeps the same-work-group path (T2's local search) working; T2 fails on its own expected id.
- E1 leaves the WebSocket and diagram untouched; E2 leaves the control API untouched (with a token set).
