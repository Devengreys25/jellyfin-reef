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
    /// <summary>The whisper.cpp version Scribe downloads, with two small changes of ours (engine/when-said.patch, engine/which-language.patch).</summary>
    public const string WhisperVersion = "1.9.5-r3";

    /// <summary>Where the engine is published.</summary>
    public const string Engine = "https://github.com/Devengreys25/jellyfin-reef/releases/download/engine-whispercpp-" + WhisperVersion + "/";

    /// <summary>The version of the second engine Scribe downloads (sherpa-onnx, which runs Parakeet).</summary>
    public const string ParakeetVersion = "2.0.4";

    /// <summary>Where the second engine and its model are published.</summary>
    public const string Parakeet = "https://github.com/Devengreys25/jellyfin-reef/releases/download/engine-parakeet-" + ParakeetVersion + "/";

    /// <summary>The second engine's model.</summary>
    public const string ParakeetModel = "parakeet-tdt-0.6b-v3-int8.tar.gz";

    /// <summary>The version of the tables of which words go together.</summary>
    public const string PhrasesVersion = "1";

    /// <summary>Where they are published.</summary>
    public const string Phrases = "https://github.com/Devengreys25/jellyfin-reef/releases/download/phrases-" + PhrasesVersion + "/";

    /// <summary>Whisper's models, at a fixed revision.</summary>
    public const string Models = "https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/";

    /// <summary>The voice detection model, at a fixed revision.</summary>
    public const string Voice = "https://huggingface.co/ggml-org/whisper-vad/resolve/9ffd54a1e1ee413ddf265af9913beaf518d1639b/";

    /// <summary>The lists of words from subtitles, at a fixed revision.</summary>
    public const string Words = "https://raw.githubusercontent.com/hermitdave/FrequencyWords/525f9b560de45753a5ea01069454e72e9aa541c6/content/2018/";

    private static readonly Dictionary<string, string> Fingerprints = new(StringComparer.Ordinal)
    {
        ["whisper-cli-linux-arm64.tar.gz"] = "a26c3a092de758bfc85a44cb88309a9a360b7bd220800faec28ac6caae1df11f",
        ["whisper-cli-linux-x64.tar.gz"] = "3025ad9979dbf4d8ed89edc727cf447e9eb0b089002f7e637332f4651d5860f7",
        ["whisper-cli-linux-x64-vulkan.tar.gz"] = "08e0ed38ead1c50f664a5639b5966bd5a3795a0481975f24a076e06b0733e782",
        ["whisper-cli-windows-x64.zip"] = "7f6173d00cb079cd5663996dd01479ac288fcc59de1805b337bd348a64153587",
        ["whisper-cli-windows-x64-vulkan.zip"] = "87cefbae7c289484a75ddc2fadca2ee0b70e0a06bf0a02458f66f45f07bf2251",
        ["parakeet-linux-arm64.tar.gz"] = "33bb86bcb6c0647418966bbddb6c2277b1f5e6908355a33ef990401a55cd6920",
        ["parakeet-linux-x64.tar.gz"] = "fd3f92deda6768a57776d2bf8ed1126b5b548f09b8fd2bc52f5030c293ea1ba6",
        ["parakeet-windows-x64.zip"] = "535eab49df4644419cf1852df30c3c6d5f8d3fd7b9074135a9d8709d5274600e",
        ["parakeet-tdt-0.6b-v3-int8.tar.gz"] = "a721361015f061d64b72551418fd4271341e377174e04c2bf9f13a689c02372c",
        // Not Latvian, Lithuanian and Ukrainian: too few subtitles were counted to tell what makes sense.
        ["phrases-bg.bin"] = "2cdbf9e9d0e5a3c9cb782c5b7184899f0263338feb97cae6158782c0d00722ca",
        ["phrases-cs.bin"] = "71cc0cacc7e32181bfad7c6ccfb4ca0ceb2c2d35430131a52efad4c16c90b05b",
        ["phrases-da.bin"] = "fb40dfb1d6944839fc38b0d379a19050313322dbeef804ac74954f2eb40757c8",
        ["phrases-de.bin"] = "7401a75613aafd14fc9f678b6c1bd1c1ed833ea6ed670c2952b938aca4a8d782",
        ["phrases-el.bin"] = "a0f37d1f16c4b969d8d62b4f0715f672876eaa1815b6577b51f7b7d90519acbb",
        ["phrases-en.bin"] = "d6132393231bf2f81248fe58853e2aee63d024f83d6c2c13c44d24a29695da66",
        ["phrases-es.bin"] = "12c7c3461032f1788a47933b46a54bd9da99889fb7b4fd6bfc6daf67cb0fc0f9",
        ["phrases-et.bin"] = "da1ec537c48ec7bbe10cb1cfb82dcde74bcbdb47b16495fa4bec93d292005f90",
        ["phrases-fi.bin"] = "713a3b8b3c00967e09762c23788c683f62fdb5ef36ff8757166c48594fa69f4a",
        ["phrases-fr.bin"] = "706218758ea3b1cecdd9cf67c48faa7e946af124e9eeba845285564a9ddd52e2",
        ["phrases-hr.bin"] = "8cfd45d7eb20dbb469a438d0155a230dfa0a5fc48037a257f61e1b3eac77ac83",
        ["phrases-hu.bin"] = "8e5ab2b8733325aac764cae86564954276d0088f2c9025da3000da356a465286",
        ["phrases-it.bin"] = "3baf7112f40598bc1653c6ed934dfba7347c3beffc1d5100d42f525fdd2405cd",
        ["phrases-nl.bin"] = "5f491b221003c0b1a1a2ace3f20d18129ec2732cde22835798116a88489464bd",
        ["phrases-pl.bin"] = "998270001d0d4699b13829c96c075317be287b17446d033f5c4f9ed606b76377",
        ["phrases-pt.bin"] = "660412360530323e84b174baee6891071ed0fa8809e563c18f551d2a01ef63fe",
        ["phrases-ro.bin"] = "5da0541d92770b89ede27f114e71903444bae2ac55a8f1ebde8d598c46f8a4cd",
        ["phrases-ru.bin"] = "095ddbe56d64aacad64e8876b62a67f777b4e5f47cbb6ded6672923918521deb",
        ["phrases-sk.bin"] = "4c91d75487f8eb55749bd3a21c27957d769b787fd50c4234513756032f6a904d",
        ["phrases-sl.bin"] = "41473dafa40fec701b95dadae773dc7837c3888d3571eaa9a310970c34464e2a",
        ["phrases-sv.bin"] = "f6604a0c41a1d79863b673aea7b7417120a8cdb44106918e68349f2eb839f91e",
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

    /// <summary>Whether Scribe knows a file.</summary>
    /// <param name="name">File name.</param>
    /// <returns>True if so.</returns>
    public static bool Has(string name) => Fingerprints.ContainsKey(name);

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
