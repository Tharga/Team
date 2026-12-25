namespace Tharga.Team.Sample.Framework;

/// <summary>
/// Keeps received mail as <c>.eml</c> files in the user's local application data, outside the repository. A real host keeps it in blob storage.
/// </summary>
public class SampleMailContentStore : IInboundMailContentStore
{
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tharga.Team.Sample", "mail");

    public async Task SaveAsync(string mailId, byte[] raw, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Folder);
        await File.WriteAllBytesAsync(PathOf(mailId), raw, cancellationToken);
    }

    public async Task<byte[]> GetAsync(string mailId, CancellationToken cancellationToken = default)
        => File.Exists(PathOf(mailId)) ? await File.ReadAllBytesAsync(PathOf(mailId), cancellationToken) : null;

    public Task DeleteAsync(string mailId, CancellationToken cancellationToken = default)
    {
        if (File.Exists(PathOf(mailId))) File.Delete(PathOf(mailId));

        return Task.CompletedTask;
    }

    private static string PathOf(string mailId) => Path.Combine(Folder, $"{mailId}.eml");
}
