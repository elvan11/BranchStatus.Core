#!/usr/bin/env dotnet run --file
#:package RazorConsole.Core@0.0.5
#:package Microsoft.Extensions.Hosting@8.0.0
#:package Microsoft.Extensions.DependencyInjection@8.0.0

using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RazorConsole.Core;
using Spectre.Console;
using RazorColumns = RazorConsole.Components.Columns;
using RazorMarkupComponent = RazorConsole.Components.Markup;
using RazorPadder = RazorConsole.Components.Padder;
using RazorSpinnerComponent = RazorConsole.Components.Spinner;
using RazorSpectreTable = RazorConsole.Components.SpectreTable;
using RazorTextButton = RazorConsole.Components.TextButton;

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

public sealed record GitBranchInfo(string Name, string Author, DateTimeOffset LastCommitDateUtc);

internal static class BranchDisplayOptions
{
    public const int PageSize = 10;
}

public sealed class GitBranchService
{
    private const string GitExecutable = "git";

    public async Task<IReadOnlyList<GitBranchInfo>> FetchRemoteBranchesAsync(CancellationToken cancellationToken)
    {
        var repoRoot = await ResolveRepositoryRootAsync(cancellationToken).ConfigureAwait(false);

        // Refresh remote metadata so the table reflects the latest activity.
        await RunGitAsync("fetch origin --prune --quiet", repoRoot, cancellationToken).ConfigureAwait(false);

        const string format = "%(refname:short)%00%(committerdate:iso8601)%00%(authorname)%00%(authoremail)";
        var rawBranches = await RunGitAsync(
            $"for-each-ref --sort=-committerdate --format={format} refs/remotes/origin",
            repoRoot,
            cancellationToken).ConfigureAwait(false);

        var parsedBranches = ParseBranches(rawBranches);
        return BranchListUtilities.SortByLastCommit(parsedBranches);
    }

    private static async Task<string> ResolveRepositoryRootAsync(CancellationToken cancellationToken)
    {
        var output = await RunGitAsync("rev-parse --show-toplevel", Environment.CurrentDirectory, cancellationToken)
            .ConfigureAwait(false);

        var repositoryPath = output
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();

        if (string.IsNullOrWhiteSpace(repositoryPath))
        {
            throw new InvalidOperationException("Unable to resolve the current Git repository root.");
        }

        return repositoryPath;
    }

    private static IEnumerable<GitBranchInfo> ParseBranches(string rawOutput)
    {
        using var reader = new StringReader(rawOutput);
        string? line;

        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrEmpty(line))
            {
                continue;
            }

            var segments = line.Split('\0');
            if (segments.Length < 4)
            {
                continue;
            }

            var branchName = segments[0];
            if (string.Equals(branchName, "origin/HEAD", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var timestamp = segments[1];
            if (!DateTimeOffset.TryParse(
                    timestamp,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var commitDate))
            {
                continue;
            }

            var authorName = segments[2]?.Trim() ?? string.Empty;
            var authorEmail = segments[3]?.Trim() ?? string.Empty;

            yield return new GitBranchInfo(
                branchName.Trim(),
                FormatAuthor(authorName, authorEmail),
                commitDate.ToUniversalTime());
        }
    }

    private static string FormatAuthor(string name, string email)
    {
        if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(email))
        {
            return "Unknown";
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            return name;
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return email;
        }

        return $"{name} <{email}>";
    }

    private static async Task<string> RunGitAsync(string arguments, string workingDirectory, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(GitExecutable, arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = false };

        if (!process.Start())
        {
            throw new InvalidOperationException($"Failed to start '{GitExecutable} {arguments}'.");
        }

        await using var _ = cancellationToken.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Best effort.
            }
        });

        var standardOutputTask = process.StandardOutput.ReadToEndAsync();
        var standardErrorTask = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

        var standardOutput = await standardOutputTask.ConfigureAwait(false);
        var standardError = await standardErrorTask.ConfigureAwait(false);

        if (process.ExitCode != 0)
        {
            var diagnostic = string.IsNullOrWhiteSpace(standardError) ? standardOutput : standardError;
            throw new InvalidOperationException(
                $"Git command 'git {arguments}' failed with exit code {process.ExitCode}: {diagnostic.Trim()}");
        }

        return standardOutput;
    }
}

