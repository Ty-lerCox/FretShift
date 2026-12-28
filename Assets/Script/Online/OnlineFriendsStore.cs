#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace YARG.Online
{
    public sealed class SavedOnlineHostEntry
    {
        public string Address { get; set; } = string.Empty;
        public int Port { get; set; } = 27777;
        public string HostName { get; set; } = string.Empty;
        public string BandName { get; set; } = string.Empty;
        public string LastPin { get; set; } = string.Empty;
        public DateTime LastConnectedUtc { get; set; } = DateTime.UtcNow;

        public string EndpointKey => $"{Address}:{Port}";
    }

    /// <summary>
    /// Pure-C# recent hosts / saved Tailscale &amp; LAN friends store persisted to
    /// <c>PersistentDataPath/online_friends.json</c> for 1-click pre-game lobby rejoining.
    /// </summary>
    public static class OnlineFriendsStore
    {
        public const int MAX_SAVED_HOSTS = 8;

        public static List<SavedOnlineHostEntry> Load(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return new List<SavedOnlineHostEntry>();
            }

            try
            {
                string json = File.ReadAllText(filePath);
                var list = JsonConvert.DeserializeObject<List<SavedOnlineHostEntry>>(json);
                if (list == null)
                {
                    return new List<SavedOnlineHostEntry>();
                }

                return list
                    .Where(e => e != null && !string.IsNullOrWhiteSpace(e.Address) && e.Port > 0)
                    .OrderByDescending(e => e.LastConnectedUtc)
                    .Take(MAX_SAVED_HOSTS)
                    .ToList();
            }
            catch
            {
                return new List<SavedOnlineHostEntry>();
            }
        }

        public static void Save(string filePath, IReadOnlyList<SavedOnlineHostEntry> entries)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return;
            }

            try
            {
                string? dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var trimmed = entries
                    .Where(e => e != null && !string.IsNullOrWhiteSpace(e.Address) && e.Port > 0)
                    .OrderByDescending(e => e.LastConnectedUtc)
                    .Take(MAX_SAVED_HOSTS)
                    .ToList();

                File.WriteAllText(filePath, JsonConvert.SerializeObject(trimmed, Formatting.Indented));
            }
            catch
            {
                // Best-effort persistence; never fail lobby join
            }
        }

        public static List<SavedOnlineHostEntry> RecordConnection(
            string filePath,
            string address,
            int port,
            string hostName,
            string bandName,
            string pin)
        {
            var list = Load(filePath);
            string cleanAddr = (address ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(cleanAddr) || port <= 0)
            {
                return list;
            }

            // Never pollute saved friends with automated localhost self-tests
            if (string.Equals(cleanAddr, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cleanAddr, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                return list;
            }

            var existing = list.FirstOrDefault(e =>
                string.Equals(e.Address, cleanAddr, StringComparison.OrdinalIgnoreCase) &&
                e.Port == port);

            if (existing != null)
            {
                if (!string.IsNullOrWhiteSpace(hostName)) existing.HostName = hostName.Trim();
                if (!string.IsNullOrWhiteSpace(bandName)) existing.BandName = bandName.Trim();
                if (!string.IsNullOrWhiteSpace(pin)) existing.LastPin = pin.Trim();
                existing.LastConnectedUtc = DateTime.UtcNow;
            }
            else
            {
                list.Add(new SavedOnlineHostEntry
                {
                    Address = cleanAddr,
                    Port = port,
                    HostName = string.IsNullOrWhiteSpace(hostName) ? cleanAddr : hostName.Trim(),
                    BandName = string.IsNullOrWhiteSpace(bandName) ? "Online Band" : bandName.Trim(),
                    LastPin = (pin ?? string.Empty).Trim(),
                    LastConnectedUtc = DateTime.UtcNow,
                });
            }

            var ordered = list
                .OrderByDescending(e => e.LastConnectedUtc)
                .Take(MAX_SAVED_HOSTS)
                .ToList();
            Save(filePath, ordered);
            return ordered;
        }

        public static List<SavedOnlineHostEntry> Remove(string filePath, string address, int port)
        {
            var list = Load(filePath);
            list.RemoveAll(e =>
                string.Equals(e.Address, address, StringComparison.OrdinalIgnoreCase) &&
                e.Port == port);
            Save(filePath, list);
            return list;
        }
    }
}
