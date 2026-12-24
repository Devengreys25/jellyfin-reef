using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Mail;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>
/// Sends an email on port 465, where the connection is encrypted from the first byte. .NET's own mail client only knows
/// the other way (a plain connection that turns encrypted, STARTTLS on port 587), and several providers offer 465 alone.
/// .NET still writes the message; this class only delivers it.
/// </summary>
public static class ImplicitTlsMail
{
    /// <summary>Port 465 is encrypted from the start with every provider.</summary>
    public const int Port = 465;

    /// <summary>Sends a message.</summary>
    /// <param name="host">Mail server.</param>
    /// <param name="port">Port.</param>
    /// <param name="user">User name, or empty not to sign in.</param>
    /// <param name="password">Password.</param>
    /// <param name="message">The message.</param>
    /// <param name="folder">A folder for the message while it is written; it is emptied afterwards.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>A task.</returns>
    public static async Task SendAsync(string host, int port, string? user, string? password, MailMessage message, string folder, CancellationToken ct)
    {
        var data = Write(message, folder);
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(host, port, ct).ConfigureAwait(false);
        var tls = new SslStream(tcp.GetStream());
        await using (tls.ConfigureAwait(false))
        {
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, ct).ConfigureAwait(false);
            using var reader = new StreamReader(tls, Encoding.UTF8, false, 1024, leaveOpen: true);

            async Task<List<string>> Answer(params int[] wanted)
            {
                var lines = new List<string>();
                while (true)
                {
                    var line = await reader.ReadLineAsync(ct).ConfigureAwait(false) ?? throw new SmtpException(SmtpStatusCode.GeneralFailure, "The mail server closed the connection.");
                    lines.Add(line);

                    // "250-SIZE" goes on, "250 OK" is the last one.
                    if (line.Length < 4 || line[3] != '-')
                    {
                        break;
                    }
                }

                var last = lines[^1];
                if (last.Length < 3 || !int.TryParse(last.AsSpan(0, 3), out var code) || !wanted.Contains(code))
                {
                    throw new SmtpException(string.Join(' ', lines));
                }

                return lines;
            }

            async Task<List<string>> Say(string command, params int[] wanted)
            {
                await tls.WriteAsync(Encoding.UTF8.GetBytes(command + "\r\n"), ct).ConfigureAwait(false);
                await tls.FlushAsync(ct).ConfigureAwait(false);
                return await Answer(wanted).ConfigureAwait(false);
            }

            static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s));

            await Answer(220).ConfigureAwait(false);
            var can = await Say("EHLO " + Name(), 250).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(user))
            {
                var ways = can.Select(l => l.Length > 4 ? l[4..].Trim().ToUpperInvariant() : string.Empty).FirstOrDefault(l => l.StartsWith("AUTH", StringComparison.Ordinal)) ?? string.Empty;
                if (ways.Contains("LOGIN", StringComparison.Ordinal) && !ways.Contains("PLAIN", StringComparison.Ordinal))
                {
                    await Say("AUTH LOGIN", 334).ConfigureAwait(false);
                    await Say(B64(user), 334).ConfigureAwait(false);
                    await Say(B64(password ?? string.Empty), 235).ConfigureAwait(false);
                }
                else
                {
                    await Say("AUTH PLAIN " + B64("\0" + user + "\0" + password), 235).ConfigureAwait(false);
                }
            }

            await Say("MAIL FROM:<" + message.From!.Address + ">", 250).ConfigureAwait(false);
            foreach (var to in message.To.Concat(message.CC).Concat(message.Bcc))
            {
                await Say("RCPT TO:<" + to.Address + ">", 250, 251).ConfigureAwait(false);
            }

            await Say("DATA", 354).ConfigureAwait(false);
            await tls.WriteAsync(data, ct).ConfigureAwait(false);
            await Say(".", 250).ConfigureAwait(false);
            try
            {
                await Say("QUIT", 221).ConfigureAwait(false);
            }
            catch (Exception e) when (e is IOException or SmtpException)
            {
                // The message is already taken: how the server says goodbye doesn't matter.
            }
        }
    }

    /// <summary>The message as it travels: lines end with CRLF, and a dot at the start of one is doubled.</summary>
    private static byte[] Write(MailMessage message, string folder)
    {
        var dir = Path.Combine(folder, "outgoing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            using (var writer = new SmtpClient { DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory, PickupDirectoryLocation = dir })
            {
                writer.Send(message);
            }

            // Byte by byte (Latin-1 keeps every one as it is): the text is already encoded.
            var lines = Encoding.Latin1.GetString(File.ReadAllBytes(Directory.GetFiles(dir)[0])).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
            while (lines.Count > 0 && lines[^1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }

            var sb = new StringBuilder();
            var headers = true;
            foreach (var line in lines)
            {
                headers &= line.Length > 0;

                // Notes for a mail server that takes the message from a folder: they are not part of it.
                if (headers && (line.StartsWith("X-Sender:", StringComparison.OrdinalIgnoreCase) || line.StartsWith("X-Receiver:", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                sb.Append(line.StartsWith('.') ? "." : string.Empty).Append(line).Append("\r\n");
            }

            return Encoding.Latin1.GetBytes(sb.ToString());
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static string Name()
    {
        var name = Environment.MachineName;
        return name.Length > 0 && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.') ? name : "localhost";
    }
}
