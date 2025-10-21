using BranchStatus.Models;

namespace BranchStatus.Utilities;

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
