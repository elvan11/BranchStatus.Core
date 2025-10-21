using BranchStatus.Models;

namespace BranchStatus.Utilities;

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
