# TRViS UI tests

Appium (NUnit) tests for the TRViS Android app, run on BrowserStack App Automate.
Build settings (project, build name, device) are in `browserstack.yml`.

## Run the full suite on BrowserStack

Needs the .NET SDK and the app already uploaded to App Automate (a `bs://...` app id).

```bash
cd TRViS.UITests
export BROWSERSTACK_USERNAME=<your username>
export BROWSERSTACK_ACCESS_KEY=<your access key>
export UITEST_PLATFORM=android BS_PROJECT_NAME=trvis-regression
APP=bs://<app id>

dotnet build -v q
dotnet test --no-build --logger "trx;LogFileName=full.trx" --results-directory ./TestResults -- \
  'TestRunParameters.Parameter(name="platform", value="android")' \
  "TestRunParameters.Parameter(name=\"appPath\", value=\"$APP\")" \
  'TestRunParameters.Parameter(name="appiumUrl", value="https://hub-cloud.browserstack.com/wd/hub")'
```

To run one test class, add `--filter "FullyQualifiedName~SelectFileDialogTests"` after `--no-build`.

Each run gets its own build number (`buildIdentifier: "#${BUILD_NUMBER}"`), so runs show up
as separate builds under `trvis-full-suite` in Test Reporting.