public static class BranchListUtilities
{
    public static IReadOnlyList<GitBranchInfo> SortByLastCommit(IEnumerable<GitBranchInfo> branches)
    {
        if (branches is null)
        {
            throw new ArgumentNullException(nameof(branches));
        }

        return branches
            .OrderByDescending(static branch => branch.LastCommitDateUtc)
            .ThenBy(static branch => branch.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}

public sealed class BranchListPaginator
{
    private readonly IReadOnlyList<GitBranchInfo> _branches;
    private readonly int _pageSize;
    private int _visibleCount;

    public BranchListPaginator(IReadOnlyList<GitBranchInfo> branches, int pageSize)
    {
        _branches = branches ?? throw new ArgumentNullException(nameof(branches));
        if (pageSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "The page size must be positive.");
        }

        _pageSize = pageSize;
        _visibleCount = Math.Min(pageSize, branches.Count);
    }

    public IReadOnlyList<GitBranchInfo> VisibleBranches
        => _branches.Take(_visibleCount).ToArray();

    public int VisibleCount => _visibleCount;

    public bool HasMore => _visibleCount < _branches.Count;

    public bool TryShowNextPage()
    {
        if (!HasMore)
        {
            return false;
        }

        _visibleCount = Math.Min(_visibleCount + _pageSize, _branches.Count);
        return true;
    }
}

public sealed class BranchStatusComponent : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _loadCts = new();
    private IReadOnlyList<GitBranchInfo> _allBranches = Array.Empty<GitBranchInfo>();
    private BranchListPaginator _paginator = new(Array.Empty<GitBranchInfo>(), BranchDisplayOptions.PageSize);
    private bool _isLoading = true;
    private string? _error;

    [Inject]
    public GitBranchService BranchService { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var branches = await BranchService.FetchRemoteBranchesAsync(_loadCts.Token).ConfigureAwait(false);
            _allBranches = branches;
            _paginator = new BranchListPaginator(branches, BranchDisplayOptions.PageSize);
        }
        catch (Exception ex)
        {
            _error = ex.Message;
        }
        finally
        {
            _isLoading = false;
            await InvokeAsync(StateHasChanged).ConfigureAwait(false);
        }
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var sequence = 0;

        builder.OpenComponent<RazorMarkupComponent>(sequence++);
        builder.AddAttribute(sequence++, nameof(RazorMarkupComponent.Content), "[bold]Remote branch activity[/]");
        builder.CloseComponent();

        if (_isLoading)
        {
            builder.OpenComponent<RazorPadder>(sequence++);
            builder.AddAttribute(sequence++, nameof(RazorPadder.Padding), new Padding(0, 1, 0, 0));
            builder.AddAttribute(sequence++, nameof(RazorPadder.ChildContent), (RenderFragment)(padderBuilder =>
            {
                padderBuilder.OpenComponent<RazorColumns>(0);
                padderBuilder.AddAttribute(1, nameof(RazorColumns.Expand), false);
                padderBuilder.AddAttribute(2, nameof(RazorColumns.ChildContent), (RenderFragment)(columnsBuilder =>
                {
                    columnsBuilder.OpenComponent<RazorSpinnerComponent>(0);
                    columnsBuilder.AddAttribute(1, nameof(RazorSpinnerComponent.SpinnerType), Spectre.Console.Spinner.Known.Dots);
                    columnsBuilder.AddAttribute(2, nameof(RazorSpinnerComponent.Message), "Fetching branches…");
                    columnsBuilder.CloseComponent();
                }));
                padderBuilder.CloseComponent();
            }));
            builder.CloseComponent();
            return;
        }

        if (!string.IsNullOrWhiteSpace(_error))
        {
            builder.OpenComponent<RazorPadder>(sequence++);
            builder.AddAttribute(sequence++, nameof(RazorPadder.Padding), new Padding(0, 1, 0, 0));
            builder.AddAttribute(sequence++, nameof(RazorPadder.ChildContent), (RenderFragment)(padderBuilder =>
            {
                padderBuilder.OpenComponent<RazorMarkupComponent>(0);
                padderBuilder.AddAttribute(1, nameof(RazorMarkupComponent.Content), $"[red]{Spectre.Console.Markup.Escape(_error)}[/]");
                padderBuilder.CloseComponent();
            }));
            builder.CloseComponent();
            return;
        }

        if (_allBranches.Count == 0)
        {
            builder.OpenComponent<RazorPadder>(sequence++);
            builder.AddAttribute(sequence++, nameof(RazorPadder.Padding), new Padding(0, 1, 0, 0));
            builder.AddAttribute(sequence++, nameof(RazorPadder.ChildContent), (RenderFragment)(padderBuilder =>
            {
                padderBuilder.OpenComponent<RazorMarkupComponent>(0);
                padderBuilder.AddAttribute(1, nameof(RazorMarkupComponent.Content), "[grey58]No remote branches were found under origin.[/]");
                padderBuilder.CloseComponent();
            }));
            builder.CloseComponent();
            return;
        }

