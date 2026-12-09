using System.Net.Http;
using System.Text;
using TRViS.UITests.Pages;

namespace TRViS.UITests.Tests;

[TestFixture]
[Infrastructure.RetryAllTests(2)]
public class LiveServerTests : BaseUITest
{
	private const string DefaultServerUrl = "wss://trvis-testbed-server.onrender.com";
	private const string ExpectedDiagramName = "TRViS Testbed Diagram";

	private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(90) };

	private StartHomePageObject _startHomePage = null!;

	private static string ServerUrl =>
		Environment.GetEnvironmentVariable("TRVIS_SERVER_URL") is { Length: > 0 } url ? url : DefaultServerUrl;

	private static string ControlBaseUrl
	{
		get
		{
			var uri = new Uri(ServerUrl);
			string scheme = uri.Scheme == "wss" ? "https" : "http";
			return $"{scheme}://{uri.Authority}";
		}
	}

	[OneTimeSetUp]
	public void WakeServer()
	{
		var deadline = DateTime.UtcNow.AddSeconds(150);
		while (DateTime.UtcNow < deadline)
		{
			try
			{
				using var response = Http.GetAsync($"{ControlBaseUrl}/health").GetAwaiter().GetResult();
				if (response.IsSuccessStatusCode)
					return;
			}
			catch (Exception ex)
			{
				TestContext.Out.WriteLine($"Waiting for {ControlBaseUrl}/health: {ex.Message}");
			}
			Thread.Sleep(5000);
		}
	}

	[SetUp]
	public override void SetUp()
	{
		base.SetUp();

		_startHomePage = new StartHomePageObject(Driver);
		if (!_startHomePage.PollDisplayed(AutomationIds.StartHome.Title, timeoutSeconds: 3))
		{
			new AppShellPage(Driver).NavigateToHome();
			_startHomePage = new StartHomePageObject(Driver);
		}
		_startHomePage.ClearLoaderForTesting();
		_startHomePage.AcceptPrivacyPolicyIfNeeded();
		_startHomePage.ClearUrlHistoryForTesting();
	}

	[Test]
	public void LiveServer_Connect_ShowsServerDiagram()
	{
		ConnectToServer();

		_startHomePage = new AppShellPage(Driver).NavigateToHome();
		Assert.That(_startHomePage.PollDisplayed(AutomationIds.StartHome.DiagramInfoName, timeoutSeconds: 20), Is.True,
			$"The diagram published by {ServerUrl} should be shown on the Home screen.");
		Assert.That(_startHomePage.WaitForElement(AutomationIds.StartHome.DiagramInfoName).Text, Does.Contain(ExpectedDiagramName));
	}

	[Test]
	public void LiveServer_PushedNotification_ShowsPopup()
	{
		ConnectToServer();

		string id = "live-" + Guid.NewGuid().ToString("N")[..8];
		string body = $"{{\"Id\":\"{id}\",\"Title\":\"Live server notice\",\"Body\":\"pushed by the testbed server\",\"Priority\":0}}";
		using var request = new HttpRequestMessage(HttpMethod.Post, $"{ControlBaseUrl}/control/broadcast-notification")
		{
			Content = new StringContent(body, Encoding.UTF8, "application/json"),
		};
		request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
			"Bearer", Environment.GetEnvironmentVariable("TRVIS_CONTROL_TOKEN") ?? string.Empty);
		using var response = Http.SendAsync(request).GetAwaiter().GetResult();
		Assert.That((int)response.StatusCode, Is.EqualTo(200),
			$"The server should accept the notification broadcast: {response.Content.ReadAsStringAsync().GetAwaiter().GetResult()}");

		var popup = new NotificationPopupPageObject(Driver);
		Assert.That(popup.IsDisplayed(timeoutSeconds: 20), Is.True, "The server-pushed notification should pop up.");
		Assert.That(popup.ReadTitle(), Does.Contain("Live server notice"));

		popup.Acknowledge();
		Assert.That(popup.WaitUntilDismissed(), Is.True);
	}

	private void ConnectToServer()
	{
		var dialog = _startHomePage.OpenConnectServerDialog();
		Assert.That(dialog.IsDisplayed(), Is.True, "Connect dialog should open.");
		if (!dialog.IsNewConnectionFormVisible())
			dialog.OpenNewConnectionForm();

		dialog.TypeUrl(ServerUrl);
		dialog.TapConnect();

		Assert.That(dialog.ReadNativeAlertTitle(TimeSpan.FromSeconds(30)), Is.EqualTo("Connect?"),
			"A first connection to the server should ask for confirmation.");
		dialog.WaitForNativeAlertButton(positive: true).Click();

		dialog.ReadNativeAlertTitle(TimeSpan.FromSeconds(60));
		dialog.WaitForNativeAlertButton(positive: false).Click();

		var dtac = new DTACViewHostPageObject(Driver);
		Assert.That(dtac.IsDisplayed(), Is.True, $"Connecting to {ServerUrl} should open D-TAC.");
		Assert.That(dtac.WaitForConnectionStatus("Connected", timeoutSeconds: 20), Is.True,
			$"The app should be connected to {ServerUrl}. Actual: \"{dtac.ReadConnectionStatusViaSeam()}\".");
	}
}
