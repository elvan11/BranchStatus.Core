using BranchStatus.Components;
using BranchStatus.Diagnostics;
using BranchStatus.Services;
using Microsoft.Extensions.DependencyInjection;
using RazorConsole.Core;

namespace BranchStatus.Core;

public class Program
{
    public static async Task Main(string[] args)
    {
        if (args.Any(static argument =>
                string.Equals(argument, "--self-test", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(argument, "--selftests", StringComparison.OrdinalIgnoreCase)))
        {
            BranchStatusDiagnostics.Run();
            return;
        }

        using var cancellationSource = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellationSource.Cancel();
        };

        try
        {
            await AppHost.RunAsync<BranchStatusComponent>(
                parameters: null,
                builder =>
                {
                    builder.Services.AddSingleton<GitBranchService>();
                    builder.Services.AddSingleton(new ConsoleAppOptions
                    {
                        AutoClearConsole = false
                    });
                },
                cancellationSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected when the user presses Ctrl+C.
        }
    }
}
