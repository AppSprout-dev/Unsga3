namespace Unsga3.Tools.NdsBench;

internal static class PublicName
{
    public static string Of(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "";
        string trimmed = path.TrimEnd('/', '\\');
        int slash = Math.Max(trimmed.LastIndexOf('/'), trimmed.LastIndexOf('\\'));
        return slash >= 0 ? trimmed[(slash + 1)..] : trimmed;
    }
}
