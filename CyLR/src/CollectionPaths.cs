using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;
using Microsoft.Win32;
using DotNet.Globbing;
using System.Text.RegularExpressions;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("CyLRTests")]
namespace CyLR
{
    /// <summary>
    /// Class to handle functionality around file system scanning, pattern
    /// compilation, and providing targets to attempt collection.
    /// </summary>
    internal static class CollectionPaths
    {

        /// <summary>
        /// Method used to apply default and user specified patterns to files
        /// identified on the system.
        ///
        /// All paths and patterns are case insensitive. 
        /// </summary>
        /// <param name="arguments">User arguments provided at execution.</param>
        /// <param name="additionalPaths">Additional collection targets from the command line.</param>
        /// <param name="Usnjrnl">Whether or not to collect the $J.</param>
        /// <param name="logger">A logging object.</param>
        /// <param name="bundled">Config to use if none is given in the arguments, or null.</param>
        /// <param name="roots">Folders to scan, or null for the whole system.</param>
        /// <returns>
        /// List of distinct files to attempt collection of from a system. 
        /// This list is filtered by the default and custom patterns.
        /// </returns>
        public static List<string> GetPaths(Arguments arguments, List<string> additionalPaths, bool Usnjrnl, Logger logger,
            BundledConfig bundled = null, IEnumerable<string> roots = null)
        {
            // Init with additional paths provided as a parameter
            // Only supports static paths.
            var staticPaths = new List<string>(additionalPaths);

            // Init vars for glob, regex, and paths to collect
            var globPaths = new List<Glob>();
            var regexPaths = new List<Regex>();
            var collectionPaths = new List<string>();

            // Enable case insensitivity
            GlobOptions.Default.Evaluation.CaseInsensitive = true; 

            // Init base paths to scan for files and folders
            var basePaths = new List<string>();

            // Get listing of drives to scan based on platform
            if (roots != null)
            {
                basePaths.AddRange(roots);
            }
            else if (Platform.IsUnixLike())
            {
                basePaths.Add("/");  // Scan the entire root.
            } 
            else 
            {
                logger.debug("Enumerating volumes on system");
                DriveInfo[] allDrives = DriveInfo.GetDrives();
                foreach (DriveInfo d in allDrives)
                {
                    basePaths.Add(d.Name.ToString());
                }
                logger.debug(String.Format("Identified volumes: {0}", String.Join(", ", basePaths)));
            }


            // Load information from the CollectionFilePath if present and availble
            var customFileGiven = arguments.CollectionFilePath != ".";
            if (customFileGiven || bundled != null)
            {
                if (!customFileGiven || File.Exists(arguments.CollectionFilePath))
                {
                    logger.info(customFileGiven ? $"Using collection paths from {arguments.CollectionFilePath}" : "Using the collection paths bundled with this executable");
                    using (TextReader sr = customFileGiven ? new StreamReader(arguments.CollectionFilePath) : new StringReader(bundled.Config)){
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            // Skip lines starting with comment
                            if (line.StartsWith("#"))
                            {
                                continue;
                            }

                            // Skip blank lines
                            if (line.Length == 0)
                            {
                                continue;
                            }

                            // Skip paths without tab separator and report to user
                            if (! line.Contains("\t")){
                                logger.warn(String.Format("Excluding invalid path format \"{0}\"", line));
                                continue;
                            }

                            // Split into config components. Requires a definition and path, delimited by a tab
                            string[] pathParts = line.Split('\t');

                            var pathDef = pathParts[0].ToLower();
                            var pathData = Environment.ExpandEnvironmentVariables(pathParts[1]);

                            // Append the path to the proper list based on the definition
                            switch (pathDef)
                            {
                                case "static":
                                    staticPaths.Add(pathData);
                                    break;
                                case "glob":
                                    globPaths.Add(Glob.Parse(pathData));
                                    break;
                                case "regex":
                                    regexPaths.Add(new Regex(pathData));
                                    break;
                                case "force":
                                    collectionPaths.Add(pathData);
                                    break;
                                default:
                                    logger.warn(String.Format("Excluding invalid path format \"{0}\"", line));
                                    break;
                            }
                        }
                    }
                }
                // Handle conditions where the file is not present.
                else
                {
                    logger.error(String.Format("Error: Could not find file: {0}",  arguments.CollectionFilePath));
                    throw new FileNotFoundException("Custom collection path file not found.", arguments.CollectionFilePath);
                }
            }

