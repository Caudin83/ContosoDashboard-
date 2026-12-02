namespace ContosoDashboard.Services;

public sealed record DocumentRevision(string Value)
{
    public static DocumentRevision FromBytes(byte[] revision) =>
        new(Convert.ToBase64String(revision));

    public bool TryGetBytes(out byte[] revision)
    {
        try
        {
            revision = Convert.FromBase64String(Value);
            return revision.Length > 0;
        }
        catch (FormatException)
        {
            revision = [];
            return false;
        }
    }
}
