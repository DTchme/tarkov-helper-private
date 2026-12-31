using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using TarkovHelper.Models;
using TarkovHelper.Services.Logging;

namespace TarkovHelper.Services
{
    /// <summary>
    /// Service for synchronizing quest progress from Tarkov game logs
    /// </summary>
    public class LogSyncService : IDisposable
    {
        private static readonly ILogger _log = Log.For<LogSyncService>();
        private static LogSyncService? _instance;
        public static LogSyncService Instance => _instance ??= new LogSyncService();

        private static readonly string DebugLogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TarkovHelper", "logsync_debug.log");

        private static void DebugLog(string message)
        {
            try
            {
                var dir = Path.GetDirectoryName(DebugLogPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.AppendAllText(DebugLogPath, $"[{DateTime.Now:HH:mm:ss.fff}] {message}\n");
            }
            catch { }
        }

        private FileSystemWatcher? _logWatcher;
        private FileSystemWatcher? _applicationLogWatcher;
        private readonly object _watcherLock = new();
        private readonly SemaphoreSlim _questLogScanLock = new(1, 1);
        private DateTime _lastEventTime = DateTime.MinValue;
        private DateTime _lastMapEventTime = DateTime.MinValue;
        private string? _lastModifiedFile;
        private string? _lastMapModifiedFile;
        private bool _isWatching;
        private long _lastApplicationLogPosition;
        private string? _currentMapKey;
        private readonly ConcurrentDictionary<string, CharacterProfileCacheEntry> _characterProfileCache =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Event fired when a quest event is detected from logs
        /// </summary>
        public event EventHandler<QuestLogEvent>? QuestEventDetected;

        /// <summary>
        /// Event fired when a map change is detected from logs
        /// </summary>
        public event EventHandler<MapDetectedEventArgs>? MapDetected;

        /// <summary>
        /// Event fired when log monitoring status changes
        /// </summary>
        public event EventHandler<bool>? MonitoringStatusChanged;

        /// <summary>
        /// Whether log monitoring is currently active
        /// </summary>
        public bool IsMonitoring => _isWatching;

        /// <summary>
        /// Currently detected map key
        /// </summary>
        public string? CurrentMapKey => _currentMapKey;

        // Message type codes from logs
        private const int MSG_TYPE_STARTED = 10;
        private const int MSG_TYPE_FAILED = 11;
        private const int MSG_TYPE_COMPLETED = 12;

        private static readonly Regex SelectProfileRegex = new(
            @"SelectProfile ProfileId:([a-f0-9]+) AccountId:(\d+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex SessionModeRegex = new(
            @"Session mode: (Pve|Pvp|Regular)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Map name to key mapping (EFT log name -> map_configs.json key)
        // All keys are stored in lowercase for case-insensitive matching
        // Use TryGetMapKey() method for lookups instead of direct dictionary access
        //
        // EFT uses two patterns in logs:
        // 1. scene preset path:maps/<name>.bundle (e.g., "maps/shoreline_preset.bundle")
        // 2. [Transit] Locations:<name> (e.g., "Locations:Shoreline")
        private static readonly Dictionary<string, string> MapNameToKey = new(StringComparer.OrdinalIgnoreCase)
        {
            // Woods
            // Transit: "Woods", Preset: "woods_preset"
            { "woods", "Woods" },
            { "woods_preset", "Woods" },

            // Customs
            // Transit: "bigmap", Preset: "customs_preset"
            { "customs", "Customs" },
            { "customs_preset", "Customs" },
            { "bigmap", "Customs" },
            { "bigmap_preset", "Customs" },

            // Shoreline
            // Transit: "Shoreline", Preset: "shoreline_preset"
            { "shoreline", "Shoreline" },
            { "shoreline_preset", "Shoreline" },

            // Interchange
            // Transit: "Interchange", Preset: "shopping_mall"
            { "interchange", "Interchange" },
            { "interchange_preset", "Interchange" },
            { "shopping_mall", "Interchange" },
            { "shopping_mall_preset", "Interchange" },

            // Reserve
            // Transit: "RezervBase", Preset: "rezerv_base_preset"
            { "reserve", "Reserve" },
            { "rezervbase", "Reserve" },
            { "rezerv_base", "Reserve" },
            { "rezerv_base_preset", "Reserve" },
            { "rezervbase_preset", "Reserve" },

            // Lighthouse
            // Transit: "Lighthouse", Preset: "lighthouse_preset"
            { "lighthouse", "Lighthouse" },
            { "lighthouse_preset", "Lighthouse" },

            // Streets of Tarkov
            // Transit: "TarkovStreets", Preset: "city_preset"
            { "streetsoftarkov", "StreetsOfTarkov" },
            { "streets", "StreetsOfTarkov" },
            { "tarkovstreets", "StreetsOfTarkov" },
            { "tarkovstreets_preset", "StreetsOfTarkov" },
            { "city", "StreetsOfTarkov" },
            { "city_preset", "StreetsOfTarkov" },

            // Factory (Day/Night variants)
            // Transit: "factory4_day", "factory4_night", Preset: "factory_day_preset", "factory_night_preset"
            { "factory", "Factory" },
            { "factory4", "Factory" },
            { "factory4_day", "Factory" },
            { "factory4_night", "Factory" },
            { "factory_day", "Factory" },
            { "factory_night", "Factory" },
            { "factory_day_preset", "Factory" },
            { "factory_night_preset", "Factory" },
            { "factory4_day_preset", "Factory" },
            { "factory4_night_preset", "Factory" },

            // Ground Zero (Sandbox_start for level 1-20, Sandbox_high for level 21+)
            // Transit: "Sandbox_high", "Sandbox_start", Preset: "sandbox_high_preset", "sandbox_start_preset"
            { "groundzero", "GroundZero" },
            { "sandbox", "GroundZero" },
            { "sandbox_high", "GroundZero" },
            { "sandbox_start", "GroundZero" },
            { "sandbox_preset", "GroundZero" },
            { "sandbox_high_preset", "GroundZero" },
            { "sandbox_start_preset", "GroundZero" },

            // Labs
            // Transit: "laboratory", Preset: "laboratory_preset"
            { "labs", "Labs" },
            { "lab", "Labs" },
            { "laboratory", "Labs" },
            { "thelab", "Labs" },
            { "laboratory_preset", "Labs" },

            // Labyrinth (if available)
            { "labyrinth", "Labyrinth" },
            { "end_of_line", "EndOfTheLine" },
            { "end_of_line_preset", "EndOfTheLine" },
            { "endoftheline", "EndOfTheLine" },
            { "endofline", "EndOfTheLine" },
            { "icebreaker", "Icebreaker" },
            { "icebreaker_preset", "Icebreaker" },
            { "thelabyrinth", "Labyrinth" },
            { "labyrinth_preset", "Labyrinth" },
        };

        /// <summary>
        /// Try to get the map key from a map name (case-insensitive)
        /// </summary>
        private static bool TryGetMapKey(string mapName, out string? mapKey)
        {
            mapKey = null;
            if (string.IsNullOrEmpty(mapName))
                return false;

            // Direct lookup (case-insensitive due to StringComparer.OrdinalIgnoreCase)
            if (MapNameToKey.TryGetValue(mapName, out mapKey))
                return true;

            // Try removing common suffixes and prefixes
            var cleanedName = mapName
                .Replace("_preset", "")
                .Replace("preset_", "")
                .Replace("_high", "")
                .Replace("_low", "")
                .Replace("_day", "")
                .Replace("_night", "")
                .Trim();

            if (!string.IsNullOrEmpty(cleanedName) && MapNameToKey.TryGetValue(cleanedName, out mapKey))
                return true;

            return false;
        }

        private static LogProfileKind DetectLogProfile(string content)
        {
            if (content.Contains("wsn-pvp-season-", StringComparison.OrdinalIgnoreCase))
                return LogProfileKind.SeasonalPvp;
            if (content.Contains("wsn-pve-", StringComparison.OrdinalIgnoreCase))
                return LogProfileKind.Pve;
            if (content.Contains("wsn-pvp-", StringComparison.OrdinalIgnoreCase))
                return LogProfileKind.Pvp;
            return LogProfileKind.Unknown;
        }

        private static bool MatchesProfile(LogProfileKind sourceProfile, ProfileType targetProfile)
        {
            return targetProfile switch
            {
                ProfileType.Pve => sourceProfile == LogProfileKind.Pve,
                ProfileType.Pvp => sourceProfile == LogProfileKind.Pvp,
                ProfileType.SeasonalPvp => sourceProfile == LogProfileKind.SeasonalPvp,
                _ => false
            };
        }

        private static async Task<LogProfileKind> DetectLogProfileFromFileAsync(string filePath)
        {
            try
            {
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);
                var latestProfile = LogProfileKind.Unknown;

                while (await reader.ReadLineAsync() is { } line)
                {
                    var detectedProfile = DetectLogProfile(line);
                    if (detectedProfile != LogProfileKind.Unknown)
                        latestProfile = detectedProfile;
                }

                if (latestProfile != LogProfileKind.Unknown)
                    return latestProfile;
            }
            catch
            {
                // Fall through to the companion application log. EFT 1.2 no longer
                // includes the websocket profile marker in push-notification logs.
            }

            return await DetectLogProfileFromCompanionApplicationLogAsync(filePath);
        }

        private static async Task<LogProfileKind> DetectLogProfileFromCompanionApplicationLogAsync(
            string notificationLogPath)
        {
            try
            {
                var directory = Path.GetDirectoryName(notificationLogPath);
                if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                    return LogProfileKind.Unknown;

                var latestProfile = LogProfileKind.Unknown;
                foreach (var applicationLog in Directory
                             .GetFiles(directory, "*application*.log", SearchOption.TopDirectoryOnly)
                             .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                {
                    using var stream = new FileStream(
                        applicationLog,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete);
                    using var reader = new StreamReader(stream);

                    while (await reader.ReadLineAsync() is { } line)
                    {
                        var sessionMatch = SessionModeRegex.Match(line);
                        if (!sessionMatch.Success)
                            continue;

                        latestProfile = sessionMatch.Groups[1].Value.ToLowerInvariant() switch
                        {
                            "pve" => LogProfileKind.Pve,
                            "pvp" or "regular" => LogProfileKind.Pvp,
                            _ => latestProfile
                        };
                    }
                }

                return latestProfile;
            }
            catch
            {
                return LogProfileKind.Unknown;
            }
        }

        private LogSyncService() { }

        #region Log File Monitoring

        /// <summary>
        /// Start monitoring log folder for quest events and map detection
        /// </summary>
        public void StartMonitoring(string logFolderPath)
        {
            lock (_watcherLock)
            {
                StopMonitoring();

                DebugLog($"StartMonitoring called with path: {logFolderPath}");

                if (string.IsNullOrEmpty(logFolderPath) || !Directory.Exists(logFolderPath))
                {
                    DebugLog($"Invalid path or directory does not exist");
                    return;
                }

                try
                {
                    // Quest event watcher (push-notifications logs)
                    _logWatcher = new FileSystemWatcher(logFolderPath)
                    {
                        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                        Filter = "*push-notifications*.log",
                        IncludeSubdirectories = true,
                        EnableRaisingEvents = true
                    };

                    _logWatcher.Changed += OnLogFileChanged;
                    _logWatcher.Created += OnLogFileChanged;

                    // Map detection watcher (application logs)
                    _applicationLogWatcher = new FileSystemWatcher(logFolderPath)
                    {
                        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                        Filter = "*application*.log",
                        IncludeSubdirectories = true,
                        EnableRaisingEvents = true
                    };

                    _applicationLogWatcher.Changed += OnApplicationLogChanged;
                    _applicationLogWatcher.Created += OnApplicationLogChanged;

                    // Initialize position for latest application log
                    InitializeLatestApplicationLogPosition(logFolderPath);

                    _isWatching = true;
                    MonitoringStatusChanged?.Invoke(this, true);
                }
                catch
                {
                    _isWatching = false;
                    MonitoringStatusChanged?.Invoke(this, false);
                }
            }
        }

        /// <summary>
        /// Initialize position to end of latest application log file
        /// </summary>
        private void InitializeLatestApplicationLogPosition(string logFolderPath)
        {
            try
            {
                var latestLog = Directory.GetFiles(logFolderPath, "*application*.log", SearchOption.AllDirectories)
                    .OrderByDescending(f => File.GetLastWriteTime(f))
                    .FirstOrDefault();

                if (latestLog != null && File.Exists(latestLog))
                {
                    var fileInfo = new FileInfo(latestLog);
                    _lastApplicationLogPosition = fileInfo.Length;
                    _lastMapModifiedFile = latestLog;
                }
            }
            catch
            {
                _lastApplicationLogPosition = 0;
            }
        }

        /// <summary>
        /// Stop monitoring log folder
        /// </summary>
        public void StopMonitoring()
        {
            lock (_watcherLock)
            {
                if (_logWatcher != null)
                {
                    _logWatcher.EnableRaisingEvents = false;
                    _logWatcher.Changed -= OnLogFileChanged;
                    _logWatcher.Created -= OnLogFileChanged;
                    _logWatcher.Dispose();
                    _logWatcher = null;
                }

                if (_applicationLogWatcher != null)
                {
                    _applicationLogWatcher.EnableRaisingEvents = false;
                    _applicationLogWatcher.Changed -= OnApplicationLogChanged;
                    _applicationLogWatcher.Created -= OnApplicationLogChanged;
                    _applicationLogWatcher.Dispose();
                    _applicationLogWatcher = null;
                }

                _lastApplicationLogPosition = 0;
                _currentMapKey = null;

                _isWatching = false;
                MonitoringStatusChanged?.Invoke(this, false);
            }
        }

        private void OnLogFileChanged(object sender, FileSystemEventArgs e)
        {
            // Debounce events (file system can fire multiple events)
            var now = DateTime.Now;
            if ((now - _lastEventTime).TotalMilliseconds < 500 && e.FullPath == _lastModifiedFile)
                return;

            _lastEventTime = now;
            _lastModifiedFile = e.FullPath;

            // Process new events from the modified file
            Task.Run(() => ProcessLatestLogEvents(e.FullPath));
        }

        private void OnApplicationLogChanged(object sender, FileSystemEventArgs e)
        {
            DebugLog($"OnApplicationLogChanged: {e.FullPath}");

            // Debounce events
            var now = DateTime.Now;
            if ((now - _lastMapEventTime).TotalMilliseconds < 300 && e.FullPath == _lastMapModifiedFile)
            {
                DebugLog($"Debounced - skipping");
                return;
            }

            _lastMapEventTime = now;
            _lastMapModifiedFile = e.FullPath;

            // Process new lines for map detection
            Task.Run(() => ProcessApplicationLogForMap(e.FullPath));
        }

        private async Task ProcessApplicationLogForMap(string filePath)
        {
            try
            {
                await Task.Delay(100); // Small delay for file write completion

                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var fileLength = stream.Length;

                DebugLog($"ProcessApplicationLogForMap: fileLength={fileLength}, lastPos={_lastApplicationLogPosition}");

                // Only read new content
                if (fileLength <= _lastApplicationLogPosition)
                {
                    DebugLog($"No new content to read");
                    return;
                }

                stream.Seek(_lastApplicationLogPosition, SeekOrigin.Begin);
                using var reader = new StreamReader(stream);
                var newContent = await reader.ReadToEndAsync();
                _lastApplicationLogPosition = fileLength;

                DebugLog($"Read {newContent.Length} chars of new content");

                // Parse for map loading events
                var detectedMap = ParseMapFromLogContent(newContent);
                DebugLog($"ParseMapFromLogContent result: {detectedMap ?? "null"}");

                if (!string.IsNullOrEmpty(detectedMap) && detectedMap != _currentMapKey)
                {
                    _currentMapKey = detectedMap;
                    DebugLog($"Map changed! Firing MapDetected event: {detectedMap}");
                    MapDetected?.Invoke(this, new MapDetectedEventArgs(detectedMap, DateTime.Now));
                }
            }
            catch (Exception ex)
            {
                DebugLog($"Error reading application log: {ex.Message}");
            }
        }

        /// <summary>
        /// Parse map name from log content using multiple detection patterns
        /// </summary>
        private string? ParseMapFromLogContent(string content)
        {
            // Pattern 1 (most reliable): [Transit] Locations:MapName ->
            // Example: "[Transit] Flag:None, RaidId:..., Locations:Shoreline ->"
            // This appears after map is fully loaded and raid starts
            var transitMatch = System.Text.RegularExpressions.Regex.Match(
                content,
                @"\[Transit\].*Locations:([a-zA-Z0-9_]+)\s*->",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            if (transitMatch.Success)
            {
                var mapName = transitMatch.Groups[1].Value;
                _log.Debug($"Transit pattern matched: {mapName}");
                if (TryGetMapKey(mapName, out var mapKey))
                {
                    return mapKey;
                }
            }

            // Pattern 2: scene preset path:maps/<mapname>.bundle
            // Examples:
            //   "scene preset path:maps/shoreline_preset.bundle"
            //   "scene preset path:maps/shopping_mall.bundle"
            //   "scene preset path:maps/city_preset.bundle"
            // This appears when map loading starts
            var scenePresetMatch = System.Text.RegularExpressions.Regex.Match(
                content,
                @"scene preset path:maps/([a-zA-Z0-9_]+)\.bundle",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            if (scenePresetMatch.Success)
            {
                var mapName = scenePresetMatch.Groups[1].Value;
                _log.Debug($"Scene preset pattern matched: {mapName}");
                if (TryGetMapKey(mapName, out var mapKey))
                {
                    return mapKey;
                }
            }

            // Pattern 3: LocationLoaded (backup pattern, less specific about which map)
            // This just confirms a location was loaded but Transit pattern is preferred

            return null;
        }

        /// <summary>
        /// Find the last map from application logs (for initial map selection)
        /// </summary>
        /// <param name="logFolderPath">Log folder path</param>
        /// <returns>Last detected map key, or null if not found</returns>
        public string? FindLastMapFromLogs(string? logFolderPath = null)
        {
            var path = logFolderPath ?? SettingsService.Instance.LogFolderPath;
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
                return null;

            try
            {
                // Find the most recent application log file
                var logFiles = Directory.GetFiles(path, "*application*.log", SearchOption.AllDirectories)
                    .OrderByDescending(f => File.GetLastWriteTime(f))
                    .Take(3)  // Check last 3 log files
                    .ToList();

                if (logFiles.Count == 0)
                    return null;

                foreach (var logFile in logFiles)
                {
                    var mapKey = FindLastMapInFile(logFile);
                    if (!string.IsNullOrEmpty(mapKey))
                    {
                        _log.Info($"Found last map from logs: {mapKey}");
                        return mapKey;
                    }
                }
            }
            catch (Exception ex)
            {
                _log.Error($"Error finding last map: {ex.Message}");
            }

            return null;
        }

        /// <summary>
        /// Find the last map mentioned in a single log file (reads from end)
        /// </summary>
        private string? FindLastMapInFile(string filePath)
        {
            try
            {
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

                // Read last 200KB of file (should be enough to find recent map)
                var readSize = Math.Min(stream.Length, 200 * 1024);
                if (readSize <= 0) return null;

                stream.Seek(-readSize, SeekOrigin.End);
                using var reader = new StreamReader(stream);
                var content = reader.ReadToEnd();

                // Split into lines and search from end
                var lines = content.Split('\n');
                string? lastFoundMap = null;

                // Search through all lines to find the LAST map reference
                foreach (var line in lines)
                {
                    var mapKey = ParseMapFromLogContent(line);
                    if (!string.IsNullOrEmpty(mapKey))
                    {
                        lastFoundMap = mapKey;
                    }
                }

                return lastFoundMap;
            }
            catch (Exception ex)
            {
                _log.Error($"Error reading log file {filePath}: {ex.Message}");
                return null;
            }
        }

        private async Task ProcessLatestLogEvents(string filePath)
        {
            await _questLogScanLock.WaitAsync();
            try
            {
                var parsed = await ParseChangedLogFileAsync(filePath);
                if (parsed.IsUnchanged)
                    return;

                try
                {
                    await QuestLogArchiveService.Instance.ArchiveFileEventsAsync(
                        filePath,
                        parsed.FileLength,
                        parsed.LastWriteUtcTicks,
                        parsed.Events,
                        parsed.LastReadOffset,
                        parsed.LastSourceProfile,
                        parsed.PendingText);
                }
                catch (Exception archiveEx)
                {
                    _log.Warning($"Live quest log archive failed: {archiveEx.Message}");
                }

                var currentProfile = ProfileService.Instance.CurrentProfile;
                foreach (var evt in parsed.Events)
                {
                    // Never route PvE / normal PvP / seasonal PvP events into the wrong profile.
                    if (!MatchesProfile(evt.SourceProfile, currentProfile))
                        continue;

                    // Only fire for recent events (within last minute)
                    if ((DateTime.Now - evt.Timestamp).TotalMinutes < 1)
                    {
                        QuestEventDetected?.Invoke(this, evt);
                    }
                }
            }
            catch
            {
                // Ignore errors during live monitoring
            }
            finally
            {
                _questLogScanLock.Release();
            }
        }

        #endregion

        #region Log Parsing

        /// <summary>
        /// Copies quest events from changed EFT push-notification logs into the compact
        /// persistent archive. Unchanged files are skipped using length and write-time metadata.
        /// </summary>
        public async Task<QuestLogFolderArchiveResult> ArchiveExistingQuestLogsAsync(
            string? logFolderPath,
            IProgress<string>? progress = null)
        {
            await QuestLogArchiveService.Instance.InitializeAsync();

            await _questLogScanLock.WaitAsync();
            try
            {

                if (string.IsNullOrWhiteSpace(logFolderPath) || !Directory.Exists(logFolderPath))
                {
                    return new QuestLogFolderArchiveResult(0, 0, 0, 0, 0, 0, 0);
                }

            var logFiles = Directory.GetFiles(
                    logFolderPath,
                    "*push-notifications*.log",
                    SearchOption.AllDirectories)
                .OrderBy(File.GetLastWriteTimeUtc)
                .ToList();

            var filesScanned = 0;
            var filesSkipped = 0;
            var eventsFound = 0;
            var eventsAdded = 0;
            var duplicateEvents = 0;
            var skippedUnknown = 0;

            progress?.Report($"퀘스트 로그 내부 백업 확인 중 ({logFiles.Count}개 파일)");

            foreach (var file in logFiles)
            {
                try
                {
                    var parsed = await ParseChangedLogFileAsync(file);
                    if (parsed.IsUnchanged)
                    {
                        filesSkipped++;
                        continue;
                    }

                    var writeResult = await QuestLogArchiveService.Instance.ArchiveFileEventsAsync(
                        file,
                        parsed.FileLength,
                        parsed.LastWriteUtcTicks,
                        parsed.Events,
                        parsed.LastReadOffset,
                        parsed.LastSourceProfile,
                        parsed.PendingText);

                    filesScanned++;
                    eventsFound += parsed.Events.Count;
                    eventsAdded += writeResult.Added;
                    duplicateEvents += writeResult.Duplicates;
                    skippedUnknown += writeResult.SkippedUnknownProfile;
                    progress?.Report(
                        $"퀘스트 로그 내부 백업 중 ({filesScanned + filesSkipped}/{logFiles.Count}, 새 이벤트 {eventsAdded}개)");
                }
                catch (Exception ex)
                {
                    _log.Warning($"Failed to archive quest log file {file}: {ex.Message}");
                }
            }

                return new QuestLogFolderArchiveResult(
                    logFiles.Count,
                    filesScanned,
                    filesSkipped,
                    eventsFound,
                    eventsAdded,
                    duplicateEvents,
                    skippedUnknown);
            }
            finally
            {
                _questLogScanLock.Release();
            }
        }

        private async Task<QuestLogIncrementalParseResult> ParseChangedLogFileAsync(string filePath)
        {
            var fileInfo = new FileInfo(filePath);
            if (!fileInfo.Exists)
                return QuestLogIncrementalParseResult.Unchanged;

            var checkpoint = await QuestLogArchiveService.Instance.GetFileCheckpointAsync(filePath);
            if (checkpoint != null &&
                checkpoint.FileLength == fileInfo.Length &&
                checkpoint.LastWriteUtcTicks == fileInfo.LastWriteTimeUtc.Ticks &&
                checkpoint.LastSourceProfile != LogProfileKind.Unknown)
            {
                return QuestLogIncrementalParseResult.Unchanged;
            }

            await using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 64 * 1024,
                useAsync: true);

            // v1.5.32 checkpointed EFT 1.2 push logs as Unknown and skipped their
            // events. Re-read those files from the beginning once so the companion
            // application-log fallback can recover them into the correct profile.
            var resetCursor = checkpoint == null ||
                              checkpoint.LastSourceProfile == LogProfileKind.Unknown ||
                              checkpoint.LastReadOffset < 0 ||
                              checkpoint.LastReadOffset > stream.Length;
            var startOffset = resetCursor ? 0 : checkpoint!.LastReadOffset;
            var initialProfile = resetCursor
                ? await DetectLogProfileFromFileAsync(filePath)
                : checkpoint!.LastSourceProfile;
            var pendingText = resetCursor ? string.Empty : checkpoint!.PendingText;

            stream.Seek(startOffset, SeekOrigin.Begin);
            using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
            var appendedText = await reader.ReadToEndAsync();
            var lastReadOffset = stream.Position;
            var combinedText = pendingText + appendedText;
            var batch = ParseLogContentBatch(combinedText, Path.GetFileName(filePath), initialProfile);

            var profileIds = await ResolveCharacterProfileIdsAsync(filePath);
            foreach (var evt in batch.Events)
            {
                if (profileIds.TryGetValue(evt.SourceProfile, out var characterProfileId))
                    evt.CharacterProfileId = characterProfileId;
            }

            fileInfo.Refresh();
            return new QuestLogIncrementalParseResult(
                false,
                batch.Events,
                lastReadOffset,
                lastReadOffset,
                fileInfo.LastWriteTimeUtc.Ticks,
                batch.FinalSourceProfile,
                batch.PendingText);
        }

        private async Task<IReadOnlyDictionary<LogProfileKind, string>> ResolveCharacterProfileIdsAsync(
            string notificationLogPath)
        {
            var directory = Path.GetDirectoryName(notificationLogPath);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return new Dictionary<LogProfileKind, string>();

            var applicationLogs = Directory.GetFiles(directory, "*application*.log", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var cache = _characterProfileCache.GetOrAdd(directory, _ => new CharacterProfileCacheEntry());
            var existingFiles = applicationLogs.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var removedPath in cache.FileOffsets.Keys.Where(path => !existingFiles.Contains(path)).ToList())
                cache.FileOffsets.Remove(removedPath);

            foreach (var applicationLog in applicationLogs)
            {
                var fileInfo = new FileInfo(applicationLog);
                var offset = cache.FileOffsets.GetValueOrDefault(applicationLog);
                if (offset < 0 || offset > fileInfo.Length)
                    offset = 0;

                using var stream = new FileStream(
                    applicationLog,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete,
                    bufferSize: 64 * 1024,
                    useAsync: true);
                stream.Seek(offset, SeekOrigin.Begin);
                using var reader = new StreamReader(stream);

                while (await reader.ReadLineAsync() is { } line)
                {
                    var selectMatch = SelectProfileRegex.Match(line);
                    if (selectMatch.Success)
                    {
                        cache.SelectedProfileId = selectMatch.Groups[1].Value;
                    }

                    var sessionMatch = SessionModeRegex.Match(line);
                    if (!sessionMatch.Success)
                        continue;

                    cache.CurrentProfileKind = sessionMatch.Groups[1].Value.ToLowerInvariant() switch
                    {
                        "pve" => LogProfileKind.Pve,
                        "pvp" or "regular" => LogProfileKind.Pvp,
                        _ => LogProfileKind.Unknown
                    };
                    if (cache.CurrentProfileKind != LogProfileKind.Unknown &&
                        !string.IsNullOrEmpty(cache.SelectedProfileId))
                    {
                        cache.ProfileIds[cache.CurrentProfileKind] = cache.SelectedProfileId;
                    }
                }

                cache.FileOffsets[applicationLog] = stream.Position;
            }

            return new Dictionary<LogProfileKind, string>(cache.ProfileIds);
        }

        /// <summary>
        /// Parse all log files in a directory for quest events
        /// </summary>
        public async Task<List<QuestLogEvent>> ParseLogDirectoryAsync(string logFolderPath, IProgress<string>? progress = null)
        {
            var allEvents = new List<QuestLogEvent>();

            if (!Directory.Exists(logFolderPath))
                return allEvents;

            // Find all push-notifications log files
            var logFiles = Directory.GetFiles(logFolderPath, "*push-notifications*.log", SearchOption.AllDirectories)
                .OrderBy(f => File.GetLastWriteTime(f))
                .ToList();

            progress?.Report($"로그 파일 {logFiles.Count}개를 찾았습니다");

            int processed = 0;
            foreach (var file in logFiles)
            {
                try
                {
                    var events = await ParseLogFileAsync(file);
                    allEvents.AddRange(events);

                    processed++;
                    progress?.Report($"{processed}/{logFiles.Count}개 파일 분석 중 ({allEvents.Count}개 이벤트)");
                }
                catch
                {
                    // Skip files that can't be read
                }
            }

            // Sort by timestamp
            allEvents = allEvents.OrderBy(e => e.Timestamp).ToList();

            return allEvents;
        }

        /// <summary>
        /// Parse a single log file for quest events
        /// </summary>
        public async Task<List<QuestLogEvent>> ParseLogFileAsync(string filePath, bool tailOnly = false)
        {
            var events = new List<QuestLogEvent>();

            if (!File.Exists(filePath))
                return events;

            try
            {
                // Read file with shared access (game might be writing)
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);

                var fileName = Path.GetFileName(filePath);
                // Seed both full and tail parsing from the session profile. Inline websocket
                // markers still override this value in sequence for older mixed-profile logs.
                var sourceProfile = await DetectLogProfileFromFileAsync(filePath);

                // If tailOnly, skip to last 50KB
                if (tailOnly && stream.Length > 50000)
                {
                    stream.Seek(-50000, SeekOrigin.End);
                    reader.ReadLine(); // Skip partial line
                }

                // Read entire content for multiline JSON parsing
                var content = await reader.ReadToEndAsync();
                var parsed = ParseLogContentBatch(content, fileName, sourceProfile);
                var profileIds = await ResolveCharacterProfileIdsAsync(filePath);
                foreach (var evt in parsed.Events)
                {
                    if (profileIds.TryGetValue(evt.SourceProfile, out var characterProfileId))
                        evt.CharacterProfileId = characterProfileId;
                }
                events.AddRange(parsed.Events);
            }
            catch
            {
                // File access error, return what we have
            }

            return events;
        }

        /// <summary>
        /// Parse log content with multiline JSON support
        /// </summary>
        internal QuestLogParseBatch ParseLogContentBatch(
            string content,
            string? sourceFile,
            LogProfileKind sourceProfile)
        {
            var events = new List<QuestLogEvent>();

            // Split into lines
            var lines = content.Split('\n');
            var jsonBuilder = new System.Text.StringBuilder();
            bool inJson = false;
            int braceCount = 0;
            var currentSourceProfile = sourceProfile;
            var jsonSourceProfile = sourceProfile;

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].TrimEnd('\r');

                // A single EFT log file can contain multiple character sessions when the user
                // switches between PvE, permanent PvP, and seasonal PvP without restarting the
                // client. Attribute each JSON notification to the last profile marker before it.
                var detectedProfile = DetectLogProfile(line);
                if (detectedProfile != LogProfileKind.Unknown)
                    currentSourceProfile = detectedProfile;

                // Check if this line starts a JSON block (line starting with '{')
                if (!inJson && line.TrimStart().StartsWith("{"))
                {
                    inJson = true;
                    jsonBuilder.Clear();
                    braceCount = 0;
                    jsonSourceProfile = currentSourceProfile;
                }

                if (inJson)
                {
                    jsonBuilder.AppendLine(line);

                    // Count braces
                    foreach (char c in line)
                    {
                        if (c == '{') braceCount++;
                        else if (c == '}') braceCount--;
                    }

                    // JSON block complete
                    if (braceCount == 0)
                    {
                        inJson = false;
                        var jsonString = jsonBuilder.ToString();

                        var evt = ParseJsonBlock(jsonString, sourceFile, jsonSourceProfile);
                        if (evt != null)
                        {
                            events.Add(evt);
                        }
                    }
                }
            }

            var pendingText = inJson ? jsonBuilder.ToString() : string.Empty;
            if (pendingText.Length > 256 * 1024)
            {
                _log.Warning($"Discarded oversized incomplete quest notification block in {sourceFile}");
                pendingText = string.Empty;
            }

            return new QuestLogParseBatch(events, currentSourceProfile, pendingText);
        }

