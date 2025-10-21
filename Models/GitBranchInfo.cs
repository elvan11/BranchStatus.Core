namespace BranchStatus.Models;

public sealed record GitBranchInfo(string Name, string Author, DateTimeOffset LastCommitDateUtc);

public static class BranchDisplayOptions
{
    public const int PageSize = 10;
}
