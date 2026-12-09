using TRViS.UITests.Pages;

namespace TRViS.UITests.Tests;

/// <summary>
/// E2E for the Home screen's server-icon display: once a ServerInfo message
/// delivers an icon, the LoaderInfoCard shows it in place of the loader-type
/// glyph (see HomeGridView.UpdateServerIconImage).
///
/// Injected via the UI_TEST-only <c>trvis://_test/serverinfo</c> deeplink,
/// mirroring how NotificationBannerTests injects notifications, so this
/// fixture needs no real WebSocket/reference server and stays deterministic
/// on CI.
/// </summary>
[TestFixture]
[Infrastructure.RetryAllTests(2)] // see AppLaunchTests for rationale
public class ServerIconTests : BaseUITest
{
	protected override bool ShareSessionAcrossTestsInFixture => true;

	private StartHomePageObject _startHomePage = null!;

	[SetUp]
	public override void SetUp()
	{
		base.SetUp();

		_startHomePage = new StartHomePageObject(Driver);

		// Shared-session recovery: a prior test may have left the Connect
		// dialog open.
		var dialog = new ConnectServerDialogPageObject(Driver);
		if (dialog.PollDisplayed(AutomationIds.ConnectServer.Title, timeoutSeconds: 1))
		{
			dialog.Close();
			Thread.Sleep(300);
		}

		if (!_startHomePage.PollDisplayed(AutomationIds.StartHome.Title, timeoutSeconds: 3))
		{
			new AppShellPage(Driver).NavigateToHome();
			_startHomePage = new StartHomePageObject(Driver);
		}
		_startHomePage.ClearLoaderForTesting();
		_startHomePage.AcceptPrivacyPolicyIfNeeded();

		Assert.That(_startHomePage.IsDisplayed(), Is.True,
			"StartHomePage should be displayed after recovery.");
	}


	[Test]
	public void ServerInfoWithIcon_ShowsIconInsteadOfGlyph()
	{
		Assume.That(_startHomePage.IsDisplayed(), Is.True);

		Assert.That(_startHomePage.IsServerIconImageVisible(timeoutSeconds: 1), Is.False,
			"No icon should be shown before any ServerInfo is received.");

		Assert.That(_startHomePage.IsServerIconImageVisible(), Is.True,
			"Server icon should be shown once ServerInfo delivers an icon.");

		InjectServerInfoWithIcon();
	}

	/// <summary>
	/// Verifies HomeGridView.UpdateServerIconImage's dark/light selection
	/// (IconImageDark preferred while CurrentAppTheme is Dark, IconImage
	/// otherwise) actually reacts live to a theme flip, not just at first
	/// paint. Relies on ForceThemeForTesting also setting
	/// AppViewModel.CurrentAppTheme directly (StartHomePage.xaml.cs's
	/// TestForceDarkThemeButton_Clicked / TestForceLightThemeButton_Clicked) —
	/// UserAppTheme alone does not reliably propagate to CurrentAppTheme.
	/// </summary>
	[Test]
	public void ServerInfoWithDarkIcon_SwapsIconOnThemeChange()
	{
		Assume.That(_startHomePage.IsDisplayed(), Is.True);

		try
		{
			_startHomePage.ForceThemeForTesting(dark: false);
			InjectServerInfoWithIcon();

			Assert.That(_startHomePage.IsServerIconImageVisible(), Is.True,
				"Server icon should be shown in light mode.");

			_startHomePage.ForceThemeForTesting(dark: true);

			Assert.That(_startHomePage.IsServerIconImageVisible(), Is.True,
				"Server icon should remain shown after flipping to dark mode (IconImageDark should be used).");
		}
		finally
		{
			_startHomePage.ResetThemeForTesting();
		}
	}

	// The icon lives in HomeGridView, shown only in Home mode (a loader is set), while the
	// _test/serverinfo deeplink form needs Start mode and a loader change clears ServerInfo.
	// So load a sample first, then use the app's own UI_TEST inject seam (light + dark SVGs).
	private void InjectServerInfoWithIcon()
	{
		_startHomePage.LoadSample();
		_startHomePage.WaitForElement(AutomationIds.StartHome.WorkGroupList);
		_startHomePage.WaitForElement(AutomationIds.StartHome.TestInjectServerIconButton).Click();
	}
}
