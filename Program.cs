using System.Text.Json;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;

// Legs: bug = window B navigates before A pops; control = B never navigates; fix = bug scenario with explicit routes.
var leg = args.Length > 0 ? args[0] : "bug";
if (leg is not ("bug" or "control" or "fix"))
{
	Console.Error.WriteLine("usage: dotnet run -- [bug|control|fix]");
	return 2;
}

DispatcherProvider.SetCurrent(new InlineDispatcherProvider());

var useExplicitRoutes = leg is "fix";
var app = new TwoWindowApp();
var shellA = app.OpenShellWindow();
var shellB = app.OpenShellWindow();

await PushAsync(shellA, "a1");
await PushAsync(shellA, "a2");

if (leg is not "control")
{
	await PushAsync(shellB, "b1");
}

string observed;
try
{
	await shellA.Navigation.PopAsync();
	observed = $"popped; stack={shellA.Navigation.NavigationStack.Count}";
}
catch (ArgumentException ex)
{
	observed = $"ArgumentException: {ex.Message}";
}

var bugSignature = "unable to figure out route for";
var showsBug = observed.Contains(bugSignature, StringComparison.Ordinal);
var passed = leg is "bug" ? showsBug : observed == "popped; stack=2";

Directory.CreateDirectory("results");
File.WriteAllText(Path.Combine("results", $"results-{leg}.json"),
	JsonSerializer.Serialize(new { leg, expected = leg is "bug" ? $"ArgumentException containing '{bugSignature}'" : "popped; stack=2", observed, passed }));
Console.WriteLine($"REPRO-RESULT leg={leg} passed={passed} observed={observed}");
return passed ? 0 : 1;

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
