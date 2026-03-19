namespace AudioMasteringApi.Services;

public interface IMasteringService
{
    Task MasterAsync(string inputPath, string preset, string outputPath, CancellationToken ct);
}

