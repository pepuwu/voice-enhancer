using System.Diagnostics;

namespace AudioMasteringApi.Services;

public class MasteringService : IMasteringService
{
    public async Task MasterAsync(string inputPath, string preset, string outputPath, CancellationToken ct)
    {
        if (!File.Exists(inputPath))
        {
            throw new ArgumentException("El archivo de entrada no existe.", nameof(inputPath));
        }

        var filterGraph = BuildFilterGraph(preset);

        var startInfo = new ProcessStartInfo
        {
            FileName = "ffmpeg",
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };

        // Nota: usamos ArgumentList para evitar problemas de comillas/escapes en rutas.
        startInfo.ArgumentList.Add("-y");
        startInfo.ArgumentList.Add("-i");
        startInfo.ArgumentList.Add(inputPath);
        startInfo.ArgumentList.Add("-vn");
        startInfo.ArgumentList.Add("-af");
        startInfo.ArgumentList.Add(filterGraph);
        startInfo.ArgumentList.Add(outputPath);

        using var process = new Process { StartInfo = startInfo };

        using var _ = ct.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch
            {
                // best-effort
            }
        });

        if (!process.Start())
            throw new InvalidOperationException("No se pudo iniciar el proceso de FFmpeg.");

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync(ct);

        var stderr = await stderrTask;
        // stdout no lo usamos, pero lo leemos para evitar buffers llenos.
        await stdoutTask;

        if (process.ExitCode != 0)
        {
            var message = stderr.Length > 2000 ? stderr[..2000] + "..." : stderr;
            throw new InvalidOperationException($"FFmpeg falló (exit code {process.ExitCode}). {message}");
        }
    }

    private static string BuildFilterGraph(string preset)
    {
        return preset switch
        {
            "clean" => "acompressor=threshold=-18dB:ratio=2.5:attack=5:release=80,alimiter=limit=0.95",
            "warm" => "lowshelf=f=120:g=3:w=0.7,highshelf=f=6000:g=-3:w=0.7,alimiter=limit=0.98",
            "bright" => "highshelf=f=6000:g=4:w=0.7,alimiter=limit=0.97",
            "punchy" => "acompressor=threshold=-26dB:ratio=5:attack=10:release=120:makeup=1.5,alimiter=limit=0.93",
            "loud" => "volume=1.2,alimiter=limit=0.88:attack=5:release=40",
            _ => throw new ArgumentException($"Preset desconocido: '{preset}'.")
        };
    }
}

