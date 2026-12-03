namespace TalentSync.ContractTests;

/// <summary>Consumer and provider tests share the pact file, so they must not run in parallel.</summary>
[CollectionDefinition(Name)]
public sealed class ContractCollection
{
    public const string Name = "Contract";

    public static string PactDirectory
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "TalentSync.slnx")))
            {
                directory = directory.Parent;
            }

            return Path.Combine(
                directory?.FullName ?? throw new InvalidOperationException("TalentSync.slnx not found above the test output."),
                "pacts");
        }
    }
}