        /// <summary>
        /// Parse a JSON block for quest event
        /// </summary>
        private QuestLogEvent? ParseJsonBlock(string jsonString, string? sourceFile, LogProfileKind sourceProfile)
        {
            try
            {
                using var doc = JsonDocument.Parse(jsonString);
                var root = doc.RootElement;

                // Check if this is a new_message notification
                if (!root.TryGetProperty("type", out var typeElement) ||
                    typeElement.GetString() != "new_message")
                    return null;

                // Get message element
                if (!root.TryGetProperty("message", out var messageElement))
                    return null;

                // Get message type
                if (!messageElement.TryGetProperty("type", out var msgTypeElement))
                    return null;

                var msgType = msgTypeElement.GetInt32();

                // Check if this is a quest-related message
                if (msgType != MSG_TYPE_STARTED && msgType != MSG_TYPE_COMPLETED && msgType != MSG_TYPE_FAILED)
                    return null;

                // Get templateId (contains quest ID)
                if (!messageElement.TryGetProperty("templateId", out var templateIdElement))
                    return null;

                var templateId = templateIdElement.GetString();
                if (string.IsNullOrEmpty(templateId))
                    return null;

                var templateTokens = templateId.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                // Dynamically generated operational tasks use a shared template ID and append
                // the trader ID plus an instance index. Tarkov Helper's static quest database
                // cannot represent those instances, so do not report them as missing static quests.
                if (templateTokens.Length >= 4 &&
                    templateTokens[2].Length == 24 &&
                    int.TryParse(templateTokens[3], out _))
                {
                    return null;
                }

                // Extract quest ID (first token in templateId)
                var questId = templateTokens[0];

                // Get dialogId (trader ID)
                var traderId = "";
                if (root.TryGetProperty("dialogId", out var dialogIdElement))
                {
                    traderId = dialogIdElement.GetString() ?? "";
                }

                // Get timestamp
                var timestamp = DateTime.Now;
                if (messageElement.TryGetProperty("dt", out var dtElement))
                {
                    var unixTime = dtElement.GetInt64();
                    timestamp = DateTimeOffset.FromUnixTimeSeconds(unixTime).LocalDateTime;
                }

                // Determine event type
                var eventType = msgType switch
                {
                    MSG_TYPE_STARTED => QuestEventType.Started,
                    MSG_TYPE_COMPLETED => QuestEventType.Completed,
                    MSG_TYPE_FAILED => QuestEventType.Failed,
                    _ => QuestEventType.Started
                };

                return new QuestLogEvent
                {
                    QuestId = questId,
                    EventType = eventType,
                    TraderId = traderId,
                    Timestamp = timestamp,
                    OriginalLine = jsonString.Substring(0, Math.Min(200, jsonString.Length)),
                    SourceFile = sourceFile,
                    SourceProfile = sourceProfile
                };
            }
            catch
            {
                return null;
            }
        }

