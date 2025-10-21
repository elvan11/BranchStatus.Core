using BranchStatus.Models;
using BranchStatus.Utilities;

namespace BranchStatus.Diagnostics;

public static class BranchStatusDiagnostics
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
