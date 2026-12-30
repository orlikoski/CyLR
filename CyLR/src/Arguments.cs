using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CyLR
{
    public class Arguments
    {
        private const string BaseHelpMessage = "cilr Version {0}\n\nUsage: {1} [Options]... [Files]...\n\nThe cilr tool collects forensic artifacts from hosts with NTFS file systems quickly, securely and minimizes impact to the host.\n\nThe available options are:";
        private static readonly Dictionary<string, string> HelpTopics = new Dictionary<string, string>
        {
            {
                "-od",
                "Defines the directory that the zip archive will be created in. Defaults to current working directory.\nUsage: -od <directory path>"
            },
            {
                "-of",
                "Defines the name of the zip archive will be created. Defaults to host machine's name.\nUsage: -of <archive name>"
            },
            {
                "-c",
                "Optional argument to provide custom list of artifact files and directories (one entry per line). NOTE: Please see CUSTOM_PATH_TEMPLATE.txt for sample.\nUsage: -c <path to config file>"
            },
            {
                "-d",
                "Same as '-c' but will collect default paths included in cilr in addition to those specified in the provided config file.\nUsage: -d <path to config file>"
            },
            {
                "-u",
                "SFTP username"
            },
            {
                "-p",
                "SFTP password. Characters such as | \" * $ are interpreted by the shell unless quoted, use -pf or the CILR_SFTP_PASSWORD environment variable to avoid that.\nUsage: -p <password>"
            },
            {
                "-pf",
                "Reads the SFTP password from the first line of a file.\nUsage: -pf <path to file>"
            },
            {
                "-k",
                "SSH private key to log in to the SFTP server with, instead of or in addition to a password.\nUsage: -k <path to private key>"
            },
            {
                "-kp",
                "Passphrase of the SSH private key. Can also be set with the CILR_KEY_PASSPHRASE environment variable.\nUsage: -kp <passphrase>"
            },
            {
                "-kc",
                "OpenSSH certificate for the SSH private key.\nUsage: -kc <path to certificate>"
            },
            {
                "-hk",
                "Only upload to an SFTP server with this host key fingerprint, as shown by 'ssh-keygen -l'.\nUsage: -hk SHA256:<fingerprint>"
            },
            {
                "--legacy-ssh",
                "Allow SFTP servers without post-quantum key exchange, and other old SSH algorithms."
            },
            {
                "-s",
                "SFTP Server resolvable hostname or IP address and port. If no port is given then 22 is used by default.  Format is <server name>:<port>\n Usage: -s <ip>:<port>"
            },
            {
                "-os",
                "Defines the output directory on the SFTP server, as it may be a different location than the ZIP generate on disk. Can be full or relative path.\n Usage: -os <directory path>"
            },
            {
                "--no-sftpcleanup",
                "Disables the removal of the .zip file used for collection after uploading to the SFTP server. Only applies if SFTP option is enabled.\n Usage: --no-sftpcleanup"
            },
            {
                "--s3-bucket",
                "Uploads the archive to this S3 bucket. Unless --s3-access-key is given, credentials come from the standard AWS environment variables, profile, or IAM role.\nUsage: --s3-bucket <name>"
            },
            {
                "--s3-prefix",
                "Folder within the S3 bucket.\nUsage: --s3-prefix <prefix>"
            },
            {
                "--s3-region",
                "AWS region of the S3 bucket. Defaults to the AWS environment or profile.\nUsage: --s3-region <region>"
            },
            {
                "--s3-endpoint",
                "URL of an S3 compatible server to use instead of AWS.\nUsage: --s3-endpoint <url>"
            },
            {
                "--s3-access-key",
                "AWS access key ID. Requires --s3-secret-key.\nUsage: --s3-access-key <id>"
            },
            {
                "--s3-secret-key",
                "AWS secret access key.\nUsage: --s3-secret-key <key>"
            },
            {
                "--s3-session-token",
                "AWS session token, for temporary credentials.\nUsage: --s3-session-token <token>"
            },
            {
                "--no-cleanup",
                "Keeps the local archive after uploading it. Same as --no-sftpcleanup."
            },
            {
                "--format",
                "Archive format. Defaults to the extension given with -of, or else zip.\nUsage: --format <zip|tar|tar.gz>"
            },
            {
                "--bundle",
                "Instead of collecting, writes a copy of cilr which uses the file given with -c or -d by default.\nUsage: -c <path to config file> --bundle <new executable>"
            },
            {
                "--installer",
                "Enables collecting %SYSTEMROOT%\\Installer, which can be many gigabytes. Windows only."
            },
            {
                "--dry-run",
                "Collect artifacts to a virtual zip archive, but does not send or write to disk."
            },
            {
                "--force-native",
                "Uses the native file system instead of a raw NTFS read. Unix-like environments always use this option."
            },
            {
                "-zp",
                "Uses a password to encrypt the zip file with AES-256. Can also be set with the CILR_ZIP_PASSWORD environment variable.\nUsage: -zp <password>"
            },
            {
                "--legacy-zip",
                "Encrypts with the weak ZipCrypto instead of AES-256, for tools such as Windows Explorer which cannot open AES zip files."
            },
            {
                "-zl",
                "Uses a number between 0-9 to change the compression level of the archive file. Defaults to 3\nUsage: -zl <0-9>"
            },
            {
                "--usnjrnl",
                "Enables collecting $UsnJrnl"
            },
            {
                "-l",
                "Sets the file path to write log messages to. Defaults to ./cilr.log\n Usage: -l cilr_run.log"
            },
            {
                "-q",
                "Disables logging to the console and file.\n Usage: -q"
            },
            {
                "-v",
                "Increases verbosity of the console log. By default the console only shows information or greater events and the file log shows all entries. Disabled when `-q` is used.\n Usage: -v"
            }
        };

        public readonly bool HelpRequested;

        public readonly string HelpTopic;

        public readonly string CollectionFilePath = ".";
        public readonly bool CollectDefaults = false;
        public readonly List<string> CollectionFiles = null;
        public readonly string OutputPath = ".";
        public readonly string OutputFileName = Environment.MachineName;
        public readonly ArchiveFormat Format;
        public readonly bool UseSftp;
        public readonly string SshKeyPath;
        public readonly string SshKeyPassphrase;
        public readonly string SshCertificatePath;
        public readonly string SftpHostKey;
        public readonly bool LegacySsh;
        public readonly string S3Bucket;
        public readonly string S3Prefix = string.Empty;
        public readonly string S3Region;
        public readonly string S3Endpoint;
        public readonly string S3AccessKey;
        public readonly string S3SecretKey;
        public readonly string S3SessionToken;
        public readonly bool LegacyZip;
        public readonly bool Installer;
        public readonly string BundlePath;
        public readonly string UserName = string.Empty;
        public readonly string UserPassword = string.Empty;
        public readonly string SFTPServer = string.Empty;
        public readonly string SFTPOutputPath = ".";
        public readonly bool SFTPCleanUp = true;
        public readonly bool DryRun;
        public readonly bool ForceNative;
        public readonly string ZipPassword;
        public readonly string ZipLevel;
        public readonly bool Usnjrnl = false;
        public readonly string LogFilePath = "cilr.log";
        public readonly bool EnableVerboseConsole = false;
        public readonly bool DisableLogging = false;

        public Arguments(IEnumerable<string> args)
        {
            ForceNative = !Platform.SupportsRawAccess(); //default this to whether or not the platform supports raw access
            var argEnum = args.GetEnumerator();
            string format = null;
            var fileNameGiven = false;
            while (!HelpRequested && argEnum.MoveNext())
            {
                switch (argEnum.Current)
                {
                    case "--help":
                    case "-h":
                    case "/?":
                    case "--version":
                        HelpRequested = true;
                        argEnum.GetArgumentParameter(ref HelpTopic);
                        break;

                    case "-od":
                        OutputPath = argEnum.GetArgumentParameter();
                        break;

                    case "-of":
                        OutputFileName = argEnum.GetArgumentParameter();
                        fileNameGiven = true;
                        break;

                    case "-u":
                        UserName = argEnum.GetArgumentParameter();
                        break;

                    case "-p":
                        UserPassword = argEnum.GetArgumentParameter();
                        break;

                    case "-s":
                        SFTPServer = argEnum.GetArgumentParameter();
                        break;

                    case "-os":
                        SFTPOutputPath = argEnum.GetArgumentParameter();
                        break;

                    case "-pf":
                        UserPassword = ReadFirstLine(argEnum.GetArgumentParameter());
                        break;

                    case "-k":
                        SshKeyPath = argEnum.GetArgumentParameter();
                        break;

                    case "-kp":
                        SshKeyPassphrase = argEnum.GetArgumentParameter();
                        break;

                    case "-kc":
                        SshCertificatePath = argEnum.GetArgumentParameter();
                        break;

                    case "-hk":
                        SftpHostKey = argEnum.GetArgumentParameter();
                        break;

                    case "--s3-bucket":
                        S3Bucket = argEnum.GetArgumentParameter();
                        break;

                    case "--s3-prefix":
                        S3Prefix = argEnum.GetArgumentParameter();
                        break;

                    case "--s3-region":
                        S3Region = argEnum.GetArgumentParameter();
                        break;

                    case "--s3-endpoint":
                        S3Endpoint = argEnum.GetArgumentParameter();
                        break;

                    case "--s3-access-key":
                        S3AccessKey = argEnum.GetArgumentParameter();
                        break;

                    case "--s3-secret-key":
                        S3SecretKey = argEnum.GetArgumentParameter();
                        break;

                    case "--s3-session-token":
                        S3SessionToken = argEnum.GetArgumentParameter();
                        break;

                    case "--format":
                        format = argEnum.GetArgumentParameter();
                        break;

                    case "--bundle":
                        BundlePath = argEnum.GetArgumentParameter();
                        break;

                    case "--legacy-ssh":
                        LegacySsh = true;
                        break;

                    case "--legacy-zip":
                        LegacyZip = true;
                        break;

                    case "--installer":
                        Installer = true;
                        break;

                    case "--no-cleanup":
                    case "--no-sftpcleanup":
                        SFTPCleanUp = false;
                        break;

                    case "-c":
                        CollectionFilePath = argEnum.GetArgumentParameter();
                        break;

                    case "-d":
                        CollectionFilePath = argEnum.GetArgumentParameter();
                        CollectDefaults = true;
                        break;

                    case "-zp":
                        ZipPassword = argEnum.GetArgumentParameter();
                        break;

                    case "-zl":
                        ZipLevel = argEnum.GetArgumentParameter();
                        if (ZipLevel.Length != 1 || !char.IsAsciiDigit(ZipLevel[0]))
                        {
                            throw new ArgumentException($"Invalid compression level '{ZipLevel}', it must be between 0 and 9.");
                        }
                        break;

                    case "-l":
                        LogFilePath = argEnum.GetArgumentParameter();
                        break;

                    case "-q":
                        DisableLogging = true;
                        break;

                    case "-v":
                        EnableVerboseConsole = true;
                        break;

                    case "--usnjrnl":
                        Usnjrnl = true;
                        break;

                    case "--force-native":
                        if (ForceNative)
                        {
                            Console.WriteLine("Warning: This platform only supports native reads, --force-native has no effect.");
                        }
                        ForceNative = true;
                        break;

                    case "--dry-run":
                        DryRun = true;
                        break;

                    case "-o":
                        throw new ArgumentException("-o is no longer supported, please use -od instead.");

                    case "":
                        break;

                    default:
                        if (argEnum.Current.StartsWith('-'))
                        {
                            throw new ArgumentException($"Unknown option '{argEnum.Current}'. Use '--help' for usage details.");
                        }
                        CollectionFiles = CollectionFiles ?? new List<string>();
                        // Matched against full paths
                        CollectionFiles.Add(Path.GetFullPath(argEnum.Current));
                        break;
                }
            }

            if (!HelpRequested)
            {
                UseSftp = new[] { UserName, UserPassword, SFTPServer, SshKeyPath }.Any(arg => !string.IsNullOrEmpty(arg));
                if (UseSftp && string.IsNullOrEmpty(UserPassword))
                {
                    UserPassword = Environment.GetEnvironmentVariable("CILR_SFTP_PASSWORD") ?? string.Empty;
                }
                SshKeyPassphrase = SshKeyPassphrase ?? Environment.GetEnvironmentVariable("CILR_KEY_PASSPHRASE");
                if (UseSftp && (string.IsNullOrEmpty(UserName) || string.IsNullOrEmpty(SFTPServer)
                    || (string.IsNullOrEmpty(UserPassword) && string.IsNullOrEmpty(SshKeyPath))))
                {
                    throw new ArgumentException("SFTP requires -u, -s, and either a password (-p, -pf) or a key (-k).  Please try again.");
                }
                foreach (var path in new[] { SshKeyPath, SshCertificatePath }.Where(path => path != null))
                {
                    if (!File.Exists(path)) throw new ArgumentException($"Could not find file '{path}'.");
                }
                if (SshCertificatePath != null && SshKeyPath == null)
                {
                    throw new ArgumentException("-kc requires the matching private key with -k.");
                }

                if (S3Bucket == null && new[] { S3Region, S3Endpoint, S3AccessKey, S3SecretKey, S3SessionToken }.Any(arg => arg != null))
                {
                    throw new ArgumentException("The --s3 options require --s3-bucket.");
                }
                if ((S3AccessKey == null) != (S3SecretKey == null) || (S3SessionToken != null && S3AccessKey == null))
                {
                    throw new ArgumentException("--s3-access-key and --s3-secret-key must be used together, and --s3-session-token with both.");
                }
                if (S3Endpoint != null && !Uri.TryCreate(S3Endpoint, UriKind.Absolute, out _))
                {
                    throw new ArgumentException($"Invalid S3 endpoint '{S3Endpoint}', expected a URL.");
                }

                Format = ParseFormat(format, OutputFileName);
                if (!fileNameGiven)
                {
                    OutputFileName += Format == ArchiveFormat.Zip ? ".zip" : Format == ArchiveFormat.Tar ? ".tar" : ".tar.gz";
                }
                if (Format != ArchiveFormat.Zip && ZipPassword != null)
                {
                    throw new ArgumentException("Tar archives cannot be encrypted, use zip with -zp.");
                }
                if (Format == ArchiveFormat.Zip)
                {
                    ZipPassword = ZipPassword ?? Environment.GetEnvironmentVariable("CILR_ZIP_PASSWORD");
                }

                if (BundlePath != null && CollectionFilePath == ".")
                {
                    throw new ArgumentException("--bundle requires a config file with -c or -d.");
                }
                if (UseSftp)
                {
                    ParseServer(SFTPServer);
                }

                if (DryRun)
                {
                    //Disable uploads in a dry run.
                    UseSftp = false;
                    S3Bucket = null;
                }
            }
        }

        private static ArchiveFormat ParseFormat(string format, string fileName)
        {
            switch (format?.ToLowerInvariant())
            {
                case "zip":
                    return ArchiveFormat.Zip;
                case "tar":
                    return ArchiveFormat.Tar;
                case "tar.gz":
                case "tgz":
                    return ArchiveFormat.TarGz;
                case null:
                    if (fileName.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
                        || fileName.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase)) return ArchiveFormat.TarGz;
                    return fileName.EndsWith(".tar", StringComparison.OrdinalIgnoreCase) ? ArchiveFormat.Tar : ArchiveFormat.Zip;
                default:
                    throw new ArgumentException($"Unknown archive format '{format}', expected zip, tar or tar.gz.");
            }
        }

        private static string ReadFirstLine(string path)
        {
            try
            {
                return File.ReadLines(path).FirstOrDefault() ?? string.Empty;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new ArgumentException($"Unable to read '{path}': {e.Message}");
            }
        }

        /// <summary>Accepts host, host:port, IPv6 and [IPv6]:port.</summary>
        internal static (string Host, int Port) ParseServer(string server)
        {
            var host = server;
            string port = null;
            var colon = server.LastIndexOf(':');
            if (server.StartsWith('['))
            {
                var end = server.IndexOf(']');
                if (end < 0 || (end + 1 < server.Length && server[end + 1] != ':'))
                {
                    throw new ArgumentException($"Invalid SFTP server '{server}'.");
                }
                host = server.Substring(1, end - 1);
                port = end + 1 < server.Length ? server.Substring(end + 2) : null;
            }
            else if (colon >= 0 && server.IndexOf(':') == colon)
            {
                host = server.Substring(0, colon);
                port = server.Substring(colon + 1);
            }

            ushort portNumber = 22;
            if (host.Length == 0 || (port != null && (!ushort.TryParse(port, out portNumber) || portNumber == 0)))
            {
                throw new ArgumentException($"Invalid SFTP server '{server}', expected <server name>:<port>.");
            }
            return (host, portNumber);
        }

        public string GetHelp(string topic)
        {
            string help;
            if (string.IsNullOrEmpty(topic))
            {
                var helpText = new StringBuilder(string.Format(BaseHelpMessage, Version.GetVersion(), AppDomain.CurrentDomain.FriendlyName)).AppendLine();
                foreach (var command in HelpTopics)
                {
                    helpText.AppendLine(command.Key).AppendLine("\t" + command.Value).AppendLine();
                }
                help = helpText.ToString();
            }
            else if (!HelpTopics.TryGetValue(topic, out help))
            {
                help = $@"{topic} is not a valid argument.";
            }
            return help;
        }
    }

    public enum ArchiveFormat
    {
        Zip,
        Tar,
        TarGz
    }

    internal static class ArgumentExtentions
    {
        public static string GetArgumentParameter(this IEnumerator<string> arguments)
        {
            var currentArg = arguments.Current;
            var hasArg = arguments.MoveNext();
            if (!hasArg)
            {
                throw new ArgumentException(
                    $"Argument '{currentArg}' had no parameters. Use '--help {currentArg}' for usage details.");
            }

            return arguments.Current;
        }

        public static bool GetArgumentParameter(this IEnumerator<string> arguments, ref string parameter)
        {
            var hasArg = arguments.MoveNext();

            if (hasArg)
            {
                parameter = arguments.Current;
            }

            return hasArg;
        }
    }
}