        #endregion

        #region Quest Synchronization

        /// <summary>
        /// Synchronize quest progress from log files
        /// </summary>
        /// <param name="logFolderPath">Path to log folder</param>
        /// <param name="progress">Progress reporter</param>
        /// <param name="daysRange">Number of days to look back (0 = all logs)</param>
        public async Task<SyncResult> SyncFromLogsAsync(
            string logFolderPath,
            IProgress<string>? progress = null,
            int daysRange = 0,
            bool inferPrerequisites = false,
            bool rebuildMode = false)
        {
            var result = new SyncResult();

            _log.Info($"Starting sync from logs and persistent archive: {logFolderPath}");
            progress?.Report("현재 로그를 내부 백업과 병합하는 중...");

            // First copy every changed source log into the compact archive. The restore path
            // then reads the archive, so deleting the original EFT logs does not lose history.
            var archiveResult = await ArchiveExistingQuestLogsAsync(logFolderPath, progress);
            var currentProfile = ProfileService.Instance.CurrentProfile;
            var events = await QuestLogArchiveService.Instance.LoadEventsAsync(currentProfile);
            result.ArchivedEventsLoaded = events.Count;
            result.NewEventsArchived = archiveResult.EventsAdded;
            _log.Info(
                $"Loaded {events.Count} archived quest events; added {archiveResult.EventsAdded} from current logs");

            progress?.Report(
                $"내부 백업 이벤트 {events.Count}개 분석 중 (이번에 {archiveResult.EventsAdded}개 추가)");

            result.DetectedLogProfiles = events
                .Select(e => e.SourceProfile)
                .Distinct()
                .OrderBy(p => p)
                .ToList();

            var allProfileEventCount = events.Count;
            events = events.Where(e => MatchesProfile(e.SourceProfile, currentProfile)).ToList();
            result.SkippedOtherProfileEvents = allProfileEventCount - events.Count;

            if (result.SkippedOtherProfileEvents > 0)
            {
                progress?.Report($"다른 프로필/시즌 로그 {result.SkippedOtherProfileEvents}개를 제외했습니다");
            }

            // Apply date filter if specified
            if (daysRange > 0)
            {
                var cutoffDate = DateTime.Now.AddDays(-daysRange);
                var originalCount = events.Count;
                events = events.Where(e => e.Timestamp >= cutoffDate).ToList();
                progress?.Report($"최근 {daysRange}일 동안의 이벤트 {events.Count}/{originalCount}개로 필터링됨");
            }

            result.TotalEventsFound = events.Count;

            if (events.Count == 0)
            {
                result.Errors.Add($"현재 {currentProfile} 프로필과 일치하는 퀘스트 이벤트를 찾을 수 없습니다");
                return result;
            }

            progress?.Report($"{events.Count}개의 퀘스트 이벤트 분석 중...");

            // Get task data
            var progressService = QuestProgressService.Instance;
            var graphService = QuestGraphService.Instance;

            // Build a lookup for quest IDs
            var tasksByQuestId = BuildQuestIdLookup(progressService.AllTasks);
            _log.Debug($"Built lookup with {tasksByQuestId.Count} quest IDs from {progressService.AllTasks.Count} tasks");

            // STEP 1: Determine final state for each quest (last event wins)
            // Key: normalizedName, Value: (finalEventType, timestamp, task)
            var questFinalStates = new Dictionary<string, (QuestEventType EventType, DateTime Timestamp, TarkovTask Task)>(StringComparer.OrdinalIgnoreCase);
            var startedQuests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var evt in events)
            {
                var task = FindTaskByQuestId(tasksByQuestId, evt.QuestId);
                if (task == null)
                {
                    if (!result.UnmatchedQuestIds.Contains(evt.QuestId))
                        result.UnmatchedQuestIds.Add(evt.QuestId);
                    continue;
                }

                var normalizedName = task.NormalizedName ?? "";
                if (string.IsNullOrEmpty(normalizedName)) continue;

                // Track started quests (for in-progress detection)
                if (evt.EventType == QuestEventType.Started)
                {
                    startedQuests.Add(normalizedName);
                }

                // Last event for each quest determines final state
                questFinalStates[normalizedName] = (evt.EventType, evt.Timestamp, task);

                // Count events
                switch (evt.EventType)
                {
                    case QuestEventType.Started: result.QuestsStarted++; break;
                    case QuestEventType.Completed: result.QuestsCompleted++; break;
                    case QuestEventType.Failed: result.QuestsFailed++; break;
                }
            }

