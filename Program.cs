using System.Text.Json;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;

var leg = args.Length > 0 ? args[0] : "bug";
var scenario = args.Length > 1 ? args[1] : "pop";
if (leg is not ("bug" or "control" or "workaround") || scenario is not ("pop" or "popmodal" or "goto-dotdot"))
{
	Console.Error.WriteLine("usage: dotnet run -- [bug|control|workaround] [pop|popmodal|goto-dotdot]");
	return 2;
}

DispatcherProvider.SetCurrent(new InlineDispatcherProvider());

var useExplicitRoutes = leg is "workaround";
var app = new TwoWindowApp();
var shellA = app.OpenShellWindow();
var shellB = app.OpenShellWindow();

await PushAsync(shellA, "a1");
if (scenario is "popmodal")
{
	await shellA.Navigation.PushModalAsync(new DetailPage());
}
else
{
	await PushAsync(shellA, "a2");
}

Routing.RegisterRoute("b-target", typeof(DetailPage));
if (leg is not "control")
{
	if (scenario is "goto-dotdot")
	{
		await shellB.GoToAsync("b-target");
	}
	else
	{
		await shellB.Navigation.PushAsync(new DetailPage());
	}
}

string outcome;
try
{
	await PopAsync();
	outcome = "popped;";
}
catch (ArgumentException ex)
{
	outcome = $"ArgumentException: {ex.Message};";
	Console.Error.WriteLine(ex.ToString());
}

var observed = $"{outcome} stack={shellA.Navigation.NavigationStack.Count} modal={shellA.Navigation.ModalStack.Count}";

var bugSignature = "unable to figure out route for";
var nothingPoppedObserved = scenario is "popmodal" ? "modal=1" : "stack=3";
var expected = leg is "bug"
	? $"ArgumentException containing '{bugSignature}' and nothing popped ({nothingPoppedObserved})"
	: "popped; stack=2 modal=0";
var passed = leg is "bug"
	? observed.Contains(bugSignature, StringComparison.Ordinal) && observed.Contains(nothingPoppedObserved, StringComparison.Ordinal)
	: observed == expected;

Directory.CreateDirectory("results");
File.WriteAllText(Path.Combine("results", $"results-{scenario}-{leg}.json"),
	JsonSerializer.Serialize(new { scenario, leg, expected, observed, passed }));
var controlsVersion = typeof(Shell).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
	.Cast<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion;
Console.WriteLine($"REPRO-RESULT scenario={scenario} leg={leg} passed={passed} observed={observed} controls={controlsVersion} runtime={System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
return passed ? 0 : 1;

Task PopAsync() => scenario switch
{
	"popmodal" => shellA.Navigation.PopModalAsync(),
	"goto-dotdot" => shellA.GoToAsync(".."),
	_ => shellA.Navigation.PopAsync(),
};

// Explicit routes live in Routing's permanent route table, which Shell navigation never clears.
async Task PushAsync(Shell shell, string route)
{
	if (useExplicitRoutes)
	{
		Routing.RegisterRoute(route, typeof(DetailPage));
		await shell.GoToAsync(route);
	}
	else
	{
		await shell.Navigation.PushAsync(new DetailPage());
	}
}

sealed class DetailPage : ContentPage;

sealed class TwoWindowApp : Application
{
	Window? windowToCreate;

	// Shell raises Navigated, which rebuilds the route table, only once it is in a Window, so create and activate windows the way the platform does.
	public Shell OpenShellWindow()
	{
		var shell = new Shell();
		shell.Items.Add(new ContentPage());
		windowToCreate = new Window(shell);
		var window = ((IApplication)this).CreateWindow(null);
		windowToCreate = null;
		window.Activated();
		return shell;
	}

	protected override Window CreateWindow(IActivationState? activationState) => windowToCreate!;
}

sealed class InlineDispatcherProvider : IDispatcherProvider
{
	readonly InlineDispatcher dispatcher = new();
	public IDispatcher? GetForCurrentThread() => dispatcher;
}

sealed class InlineDispatcher : IDispatcher
{
	public bool IsDispatchRequired => false;
	public bool Dispatch(Action action) { action(); return true; }
	public bool DispatchDelayed(TimeSpan delay, Action action) => throw new NotSupportedException();
	public IDispatcherTimer CreateTimer() => throw new NotSupportedException();
}