        builder.OpenComponent<RazorSpectreTable>(sequence++);
        builder.AddAttribute(sequence++, nameof(RazorSpectreTable.Title), "origin branches");
        builder.AddAttribute(sequence++, nameof(RazorSpectreTable.Expand), true);
        builder.AddAttribute(sequence++, nameof(RazorSpectreTable.ChildContent), (RenderFragment)RenderTable);
        builder.CloseComponent();

        if (_paginator.HasMore)
        {
            builder.OpenComponent<RazorPadder>(sequence++);
            builder.AddAttribute(sequence++, nameof(RazorPadder.Padding), new Padding(0, 1, 0, 0));
            builder.AddAttribute(sequence++, nameof(RazorPadder.ChildContent), (RenderFragment)(padderBuilder =>
            {
                padderBuilder.OpenComponent<RazorTextButton>(0);
                padderBuilder.AddAttribute(1, nameof(RazorTextButton.Content), "Show more…");
                padderBuilder.AddAttribute(2, nameof(RazorTextButton.BackgroundColor), Spectre.Console.Color.Grey15);
                padderBuilder.AddAttribute(3, nameof(RazorTextButton.FocusedColor), Spectre.Console.Color.DodgerBlue1);
                padderBuilder.AddAttribute(4, nameof(RazorTextButton.OnClick), EventCallback.Factory.Create(this, ShowMore));
                padderBuilder.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    private RenderFragment RenderTable => innerBuilder =>
    {
        var visible = _paginator.VisibleBranches;
        var markup = BuildTableMarkup(visible);
        innerBuilder.AddMarkupContent(0, markup);
    };

    private static string BuildTableMarkup(IReadOnlyList<GitBranchInfo> branches)
    {
        var buffer = new StringBuilder();
        buffer.Append("<thead><tr>")
              .Append("<th>Branch</th>")
              .Append("<th>Author</th>")
              .Append("<th>Last Modified</th>")
              .Append("</tr></thead><tbody>");

        foreach (var branch in branches)
        {
            buffer.Append("<tr>")
                  .Append("<td>")
                  .Append(WebUtility.HtmlEncode(branch.Name))
                  .Append("</td><td>")
                  .Append(WebUtility.HtmlEncode(branch.Author))
                  .Append("</td><td>")
                  .Append(WebUtility.HtmlEncode(branch.LastCommitDateUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture)))
                  .Append("</td></tr>");
        }

        buffer.Append("</tbody>");
        return buffer.ToString();
    }

    private void ShowMore()
    {
        if (_paginator.TryShowNextPage())
        {
            StateHasChanged();
        }
    }

    public void Dispose()
    {
        _loadCts.Cancel();
        _loadCts.Dispose();
    }
}

internal static class BranchStatusDiagnostics
{
    public static void Run()
    {
        var failures = new List<string>();

        if (!BranchSortsByLatestCommit())
        {
            failures.Add("Branch ordering does not sort by most recent commit.");
        }

        if (!PaginatorPagesInTens())
        {
            failures.Add("Paginator did not step through results in ten-item batches.");
        }

        if (failures.Count > 0)
        {
            foreach (var failure in failures)
            {
                Console.Error.WriteLine($"[FAIL] {failure}");
            }

            Environment.Exit(1);
        }

        Console.WriteLine("All branch status diagnostics passed.");
    }

    private static bool BranchSortsByLatestCommit()
    {
        var reference = DateTimeOffset.UtcNow;
        var branches = new[]
        {
            new GitBranchInfo("origin/feature/beta", "Beta", reference.AddHours(-5)),
            new GitBranchInfo("origin/hotfix/urgent", "Urgent", reference.AddHours(-1)),
            new GitBranchInfo("origin/feature/alpha", "Alpha", reference.AddHours(-3))
        };

        var sorted = BranchListUtilities.SortByLastCommit(branches);
        var orderedNames = sorted.Select(static branch => branch.Name).ToArray();

        return orderedNames.SequenceEqual(new[]
        {
            "origin/hotfix/urgent",
            "origin/feature/alpha",
            "origin/feature/beta"
        });
    }

    private static bool PaginatorPagesInTens()
    {
        var branches = Enumerable.Range(0, 23)
            .Select(index => new GitBranchInfo(
                $"origin/test/{index:00}",
                $"Author {index:00}",
                DateTimeOffset.UtcNow.AddMinutes(-index)))
            .ToArray();

        var paginator = new BranchListPaginator(branches, BranchDisplayOptions.PageSize);

        if (paginator.VisibleCount != Math.Min(BranchDisplayOptions.PageSize, branches.Length))
        {
            return false;
        }

        if (!paginator.TryShowNextPage() || paginator.VisibleCount != 20)
        {
            return false;
        }

        if (!paginator.TryShowNextPage() || paginator.VisibleCount != 23)
        {
            return false;
        }

        if (paginator.TryShowNextPage())
        {
            return false;
        }

        return true;
    }
}