            // STEP 2: Build questsToComplete based on final states
            var questsToComplete = new List<QuestChangeInfo>();
            var processedPrereqs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // First, collect all quests that will be in a terminal state (Completed or Failed)
            var terminalStateQuests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in questFinalStates)
            {
                if (kvp.Value.EventType == QuestEventType.Completed || kvp.Value.EventType == QuestEventType.Failed)
                {
                    terminalStateQuests.Add(kvp.Key);
                }
            }

            foreach (var kvp in questFinalStates)
            {
                var normalizedName = kvp.Key;
                var (eventType, timestamp, task) = kvp.Value;
                var currentStatus = progressService.GetStatus(task);

                switch (eventType)
                {
                    case QuestEventType.Started:
                        // Started quests: only complete prerequisites, not the quest itself
                        // Quest stays Active
                        break;

                    case QuestEventType.Completed:
                        // Only add if status will actually change
                        if (rebuildMode || currentStatus != QuestStatus.Done)
                        {
                            questsToComplete.Add(new QuestChangeInfo
                            {
                                QuestName = task.Name,
                                NormalizedName = normalizedName,
                                Trader = task.Trader,
                                IsPrerequisite = false,
                                ChangeType = QuestEventType.Completed,
                                Timestamp = timestamp
                            });
                        }
                        break;

                    case QuestEventType.Failed:
                        // Only add if status will actually change
                        if (rebuildMode || currentStatus != QuestStatus.Failed)
                        {
                            questsToComplete.Add(new QuestChangeInfo
                            {
                                QuestName = task.Name,
                                NormalizedName = normalizedName,
                                Trader = task.Trader,
                                IsPrerequisite = false,
                                ChangeType = QuestEventType.Failed,
                                Timestamp = timestamp
                            });
                        }
                        break;
                }

                // STEP 3: Complete prerequisites for quests that were COMPLETED or FAILED only
                // For Started quests, we cannot reliably determine prerequisite completion
                // because a quest can be started even if prerequisites are still in progress in some cases
                if (!inferPrerequisites || eventType == QuestEventType.Started)
                    continue;

                var prereqs = graphService.GetAllPrerequisites(normalizedName);
                foreach (var prereq in prereqs)
                {
                    if (prereq.NormalizedName == null) continue;
                    if (processedPrereqs.Contains(prereq.NormalizedName)) continue;

                    // Skip if this prereq will have a terminal state from logs
                    if (terminalStateQuests.Contains(prereq.NormalizedName)) continue;

                    // Skip if prereq has no event in logs (we cannot determine its state)
                    // This prevents auto-completing quests that have no log evidence
                    if (!questFinalStates.ContainsKey(prereq.NormalizedName))
                        continue;

                    // Skip if prereq is started but not in terminal state (still in progress)
                    if (startedQuests.Contains(prereq.NormalizedName) && !terminalStateQuests.Contains(prereq.NormalizedName))
                        continue;

                    var prereqStatus = progressService.GetStatus(prereq);
                    if (prereqStatus != QuestStatus.Done)
                    {
                        // Skip alternative quests - will be collected separately
                        if (progressService.HasAlternativeQuests(prereq))
                        {
                            _log.Debug($"Skipping alternative quest prereq: {prereq.Name}");
                            continue;
                        }

                        questsToComplete.Add(new QuestChangeInfo
                        {
                            QuestName = prereq.Name,
                            NormalizedName = prereq.NormalizedName,
                            Trader = prereq.Trader,
                            IsPrerequisite = true,
                            ChangeType = QuestEventType.Completed,
                            Timestamp = timestamp
                        });
                        processedPrereqs.Add(prereq.NormalizedName);
                        result.PrerequisitesAutoCompleted++;
                    }
                }
            }

