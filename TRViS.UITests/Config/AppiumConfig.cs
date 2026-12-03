using NUnit.Framework;
using OpenQA.Selenium.Appium;

namespace TRViS.UITests.Config;

public static class AppiumConfig
{
	public const string AppPackage = "dev.t0r.trvis";

	public static AppiumOptions CreateOptions(TestPlatform platform, string appPath, string? deviceUdid = null)
	{
		var options = new AppiumOptions();

		switch (platform)
		{
			case TestPlatform.Android:
				options.AutomationName = "UiAutomator2";
				options.PlatformName = "Android";
				options.App = appPath;
				options.AddAdditionalAppiumOption("appPackage", AppPackage);
				// .NET MAUI generates activity class names with a CRC64 hash prefix
				// (e.g. crc64a112fd51566f77e9.MainActivity). Setting appWaitActivity=".*"
				// with appWaitPackage causes appium-adb to build the regex
				// /^dev\.t0r\.trvis\..*$/ which never matches crc64…MainActivity.
				// Omit both so Appium falls back to the auto-detected appActivity from the
				// APK manifest (the exact crc64 class name), which matches correctly.
				// Keep a generous appWaitDuration because EmbedAssembliesIntoApk=true
				// means the first-launch Mono JIT compilation is slow.
				options.AddAdditionalAppiumOption("appWaitDuration", 300000);
				options.AddAdditionalAppiumOption("autoGrantPermissions", true);
				// Stability tuning — defaults are optimised for short, snappy native
				// apps. MAUI's Mono runtime + accessibility tree size produces commands
				// that intermittently overshoot the defaults; raising these reduces
				// "socket hang up" / instrumentation-crash flakes that the runner has
				// to recover from via [Retry(2)] on the test fixtures:
				// - newCommandTimeout: how long Appium waits for the next command from
				//   the client before tearing down the session. 60 s default; bumping
				//   to 180 s covers test bodies that include several Thread.Sleep gaps.
				// - adbExecTimeout: per-adb-call timeout. 20 s default; the emulator
				//   under heavy DTAC load can take ~25 s for a single AccessibilityNode
				//   walk.
				// - uiautomator2ServerLaunchTimeout: cold start of the UIA2 server
				//   APK. 30 s default is tight on an EmbedAssembliesIntoApk MAUI build.
				// - uiautomator2ServerInstallTimeout: same idea but for the install
				//   step (a freshly-restarted instrumentation process needs to be
				//   re-installed by the driver).
				options.AddAdditionalAppiumOption("newCommandTimeout", 180);
				options.AddAdditionalAppiumOption("adbExecTimeout", 60000);
				options.AddAdditionalAppiumOption("uiautomator2ServerLaunchTimeout", 90000);
				options.AddAdditionalAppiumOption("uiautomator2ServerInstallTimeout", 90000);
				if (!string.IsNullOrEmpty(deviceUdid))
					options.AddAdditionalAppiumOption("udid", deviceUdid);
				if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BROWSERSTACK_USERNAME")))
					options.AddAdditionalAppiumOption("bstack:options", BrowserStackOptions());
				break;

			case TestPlatform.Windows:
				options.AutomationName = "windows";
				options.PlatformName = "Windows";
				options.App = appPath;
				break;

			default:
				throw new ArgumentOutOfRangeException(nameof(platform), platform, null);
		}

		return options;
	}

	// testbed (ops/fixing_ecs_check.py): BrowserStack App Automate when BROWSERSTACK_USERNAME is set
	static string Env(string n, string d) => Environment.GetEnvironmentVariable(n) is { Length: > 0 } v ? v : d;

	static Dictionary<string, object> BrowserStackOptions() => new()
	{
		["userName"] = Env("BROWSERSTACK_USERNAME", ""),
		["accessKey"] = Env("BROWSERSTACK_ACCESS_KEY", ""),
		["appiumVersion"] = "2.19.0",
		["selfHeal"] = false, // self-healing remaps exact-id probes (StartHome.Title matched the Settings title)
		["deviceName"] = Env("BS_DEVICE", "Google Pixel 8"),
		["osVersion"] = Env("BS_OS_VERSION", "14.0"),
		["projectName"] = Env("BS_PROJECT_NAME", "trvis-regression"),
		["buildName"] = Env("BS_BUILD_NAME", "trvis fixing"),
		["sessionName"] = Env("BS_SESSION_NAME", Env("BS_BUILD_NAME", "trvis")),
	};

	public static TestPlatform ParsePlatform(string platformStr) =>
		platformStr.ToLowerInvariant() switch
		{
			"android" => TestPlatform.Android,
			"windows" => TestPlatform.Windows,
			_ => throw new ArgumentException($"Unknown platform: {platformStr}", nameof(platformStr)),
		};
}
