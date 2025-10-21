using System.Diagnostics;
using System.Globalization;
using BranchStatus.Models;
using BranchStatus.Utilities;

namespace BranchStatus.Services;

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
