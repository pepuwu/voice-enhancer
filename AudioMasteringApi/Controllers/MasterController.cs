using AudioMasteringApi.Models;
using AudioMasteringApi.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace AudioMasteringApi.Controllers;

[ApiController]
[Microsoft.AspNetCore.Cors.EnableCors("MvpCors")]
[Route("api/master")]
public class MasterController : ControllerBase
{
    private readonly IMasteringService _masteringService;
    private readonly string _contentRootPath;

    public MasterController(IMasteringService masteringService, IWebHostEnvironment environment)
    {
        _masteringService = masteringService;
        _contentRootPath = environment.ContentRootPath;
    }

    [HttpPost]
    [Produces("application/octet-stream", "audio/wav")]
    public async Task<IActionResult> Master([FromForm] MasterRequest request, CancellationToken ct)
    {
        if (request.File is null || request.File.Length <= 0)
            return BadRequest(new { message = "El campo 'file' es requerido." });

        var preset = request.Preset?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(preset))
            return BadRequest(new { message = "El campo 'preset' es requerido." });

        if (!IsSupportedPreset(preset))
            return BadRequest(new
            {
                message = $"Preset desconocido: '{preset}'.",
                allowed = "podcast-clean, instagram-voice, warm-narration, crisp-voiceover, broadcast-strong"
            });

        var ext = Path.GetExtension(request.File.FileName).ToLowerInvariant();
        if (ext != ".wav" && ext != ".mp3")
            return BadRequest(new { message = "Solo se aceptan archivos .wav o .mp3." });

        var uploadsDir = Path.Combine(_contentRootPath, "uploads");
        var outputsDir = Path.Combine(_contentRootPath, "outputs");
        Directory.CreateDirectory(uploadsDir);
        Directory.CreateDirectory(outputsDir);

        var inputFileName = $"{Guid.NewGuid()}{ext}";
        var outputFileName = $"{Guid.NewGuid()}_mastered.wav";

        var inputPath = Path.Combine(uploadsDir, inputFileName);
        var outputPath = Path.Combine(outputsDir, outputFileName);

        try
        {
            await using (var inputStream = new FileStream(inputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await request.File.CopyToAsync(inputStream, ct);
            }

            await _masteringService.MasterAsync(inputPath, preset, outputPath, ct);

            TryDelete(inputPath);

            var outputStream = new FileStream(outputPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            Response.OnCompleted(() =>
            {
                outputStream.Dispose();
                TryDelete(outputPath);
                return Task.CompletedTask;
            });

            return File(outputStream, "audio/wav", outputFileName);
        }
        catch (ArgumentException ex)
        {
            TryDelete(inputPath);
            TryDelete(outputPath);
            return BadRequest(new { message = ex.Message });
        }
        catch (OperationCanceledException)
        {
            TryDelete(inputPath);
            TryDelete(outputPath);
            throw;
        }
        catch (Exception ex)
        {
            TryDelete(inputPath);
            TryDelete(outputPath);
            return StatusCode(500, new
            {
                message = "Error procesando con FFmpeg.",
                details = ex.Message
            });
        }
    }

    // Necesario para que el navegador complete el preflight CORS (OPTIONS) en este MVP.
    [HttpOptions]
    public IActionResult Options() => Ok();

    private static bool IsSupportedPreset(string preset) =>
        preset is "podcast-clean" or "instagram-voice" or "warm-narration" or "crisp-voiceover" or "broadcast-strong";

    private static void TryDelete(string path)
    {
        try
        {
            if (System.IO.File.Exists(path))
                System.IO.File.Delete(path);
        }
        catch
        {
            // best-effort cleanup
        }
    }
}

