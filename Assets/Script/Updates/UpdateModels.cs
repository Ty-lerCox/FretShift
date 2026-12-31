#nullable enable
using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace YARG.Updates
{
    public enum UpdateStagePhase
    {
        Planning = 0,
        Downloading = 1,
        Verifying = 2,
        Completed = 3,
    }

    /// <summary>
    /// Schema v1 channel pointer (/updates/stable.json).
    /// </summary>
    public sealed class UpdateChannelPointer
    {
        [JsonProperty("schemaVersion")]
        public int SchemaVersion { get; set; }

        [JsonProperty("channel")]
        public string Channel { get; set; } = "stable";

        [JsonProperty("version")]
        public string Version { get; set; } = string.Empty;

        [JsonProperty("publishedAtUtc")]
        public string PublishedAtUtc { get; set; } = string.Empty;

        [JsonProperty("gitCommit")]
        public string GitCommit { get; set; } = string.Empty;

        [JsonProperty("coreCommit")]
        public string CoreCommit { get; set; } = string.Empty;

        [JsonProperty("manifestUrl")]
        public string ManifestUrl { get; set; } = string.Empty;

        [JsonProperty("manifestSha256")]
        public string ManifestSha256 { get; set; } = string.Empty;

        [JsonProperty("blobBaseUrl")]
        public string BlobBaseUrl { get; set; } = string.Empty;

        [JsonProperty("githubReleaseUrl")]
        public string GithubReleaseUrl { get; set; } = string.Empty;

        [JsonProperty("fullZipUrl")]
        public string FullZipUrl { get; set; } = string.Empty;

        [JsonProperty("fullZipSha256")]
        public string FullZipSha256 { get; set; } = string.Empty;

        [JsonProperty("totalRawBytes")]
        public long TotalRawBytes { get; set; }

        [JsonProperty("totalGzipBytes")]
        public long TotalGzipBytes { get; set; }

        [JsonProperty("uniqueBlobCount")]
        public int UniqueBlobCount { get; set; }

        [JsonProperty("fileCount")]
        public int FileCount { get; set; }

        [JsonProperty("summary")]
        public string Summary { get; set; } = string.Empty;

        [JsonProperty("highlights")]
        public List<string> Highlights { get; set; } = new List<string>();
    }

    /// <summary>
    /// Single file entry inside /updates/manifests/&lt;version&gt;.json.
    /// </summary>
    public sealed class UpdateManifestFile
    {
        [JsonProperty("path")]
        public string Path { get; set; } = string.Empty;

        [JsonProperty("sha256")]
        public string Sha256 { get; set; } = string.Empty;

        [JsonProperty("size")]
        public long Size { get; set; }

        [JsonProperty("gzSha256")]
        public string GzSha256 { get; set; } = string.Empty;

        [JsonProperty("gzSize")]
        public long GzSize { get; set; }

        [JsonProperty("blob")]
        public string Blob { get; set; } = string.Empty;
    }

    /// <summary>
    /// Schema v1 version manifest (/updates/manifests/&lt;version&gt;.json).
    /// </summary>
    public sealed class UpdateVersionManifest
    {
        [JsonProperty("schemaVersion")]
        public int SchemaVersion { get; set; }

        [JsonProperty("version")]
        public string Version { get; set; } = string.Empty;

        [JsonProperty("channel")]
        public string Channel { get; set; } = "stable";

        [JsonProperty("publishedAtUtc")]
        public string PublishedAtUtc { get; set; } = string.Empty;

        [JsonProperty("gitCommit")]
        public string GitCommit { get; set; } = string.Empty;

        [JsonProperty("coreCommit")]
        public string CoreCommit { get; set; } = string.Empty;

        [JsonProperty("blobBaseUrl")]
        public string BlobBaseUrl { get; set; } = string.Empty;

        [JsonProperty("totalRawBytes")]
        public long TotalRawBytes { get; set; }

        [JsonProperty("totalGzipBytes")]
        public long TotalGzipBytes { get; set; }

        [JsonProperty("uniqueBlobCount")]
        public int UniqueBlobCount { get; set; }

        [JsonProperty("fileCount")]
        public int FileCount { get; set; }

        [JsonProperty("files")]
        public List<UpdateManifestFile> Files { get; set; } = new List<UpdateManifestFile>();
    }

    /// <summary>
    /// Deduplicated content-addressed .gz blob download item.
    /// </summary>
    public sealed class UpdateBlobDownloadItem
    {
        public string Blob { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string GzSha256 { get; set; } = string.Empty;
        public long GzSize { get; set; }
        public string RawSha256 { get; set; } = string.Empty;
        public long RawSize { get; set; }
    }

    /// <summary>
    /// Result of checking stable.json against the running application version.
    /// </summary>
    public sealed class UpdateChannelCheckResult
    {
        public SemVer CurrentVersion { get; set; }
        public SemVer? RemoteVersion { get; set; }
        public bool IsUpdateAvailable { get; set; }
        public bool RequiresFallbackBrowserDownload { get; set; }
        public string FallbackUrl { get; set; } = string.Empty;
        public string? FallbackReason { get; set; }
        public UpdateChannelPointer Pointer { get; set; } = new UpdateChannelPointer();
    }

    /// <summary>
    /// Computed local delta plan for upgrading installRoot to targetVersion.
    /// </summary>
    public sealed class UpdateDeltaPlan
    {
        public SemVer CurrentVersion { get; set; }
        public SemVer TargetVersion { get; set; }
        public UpdateChannelPointer Pointer { get; set; } = new UpdateChannelPointer();
        public UpdateVersionManifest Manifest { get; set; } = new UpdateVersionManifest();
        public string InstallRoot { get; set; } = string.Empty;
        public string StagingVersionDir { get; set; } = string.Empty;
        public string StagingBlobsDir { get; set; } = string.Empty;
        public string StagingRootDir { get; set; } = string.Empty;
        public string BackupDir { get; set; } = string.Empty;

        public bool IsInstallRootWritable { get; set; } = true;
        public bool RequiresFallbackBrowserDownload { get; set; }
        public string FallbackUrl { get; set; } = string.Empty;
        public string? FallbackReason { get; set; }

        public List<UpdateManifestFile> UnchangedFiles { get; set; } = new List<UpdateManifestFile>();
        public List<UpdateManifestFile> ChangedOrMissingFiles { get; set; } = new List<UpdateManifestFile>();
        public List<UpdateBlobDownloadItem> UniqueBlobsToDownload { get; set; } = new List<UpdateBlobDownloadItem>();
        public List<string> ObsoleteFilesToPrune { get; set; } = new List<string>();

        public long DownloadBytes { get; set; }
        public long ChangedUncompressedBytes { get; set; }
    }

    /// <summary>
    /// Immutable progress snapshot emitted during blob downloading and SHA-256 staging verification.
    /// </summary>
    public sealed class UpdateProgress
    {
        public UpdateStagePhase Phase { get; set; }
        public long DownloadedBytes { get; set; }
        public long TotalDownloadBytes { get; set; }
        public double BytesPerSecond { get; set; }
        public int CompletedBlobs { get; set; }
        public int TotalBlobs { get; set; }
        public int VerifiedFiles { get; set; }
        public int TotalChangedFiles { get; set; }
        public double Fraction { get; set; }
        public string StatusText { get; set; } = string.Empty;
    }

    public sealed class InstalledFileEntry
    {
        [JsonProperty("path")]
        public string Path { get; set; } = string.Empty;

        [JsonProperty("sha256")]
        public string Sha256 { get; set; } = string.Empty;

        [JsonProperty("size")]
        public long Size { get; set; }
    }

    public sealed class InstalledManifestRecord
    {
        [JsonProperty("schemaVersion")]
        public int SchemaVersion { get; set; } = 1;

        [JsonProperty("version")]
        public string Version { get; set; } = string.Empty;

        [JsonProperty("gitCommit")]
        public string GitCommit { get; set; } = string.Empty;

        [JsonProperty("installedAtUtc")]
        public string InstalledAtUtc { get; set; } = string.Empty;

        [JsonProperty("files")]
        public List<InstalledFileEntry> Files { get; set; } = new List<InstalledFileEntry>();
    }

    /// <summary>
    /// Serialized to &lt;installRoot&gt;\_update_staging\&lt;version&gt;\apply-plan.json for FretShiftUpdater.exe.
    /// </summary>
    public sealed class ApplyPlan
    {
        [JsonProperty("schemaVersion")]
        public int SchemaVersion { get; set; } = 1;

        [JsonProperty("parentPid")]
        public int ParentPid { get; set; }

        [JsonProperty("waitTimeoutMs")]
        public int WaitTimeoutMs { get; set; } = 20000;

        [JsonProperty("lockRetryTimeoutMs")]
        public int LockRetryTimeoutMs { get; set; } = 4000;

        [JsonProperty("fromVersion")]
        public string FromVersion { get; set; } = string.Empty;

        [JsonProperty("targetVersion")]
        public string TargetVersion { get; set; } = string.Empty;

        [JsonProperty("gitCommit")]
        public string GitCommit { get; set; } = string.Empty;

        [JsonProperty("installRoot")]
        public string InstallRoot { get; set; } = string.Empty;

        [JsonProperty("stagingVersionDir")]
        public string StagingVersionDir { get; set; } = string.Empty;

        [JsonProperty("stagingRootDir")]
        public string StagingRootDir { get; set; } = string.Empty;

        [JsonProperty("backupDir")]
        public string BackupDir { get; set; } = string.Empty;

        [JsonProperty("relaunchExeRelativePath")]
        public string RelaunchExeRelativePath { get; set; } = "YARG.exe";

        [JsonProperty("relaunchArgs")]
        public List<string> RelaunchArgs { get; set; } = new List<string>();

        [JsonProperty("githubReleaseUrl")]
        public string GithubReleaseUrl { get; set; } = string.Empty;

        [JsonProperty("stagedFiles")]
        public List<InstalledFileEntry> StagedFiles { get; set; } = new List<InstalledFileEntry>();

        [JsonProperty("obsoleteFiles")]
        public List<string> ObsoleteFiles { get; set; } = new List<string>();

        [JsonProperty("allTargetFiles")]
        public List<InstalledFileEntry> AllTargetFiles { get; set; } = new List<InstalledFileEntry>();
    }

    public sealed class PreparedUpdaterLaunch
    {
        public string ApplyPlanPath { get; set; } = string.Empty;
        public string UpdaterWorkingDirectory { get; set; } = string.Empty;
        public string UpdaterExePath { get; set; } = string.Empty;
        public bool IsInPlaceLaunch { get; set; }

        public string TempUpdaterDirectory
        {
            get => UpdaterWorkingDirectory;
            set => UpdaterWorkingDirectory = value;
        }

        public string TempUpdaterExePath
        {
            get => UpdaterExePath;
            set => UpdaterExePath = value;
        }

        public ApplyPlan Plan { get; set; } = new ApplyPlan();
    }

    public sealed class UpdateCompletedMarker
    {
        [JsonProperty("fromVersion")]
        public string FromVersion { get; set; } = string.Empty;

        [JsonProperty("version")]
        public string Version { get; set; } = string.Empty;

        [JsonProperty("completedAtUtc")]
        public string CompletedAtUtc { get; set; } = string.Empty;

        [JsonProperty("updatedFileCount")]
        public int UpdatedFileCount { get; set; }

        [JsonProperty("prunedFileCount")]
        public int PrunedFileCount { get; set; }
    }

    public sealed class UpdateFailedMarker
    {
        [JsonProperty("targetVersion")]
        public string TargetVersion { get; set; } = string.Empty;

        [JsonProperty("failedAtUtc")]
        public string FailedAtUtc { get; set; } = string.Empty;

        [JsonProperty("errorMessage")]
        public string ErrorMessage { get; set; } = string.Empty;

        [JsonProperty("rolledBack")]
        public bool RolledBack { get; set; }

        [JsonProperty("githubReleaseUrl")]
        public string GithubReleaseUrl { get; set; } = string.Empty;
    }

    public sealed class UpdateVerificationException : Exception
    {
        public UpdateVerificationException(string message) : base(message) { }
        public UpdateVerificationException(string message, Exception inner) : base(message, inner) { }
    }
}