            // Load information provided at the command line as additional paths
            if (arguments.CollectionFiles != null)
            {
                logger.debug("Adding command line specified files");
                staticPaths.AddRange(arguments.CollectionFiles);
            }

            bool hasMacOSFolders = (Directory.Exists("/private") 
                && Directory.Exists("/Applications")
                && Directory.Exists("/Users"));

            if (customFileGiven ? arguments.CollectDefaults : bundled == null || bundled.CollectDefaults)
            {
                logger.debug("Enumerating patterns for default artifact collection");
                //This section will attempt to collect files or folder locations under each users profile by pulling their ProfilePath from the registry and adding it in front.
                //Add "defaultPaths.Add($@"{user.ProfilePath}" without the quotes in front of the file / path to be collected in each users profile.
                if (!Platform.IsUnixLike())
                {
                    logger.info("Windows platform detected");
                    // Define default paths
                    string systemRoot = Environment.ExpandEnvironmentVariables("%SYSTEMROOT%");
                    string programData = Environment.ExpandEnvironmentVariables("%PROGRAMDATA%");
                    string systemDrive = Environment.ExpandEnvironmentVariables("%SystemDrive%");
                    globPaths.Add(Glob.Parse(systemRoot + @"\Tasks\**"));
                    globPaths.Add(Glob.Parse(systemRoot + @"\Prefetch\**"));
                    globPaths.Add(Glob.Parse(systemRoot + @"\System32\sru\**"));
                    globPaths.Add(Glob.Parse(systemRoot + @"\System32\winevt\Logs\**"));
                    globPaths.Add(Glob.Parse(systemRoot + @"\System32\Tasks\**"));
                    globPaths.Add(Glob.Parse(systemRoot + @"\System32\LogFiles\W3SVC1\**"));
                    globPaths.Add(Glob.Parse(systemRoot + @"\Appcompat\Programs\**"));
                    globPaths.Add(Glob.Parse(programData + @"\Microsoft\Windows\Start Menu\Programs\Startup\**"));
                    globPaths.Add(Glob.Parse(systemDrive + @"\$Recycle.Bin\**\$I*"));
                    globPaths.Add(Glob.Parse(systemDrive + @"\$Recycle.Bin\$I*"));
                    
                    if (arguments.Installer)
                    {
                        globPaths.Add(Glob.Parse(systemRoot + @"\Installer\**"));
                    }

                    staticPaths.Add(@"%SYSTEMROOT%\SchedLgU.Txt");
                    staticPaths.Add(@"%SYSTEMROOT%\inf\setupapi.dev.log");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\drivers\etc\hosts");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SAM");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SYSTEM");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SOFTWARE");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SECURITY");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SAM.LOG1");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SYSTEM.LOG1");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SOFTWARE.LOG1");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SECURITY.LOG1");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SAM.LOG2");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SYSTEM.LOG2");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SOFTWARE.LOG2");
                    staticPaths.Add(@"%SYSTEMROOT%\System32\config\SECURITY.LOG2");


                    // Send static filesystem artifacts to collectionPaths directly
                    collectionPaths.Add(@"%SystemDrive%\$LogFile");
                    collectionPaths.Add(@"%SystemDrive%\$MFT");
                    // Add USN if enabled
                    if (Usnjrnl)
                    {
                        collectionPaths.Add(@"%SystemDrive%\$Extend\$UsnJrnl:$J");
                    }
                    
                    // Expand envars for all staticPaths.
                    staticPaths = staticPaths.Select(Environment.ExpandEnvironmentVariables).ToList();
                    collectionPaths = collectionPaths.Select(Environment.ExpandEnvironmentVariables).ToList();
                    
                    // Add user specific paths to static list.
                    var users = FindUsers();
                    foreach (var user in users)
                    {
                        globPaths.Add(Glob.Parse($@"{user.ProfilePath}\AppData\Roaming\Microsoft\Windows\Recent\**"));
                        globPaths.Add(Glob.Parse($@"{user.ProfilePath}\AppData\Local\Microsoft\Windows\WebCache\**"));
                        globPaths.Add(Glob.Parse($@"{user.ProfilePath}\AppData\Roaming\Microsoft\Windows\Recent\AutomaticDestinations\**"));
                        globPaths.Add(Glob.Parse($@"{user.ProfilePath}\AppData\Roaming\Mozilla\Firefox\Profiles\**"));
                        globPaths.Add(Glob.Parse($@"{user.ProfilePath}\AppData\Local\ConnectedDevicesPlatform\**"));
                        globPaths.Add(Glob.Parse($@"{user.ProfilePath}\AppData\Local\Microsoft\Windows\Explorer\**"));
                        // RDP bitmap cache
                        globPaths.Add(Glob.Parse($@"{user.ProfilePath}\AppData\Local\Microsoft\Terminal Server Client\Cache\**"));

                        staticPaths.Add($@"{user.ProfilePath}\NTUSER.DAT");
                        staticPaths.Add($@"{user.ProfilePath}\NTUSER.DAT.LOG1");
                        staticPaths.Add($@"{user.ProfilePath}\NTUSER.DAT.LOG2");
                        staticPaths.Add($@"{user.ProfilePath}\AppData\Local\Microsoft\Windows\UsrClass.dat");
                        staticPaths.Add($@"{user.ProfilePath}\AppData\Local\Microsoft\Windows\UsrClass.dat.LOG1");
                        staticPaths.Add($@"{user.ProfilePath}\AppData\Local\Microsoft\Windows\UsrClass.dat.LOG2");
                        staticPaths.Add($@"{user.ProfilePath}\AppData\Local\Google\Chrome\User Data\Default\History");
                        staticPaths.Add($@"{user.ProfilePath}\AppData\Local\Microsoft\Edge\User Data\Default\History");
                        staticPaths.Add($@"{user.ProfilePath}\AppData\Roaming\Microsoft\Windows\PowerShell\PSReadline\ConsoleHost_history.txt");
                    }
                }
                // Handle macOS platforms
                else if (Platform.IsUnixLike() && hasMacOSFolders)
                {
                    logger.info("macOS platform detected");
                    // Define default paths to collect
                    var defaultPaths = new List<string> 
                    {
                        "/etc/hosts.allow",
                        "/etc/hosts.deny",
                        "/etc/hosts",
                        "/private/etc/hosts.allow",
                        "/private/etc/hosts.deny",
                        "/private/etc/hosts",
                        "/etc/passwd",
                        "/etc/group",
                        "/private/etc/passwd",
                        "/private/etc/group",
                    };
                    staticPaths.AddRange(defaultPaths);

                    // Expand envars for all staticPaths.
                    staticPaths = staticPaths.Select(Environment.ExpandEnvironmentVariables).ToList();


                    var defaultGlobs = new List<Glob> {
                        Glob.Parse("**/Library/*Support/Google/Chrome/Default/*"),
                        Glob.Parse("**/Library/*Support/Google/Chrome/Default/History*"),
                        Glob.Parse("**/Library/*Support/Google/Chrome/Default/Cookies*"),
                        Glob.Parse("**/Library/*Support/Google/Chrome/Default/Bookmarks*"),
                        Glob.Parse("**/Library/*Support/Google/Chrome/Default/Extensions/**"),
                        Glob.Parse("**/Library/*Support/Google/Chrome/Default/Last*"),
                        Glob.Parse("**/Library/*Support/Google/Chrome/Default/Shortcuts*"),
                        Glob.Parse("**/Library/*Support/Google/Chrome/Default/Top*"),
                        Glob.Parse("**/Library/*Support/Google/Chrome/Default/Visited*"),
                        Glob.Parse("**/places.sqlite*"),
                        Glob.Parse("**/downloads.sqlite*"),
                        Glob.Parse("**/*.plist"),
                        Glob.Parse("/Users/*/.*history"),
                        Glob.Parse("/private/var/root/.*history"),
                        Glob.Parse("/System/Library/StartupItems/**"),
                        Glob.Parse("/System/Library/LaunchAgents/**"),
                        Glob.Parse("/System/Library/LaunchDaemons/**"),
                        Glob.Parse("/Library/LaunchAgents/**"),
                        Glob.Parse("/Library/LaunchDaemons/**"),
                        Glob.Parse("/Library/StartupItems/**"),
                        Glob.Parse("/var/log/**"),
                        Glob.Parse("/private/var/log/**"),
                        Glob.Parse("/private/etc/rc.d/**"),
                        Glob.Parse("/etc/rc.d/**"),
                        Glob.Parse("/.fseventsd/**"),
                        Glob.Parse("/System/Volumes/Data/.fseventsd/**")
                    };
                    globPaths.AddRange(defaultGlobs);
                    
                } 
                // Handle Linux platforms
                else if (Platform.IsUnixLike())
                {
                    logger.info("Linux platform detected");

                    // Define default paths to collect
                    var defaultPaths = new List<string> 
                    {
                        // Super user
                        "/root/.ssh/config",
                        "/root/.ssh/known_hosts",
                        "/root/.ssh/authorized_keys",
                        "/root/.selected_editor",
                        "/root/.viminfo",
                        "/root/.lesshist",
                        "/root/.profile",
                        "/root/.selected_editor",

                        // Boot
                        "/boot/grub/grub.cfg",
                        "/boot/grub2/grub.cfg",

                        // Sys
                        "/sys/firmware/acpi/tables/DSDT",

                        //etc
                        "/etc/hosts.allow",
                        "/etc/hosts.deny",
                        "/etc/hosts",
                        "/etc/passwd",
                        "/etc/group",
                        "/etc/crontab",
                        "/etc/cron.allow",
                        "/etc/cron.deny",
                        "/etc/anacrontab",
                        "/var/spool/anacron/cron.daily",
                        "/var/spool/anacron/cron.hourly",
                        "/var/spool/anacron/cron.weekly",
                        "/var/spool/anacron/cron.monthly",
                        "/etc/apt/sources.list",
                        "/etc/apt/trusted.gpg",
                        "/etc/apt/trustdb.gpg",
                        "/etc/resolv.conf",
                        "/etc/fstab",
                        "/etc/issue",
                        "/etc/issue.net",
                        "/etc/insserv.conf",
                        "/etc/localtime",
                        "/etc/timezone",
                        "/etc/pam.conf",
                        "/etc/rsyslog.conf",
                        "/etc/xinetd.conf",
                        "/etc/netgroup",
                        "/etc/nsswitch.conf",
                        "/etc/ntp.conf",
                        "/etc/yum.conf",
                        "/etc/chrony.conf",
                        "/etc/sudoers",
                        "/etc/logrotate.conf",
                        "/etc/environment",
                        "/etc/hostname",
                        "/etc/host.conf",
                        "/etc/fstab",
                        "/etc/machine-id",
                        "/etc/screenrc",
                    };
                    staticPaths.AddRange(defaultPaths);

                    // Expand envars for all staticPaths.
                    staticPaths = staticPaths.Select(Environment.ExpandEnvironmentVariables).ToList();

                    var defaultGlobs = new List<Glob> {
                        // User profiles
                        Glob.Parse("/home/*/.*history"),
                        Glob.Parse("/home/*/.ssh/known_hosts"),
                        Glob.Parse("/home/*/.ssh/config"),
                        Glob.Parse("/home/*/.ssh/authorized_keys"),
                        Glob.Parse("/home/*/.viminfo"),
                        Glob.Parse("/home/*/.profile"),
                        Glob.Parse("/home/*/.*rc"),
                        Glob.Parse("/home/*/.*_logout"),
                        Glob.Parse("/home/*/.selected_editor"),
                        Glob.Parse("/home/*/.wget-hsts"),
                        Glob.Parse("/home/*/.gitconfig"),

                        // Firefox artifacts
                        Glob.Parse("/home/*/.mozilla/firefox/*.default*/**/*.sqlite*"),
                        Glob.Parse("/home/*/.mozilla/firefox/*.default*/**/*.json"),
                        Glob.Parse("/home/*/.mozilla/firefox/*.default*/**/*.txt"),
                        Glob.Parse("/home/*/.mozilla/firefox/*.default*/**/*.db*"),

                        // Chrome artifacts
                        Glob.Parse("/home/*/.config/google-chrome/Default/History*"),
                        Glob.Parse("/home/*/.config/google-chrome/Default/Cookies*"),
                        Glob.Parse("/home/*/.config/google-chrome/Default/Bookmarks*"),
                        Glob.Parse("/home/*/.config/google-chrome/Default/Extensions/**"),
                        Glob.Parse("/home/*/.config/google-chrome/Default/Last*"),
                        Glob.Parse("/home/*/.config/google-chrome/Default/Shortcuts*"),
                        Glob.Parse("/home/*/.config/google-chrome/Default/Top*"),
                        Glob.Parse("/home/*/.config/google-chrome/Default/Visited*"),
                        Glob.Parse("/home/*/.config/google-chrome/Default/Preferences*"),
                        Glob.Parse("/home/*/.config/google-chrome/Default/Login Data*"),
                        Glob.Parse("/home/*/.config/google-chrome/Default/Web Data*"),

                        // Superuser profiles
                        Glob.Parse("/root/.*history"),
                        Glob.Parse("/root/.*rc"),
                        Glob.Parse("/root/.*_logout"),
                        
                        // var
                        Glob.Parse("/var/log/**"),
                        Glob.Parse("/var/spool/at/**"),
                        Glob.Parse("/var/spool/cron/**"),
                        
                        // etc
                        Glob.Parse("/etc/rc.d/**"),
                        Glob.Parse("/etc/cron.daily/**"),
                        Glob.Parse("/etc/cron.hourly/**"),
                        Glob.Parse("/etc/cron.weekly/**"),
                        Glob.Parse("/etc/cron.monthly/**"),
                        Glob.Parse("/etc/modprobe.d/**"),
                        Glob.Parse("/etc/modules-load.d/**"),
                        Glob.Parse("/etc/*-release"),
                        Glob.Parse("/etc/pam.d/**"),
                        Glob.Parse("/etc/rsyslog.d/**"),
                        Glob.Parse("/etc/yum.repos.d/**"),
                        Glob.Parse("/etc/init.d/**"),
                        Glob.Parse("/etc/systemd/**"),
                        Glob.Parse("/etc/chrony/**"),
                        Glob.Parse("/etc/default/**"),

                    };
                    globPaths.AddRange(defaultGlobs);
                    
                } 
                else 
                {
                    logger.error("Unsupported platform");
                    throw new PlatformNotSupportedException();
                }
            }

            var staticPathSet = new HashSet<string>(staticPaths, StringComparer.OrdinalIgnoreCase);

            // Get file system listing to populate collection paths
            logger.debug("Enumerating file systems and matching patterns");
            var num_paths_scanned = 0;
            var unreadable = 0;
            var skipped = roots == null ? GetFirmlinkTargets() : new HashSet<string>();
            foreach (var basePath in basePaths)
            {
                logger.debug(String.Format("Enumerating volume: {0}", basePath));
                foreach (var entry in WalkTree(basePath, skipped, () => unreadable++, logger))
                {
                    num_paths_scanned++;
                    // Convert to string for ease of comparison
                    var entryStr = entry.ToString();

                    // If found in the staticPaths list, add to the collection
                    if (staticPathSet.Contains(entryStr)){
                        collectionPaths.Add(entryStr);
                        continue;
                    }

                    // If not found in the static list, evaluate glob first
                    // as it is more efficient than regex
                    bool globFound = false;
                    foreach (var globPattern in globPaths)
                    {
                        try
                        {
                            globFound = globPattern.IsMatch(entryStr);
                        }
                        catch (System.Exception)
                        {
                            logger.error("Unknown globbing error encountered. Please report.");
                            throw;
                        }
                        if (globFound)
                        {
                            collectionPaths.Add(entryStr);
                            break; 
                        }
                    }

                    if (globFound)
                        continue;

                    // Lastly evaluate regex
                    bool regexFound = false;
                    foreach (var regexPattern in regexPaths)
                    {
                        try
                        {
                            regexFound = regexPattern.IsMatch(entryStr);
                        }
                        catch (System.Exception)
                        {
                            logger.error("Unknown regex error encountered. Please report.");
                            throw;
                        }
                        if (regexFound)
                        {
                            collectionPaths.Add(entryStr);
                            break;
                        }
                    }
                    
                    if (regexFound)
                    {
                        continue;
                    }
                }
            }


            // Remove empty strings from custom paths
            if (collectionPaths.Any()){
                collectionPaths.RemoveAll(x => string.IsNullOrEmpty(x));
                collectionPaths = collectionPaths.Distinct(Platform.PathComparer).ToList();
            }
            if (unreadable > 0)
            {
                logger.warn($"{unreadable} folders could not be read, the collection may be incomplete.");
                if (OperatingSystem.IsMacOS())
                {
                    logger.warn("Folders reported as 'Operation not permitted' are blocked by macOS even for root. Give Full Disk Access to cilr and to the application or management agent starting it. System Integrity Protection keeps some folders unreadable regardless.");
                }
            }
            logger.info(String.Format("Scanned {0} paths", num_paths_scanned));
            logger.info(String.Format("Found {0} paths to collect", collectionPaths.Count));

            // Return paths to collect
            return collectionPaths;
        }

        /// <summary>
        /// Method used to enumerate files recursively from a location on a drive.
        /// </summary>
        /// <param name="basePath">A string value containing the root to walk recursively.</param>
        /// <param name="skipped">Folders to leave out.</param>
        /// <param name="onUnreadable">Called for each folder that could not be read.</param>
        /// <param name="logger">A logging object.</param>
        /// <returns>
        /// Yields an <c>IEnumerable</c> containing <c>FileInfo</c> records for each
        /// file found within the path.
        /// </returns>
        private static IEnumerable<FileInfo> WalkTree(string basePath, ISet<string> skipped, Action onUnreadable, Logger logger)
        {
            var dirStack = new Stack<DirectoryInfo>();
            dirStack.Push(new DirectoryInfo(basePath));

            while (dirStack.Count > 0)
            {
                var dir = dirStack.Pop();
                var files = new List<FileInfo>();
                try
                {
                    foreach (var entry in dir.EnumerateFileSystemInfos())
                    {
                        if (entry is FileInfo file)
                        {
                            files.Add(file);
                        }
                        else if (!entry.Attributes.HasFlag(FileAttributes.ReparsePoint) && !skipped.Contains(entry.FullName))
                        {
                            dirStack.Push((DirectoryInfo)entry);
                        }
                    }
                }
                catch (Exception e)
                {
                    logger.warn($"Unable to read folder {dir}: {(e.InnerException ?? e).Message}");
                    onUnreadable();
                }

                foreach (var f in files)
                {
                    yield return f;
                }
            }
        }

        /// <summary>macOS folders that also appear under /, skipped to avoid duplicates.</summary>
        private static HashSet<string> GetFirmlinkTargets()
        {
            const string firmlinks = "/usr/share/firmlinks";
            if (!OperatingSystem.IsMacOS() || !File.Exists(firmlinks))
            {
                return new HashSet<string>();
            }
            return ParseFirmlinks(File.ReadLines(firmlinks));
        }

        internal static HashSet<string> ParseFirmlinks(IEnumerable<string> lines)
        {
            return lines.Select(line => line.Split('\t'))
                .Where(parts => parts.Length == 2 && parts[1].Length > 0)
                .Select(parts => "/System/Volumes/Data/" + parts[1])
                .ToHashSet();
        }

        /// <summary>
        /// Method to enumerate user profiles on a Windows system.
        /// </summary>
        /// <returns>
        /// Yields an <c>IEnumerable</c> containing <c>UserProfile</c> records for each
        /// account identified on the system.
        /// </returns>
        [SupportedOSPlatform("windows")]
        public static IEnumerable<UserProfile> FindUsers()
        {
            var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList");
            foreach (string name in key.GetSubKeyNames())
            {
                var path = $@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\{name}";
                var profile = Registry.GetValue(path, "FullProfile", string.Empty);
                if (profile != null)
                {
                    var result = new UserProfile
                    {
                        UserKey = name,
                        Path = $@"{path}\ProfileImagePath",
                        ProfilePath = Registry.GetValue(path, "ProfileImagePath", null) as string,
                        FullProfile = Registry.GetValue(path, "FullProfile", 0) as int? ?? 0
                    };
                    if (result.FullProfile != -1 && !string.IsNullOrEmpty(result.ProfilePath)) yield return result;
                }
            }
        }

        internal class UserProfile
        {
            public string UserKey { get; set; }
            public string Path { get; set; }
            public string ProfilePath { get; set; }
            public int FullProfile { get; set; }
        }
    }
}