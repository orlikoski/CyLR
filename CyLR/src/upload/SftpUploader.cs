using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Renci.SshNet;
using Renci.SshNet.Common;
using Renci.SshNet.Messages.Transport;

namespace CyLR.upload
{
    internal static class SftpUploader
    {
        private static readonly HashSet<string> StrongCiphers = new HashSet<string>
        {
            "aes256-gcm@openssh.com", "chacha20-poly1305@openssh.com", "aes256-ctr"
        };

        public static void Upload(Arguments arguments, string archivePath, Logger logger)
        {
            using (var client = new SftpClient(CreateConnectionInfo(arguments)))
            using (var archive = File.OpenRead(archivePath))
            {
                var hostKeyMismatch = false;
                client.HostKeyReceived += (sender, e) =>
                {
                    logger.info($"SFTP server host key: {e.HostKeyName} SHA256:{e.FingerPrintSHA256}");
                    if (arguments.SftpHostKey == null)
                    {
                        logger.warn("The SFTP server's identity was not verified. Use -hk to require this host key.");
                        return;
                    }
                    e.CanTrust = NormalizeFingerprint(arguments.SftpHostKey) == NormalizeFingerprint(e.FingerPrintSHA256);
                    hostKeyMismatch = !e.CanTrust;
                };

                try
                {
                    client.Connect();
                }
                catch (SshConnectionException e)
                {
                    if (hostKeyMismatch)
                    {
                        throw new PermanentUploadException("The SFTP server's host key does not match -hk.", e);
                    }
                    if (!arguments.LegacySsh && e.DisconnectReason == DisconnectReason.KeyExchangeFailed)
                    {
                        throw new PermanentUploadException(
                            $"{e.Message} The server may not support post-quantum key exchange (OpenSSH 9.0 and later do). Use --legacy-ssh to allow older algorithms.", e);
                    }
                    throw;
                }
                logger.info($"SFTP connected using {client.ConnectionInfo.CurrentKeyExchangeAlgorithm} and {client.ConnectionInfo.CurrentClientEncryption}");

                var progress = new UploadProgress(logger, archive.Length);
                client.UploadFile(archive, $"{arguments.SFTPOutputPath}/{arguments.OutputFileName}", true,
                    uploaded => progress.Report((long)uploaded));
            }
        }

        internal static ConnectionInfo CreateConnectionInfo(Arguments arguments)
        {
            var methods = new List<AuthenticationMethod>();
            if (arguments.SshKeyPath != null)
            {
                var key = arguments.SshCertificatePath == null
                    ? new PrivateKeyFile(arguments.SshKeyPath, arguments.SshKeyPassphrase)
                    : new PrivateKeyFile(arguments.SshKeyPath, arguments.SshKeyPassphrase, arguments.SshCertificatePath);
                methods.Add(new PrivateKeyAuthenticationMethod(arguments.UserName, key));
            }
            if (!string.IsNullOrEmpty(arguments.UserPassword))
            {
                methods.Add(new PasswordAuthenticationMethod(arguments.UserName, arguments.UserPassword));
            }

            var (host, port) = Arguments.ParseServer(arguments.SFTPServer);
            var info = new ConnectionInfo(host, port, arguments.UserName, methods.ToArray());
            if (!arguments.LegacySsh)
            {
                Keep(info.KeyExchangeAlgorithms, name => name.StartsWith("mlkem") || name.StartsWith("sntrup"));
                Keep(info.Encryptions, StrongCiphers.Contains);
                Keep(info.HmacAlgorithms, name => !name.Contains("sha1"));
                Keep(info.HostKeyAlgorithms, name => !name.StartsWith("ssh-rsa"));
            }
            return info;
        }

        private static void Keep<T>(IDictionary<string, T> algorithms, Func<string, bool> allowed)
        {
            foreach (var name in algorithms.Keys.Where(name => !allowed(name)).ToList())
            {
                algorithms.Remove(name);
            }
        }

        private static string NormalizeFingerprint(string fingerprint)
        {
            const string prefix = "SHA256:";
            return (fingerprint.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? fingerprint.Substring(prefix.Length) : fingerprint).Trim().TrimEnd('=');
        }
    }
}
