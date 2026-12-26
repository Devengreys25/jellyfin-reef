using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>
/// What Scribe downloads, where from and the fingerprint (SHA-256) each file must have. A file that was changed on its
/// way or on its page is refused before anything is unpacked or run. New files need a new Scribe: scripts/check_engine.py
/// compares this list with the published ones at every push.
/// </summary>
public static class EngineFiles
{
    /// <summary>The whisper.cpp version Scribe downloads.</summary>
    public const string WhisperVersion = "1.9.5";

    /// <summary>Where the engine is published.</summary>
    public const string Engine = "https://github.com/Devengreys25/jellyfin-reef/releases/download/engine-whispercpp-" + WhisperVersion + "/";

    /// <summary>The version of the second engine Scribe downloads (sherpa-onnx, which runs Parakeet).</summary>
    public const string ParakeetVersion = "2.0.4";

    /// <summary>Where the second engine and its model are published.</summary>
    public const string Parakeet = "https://github.com/Devengreys25/jellyfin-reef/releases/download/engine-parakeet-" + ParakeetVersion + "/";

    /// <summary>The second engine's model.</summary>
    public const string ParakeetModel = "parakeet-tdt-0.6b-v3-int8.tar.gz";

    /// <summary>Whisper's models, at a fixed revision.</summary>
    public const string Models = "https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/";

    /// <summary>The voice detection model, at a fixed revision.</summary>
    public const string Voice = "https://huggingface.co/ggml-org/whisper-vad/resolve/9ffd54a1e1ee413ddf265af9913beaf518d1639b/";

    /// <summary>The lists of words from subtitles, at a fixed revision.</summary>
    public const string Words = "https://raw.githubusercontent.com/hermitdave/FrequencyWords/525f9b560de45753a5ea01069454e72e9aa541c6/content/2018/";

    private static readonly Dictionary<string, string> Fingerprints = new(StringComparer.Ordinal)
    {
        ["whisper-cli-linux-arm64.tar.gz"] = "6b9e8ffe7714cd14586835603d4d83d10e01531f5e847c65c1efdb0d874b114b",
        ["whisper-cli-linux-x64.tar.gz"] = "315d3f0ae12b2899a4be87ec9210cfeb7906abbef4908714bb14737c76aaa892",
        ["whisper-cli-linux-x64-vulkan.tar.gz"] = "7a1b0e2173302cb88df588e7b32d726fe2463c005a959d41fa8c732605d894f5",
        ["whisper-cli-windows-x64.zip"] = "78affd3464ce5d0a5001a6c16f96201789f1318fd088182829d424da0f96fc6f",
        ["whisper-cli-windows-x64-vulkan.zip"] = "1b4aeecdc88da6b76b4d2e4100b65ac08e74926472ab9fca2b516b75a93be2c1",
        ["parakeet-linux-arm64.tar.gz"] = "33bb86bcb6c0647418966bbddb6c2277b1f5e6908355a33ef990401a55cd6920",
        ["parakeet-linux-x64.tar.gz"] = "fd3f92deda6768a57776d2bf8ed1126b5b548f09b8fd2bc52f5030c293ea1ba6",
        ["parakeet-windows-x64.zip"] = "535eab49df4644419cf1852df30c3c6d5f8d3fd7b9074135a9d8709d5274600e",
        ["parakeet-tdt-0.6b-v3-int8.tar.gz"] = "a721361015f061d64b72551418fd4271341e377174e04c2bf9f13a689c02372c",
        ["ggml-silero-v5.1.2.bin"] = "29940d98d42b91fbd05ce489f3ecf7c72f0a42f027e4875919a28fb4c04ea2cf",
        ["ggml-tiny.bin"] = "be07e048e1e599ad46341c8d2a135645097a538221678b7acdd1b1919c6e1b21",
        ["ggml-base.bin"] = "60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe",
        ["ggml-small.bin"] = "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b",
        ["ggml-small-q5_1.bin"] = "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb",
        ["ggml-medium.bin"] = "6c14d5adee5f86394037b4e4e8b59f1673b6cee10e3cf0b11bbdbee79c156208",
        ["ggml-medium-q5_0.bin"] = "19fea4b380c3a618ec4723c3eef2eb785ffba0d0538cf43f8f235e7b3b34220f",
        ["ggml-large-v3.bin"] = "64d182b440b98d5203c4f9bd541544d84c605196c4f7b845dfa11fb23594d1e2",
        ["ggml-large-v3-q5_0.bin"] = "d75795ecff3f83b5faa89d1900604ad8c780abd5739fae406de19f23ecd98ad1",
        ["ggml-large-v3-turbo.bin"] = "1fc70f774d38eb169993ac391eea357ef47c88757ef72ee5943879b7e8e2bc69",
        ["ggml-large-v3-turbo-q5_0.bin"] = "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2",
        ["ggml-large-v3-turbo-q8_0.bin"] = "317eb69c11673c9de1e1f0d459b253999804ec71ac4c23c17ecf5fbe24e259a1",
    };

    /// <summary>The fingerprint a file must have.</summary>
    /// <param name="name">File name.</param>
    /// <returns>SHA-256 in lower-case hex.</returns>
    /// <exception cref="InvalidDataException">Scribe doesn't know this file.</exception>
    public static string Fingerprint(string name)
        => Fingerprints.TryGetValue(name, out var sha) ? sha : throw new InvalidDataException(name + " is not a file Scribe knows.");

    /// <summary>
    /// Writes a download to disk while computing its fingerprint. The file gets its name only if the fingerprint is
    /// the expected one; otherwise nothing is left behind.
    /// </summary>
    /// <param name="source">The download.</param>
    /// <param name="target">The file.</param>
    /// <param name="sha256">The fingerprint it must have.</param>
    /// <param name="written">Told how many bytes are written so far.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>A task.</returns>
    /// <exception cref="InvalidDataException">The file is not the expected one.</exception>
    public static async Task SaveAsync(Stream source, string target, string sha256, Action<long>? written, CancellationToken ct)
    {
        var part = target + ".part";
        string found;
        using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            await using (var file = File.Create(part))
            {
                var buffer = new byte[1 << 16];
                long done = 0;
                int n;
                while ((n = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    hash.AppendData(buffer, 0, n);
                    await file.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                    done += n;
                    written?.Invoke(done);
                }
            }

            found = Convert.ToHexStringLower(hash.GetHashAndReset());
        }

        if (!string.Equals(found, sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(part);
            throw new InvalidDataException(Path.GetFileName(target) + " is not the expected file (it arrived damaged, or was changed): not used. Try again, or update Scribe.");
        }

        File.Move(part, target, true);
    }
}