            // Sort by timestamp (oldest first) for chronological display
            result.QuestsToComplete = questsToComplete.OrderBy(q => q.Timestamp).ToList();

            // STEP 4: Collect alternative quest groups that need user selection
            // These are mutually exclusive quests where user must choose which one they completed
            result.AlternativeQuestGroups = inferPrerequisites
                ? CollectAlternativeQuestGroups(progressService, questFinalStates, terminalStateQuests)
                : new List<AlternativeQuestGroup>();

            // Build InProgressQuests list: quests whose final state is Started (not Completed/Failed)
            foreach (var kvp in questFinalStates)
            {
                var normalizedName = kvp.Key;
                var (eventType, _, task) = kvp.Value;

                // Only include quests whose FINAL state is Started
                if (eventType == QuestEventType.Started)
                {
                    // During a rebuild, the log is the source of truth even if the old
                    // database says this quest was already completed.
                    var currentStatus = progressService.GetStatus(task);
                    if (rebuildMode || currentStatus != QuestStatus.Done)
                    {
                        result.InProgressQuests.Add(task);
                    }
                }
            }

            // Build CompletedQuests list from QuestsToComplete
            foreach (var change in questsToComplete.Where(q => q.ChangeType == QuestEventType.Completed && !q.IsPrerequisite))
            {
                var task = progressService.GetTask(change.NormalizedName);
                if (task != null)
                {
                    result.CompletedQuests.Add(task);
                }
            }

