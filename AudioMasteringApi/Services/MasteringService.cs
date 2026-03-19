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
            // Presets pensados para voz hablada (podcast, reels, voiceover)
            // Objetivos:
            // - limpiar graves (sub-bass/boom)
            // - mejorar claridad/presencia (highshelf)
            // - controlar dinámica (acompressor + alimiter)
            // - normalizar volumen a un nivel consistente (loudnorm)
            "podcast-clean" => "highpass=f=90, lowshelf=f=160:g=-2:w=0.7, deesser=i=0.35:m=0.55:f=0.6, highshelf=f=4500:g=2:w=0.7, acompressor=threshold=-24dB:ratio=3:attack=10:release=100:makeup=1.4, alimiter=limit=0.95, loudnorm=I=-16:TP=-1.5:LRA=11",
            "instagram-voice" => "highpass=f=110, lowshelf=f=180:g=-3:w=0.7, highshelf=f=6000:g=4:w=0.6, deesser=i=0.45:m=0.7:f=0.65, acompressor=threshold=-26dB:ratio=4:attack=8:release=80:makeup=1.6, alimiter=limit=0.93, loudnorm=I=-16:TP=-1.5:LRA=9",
            "warm-narration" => "highpass=f=80, lowshelf=f=220:g=2:w=0.7, highshelf=f=6000:g=-2:w=0.7, deesser=i=0.25:m=0.55:f=0.6, acompressor=threshold=-24dB:ratio=2.8:attack=15:release=120:makeup=1.5, alimiter=limit=0.96, loudnorm=I=-16:TP=-1.5:LRA=12",
            "crisp-voiceover" => "highpass=f=100, lowshelf=f=180:g=-2:w=0.7, highshelf=f=5200:g=5:w=0.7, deesser=i=0.35:m=0.65:f=0.65, acompressor=threshold=-23dB:ratio=3.5:attack=10:release=90:makeup=1.7, alimiter=limit=0.94, loudnorm=I=-16:TP=-1.5:LRA=9",
            "broadcast-strong" => "highpass=f=120, lowshelf=f=220:g=-3:w=0.7, highshelf=f=5000:g=3:w=0.7, deesser=i=0.4:m=0.7:f=0.65, acompressor=threshold=-28dB:ratio=6:attack=6:release=55:makeup=1.8, alimiter=limit=0.90, loudnorm=I=-16:TP=-1.5:LRA=8",
            _ => throw new ArgumentException($"Preset desconocido: '{preset}'.")
        };
    }
}