            progress?.Report($"업데이트할 퀘스트 {questsToComplete.Count}개를 찾았습니다");

            _log.Info($"Sync complete: {result.TotalEventsFound} events, {result.QuestsToComplete.Count} to complete, {result.InProgressQuests.Count} in progress, {result.UnmatchedQuestIds.Count} unmatched");

            // 매칭되지 않은 ID 샘플 출력
            if (result.UnmatchedQuestIds.Count > 0)
            {
                var sampleUnmatched = result.UnmatchedQuestIds.Take(10).ToList();
                _log.Debug($"Sample unmatched IDs: {string.Join(", ", sampleUnmatched)}");

                // DB의 샘플 ID도 출력
                var sampleDbIds = tasksByQuestId.Keys.Take(10).ToList();
                _log.Debug($"Sample DB IDs: {string.Join(", ", sampleDbIds)}");
            }

            return result;
        }

        /// <summary>
        /// Apply quest changes after user confirmation (batch processing for performance)
        /// </summary>
        public async Task ApplyQuestChangesAsync(List<QuestChangeInfo> changes)
        {
            var progressService = QuestProgressService.Instance;
            var selectedChanges = changes.Where(c => c.IsSelected).ToList();

            _log.Info($"ApplyQuestChangesAsync: {changes.Count} total changes, {selectedChanges.Count} selected");

            // Build batch of changes
            var batchChanges = new List<(TarkovTask Task, QuestStatus Status)>();

            foreach (var change in selectedChanges)
            {
                var task = progressService.GetTask(change.NormalizedName);
                if (task == null)
                {
                    _log.Warning($"Task not found for NormalizedName: {change.NormalizedName}");
                    continue;
                }

                var status = change.ChangeType switch
                {
                    QuestEventType.Completed => QuestStatus.Done,
                    QuestEventType.Failed => QuestStatus.Failed,
                    _ => QuestStatus.Active
                };

                batchChanges.Add((task, status));
                _log.Debug($"Queued change: {change.NormalizedName} -> {change.ChangeType}");
            }

            // Apply all changes in one batch (single DB transaction, single UI update)
            if (batchChanges.Count > 0)
            {
                var profileType = ProfileService.Instance.CurrentProfile;
                await progressService.ApplyQuestChangesBatchAsync(
                    batchChanges,
                    applyAlternativeConsequences: false,
                    profileType: profileType);
                _log.Info($"Batch applied {batchChanges.Count} quest changes to {profileType}");
            }

            _log.Info("ApplyQuestChangesAsync completed");
        }

        /// <summary>
        /// Apply quest changes after user confirmation (legacy sync method, calls async internally)
        /// </summary>
        [Obsolete("Use ApplyQuestChangesAsync for better performance")]
        public void ApplyQuestChanges(List<QuestChangeInfo> changes)
        {
            _ = ApplyQuestChangesAsync(changes);
        }

        /// <summary>
        /// Build a lookup dictionary for quest IDs
        /// </summary>
        private Dictionary<string, TarkovTask> BuildQuestIdLookup(IReadOnlyList<TarkovTask> tasks)
        {
            var lookup = new Dictionary<string, TarkovTask>(StringComparer.OrdinalIgnoreCase);

            foreach (var task in tasks)
            {
                if (task.Ids != null)
                {
                    foreach (var id in task.Ids)
                    {
                        if (!string.IsNullOrEmpty(id) && !lookup.ContainsKey(id))
                        {
                            lookup[id] = task;
                        }
                    }
                }
            }

            return lookup;
        }

        /// <summary>
        /// Find task by quest ID
        /// </summary>
        private TarkovTask? FindTaskByQuestId(Dictionary<string, TarkovTask> lookup, string questId)
        {
            return lookup.TryGetValue(questId, out var task) ? task : null;
        }

        /// <summary>
        /// Collect alternative quest groups that need user selection
        /// </summary>
        private List<AlternativeQuestGroup> CollectAlternativeQuestGroups(
            QuestProgressService progressService,
            Dictionary<string, (QuestEventType EventType, DateTime Timestamp, TarkovTask Task)> questFinalStates,
            HashSet<string> terminalStateQuests)
        {
            var groups = new List<AlternativeQuestGroup>();
            var processedGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var graphService = QuestGraphService.Instance;

            // Find all alternative quest groups that are prerequisites for started/completed quests
            foreach (var kvp in questFinalStates)
            {
                var normalizedName = kvp.Key;
                var task = kvp.Value.Task;

                // Get all prerequisites
                var prereqs = graphService.GetAllPrerequisites(normalizedName);

                foreach (var prereq in prereqs)
                {
                    if (prereq.NormalizedName == null) continue;
                    if (!progressService.HasAlternativeQuests(prereq)) continue;

                    // Skip if already processed this group
                    var groupKey = GetAlternativeGroupKey(prereq, progressService);
                    if (processedGroups.Contains(groupKey)) continue;
                    processedGroups.Add(groupKey);

                    // Build the group
                    var group = new AlternativeQuestGroup { IsRequired = true };

                    // Add the main quest
                    var mainStatus = progressService.GetStatus(prereq);
                    group.Choices.Add(new AlternativeQuestChoice
                    {
                        Task = prereq,
                        IsCompleted = mainStatus == QuestStatus.Done,
                        IsFailed = mainStatus == QuestStatus.Failed,
                        IsSelected = mainStatus == QuestStatus.Done
                    });

                    // Add alternative quests
                    if (prereq.AlternativeQuests != null)
                    {
                        foreach (var altName in prereq.AlternativeQuests)
                        {
                            var altTask = progressService.GetTask(altName) ?? progressService.GetTaskById(altName);
                            if (altTask != null)
                            {
                                var altStatus = progressService.GetStatus(altTask);
                                group.Choices.Add(new AlternativeQuestChoice
                                {
                                    Task = altTask,
                                    IsCompleted = altStatus == QuestStatus.Done,
                                    IsFailed = altStatus == QuestStatus.Failed,
                                    IsSelected = altStatus == QuestStatus.Done
                                });
                            }
                        }
                    }

                    // Only add if there are multiple choices and none are completed yet
                    if (group.Choices.Count > 1 && !group.Choices.Any(c => c.IsCompleted))
                    {
                        groups.Add(group);
                    }
                }
            }

            return groups;
        }

        /// <summary>
        /// Get a unique key for an alternative quest group
        /// </summary>
        private string GetAlternativeGroupKey(TarkovTask task, QuestProgressService progressService)
        {
            var names = new List<string> { task.NormalizedName ?? "" };

            if (task.AlternativeQuests != null)
            {
                names.AddRange(task.AlternativeQuests);
            }

            names.Sort(StringComparer.OrdinalIgnoreCase);
            return string.Join("|", names);
        }

        private sealed class CharacterProfileCacheEntry
        {
            public Dictionary<string, long> FileOffsets { get; } = new(StringComparer.OrdinalIgnoreCase);
            public Dictionary<LogProfileKind, string> ProfileIds { get; } = new();
            public string? SelectedProfileId { get; set; }
            public LogProfileKind CurrentProfileKind { get; set; } = LogProfileKind.Unknown;
        }

        internal sealed record QuestLogParseBatch(
            List<QuestLogEvent> Events,
            LogProfileKind FinalSourceProfile,
            string PendingText);

        private sealed record QuestLogIncrementalParseResult(
            bool IsUnchanged,
            List<QuestLogEvent> Events,
            long LastReadOffset,
            long FileLength,
            long LastWriteUtcTicks,
            LogProfileKind LastSourceProfile,
            string PendingText)
        {
            public static QuestLogIncrementalParseResult Unchanged { get; } = new(
                true,
                new List<QuestLogEvent>(),
                0,
                0,
                0,
                LogProfileKind.Unknown,
                string.Empty);
        }

        #endregion

        public void Dispose()
        {
            StopMonitoring();
            GC.SuppressFinalize(this);
        }
    }

    /// <summary>
    /// Event arguments for map detection
    /// </summary>
    public class MapDetectedEventArgs : EventArgs
    {
        /// <summary>
        /// Detected map key (matches map_configs.json key)
        /// </summary>
        public string MapKey { get; }

        /// <summary>
        /// Time when map was detected
        /// </summary>
        public DateTime DetectedAt { get; }

        public MapDetectedEventArgs(string mapKey, DateTime detectedAt)
        {
            MapKey = mapKey;
            DetectedAt = detectedAt;
        }
    }
}
